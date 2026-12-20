using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Verify.Production;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Verify;

/// <summary>
///     Verifies the generated telemetry wiring and its <c>litespec.use_case</c>, <c>litespec.rules</c>,
///     and <c>litespec.refusal</c> tag contracts when a project declares a <c>telemetry-wiring</c> sync target.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal static class TelemetrySmokeAssertion
{
    /// <summary>The finding code raised when a telemetry wiring contract check fails.</summary>
    internal const string FindingCode = "telemetry-wiring-failed";

    /// <summary>The open telemetry attribute for the use case record identifier.</summary>
    internal const string UseCaseAttribute = "litespec.use_case";

    /// <summary>The open telemetry attribute for the rule record identifiers.</summary>
    internal const string RulesAttribute = "litespec.rules";

    /// <summary>The open telemetry attribute for the refusal code.</summary>
    internal const string RefusalAttribute = "litespec.refusal";

    /// <summary>The required tag attributes in generated telemetry wiring and optional readiness payloads.</summary>
    internal static readonly IReadOnlyList<string> RequiredAttributes =
    [
        UseCaseAttribute,
        RulesAttribute,
        RefusalAttribute,
    ];

    /// <summary>A single telemetry contract finding before adaptation to probe or smoke output.</summary>
    /// <param name="Path">The file path associated with the finding.</param>
    /// <param name="Subject">The subject of the finding.</param>
    /// <param name="Message">The diagnostic message.</param>
    internal sealed record TelemetryFinding(string Path, string Subject, string Message);

    /// <summary>Returns whether the consumer declares at least one <c>telemetry-wiring</c> sync target.</summary>
    /// <param name="config">The loaded consumer configuration.</param>
    /// <returns>True when any sync target has kind <c>telemetry-wiring</c>; otherwise false.</returns>
    internal static bool HasTelemetryTarget(ConsumerConfig config) =>
        config.Sync.Any(target => string.Equals(target.Kind, "telemetry-wiring", StringComparison.Ordinal));

    /// <summary>Verifies every declared <c>telemetry-wiring</c> target and returns findings for <c>litespec verify production-smoke</c>.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The production smoke findings, or an empty list when no telemetry-wiring target is configured.</returns>
    internal static IReadOnlyList<ProductionSmokeFinding> ForProductionSmoke(ProjectModel model) =>
        [.. Check(model).Select(finding => new ProductionSmokeFinding(FindingCode, finding.Subject, finding.Message))];

    /// <summary>Verifies every declared <c>telemetry-wiring</c> target and returns findings for <c>litespec verify</c>.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The probe-format findings, or an empty list when no telemetry-wiring target is configured.</returns>
    internal static IReadOnlyList<Finding> ForProbes(ProjectModel model) =>
        [.. Check(model).Select(finding => new Finding(FindingCode, finding.Message, finding.Path, 1, finding.Subject))];

    /// <summary>Verifies all declared <c>telemetry-wiring</c> targets against the records and generated files on disk.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The list of telemetry contract findings, or empty when no target is configured or all contracts pass.</returns>
    internal static IReadOnlyList<TelemetryFinding> Check(ProjectModel model)
    {
        var targets = model.Config.Sync
            .Where(target => string.Equals(target.Kind, "telemetry-wiring", StringComparison.Ordinal))
            .ToList();

        if (targets.Count == 0)
        {
            return [];
        }

        var findings = new List<TelemetryFinding>();
        var projectFile = ConsumerRoot.ProjectFile(model.Config.Root);

        foreach (var target in targets)
        {
            if (!string.Equals(target.Stack, "dotnet", StringComparison.Ordinal))
            {
                findings.Add(new TelemetryFinding(
                    projectFile,
                    target.Kind,
                    $"Sync target '{target.Kind}' does not support stack '{target.Stack}'; use dotnet."));
                continue;
            }

            if (string.IsNullOrWhiteSpace(target.Namespace))
            {
                findings.Add(new TelemetryFinding(
                    projectFile,
                    target.Kind,
                    $"Sync target '{target.Kind}' for stack '{target.Stack}' names no namespace."));
                continue;
            }

            var expectedFiles = new List<SyncPlan.SyncedFile>();
            var errors = new List<string>();
            TelemetryWiringRenderer.Collect(model, target, expectedFiles, errors);

            foreach (var error in errors)
            {
                findings.Add(new TelemetryFinding(projectFile, target.Path, error));
            }

            foreach (var expected in expectedFiles)
            {
                var relativePath = PathText.Relative(model.Config.Root, expected.AbsolutePath);

                if (!File.Exists(expected.AbsolutePath))
                {
                    findings.Add(new TelemetryFinding(
                        expected.AbsolutePath,
                        relativePath,
                        $"Generated telemetry wiring '{relativePath}' is missing; run litespec sync so spans and counters stamp {UseCaseAttribute}, {RulesAttribute}, and {RefusalAttribute}."));
                    continue;
                }

                var actual = File.ReadAllText(expected.AbsolutePath).Replace("\r\n", "\n", StringComparison.Ordinal);
                var contractMissing = false;

                // The wiring file carries the attribute names and helpers; the companion
                // use-case record file declares only the record the wiring references, so
                // the attribute and helper contract applies to the wiring file alone. Both
                // files still fall through to the exact content check below.
                var isWiringFile = Path.GetFileName(expected.AbsolutePath)
                    .EndsWith("TelemetryWiring.generated.cs", StringComparison.Ordinal);

                if (isWiringFile)
                {
                    foreach (var attribute in RequiredAttributes)
                    {
                        if (!actual.Contains($"\"{attribute}\"", StringComparison.Ordinal))
                        {
                            findings.Add(new TelemetryFinding(
                                expected.AbsolutePath,
                                attribute,
                                $"Generated telemetry wiring '{relativePath}' does not declare the '{attribute}' attribute contract."));
                            contractMissing = true;
                        }
                    }

                    if (!actual.Contains("TagActivity(", StringComparison.Ordinal)
                        || !actual.Contains("Tags(", StringComparison.Ordinal))
                    {
                        findings.Add(new TelemetryFinding(
                            expected.AbsolutePath,
                            relativePath,
                            $"Generated telemetry wiring '{relativePath}' does not expose both TagActivity and Tags helpers."));
                        contractMissing = true;
                    }
                }

                if (!contractMissing && !string.Equals(actual, expected.Content, StringComparison.Ordinal))
                {
                    findings.Add(new TelemetryFinding(
                        expected.AbsolutePath,
                        relativePath,
                        $"Generated telemetry wiring '{relativePath}' differs from the records; run litespec sync."));
                }
            }
        }

        return findings;
    }
}
