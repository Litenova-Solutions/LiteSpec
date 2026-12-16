using System;
using System.Collections.Immutable;
using System.Globalization;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Traceability;

/// <summary>
///     LS5016: an <c>implements</c> mark carries a facet its kind does not declare, carries the
///     wrong facet for its contract, or omits the facet a supporting kind requires. Primary
///     kinds carry bare marks only; supporting kinds carry the facet that names the record part
///     they implement or support. A <c>proves</c> mark on a test method carries the proof plane
///     its scenario or rule proof runs at, one of the closed planes domain, integration, http,
///     or live; a bare proves mark and every other proves target carry no plane. The diagnostic
///     carries the facet the mark must carry, or an empty facet when it must carry none, so a
///     code fix can correct the mark in place.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MarkFacetAnalyzer : TraceabilityAnalyzer
{
    /// <summary>The diagnostic property naming the facet the mark must carry, or empty when it must carry none.</summary>
    public const string ExpectedFacetProperty = "expectedFacet";

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.MarkFacet);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer != ArchitectureLayer.None;

    /// <summary>Registers the analysis actions for the mark facet analyzer rule with the compilation context.</summary>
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
        var specific = kind is null ? null : SpecificFacet(type, kind.Value);

        if (kind is null)
        {
            var contract = ContractFacet(type);

            if (contract is not null)
            {
                kind = CodeKind.PipelineDefinition;
                specific = contract;
            }
            else if (IsJobPartName(type.Name) && HasJobMark(type))
            {
                kind = CodeKind.JobPart;
                specific = SpecificFacet(type, CodeKind.JobPart);
            }
            else if (ImplementsValidatorContract(type))
            {
                kind = CodeKind.Validator;
                specific = "validation";
            }
        }

        if (kind is null)
        {
            return;
        }

        AnalyzeMarks(context, state, type, kind.Value, specific);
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

        var kind = KindReader.KindOf(method, state.Kinds);

        if (kind is null)
        {
            return;
        }

        AnalyzeMarks(context, state, method, kind.Value, SpecificFacet(null, kind.Value));
    }

    /// <summary>Reports LS5016 for every implements mark whose facet its kind does not declare.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="state">The traceability context that carries the records and shared lookups for the compilation.</param>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <param name="kind">The LiteSpec kind of the element under inspection.</param>
    /// <param name="specificFacet">The one facet the symbol's contract or name requires, or null when none is determined.</param>
    private static void AnalyzeMarks(
        SymbolAnalysisContext context,
        TraceabilityContext state,
        ISymbol symbol,
        CodeKind kind,
        string? specificFacet)
    {
        var facets = MarkRules.FacetsOf(kind);

        foreach (var member in Declarations(symbol))
        {
            foreach (var mark in MarkReader.Read(member))
            {
                if (mark.Verb == MarkVerb.Proves && kind is CodeKind.Test or CodeKind.BrowserTest)
                {
                    AnalyzeProvesMark(context, state, symbol, member, mark);
                    continue;
                }

                if (mark.Verb != MarkVerb.Implements || IsOperationAnchor(symbol, mark))
                {
                    continue;
                }

                AnalyzeMark(context, state, symbol, member, mark, kind, facets, specificFacet);
            }
        }
    }

    /// <summary>
    ///     Reports LS5016 when a <c>proves</c> mark on a test carries a plane its closed
    ///     vocabulary does not declare, or a malformed plane, on a scenario or rule claim.
    ///     A bare proves mark carries no plane and reads clean, and a proves mark naming
    ///     any other record keeps its number sign whole and reads clean here.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="state">The traceability context that carries the records and shared lookups for the compilation.</param>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <param name="member">The member declaration under inspection.</param>
    /// <param name="mark">The proves mark read from the element.</param>
    private static void AnalyzeProvesMark(
        SymbolAnalysisContext context,
        TraceabilityContext state,
        ISymbol symbol,
        MemberDeclarationSyntax member,
        Mark mark)
    {
        var hash = mark.RawId.IndexOf('#');

        if (hash < 0 || !Identifiers.IsProofPlaneTarget(mark.RawId.Substring(0, hash)))
        {
            return;
        }

        if (mark.HasMalformedFacet || !Identifiers.IsProofPlane(mark.Facet))
        {
            ReportMark(context, state, symbol, member, mark, string.Empty, true);
        }
    }

    /// <summary>Reports LS5016 when the one mark's facet violates its kind.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="state">The traceability context that carries the records and shared lookups for the compilation.</param>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <param name="member">The member declaration under inspection.</param>
    /// <param name="mark">The mark read from the element.</param>
    /// <param name="kind">The LiteSpec kind of the element under inspection.</param>
    /// <param name="facets">The closed facet vocabulary of the kind.</param>
    /// <param name="specificFacet">The one facet the symbol's contract or name requires, or null when none is determined.</param>
    private static void AnalyzeMark(
        SymbolAnalysisContext context,
        TraceabilityContext state,
        ISymbol symbol,
        MemberDeclarationSyntax member,
        Mark mark,
        CodeKind kind,
        System.Collections.Generic.IReadOnlyList<string> facets,
        string? specificFacet)
    {
        if (mark.HasMalformedFacet)
        {
            if (mark.RawId.Length == 0)
            {
                return;
            }

            var malformedExpected = facets.Count == 0 || kind == CodeKind.Technical ? string.Empty : specificFacet;
            ReportMark(context, state, symbol, member, mark, malformedExpected, malformedExpected is not null);
            return;
        }

        if (facets.Count == 0)
        {
            if (mark.Facet is not null)
            {
                ReportMark(context, state, symbol, member, mark, string.Empty, true);
            }

            return;
        }

        if (kind == CodeKind.Technical)
        {
            if (mark.Facet is not null && !MarkRules.AcceptsFacet(kind, mark.RawId, mark.Facet))
            {
                ReportMark(context, state, symbol, member, mark, string.Empty, true);
            }

            return;
        }

        if (mark.Facet is null)
        {
            ReportMark(context, state, symbol, member, mark, specificFacet, specificFacet is not null);
        }
        else if (!MarkRules.AcceptsFacet(kind, mark.RawId, mark.Facet))
        {
            ReportMark(context, state, symbol, member, mark, specificFacet, specificFacet is not null);
        }
        else if (specificFacet is not null
            && !string.Equals(mark.Facet, specificFacet, StringComparison.Ordinal))
        {
            ReportMark(context, state, symbol, member, mark, specificFacet, true);
        }
    }

    /// <summary>Reports LS5016 on the mark unless a live waiver covers it, with the expected facet as a property.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="state">The traceability context that carries the records and shared lookups for the compilation.</param>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <param name="member">The member declaration under inspection.</param>
    /// <param name="mark">The mark read from the element.</param>
    /// <param name="expectedFacet">The facet the mark must carry, or empty when it must carry none.</param>
    /// <param name="includeExpected">Whether the diagnostic carries the expected facet property for a code fix.</param>
    private static void ReportMark(
        SymbolAnalysisContext context,
        TraceabilityContext state,
        ISymbol symbol,
        MemberDeclarationSyntax member,
        Mark mark,
        string? expectedFacet,
        bool includeExpected)
    {
        var location = MarkLocation(member, mark);
        var path = location.SourceTree?.FilePath ?? string.Empty;
        var line = location.SourceTree is null
            ? 1
            : location.SourceTree.GetLineSpan(location.SourceSpan).StartLinePosition.Line + 1;
        var finding = new Finding(
            "mark-facet-invalid",
            Descriptors.MarkFacet.Title.ToString(CultureInfo.InvariantCulture),
            path,
            line,
            BaseIdOf(mark));

        if (state.IsKnown(finding))
        {
            return;
        }

        var properties = includeExpected
            ? ImmutableDictionary<string, string?>.Empty.Add(ExpectedFacetProperty, expectedFacet ?? string.Empty)
            : ImmutableDictionary<string, string?>.Empty;

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.MarkFacet,
            location,
            properties,
            symbol.Name,
            FacetTextOf(mark),
            BaseIdOf(mark)));
    }

    /// <summary>
    ///     The one facet a symbol must carry: the facet of its pipeline definition contract, the
    ///     facet its job part name states, the facet its transport namespace states, or the only
    ///     facet its kind declares. Null when the kind declares several facets and nothing
    ///     determines the one this symbol carries.
    /// </summary>
    /// <param name="type">The type under inspection, or null for a method.</param>
    /// <param name="kind">The LiteSpec kind of the element under inspection.</param>
    /// <returns>The required facet, or null when none is determined.</returns>
    private static string? SpecificFacet(INamedTypeSymbol? type, CodeKind kind)
    {
        var facets = MarkRules.FacetsOf(kind);

        if (facets.Count == 0)
        {
            return null;
        }

        if (type is null)
        {
            return facets.Count == 1 ? facets[0] : null;
        }

        switch (kind)
        {
            case CodeKind.PipelineDefinition:
                return ContractFacet(type);
            case CodeKind.JobPart:
                return JobPartFacet(type.Name);
            case CodeKind.TransportPart:
                return TransportFacet(type);
            default:
                return facets.Count == 1 ? facets[0] : null;
        }
    }

    /// <summary>The facet a pipeline definition contract requires, read from the implemented contract names.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The required facet, or null when no known contract reads.</returns>
    private static string? ContractFacet(INamedTypeSymbol type)
    {
        foreach (var contract in type.AllInterfaces)
        {
            switch (contract.Name)
            {
                case "IAuthorizationDefinition":
                    return "authorization";
                case "IAuditDefinition":
                case "IAuditTargetDefinition":
                    return "audit";
                case "ITenancyDefinition":
                    return "tenancy";
                case "IIdempotencyDefinition":
                    return "idempotency";
                case "IHoldDefinition":
                    return "hold";
                case "IMessageDefinition":
                    if (contract.TypeArguments.Length == 2
                        && contract.TypeArguments[1].Name is "RequiredAuthorization" or "RequiredSelf")
                    {
                        return "authorization";
                    }

                    break;
            }
        }

        return null;
    }

    /// <summary>The facet a job part name states: a schedule, a selection, or a validation part.</summary>
    /// <param name="name">The simple type name.</param>
    /// <returns>The required facet, or null when the name states none.</returns>
    private static string? JobPartFacet(string name)
    {
        if (name.EndsWith("Schedule", StringComparison.Ordinal))
        {
            return "schedule";
        }

        if (name.EndsWith("Selection", StringComparison.Ordinal))
        {
            return "selection";
        }

        return name.EndsWith("Validator", StringComparison.Ordinal) ? "validation" : null;
    }

    /// <summary>The facet a transport part's namespace or name states: request or response.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The required facet, or null when neither states one.</returns>
    private static string? TransportFacet(INamedTypeSymbol type)
    {
        for (var current = type.ContainingNamespace; current is not null && !current.IsGlobalNamespace; current = current.ContainingNamespace)
        {
            if (string.Equals(current.Name, "Requests", StringComparison.Ordinal))
            {
                return "request";
            }

            if (string.Equals(current.Name, "Responses", StringComparison.Ordinal))
            {
                return "response";
            }
        }

        if (type.Name.EndsWith("Response", StringComparison.Ordinal))
        {
            return "response";
        }

        return type.Name.EndsWith("Request", StringComparison.Ordinal) ? "request" : null;
    }

    /// <summary>Whether the type implements a validator contract.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when a validator contract reads among its interfaces.</returns>
    private static bool ImplementsValidatorContract(INamedTypeSymbol type)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name is "IValidator" or "IMessageValidator" or "ICommandValidator" or "IQueryValidator")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the type name states a job part: it ends in Schedule or Selection.</summary>
    /// <param name="name">The simple type name.</param>
    /// <returns>True when the name states a job part.</returns>
    private static bool IsJobPartName(string name) =>
        name.EndsWith("Schedule", StringComparison.Ordinal)
        || name.EndsWith("Selection", StringComparison.Ordinal);

    /// <summary>Whether any implements mark on the type names a job record.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when a job mark reads on the type.</returns>
    private static bool HasJobMark(INamedTypeSymbol type)
    {
        foreach (var mark in MarksOf(type))
        {
            if (mark.Verb == MarkVerb.Implements
                && mark.RecordId.StartsWith("job/", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Whether the mark is a method-level operation anchor on a port or adapter method: an
    ///     <c>external-system/&lt;id&gt;#&lt;operation&gt;</c> mark on a method names the operation
    ///     the method serves, not a facet of the system record.
    /// </summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <param name="mark">The mark read from the element.</param>
    /// <returns>True when the mark is a method operation anchor.</returns>
    private static bool IsOperationAnchor(ISymbol symbol, Mark mark) =>
        symbol is IMethodSymbol
        && mark.Facet is not null
        && mark.RecordId.StartsWith("external-system/", StringComparison.Ordinal);

    /// <summary>The bare record identifier of a mark: its text before any number sign.</summary>
    /// <param name="mark">The mark read from the element.</param>
    /// <returns>The bare record identifier.</returns>
    private static string BaseIdOf(Mark mark)
    {
        var hash = mark.RawId.IndexOf('#');

        return hash < 0 ? mark.RecordId : mark.RawId.Substring(0, hash);
    }

    /// <summary>The facet text a mark carries for the diagnostic message: its facet, its malformed suffix, or empty.</summary>
    /// <param name="mark">The mark read from the element.</param>
    /// <returns>The facet text as written after the number sign, or empty.</returns>
    private static string FacetTextOf(Mark mark)
    {
        if (mark.Facet is not null)
        {
            return mark.Facet;
        }

        var hash = mark.RawId.IndexOf('#');

        return hash < 0 ? string.Empty : mark.RawId.Substring(hash + 1);
    }
}
