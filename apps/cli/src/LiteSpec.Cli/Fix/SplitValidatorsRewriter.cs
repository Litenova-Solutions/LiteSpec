using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Fix;

/// <summary>
///     The <c>--split-validators</c> codemod: takes one hand-written validator class that defines
///     the whole <c>ValidateAsync</c> method, deletes the structural checks the generated
///     validator renders from the use case inputs, and moves the remaining custom checks into a
///     <c>partial void ValidateAdditional</c> implementation in the now-partial class, so the
///     generated validator takes over the structural rules and calls the companion. A check is
///     structural when every value it reads is the message, a local taken from the message, the
///     failure list, or a static helper call over those values, such as a required-field,
///     choice-membership, size, content-type, count or uniqueness check. A check that reads a
///     class member, calls a collaborator, or throws a domain refusal is custom and moves.
///     Statements move whole: a custom statement keeps any structural test inside it. Early
///     returns that hand back an invalid validity become plain returns, and the final validity
///     return is deleted because the generated method owns it. A class whose custom checks await,
///     declare a local function, or already implement <c>ValidateAdditional</c> is skipped.
/// </summary>
/// <follows>litespec/core/designing#automate-every-deterministic-step-from-init-to-release-gate</follows>
sealed class SplitValidatorsRewriter : CSharpSyntaxRewriter
{
    /// <summary>The static receiver type names a structural check may call.</summary>
    static readonly HashSet<string> StructuralTypeNames = new(StringComparer.Ordinal)
    {
        "Array",
        "String",
        "string",
        "Validity",
        "ValidationFailure",
        "Task",
        "Math",
        "Enumerable",
        "Guid",
        "DateTime",
        "DateOnly",
        "TimeSpan",
    };

    /// <summary>The line ending new lines of this rewriter use: the source ending, or LF.</summary>
    readonly string newline;

    /// <summary>Initializes a new instance of the <see cref="SplitValidatorsRewriter"/> class.</summary>
    /// <param name="newline">The line ending to write.</param>
    public SplitValidatorsRewriter(string newline = "\n") => this.newline = newline;

    /// <summary>Gets the number of validator classes this rewriter split.</summary>
    public int SplitCount { get; private set; }

    /// <summary>Gets the per-class skip reasons, in tree order.</summary>
    public List<string> SkippedReasons { get; } = [];

