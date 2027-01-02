using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Naming;

/// <summary>
///     LS2042: a command result is named after its command and a query result after its query. A result
///     name carries the full message name, so a reader tells which use case the result answers.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ResultNamingAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2042);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application || layer == ArchitectureLayer.Infrastructure || layer == ArchitectureLayer.Worker;

    /// <summary>
    ///     Registers the analysis actions for the result naming analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => Analyze(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Analyzes the message type for the result name its contract carries.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var message = (INamedTypeSymbol)context.Symbol;
        if (message.TypeKind != TypeKind.Class && message.TypeKind != TypeKind.Struct)
        {
            return;
        }

        var isCommandOrQuery = false;
        ITypeSymbol? producedResult = null;

        foreach (var contract in message.AllInterfaces)
        {
            if (contract.TypeArguments.Length != 1)
            {
                continue;
            }

            if (contract.Name == "ICommand")
            {
                isCommandOrQuery = true;
                CheckResult(context, message, contract.TypeArguments[0], "Command");
            }
            else if (contract.Name == "IQuery")
            {
                isCommandOrQuery = true;
                CheckResult(context, message, contract.TypeArguments[0], "Query");
            }
            else if (contract.Name == "IProducesResult")
            {
                producedResult = contract.TypeArguments[0];
            }
        }

        if (!isCommandOrQuery && producedResult is not null && message.Name.EndsWith("Operation", StringComparison.Ordinal))
        {
            CheckResult(context, message, producedResult, "Operation");
        }
    }

    /// <summary>Checks the result type against the name the message requires.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="message">The message type under inspection.</param>
    /// <param name="result">The result type the message contract carries.</param>
    /// <param name="kind">The message kind under inspection.</param>
    private static void CheckResult(
        SymbolAnalysisContext context, INamedTypeSymbol message, ITypeSymbol result, string kind)
    {
        if (!message.Name.EndsWith(kind, StringComparison.Ordinal))
        {
            return;
        }

        var expected = message.Name + "Result";
        var actual = ResultNameOf(result);
        if (!actual.Equals(expected, StringComparison.Ordinal)
            && message.Locations.Length > 0
            && message.Locations[0].IsInSource)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2042, message.Locations[0], actual, message.Name, expected));
        }
    }

    /// <summary>Returns the display name of the result type, unwrapping a nullable value type.</summary>
    /// <param name="result">The result type the message contract carries.</param>
    /// <returns>The display name of the result type.</returns>
    private static string ResultNameOf(ITypeSymbol result)
    {
        var current = result;
        if (current is INamedTypeSymbol nullable
            && nullable.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
            && nullable.TypeArguments.Length == 1)
        {
            current = nullable.TypeArguments[0];
        }

        if (current is INamedTypeSymbol named)
        {
            return named.Name;
        }

        return current.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
    }
}
