using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Rulebooks;

/// <summary>LS2038: a module reads rules through the rulebook model, never by naming a variant set type.</summary>
/// <follows>litespec/core/rulebooks#read-each-rulebook-through-its-model</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class VariantSetReferenceAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2038);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer != ArchitectureLayer.None && layer != ArchitectureLayer.Test && layer != ArchitectureLayer.RulebookSet && layer != ArchitectureLayer.Unknown;

    /// <summary>
    ///     Registers the analysis actions for the variant set reference analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        if (!CanReferenceVariantSet(context.Compilation))
        {
            return;
        }

        var map = CodeMap.For(context.Compilation, context.Options);
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSyntaxNodeAction(c => AnalyzeName(c, scope, map), SyntaxKind.IdentifierName, SyntaxKind.GenericName);
    }

    /// <summary>Returns true only when the compilation contains a variant-set source file or references a 3-segment product assembly that could be a rulebook variant set.</summary>
    /// <param name="compilation">The compilation under inspection.</param>
    /// <returns>True when variant-set analysis is required; otherwise false.</returns>
    private static bool CanReferenceVariantSet(Compilation compilation)
    {
        foreach (var tree in compilation.SyntaxTrees)
        {
            if (global::LiteSpec.Analyzers.LayerMap.Rulebooks.IsSetFile(tree.FilePath))
            {
                return true;
            }
        }

        var assemblyName = compilation.AssemblyName ?? string.Empty;
        var dot = assemblyName.IndexOf('.');
        var productPrefix = dot > 0 ? assemblyName.Substring(0, dot + 1) : string.Empty;

        foreach (var reference in compilation.ReferencedAssemblyNames)
        {
            if (global::LiteSpec.Analyzers.LayerMap.Rulebooks.IsSetProject(reference.Name)
                && (productPrefix.Length == 0 || reference.Name.StartsWith(productPrefix, System.StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Analyzes the name.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="map">The architectural home of every source file.</param>
    private static void AnalyzeName(SyntaxNodeAnalysisContext context, FileScope scope, CodeMap map)
    {
        var node = (SimpleNameSyntax)context.Node;
        if (!scope.AppliesTo(node.SyntaxTree))
        {
            return;
        }

        if (global::LiteSpec.Analyzers.LayerMap.Rulebooks.IsModelFile(node.SyntaxTree.FilePath) || global::LiteSpec.Analyzers.LayerMap.Rulebooks.IsSetFile(node.SyntaxTree.FilePath))
        {
            return;
        }

        if (map.ModuleOf(node.SyntaxTree.FilePath) is null)
        {
            return;
        }

        if (!References.TryResolve(context, node, type => global::LiteSpec.Analyzers.LayerMap.Rulebooks.SetOf(type, context.Compilation) is not null, out var name, out var type)
            || type is null
            || global::LiteSpec.Analyzers.LayerMap.Rulebooks.SetOf(type, context.Compilation) is not string set)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2038, node.Identifier.GetLocation(), name, set));
    }
}
