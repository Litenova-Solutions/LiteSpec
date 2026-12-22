using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Traceability;

/// <summary>
///     LS5003: an element carries more marks than its kind takes, or names one
///     record twice. A state-changing aggregate root method takes one or more
///     implements marks, so several use cases may invoke the same canonical act.
///     A hoisted payload or structural type reads as a technical class in
///     <see cref="KindReader" /> but takes exactly one faceted mark, because it
///     carries one part of one record, such as one event payload row.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MarkCountAnalyzer : TraceabilityAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS5003);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer != ArchitectureLayer.None;

    /// <summary>Registers the analysis actions for the mark count analyzer rule with the compilation context.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="state">The traceability context that carries the records and shared lookups for the compilation.</param>
    private protected override void RegisterTraceability(
        CompilationStartAnalysisContext context, TraceabilityContext state)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeType(c, state, scope), SymbolKind.NamedType);
        context.RegisterSymbolAction(c => AnalyzeMethod(c, state, scope), SymbolKind.Method);
    }

    /// <summary>Analyzes the type.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="state">The traceability context that carries the records and shared lookups for the compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeType(SymbolAnalysisContext context, TraceabilityContext state, FileScope scope)
    {
        var type = (INamedTypeSymbol)context.Symbol;

        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        if (type.IsImplicitlyDeclared || type.TypeKind == TypeKind.Error)
        {
            return;
        }

        var kind = KindReader.KindOf(type, state.Kinds, state.ProjectOf(type));
        var hoisted = kind == CodeKind.Technical && IsHoistedOrStructural(type);
        Analyze(context, state, type, kind, hoisted);
    }

    /// <summary>Analyzes the method.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="state">The traceability context that carries the records and shared lookups for the compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeMethod(SymbolAnalysisContext context, TraceabilityContext state, FileScope scope)
    {
        var method = (IMethodSymbol)context.Symbol;

        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        if (method.IsImplicitlyDeclared || method.MethodKind != MethodKind.Ordinary)
        {
            return;
        }

        Analyze(context, state, method, KindReader.KindOf(method, state.Kinds), hoisted: false);
    }

    /// <summary>Analyzes the marks of one element and reports a count violation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="state">The traceability context that carries the records and shared lookups for the compilation.</param>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <param name="kind">The LiteSpec kind of the element under inspection.</param>
    /// <param name="hoisted">Whether the element is a hoisted payload or structural type that takes exactly one faceted mark.</param>
    private static void Analyze(
        SymbolAnalysisContext context, TraceabilityContext state, ISymbol symbol, CodeKind? kind, bool hoisted)
    {
        if (kind is null)
        {
            return;
        }

        var counted = new List<string>();

        foreach (var member in Declarations(symbol))
        {
            foreach (var mark in MarkReader.Read(member))
            {
                if (kind.Value == CodeKind.Technical && !hoisted
                    ? mark.Verb == MarkVerb.Implements || mark.Verb == MarkVerb.Follows
                    : mark.Verb != MarkVerb.Follows)
                {
                    counted.Add(mark.RecordId);
                }
            }
        }

        var verdict = MarkRules.CheckCount(kind.Value, counted);

        // A state-changing aggregate root method carries one or more implements marks:
        // several use cases may invoke the same canonical act, so distinct marks never
        // violate; naming one record twice still does. A hoisted payload or structural
        // type carries one part of one record, so two distinct marks violate even
        // though a technical class takes one or more.
        var violated = kind.Value == CodeKind.AggregateMethod
            ? verdict.Duplicate is not null
            : hoisted
                ? counted.Count > 1
                : verdict.Violated;

        if (violated)
        {
            TraceabilityReporter.Report(
                state,
                context.ReportDiagnostic,
                Descriptors.LS5003,
                "mark-count-invalid",
                counted.Count > 0 ? counted[0] : null,
                symbol.Locations[0],
                symbol.Name,
                counted.Count);
        }
    }
}
