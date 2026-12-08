using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;

namespace LiteSpec.Cli.Audit;

/// <summary>The UI settings the browser audit passes to the audit script under <c>policy</c>: the sensor levels.</summary>
/// <follows>litespec/core/ui-verification#read-ui-settings-from-the-project-file</follows>
static class AuditPolicy
{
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
}
