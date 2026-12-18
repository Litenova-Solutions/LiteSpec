using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Fix;

/// <summary>
///     The <c>--extract-audit-hooks</c> codemod: moves inline audit calls of one command handler,
///     statements whose expression chains <c>WithProperty</c> calls on an audit receiver named
///     <c>_audit</c>, <c>_auditScope</c>, <c>audit</c> or <c>auditScope</c>, into a thin
///     <c>partial void ConfigureAudit</c> companion implementation, and replaces them in
///     <c>HandleAsync</c> with one <c>ConfigureAudit(command, aggregate, audit)</c> call plus the
///     <c>partial void ConfigureAudit</c> declaration the generated handler also carries, so the
///     companion keeps compiling whichever part declares the method. The message type comes from
///     the <c>ICommandHandler</c> contract; the aggregate variable is the loaded or created local
///     the audit calls or the act reads, typed by its declaration or, for a <c>var</c> local, by
///     the repository field its type names. A handler is skipped when a moved call reads a local
///     other than the message and the aggregate, when the audit receiver is not typed
///     <c>IAuditScope</c>, or when a <c>ConfigureAudit</c> hook already exists. The companion file
///     text reuses the handler file namespace and usings with the receiver renamed to the
///     <c>auditScope</c> parameter.
/// </summary>
/// <follows>litespec/core/designing#automate-every-deterministic-step-from-init-to-release-gate</follows>
sealed class ExtractAuditHooksRewriter : CSharpSyntaxRewriter
{
    /// <summary>The identifier names that may receive the audit scope.</summary>
    static readonly HashSet<string> AuditReceiverNames = new(StringComparer.Ordinal)
    {
        "_audit",
        "_auditScope",
        "audit",
        "auditScope",
    };

    /// <summary>The line ending new lines use: the source ending, or LF.</summary>
    readonly string newline;

    /// <summary>Initializes a new instance of the <see cref="ExtractAuditHooksRewriter"/> class.</summary>
    /// <param name="newline">The line ending to write.</param>
    public ExtractAuditHooksRewriter(string newline = "\n") => this.newline = newline;

    /// <summary>Gets the number of handlers this rewriter extracted.</summary>
    public int ExtractedCount { get; private set; }

    /// <summary>Gets the per-handler skip reasons, in tree order.</summary>
    public List<string> SkippedReasons { get; } = [];

    /// <summary>Gets the companion file text produced for the single extracted handler, or null.</summary>
    public string? CompanionText { get; private set; }

    /// <summary>Gets the extracted handler class simple name, or null.</summary>
    public string? HandlerClassName { get; private set; }

