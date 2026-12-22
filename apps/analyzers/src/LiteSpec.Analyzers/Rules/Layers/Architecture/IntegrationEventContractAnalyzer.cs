using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Architecture;

/// <summary>LS2089: Contracts integration events expose no Domain types and no personal-data field names.</summary>
/// <follows>litespec/packs/dotnet/architecture#reach-another-module-only-through-contracts</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
#pragma warning disable SA1600, SA1611, SA1615
public sealed class IntegrationEventContractAnalyzer : LayerAnalyzer
{
    private static readonly string[] ForbiddenPersonalMarkers = ["Email", "PhoneNumber", "Address", "HolderName", "BuyerName", "AttendeeName"];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2089);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Application;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var assemblyName = context.Compilation.AssemblyName ?? string.Empty;
        if (!assemblyName.EndsWith(".Contracts", StringComparison.Ordinal))
        {
            return;
        }

        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeType(c, scope), SymbolKind.NamedType);
    }

    private static void AnalyzeType(SymbolAnalysisContext context, FileScope scope)
    {
        if (context.Symbol is not INamedTypeSymbol type
            || !scope.AppliesTo(type)
            || type.IsAbstract
            || !type.Name.EndsWith("IntegrationEvent", StringComparison.Ordinal))
        {
            return;
        }

        var skipPersonalCheck = HasInternalEventAttribute(type);
        foreach (var prop in type.GetMembers().OfType<IPropertySymbol>())
        {
            if (!skipPersonalCheck && !HasNonPersonalAttribute(prop))
            {
                foreach (var marker in ForbiddenPersonalMarkers)
                {
                    if (prop.Name.IndexOf(marker, StringComparison.Ordinal) >= 0)
                    {
                        context.ReportDiagnostic(Diagnostic.Create(
                            Descriptors.LS2089,
                            prop.Locations[0],
                            type.Name,
                            prop.Name,
                            $"carries personal data marker '{marker}'"));
                        break;
                    }
                }
            }

            var targetType = prop.Type is INamedTypeSymbol { IsGenericType: true, TypeArguments.Length: 1 } generic
                ? generic.TypeArguments[0]
                : prop.Type;
            var ns = targetType.ContainingNamespace?.ToDisplayString() ?? string.Empty;
            if (ns.IndexOf(".Domain.", StringComparison.Ordinal) >= 0 || ns.EndsWith(".Domain", StringComparison.Ordinal))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2089,
                    prop.Locations[0],
                    type.Name,
                    prop.Name,
                    $"exposes Domain type '{targetType.Name}'"));
            }
        }
    }

    private static bool HasNonPersonalAttribute(ISymbol symbol) =>
        symbol.GetAttributes().Any(a => a.AttributeClass?.Name is "NonPersonalAttribute" or "NonPersonal");

    private static bool HasInternalEventAttribute(ISymbol symbol) =>
        symbol.GetAttributes().Any(a => a.AttributeClass?.Name is "InternalIntegrationEventAttribute" or "InternalIntegrationEvent");
}
#pragma warning restore SA1600, SA1611, SA1615
