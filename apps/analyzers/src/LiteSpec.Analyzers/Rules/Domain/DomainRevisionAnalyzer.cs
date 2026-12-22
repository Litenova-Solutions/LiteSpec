using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS2084: Domain methods take no expected revision/version, aggregate bases own no Version/CreatedAt/UpdatedAt, and Domain exceptions name no version conflict.</summary>
/// <follows>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
#pragma warning disable SA1600, SA1611, SA1615
public sealed class DomainRevisionAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2084);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeMethod(c, scope), SymbolKind.Method);
        context.RegisterSymbolAction(c => AnalyzeType(c, scope), SymbolKind.NamedType);
    }

    private static void AnalyzeMethod(SymbolAnalysisContext context, FileScope scope)
    {
        if (context.Symbol is not IMethodSymbol method || !scope.AppliesTo(method))
        {
            return;
        }

        foreach (var parameter in method.Parameters)
        {
            if (parameter.Name.IndexOf("expectedVersion", StringComparison.OrdinalIgnoreCase) >= 0
                || parameter.Name.IndexOf("expectedRevision", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2084,
                    parameter.Locations[0],
                    $"{method.ContainingType.Name}.{method.Name}({parameter.Name})",
                    "accepts a persistence revision or version parameter"));
            }
        }
    }

    private static void AnalyzeType(SymbolAnalysisContext context, FileScope scope)
    {
        if (context.Symbol is not INamedTypeSymbol type || !scope.AppliesTo(type))
        {
            return;
        }

        if (string.Equals(type.Name, "AggregateRoot", StringComparison.Ordinal))
        {
            foreach (var prop in type.GetMembers().OfType<IPropertySymbol>())
            {
                if (prop.Name is "Version" or "CreatedAt" or "UpdatedAt")
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS2084,
                        prop.Locations[0],
                        $"{type.Name}.{prop.Name}",
                        "owns a persistence revision or timestamp property"));
                }
            }
        }

        if (type.Name.EndsWith("DomainException", StringComparison.Ordinal)
            && (type.Name.IndexOf("VersionConflict", StringComparison.Ordinal) >= 0
                || type.Name.IndexOf("ConcurrencyConflict", StringComparison.Ordinal) >= 0))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2084,
                type.Locations[0],
                type.Name,
                "models a storage version conflict as a Domain exception"));
        }
    }
}
#pragma warning restore SA1600, SA1611, SA1615
