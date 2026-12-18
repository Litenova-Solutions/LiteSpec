using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Fix;

/// <summary>
///     The <c>--partialize-repositories</c> codemod: makes each concrete repository class
///     <c>partial</c> so the generated repository takes over its standard CRUD methods, deletes
///     only the standard methods whose bodies match the standard load, stage and erase patterns,
///     and renames the class when the project sync targets configure a different class prefix.
///     The standard names are <c>GetByIdAsync</c>, <c>FindByIdAsync</c>, <c>Store</c>,
///     <c>Remove</c>, <c>StoreAll</c> and <c>EraseWorkspaceAsync</c>. A method with one of those
///     names whose body calls anything else, such as a custom query over the session or the set,
///     is custom and stays verbatim, as do custom query methods under any other name. A rename
///     replaces the configured prefix: an explicit configured prefix adds to or replaces a
///     <c>Marten</c> or <c>EfCore</c> prefix, an empty configured prefix strips it, and a target
///     that declares no prefix never renames by itself. Renames also rewrite same-named type
///     references in the scanned files.
/// </summary>
/// <follows>litespec/core/designing#automate-every-deterministic-step-from-init-to-release-gate</follows>
sealed class PartializeRepositoriesRewriter : CSharpSyntaxRewriter
{
    /// <summary>The standard CRUD method names the generated repositories own.</summary>
    static readonly HashSet<string> StandardMethodNames = new(StringComparer.Ordinal)
    {
        "GetByIdAsync",
        "FindByIdAsync",
        "Store",
        "Remove",
        "StoreAll",
        "EraseWorkspaceAsync",
    };

    /// <summary>The delegate call names each standard method may use.</summary>
    static readonly Dictionary<string, HashSet<string>> DelegatesByMethod = new(StringComparer.Ordinal)
    {
        ["GetByIdAsync"] = new(StringComparer.Ordinal) { "LoadRequiredAsync", "FindAsync", "FindLocal", "LoadForWriteAsync" },
        ["FindByIdAsync"] = new(StringComparer.Ordinal) { "LoadOptionalAsync", "FindAsync", "FindLocal", "LoadForWriteAsync" },
        ["Store"] = new(StringComparer.Ordinal) { "Stage", "StageHybrid" },
        ["Remove"] = new(StringComparer.Ordinal) { "StageRemoval", "RemoveHybrid" },
        ["StoreAll"] = new(StringComparer.Ordinal) { "StoreAll" },
        ["EraseWorkspaceAsync"] = new(StringComparer.Ordinal) { "EraseWorkspaceAsync" },
    };

    /// <summary>The repository class rename map: old simple name to new simple name.</summary>
    readonly IReadOnlyDictionary<string, string> renameMap;

    /// <summary>Initializes a new instance of the <see cref="PartializeRepositoriesRewriter"/> class.</summary>
    /// <param name="renameMap">The rename map, or empty when no class renames.</param>
    public PartializeRepositoriesRewriter(IReadOnlyDictionary<string, string>? renameMap = null) =>
        this.renameMap = renameMap ?? new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Gets the number of repository classes made partial.</summary>
    public int PartializedCount { get; private set; }

    /// <summary>Gets the number of standard CRUD methods deleted.</summary>
    public int RemovedMethodCount { get; private set; }

    /// <summary>The configured repository prefixes of the two repository sync kinds.</summary>
    /// <param name="HasMartenTarget">Whether a marten-repositories target exists.</param>
    /// <param name="MartenPrefix">The configured marten prefix, or null when the target names none.</param>
    /// <param name="HasEfCoreTarget">Whether an efcore-repositories target exists.</param>
    /// <param name="EfCorePrefix">The configured efcore prefix, or null when the target names none.</param>
    public sealed record PrefixOptions(bool HasMartenTarget, string? MartenPrefix, bool HasEfCoreTarget, string? EfCorePrefix);

    /// <summary>Rewrites one source text.</summary>
    /// <param name="source">The C# source text.</param>
    /// <param name="renameMap">The rename map, or empty.</param>
    /// <returns>The rewritten source text.</returns>
    public static string Rewrite(string source, IReadOnlyDictionary<string, string>? renameMap = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        var tree = CSharpSyntaxTree.ParseText(source);
        return new PartializeRepositoriesRewriter(renameMap).Visit(tree.GetRoot()).ToString();
    }

