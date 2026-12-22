using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Threading;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.LayerMap;

/// <summary>
///     Whether a rule runs for the record layers the project claims. The traceability rules
///     (<c>LS5001</c> and above) run when Implementation is claimed with either practice.
///     The test rules (<c>LS4001</c> to <c>LS4010</c>) run when Proof is claimed with either practice.
///     Every other rule states LiteSpec's practice for Implementation and runs only when that
///     practice is <c>litespec</c>. A layer left out of the claim runs nothing for it.
/// </summary>
/// <follows>litespec/core/scope#claim-the-record-layers-the-project-uses</follows>
internal static class ClaimGate
{
    /// <summary>The analyzer config key the package's build props make visible for Implementation.</summary>
    public const string ImplementationKey = "build_property.LiteSpecImplementation";

    /// <summary>The analyzer config key the package's build props make visible for Proof.</summary>
    public const string ProofKey = "build_property.LiteSpecProof";

    /// <summary>The analyzer config key the package's build props make visible for the declared layer.</summary>
    public const string LayerKey = "build_property.LiteSpecLayer";

    /// <summary>The file classification rule, which runs when either Implementation or Proof follows LiteSpec's practice.</summary>
    private const string UnclassifiedFileRule = "LS5015";

    /// <summary>The first test rule number; test rules run from LS4001 through LS4010.</summary>
    private const int FirstTestRule = 4001;

    /// <summary>The last test rule number; test rules run from LS4001 through LS4010.</summary>
    private const int LastTestRule = 4010;

    /// <summary>Reads each analyzer options' claim once, so the project file text reads at most once per compilation.</summary>
    private static readonly ConditionalWeakTable<AnalyzerOptions, LayerClaims> Cache = new ConditionalWeakTable<AnalyzerOptions, LayerClaims>();

    /// <summary>
    ///     Reads the claim from the project file among the additional files, parsed as structured
    ///     YAML, and falls back to the build properties when no project file is present there.
    ///     A build property the build sets still decides its layer over the project file, empty
    ///     included; a layer no build property sets reads as the project file states it.
    ///     Only the project file's text reads here, never a record file's, and the result is
    ///     cached per analyzer options instance, so one compilation reads that text once.
    /// </summary>
    /// <param name="options">The analyzer options carrying the additional files and build properties.</param>
    /// <returns>The record layers the compilation claims.</returns>
    public static LayerClaims Declared(AnalyzerOptions options) =>
        Cache.GetValue(options, DeclaredCore);

    /// <summary>
    ///     Reads the claim from the build properties. A property the build does not set reads as
    ///     <c>litespec</c>, which is what a project file with no layers claims; an empty property
    ///     means the project file leaves that layer out.
    /// </summary>
    /// <param name="provider">The analyzer configuration options.</param>
    /// <returns>The record layers the compilation claims.</returns>
    public static LayerClaims Declared(AnalyzerConfigOptionsProvider provider)
    {
        var global = provider.GlobalOptions;
        return new LayerClaims(true, true, Practice(global, ImplementationKey), Practice(global, ProofKey));
    }

