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
        var rewritten = rewriter.Visit(tree.GetRoot()).ToString();
        skippedReasons?.AddRange(rewriter.SkippedReasons);
        return rewritten;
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
        var kept = body.Statements
            .Where(statement => !(statement == body.Statements[^1] && statement is ReturnStatementSyntax)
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
        kept = body.Statements.Where(statement => kept.Contains(statement) || movedLocals.Contains(statement)).ToList();

        if (kept.Any(statement => statement.DescendantNodes().OfType<AwaitExpressionSyntax>().Any()))
        {
            SkippedReasons.Add($"{className}: skipped because a custom check awaits and ValidateAdditional is synchronous.");
            return base.VisitClassDeclaration(node) ?? node;
        }

        var transformed = kept
            .Select(statement => new ReturnVoidRewriter().Visit(statement))
            .Cast<StatementSyntax>()
            .ToList();
        var members = SyntaxFactory.List(node.Members.Where(member => member != validateAsync));

        if (transformed.Count > 0)
        {
            members = members.Add(ValidateAdditionalOf(validateAsync, context, transformed));
        }

        SplitCount++;
        var split = node
            .WithModifiers(PartialModifiersOf(node))
            .WithBaseList(null)
            .WithMembers(members);

        return transformed.Count > 0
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

    /// <summary>Whether a class is a validator by name or by its base contracts.</summary>
    /// <param name="node">The class declaration.</param>
    /// <returns>True when it validates a message.</returns>
    static bool IsValidatorClass(ClassDeclarationSyntax node)
    {
        if (node.Identifier.ValueText.EndsWith("Validator", StringComparison.Ordinal))
        {
            return true;
        }

        if (node.BaseList is null)
        {
            return false;
        }

        return node.BaseList.Types.Any(baseType =>
            SimpleNameOf(baseType.Type) is "ICommandValidator" or "IQueryValidator" or "IMessageValidator" or "IValidator");
    }

    /// <summary>The simple name of a written type syntax.</summary>
    /// <param name="type">The type syntax.</param>
    /// <returns>The simple name, or null when generic or complex.</returns>
    static string? SimpleNameOf(TypeSyntax type) => type switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        _ => null,
    };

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

    /// <summary>Builds the <c>ValidateAdditional</c> implementation from the kept statements.</summary>
    /// <param name="validateAsync">The original method, for the message parameter type.</param>
    /// <param name="context">The method context.</param>
    /// <param name="statements">The transformed custom statements.</param>
    /// <returns>The companion method declaration.</returns>
    MethodDeclarationSyntax ValidateAdditionalOf(
        MethodDeclarationSyntax validateAsync,
        Context context,
        IReadOnlyList<StatementSyntax> statements)
    {
        var messageParameter = validateAsync.ParameterList.Parameters[0];
        var message = SyntaxFactory.Parameter(
            SyntaxFactory.Identifier(context.MessageName))
            .WithType(SyntaxFactory.ParseTypeName(messageParameter.Type!.ToString()).WithTrailingTrivia(SyntaxFactory.Space));
        var failures = SyntaxFactory.Parameter(
            SyntaxFactory.Identifier(context.FailuresName))
            .WithType(SyntaxFactory.ParseTypeName(context.FailuresTypeText).WithTrailingTrivia(SyntaxFactory.Space));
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

    /// <summary>Rewrites every return statement to a plain return, as the void companion needs.</summary>
    sealed class ReturnVoidRewriter : CSharpSyntaxRewriter
    {
        /// <summary>Rewrites one return statement to a plain return.</summary>
        /// <param name="node">The return statement.</param>
        /// <returns>The plain return with the original leading trivia.</returns>
        public override SyntaxNode VisitReturnStatement(ReturnStatementSyntax node) =>
            SyntaxFactory.ReturnStatement()
                .WithLeadingTrivia(node.GetLeadingTrivia())
                .WithTrailingTrivia(node.GetTrailingTrivia());
    }
}
