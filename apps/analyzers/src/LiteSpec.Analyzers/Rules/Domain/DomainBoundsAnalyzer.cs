using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS2083: no Domain type models an append-only history or audit entry.</summary>
/// <follows>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
#pragma warning disable SA1600, SA1611, SA1615
public sealed class DomainBoundsAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2083);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeType(c, scope), SymbolKind.NamedType);
    }

    private static void AnalyzeType(SymbolAnalysisContext context, FileScope scope)
    {
        if (context.Symbol is not INamedTypeSymbol type || !scope.AppliesTo(type))
        {
            return;
        }

        if (type.Name.EndsWith("HistoryEntry", StringComparison.Ordinal)
            || type.Name.EndsWith("AuditEntry", StringComparison.Ordinal))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2083,
                type.Locations[0],
                type.Name));
        }
    }
}
#pragma warning restore SA1600, SA1611, SA1615