    /// <summary>Builds the rename map for the repository classes the trees declare.</summary>
    /// <param name="trees">The syntax trees to scan.</param>
    /// <param name="prefixes">The configured prefixes.</param>
    /// <returns>The old to new simple name map for classes whose name changes.</returns>
    public static IReadOnlyDictionary<string, string> RenameMapOf(IEnumerable<SyntaxTree> trees, PrefixOptions prefixes)
    {
        ArgumentNullException.ThrowIfNull(trees);
        ArgumentNullException.ThrowIfNull(prefixes);
        var map = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var tree in trees)
        {
            foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                if (IsRepositoryClass(declaration)
                    && DesiredNameOf(declaration.Identifier.ValueText, prefixes) is { } desired
                    && !string.Equals(desired, declaration.Identifier.ValueText, StringComparison.Ordinal))
                {
                    map[declaration.Identifier.ValueText] = desired;
                }
            }
        }

        return map;
    }

    /// <summary>The names of the repository classes one tree declares.</summary>
    /// <param name="tree">The syntax tree.</param>
    /// <returns>The simple class names in tree order.</returns>
    public static IReadOnlyList<string> RepositoryClassesOf(SyntaxTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        return tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>()
            .Where(IsRepositoryClass)
            .Select(declaration => declaration.Identifier.ValueText)
            .ToList();
    }

    /// <summary>Partializes one repository class, deletes its standard methods, and renames it when mapped.</summary>
    /// <param name="node">The class declaration.</param>
    /// <returns>The rewritten class, or the original when it is not a repository.</returns>
    public override SyntaxNode VisitClassDeclaration(ClassDeclarationSyntax node)
    {
        if (!IsRepositoryClass(node))
        {
            return base.VisitClassDeclaration(node) ?? node;
        }

        var visited = (ClassDeclarationSyntax?)base.VisitClassDeclaration(node) ?? node;
        var kept = SyntaxFactory.List(visited.Members
            .Where(member => member is not MethodDeclarationSyntax method || !IsStandardCrud(method)));
        RemovedMethodCount += visited.Members.Count - kept.Count;
        PartializedCount++;

        var result = visited.WithMembers(kept);

        if (!result.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword)))
        {
            result = result.WithModifiers(result.Modifiers.Add(SyntaxFactory.Token(SyntaxKind.PartialKeyword).WithTrailingTrivia(SyntaxFactory.Space)));
        }

        if (renameMap.TryGetValue(node.Identifier.ValueText, out var newName))
        {
            result = result.WithIdentifier(SyntaxFactory.Identifier(result.Identifier.LeadingTrivia, newName, result.Identifier.TrailingTrivia));
        }

        return result;
    }

    /// <summary>Renames one mapped repository type reference.</summary>
    /// <param name="node">The identifier name.</param>
    /// <returns>The renamed identifier, or the original.</returns>
    public override SyntaxNode VisitIdentifierName(IdentifierNameSyntax node)
    {
        if (node.Parent is MemberAccessExpressionSyntax member && member.Name == node)
        {
            return base.VisitIdentifierName(node) ?? node;
        }

        if (renameMap.TryGetValue(node.Identifier.ValueText, out var newName))
        {
            return node.WithIdentifier(SyntaxFactory.Identifier(node.Identifier.LeadingTrivia, newName, node.Identifier.TrailingTrivia));
        }

        return base.VisitIdentifierName(node) ?? node;
    }

    /// <summary>Whether a class is a concrete repository class eligible for partializing.</summary>
    /// <param name="node">The class declaration.</param>
    /// <returns>True when it is a top-level, non-abstract, non-static class named for a repository.</returns>
    public static bool IsRepositoryClass(ClassDeclarationSyntax node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.Parent is not TypeDeclarationSyntax
            && node.Identifier.ValueText.EndsWith("Repository", StringComparison.Ordinal)
            && !node.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.AbstractKeyword)
                || modifier.IsKind(SyntaxKind.StaticKeyword));
    }

    /// <summary>Whether a method is a standard CRUD method with a standard body.</summary>
    /// <param name="method">The method declaration.</param>
    /// <returns>True when its name is standard and every statement matches the standard patterns.</returns>
    public static bool IsStandardCrud(MethodDeclarationSyntax method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var name = method.Identifier.ValueText;

        if (!StandardMethodNames.Contains(name))
        {
            return false;
        }

        if (method.ExpressionBody is not null)
        {
            return DelegatesByMethod[name].Contains(InvocationNameOf(method.ExpressionBody.Expression) ?? "");
        }

        if (method.Body is null)
        {
            return false;
        }

        var calls = new HashSet<string>(StringComparer.Ordinal);

        foreach (var statement in method.Body.Statements)
        {
            if (!IsStandardStatement(statement, name, calls))
            {
                return false;
            }
        }

        return calls.Count > 0 && DelegatesByMethod[name].Overlaps(calls);
    }

    /// <summary>The desired class name under the configured prefixes, or null when no rename applies.</summary>
    /// <param name="className">The current simple name.</param>
    /// <param name="prefixes">The configured prefixes.</param>
    /// <returns>The desired name, or null.</returns>
    public static string? DesiredNameOf(string className, PrefixOptions prefixes)
    {
        ArgumentNullException.ThrowIfNull(className);
        ArgumentNullException.ThrowIfNull(prefixes);

        string? KnownPrefix(string candidate) =>
            candidate.StartsWith("Marten", StringComparison.Ordinal) ? "Marten"
            : candidate.StartsWith("EfCore", StringComparison.Ordinal) ? "EfCore"
            : null;

        var aggregate = className[..^"Repository".Length];
        var known = KnownPrefix(className);

        if (known is not null)
        {
            aggregate = className[known.Length..^"Repository".Length];
        }

        string? desiredPrefix;

        if (known == "Marten")
        {
            desiredPrefix = prefixes.HasMartenTarget ? prefixes.MartenPrefix ?? "Marten" : null;
        }
        else if (known == "EfCore")
        {
            desiredPrefix = prefixes.HasEfCoreTarget ? prefixes.EfCorePrefix ?? "EfCore" : null;
        }
        else
        {
            var explicitPrefixes = new HashSet<string>(StringComparer.Ordinal);

            if (prefixes.HasMartenTarget && prefixes.MartenPrefix is not null)
            {
                explicitPrefixes.Add(prefixes.MartenPrefix);
            }

            if (prefixes.HasEfCoreTarget && prefixes.EfCorePrefix is not null)
            {
                explicitPrefixes.Add(prefixes.EfCorePrefix);
            }

            desiredPrefix = explicitPrefixes.Count == 1 ? explicitPrefixes.Single() : null;
        }

        return desiredPrefix is null ? null : desiredPrefix + aggregate + "Repository";
    }

    /// <summary>Whether one statement matches a standard CRUD pattern, recording its delegate calls.</summary>
    /// <param name="statement">The statement.</param>
    /// <param name="methodName">The enclosing standard method name.</param>
    /// <param name="calls">The delegate call names found so far.</param>
    /// <returns>True when the statement is standard.</returns>
    static bool IsStandardStatement(StatementSyntax statement, string methodName, HashSet<string> calls)
    {
        switch (statement)
        {
            case ExpressionStatementSyntax expression:
                return IsAllowedCall(expression.Expression, methodName, calls);
            case LocalDeclarationStatementSyntax local:
                return local.Declaration.Variables.All(variable =>
                    variable.Initializer is not null && IsAllowedCall(variable.Initializer.Value, methodName, calls));
            case ReturnStatementSyntax returning:
                return returning.Expression is null
                    || IsAllowedCall(returning.Expression, methodName, calls)
                    || IsNotFoundThrow(returning.Expression);
            case IfStatementSyntax conditional:
                return BranchStatementsAreStandard(conditional, methodName, calls);
            case ThrowStatementSyntax:
                return false;
            default:
                return false;
        }
    }

    /// <summary>Checks the then and else statements of one standard conditional.</summary>
    /// <param name="conditional">The if statement.</param>
    /// <param name="methodName">The enclosing standard method name.</param>
    /// <param name="calls">The delegate call names found so far.</param>
    /// <returns>True when both branches are standard.</returns>
    static bool BranchStatementsAreStandard(IfStatementSyntax conditional, string methodName, HashSet<string> calls) =>
        conditional.Condition.ToString().Contains("Detached", StringComparison.Ordinal)
        && StatementsOf(conditional.Statement).All(statement => IsStandardStatement(statement, methodName, calls))
        && (conditional.Else is null
            || StatementsOf(conditional.Else.Statement).All(statement => IsStandardStatement(statement, methodName, calls)));

    /// <summary>The statements of one embedded statement, unwrapping a block.</summary>
    /// <param name="statement">The embedded statement.</param>
    /// <returns>Its statements.</returns>
    static SyntaxList<StatementSyntax> StatementsOf(StatementSyntax statement) =>
        statement is BlockSyntax block ? block.Statements : SyntaxFactory.List<StatementSyntax>([statement]);

    /// <summary>Whether an expression is an allowed delegate call for the method, recording its name.</summary>
    /// <param name="expression">The expression.</param>
    /// <param name="methodName">The enclosing standard method name.</param>
    /// <param name="calls">The delegate call names found so far.</param>
    /// <returns>True when the expression is an allowed call.</returns>
    static bool IsAllowedCall(ExpressionSyntax expression, string methodName, HashSet<string> calls)
    {
        expression = Unwrap(expression);

        if (expression is ConditionalAccessExpressionSyntax)
        {
            return false;
        }

        if (InvocationNameOf(expression) is { } name)
        {
            if (name == "ThrowIfNull")
            {
                return true;
            }

            if (name == "Set")
            {
                return IsSetChainCall(expression, methodName, calls);
            }

            if (DelegatesByMethod[methodName].Contains(name))
            {
                calls.Add(name);
                return true;
            }

            return false;
        }

        if (expression is BinaryExpressionSyntax binary
            && binary.IsKind(SyntaxKind.CoalesceExpression))
        {
            return IsNotFoundThrow(binary.Right);
        }

        return false;
    }

    /// <summary>Whether an expression is a set call such as <c>Set&lt;T&gt;().Add(x)</c> for this method.</summary>
    /// <param name="expression">The expression.</param>
    /// <param name="methodName">The enclosing standard method name.</param>
    /// <param name="calls">The delegate call names found so far.</param>
    /// <returns>True when the call is the method's standard set operation.</returns>
    static bool IsSetChainCall(ExpressionSyntax expression, string methodName, HashSet<string> calls)
    {
        if (expression is not InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member })
        {
            return false;
        }

        var operation = member.Name.Identifier.ValueText;
        var wanted = methodName switch
        {
            "Store" => operation is "Add" or "Update",
            "Remove" => operation == "Remove",
            _ => false,
        };

        if (!wanted)
        {
            return false;
        }

        calls.Add("Stage");
        return true;
    }

    /// <summary>Whether an expression throws a not-found exception.</summary>
    /// <param name="expression">The expression.</param>
    /// <returns>True for a throw of a name ending in NotFoundException or Unknown exception.</returns>
    static bool IsNotFoundThrow(ExpressionSyntax expression)
    {
        expression = Unwrap(expression);
        return expression is ThrowExpressionSyntax { Expression: ObjectCreationExpressionSyntax creation }
            && SimpleNameOf(creation.Type) is { } typeName
            && (typeName.EndsWith("NotFoundException", StringComparison.Ordinal)
                || typeName.EndsWith("UnknownException", StringComparison.Ordinal)
                || typeName.Contains("NotFound", StringComparison.Ordinal));
    }

    /// <summary>Unwraps await and parentheses from an expression.</summary>
    /// <param name="expression">The expression.</param>
    /// <returns>The inner expression.</returns>
    static ExpressionSyntax Unwrap(ExpressionSyntax expression) => expression switch
    {
        AwaitExpressionSyntax awaited => Unwrap(awaited.Expression),
        ParenthesizedExpressionSyntax parenthesized => Unwrap(parenthesized.Expression),
        _ => expression,
    };

    /// <summary>The invoked method name of an expression, or null when it invokes nothing named.</summary>
    /// <param name="expression">The expression.</param>
    /// <returns>The method name.</returns>
    static string? InvocationNameOf(ExpressionSyntax expression)
    {
        expression = Unwrap(expression);
        return expression switch
        {
            InvocationExpressionSyntax { Expression: IdentifierNameSyntax identifier } => identifier.Identifier.ValueText,
            InvocationExpressionSyntax { Expression: GenericNameSyntax generic } => generic.Identifier.ValueText,
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member } => member.Name.Identifier.ValueText,
            _ => null,
        };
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
}
