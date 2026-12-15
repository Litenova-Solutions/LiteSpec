using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1022: every type declared under Domain/{Plural}/ starts with its aggregate root name. LS1022 exclusively owns Domain aggregate prefixes.</summary>
/// <follows>litespec/core/backend-architecture#organize-code-by-module-aggregate-and-use-case</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AggregateRootPrefixAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1022);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <summary>
    ///     Registers the analysis actions for the aggregate root prefix analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var map = CodeMap.For(context.Compilation, context.Options);
        context.RegisterCompilationEndAction(c => Analyze(c, scope, map));
    }

    /// <summary>Analyzes the compilation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="map">The architectural home of every source file.</param>
    private static void Analyze(CompilationAnalysisContext context, FileScope scope, CodeMap map)
    {
        var types = new List<INamedTypeSymbol>();
        CollectTypes(context.Compilation.Assembly.GlobalNamespace, types);

        var roots = RootsByAggregate(types, map, context.Compilation);
        if (roots.Count == 0)
        {
            return;
        }

        foreach (var type in types)
        {
            CheckType(type, roots, map, scope, context);
        }
    }

    /// <summary>Checks the type.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="roots">The aggregate root names by aggregate folder.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private static void CheckType(
        INamedTypeSymbol type,
        Dictionary<string, List<string>> roots,
        CodeMap map,
        FileScope scope,
        CompilationAnalysisContext context)
    {
        // A nested payload record inside a DomainEvent, or a nested state subtype inside a
        // State record, stays with its owner and carries no aggregate prefix of its own.
        if (type.ContainingType is not null || type.IsImplicitlyDeclared)
        {
            return;
        }

        if (type.DeclaringSyntaxReferences.Length == 0 || !scope.AppliesTo(type))
        {
            return;
        }

        var file = CodeMap.SourceFileOf(type, context.Compilation);
        if (map.AggregateOf(file) is not string aggregate)
        {
            return;
        }

        if (!roots.TryGetValue(aggregate, out var names) || names.Count == 0)
        {
            return;
        }

        foreach (var root in names)
        {
            var expected = type.TypeKind == TypeKind.Interface ? "I" + root : root;
            if (type.Name.StartsWith(expected, StringComparison.Ordinal))
            {
                return;
            }
        }

        var display = type.TypeKind == TypeKind.Interface ? "I" + names[0] : names[0];
        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS1022, type.Locations[0], type.Name, CodeMap.FolderName(aggregate), display));
    }

    /// <summary>Returns the aggregate root names by aggregate folder.</summary>
    /// <param name="types">The types collected so far, in discovery order.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="compilation">The compilation whose source files place each type.</param>
    /// <returns>The aggregate root names by aggregate folder.</returns>
    private static Dictionary<string, List<string>> RootsByAggregate(
        List<INamedTypeSymbol> types, CodeMap map, Compilation compilation)
    {
        var roots = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var type in types)
        {
            if (!Aggregates.IsRoot(type) || type.ContainingType is not null || type.IsImplicitlyDeclared)
            {
                continue;
            }

            var file = CodeMap.SourceFileOf(type, compilation);
            if (map.AggregateOf(file) is not string aggregate)
            {
                continue;
            }

            if (!roots.TryGetValue(aggregate, out var names))
            {
                names = new List<string>();
                roots[aggregate] = names;
            }

            if (!names.Contains(type.Name))
            {
                names.Add(type.Name);
            }
        }

        return roots;
    }

    /// <summary>Collects the types.</summary>
    /// <param name="space">The namespace that contains the types under inspection.</param>
    /// <param name="types">The types collected so far, in discovery order.</param>
    private static void CollectTypes(INamespaceSymbol space, List<INamedTypeSymbol> types)
    {
        foreach (var member in space.GetTypeMembers())
        {
            CollectType(member, types);
        }

        foreach (var child in space.GetNamespaceMembers())
        {
            CollectTypes(child, types);
        }
    }

    /// <summary>Collects the type.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="types">The types collected so far, in discovery order.</param>
    private static void CollectType(INamedTypeSymbol type, List<INamedTypeSymbol> types)
    {
        types.Add(type);
        foreach (var nested in type.GetTypeMembers())
        {
            CollectType(nested, types);
        }
    }
}
