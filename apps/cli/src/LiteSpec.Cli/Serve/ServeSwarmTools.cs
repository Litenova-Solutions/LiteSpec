using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.PlanWaves;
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
    /// <summary>Collects the rendered wave partitioning output: the conflict-free wave plan as JSON or text, optionally scoped to a git diff base.</summary>
    /// <param name="state">The warm model the wave plan reads.</param>
    /// <param name="format">The requested output format: json (the default) or text.</param>
    /// <param name="diff">Optional git base revision for transitive impact filtering.</param>
    /// <param name="text">The output text populated by this hook.</param>
    /// <param name="isError">Whether the call failed.</param>
    static partial void CollectPlanWavesText(ServeModel state, string format, string? diff, ref string? text, ref bool isError)
    {
        var normalized = format.Trim().ToLowerInvariant();

        if (normalized.Length == 0)
        {
            normalized = "json";
        }

        if (normalized is not ("json" or "text"))
        {
            text = $"Unknown format '{format}': {ImpactName} supports json and text.";
            isError = true;
            return;
        }

        PlanWavesPlan.Plan plan;
        string? diffBase = string.IsNullOrWhiteSpace(diff) ? null : diff.Trim();
        IReadOnlyList<string>? changedRecords = null;

        if (diffBase is not null)
        {
            var diffResult = PlanWavesPlan.BuildForDiff(state.Model, diffBase);

            if (diffResult.Error is { Length: > 0 } diffError)
            {
                text = diffError;
                isError = true;
                return;
            }

            plan = diffResult.Plan!;
            changedRecords = diffResult.ChangedRecords;
        }
        else
        {
            plan = PlanWavesPlan.Build(state.Model);
        }

        var waveBySlice = WaveBySlice(plan);
        var dependsBySlice = DependsBySlice(state.Model, plan);
        text = normalized == "json"
            ? RenderPlanWavesJson(plan, waveBySlice, dependsBySlice, diffBase, changedRecords)
            : RenderPlanWavesText(plan, waveBySlice, dependsBySlice, diffBase, changedRecords);
        isError = false;
    }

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

    /// <summary>The wave number of every slice: its index in the waves list plus one, so the first wave is 1.</summary>
    /// <param name="plan">The planned slices, waves and frozen paths.</param>
    /// <returns>The slice ids by their 1-based wave number.</returns>
    static Dictionary<string, int> WaveBySlice(PlanWavesPlan.Plan plan)
    {
        var waveBySlice = new Dictionary<string, int>(StringComparer.Ordinal);

        for (var wave = 0; wave < plan.Waves.Count; wave++)
        {
            foreach (var id in plan.Waves[wave])
            {
                waveBySlice[id] = wave + 1;
            }
        }

        return waveBySlice;
    }

    /// <summary>The dependency edges of every slice: the slices its member records reference, in ordinal order.</summary>
    /// <param name="model">The built project model the dependencies read.</param>
    /// <param name="plan">The planned slices, waves and frozen paths.</param>
    /// <returns>The dependent slice ids by slice id.</returns>
    static Dictionary<string, List<string>> DependsBySlice(ProjectModel model, PlanWavesPlan.Plan plan)
    {
        var sliceByRecord = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var slice in plan.Slices)
        {
            // The plan builder maps an aggregate slice id to itself and only the
            // member records of a module slice, so a reference to a module id
            // expands to every slice in that module below.
            if (slice.Module != slice.Id)
            {
                sliceByRecord[slice.Id] = slice.Id;
            }

            foreach (var recordId in slice.Records)
            {
                sliceByRecord[recordId] = slice.Id;
            }
        }

        // Every other record under an aggregate folder resolves to that aggregate's slice, as the plan builder resolves it.
        var aggregateByDir = new Dictionary<string, Record>(StringComparer.Ordinal);

        foreach (var aggregate in model.Records.Where(record => record.Type == RecordTypes.Aggregate && !record.Derived))
        {
            var folder = Path.GetDirectoryName(aggregate.File) ?? "";

            if (!aggregateByDir.TryGetValue(folder, out var held) || string.CompareOrdinal(aggregate.Id, held.Id) < 0)
            {
                aggregateByDir[folder] = aggregate;
            }
        }

        foreach (var record in model.Records.Where(record => !record.Derived && record.File.Length > 0))
        {
            if (sliceByRecord.ContainsKey(record.Id))
            {
                continue;
            }

            var owner = AggregateFolderNames.OwnerDirectory(record.File);

            if (owner is not null
                && aggregateByDir.TryGetValue(owner, out var aggregate)
                && sliceByRecord.TryGetValue(aggregate.Id, out var sliceId))
            {
                sliceByRecord[record.Id] = sliceId;
            }
        }

        var moduleIds = model.Records
            .Where(record => record.Type == RecordTypes.Module && !record.Derived)
            .Select(record => record.Id)
            .ToHashSet(StringComparer.Ordinal);

        var dependsBySlice = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var slice in plan.Slices)
        {
            var depends = new SortedSet<string>(StringComparer.Ordinal);

            foreach (var record in model.Records.Where(record =>
                         sliceByRecord.TryGetValue(record.Id, out var owner) && owner == slice.Id))
            {
                foreach (var reference in WaveReferencesOf(record))
                {
                    if (sliceByRecord.TryGetValue(reference, out var target) && target != slice.Id)
                    {
                        depends.Add(target);
                    }
                    else if (moduleIds.Contains(reference))
                    {
                        foreach (var owned in plan.Slices.Where(candidate => candidate.Module == reference))
                        {
                            if (owned.Id != slice.Id)
                            {
                                depends.Add(owned.Id);
                            }
                        }
                    }
                }
            }

            dependsBySlice[slice.Id] = [.. depends];
        }

        return dependsBySlice;
    }

    /// <summary>Every record id one record points at across modules or aggregates, read as the plan builder reads them.</summary>
    /// <param name="record">The record to read.</param>
    /// <returns>The referenced record ids.</returns>
    static List<string> WaveReferencesOf(Record record)
    {
        var references = new List<string>();
        references.AddRange(record.Ids(RecordFields.Reads));
        references.AddRange(record.Ids(RecordFields.Writes));
        references.AddRange(record.Ids(RecordFields.Runs));
        references.AddRange(record.Ids(RecordFields.TriggeredBy));
        references.AddRange(record.Ids(RecordFields.Translates));
        references.AddRange(record.Ids(RecordFields.DependsOn));
        references.AddRange(record.EdgeIds(RecordFields.Runs));
        references.AddRange(record.EdgeIds(RecordFields.Sends));
        references.AddRange(record.EdgeIds(RecordFields.Calls));
        references.AddRange(record.EdgeIds(RecordFields.Queries));

        foreach (var input in record.Objects(RecordFields.Inputs))
        {
            if (input.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            if (input.TryGetProperty(RecordFields.Identifies, out var identifies))
            {
                if (identifies.ValueKind == JsonValueKind.String
                    && identifies.GetString() is { Length: > 0 } single)
                {
                    references.Add(single);
                }
                else if (identifies.ValueKind == JsonValueKind.Array)
                {
                    references.AddRange(identifies.EnumerateArray()
                        .Where(entry => entry.ValueKind == JsonValueKind.String)
                        .Select(entry => entry.GetString()!)
                        .Where(id => id.Length > 0));
                }
            }
        }

        foreach (var transition in record.Objects(RecordFields.Transitions))
        {
            if (transition.ValueKind == JsonValueKind.Object
                && transition.TryGetProperty(RecordFields.MovedBy, out var movedBy)
                && movedBy.ValueKind == JsonValueKind.String
                && movedBy.GetString() is { Length: > 0 } mover)
            {
                references.Add(mover);
            }
        }

        return references;
    }

    /// <summary>The JSON object of a wave plan: each slice with its wave, dependencies and owned globs, the waves, and the frozen paths.</summary>
    /// <param name="plan">The planned slices, waves and frozen paths.</param>
    /// <param name="waveBySlice">The 1-based wave number of every slice.</param>
    /// <param name="dependsBySlice">The dependency edges of every slice.</param>
    /// <param name="diffBase">Optional git base revision when diff-scoped.</param>
    /// <param name="changedRecords">Optional directly changed record ids when diff-scoped.</param>
    /// <returns>The JSON text the tool returns.</returns>
    static string RenderPlanWavesJson(
        PlanWavesPlan.Plan plan,
        IReadOnlyDictionary<string, int> waveBySlice,
        IReadOnlyDictionary<string, List<string>> dependsBySlice,
        string? diffBase = null,
        IReadOnlyList<string>? changedRecords = null)
    {
        var slices = new JsonArray();

        foreach (var slice in plan.Slices)
        {
            slices.Add((JsonNode)new JsonObject
            {
                ["id"] = slice.Id,
                ["wave"] = waveBySlice.GetValueOrDefault(slice.Id),
                ["depends"] = CliJson.Strings(dependsBySlice.GetValueOrDefault(slice.Id) ?? []),
                ["owns"] = CliJson.Strings(slice.Paths),
                ["paths"] = CliJson.Strings(slice.Paths),
                ["module"] = slice.Module,
                ["records"] = CliJson.Strings(slice.Records),
            });
        }

        var waves = new JsonArray([.. plan.Waves.Select(wave => (JsonNode?)CliJson.Strings(wave))]);

        var payload = new JsonObject
        {
            ["slices"] = slices,
            ["waves"] = waves,
            ["frozen"] = CliJson.Strings(plan.Frozen),
        };

        if (diffBase is not null)
        {
            payload["diff"] = diffBase;
            payload["changedRecords"] = CliJson.Strings(changedRecords ?? []);
        }

        return CliJson.Serialize(payload);
    }

    /// <summary>The text form of a wave plan: each slice with its wave, dependencies and owned globs, then the waves and frozen paths.</summary>
    /// <param name="plan">The planned slices, waves and frozen paths.</param>
    /// <param name="waveBySlice">The 1-based wave number of every slice.</param>
    /// <param name="dependsBySlice">The dependency edges of every slice.</param>
    /// <param name="diffBase">Optional git base revision when diff-scoped.</param>
    /// <param name="changedRecords">Optional directly changed record ids when diff-scoped.</param>
    /// <returns>The text the tool returns.</returns>
    static string RenderPlanWavesText(
        PlanWavesPlan.Plan plan,
        IReadOnlyDictionary<string, int> waveBySlice,
        IReadOnlyDictionary<string, List<string>> dependsBySlice,
        string? diffBase = null,
        IReadOnlyList<string>? changedRecords = null)
    {
        var builder = new StringBuilder();

        if (diffBase is not null)
        {
            builder.AppendLine($"Diff base: {diffBase}");
            builder.AppendLine($"Changed records ({changedRecords?.Count ?? 0}): {(changedRecords is { Count: > 0 } ? string.Join(", ", changedRecords) : "none")}");
        }

        if (plan.Slices.Count == 0)
        {
            builder.AppendLine(diffBase is not null
                ? "No impacted slices: no slice is affected by the diff."
                : "No slices: the project holds no aggregates with use cases.");
        }
        else
        {
            builder.AppendLine($"Slices ({plan.Slices.Count}), waves ({plan.Waves.Count}):");

            foreach (var slice in plan.Slices)
            {
                var depends = dependsBySlice.GetValueOrDefault(slice.Id) ?? [];
                builder.AppendLine($"- {slice.Id} (wave {waveBySlice.GetValueOrDefault(slice.Id)}): depends {(depends.Count == 0 ? "none" : string.Join(", ", depends))}");
                builder.AppendLine("  owns:");

                foreach (var path in slice.Paths)
                {
                    builder.AppendLine($"  - {path}");
                }
            }

            builder.AppendLine($"Waves ({plan.Waves.Count}):");

            for (var wave = 0; wave < plan.Waves.Count; wave++)
            {
                builder.AppendLine($"- wave {wave + 1}: {string.Join(", ", plan.Waves[wave])}");
            }
        }

        if (plan.Frozen.Count > 0)
        {
            builder.AppendLine("Frozen:");

            foreach (var path in plan.Frozen)
            {
                builder.AppendLine($"- {path}");
            }
        }

        return builder.ToString();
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