    /// <summary>Rewrites one source text and its companion.</summary>
    /// <param name="source">The C# source text.</param>
    /// <param name="skippedReasons">Receives the skip reasons when the caller asks for them.</param>
    /// <returns>The rewritten source text and the companion text, or null companion text when nothing extracted.</returns>
    public static (string Text, string? CompanionText, string? HandlerClassName) Rewrite(
        string source,
        List<string>? skippedReasons = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        var tree = CSharpSyntaxTree.ParseText(source);
        var rewriter = new ExtractAuditHooksRewriter(source.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n");
        var rewritten = rewriter.Visit(tree.GetRoot()).ToString();
        skippedReasons?.AddRange(rewriter.SkippedReasons);
        return (rewritten, rewriter.CompanionText, rewriter.HandlerClassName);
    }

    /// <summary>Extracts the audit calls of one command handler class.</summary>
    /// <param name="node">The class declaration.</param>
    /// <returns>The rewritten class, or the original when it does not extract.</returns>
    public override SyntaxNode VisitClassDeclaration(ClassDeclarationSyntax node)
    {
        if (node.Parent is TypeDeclarationSyntax
            || MessageTypeOf(node) is not { } messageType
            || node.Members.OfType<MethodDeclarationSyntax>().FirstOrDefault(
                method => method.Identifier.ValueText == "HandleAsync") is not { Body: { } body } handleAsync
            || handleAsync.ParameterList.Parameters.Count == 0)
        {
            return base.VisitClassDeclaration(node) ?? node;
        }

        var className = node.Identifier.ValueText;

        if (node.Members.OfType<MethodDeclarationSyntax>().Any(
                method => method.Identifier.ValueText == "ConfigureAudit"))
        {
            SkippedReasons.Add($"{className}: skipped because ConfigureAudit already exists.");
            return base.VisitClassDeclaration(node) ?? node;
        }

        var moved = body.Statements.Where(statement => AuditCallOf(statement) is not null).ToList();

        if (moved.Count == 0)
        {
            return base.VisitClassDeclaration(node) ?? node;
        }

        var receiverName = AuditCallOf(moved[0])!.RootName;

        if (AuditFieldTypeOf(node, receiverName) is not ("IAuditScope" or null))
        {
            SkippedReasons.Add($"{className}: skipped because the audit receiver is not typed IAuditScope.");
            return base.VisitClassDeclaration(node) ?? node;
        }

        var messageName = handleAsync.ParameterList.Parameters[0].Identifier.ValueText;

        if (AggregateOf(node, handleAsync, moved) is not { } aggregate)
        {
            SkippedReasons.Add($"{className}: skipped because no aggregate local could be identified.");
            return base.VisitClassDeclaration(node) ?? node;
        }

        if (ReadsUnmovedLocal(node, handleAsync, moved, messageName, aggregate.Name, receiverName))
        {
            SkippedReasons.Add($"{className}: skipped because an audit call reads a local other than the message and the aggregate.");
            return base.VisitClassDeclaration(node) ?? node;
        }

        var callStatements = new List<StatementSyntax>(body.Statements.Count - moved.Count + 1);
        var callInserted = false;

        foreach (var statement in body.Statements)
        {
            if (moved.Contains(statement))
            {
                if (!callInserted)
                {
                    callStatements.Add(callOf(statement, messageName, aggregate.Name, receiverName));
                    callInserted = true;
                }

                continue;
            }

            callStatements.Add(statement);
        }

        var newBody = body.WithStatements(SyntaxFactory.List(callStatements));
        var newHandle = handleAsync.WithBody(newBody);
        var members = SyntaxFactory.List(node.Members
            .Select(member => member == handleAsync ? newHandle : member))
            .Add(DeclarationOf(messageType, messageName, aggregate));

        // The companion reuses this class access and statements; render it from the original tree facts.
        CompanionText = RenderCompanion(node, messageType, messageName, aggregate, receiverName, moved);
        HandlerClassName = className;
        ExtractedCount++;

        var result = node.WithMembers(members);

        if (!result.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword)))
        {
            result = result.WithModifiers(result.Modifiers.Add(SyntaxFactory.Token(SyntaxKind.PartialKeyword).WithTrailingTrivia(SyntaxFactory.Space)));
        }

        return (ClassDeclarationSyntax)result.ReplaceToken(result.CloseBraceToken, result.CloseBraceToken.WithLeadingTrivia(SyntaxFactory.EndOfLine(newline)));

