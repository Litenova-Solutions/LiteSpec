using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Audit;

/// <summary>The UI settings the browser audit passes to the audit script under <c>policy</c>: sensor levels, copy, breadcrumbs, the control gap and the route shift limit. Drawing vocabulary stays out: the package fixes destructive tone.</summary>
/// <follows>litespec/core/ui-verification#read-ui-settings-from-the-project-file</follows>
static class AuditPolicy
{
    /// <summary>Builds the policy object from the consumer configuration: sensor levels, copy, breadcrumbs, the control gap and the route shift limit.</summary>
    /// <param name="config">The consumer configuration holding the UI settings.</param>
    /// <returns>The policy object the audit script reads.</returns>
    internal static JsonObject Build(ConsumerConfig config) => Build(config, []);

    /// <summary>Builds the policy object from the consumer configuration and loaded records, merging cast party and person names into proper nouns.</summary>
    /// <param name="config">The consumer configuration holding the UI settings.</param>
    /// <param name="records">The loaded project records whose cast party and person names become proper nouns.</param>
    /// <returns>The policy object the audit script reads.</returns>
    internal static JsonObject Build(ConsumerConfig config, IReadOnlyList<Record> records)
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
        var seenProperNouns = new HashSet<string>(StringComparer.Ordinal);

        foreach (var noun in config.UiCopy.ProperNouns)
        {
            if (seenProperNouns.Add(noun))
            {
                properNouns.Add((JsonNode)JsonValue.Create(noun));
            }
        }

        var castNames = records
            .Where(record => !record.Derived && record.Type is RecordTypes.Party or RecordTypes.Person)
            .Select(record => record.Field(RecordFields.Name)?.Trim())
            .Where(name => name is { Length: > 0 })
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.Ordinal);

        foreach (var name in castNames)
        {
            if (seenProperNouns.Add(name))
            {
                properNouns.Add((JsonNode)JsonValue.Create(name));
            }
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
