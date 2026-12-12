using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;

namespace LiteSpec.Cli.Audit;

/// <summary>The UI settings the browser audit passes to the audit script under <c>policy</c>: the sensor levels, and the level of each route-health code.</summary>
/// <follows>litespec/core/ui-verification#read-ui-settings-from-the-project-file</follows>
static class AuditPolicy
{
    /// <summary>The level each route-health code reads when the project file does not name a sensor for it: block fails the audit, warn reports only.</summary>
    /// <remarks>The codes of the route-health sweep (8.2). Enforced codes block in 7.0.0; the warn codes flip to block in Phase 7.</remarks>
    internal static readonly IReadOnlyDictionary<string, string> CodeLevels = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["frame-left-edge-drift"] = "block",
        ["text-too-small"] = "block",
        ["target-too-small"] = "block",
        ["command-missing"] = "block",
        ["state-missing"] = "block",
        ["spacing-off-scale"] = "warn",
        ["chrome-doubled"] = "warn",
        ["fact-repeated"] = "warn",
        ["primary-action-count"] = "warn",
        ["command-zone"] = "warn",
        ["card-row-height"] = "warn",
    };

    /// <summary>Builds the policy object from the consumer configuration: the sensor levels.</summary>
    /// <param name="config">The consumer configuration holding the UI settings.</param>
    /// <returns>The policy object the audit script reads.</returns>
    internal static JsonObject Build(ConsumerConfig config)
    {
        var levels = new JsonObject();

        foreach (var pair in config.UiVerification.Checks)
        {
            levels[pair.Key] = pair.Value;
        }

        return new JsonObject
        {
            ["levels"] = levels,
        };
    }

    /// <summary>The level one finding's sensor reads: the project's stated level for a sensor, else the fixed level of a route-health code, else block.</summary>
    /// <param name="config">The consumer configuration holding the sensor levels.</param>
    /// <param name="sensor">The sensor id or the code, or null when the finding names none.</param>
    /// <returns>The level: block, warn or off.</returns>
    internal static string LevelOf(ConsumerConfig config, string? sensor) =>
        sensor is { Length: > 0 } id && config.UiVerification.Checks.TryGetValue(id, out var stated)
            ? stated
            : sensor is { Length: > 0 } code && CodeLevels.TryGetValue(code, out var fixedLevel)
                ? fixedLevel
                : "block";
}
