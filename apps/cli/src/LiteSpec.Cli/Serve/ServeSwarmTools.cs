using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Sync;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Serve;

/// <summary>
///     The wave partitioning section of <c>litespec_impact</c> and the enriched
///     task packet sections (upstream intent and decisions, owned implementation
///     and tests, synced generated files, and the structured JSON packet) that
///     <c>litespec_task_packet</c> appends before the raw record fields.
/// </summary>
/// <follows>litespec/core/agent#select-task-context</follows>
#pragma warning disable SA1402 // The partial serve tools hooks live beside the swarm tools in this file by the wave contract.
static partial class ServeTools
{
    /// <summary>Appends the upstream intent, owned implementation and test files, and synced generated files to the task packet, or replaces the packet with structured JSON when the format asks for it.</summary>
    /// <param name="state">The warm model the packet reads.</param>
    /// <param name="records">The resolved target records.</param>
    /// <param name="target">The requested file path or record id.</param>
    /// <param name="format">The requested output format: text (the default) or json.</param>
    /// <param name="traceJson">The rendered trace context as JSON, or null for a text packet.</param>
    /// <param name="lines">The text packet builder to append sections to.</param>
    /// <param name="jsonOverride">When non-null after the hook returns, replaces the text packet with structured JSON.</param>
    static partial void AppendSwarmPacketContext(ServeModel state, List<Record> records, string target, string format, string? traceJson, StringBuilder lines, ref string? jsonOverride)
    {
        var model = state.Model;
        var upstream = UpstreamIntent(model, records);
        var (implementation, tests) = OwnedFiles(model, records);
        var synced = SyncedPathsFor(state, records);
        synced.RemoveAll(path => implementation.Contains(path, StringComparer.Ordinal));

        if (format.Trim().Equals("json", StringComparison.OrdinalIgnoreCase))
        {
            jsonOverride = PacketJson(state, records, target, upstream, implementation, tests, synced, traceJson);
            return;
        }

        lines.AppendLine($"Upstream intent and decisions ({upstream.Count}):");

        foreach (var (field, id, linked) in upstream)
        {
            lines.AppendLine(linked is null
                ? $"- {field}: {id}"
                : $"- {field}: {id} ({linked.Type}): {linked.Title}{DetailSuffix(linked)}");
        }

        lines.AppendLine($"Owned implementation and tests ({implementation.Count} implementation, {tests.Count} tests, {synced.Count} synced):");

        foreach (var path in implementation)
        {
            lines.AppendLine($"- implementation: {path}");
        }

        foreach (var path in tests)
        {
            lines.AppendLine($"- test: {path}");
        }

        foreach (var path in synced)
        {
            lines.AppendLine($"- synced: {path}");
        }
    }

    /// <summary>The direct upstream intent and decision records the target records link through solves, advances, fulfills, enforcedBy, decidedBy or basedOn.</summary>
    /// <param name="model">The built project model the linked records read from.</param>
    /// <param name="records">The resolved target records.</param>
    /// <returns>One entry per link field and linked id, in field order then identifier order, with the linked record when it resolves.</returns>
    static List<(string Field, string Id, Record? Linked)> UpstreamIntent(ProjectModel model, List<Record> records)
    {
        string[] fields = [RecordFields.Solves, RecordFields.Advances, RecordFields.Fulfills, RecordFields.EnforcedBy, "decidedBy", RecordFields.BasedOn];
        var upstream = new List<(string Field, string Id, Record? Linked)>();

        foreach (var field in fields)
        {
            var ids = new SortedSet<string>(StringComparer.Ordinal);

            foreach (var record in records)
            {
                ids.UnionWith(record.Ids(field));

                if (field == RecordFields.Fulfills)
                {
                    ids.UnionWith(record.ServedFulfills());
                }
            }

            foreach (var id in ids)
            {
                if (id.Length == 0)
                {
                    continue;
                }

                model.ById.TryGetValue(id, out var linked);
                upstream.Add((field, id, linked));
            }
        }

        return upstream;
    }

