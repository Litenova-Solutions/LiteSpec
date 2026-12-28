using System;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.LayerMap;

/// <summary>
///     Resolves the type one written name refers to, caching <c>SemanticModel.GetSymbolInfo</c>
///     per semantic model so multiple boundary analyzers never rebind the same syntax node, and deferring
///     enclosing member-access deduplication until a candidate actually matches.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
internal static class References
{
    /// <summary>Per-semantic-model cache of resolved symbols so multiple boundary analyzers do not rebind the same syntax node.</summary>
    private static readonly ConditionalWeakTable<SemanticModel, ConcurrentDictionary<SyntaxNode, ISymbol?>> SymbolCache = new();

    /// <summary>Returns the cached resolved symbol for <paramref name="node" /> on <paramref name="context" />'s semantic model.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host.</param>
    /// <param name="node">The syntax node to resolve.</param>
    /// <returns>The resolved symbol, or null when none resolves.</returns>
    public static ISymbol? GetSymbol(SyntaxNodeAnalysisContext context, SyntaxNode node)
    {
        var table = SymbolCache.GetOrCreateValue(context.SemanticModel);
        if (table.TryGetValue(node, out var cached))
        {
            return cached;
        }

        var resolved = context.SemanticModel.GetSymbolInfo(node, context.CancellationToken).Symbol;
        table.TryAdd(node, resolved);
        return resolved;
    }

    /// <summary>Tries to resolve the matching type the node names.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="node">The name syntax under inspection.</param>
    /// <param name="isMatch">Whether the rule reports the type.</param>
    /// <param name="name">The name the diagnostic reports.</param>
    /// <param name="type">The named type the check resolved, or null when the node names none.</param>
    /// <returns>True when the node names a matching type; otherwise false.</returns>
    public static bool TryResolve(
        SyntaxNodeAnalysisContext context,
        SimpleNameSyntax node,
        Func<INamedTypeSymbol, bool> isMatch,
        out string name,
        out INamedTypeSymbol? type)
    {
        name = string.Empty;
        type = null;

        if (IsSkippedSyntactically(node))
        {
            return false;
        }

        var symbol = GetSymbol(context, node);
        if (!NameAndType(symbol, out name, out var resolved) || resolved is null || !isMatch(resolved))
        {
            name = string.Empty;
            return false;
        }

        // Only inspect enclosing member accesses on the rare nodes that actually match the predicate.
        if (IsCoveredByEnclosingMemberAccess(node, context, isMatch))
        {
            name = string.Empty;
            return false;
        }

        type = resolved;
        return true;
    }

    /// <summary>Returns true when syntactic context alone proves the node cannot be a reported type/member reference.</summary>
    /// <param name="node">The name syntax under inspection.</param>
    /// <returns>True to skip without touching the semantic model.</returns>
    internal static bool IsSkippedSyntactically(SimpleNameSyntax node)
    {
        if (node is IdentifierNameSyntax { IsVar: true })
        {
            return true;
        }

        // Named argument colons (e.g. `schema: "billing"`) and anonymous/object initializer LHS (`new { A = 1 }`)
        // never introduce a standalone type reference outside their enclosing call or creation expression.
        if (node.Parent is NameColonSyntax)
        {
            return true;
        }

        for (var parent = node.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is UsingDirectiveSyntax or DocumentationCommentTriviaSyntax)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when an enclosing member-access name already matches <paramref name="isMatch" />.</summary>
    /// <param name="node">The syntax node under inspection.</param>
    /// <param name="context">The syntax node analysis context.</param>
    /// <param name="isMatch">The predicate identifying reported types.</param>
    /// <returns>True when an enclosing member access already reports the violation; otherwise false.</returns>
    private static bool IsCoveredByEnclosingMemberAccess(
        SimpleNameSyntax node, SyntaxNodeAnalysisContext context, Func<INamedTypeSymbol, bool> isMatch)
    {
        var child = (SyntaxNode)node;
        for (var parent = node.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is MemberAccessExpressionSyntax access
                && ReferenceEquals(access.Expression, child)
                && IsMatch(GetSymbol(context, access.Name), isMatch))
            {
                return true;
            }

            child = parent;
        }

        return false;
    }

    /// <summary>Returns true when the symbol resolves to a matching type; otherwise false.</summary>
    /// <param name="symbol">The resolved symbol to inspect.</param>
    /// <param name="isMatch">The predicate identifying reported types.</param>
    /// <returns>True when the symbol's type matches <paramref name="isMatch" />; otherwise false.</returns>
    private static bool IsMatch(ISymbol? symbol, Func<INamedTypeSymbol, bool> isMatch)
    {
        var type = symbol switch
        {
            INamedTypeSymbol named => named,
            IMethodSymbol method => method.ContainingType,
            IPropertySymbol property => property.ContainingType,
            IFieldSymbol field => field.ContainingType,
            IEventSymbol @event => @event.ContainingType,
            _ => null,
        };

        return type is not null && isMatch(type);
    }

    /// <summary>Returns the reported name and type of the symbol.</summary>
    /// <param name="symbol">The symbol whose name and type are read.</param>
    /// <param name="name">Receives the reported simple name.</param>
    /// <param name="type">Receives the owning or resolved named type.</param>
    /// <returns>True when the symbol yields a named type; otherwise false.</returns>
    private static bool NameAndType(ISymbol? symbol, out string name, out INamedTypeSymbol? type)
    {
        name = string.Empty;
        type = null;

        switch (symbol)
        {
            case INamedTypeSymbol named:
                name = named.Name;
                type = named;
                return true;
            case IMethodSymbol { MethodKind: MethodKind.Constructor } constructor when constructor.ContainingType is not null:
                name = constructor.ContainingType.Name;
                type = constructor.ContainingType;
                return true;
            case IMethodSymbol method when method.ContainingType is not null:
                name = method.Name;
                type = method.ContainingType;
                return true;
            case IPropertySymbol property when property.ContainingType is not null:
                name = property.Name;
                type = property.ContainingType;
                return true;
            case IFieldSymbol field when field.ContainingType is not null:
                name = field.Name;
                type = field.ContainingType;
                return true;
            case IEventSymbol @event when @event.ContainingType is not null:
                name = @event.Name;
                type = @event.ContainingType;
                return true;
            default:
                return false;
        }
    }
}
