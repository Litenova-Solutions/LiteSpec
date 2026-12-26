using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Behavior;

/// <summary>Checks system command sweep inputs so non-HTTP commands dispatched per record declare <c>origin: caller</c> on their identifying input.</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal static class SweepChecks
{
    /// <summary>Reports non-HTTP system commands whose identifying <c>type: id</c> input declares <c>origin: derived</c>.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="findings">The list collecting findings.</param>
    internal static void RunSystemCommandDerivedId(ProjectModel model, List<Finding> findings)
    {
        foreach (var record in model.Records
            .Where(candidate => !candidate.Derived
                && candidate.Type == RecordTypes.UseCase
                && string.Equals(candidate.Field(RecordFields.Kind), "command", StringComparison.Ordinal))
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (record.Raw.TryGetProperty("http", out var http) && http.ValueKind == System.Text.Json.JsonValueKind.Object)
            {
                continue;
            }

            if (!record.Raw.TryGetProperty(RecordFields.Access, out var access)
                || access.ValueKind != System.Text.Json.JsonValueKind.Object
                || !string.Equals(JsonText(access, "grant"), "system", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var input in record.Objects(RecordFields.Inputs))
            {
                var type = JsonText(input, "type");
                var origin = JsonText(input, "origin");
                var identifies = JsonText(input, "identifies");
                var name = JsonText(input, "name") ?? "(unnamed)";

                if (string.Equals(type, "id", StringComparison.Ordinal)
                    && string.Equals(origin, "derived", StringComparison.Ordinal)
                    && !string.IsNullOrWhiteSpace(identifies))
                {
                    findings.Add(new Finding(
                        "system-command-derived-id",
                        $"System command '{record.Id}' input '{name}' identifies '{identifies}' with 'origin: derived'; use 'origin: caller' when a dispatcher, sweep, or reaction supplies the ID.",
                        record.File,
                        record.Line,
                        record.Id));
                }
            }
        }
    }

    /// <summary>Reads a string property from a JSON object, or null when missing.</summary>
    /// <param name="obj">The JSON object element.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The string value, or null.</returns>
    private static string? JsonText(System.Text.Json.JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var prop) && prop.ValueKind == System.Text.Json.JsonValueKind.String
            ? prop.GetString()
            : null;
}
