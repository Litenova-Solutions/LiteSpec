using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Fix;

/// <summary>
///     The <c>--messages-to-init</c> codemod: rewrites positional constructions of a message,
///     query or result record, such as <c>new BorrowCopyCommand(borrower, 2)</c>, into an object
///     initializer, <c>new BorrowCopyCommand { BorrowerName = borrower, Copies = 2 }</c>, whose
///     assignments name the record parameters in declaration order. The property index comes from
///     the positional record declarations found across the scanned files, so a construction whose
///     type no scanned file declares positionally stays untouched. Constructions that already
///     carry an initializer, an empty argument list, a named argument, or an arity that does not
///     match the declaration stay untouched. The rewrite reuses the original argument expressions
///     and separator commas, so comments and formatting inside the argument list survive.
/// </summary>
/// <follows>litespec/core/designing#automate-every-deterministic-step-from-init-to-release-gate</follows>
sealed class MessagesToInitRewriter : CSharpSyntaxRewriter
{
    /// <summary>The property names by message type simple name, in record parameter order.</summary>
    readonly IReadOnlyDictionary<string, IReadOnlyList<string>> propertiesByType;

    /// <summary>Initializes a new instance of the <see cref="MessagesToInitRewriter"/> class.</summary>
    /// <param name="propertiesByType">The property names by message type simple name.</param>
    public MessagesToInitRewriter(IReadOnlyDictionary<string, IReadOnlyList<string>> propertiesByType) =>
        this.propertiesByType = propertiesByType ?? throw new ArgumentNullException(nameof(propertiesByType));

    /// <summary>Gets the number of constructions this rewriter converted.</summary>
    public int RewrittenCount { get; private set; }

    /// <summary>Builds the property index from positional record declarations across the given trees.</summary>
    /// <param name="trees">The syntax trees to scan for record declarations.</param>
    /// <returns>The property names by type simple name; a name declared with conflicting parameters is omitted.</returns>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> IndexOf(IEnumerable<SyntaxTree> trees)
    {
        ArgumentNullException.ThrowIfNull(trees);
        var index = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var ambiguous = new HashSet<string>(StringComparer.Ordinal);

        foreach (var tree in trees)
        {
            foreach (var record in tree.GetRoot().DescendantNodes().OfType<RecordDeclarationSyntax>())
            {
                if (record.ParameterList is null || record.ParameterList.Parameters.Count == 0)
                {
                    continue;
                }

                var name = record.Identifier.ValueText;

                if (ambiguous.Contains(name))
                {
                    continue;
                }

                var properties = record.ParameterList.Parameters
                    .Select(parameter => PropertyNameOf(parameter.Identifier.ValueText))
                    .ToArray();

                if (index.TryGetValue(name, out var existing))
                {
                    if (!existing.SequenceEqual(properties, StringComparer.Ordinal))
                    {
                        index.Remove(name);
                        ambiguous.Add(name);
                    }
                }
                else
                {
                    index[name] = properties;
                }
            }
        }

        return index;
    }

    /// <summary>Rewrites one source text with the given property index.</summary>
    /// <param name="source">The C# source text.</param>
    /// <param name="propertiesByType">The property names by message type simple name.</param>
    /// <returns>The rewritten source text; unchanged when no construction converts.</returns>
    public static string Rewrite(string source, IReadOnlyDictionary<string, IReadOnlyList<string>> propertiesByType)
    {
        ArgumentNullException.ThrowIfNull(source);
        var tree = CSharpSyntaxTree.ParseText(source);
        var rewritten = new MessagesToInitRewriter(propertiesByType).Visit(tree.GetRoot());
        return rewritten.ToString();
    }

