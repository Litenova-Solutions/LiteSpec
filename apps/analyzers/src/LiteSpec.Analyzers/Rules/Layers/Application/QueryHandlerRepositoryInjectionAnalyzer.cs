using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2101: forbids query handlers from injecting write-side repository interfaces.</summary>
/// <follows>litespec/core/backend-application#project-queries-directly</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class QueryHandlerRepositoryInjectionAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2101);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => Analyze(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Flags any constructor parameter on a query handler whose type name ends with Repository.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="scope">The layer file scope.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Class || !scope.AppliesTo(type) || !IsQueryHandler(type))
        {
            return;
        }

        foreach (var ctor in type.InstanceConstructors)
        {
            if (ctor.IsImplicitlyDeclared)
            {
                continue;
            }

            foreach (var parameter in ctor.Parameters)
            {
                var path = parameter.Locations.FirstOrDefault()?.SourceTree?.FilePath ?? string.Empty;
                if (path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (parameter.Type.Name.EndsWith("Repository", StringComparison.Ordinal))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS2101,
                        parameter.Locations.FirstOrDefault() ?? type.Locations.FirstOrDefault(),
                        type.Name,
                        parameter.Type.Name));
                }
            }
        }
    }

    /// <summary>Returns true when <paramref name="type"/> implements LiteBus query or stream-query handler interfaces.</summary>
    /// <param name="type">The named type symbol.</param>
    /// <returns>True when the type is a query handler.</returns>
    private static bool IsQueryHandler(INamedTypeSymbol type) =>
        type.AllInterfaces.Any(iface => iface.Name is "IQueryHandler" or "IStreamQueryHandler");
}
