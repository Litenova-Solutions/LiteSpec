using System.Text;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.CommandLine;

namespace LiteSpec.Cli.Audit;

/// <summary>The route-suite check result: the file the rendered-page audit writes under the check results folder.</summary>
/// <follows>litespec/core/ui-verification#run-route-health-on-every-route</follows>
static class AuditCheckResult
{
    /// <summary>The check name the result file carries and the measured requirements name.</summary>
    internal const string CheckName = "route-suite";

    /// <summary>The result file name under the check results folder.</summary>
    internal const string FileName = "route-suite.json";

    /// <summary>Writes the route-suite check result for one audit run, so the model check reads it like any other check result.</summary>
    /// <param name="config">The consumer configuration holding the check results folder.</param>
    /// <param name="routes">The audited routes the audit visited.</param>
    /// <param name="findings">The merged findings the audit reported.</param>
    /// <param name="notes">The checks the audit could not run and why, such as a state the sweep cannot drive.</param>
    internal static void Write(ConsumerConfig config, IReadOnlyList<AuditRoute> routes, IReadOnlyList<AuditFinding> findings, IReadOnlyList<string>? notes = null)
    {
        var blocking = findings.Count(finding => IsBlocking(config, finding.Sensor));
        var passed = blocking == 0;
        var value = findings.Count == 0
            ? $"No findings across {Count(routes.Count, "route")}."
            : passed
                ? $"{Count(findings.Count, "warning")} across {Count(routes.Count, "route")}."
                : $"{Count(findings.Count, "finding")} across {Count(routes.Count, "route")}.";

        var routeNodes = new JsonArray();

        foreach (var route in routes)
        {
            var entry = new JsonObject
            {
                ["path"] = route.Path,
                ["subject"] = route.Subject,
            };

            if (route.Subject.StartsWith("screen/", StringComparison.Ordinal))
            {
                entry["screen"] = route.Subject;
            }

            routeNodes.Add((JsonNode)entry);
        }

        var noteNodes = new JsonArray();

        foreach (var note in notes ?? [])
        {
            noteNodes.Add((JsonNode)JsonValue.Create(note)!);
        }

        var json = new JsonObject
        {
            ["check"] = CheckName,
            ["passed"] = passed,
            ["value"] = value,
            ["routes"] = routeNodes,
            ["notes"] = noteNodes,
        };

        try
        {
            Directory.CreateDirectory(config.CheckResultsDir);
            File.WriteAllText(
                Path.Combine(config.CheckResultsDir, FileName),
                CliJson.Serialize(json),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new InvalidOperationException($"Cannot write the route-suite check result: {exception.Message}", exception);
        }
    }

    /// <summary>The level one sensor or code reads: the project level, the fixed code level, or block.</summary>
    /// <param name="config">The consumer configuration holding the sensor levels.</param>
    /// <param name="sensor">The policy sensor id, or null when the finding names none.</param>
    /// <returns>The sensor level: block, warn or off.</returns>
    internal static string LevelOf(ConsumerConfig config, string? sensor) => AuditPolicy.LevelOf(config, sensor);

    /// <summary>Whether a finding fails the audit: its sensor reads block.</summary>
    /// <param name="config">The consumer configuration holding the sensor levels.</param>
    /// <param name="sensor">The policy sensor id, or null when the finding names none.</param>
    /// <returns>True when the finding blocks the audit; warn and off findings are warnings.</returns>
    internal static bool IsBlocking(ConsumerConfig config, string? sensor) =>
        string.Equals(LevelOf(config, sensor), "block", StringComparison.Ordinal);

    /// <summary>The count with its noun, singular for one.</summary>
    /// <param name="count">The count.</param>
    /// <param name="noun">The singular noun.</param>
    /// <returns>The count followed by the noun, plural past one.</returns>
    static string Count(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";
}