    /// <summary>The implementation files and test files the target records own: every implements code file and every proving test file.</summary>
    /// <param name="model">The built project model the links read from.</param>
    /// <param name="records">The resolved target records.</param>
    /// <returns>The root-relative implementation paths and test paths, each distinct and in ordinal order.</returns>
    static (List<string> Implementation, List<string> Tests) OwnedFiles(ProjectModel model, List<Record> records)
    {
        var recordIds = records.Select(record => record.Id).ToHashSet(StringComparer.Ordinal);

        var implementation = model.Implements
            .Where(link => recordIds.Contains(link.To))
            .Select(link => SlashedPath(link.Path))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToList();

        var claimIds = new HashSet<string>(recordIds, StringComparer.Ordinal);

        foreach (var record in records)
        {
            foreach (var scenario in ScenarioEntries(record))
            {
                claimIds.Add(scenario.Id);
            }
        }

        var tests = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var test in model.Tests.Where(test => test.Claims.Any(claimIds.Contains)))
        {
            tests.Add(SlashedPath(PathText.Relative(model.Config.Root, test.File)));
        }

        foreach (var browserTest in model.BrowserTests.Where(test => test.Proves.Any(claimIds.Contains)))
        {
            tests.Add(SlashedPath(PathText.Relative(model.Config.Root, browserTest.File)));
        }

