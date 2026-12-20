using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Model;

/// <summary>
///     The check output in groups and repair packets: the cumulative tier stages a
///     <c>--tier</c> run keeps, the root-cause groups a <c>--group-by root-cause</c> run
///     prints, the repair packet a <c>--brief</c> run attaches to each group or finding,
///     and the finding keys a <c>--baseline</c> file demotes.
/// </summary>
/// <follows>litespec/core/model#mark-every-check-with-its-level</follows>
static class CheckOutputFormatter
{
    /// <summary>How many representative locations one root-cause group prints in text.</summary>
    const int MaxTextLocations = 3;

    /// <summary>How many representative locations one root-cause group writes in JSON.</summary>
    const int MaxJsonLocations = 5;

    /// <summary>The expected shape a repair packet carries for a code the finding code table holds no row for.</summary>
    const string GenericExpectedShape = "Remove the cause of the finding at the offending location, then run the check again";

    /// <summary>
    ///     Whether a finding level belongs to the named tier stage. The stages are
    ///     cumulative: <c>G</c> holds only level G findings, <c>S</c> holds levels G and
    ///     S, and <c>P</c> holds every level, level R included as reported findings. With
    ///     no stage named, the check holds every level except R, which model review reports.
    /// </summary>
    /// <param name="stage">The tier stage named by <c>--tier</c>, or null for the default check scope.</param>
    /// <param name="level">The finding level: G, S or R.</param>
    /// <returns>True when the stage keeps a finding of this level.</returns>
    public static bool InTierStage(string? stage, string level) => stage switch
    {
        null => level != "R",
        "G" => level == "G",
        "S" => level is "G" or "S",
        "P" => true,
        _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, "Unknown tier stage."),
    };

    /// <summary>
    ///     The identity a <c>--baseline</c> file matches a finding on: its code, subject,
    ///     message, path and line, so the same identity at a new file or line is a new
    ///     regression the baseline does not demote.
    /// </summary>
    /// <param name="finding">The finding whose baseline identity is wanted.</param>
    /// <returns>The code, subject, message, path and line the baseline matches.</returns>
    public static (string Code, string Subject, string Message, string Path, int Line) BaselineKey(Finding finding) =>
        (finding.Code, finding.Subject ?? "", finding.Message, finding.Path, finding.Line);

    /// <summary>
    ///     Parses a baseline file: a <c>litespec check --format json</c> document, whose
    ///     <c>findings</c> array the baseline reads, or a bare JSON array of the same
    ///     entries. Each entry is an object naming a finding by its code, its subject
    ///     record, its message, its path and its line; a missing subject reads as empty.
    ///     A relative path reads against the consumer root when one is given, so a path
    ///     captured from check JSON matches the finding path it came from.
    /// </summary>
    /// <param name="json">The baseline file text.</param>
    /// <param name="root">The consumer root a relative entry path reads against, or null to keep entry paths as written.</param>
    /// <returns>The baselined finding keys, or the reason the text is no baseline.</returns>
    public static (HashSet<(string Code, string Subject, string Message, string Path, int Line)> Keys, string? Error) ParseBaseline(string json, string? root = null)
    {
        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return ([], "The baseline is not valid JSON.");
        }

        using (document)
        {
            var rootElement = document.RootElement;
            JsonElement entries;

            if (rootElement.ValueKind == JsonValueKind.Array)
            {
                entries = rootElement;
            }
            else if (rootElement.ValueKind == JsonValueKind.Object
                && rootElement.TryGetProperty("findings", out var findings)
                && findings.ValueKind == JsonValueKind.Array)
            {
                entries = findings;
            }
            else
            {
                return ([], "The baseline must be a check JSON document or a JSON array of findings.");
            }

            var keys = new HashSet<(string Code, string Subject, string Message, string Path, int Line)>();

            foreach (var entry in entries.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object)
                {
                    return ([], "A baseline entry must be an object.");
                }

                if (!entry.TryGetProperty("code", out var codeElement)
                    || codeElement.ValueKind != JsonValueKind.String
                    || codeElement.GetString() is not { Length: > 0 } code)
                {
                    return ([], "A baseline entry names no code.");
                }

                if (!TryReadOptionalText(entry, "subject", out var subject))
                {
                    return ([], "A baseline entry holds a non-string subject or message.");
                }

                if (!entry.TryGetProperty("message", out var messageElement) || messageElement.ValueKind == JsonValueKind.Null)
                {
                    return ([], "A baseline entry names no message.");
                }

                if (messageElement.ValueKind != JsonValueKind.String)
                {
                    return ([], "A baseline entry holds a non-string subject or message.");
                }

                var message = messageElement.GetString() ?? "";

                if (message.Length == 0)
                {
                    return ([], "A baseline entry names no message.");
                }

                if (!entry.TryGetProperty("path", out var pathElement) || pathElement.ValueKind == JsonValueKind.Null)
                {
                    return ([], "A baseline entry names no path.");
                }

                if (pathElement.ValueKind != JsonValueKind.String)
                {
                    return ([], "A baseline entry holds a non-string path.");
                }

                var pathValue = pathElement.GetString() ?? "";

                if (pathValue.Length == 0)
                {
                    return ([], "A baseline entry names no path.");
                }

                if (!entry.TryGetProperty("line", out var lineElement) || lineElement.ValueKind == JsonValueKind.Null)
                {
                    return ([], "A baseline entry names no line.");
                }

                if (lineElement.ValueKind != JsonValueKind.Number || !lineElement.TryGetInt32(out var line))
                {
                    return ([], "A baseline entry holds a non-integer line.");
                }

                if (line < 0)
                {
                    return ([], "A baseline entry names no line.");
                }

                var path = root is not null && !Path.IsPathRooted(pathValue)
                    ? Path.GetFullPath(Path.Combine(root, pathValue))
                    : pathValue;
                keys.Add((code, subject, message, path, line));
            }

            return (keys, null);
        }
    }

    /// <summary>Reads one optional string field of a baseline entry: missing or null reads as empty text.</summary>
    /// <param name="entry">The baseline entry object.</param>
    /// <param name="name">The field name.</param>
    /// <param name="value">The field text, or empty when the field is missing or null.</param>
    /// <returns>True when the field is absent, null or a string.</returns>
    static bool TryReadOptionalText(JsonElement entry, string name, out string value)
    {
        value = "";

        if (!entry.TryGetProperty(name, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = element.GetString() ?? "";
        return true;
    }

    /// <summary>
    ///     The root cause a finding belongs to: one code on one subject record with one
    ///     message is one root cause, and repeated findings with no subject record are one
    ///     root cause when they share one message.
    /// </summary>
    /// <param name="finding">The finding whose root cause is wanted.</param>
    /// <returns>The code, level and subject and message key of the root cause.</returns>
    public static (string Code, string Level, string Key) RootCauseKey(Finding finding) =>
        (finding.Code, finding.Tier, finding.Subject is { Length: > 0 } subject ? $"{subject}\n{finding.Message}" : finding.Message);

    /// <summary>
    ///     Collapses the shown findings into ranked root-cause groups: most blocking
    ///     findings first, then most findings, then the level order G, S, R, then the
    ///     code and subject in name order.
    /// </summary>
    /// <param name="shown">The findings the run shows, with their decided outcomes and demotions.</param>
    /// <returns>The root-cause groups in rank order.</returns>
    public static IReadOnlyList<RootCauseGroup> GroupByRootCause(
        IReadOnlyList<(Finding Finding, Severity Severity, bool Demoted, bool Baselined)> shown)
    {
        var groups = new List<RootCauseGroup>();

        foreach (var group in shown.GroupBy(entry => RootCauseKey(entry.Finding)))
        {
            var members = group
                .OrderBy(entry => entry.Finding.Path, StringComparer.Ordinal)
                .ThenBy(entry => entry.Finding.Line)
                .ThenBy(entry => entry.Finding.Message, StringComparer.Ordinal)
                .ToList();
            var representative = members[0].Finding;
            var locations = members
                .Select(entry => (entry.Finding.Path, entry.Finding.Line))
                .Distinct()
                .OrderBy(location => location.Path, StringComparer.Ordinal)
                .ThenBy(location => location.Line)
                .ToList();

            groups.Add(new RootCauseGroup
            {
                Code = group.Key.Code,
                Level = group.Key.Level,
                Subject = representative.Subject,
                Representative = representative,
                RepresentativeMessage = representative.Message,
                Count = members.Count,
                BlockingCount = members.Count(entry => entry.Severity.Outcome == Outcome.Blocking),
                ReportedCount = members.Count(entry => entry.Severity.Outcome == Outcome.Reported),
                CoveredCount = members.Count(entry => entry.Severity.Outcome == Outcome.Covered),
                BaselinedCount = members.Count(entry => entry.Baselined),
                Messages = [.. members.Select(entry => entry.Finding.Message).Distinct(StringComparer.Ordinal)],
                Locations = locations,
            });
        }

        return
        [
            .. groups
                .OrderByDescending(group => group.BlockingCount)
                .ThenByDescending(group => group.Count)
                .ThenBy(group => TierRank(group.Level))
                .ThenBy(group => group.Code, StringComparer.Ordinal)
                .ThenBy(group => group.Subject ?? "", StringComparer.Ordinal),
        ];
    }

    /// <summary>The sort rank of a level: G first, then S, then R.</summary>
    /// <param name="level">The level letter: G, S or R.</param>
    /// <returns>The sort rank, 0 for G, 1 for S, 2 for R and 3 for anything else.</returns>
    static int TierRank(string level) => level switch
    {
        "G" => 0,
        "S" => 1,
        "R" => 2,
        _ => 3,
    };

    /// <summary>One root-cause group: every shown finding one root cause collapsed, with its representative finding and locations.</summary>
    public sealed record RootCauseGroup
    {
        /// <summary>Gets the finding code every member shares.</summary>
        public required string Code { get; init; }

        /// <summary>Gets the level every member shares.</summary>
        public required string Level { get; init; }

        /// <summary>Gets the subject record every member shares, or null when the members hold none.</summary>
        public required string? Subject { get; init; }

        /// <summary>Gets the representative finding: the first member by path and line.</summary>
        public required Finding Representative { get; init; }

        /// <summary>Gets the representative finding's message.</summary>
        public required string RepresentativeMessage { get; init; }

        /// <summary>Gets how many shown findings the group collapsed.</summary>
        public required int Count { get; init; }

        /// <summary>Gets how many members block the check.</summary>
        public required int BlockingCount { get; init; }

        /// <summary>Gets how many members report without blocking.</summary>
        public required int ReportedCount { get; init; }

        /// <summary>Gets how many members a waiver covers.</summary>
        public required int CoveredCount { get; init; }

        /// <summary>Gets how many members <c>--baseline</c> demoted.</summary>
        public required int BaselinedCount { get; init; }

        /// <summary>Gets the distinct member messages, in first member order.</summary>
        public required IReadOnlyList<string> Messages { get; init; }

        /// <summary>Gets the distinct member locations, each a path and a line, in path and line order.</summary>
        public required IReadOnlyList<(string Path, int Line)> Locations { get; init; }
    }

    /// <summary>The repair wording of one finding code: the expected shape and what the finding means.</summary>
    /// <param name="finding">The finding whose repair wording is wanted.</param>
    /// <returns>The expected shape and the meaning from the finding code table row, or a generic repair and the finding message when the table holds no row for the code, so a packet never carries null wording.</returns>
    public static (string Expected, string Meaning) RepairFor(Finding finding)
    {
        if (!FindingCodes.IsKnown(finding.Code))
        {
            return (GenericExpectedShape, $"The code '{finding.Code}' has no row in the finding code table; the finding message states the defect.");
        }

        var row = FindingCodes.Of(finding.Code);
        var expected = string.IsNullOrWhiteSpace(row.Fix) ? GenericExpectedShape : row.Fix;
        var meaning = string.IsNullOrWhiteSpace(row.Meaning) ? finding.Message : row.Meaning;
        return (expected, meaning);
    }

    /// <summary>One finding's repair packet as its JSON object: the expected shape, the meaning, the location and the subject record.</summary>
    /// <param name="config">The consumer configuration, for the relative path.</param>
    /// <param name="finding">The finding the packet describes.</param>
    /// <returns>The repair packet object.</returns>
    public static JsonObject RepairJson(ConsumerConfig config, Finding finding)
    {
        var (expected, meaning) = RepairFor(finding);

        return new JsonObject
        {
            ["expected"] = expected,
            ["meaning"] = meaning,
            ["path"] = PathText.Relative(config.Root, finding.Path),
            ["line"] = finding.Line,
            ["subject"] = finding.Subject,
        };
    }

    /// <summary>One finding's repair packet as its printed brief line.</summary>
    /// <param name="config">The consumer configuration, for the relative path.</param>
    /// <param name="finding">The finding the packet describes.</param>
    /// <returns>The brief line naming the expected shape, the subject record and the location.</returns>
    public static string BriefText(ConsumerConfig config, Finding finding) =>
        BriefLine(RepairFor(finding).Expected, finding.Subject, PathText.Relative(config.Root, finding.Path), finding.Line);

    /// <summary>One repair packet as its printed brief line, from its parts.</summary>
    /// <param name="expected">The expected shape from the finding code table, or null or empty when no shape is named and the generic shape stands in.</param>
    /// <param name="subject">The subject record id, or null when the finding holds none.</param>
    /// <param name="path">The relative offending path.</param>
    /// <param name="line">The offending line.</param>
    /// <returns>The brief line naming the expected shape, the subject record and the location.</returns>
    public static string BriefLine(string? expected, string? subject, string path, int line)
    {
        var text = $"repair: {(string.IsNullOrWhiteSpace(expected) ? GenericExpectedShape : expected)}";

        if (subject is not null)
        {
            text += $" (record: {subject})";
        }

        return $"{text} at {path}:{line}";
    }

    /// <summary>One root-cause group as its JSON object, with its repair packet when brief output was asked for.</summary>
    /// <param name="config">The consumer configuration, for the relative paths.</param>
    /// <param name="group">The group to project.</param>
    /// <param name="brief">Whether the repair packet is attached.</param>
    /// <returns>The group object.</returns>
    public static JsonObject GroupJson(ConsumerConfig config, RootCauseGroup group, bool brief)
    {
        var payload = new JsonObject
        {
            ["code"] = group.Code,
            ["level"] = group.Level,
            ["subject"] = group.Subject,
            ["count"] = group.Count,
            ["blocking"] = group.BlockingCount,
            ["reported"] = group.ReportedCount,
            ["covered"] = group.CoveredCount,
            ["baselined"] = group.BaselinedCount,
            ["messages"] = new JsonArray([.. group.Messages.Select(message => (JsonNode?)JsonValue.Create(message))]),
            ["representativeMessage"] = group.RepresentativeMessage,
            ["locationCount"] = group.Locations.Count,
            ["representativeLocations"] = new JsonArray([
                .. group.Locations.Take(MaxJsonLocations).Select(location => (JsonNode?)new JsonObject
                {
                    ["path"] = PathText.Relative(config.Root, location.Path),
                    ["line"] = location.Line,
                }),
            ]),
        };

        if (brief)
        {
            payload["repair"] = RepairJson(config, group.Representative);
        }

        return payload;
    }

    /// <summary>One root-cause group's printed lines: the ranked summary, its representative locations, and the repair packet when asked for.</summary>
    /// <param name="config">The consumer configuration, for the relative paths.</param>
    /// <param name="group">The group to print.</param>
    /// <param name="brief">Whether the repair packet line follows the locations.</param>
    /// <returns>The group's lines.</returns>
    public static IReadOnlyList<string> GroupTextLines(ConsumerConfig config, RootCauseGroup group, bool brief)
    {
        var reported = group.ReportedCount > 0 ? $", {group.ReportedCount} reported" : "";
        var baselined = group.BaselinedCount > 0 ? $", {group.BaselinedCount} baselined" : "";
        var lines = new List<string>
        {
            $"  {group.Count} x [{group.Level}] [{group.Code}] {group.RepresentativeMessage} ({group.BlockingCount} blocking{reported}{baselined})",
        };

        foreach (var message in group.Messages.Skip(1))
        {
            lines.Add($"    also: {message}");
        }

        foreach (var location in group.Locations.Take(MaxTextLocations))
        {
            lines.Add($"    {PathText.Relative(config.Root, location.Path)}:{location.Line}");
        }

        if (group.Locations.Count > MaxTextLocations)
        {
            lines.Add($"    ... and {group.Locations.Count - MaxTextLocations} more locations");
        }

        if (brief)
        {
            lines.Add($"    {BriefText(config, group.Representative)}");
        }

        return [.. lines];
    }
}
