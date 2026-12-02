using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;

namespace LiteSpec.Cli.Audit;

/// <summary>The UI settings the browser audit passes to the audit script under <c>policy</c>: sensor levels, copy, breadcrumbs, the control gap and the route shift limit. Drawing vocabulary stays out: the package fixes destructive tone.</summary>
/// <follows>litespec/core/ui-verification#read-ui-settings-from-the-project-file</follows>
static class AuditPolicy
{
    /// <summary>Builds the policy object from the consumer configuration: sensor levels, copy, breadcrumbs, the control gap and the route shift limit.</summary>
    /// <param name="config">The consumer configuration holding the UI settings.</param>
    /// <returns>The policy object the audit script reads.</returns>
    internal static JsonObject Build(ConsumerConfig config)
    {
        var levels = new JsonObject();

        foreach (var pair in config.UiVerification.Checks)
        {
            levels[pair.Key] = pair.Value;
        }

        var acronyms = new JsonArray();

        foreach (var acronym in config.UiCopy.Acronyms)
        {
            acronyms.Add((JsonNode)JsonValue.Create(acronym));
        }

        var properNouns = new JsonArray();

        foreach (var noun in config.UiCopy.ProperNouns)
        {
            properNouns.Add((JsonNode)JsonValue.Create(noun));
        }

        var locales = new JsonObject();

        foreach (var pair in config.UiCopy.Locales)
        {
            locales[pair.Key] = new JsonObject { ["casing"] = pair.Value };
        }

        return new JsonObject
        {
            ["levels"] = levels,
            ["copy"] = new JsonObject
            {
                ["casing"] = config.UiCopy.Casing,
                ["buttons"] = OrNull(config.UiCopy.Buttons),
                ["headings"] = OrNull(config.UiCopy.Headings),
                ["tabs"] = OrNull(config.UiCopy.Tabs),
                ["breadcrumbs"] = OrNull(config.UiCopy.Breadcrumbs),
                ["acronyms"] = acronyms,
                ["properNouns"] = properNouns,
                ["locales"] = locales,
            },
            ["breadcrumbs"] = new JsonObject
            {
                ["mode"] = config.UiBreadcrumbs.Mode,
                ["includeActiveTab"] = config.UiBreadcrumbs.IncludeActiveTab,
            },
            ["controlGapPx"] = config.UiVerification.ControlGapPx,
            ["routeStability"] = new JsonObject
            {
                ["maxShift"] = config.UiVerification.RouteStabilityMaxShift,
            },
        };
    }

    /// <summary>The JSON node for an optional string: the text, or an explicit null when the project states none.</summary>
    /// <param name="value">The stated value, or null.</param>
    /// <returns>The value node, or null for a JSON null.</returns>
    static JsonValue? OrNull(string? value) =>
        value is null ? null : JsonValue.Create(value);
}