        ExpressionStatementSyntax callOf(StatementSyntax at, string message, string aggregateName, string receiver) =>
            SyntaxFactory.ExpressionStatement(
                    SyntaxFactory.InvocationExpression(
                        SyntaxFactory.IdentifierName("ConfigureAudit"),
                        SyntaxFactory.ArgumentList(SyntaxFactory.SeparatedList<ArgumentSyntax>(
                            [
                                SyntaxFactory.Argument(SyntaxFactory.IdentifierName(message)),
                                SyntaxFactory.Argument(SyntaxFactory.IdentifierName(aggregateName)),
                                SyntaxFactory.Argument(SyntaxFactory.IdentifierName(receiver)),
                            ],
                            [
                                SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(SyntaxFactory.Space),
                                SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(SyntaxFactory.Space),
                            ]))))
                .WithLeadingTrivia(at.GetLeadingTrivia())
                .WithTrailingTrivia(SyntaxFactory.EndOfLine(newline));
    }

    /// <summary>Whether a compilation unit gained a declaration that needs the auditing using, adding it when absent.</summary>
    /// <param name="node">The compilation unit.</param>
    /// <returns>The unit with the using added when needed.</returns>
    public override SyntaxNode VisitCompilationUnit(CompilationUnitSyntax node)
    {
        var visited = (CompilationUnitSyntax?)base.VisitCompilationUnit(node) ?? node;

        if (ExtractedCount == 0
            || visited.Usings.Any(usingDirective => usingDirective.Name is not null && usingDirective.Name.ToString().Contains("Auditing", StringComparison.Ordinal)))
        {
            return visited;
        }

        return visited.WithUsings(visited.Usings.Add(
            SyntaxFactory.UsingDirective(SyntaxFactory.ParseName("LiteBus.Auditing.Abstractions"))
                .WithTrailingTrivia(SyntaxFactory.EndOfLine(newline))));
    }

    /// <summary>The aggregate local and type facts of one handler.</summary>
    /// <param name="Name">The aggregate local name.</param>
    /// <param name="TypeText">The aggregate type as written or inferred.</param>
    sealed record AggregateInfo(string Name, string TypeText);

    /// <summary>The audit chain facts of one statement.</summary>
    /// <param name="RootName">The audit receiver identifier name.</param>
    sealed record AuditCall(string RootName);

    /// <summary>The message type written by the handler contract, or null.</summary>
    /// <param name="node">The class declaration.</param>
    /// <returns>The message type text.</returns>
    static string? MessageTypeOf(ClassDeclarationSyntax node)
    {
        if (node.BaseList is null)
        {
            return null;
        }

        foreach (var baseType in node.BaseList.Types)
        {
            var generic = baseType.Type switch
            {
                GenericNameSyntax direct => direct,
                QualifiedNameSyntax { Right: GenericNameSyntax qualified } => qualified,
                _ => null,
            };

            if (generic is { Identifier.ValueText: "ICommandHandler" }
                && generic.TypeArgumentList.Arguments.Count == 2)
            {
                return generic.TypeArgumentList.Arguments[0].ToString();
            }
        }

        return null;
    }

    /// <summary>The audit call facts of a statement, or null when it is not an audit call.</summary>
    /// <param name="statement">The statement.</param>
    /// <returns>The facts, or null.</returns>
    static AuditCall? AuditCallOf(StatementSyntax statement)
    {
        if (statement is not ExpressionStatementSyntax { Expression: InvocationExpressionSyntax invocation }
            || !ChainCallsWithProperty(invocation))
        {
            return null;
        }

        return RootIdentifierOf(invocation) is { } root && AuditReceiverNames.Contains(root)
            ? new AuditCall(root)
            : null;
    }

    /// <summary>Whether an invocation chain calls <c>WithProperty</c>.</summary>
    /// <param name="invocation">The outermost invocation.</param>
    /// <returns>True when any link is named <c>WithProperty</c>.</returns>
    static bool ChainCallsWithProperty(InvocationExpressionSyntax invocation)
    {
        for (ExpressionSyntax? current = invocation; current is InvocationExpressionSyntax link;)
        {
            if (link.Expression is MemberAccessExpressionSyntax member)
            {
                if (member.Name.Identifier.ValueText == "WithProperty")
                {
                    return true;
                }

                current = member.Expression;
            }
            else
            {
                return false;
            }
        }

        return false;
    }

    /// <summary>The root identifier of an invocation chain, or null.</summary>
    /// <param name="invocation">The outermost invocation.</param>
    /// <returns>The root identifier name.</returns>
    static string? RootIdentifierOf(InvocationExpressionSyntax invocation)
    {
        ExpressionSyntax current = invocation;

        while (current is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member })
        {
            current = member.Expression;
        }

        return current is IdentifierNameSyntax identifier ? identifier.Identifier.ValueText : null;
    }

    /// <summary>The declared type of the audit receiver field, or null when no field declares it.</summary>
    /// <param name="node">The class declaration.</param>
    /// <param name="receiverName">The receiver identifier name.</param>
    /// <returns>The field type simple name, or null.</returns>
    static string? AuditFieldTypeOf(ClassDeclarationSyntax node, string receiverName)
    {
        foreach (var field in node.Members.OfType<FieldDeclarationSyntax>())
        {
            if (field.Declaration.Variables.Any(variable => variable.Identifier.ValueText == receiverName))
            {
                return SimpleNameOf(field.Declaration.Type);
            }
        }

        foreach (var property in node.Members.OfType<PropertyDeclarationSyntax>())
        {
            if (property.Identifier.ValueText == receiverName)
            {
                return SimpleNameOf(property.Type);
            }
        }

        return null;
    }

    /// <summary>Identifies the aggregate local of a handler: the act receiver local first, else the local the audit calls read.</summary>
    /// <param name="node">The class declaration.</param>
    /// <param name="handleAsync">The handler method.</param>
    /// <param name="moved">The audit statements.</param>
    /// <returns>The aggregate facts, or null.</returns>
    static AggregateInfo? AggregateOf(ClassDeclarationSyntax node, MethodDeclarationSyntax handleAsync, IReadOnlyList<StatementSyntax> moved)
    {
        var locals = handleAsync.Body!.Statements
            .OfType<LocalDeclarationStatementSyntax>()
            .SelectMany(local => local.Declaration.Variables.Select(variable => (Local: local, Variable: variable)))
            .ToList();

        if (locals.Count == 0)
        {
            return null;
        }

        var auditRoots = new HashSet<string>(StringComparer.Ordinal);
        foreach (var statement in moved)
        {
            auditRoots.UnionWith(ValueRootsOf(statement));
        }

        (LocalDeclarationStatementSyntax Local, VariableDeclaratorSyntax Variable)? chosen = null;

        foreach (var (local, variable) in locals)
        {
            var name = variable.Identifier.ValueText;

            if (handleAsync.Body!.Statements
                .Where(statement => !moved.Contains(statement))
                .SelectMany(statement => statement.DescendantNodes())
                .OfType<MemberAccessExpressionSyntax>()
                .Any(member => member.Expression is IdentifierNameSyntax { Identifier.ValueText: var root } && root == name))
            {
                chosen = (local, variable);
                break;
            }
        }

        chosen ??= locals
            .Where(candidate => auditRoots.Contains(candidate.Variable.Identifier.ValueText))
            .Select(candidate => ((LocalDeclarationStatementSyntax Local, VariableDeclaratorSyntax Variable)?)candidate)
            .FirstOrDefault();

        if (chosen is null)
        {
            return null;
        }

        var aggregateName = chosen.Value.Variable.Identifier.ValueText;
        var declaredType = chosen.Value.Local.Declaration.Type;

        if (declaredType is not IdentifierNameSyntax { Identifier.ValueText: "var" }
            && declaredType is not QualifiedNameSyntax { Right.Identifier.ValueText: "var" })
        {
            return new AggregateInfo(aggregateName, declaredType.ToString().Trim());
        }

        var pascal = char.ToUpperInvariant(aggregateName[0]) + aggregateName[1..];

        foreach (var field in node.Members.OfType<FieldDeclarationSyntax>())
        {
            var fieldType = SimpleNameOf(field.Declaration.Type);

            if (fieldType is not null
                && (string.Equals(fieldType, $"I{pascal}Repository", StringComparison.Ordinal)
                    || string.Equals(fieldType, $"{pascal}Repository", StringComparison.Ordinal)))
            {
                return new AggregateInfo(aggregateName, pascal);
            }
        }

        return new AggregateInfo(aggregateName, pascal);
    }

    /// <summary>Whether a moved statement reads a handler local other than the message and the aggregate.</summary>
    /// <param name="node">The class declaration.</param>
    /// <param name="handleAsync">The handler method.</param>
    /// <param name="moved">The audit statements.</param>
    /// <param name="messageName">The message parameter name.</param>
    /// <param name="aggregateName">The aggregate local name.</param>
    /// <param name="receiverName">The audit receiver name.</param>
    /// <returns>True when an unmoved local is read.</returns>
    static bool ReadsUnmovedLocal(
        ClassDeclarationSyntax node,
        MethodDeclarationSyntax handleAsync,
        IReadOnlyList<StatementSyntax> moved,
        string messageName,
        string aggregateName,
        string receiverName)
    {
        var locals = new HashSet<string>(StringComparer.Ordinal);

        foreach (var statement in handleAsync.Body!.Statements)
        {
            if (moved.Contains(statement))
            {
                continue;
            }

            foreach (var declarator in statement.DescendantNodes().OfType<VariableDeclaratorSyntax>())
            {
                locals.Add(declarator.Identifier.ValueText);
            }
        }

        locals.Remove(messageName);
        locals.Remove(aggregateName);

        foreach (var parameter in handleAsync.ParameterList.Parameters.Skip(1))
        {
            locals.Add(parameter.Identifier.ValueText);
        }

        var members = new HashSet<string>(StringComparer.Ordinal);

        foreach (var field in node.Members.OfType<FieldDeclarationSyntax>())
        {
            foreach (var variable in field.Declaration.Variables)
            {
                members.Add(variable.Identifier.ValueText);
            }
        }

        foreach (var property in node.Members.OfType<PropertyDeclarationSyntax>())
        {
            members.Add(property.Identifier.ValueText);
        }

        foreach (var statement in moved)
        {
            foreach (var root in ValueRootsOf(statement))
            {
                if (locals.Contains(root) && !members.Contains(root))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The value roots of a syntax node, excluding member names and type names.</summary>
    /// <param name="node">The syntax node.</param>
    /// <returns>The root identifier names.</returns>
    static HashSet<string> ValueRootsOf(SyntaxNode node)
    {
        var roots = new HashSet<string>(StringComparer.Ordinal);

        foreach (var identifier in node.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (identifier.Parent is MemberAccessExpressionSyntax member && member.Name == identifier)
            {
                continue;
            }

            if (identifier.Parent is ObjectCreationExpressionSyntax creation && creation.Type == identifier)
            {
                continue;
            }

            roots.Add(identifier.Identifier.ValueText);
        }

        return roots;
    }

    /// <summary>Builds the <c>ConfigureAudit</c> declaration added to the handler class.</summary>
    /// <param name="messageType">The message type text.</param>
    /// <param name="messageName">The message parameter name.</param>
    /// <param name="aggregate">The aggregate facts.</param>
    /// <returns>The declaration method.</returns>
    MethodDeclarationSyntax DeclarationOf(string messageType, string messageName, AggregateInfo aggregate)
    {
        var command = SyntaxFactory.Parameter(SyntaxFactory.Identifier(messageName))
            .WithType(SyntaxFactory.ParseTypeName(messageType).WithTrailingTrivia(SyntaxFactory.Space));
        var aggregateParameter = SyntaxFactory.Parameter(SyntaxFactory.Identifier(aggregate.Name))
            .WithType(SyntaxFactory.ParseTypeName(aggregate.TypeText).WithTrailingTrivia(SyntaxFactory.Space));
        var scope = SyntaxFactory.Parameter(SyntaxFactory.Identifier("auditScope"))
            .WithType(SyntaxFactory.ParseTypeName("IAuditScope").WithTrailingTrivia(SyntaxFactory.Space));
        var method = SyntaxFactory.MethodDeclaration(
                SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.VoidKeyword).WithTrailingTrivia(SyntaxFactory.Space)),
                "ConfigureAudit")
            .WithModifiers(SyntaxFactory.TokenList(SyntaxFactory.Token(SyntaxKind.PartialKeyword).WithTrailingTrivia(SyntaxFactory.Space)))
            .WithParameterList(SyntaxFactory.ParameterList(
                SyntaxFactory.SeparatedList<ParameterSyntax>(
                    [command, aggregateParameter, scope],
                    [
                        SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(SyntaxFactory.Space),
                        SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(SyntaxFactory.Space),
                    ])))
            .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.SemicolonToken));
        return method.WithLeadingTrivia(
            SyntaxFactory.EndOfLine(newline),
            SyntaxFactory.Whitespace("    "));
    }

    /// <summary>Renders the companion file text for one extracted handler.</summary>
    /// <param name="node">The original class declaration.</param>
    /// <param name="messageType">The message type text.</param>
    /// <param name="messageName">The message parameter name.</param>
    /// <param name="aggregate">The aggregate facts.</param>
    /// <param name="receiverName">The original audit receiver name.</param>
    /// <param name="moved">The original audit statements.</param>
    /// <returns>The companion file text with the handler file line ending.</returns>
    string RenderCompanion(
        ClassDeclarationSyntax node,
        string messageType,
        string messageName,
        AggregateInfo aggregate,
        string receiverName,
        IReadOnlyList<StatementSyntax> moved)
    {
        var root = node.SyntaxTree.GetRoot();
        var unit = root as CompilationUnitSyntax;
        var lines = new List<string>();

        if (unit is not null)
        {
            foreach (var usingDirective in unit.Usings)
            {
                lines.Add(usingDirective.ToString());
            }

            if (lines.Count > 0)
            {
                lines.Add("");
            }
        }

        var namespaceName = NamespaceOf(node);
        var access = node.Modifiers.FirstOrDefault(modifier =>
            modifier.IsKind(SyntaxKind.PublicKeyword)
            || modifier.IsKind(SyntaxKind.InternalKeyword)
            || modifier.IsKind(SyntaxKind.PrivateKeyword)) is { } accessToken
            ? accessToken.Text + " "
            : "";
        var methodIndent = "    ";
        var bodyIndent = "        ";

        if (namespaceName is not null)
        {
            lines.Add($"namespace {namespaceName};");
            lines.Add("");
        }

        lines.Add($"{access}partial class {node.Identifier.ValueText}");
        lines.Add("{");
        lines.Add($"{methodIndent}partial void ConfigureAudit({messageType} {messageName}, {aggregate.TypeText} {aggregate.Name}, IAuditScope auditScope)");
        lines.Add($"{methodIndent}{{");

        foreach (var statement in moved)
        {
            var renamed = new AuditReceiverRewriter(receiverName).Visit(statement);
            var statementLines = renamed.WithoutLeadingTrivia().ToString().Split('\n');
            lines.Add(bodyIndent + statementLines[0].TrimEnd('\r'));
            lines.AddRange(statementLines.Skip(1).Select(line => line.TrimEnd('\r')));
        }

        lines.Add($"{methodIndent}}}");
        lines.Add("}");
        return string.Join(newline, lines) + newline;

        static string? NamespaceOf(ClassDeclarationSyntax declaration)
        {
            for (SyntaxNode? current = declaration.Parent; current is not null; current = current.Parent)
            {
                if (current is FileScopedNamespaceDeclarationSyntax fileScoped)
                {
                    return fileScoped.Name.ToString();
                }

                if (current is NamespaceDeclarationSyntax block)
                {
                    return block.Name.ToString();
                }
            }

            return null;
        }
    }

    /// <summary>The simple name of a written type syntax.</summary>
    /// <param name="type">The type syntax.</param>
    /// <returns>The simple name, or null.</returns>
    static string? SimpleNameOf(TypeSyntax type) => type switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        _ => null,
    };

    /// <summary>Renames the audit receiver root to the companion parameter name.</summary>
    /// <param name="receiverName">The original receiver name.</param>
    sealed class AuditReceiverRewriter(string receiverName) : CSharpSyntaxRewriter
    {
        /// <summary>Renames one receiver identifier.</summary>
        /// <param name="node">The identifier name.</param>
        /// <returns>The renamed identifier, or the original.</returns>
        public override SyntaxNode VisitIdentifierName(IdentifierNameSyntax node)
        {
            if (node.Identifier.ValueText == receiverName
                && node.Parent is MemberAccessExpressionSyntax member
                && member.Expression == node)
            {
                return node.WithIdentifier(SyntaxFactory.Identifier(node.Identifier.LeadingTrivia, "auditScope", node.Identifier.TrailingTrivia));
            }

            return base.VisitIdentifierName(node) ?? node;
        }
    }
}
