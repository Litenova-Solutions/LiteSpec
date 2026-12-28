using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Naming;

/// <summary>LS2005: a command handler ends in CommandHandler and a query handler in QueryHandler. LS2007 owns reaction names.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HandlerNamingAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2005);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application || layer == ArchitectureLayer.ModuleApi || layer == ArchitectureLayer.Infrastructure || layer == ArchitectureLayer.Worker;

    /// <summary>
    ///     Registers the analysis actions for the handler naming analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => Analyze(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Analyzes the void.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Class)
        {
            return;
        }

        var isModuleApi = scope.LayerOf(type) == ArchitectureLayer.ModuleApi;
        var hasCommandOrQueryOrEvent = false;
        string? messageHandlerContract = null;

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name == "ICommandHandler")
            {
                hasCommandOrQueryOrEvent = true;
                CheckSuffix(context, type, "ICommandHandler", "CommandHandler");
            }
            else if (contract.Name == "IQueryHandler")
            {
                hasCommandOrQueryOrEvent = true;
                CheckSuffix(context, type, "IQueryHandler", "QueryHandler");
            }
            else if (contract.Name == "IEventHandler")
            {
                hasCommandOrQueryOrEvent = true;
            }
            else if (contract.Name is "IAsyncMessageHandler" or "IStreamMessageHandler")
            {
                messageHandlerContract = contract.Name;
            }
        }

        if (isModuleApi && !hasCommandOrQueryOrEvent && messageHandlerContract is not null)
        {
            CheckSuffix(context, type, messageHandlerContract, "OperationHandler");
        }
    }

    /// <summary>Checks the suffix.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="type">The type under inspection.</param>
    /// <param name="contract">The interface contract under inspection.</param>
    /// <param name="suffix">The suffix the name must carry or lose.</param>
    private static void CheckSuffix(
        SymbolAnalysisContext context, INamedTypeSymbol type, string contract, string suffix)
    {
        if (!type.Name.EndsWith(suffix, StringComparison.Ordinal))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2005, type.Locations[0], type.Name, contract, suffix));
        }
    }
}