        return (implementation, [.. tests]);
    }

    /// <summary>The synced generated contract paths that match a target record: a generated file whose content names the record, or whose path holds the record folder.</summary>
    /// <param name="state">The warm model holding the records and the consumer root.</param>
    /// <param name="records">The resolved target records.</param>
    /// <returns>The root-relative synced paths in ordinal order, or empty when the records render no synced file or the sync plan cannot render.</returns>
    static List<string> SyncedPathsFor(ServeModel state, List<Record> records)
    {
        if (records.Count == 0)
        {
            return [];
        }

        SyncPlan.Plan plan;

        try
        {
            plan = SyncPlan.Build(state.Model);
        }
        catch (InvalidOperationException)
        {
            return [];
        }

        var ids = records.Select(record => record.Id).ToList();
        var names = ids
            .Select(id => Identifiers.TrySplit(id, out _, out _, out var name) && name.Length > 0 ? Naming.Pascal(name) : "")
            .Where(name => name.Length > 0)
            .ToList();

        var synced = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var file in plan.Files)
        {
            var relative = SlashedPath(PathText.Relative(state.Config.Root, file.AbsolutePath));
            var byContent = ids.Any(id => file.Content.Contains(id, StringComparison.Ordinal));
            var byPath = names.Any(name => relative.Contains("/" + name + "/", StringComparison.Ordinal)
                || relative.Contains("/" + name + ".", StringComparison.Ordinal)
                || relative.EndsWith("/" + name, StringComparison.Ordinal));

            if (byContent || byPath)
            {
                synced.Add(relative);
            }
        }

        return [.. synced];
    }

    /// <summary>The structured JSON task packet: the target records, their upstream intent, owned files, neighbours and judgment provisions, with the raw record fields last.</summary>
    /// <param name="state">The warm model the packet reads.</param>
    /// <param name="records">The resolved target records.</param>
    /// <param name="target">The requested file path or record id.</param>
    /// <param name="upstream">The direct upstream intent entries of the target records.</param>
    /// <param name="implementation">The owned implementation paths.</param>
    /// <param name="tests">The owned test paths.</param>
    /// <param name="synced">The matching synced generated paths.</param>
    /// <param name="traceJson">The rendered trace context as JSON, or null for a text packet.</param>
    /// <returns>The JSON packet text, inside the packet cap with the raw record fields dropped first when it overflows.</returns>
    static string PacketJson(
        ServeModel state,
        List<Record> records,
        string target,
        List<(string Field, string Id, Record? Linked)> upstream,
        List<string> implementation,
        List<string> tests,
        List<string> synced,
        string? traceJson)
    {
        var matches = JudgmentFor(state, target);
        var judgment = matches.Where(match => !match.IsChecked).ToList();
        var checkedCount = matches.Count - judgment.Count;
        var neighbours = Neighbours(state.Config, records, target);
        var traceContext = traceJson is null ? null : JsonNode.Parse(traceJson);

        // The packet renders inside PacketCap or not at all: the raw record
        // fields go first, then the neighbours, then the tail of each kept
        // section from the lowest priority kept section upward, so the
        // summary, upstream intent, owned files and judgment provisions
        // survive before any raw record JSON is trimmed.
        var judgmentKept = judgment.ToList();
        var upstreamKept = upstream.ToList();
        var implementationKept = implementation.ToList();
        var testsKept = tests.ToList();
        var syncedKept = synced.ToList();
        var includeFields = true;
        var includeTrace = true;
        var includeNeighbours = true;
        var includeDetails = true;
        var truncated = false;
        var titleLimit = int.MaxValue;

        string Render()
        {
            var ownedFiles = new List<string>();
            ownedFiles.AddRange(implementationKept);
            ownedFiles.AddRange(testsKept);
            ownedFiles.AddRange(syncedKept);

            return CliJson.Serialize(new JsonObject
            {
                ["target"] = target,
                ["truncated"] = truncated,
                ["records"] = new JsonArray([.. records.Select(record => (JsonNode?)new JsonObject
                {
                    ["id"] = record.Id,
                    ["type"] = record.Type,
                    ["title"] = record.Title.Length <= titleLimit ? record.Title : record.Title[..titleLimit],
                    ["file"] = record.File.Length > 0 ? PathText.Relative(state.Config.Root, record.File) : "",
                    ["status"] = includeDetails ? record.Field(RecordFields.Status) : null,
                    ["summary"] = includeDetails ? record.Field(RecordFields.Summary) : null,
                })]),
                ["upstreamIntent"] = new JsonArray([.. upstreamKept.Select(entry => (JsonNode?)new JsonObject
                {
                    ["field"] = entry.Field,
                    ["id"] = entry.Id,
                    ["type"] = entry.Linked?.Type,
                    ["title"] = entry.Linked is { } linked && linked.Title.Length > titleLimit ? linked.Title[..titleLimit] : entry.Linked?.Title,
                    ["status"] = includeDetails ? entry.Linked?.Field(RecordFields.Status) : null,
                    ["summary"] = includeDetails ? entry.Linked?.Field(RecordFields.Summary) : null,
                })]),
                ["ownedImplementationAndTests"] = new JsonObject
                {
                    ["implementation"] = CliJson.Strings(implementationKept),
                    ["tests"] = CliJson.Strings(testsKept),
                    ["synced"] = CliJson.Strings(syncedKept),
                },
                ["ownedFiles"] = CliJson.Strings([.. ownedFiles.Distinct(StringComparer.Ordinal)]),
                ["neighbours"] = includeNeighbours ? CliJson.Strings(neighbours) : new JsonArray(),
                ["judgmentProvisions"] = new JsonArray([.. judgmentKept.Select(match => (JsonNode?)new JsonObject
                {
                    ["id"] = match.Entry.Id,
                    ["statement"] = match.Statement,
                    ["reasons"] = CliJson.Strings(match.Reasons),
                })]),
                ["checkedProvisionsOmitted"] = checkedCount,
                ["traceContext"] = includeTrace ? traceContext?.DeepClone() : null,
                ["recordFields"] = includeFields
                    ? new JsonArray([.. records.Select(record => (JsonNode?)new JsonObject
                    {
                        ["id"] = record.Id,
                        ["fields"] = record.Raw.ValueKind == JsonValueKind.Object
                            ? JsonNode.Parse(record.Raw.GetRawText())
                            : new JsonObject(),
                    })])
                    : new JsonArray(),
            });
        }

        var rendered = Render();

        if (rendered.Length <= PacketCap)
        {
            return rendered;
        }

        truncated = true;
        includeNeighbours = false;
        rendered = Render();

        if (rendered.Length <= PacketCap)
        {
            return rendered;
        }

        while (judgmentKept.Count > 0)
        {
            judgmentKept.RemoveAt(judgmentKept.Count - 1);
            rendered = Render();

            if (rendered.Length <= PacketCap)
            {
                return rendered;
            }
        }

        includeFields = false;
        rendered = Render();

        if (rendered.Length <= PacketCap)
        {
            return rendered;
        }

        includeTrace = false;
        rendered = Render();

        if (rendered.Length <= PacketCap)
        {
            return rendered;
        }

        while (syncedKept.Count > 0)
        {
            syncedKept.RemoveAt(syncedKept.Count - 1);
            rendered = Render();

            if (rendered.Length <= PacketCap)
            {
                return rendered;
            }
        }

        while (testsKept.Count > 0)
        {
            testsKept.RemoveAt(testsKept.Count - 1);
            rendered = Render();

            if (rendered.Length <= PacketCap)
            {
                return rendered;
            }
        }

        while (implementationKept.Count > 0)
        {
            implementationKept.RemoveAt(implementationKept.Count - 1);
            rendered = Render();

            if (rendered.Length <= PacketCap)
            {
                return rendered;
            }
        }

        while (upstreamKept.Count > 0)
        {
            upstreamKept.RemoveAt(upstreamKept.Count - 1);
            rendered = Render();

            if (rendered.Length <= PacketCap)
            {
                return rendered;
            }
        }

        includeDetails = false;
        rendered = Render();

        if (rendered.Length <= PacketCap)
        {
            return rendered;
        }

        while (titleLimit > 0)
        {
            titleLimit /= 2;
            rendered = Render();

            if (rendered.Length <= PacketCap)
            {
                return rendered;
            }
        }

        // The packet still overflows with every section dropped, so only the record
        // identities remain: serialize that minimal object, trimming the target
        // string and then the records themselves until it fits. Serializing a
        // shortened string stays valid JSON, unlike slicing the serialized text.
        var minimalTarget = target.Length <= 1024 ? target : target[..1024];
        var keptRecords = records.ToList();

        while (true)
        {
            var minimal = CliJson.Serialize(new JsonObject
            {
                ["target"] = minimalTarget,
                ["truncated"] = true,
                ["records"] = new JsonArray([.. keptRecords.Select(record => (JsonNode?)new JsonObject
                {
                    ["id"] = record.Id,
                    ["type"] = record.Type,
                })]),
            });

            if (minimal.Length <= PacketCap || keptRecords.Count == 0)
            {
                return minimal;
            }

            keptRecords.RemoveAt(keptRecords.Count - 1);
        }
    }

    /// <summary>The bracketed status, summary or statement suffix of one upstream entry, or empty when the linked record states none.</summary>
    /// <param name="linked">The linked upstream record.</param>
    /// <returns>The suffix text, or empty.</returns>
    static string DetailSuffix(Record linked)
    {
        var detail = linked.Field(RecordFields.Status) is { Length: > 0 } status
            ? status
            : linked.Field(RecordFields.Summary) is { Length: > 0 } summary
                ? summary
                : linked.Field(RecordFields.Statement) ?? "";
        return detail.Length > 0 ? $" [{detail}]" : "";
    }

    /// <summary>The path with directory separators slashed.</summary>
    /// <param name="path">The path.</param>
    /// <returns>The path with forward slashes.</returns>
    static string SlashedPath(string path) => path.Replace('\\', '/');
}
#pragma warning restore SA1402
