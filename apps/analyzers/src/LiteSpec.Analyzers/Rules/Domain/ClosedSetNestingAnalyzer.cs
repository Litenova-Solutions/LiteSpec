using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS2081: closed-set bases declare at least one nested subtype and no top-level type derives from them.</summary>
/// <follows>litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
#pragma warning disable SA1600, SA1611, SA1615
public sealed class ClosedSetNestingAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2081);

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
        if (context.Symbol is not INamedTypeSymbol type || !scope.AppliesTo(type) || type.ContainingType is not null)
        {
            return;
        }

        if (type.TypeKind == TypeKind.Class && type.IsAbstract && HasPrivateParameterlessCtor(type))
        {
            var hasNestedCase = type.GetTypeMembers().Any(nested =>
                nested.BaseType is not null && SymbolEqualityComparer.Default.Equals(nested.BaseType, type));
            if (!hasNestedCase)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2081,
                    type.Locations[0],
                    type.Name,
                    "declares no nested derived case"));
            }
        }

        if (type.BaseType is { IsAbstract: true } baseType
            && baseType.ContainingType is null
            && HasPrivateParameterlessCtor(baseType)
            && !SymbolEqualityComparer.Default.Equals(type.ContainingType, baseType))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2081,
                type.Locations[0],
                type.Name,
                $"derives at top level from closed-set base '{baseType.Name}' instead of nesting inside it"));
        }
    }

    private static bool HasPrivateParameterlessCtor(INamedTypeSymbol type) =>
        type.InstanceConstructors.Any(ctor =>
            ctor.DeclaredAccessibility == Accessibility.Private
            && ctor.Parameters.IsEmpty
            && !ctor.IsImplicitlyDeclared);
}
#pragma warning restore SA1600, SA1611, SA1615
