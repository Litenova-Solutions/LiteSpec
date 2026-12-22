using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2086: command and query handlers never inject pipeline-owned authorization or audit trail collaborators.</summary>
/// <follows>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
#pragma warning disable SA1600, SA1611, SA1615
public sealed class PipelineStageLeakAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2086);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Application;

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

        var isCommand = type.Name.EndsWith("CommandHandler", StringComparison.Ordinal);
        var isQuery = type.Name.EndsWith("QueryHandler", StringComparison.Ordinal);
        if (!isCommand && !isQuery)
        {
            return;
        }

        foreach (var ctor in type.InstanceConstructors)
        {
            foreach (var parameter in ctor.Parameters)
            {
                if (string.Equals(parameter.Type.Name, "IAccessAuthorizer", StringComparison.Ordinal)
                    || (isCommand && string.Equals(parameter.Type.Name, "IAuditTrail", StringComparison.Ordinal)))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS2086,
                        parameter.Locations[0],
                        type.Name,
                        parameter.Type.Name));
                }
            }
        }
    }
}
#pragma warning restore SA1600, SA1611, SA1615
