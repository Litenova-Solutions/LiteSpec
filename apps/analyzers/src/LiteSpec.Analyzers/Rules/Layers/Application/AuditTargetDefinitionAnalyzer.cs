using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2087: at most one IAuditDefinition implementation targets a given message type per compilation.</summary>
/// <follows>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
#pragma warning disable SA1600, SA1611, SA1615
public sealed class AuditTargetDefinitionAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2087);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Application;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var byMessage = new ConcurrentDictionary<string, ConcurrentBag<INamedTypeSymbol>>(StringComparer.Ordinal);
        context.RegisterSymbolAction(c =>
        {
            if (c.Symbol is not INamedTypeSymbol type || type.IsAbstract || !scope.AppliesTo(type))
            {
                return;
            }

            foreach (var iface in type.AllInterfaces)
            {
                if (string.Equals(iface.Name, "IAuditDefinition", StringComparison.Ordinal) && iface.TypeArguments.Length == 1)
                {
                    var key = iface.TypeArguments[0].ToDisplayString();
                    byMessage.GetOrAdd(key, _ => []).Add(type);
                }
            }
        }, SymbolKind.NamedType);

        context.RegisterCompilationEndAction(end =>
        {
            foreach (var pair in byMessage)
            {
                var list = pair.Value.OrderBy(t => t.Name, StringComparer.Ordinal).ToList();
                if (list.Count > 1)
                {
                    var names = string.Join(", ", list.Select(t => t.Name));
                    foreach (var impl in list)
                    {
                        end.ReportDiagnostic(Diagnostic.Create(
                            Descriptors.LS2087,
                            impl.Locations[0],
                            pair.Key,
                            names));
                    }
                }
            }
        });
    }
}
#pragma warning restore SA1600, SA1611, SA1615
