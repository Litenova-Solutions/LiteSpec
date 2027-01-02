using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Naming;

/// <summary>LS2056: an MCP tool adapter or MCP transport type lives in the module Mcp folder, never under WebApi.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class McpToolPlacementAnalyzer : LayerAnalyzer
{
    /// <summary>MCP server attribute names that mark a type or method as an MCP adapter.</summary>
    private static readonly ImmutableHashSet<string> McpServerAttributeNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "McpServerToolTypeAttribute",
        "McpServerToolAttribute",
        "McpServerPromptTypeAttribute",
        "McpServerResourceTypeAttribute",
        "McpServerToolType",
        "McpServerTool",
        "McpServerPromptType",
        "McpServerResourceType");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2056);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.WebApi;

    /// <summary>
    ///     Registers the analysis actions for the MCP tool placement analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var mcpAggregateTokens = CollectMcpAggregateTokens(context.Compilation);
        context.RegisterSymbolAction(c => Analyze(c, scope, mcpAggregateTokens), SymbolKind.NamedType);
    }

    /// <summary>Analyzes a WebApi named type for misplaced MCP adapters.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="mcpAggregateTokens">Singular and plural names of declared aggregate roots containing Mcp.</param>
    private static void Analyze(
        SymbolAnalysisContext context,
        FileScope scope,
        ImmutableArray<string> mcpAggregateTokens)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind is not (TypeKind.Class or TypeKind.Struct or TypeKind.Interface))
        {
            return;
        }

        if (FirstSourceFile(type) is not string file || CodeMap.IsMcp(file))
        {
            return;
        }

        var isExplicitMcpAdapter = ImplementsMcpTool(type) || HasMcpServerAttribute(type);
        if (!isExplicitMcpAdapter)
        {
            if (!type.Name.Contains("Mcp", StringComparison.Ordinal))
            {
                return;
            }

            if (MatchesMcpAggregateToken(type.Name, mcpAggregateTokens))
            {
                return;
            }
        }

        if (type.Locations.Length == 0 || !type.Locations[0].IsInSource)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS2056, type.Locations[0], type.Name));
    }

    /// <summary>Collects singular and plural PascalCase names of declared AggregateRoot types whose name contains Mcp.</summary>
    /// <param name="compilation">The compilation being analyzed.</param>
    /// <returns>The collected aggregate name tokens.</returns>
    private static ImmutableArray<string> CollectMcpAggregateTokens(Compilation compilation)
    {
        var tokens = new HashSet<string>(StringComparer.Ordinal);
        CollectMcpAggregateTokens(compilation.Assembly.GlobalNamespace, tokens);
        return tokens.Count == 0 ? ImmutableArray<string>.Empty : tokens.ToImmutableArray();
    }

    /// <summary>Walks a namespace subtree collecting Mcp-named AggregateRoot singular and plural names.</summary>
    /// <param name="space">The namespace to inspect.</param>
    /// <param name="tokens">The token set being populated.</param>
    private static void CollectMcpAggregateTokens(INamespaceSymbol space, HashSet<string> tokens)
    {
        foreach (var member in space.GetTypeMembers())
        {
            if (member.ContainingType is null
                && !member.IsImplicitlyDeclared
                && Aggregates.IsRoot(member)
                && member.Name.Contains("Mcp", StringComparison.Ordinal))
            {
                tokens.Add(member.Name);
                tokens.Add(LiteSpec.Model.Naming.PluralPascal(member.Name));
            }
        }

        foreach (var child in space.GetNamespaceMembers())
        {
            CollectMcpAggregateTokens(child, tokens);
        }
    }

    /// <summary>Returns true when the type name references one of the compilation's Mcp-named aggregate roots.</summary>
    /// <param name="typeName">The type name under inspection.</param>
    /// <param name="tokens">Singular and plural names of declared Mcp-named aggregate roots.</param>
    /// <returns>True when a token matches; otherwise false.</returns>
    private static bool MatchesMcpAggregateToken(string typeName, ImmutableArray<string> tokens)
    {
        foreach (var token in tokens)
        {
            if (typeName.Contains(token, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type or any of its methods carries an MCP server attribute.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when an MCP server attribute is present; otherwise false.</returns>
    private static bool HasMcpServerAttribute(INamedTypeSymbol type)
    {
        if (HasAnyMcpAttribute(type.GetAttributes()))
        {
            return true;
        }

        foreach (var member in type.GetMembers())
        {
            if (member is IMethodSymbol method && HasAnyMcpAttribute(method.GetAttributes()))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when any attribute matches a known MCP server attribute name.</summary>
    /// <param name="attributes">The attribute list to inspect.</param>
    /// <returns>True when a match is found; otherwise false.</returns>
    private static bool HasAnyMcpAttribute(ImmutableArray<AttributeData> attributes)
    {
        foreach (var attribute in attributes)
        {
            var name = attribute.AttributeClass?.Name;
            if (name is not null && McpServerAttributeNames.Contains(name))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type implements the MCP tool contract; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when an interface is named IMcpTool.</returns>
    private static bool ImplementsMcpTool(INamedTypeSymbol type)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name.Equals("IMcpTool", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the first source file declaring the type, or null for metadata.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The source file path, or null when the type comes from metadata.</returns>
    private static string? FirstSourceFile(INamedTypeSymbol type)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (!string.IsNullOrEmpty(reference.SyntaxTree.FilePath))
            {
                return reference.SyntaxTree.FilePath;
            }
        }

        return null;
    }
}