    /// <summary>Converts one eligible positional construction into an object initializer.</summary>
    /// <param name="node">The construction to convert.</param>
    /// <returns>The converted construction, or the original when it is not eligible.</returns>
    public override SyntaxNode VisitObjectCreationExpression(ObjectCreationExpressionSyntax node)
    {
        if (node.Initializer is not null
            || node.ArgumentList is null
            || node.ArgumentList.Arguments.Count == 0
            || node.ArgumentList.Arguments.Any(argument => argument.NameColon is not null)
            || node.Type is not (IdentifierNameSyntax or QualifiedNameSyntax)
            || SimpleNameOf(node.Type) is not { } typeName
            || !IsMessageName(typeName)
            || !propertiesByType.TryGetValue(typeName, out var properties)
            || properties.Count != node.ArgumentList.Arguments.Count)
        {
            return base.VisitObjectCreationExpression(node) ?? node;
        }

        var assignments = node.ArgumentList.Arguments
            .Select((argument, index) => AssignmentOf(argument.Expression, properties[index]))
            .ToArray();
        var initializer = SyntaxFactory.InitializerExpression(
            SyntaxKind.ObjectInitializerExpression,
            BraceOf(node.ArgumentList.OpenParenToken, SyntaxKind.OpenBraceToken),
            SyntaxFactory.SeparatedList<ExpressionSyntax>(assignments.Select(assignment => (ExpressionSyntax)assignment), node.ArgumentList.Arguments.GetSeparators()),
            BraceOf(node.ArgumentList.CloseParenToken, SyntaxKind.CloseBraceToken));

        RewrittenCount++;
        return node
            .WithArgumentList(null!)
            .WithInitializer(initializer);
    }

    /// <summary>Builds one initializer assignment from an original argument expression.</summary>
    /// <param name="expression">The original argument expression, carrying its leading trivia.</param>
    /// <param name="propertyName">The property the assignment names.</param>
    /// <returns>The assignment expression.</returns>
    static AssignmentExpressionSyntax AssignmentOf(ExpressionSyntax expression, string propertyName)
    {
        var leading = expression.GetLeadingTrivia();
        var name = SyntaxFactory.IdentifierName(propertyName).WithLeadingTrivia(leading);
        var equals = SyntaxFactory.Token(SyntaxKind.EqualsToken)
            .WithLeadingTrivia(SyntaxFactory.Space)
            .WithTrailingTrivia(SyntaxFactory.Space);
        return SyntaxFactory.AssignmentExpression(
            SyntaxKind.SimpleAssignmentExpression,
            name,
            equals,
            expression.WithLeadingTrivia(SyntaxTriviaList.Empty));
    }

    /// <summary>Builds one initializer brace carrying a parenthesis token's trivia.</summary>
    /// <param name="token">The original parenthesis token.</param>
    /// <param name="kind">The brace kind to build.</param>
    /// <returns>The brace token.</returns>
    static SyntaxToken BraceOf(SyntaxToken token, SyntaxKind kind)
    {
        var leading = token.LeadingTrivia.Any() ? token.LeadingTrivia : SyntaxFactory.TriviaList(SyntaxFactory.Space);
        var trailing = token.TrailingTrivia.Any() ? token.TrailingTrivia : SyntaxFactory.TriviaList(SyntaxFactory.Space);
        return SyntaxFactory.Token(leading, kind, kind == SyntaxKind.OpenBraceToken ? trailing : SyntaxTriviaList.Empty);
    }

    /// <summary>The simple type name of a written type syntax, or null when it is generic.</summary>
    /// <param name="type">The type syntax.</param>
    /// <returns>The simple name, or null.</returns>
    static string? SimpleNameOf(TypeSyntax type) => type switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        _ => null,
    };

    /// <summary>Whether a type name names a message, a query or a result.</summary>
    /// <param name="typeName">The type simple name.</param>
    /// <returns>True when the name ends in Command, Query or Result.</returns>
    static bool IsMessageName(string typeName) =>
        typeName.EndsWith("Command", StringComparison.Ordinal)
        || typeName.EndsWith("Query", StringComparison.Ordinal)
        || typeName.EndsWith("Result", StringComparison.Ordinal);

    /// <summary>The init property name of one record parameter.</summary>
    /// <param name="parameterName">The parameter name as written.</param>
    /// <returns>The property name with its first letter upper case.</returns>
    static string PropertyNameOf(string parameterName)
    {
        var name = parameterName.TrimStart('@');
        return name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name[1..];
    }
}
