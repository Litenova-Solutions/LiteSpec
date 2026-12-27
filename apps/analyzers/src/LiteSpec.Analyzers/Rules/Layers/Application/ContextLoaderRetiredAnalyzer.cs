using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2102: forbids retired ContextLoader and IMessageContext patterns in Application types.</summary>
/// <follows>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ContextLoaderRetiredAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2102);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => Analyze(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Flags types implementing retired context-loader interfaces or injecting IMessageContext.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="scope">The layer file scope.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Class || !scope.AppliesTo(type))
        {
            return;
        }

        var path = type.Locations.FirstOrDefault()?.SourceTree?.FilePath ?? string.Empty;
        if (path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        foreach (var iface in type.AllInterfaces)
        {
            if (iface.Name is "ICommandContextLoader" or "IQueryContextLoader" or "IMessageContextLoader")
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2102,
                    type.Locations.FirstOrDefault(),
                    type.Name,
                    iface.Name));
                return;
            }
        }

        foreach (var ctor in type.InstanceConstructors)
        {
            foreach (var parameter in ctor.Parameters)
            {
                if (parameter.Type.Name.Equals("IMessageContext", StringComparison.Ordinal))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS2102,
                        parameter.Locations.FirstOrDefault() ?? type.Locations.FirstOrDefault(),
                        type.Name,
                        parameter.Type.Name));
                    return;
                }
            }
        }
    }
}
