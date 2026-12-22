using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS2082: closed-set base types declare a private parameterless constructor for document-store round-tripping.</summary>
/// <follows>litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
#pragma warning disable SA1600, SA1611, SA1615
public sealed class ClosedSetPersistenceAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2082);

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
        if (context.Symbol is not INamedTypeSymbol type
            || !scope.AppliesTo(type)
            || type.ContainingType is not null
            || type.TypeKind != TypeKind.Class
            || !type.IsAbstract)
        {
            return;
        }

        var hasPublicSealedNestedCase = type.GetTypeMembers().Any(nested =>
            nested.DeclaredAccessibility == Accessibility.Public
            && nested.IsSealed
            && nested.BaseType is not null
            && SymbolEqualityComparer.Default.Equals(nested.BaseType, type));
        if (!hasPublicSealedNestedCase)
        {
            return;
        }

        var hasPrivateParameterlessCtor = type.InstanceConstructors.Any(ctor =>
            ctor.DeclaredAccessibility == Accessibility.Private
            && ctor.Parameters.IsEmpty);
        if (!hasPrivateParameterlessCtor)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2082,
                type.Locations[0],
                type.Name));
        }
    }
}
#pragma warning restore SA1600, SA1611, SA1615