    /// <summary>Reads the declared layer the build sets through the LiteSpecLayer property, or null when it sets none.</summary>
    /// <param name="provider">The analyzer configuration options.</param>
    /// <returns>The declared layer name, or null when the build sets none.</returns>
    public static string? DeclaredLayer(AnalyzerConfigOptionsProvider provider) =>
        provider.GlobalOptions.TryGetValue(LayerKey, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value.Trim()
            : null;

    /// <summary>Whether the build declares a non-empty LiteSpecLayer property whose value maps to no known architecture layer.</summary>
    /// <param name="provider">The analyzer configuration options.</param>
    /// <returns>True when LiteSpecLayer holds an unrecognized value; otherwise false.</returns>
    public static bool HasUnknownDeclaredLayer(AnalyzerConfigOptionsProvider provider) =>
        DeclaredLayer(provider) is { Length: > 0 } declared
        && ArchitectureLayerResolver.Parse(declared) == ArchitectureLayer.Unknown;

    /// <summary>Whether the traceability rules run: Implementation is claimed with either practice.</summary>
    /// <param name="claims">The claim.</param>
    /// <returns>True when the traceability rules run; otherwise false.</returns>
    public static bool RunsTraceability(LayerClaims claims) =>
        claims.Covers(RecordLayer.Implementation, trace: true);

    /// <summary>Whether the architecture and layer rules run: Implementation follows LiteSpec's practice.</summary>
    /// <param name="claims">The claim.</param>
    /// <returns>True when the architecture and layer rules run; otherwise false.</returns>
    public static bool RunsLayerRules(LayerClaims claims) =>
        claims.Covers(RecordLayer.Implementation, trace: false);

    /// <summary>Whether every diagnostic the rule reports runs under the claim.</summary>
    /// <param name="claims">The claim.</param>
    /// <param name="diagnostics">The diagnostics the rule reports.</param>
    /// <returns>True when the rule runs under the claim; otherwise false.</returns>
    public static bool Allows(LayerClaims claims, ImmutableArray<DiagnosticDescriptor> diagnostics)
    {
        foreach (var diagnostic in diagnostics)
        {
            if (diagnostic.Id == UnclassifiedFileRule)
            {
                if (!claims.Covers(RecordLayer.Implementation, trace: false)
                    && !claims.Covers(RecordLayer.Proof, trace: false))
                {
                    return false;
                }

                continue;
            }

            var (layer, trace) = Governs(diagnostic.Id);
            if (!claims.Covers(layer, trace))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Reads the claim for one analyzer options instance, merging the project file and the build properties.</summary>
    /// <param name="options">The analyzer options carrying the additional files and build properties.</param>
    /// <returns>The record layers the compilation claims.</returns>
    private static LayerClaims DeclaredCore(AnalyzerOptions options)
    {
        if (DeclaredFromProjectFile(options) is not LayerClaims fromFile)
        {
            return Declared(options.AnalyzerConfigOptionsProvider);
        }

        var global = options.AnalyzerConfigOptionsProvider.GlobalOptions;
        return new LayerClaims(
            fromFile.Intent,
            fromFile.Behavior,
            global.TryGetValue(ImplementationKey, out _) ? Practice(global, ImplementationKey) : fromFile.Implementation,
            global.TryGetValue(ProofKey, out _) ? Practice(global, ProofKey) : fromFile.Proof);
    }

    /// <summary>Reads the claim from the project file among the additional files, or null when none reads there.</summary>
    /// <param name="options">The analyzer options carrying the additional files.</param>
    /// <returns>The claim the project file states, or null when no project file is present or none parses.</returns>
    private static LayerClaims? DeclaredFromProjectFile(AnalyzerOptions options)
    {
        foreach (var file in options.AdditionalFiles)
        {
            if (!ProjectPaths.IsProjectFile(file.Path))
            {
                continue;
            }

            if (file.GetText(CancellationToken.None) is not { } text)
            {
                continue;
            }

            if (ProjectSettings.TryParse(text.ToString(), out var settings, out _))
            {
                return settings.Layers;
            }
        }

        return null;
    }

    /// <summary>The record layer and whether the diagnostic ties it to the records.</summary>
    /// <param name="id">The diagnostic identifier, such as LS5003.</param>
    /// <returns>The layer the diagnostic governs, and its trace flag.</returns>
    private static (RecordLayer Layer, bool Trace) Governs(string id)
    {
        if (IsTraceability(id))
        {
            return (RecordLayer.Implementation, true);
        }

        return IsTestRule(id)
            ? (RecordLayer.Proof, true)
            : (RecordLayer.Implementation, false);
    }

    /// <summary>Reads one explicit practice from the build properties, or null when the build sets none for it.</summary>
    /// <param name="options">The global options.</param>
    /// <param name="key">The property key.</param>
    /// <returns>The practice the build sets, or null when it sets none or an empty value.</returns>
    private static LayerPractice? ExplicitPractice(AnalyzerConfigOptions options, string key)
    {
        if (!options.TryGetValue(key, out var value) || value.Trim().Length == 0)
        {
            return null;
        }

        return value.Trim() == "own" ? LayerPractice.Own : LayerPractice.LiteSpec;
    }

    /// <summary>Reads one practice from the build properties.</summary>
    /// <param name="options">The global options.</param>
    /// <param name="key">The property key.</param>
    /// <returns>The practice, or null when the property is set empty.</returns>
    private static LayerPractice? Practice(AnalyzerConfigOptions options, string key) =>
        ExplicitPractice(options, key) is { } practice
            ? practice
            : options.TryGetValue(key, out _)
                ? null
                : LayerPractice.LiteSpec;

    /// <summary>Returns the numeric part of a diagnostic identifier such as LS5003, or null when it carries none.</summary>
    /// <param name="id">The diagnostic identifier, such as LS5003.</param>
    /// <returns>The rule number, or null when the identifier names no numbered rule.</returns>
    private static int? RuleNumber(string id) =>
        id.Length == 6
        && id.StartsWith("LS", StringComparison.Ordinal)
        && int.TryParse(id.Substring(2), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;

    /// <summary>Whether the diagnostic is a test rule, LS4001 to LS4010.</summary>
    /// <param name="id">The diagnostic identifier, such as LS4001.</param>
    /// <returns>True when the identifier names a test rule; otherwise false.</returns>
    private static bool IsTestRule(string id) =>
        RuleNumber(id) is int number && number >= FirstTestRule && number <= LastTestRule;

    /// <summary>Whether the diagnostic is a traceability rule, LS5001 and above.</summary>
    /// <param name="id">The diagnostic identifier, such as LS5003.</param>
    /// <returns>True when the identifier names a traceability rule; otherwise false.</returns>
    private static bool IsTraceability(string id) =>
        RuleNumber(id) is int number && number >= 5001;
}