    /// <summary>Rewrites one source text.</summary>
    /// <param name="source">The C# source text.</param>
    /// <param name="skippedReasons">Receives the skip reasons when the caller asks for them.</param>
    /// <returns>The rewritten source text; unchanged when no class splits.</returns>
    public static string Rewrite(string source, List<string>? skippedReasons = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        var tree = CSharpSyntaxTree.ParseText(source);
        var rewriter = new SplitValidatorsRewriter(source.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n");
        var rewrittenRoot = rewriter.Visit(tree.GetRoot());
        skippedReasons?.AddRange(rewriter.SkippedReasons);
        return rewriter.SplitCount == 0 ? source : rewrittenRoot.ToString();
    }

    /// <summary>Splits one hand-written validator class when it defines <c>ValidateAsync</c>.</summary>
    /// <param name="node">The class declaration.</param>
    /// <returns>The split class, or the original when it does not split.</returns>
    public override SyntaxNode VisitClassDeclaration(ClassDeclarationSyntax node)
    {
        if (!IsValidatorClass(node)
            || node.Members.OfType<MethodDeclarationSyntax>().FirstOrDefault(
                method => method.Identifier.ValueText == "ValidateAsync") is not { Body: { } body } validateAsync
            || validateAsync.ParameterList.Parameters.Count == 0
            || node.Members.OfType<MethodDeclarationSyntax>().Any(
                method => method.Identifier.ValueText == "ValidateAdditional"))
        {
            return base.VisitClassDeclaration(node) ?? node;
        }

        var className = node.Identifier.ValueText;

        if (body.DescendantNodes().OfType<LocalFunctionStatementSyntax>().Any())
        {
            SkippedReasons.Add($"{className}: skipped because ValidateAsync declares a local function.");
            return base.VisitClassDeclaration(node) ?? node;
        }

        var context = ContextOf(validateAsync, body);

        if (!IsCompatibleFailuresType(context.FailuresTypeText))
        {
            SkippedReasons.Add($"{className}: skipped because ValidateAsync uses '{context.FailuresTypeText}' instead of List<ValidationFailure>.");
            return base.VisitClassDeclaration(node) ?? node;
        }

        if (body.Statements.Count > 0
            && body.Statements[^1] is ReturnStatementSyntax trailingReturn
            && !IsBenignTrailingReturn(trailingReturn, context.FailuresName)
            && !TryConvertReturnStatements([trailingReturn], context.FailuresName, out _, out _))
        {
            SkippedReasons.Add($"{className}: skipped because ValidateAsync ends with a return statement that cannot be converted safely.");
            return base.VisitClassDeclaration(node) ?? node;
        }

        var skipTrailingReturn = body.Statements.Count > 0
            && body.Statements[^1] is ReturnStatementSyntax lastReturn
            && IsBenignTrailingReturn(lastReturn, context.FailuresName);

        var kept = body.Statements
            .Where(statement => !(skipTrailingReturn && statement == body.Statements[^1])
                && classify(statement) is StatementKind.Custom)
            .ToList();

        // A local taken from the message moves with the custom checks that read it.
        var referenced = new HashSet<string>(StringComparer.Ordinal);

        foreach (var statement in kept)
        {
            referenced.UnionWith(ValueRootsOf(statement));
        }

        var movedLocals = body.Statements
            .Where(statement => !kept.Contains(statement)
                && classify(statement) is StatementKind.Local
                && statement is LocalDeclarationStatementSyntax { Declaration.Variables.Count: 1 } local
                && referenced.Contains(local.Declaration.Variables[0].Identifier.ValueText))
            .ToList();
        kept = body.Statements
            .Where(statement => !(skipTrailingReturn && statement == body.Statements[^1])
                && (kept.Contains(statement) || movedLocals.Contains(statement)))
            .ToList();

        if (kept.Any(statement => statement.DescendantNodes().OfType<AwaitExpressionSyntax>().Any()))
        {
            SkippedReasons.Add($"{className}: skipped because a custom check awaits and ValidateAdditional is synchronous.");
            return base.VisitClassDeclaration(node) ?? node;
        }

        var extraParameters = validateAsync.ParameterList.Parameters
            .Skip(1)
            .Select(parameter => parameter.Identifier.ValueText)
            .Where(name => name.Length > 0)
            .ToHashSet(StringComparer.Ordinal);

        if (extraParameters.Count > 0 && kept.Any(statement => ValueRootsOf(statement).Overlaps(extraParameters)))
        {
            SkippedReasons.Add($"{className}: skipped because a custom check references a parameter other than the message.");
            return base.VisitClassDeclaration(node) ?? node;
        }

        if (HasEarlyValidReturnBeforeStructural(body.Statements, kept, classify))
        {
            SkippedReasons.Add($"{className}: skipped because an early valid return precedes structural checks and moving it changes control flow.");
            return base.VisitClassDeclaration(node) ?? node;
        }

        if (!TryConvertReturnStatements(kept, context.FailuresName, out var transformed, out var convertError))
        {
            SkippedReasons.Add($"{className}: {convertError}");
            return base.VisitClassDeclaration(node) ?? node;
        }

        var targetMessageName = "message";
        var targetFailuresName = "failures";

        if (!TryNormalizeParameterNames(
            transformed,
            context.MessageName,
            targetMessageName,
            context.FailuresName,
            targetFailuresName,
            out var normalizedStatements,
            out var renameError))
        {
            SkippedReasons.Add($"{className}: {renameError}");
            return base.VisitClassDeclaration(node) ?? node;
        }

        var members = SyntaxFactory.List(node.Members.Where(member => member != validateAsync));

        if (normalizedStatements.Count > 0)
        {
            members = members.Add(ValidateAdditionalOf(validateAsync, targetMessageName, targetFailuresName, context.FailuresTypeText, normalizedStatements));
        }

        SplitCount++;
        var split = node
            .WithModifiers(PartialModifiersOf(node))
            .WithBaseList(BaseListWithoutValidator(node.BaseList))
            .WithMembers(members);

        return normalizedStatements.Count > 0
            ? (ClassDeclarationSyntax)split.ReplaceToken(split.CloseBraceToken, split.CloseBraceToken.WithLeadingTrivia(SyntaxFactory.EndOfLine(newline)))
            : split;

        StatementKind classify(StatementSyntax statement) => ClassifyOf(statement, context);
    }

    /// <summary>How one <c>ValidateAsync</c> statement is disposed of.</summary>
    enum StatementKind
    {
        /// <summary>Plumbing the generated method owns.</summary>
        Plumbing,
        /// <summary>A structural check the generated validator renders.</summary>
        Structural,
        /// <summary>A message local a later statement may read.</summary>
        Local,
        /// <summary>A custom check for the companion.</summary>
        Custom,
    }

    /// <summary>The facts of one <c>ValidateAsync</c> method the classification reads.</summary>
    /// <param name="MessageName">The message parameter name.</param>
    /// <param name="FailuresName">The failure list local name.</param>
    /// <param name="FailuresTypeText">The failure list type as written.</param>
    /// <param name="MessageLocals">The locals and loop variables taken from the message.</param>
    sealed record Context(string MessageName, string FailuresName, string FailuresTypeText, HashSet<string> MessageLocals);

    /// <summary>Reads the message parameter, the failure local and the message locals of one method.</summary>
    /// <param name="method">The <c>ValidateAsync</c> method.</param>
    /// <param name="body">Its body block.</param>
    /// <returns>The classification context.</returns>
    static Context ContextOf(MethodDeclarationSyntax method, BlockSyntax body)
    {
        var messageName = method.ParameterList.Parameters[0].Identifier.ValueText;
        var failuresName = "failures";
        var failuresType = "List<ValidationFailure>";
        var failuresFound = false;
        var messageLocals = new HashSet<string>(StringComparer.Ordinal);

        foreach (var statement in body.Statements)
        {
            if (statement is LocalDeclarationStatementSyntax { Declaration.Variables.Count: 1 } local)
            {
                var declarator = local.Declaration.Variables[0];
                var typeText = local.Declaration.Type.ToString();

                if (!failuresFound
                    && (typeText.Contains("ValidationFailure", StringComparison.Ordinal)
                        || declarator.Initializer?.ToString().Contains("ValidationFailure", StringComparison.Ordinal) == true))
                {
                    failuresName = declarator.Identifier.ValueText;
                    failuresType = typeText == "var"
                        ? declarator.Initializer?.Value is ObjectCreationExpressionSyntax creation
                            ? creation.Type.ToString()
                            : "List<ValidationFailure>"
                        : typeText;
                    failuresFound = true;
                    continue;
                }

                if (declarator.Initializer is not null
                    && ValueRootsOf(declarator.Initializer).IsSubsetOf(AllowedOf(messageName, failuresName, messageLocals)))
                {
                    messageLocals.Add(declarator.Identifier.ValueText);
                }
            }
            else if (statement is ForEachStatementSyntax loop
                && ValueRootsOf(loop.Expression).IsSubsetOf(AllowedOf(messageName, failuresName, messageLocals)))
            {
                messageLocals.Add(loop.Identifier.ValueText);
            }
        }

        return new Context(messageName, failuresName, failuresType, messageLocals);
    }

    /// <summary>Classifies one statement as plumbing, structural, a message local, or custom.</summary>
    /// <param name="statement">The statement.</param>
    /// <param name="context">The method context.</param>
    /// <returns>The classification.</returns>
    static StatementKind ClassifyOf(StatementSyntax statement, Context context)
    {
        if (statement is ExpressionStatementSyntax expression
            && invocationName(expression.Expression) == "ThrowIfNull")
        {
            return StatementKind.Plumbing;
        }

        if (statement is LocalDeclarationStatementSyntax { Declaration.Variables.Count: 1 } local)
        {
            if (local.Declaration.Variables[0].Identifier.ValueText == context.FailuresName)
            {
                return StatementKind.Plumbing;
            }

            return RootsAreAllowed(local.Declaration, context)
                ? StatementKind.Local
                : StatementKind.Custom;
        }

        if (statement is ThrowStatementSyntax throwStatement
            && throwStatement.Expression is ObjectCreationExpressionSyntax { Type: IdentifierNameSyntax type }
            && type.Identifier.ValueText.StartsWith("Argument", StringComparison.Ordinal))
        {
            return StatementKind.Plumbing;
        }

        return RootsAreAllowed(statement, context) ? StatementKind.Structural : StatementKind.Custom;

        static string? invocationName(ExpressionSyntax expression) => expression switch
        {
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member } => member.Name.Identifier.ValueText,
            _ => null,
        };
    }

