using System.Collections.Immutable;
using System.Threading;
using LiteSpec.Analyzers.Generation.Sources;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Generation;

/// <summary>
/// Writes the runtime values the records state into the consumer's code: the mark attributes
/// for the attribute style, an event's Classification, a rule exception's Code, the assembly
/// registry, one constant per permission, and one entry per role. The project file and the
/// record files arrive as additional files; with no project file, or settings that fail to
/// parse, the generator stays silent, as it does in the Kernel, which generates
/// nothing. Without an Implementation claim it also writes no
/// source and reports no diagnostic, whatever the records state. The claims read the project
/// file among the additional files when one is present, with the build properties deciding the
/// layers they set. Every pipeline model holds
/// strings and equatable arrays only, so an edit to an unrelated file reruns nothing the edit
/// cannot change.
/// </summary>
/// <follows>litespec/packs/dotnet/stack#generate-runtime-values-from-the-records</follows>
/// <follows>litespec/packs/dotnet/stack#generate-the-registry-permissions-and-roles-from-the-records</follows>
/// <follows>litespec/core/access#scope-every-role-to-its-one-reach</follows>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
/// <follows>litespec/core/scope#claim-the-record-layers-the-project-uses</follows>
[Generator]
public sealed class LiteSpecGenerator : IIncrementalGenerator
{
    /// <summary>The tracked step name of the record-reading stage.</summary>
    internal const string RecordsStepName = "LiteSpecRecords";

    /// <summary>The xUnit v3 trait attribute, detected by type name in the compilation.</summary>
    internal const string XunitTraitAttributeName = "Xunit.v3.ITraitAttribute";

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var records = context.AdditionalTextsProvider
            .Collect()
            .Select(static (texts, cancellationToken) => RecordModel.Read(texts, cancellationToken))
            .WithTrackingName(RecordsStepName);

        var marked = context.SyntaxProvider
            .CreateSyntaxProvider(
                predicate: static (node, _) => MarkedType.IsCandidate(node),
                transform: static (syntax, _) => MarkedType.Read(syntax))
            .Where(static type => type is not null)
            .Select(static (type, _) => type!);

        var assemblyName = context.CompilationProvider
            .Select(static (compilation, _) => compilation.AssemblyName ?? string.Empty);
        var xunit = context.CompilationProvider
            .Select(static (compilation, _) =>
                compilation.GetTypeByMetadataName(XunitTraitAttributeName) is not null);
        var host = assemblyName.Combine(xunit)
            .Select(static (combined, _) => HostModel.Create(combined.Left, combined.Right));

        var configClaims = context.AnalyzerConfigOptionsProvider
            .Select(static (options, _) => (
                Claims: ClaimGate.Declared(options),
                HasImplementation: HasBuildKey(options, ClaimGate.ImplementationKey),
                HasProof: HasBuildKey(options, ClaimGate.ProofKey)));

        var fileClaims = context.AdditionalTextsProvider
            .Collect()
            .Select(static (texts, cancellationToken) => DeclaredFromProjectFile(texts, cancellationToken));

        var claims = configClaims.Combine(fileClaims)
            .Select(static (combined, _) => MergeClaims(combined.Left, combined.Right));

        var input = records.Combine(marked.Collect()).Combine(host).Combine(claims);
        context.RegisterSourceOutput(input, static (production, combined) =>
        {
            if (!ClaimGate.RunsTraceability(combined.Right))
            {
                return;
            }

            GeneratedSourceWriter.Execute(production, combined.Left.Left.Left, combined.Left.Left.Right, combined.Left.Right);
        });
    }

    /// <summary>Returns true when the build sets the build property key, empty included; otherwise false.</summary>
    /// <param name="options">The analyzer configuration options carrying the build properties.</param>
    /// <param name="key">The build property key under inspection.</param>
    /// <returns>True when the key is present in the global options.</returns>
    private static bool HasBuildKey(AnalyzerConfigOptionsProvider options, string key) =>
        options.GlobalOptions.TryGetValue(key, out _);

    /// <summary>Reads the claim the project file among the additional files states, or null when none reads there.</summary>
    /// <param name="texts">Every additional file.</param>
    /// <param name="cancellationToken">The pipeline cancellation token.</param>
    /// <returns>The project file claim, or null when no project file is present or none parses.</returns>
    private static LayerClaims? DeclaredFromProjectFile(ImmutableArray<AdditionalText> texts, CancellationToken cancellationToken)
    {
        foreach (var text in texts)
        {
            if (!ProjectPaths.IsProjectFile(text.Path))
            {
                continue;
            }

            if (text.GetText(cancellationToken)?.ToString() is not string content)
            {
                continue;
            }

            if (ProjectSettings.TryParse(content, out var settings, out _))
            {
                return settings.Layers;
            }
        }

        return null;
    }

    /// <summary>Merges the project file claim with the build property claim, as the analyzer claim gate does.</summary>
    /// <param name="config">The claim and the build keys the build properties set.</param>
    /// <param name="fromFile">The claim the project file states, or null when it states none.</param>
    /// <returns>The merged claim: a build property the build set decides its layer, empty included.</returns>
    private static LayerClaims MergeClaims(
        (LayerClaims Claims, bool HasImplementation, bool HasProof) config, LayerClaims? fromFile)
    {
        if (fromFile is null)
        {
            return config.Claims;
        }

        return new LayerClaims(
            fromFile.Intent,
            fromFile.Behavior,
            config.HasImplementation ? config.Claims.Implementation : fromFile.Implementation,
            config.HasProof ? config.Claims.Proof : fromFile.Proof);
    }
}
