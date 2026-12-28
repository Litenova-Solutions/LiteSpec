using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Verify.Production;
using LiteSpec.Model;

namespace LiteSpec.Cli.Verify;

/// <summary>
///     Telemetry tag contract constants for <c>litespec.use_case</c>, <c>litespec.rules</c>,
///     and <c>litespec.refusal</c>. Imperative telemetry-wiring code generation is retired in v1.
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

    /// <summary>The required tag attributes for telemetry instrumentation.</summary>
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

    /// <summary>Returns false because imperative <c>telemetry-wiring</c> sync generation is retired.</summary>
    /// <param name="config">The loaded consumer configuration.</param>
    /// <returns>Always false.</returns>
    internal static bool HasTelemetryTarget(ConsumerConfig config) => false;

    /// <summary>Returns no generated telemetry wiring findings for <c>litespec verify production-smoke</c>.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>An empty list.</returns>
    internal static IReadOnlyList<ProductionSmokeFinding> ForProductionSmoke(ProjectModel model) => [];

    /// <summary>Returns no generated telemetry wiring findings for <c>litespec verify</c>.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>An empty list.</returns>
    internal static IReadOnlyList<Finding> ForProbes(ProjectModel model) => [];

    /// <summary>Returns an empty list because generated telemetry wiring is retired.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>An empty list.</returns>
    internal static IReadOnlyList<TelemetryFinding> Check(ProjectModel model) => [];
}