    /// <summary>Whether every value root of a syntax node is allowed for a structural check.</summary>
    /// <param name="node">The statement or declaration to test.</param>
    /// <param name="context">The method context.</param>
    /// <returns>True when no root falls outside the allowed set.</returns>
    static bool RootsAreAllowed(SyntaxNode node, Context context)
    {
        var allowed = AllowedOf(context.MessageName, context.FailuresName, context.MessageLocals);
        allowed.UnionWith(DeclaredInsideOf(node));

        if (node is not LocalDeclarationStatementSyntax)
        {
            foreach (var declarator in node.DescendantNodes().OfType<VariableDeclaratorSyntax>())
            {
                allowed.Remove(declarator.Identifier.ValueText);
            }
        }

        return ValueRootsOf(node).IsSubsetOf(allowed);
    }

    /// <summary>The value names a structural check may read before its own declarations.</summary>
    /// <param name="messageName">The message parameter name.</param>
    /// <param name="failuresName">The failure list local name.</param>
    /// <param name="messageLocals">The message locals.</param>
    /// <returns>The allowed value names.</returns>
    static HashSet<string> AllowedOf(string messageName, string failuresName, HashSet<string> messageLocals)
    {
        var allowed = new HashSet<string>(messageLocals, StringComparer.Ordinal)
        {
            messageName,
            failuresName,
        };
        return allowed;
    }

    /// <summary>The names a statement declares for itself: locals, loop variables and pattern variables.</summary>
    /// <param name="node">The statement.</param>
    /// <returns>The declared names.</returns>
    static HashSet<string> DeclaredInsideOf(SyntaxNode node)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        foreach (var declarator in node.DescendantNodes().OfType<VariableDeclaratorSyntax>())
        {
            names.Add(declarator.Identifier.ValueText);
        }

        foreach (var designation in node.DescendantNodes().OfType<SingleVariableDesignationSyntax>())
        {
            names.Add(designation.Identifier.ValueText);
        }

