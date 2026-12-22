using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Architecture;

/// <summary>LS2088: repository collection query methods carry an explicit tenant or parent scope parameter unless marked exempt.</summary>
/// <follows>litespec/core/tenancy#scope-tenant-owned-records</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
#pragma warning disable SA1600, SA1611, SA1615
public sealed class RepositoryTenancyAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2088);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeInterface(c, scope), SymbolKind.NamedType);
    }

    private static void AnalyzeInterface(SymbolAnalysisContext context, FileScope scope)
    {
        if (context.Symbol is not INamedTypeSymbol type
            || type.TypeKind != TypeKind.Interface
            || !scope.AppliesTo(type)
            || !type.Name.EndsWith("Repository", StringComparison.Ordinal))
        {
            return;
        }

        if (HasGlobalScopeAttribute(type))
        {
            return;
        }

        foreach (var method in type.GetMembers().OfType<IMethodSymbol>())
        {
            if (HasGlobalScopeAttribute(method))
            {
                continue;
            }

            if (!method.Name.StartsWith("List", StringComparison.Ordinal)
                && !method.Name.StartsWith("Find", StringComparison.Ordinal))
            {
                continue;
            }

            var returnsCollection = method.ReturnType.ToDisplayString().IndexOf("ReadOnlyList<", StringComparison.Ordinal) >= 0
                || method.ReturnType.ToDisplayString().IndexOf("List<", StringComparison.Ordinal) >= 0
                || method.ReturnType.ToDisplayString().IndexOf("Enumerable<", StringComparison.Ordinal) >= 0;
            if (!returnsCollection)
            {
                continue;
            }

            var hasScopeParam = method.Parameters.Any(p =>
                IsScopeOrIdType(p.Type)
                || p.Name.IndexOf("tenant", StringComparison.OrdinalIgnoreCase) >= 0
                || p.Name.IndexOf("organizer", StringComparison.OrdinalIgnoreCase) >= 0
                || p.Name.IndexOf("scope", StringComparison.OrdinalIgnoreCase) >= 0);
            if (!hasScopeParam)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2088,
                    method.Locations[0],
                    type.Name,
                    method.Name));
            }
        }
    }

    private static bool IsScopeOrIdType(ITypeSymbol type)
    {
        if (type.Name.EndsWith("Id", StringComparison.Ordinal))
        {
            return true;
        }

        if (type is INamedTypeSymbol { IsGenericType: true, TypeArguments.Length: 1 } generic
            && generic.TypeArguments[0].Name.EndsWith("Id", StringComparison.Ordinal))
        {
            return true;
        }

        return false;
    }

    private static bool HasGlobalScopeAttribute(ISymbol symbol) =>
        symbol.GetAttributes().Any(a => a.AttributeClass?.Name is "TenantGlobalAttribute" or "TenantGlobal");
}
#pragma warning restore SA1600, SA1611, SA1615