        return names;
    }

    /// <summary>The value roots of a syntax node: identifiers read as values, excluding member names, type names and allowed static receivers.</summary>
    /// <param name="node">The syntax node.</param>
    /// <returns>The root identifier names.</returns>
    static HashSet<string> ValueRootsOf(SyntaxNode node)
    {
        var roots = new HashSet<string>(StringComparer.Ordinal);

        foreach (var identifier in node.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (IsMemberName(identifier) || IsTypeName(identifier))
            {
                continue;
            }

            if (identifier.Parent is MemberAccessExpressionSyntax member
                && member.Expression == identifier
                && StructuralTypeNames.Contains(identifier.Identifier.ValueText))
            {
                continue;
            }

            roots.Add(identifier.Identifier.ValueText);
        }

        if (node is IdentifierNameSyntax single)
        {
            roots.Add(single.Identifier.ValueText);
        }

        return roots;
    }

    /// <summary>Whether an identifier is the name side of a member access or a qualified name.</summary>
    /// <param name="identifier">The identifier.</param>
    /// <returns>True when it names a member rather than a value.</returns>
    static bool IsMemberName(IdentifierNameSyntax identifier) => identifier.Parent switch
    {
        MemberAccessExpressionSyntax member => member.Name == identifier,
        QualifiedNameSyntax qualified => qualified.Right == identifier,
        _ => false,
    };

    /// <summary>Whether an identifier stands where a type stands.</summary>
    /// <param name="identifier">The identifier.</param>
    /// <returns>True when it names a type.</returns>
    static bool IsTypeName(IdentifierNameSyntax identifier) => identifier.Parent switch
    {
        ObjectCreationExpressionSyntax creation => creation.Type == identifier,
        VariableDeclarationSyntax => true,
        ParameterSyntax parameter => parameter.Type == identifier,
        CastExpressionSyntax cast => cast.Type == identifier,
        TypeArgumentListSyntax => true,
        DeclarationPatternSyntax pattern => pattern.Type == identifier,
        TypePatternSyntax pattern => pattern.Type == identifier,
        TupleTypeSyntax => true,
        _ => false,
    };

    /// <summary>Whether a class declares an <c>ICommandValidator&lt;...&gt;</c> or <c>IQueryValidator&lt;...&gt;</c> contract.</summary>
    /// <param name="node">The class declaration.</param>
    /// <returns>True when it directly implements one of the validator interfaces.</returns>
    static bool IsValidatorClass(ClassDeclarationSyntax node)
    {
        if (node.BaseList is null)
        {
            return false;
        }

        return node.BaseList.Types.Any(baseType =>
            SimpleNameOf(baseType.Type) is "ICommandValidator" or "IQueryValidator");
    }

    /// <summary>The simple name of a written type syntax.</summary>
    /// <param name="type">The type syntax.</param>
    /// <returns>The simple name, or null when complex.</returns>
    static string? SimpleNameOf(TypeSyntax type) => type switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        _ => null,
    };

    /// <summary>Removes <c>ICommandValidator</c> and <c>IQueryValidator</c> base types from the class base list.</summary>
    /// <param name="baseList">The original base list, or null.</param>
    /// <returns>The remaining base list, or null when no base types remain.</returns>
    static BaseListSyntax? BaseListWithoutValidator(BaseListSyntax? baseList)
    {
        if (baseList is null)
        {
            return null;
        }

        var remaining = baseList.Types
            .Where(baseType => SimpleNameOf(baseType.Type) is not ("ICommandValidator" or "IQueryValidator"))
            .ToList();

        return remaining.Count == 0
            ? null
            : baseList.WithTypes(SyntaxFactory.SeparatedList(remaining));
    }

    /// <summary>The class modifiers with <c>partial</c> present.</summary>
    /// <param name="node">The class declaration.</param>
    /// <returns>The modifier list.</returns>
    static SyntaxTokenList PartialModifiersOf(ClassDeclarationSyntax node)
    {
        if (node.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword)))
        {
            return node.Modifiers;
        }

        return node.Modifiers.Add(SyntaxFactory.Token(SyntaxKind.PartialKeyword).WithTrailingTrivia(SyntaxFactory.Space));
    }

    /// <summary>Whether the failures type text is compatible with <c>List&lt;ValidationFailure&gt;</c>.</summary>
    /// <param name="failuresTypeText">The written type text.</param>
    /// <returns>True when compatible with <c>List&lt;ValidationFailure&gt;</c>.</returns>
    static bool IsCompatibleFailuresType(string failuresTypeText)
    {
        var compact = string.Concat(failuresTypeText.Where(ch => !char.IsWhiteSpace(ch)));
        return compact is "List<ValidationFailure>" or "System.Collections.Generic.List<ValidationFailure>";
    }

    /// <summary>Whether a trailing return statement is a standard completion return that the generated method owns.</summary>
    /// <param name="returnStatement">The final return statement.</param>
    /// <param name="failuresName">The failure list local name.</param>
    /// <returns>True when safe to omit.</returns>
    static bool IsBenignTrailingReturn(ReturnStatementSyntax returnStatement, string failuresName)
    {
        if (returnStatement.Expression is null)
        {
            return false;
        }

        var inner = UnwrapTaskFromResult(returnStatement.Expression);

        if (IsValidityValid(inner))
        {
            return true;
        }

        if (inner is ConditionalExpressionSyntax conditional)
        {
            var validOnTrue = IsValidityValid(conditional.WhenTrue)
                && TryExtractValidityInvalidArg(conditional.WhenFalse, out var falseArg)
                && falseArg is IdentifierNameSyntax falseId
                && string.Equals(falseId.Identifier.ValueText, failuresName, StringComparison.Ordinal);
            var validOnFalse = IsValidityValid(conditional.WhenFalse)
                && TryExtractValidityInvalidArg(conditional.WhenTrue, out var trueArg)
                && trueArg is IdentifierNameSyntax trueId
                && string.Equals(trueId.Identifier.ValueText, failuresName, StringComparison.Ordinal);

            return validOnTrue || validOnFalse;
        }

        return false;
    }

    /// <summary>Whether any kept statement returns <c>Validity.Valid</c> before a structural statement in the original method.</summary>
    /// <param name="allStatements">All statements of <c>ValidateAsync</c>.</param>
    /// <param name="kept">The custom and moved local statements.</param>
    /// <param name="classify">The statement classifier.</param>
    /// <returns>True when moving the statements would execute structural checks before an early valid return.</returns>
    static bool HasEarlyValidReturnBeforeStructural(
        SyntaxList<StatementSyntax> allStatements,
        IReadOnlyList<StatementSyntax> kept,
        Func<StatementSyntax, StatementKind> classify)
    {
        var lastStructuralIndex = -1;

        for (var index = 0; index < allStatements.Count; index++)
        {
            if (classify(allStatements[index]) == StatementKind.Structural)
            {
                lastStructuralIndex = index;
            }
        }

        if (lastStructuralIndex < 0)
        {
            return false;
        }

        var keptSet = new HashSet<StatementSyntax>(kept);

        for (var index = 0; index < lastStructuralIndex; index++)
        {
            var statement = allStatements[index];

            if (!keptSet.Contains(statement))
            {
                continue;
            }

            foreach (var returnStmt in OwnReturnStatements(statement))
            {
                if (returnStmt.Expression is { } expr && IsValidityValid(UnwrapTaskFromResult(expr)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Converts return statements in custom statements to void returns, adding inline failures to <paramref name="failuresName"/> first.</summary>
    /// <param name="statements">The custom statements to transform.</param>
    /// <param name="failuresName">The failures list variable name.</param>
    /// <param name="converted">The converted statements when conversion succeeds.</param>
    /// <param name="error">The skip reason when conversion cannot preserve behavior safely.</param>
    /// <returns>True when every return statement converts cleanly without altering control flow.</returns>
    bool TryConvertReturnStatements(
        List<StatementSyntax> statements,
        string failuresName,
        out List<StatementSyntax> converted,
        out string? error)
    {
        var rewriter = new SafeReturnRewriter(failuresName, newline);
        var result = new List<StatementSyntax>(statements.Count);

        foreach (var statement in statements)
        {
            var visited = (StatementSyntax)rewriter.Visit(statement);

            if (rewriter.SkipReason is { } reason)
            {
                converted = [];
                error = reason;
                return false;
            }

            result.Add(visited);
        }

        converted = result;
        error = null;
        return true;
    }

    /// <summary>Renames the message and failure-list parameter references cleanly to <c>message</c> and <c>failures</c> when safe.</summary>
    /// <param name="statements">The statements to update.</param>
    /// <param name="sourceMessage">The original message parameter name.</param>
    /// <param name="targetMessage">The target <c>ValidateAdditional</c> message parameter name.</param>
    /// <param name="sourceFailures">The original failure-list local name.</param>
    /// <param name="targetFailures">The target <c>ValidateAdditional</c> failures parameter name.</param>
    /// <param name="normalized">The updated statements.</param>
    /// <param name="error">The skip reason when renaming would collide with an existing identifier.</param>
    /// <returns>True when renaming succeeded or was unnecessary.</returns>
    static bool TryNormalizeParameterNames(
        IReadOnlyList<StatementSyntax> statements,
        string sourceMessage,
        string targetMessage,
        string sourceFailures,
        string targetFailures,
        out List<StatementSyntax> normalized,
        out string? error)
    {
        var renameMessage = !string.Equals(sourceMessage, targetMessage, StringComparison.Ordinal);
        var renameFailures = !string.Equals(sourceFailures, targetFailures, StringComparison.Ordinal);

        if (!renameMessage && !renameFailures)
        {
            normalized = [.. statements];
            error = null;
            return true;
        }

        foreach (var statement in statements)
        {
            var declared = DeclaredInsideOf(statement);

            foreach (var parameter in statement.DescendantNodes().OfType<ParameterSyntax>())
            {
                declared.Add(parameter.Identifier.ValueText);
            }

            foreach (var catchDecl in statement.DescendantNodes().OfType<CatchDeclarationSyntax>())
            {
                if (catchDecl.Identifier.ValueText is { Length: > 0 } catchName)
                {
                    declared.Add(catchName);
                }
            }

            var roots = ValueRootsOf(statement);

            if (renameMessage && (declared.Contains(targetMessage) || roots.Contains(targetMessage)))
            {
                normalized = [];
                error = $"skipped because renaming '{sourceMessage}' to '{targetMessage}' collides with an existing '{targetMessage}' identifier.";
                return false;
            }

            if (renameFailures && (declared.Contains(targetFailures) || roots.Contains(targetFailures)))
            {
                normalized = [];
                error = $"skipped because renaming '{sourceFailures}' to '{targetFailures}' collides with an existing '{targetFailures}' identifier.";
                return false;
            }
        }

        var renamer = new ParameterReferenceRenamer(
            renameMessage ? sourceMessage : null,
            targetMessage,
            renameFailures ? sourceFailures : null,
            targetFailures);

        normalized = statements.Select(statement => (StatementSyntax)renamer.Visit(statement)).ToList();
        error = null;
        return true;
    }

    /// <summary>Returns all <see cref="ReturnStatementSyntax"/> nodes directly owned by <paramref name="node"/> (excluding nested functions and lambdas).</summary>
    /// <param name="node">The root syntax node.</param>
    /// <returns>The owned return statements.</returns>
    static IEnumerable<ReturnStatementSyntax> OwnReturnStatements(SyntaxNode node)
    {
        foreach (var child in node.ChildNodes())
        {
            if (child is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)
            {
                continue;
            }

            if (child is ReturnStatementSyntax returnStmt)
            {
                yield return returnStmt;
            }

            foreach (var nested in OwnReturnStatements(child))
            {
                yield return nested;
            }
        }
    }

    /// <summary>Unwraps <c>Task.FromResult(x)</c> to <c>x</c>, or returns the expression unchanged.</summary>
    /// <param name="expression">The expression to unwrap.</param>
    /// <returns>The inner expression.</returns>
    static ExpressionSyntax UnwrapTaskFromResult(ExpressionSyntax expression)
    {
        var current = expression is ParenthesizedExpressionSyntax paren ? paren.Expression : expression;

        if (current is InvocationExpressionSyntax
            {
                Expression: MemberAccessExpressionSyntax
                {
                    Expression: IdentifierNameSyntax { Identifier.ValueText: "Task" },
                    Name.Identifier.ValueText: "FromResult",
                },
                ArgumentList.Arguments.Count: 1,
            } invocation)
        {
            return invocation.ArgumentList.Arguments[0].Expression;
        }

        return current;
    }

    /// <summary>Whether <paramref name="expression"/> is <c>Validity.Valid</c>.</summary>
    /// <param name="expression">The expression to test.</param>
    /// <returns>True when it reads <c>Validity.Valid</c>.</returns>
    static bool IsValidityValid(ExpressionSyntax expression) =>
        expression is MemberAccessExpressionSyntax
        {
            Expression: IdentifierNameSyntax { Identifier.ValueText: "Validity" },
            Name.Identifier.ValueText: "Valid",
        };

    /// <summary>Extracts the single argument of <c>Validity.Invalid(arg)</c> when present.</summary>
    /// <param name="expression">The expression to inspect.</param>
    /// <param name="argument">The argument expression.</param>
    /// <returns>True when the expression is <c>Validity.Invalid(arg)</c>.</returns>
    static bool TryExtractValidityInvalidArg(ExpressionSyntax expression, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out ExpressionSyntax? argument)
    {
        if (expression is InvocationExpressionSyntax
            {
                Expression: MemberAccessExpressionSyntax
                {
                    Expression: IdentifierNameSyntax { Identifier.ValueText: "Validity" },
                    Name.Identifier.ValueText: "Invalid",
                },
                ArgumentList.Arguments.Count: 1,
            } invocation)
        {
            argument = invocation.ArgumentList.Arguments[0].Expression;
            return true;
        }

        argument = null;
        return false;
    }

    /// <summary>Builds the <c>ValidateAdditional</c> implementation from the kept statements.</summary>
    /// <param name="validateAsync">The original method, for the message parameter type.</param>
    /// <param name="messageName">The message parameter name.</param>
    /// <param name="failuresName">The failure list parameter name.</param>
    /// <param name="failuresTypeText">The failure list parameter type text.</param>
    /// <param name="statements">The transformed custom statements.</param>
    /// <returns>The companion method declaration.</returns>
    MethodDeclarationSyntax ValidateAdditionalOf(
        MethodDeclarationSyntax validateAsync,
        string messageName,
        string failuresName,
        string failuresTypeText,
        IReadOnlyList<StatementSyntax> statements)
    {
        var messageParameter = validateAsync.ParameterList.Parameters[0];
        var message = SyntaxFactory.Parameter(
            SyntaxFactory.Identifier(messageName))
            .WithType(SyntaxFactory.ParseTypeName(messageParameter.Type!.ToString()).WithTrailingTrivia(SyntaxFactory.Space));
        var failures = SyntaxFactory.Parameter(
            SyntaxFactory.Identifier(failuresName))
            .WithType(SyntaxFactory.ParseTypeName(failuresTypeText).WithTrailingTrivia(SyntaxFactory.Space));
        var openBrace = SyntaxFactory.Token(SyntaxKind.OpenBraceToken)
            .WithTrailingTrivia(SyntaxFactory.EndOfLine(newline));
        var closeBrace = SyntaxFactory.Token(SyntaxKind.CloseBraceToken)
            .WithLeadingTrivia(SyntaxFactory.EndOfLine(newline), SyntaxFactory.Whitespace("    "));
        var first = SyntaxFactory.List(statements.Select((statement, index) => index == 0
            ? statement.WithLeadingTrivia(statement.GetLeadingTrivia().Where(trivia => !trivia.IsKind(SyntaxKind.EndOfLineTrivia)))
            : statement));
        var body = SyntaxFactory.Block(openBrace, first, closeBrace);
        var method = SyntaxFactory.MethodDeclaration(
                SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.VoidKeyword).WithTrailingTrivia(SyntaxFactory.Space)),
                "ValidateAdditional")
            .WithModifiers(SyntaxFactory.TokenList(SyntaxFactory.Token(SyntaxKind.PartialKeyword).WithTrailingTrivia(SyntaxFactory.Space)))
            .WithParameterList(SyntaxFactory.ParameterList(SyntaxFactory.SeparatedList<ParameterSyntax>(
                [message, failures],
                [SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(SyntaxFactory.Space)])))
            .WithBody(body);
        return method.WithLeadingTrivia(
            SyntaxFactory.EndOfLine(newline),
            SyntaxFactory.Whitespace("    "));
    }

    /// <summary>Rewrites method-level return statements safely, adding inline failures before returning and refusing unsafe conversions.</summary>
    sealed class SafeReturnRewriter : CSharpSyntaxRewriter
    {
        /// <summary>The failure list local name.</summary>
        readonly string failuresName;

        /// <summary>The newline sequence to format added blocks with.</summary>
        readonly string newline;

        /// <summary>Initializes a new instance of the <see cref="SafeReturnRewriter"/> class.</summary>
        /// <param name="failuresName">The failure list local name.</param>
        /// <param name="newline">The newline sequence to format added blocks with.</param>
        public SafeReturnRewriter(string failuresName, string newline)
        {
            this.failuresName = failuresName;
            this.newline = newline;
        }

        /// <summary>Gets the skip reason when a return statement cannot be converted safely.</summary>
        public string? SkipReason { get; private set; }

        /// <inheritdoc />
        public override SyntaxNode? VisitAnonymousMethodExpression(AnonymousMethodExpressionSyntax node) => node;

        /// <inheritdoc />
        public override SyntaxNode? VisitSimpleLambdaExpression(SimpleLambdaExpressionSyntax node) => node;

        /// <inheritdoc />
        public override SyntaxNode? VisitParenthesizedLambdaExpression(ParenthesizedLambdaExpressionSyntax node) => node;

        /// <inheritdoc />
        public override SyntaxNode? VisitLocalFunctionStatement(LocalFunctionStatementSyntax node) => node;

        /// <inheritdoc />
        public override SyntaxNode? VisitBlock(BlockSyntax node)
        {
            var statements = new List<StatementSyntax>();

            foreach (var statement in node.Statements)
            {
                if (statement is ReturnStatementSyntax returnStmt)
                {
                    if (!TryExpandReturn(returnStmt, node, out var expanded))
                    {
                        return node;
                    }

                    statements.AddRange(expanded);
                }
                else
                {
                    var visited = (StatementSyntax?)Visit(statement);

                    if (SkipReason is not null)
                    {
                        return node;
                    }

                    if (visited is not null)
                    {
                        statements.Add(visited);
                    }
                }
            }

            return node.WithStatements(SyntaxFactory.List(statements));
        }

        /// <inheritdoc />
        public override SyntaxNode? VisitReturnStatement(ReturnStatementSyntax node)
        {
            if (!TryExpandReturn(node, node.Parent, out var expanded))
            {
                return node;
            }

            if (expanded.Count == 1)
            {
                return expanded[0];
            }

            var indent = IndentOf(node);
            var openBrace = SyntaxFactory.Token(SyntaxKind.OpenBraceToken)
                .WithLeadingTrivia(SyntaxFactory.Whitespace(indent))
                .WithTrailingTrivia(SyntaxFactory.EndOfLine(newline));
            var closeBrace = SyntaxFactory.Token(SyntaxKind.CloseBraceToken)
                .WithLeadingTrivia(SyntaxFactory.Whitespace(indent))
                .WithTrailingTrivia(node.GetTrailingTrivia());
            var innerIndent = indent + "    ";
            var indented = expanded.Select(stmt =>
                stmt.WithLeadingTrivia(SyntaxFactory.Whitespace(innerIndent))
                    .WithTrailingTrivia(SyntaxFactory.EndOfLine(newline)));

            return SyntaxFactory.Block(openBrace, SyntaxFactory.List(indented), closeBrace);
        }

        /// <summary>Expands a method-level return statement into failure-list additions and a void return when safe.</summary>
        /// <param name="returnStmt">The return statement to convert.</param>
        /// <param name="parent">The enclosing syntax node.</param>
        /// <param name="expanded">The expanded statements on success.</param>
        /// <returns>True when the return statement was safely converted.</returns>
        bool TryExpandReturn(ReturnStatementSyntax returnStmt, SyntaxNode? parent, out List<StatementSyntax> expanded)
        {
            expanded = [];

            if (returnStmt.Expression is null)
            {
                SkipReason = "skipped because ValidateAsync contains a bare return statement.";
                return false;
            }

            var inner = UnwrapTaskFromResult(returnStmt.Expression);

            if (IsValidityValid(inner))
            {
                expanded.Add(SyntaxFactory.ReturnStatement()
                    .WithLeadingTrivia(returnStmt.GetLeadingTrivia())
                    .WithTrailingTrivia(returnStmt.GetTrailingTrivia()));
                return true;
            }

            if (!TryExtractValidityInvalidArg(inner, out var invalidArg))
            {
                SkipReason = "skipped because a custom check returns a value that cannot be converted to ValidateAdditional.";
                return false;
            }

            if (invalidArg is IdentifierNameSyntax id
                && string.Equals(id.Identifier.ValueText, failuresName, StringComparison.Ordinal))
            {
                if (!HasPriorFailureMutation(returnStmt, parent))
                {
                    SkipReason = $"skipped because return Validity.Invalid({failuresName}) appears without adding failures to '{failuresName}'.";
                    return false;
                }

                expanded.Add(SyntaxFactory.ReturnStatement()
                    .WithLeadingTrivia(returnStmt.GetLeadingTrivia())
                    .WithTrailingTrivia(returnStmt.GetTrailingTrivia()));
                return true;
            }

            if (TryExtractFailureExpressions(invalidArg, out var failureExpressions))
            {
                var leading = returnStmt.GetLeadingTrivia();
                var trailing = returnStmt.GetTrailingTrivia();
                var lineTrailing = trailing.Any(t => t.IsKind(SyntaxKind.EndOfLineTrivia))
                    ? trailing
                    : SyntaxFactory.TriviaList(SyntaxFactory.EndOfLine(newline));
                var indent = SyntaxFactory.Whitespace(IndentOf(returnStmt));

                for (var index = 0; index < failureExpressions.Count; index++)
                {
                    var addCall = SyntaxFactory.ExpressionStatement(
                            SyntaxFactory.InvocationExpression(
                                SyntaxFactory.MemberAccessExpression(
                                    SyntaxKind.SimpleMemberAccessExpression,
                                    SyntaxFactory.IdentifierName(failuresName),
                                    SyntaxFactory.IdentifierName("Add")))
                            .WithArgumentList(SyntaxFactory.ArgumentList(SyntaxFactory.SingletonSeparatedList(
                                SyntaxFactory.Argument(failureExpressions[index].WithoutTrivia())))))
                        .WithLeadingTrivia(index == 0 ? leading : SyntaxFactory.TriviaList(indent))
                        .WithTrailingTrivia(lineTrailing);
                    expanded.Add(addCall);
                }

                expanded.Add(SyntaxFactory.ReturnStatement()
                    .WithLeadingTrivia(indent)
                    .WithTrailingTrivia(trailing));
                return true;
            }

            SkipReason = "skipped because Validity.Invalid uses an expression that cannot be safely appended to failures.";
            return false;
        }

        /// <summary>Checks whether <see cref="failuresName"/> has a prior <c>Add</c>, <c>AddRange</c>, or <c>Insert</c> call before <paramref name="returnStmt"/>.</summary>
        /// <param name="returnStmt">The return statement being inspected.</param>
        /// <param name="parent">The enclosing block or statement.</param>
        /// <returns>True when failures were mutated earlier in the method.</returns>
        bool HasPriorFailureMutation(ReturnStatementSyntax returnStmt, SyntaxNode? parent)
        {
            if (parent is BlockSyntax block)
            {
                foreach (var stmt in block.Statements)
                {
                    if (stmt == returnStmt)
                    {
                        break;
                    }

                    if (MutatesFailures(stmt))
                    {
                        return true;
                    }
                }
            }

            foreach (var ancestor in returnStmt.Ancestors().OfType<BlockSyntax>())
            {
                foreach (var stmt in ancestor.Statements)
                {
                    if (stmt.SpanStart >= returnStmt.SpanStart)
                    {
                        break;
                    }

                    if (MutatesFailures(stmt))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Whether <paramref name="node"/> mutates the failure list via <c>Add</c>, <c>AddRange</c>, or <c>Insert</c>.</summary>
        /// <param name="node">The syntax node to inspect.</param>
        /// <returns>True when a mutation invocation appears.</returns>
        bool MutatesFailures(SyntaxNode node) =>
            node.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(invocation =>
                invocation.Expression is MemberAccessExpressionSyntax
                {
                    Expression: IdentifierNameSyntax receiver,
                    Name.Identifier.ValueText: "Add" or "AddRange" or "Insert",
                }
                && string.Equals(receiver.Identifier.ValueText, failuresName, StringComparison.Ordinal));

        /// <summary>Extracts individual failure expressions from a single <c>ValidationFailure</c> creation or collection literal.</summary>
        /// <param name="arg">The argument passed to <c>Validity.Invalid</c>.</param>
        /// <param name="expressions">The extracted failure creation expressions.</param>
        /// <returns>True when all failure expressions could be extracted.</returns>
        static bool TryExtractFailureExpressions(ExpressionSyntax arg, out List<ExpressionSyntax> expressions)
        {
            expressions = [];

            if (arg is ImplicitObjectCreationExpressionSyntax
                || (arg is ObjectCreationExpressionSyntax creation && SimpleNameOf(creation.Type) == "ValidationFailure"))
            {
                expressions.Add(arg);
                return true;
            }

            if (arg is CollectionExpressionSyntax collection && collection.Elements.Count > 0)
            {
                foreach (var element in collection.Elements)
                {
                    if (element is not ExpressionElementSyntax exprElem)
                    {
                        return false;
                    }

                    expressions.Add(exprElem.Expression);
                }

                return true;
            }

            if (arg is ArrayCreationExpressionSyntax { Initializer: { Expressions.Count: > 0 } arrayInit })
            {
                expressions.AddRange(arrayInit.Expressions);
                return true;
            }

            if (arg is ImplicitArrayCreationExpressionSyntax { Initializer.Expressions.Count: > 0 } implicitArrayInit)
            {
                expressions.AddRange(implicitArrayInit.Initializer.Expressions);
                return true;
            }

            return false;
        }

        /// <summary>Returns the leading whitespace indentation of <paramref name="node"/>.</summary>
        /// <param name="node">The syntax node.</param>
        /// <returns>The indentation whitespace string.</returns>
        static string IndentOf(SyntaxNode node)
        {
            foreach (var trivia in node.GetLeadingTrivia().Reverse())
            {
                if (trivia.IsKind(SyntaxKind.WhitespaceTrivia))
                {
                    return trivia.ToString();
                }
            }

            return "            ";
        }
    }

    /// <summary>Renames parameter and failure-list identifier references inside kept statements.</summary>
    sealed class ParameterReferenceRenamer : CSharpSyntaxRewriter
    {
        /// <summary>The original message parameter name, or null when no message rename applies.</summary>
        readonly string? sourceMessage;

        /// <summary>The target message parameter name.</summary>
        readonly string targetMessage;

        /// <summary>The original failures variable name, or null when no failures rename applies.</summary>
        readonly string? sourceFailures;

        /// <summary>The target failures parameter name.</summary>
        readonly string targetFailures;

        /// <summary>Initializes a new instance of the <see cref="ParameterReferenceRenamer"/> class.</summary>
        /// <param name="sourceMessage">The original message parameter name, or null when unchanged.</param>
        /// <param name="targetMessage">The target message parameter name.</param>
        /// <param name="sourceFailures">The original failures variable name, or null when unchanged.</param>
        /// <param name="targetFailures">The target failures parameter name.</param>
        public ParameterReferenceRenamer(string? sourceMessage, string targetMessage, string? sourceFailures, string targetFailures)
        {
            this.sourceMessage = sourceMessage;
            this.targetMessage = targetMessage;
            this.sourceFailures = sourceFailures;
            this.targetFailures = targetFailures;
        }

        /// <inheritdoc />
        public override SyntaxNode? VisitIdentifierName(IdentifierNameSyntax node)
        {
            if (IsMemberName(node)
                || IsTypeName(node)
                || node.Parent is NameColonSyntax { Name: var colonName } && colonName == node
                || node.Parent is MemberBindingExpressionSyntax { Name: var bindingName } && bindingName == node
                || node.Parent is AliasQualifiedNameSyntax { Name: var aliasName } && aliasName == node)
            {
                return base.VisitIdentifierName(node);
            }

            var text = node.Identifier.ValueText;

            if (sourceMessage is not null && string.Equals(text, sourceMessage, StringComparison.Ordinal))
            {
                return node.WithIdentifier(SyntaxFactory.Identifier(targetMessage).WithTriviaFrom(node.Identifier));
            }

            if (sourceFailures is not null && string.Equals(text, sourceFailures, StringComparison.Ordinal))
            {
                return node.WithIdentifier(SyntaxFactory.Identifier(targetFailures).WithTriviaFrom(node.Identifier));
            }

            return base.VisitIdentifierName(node);
        }
    }
}
