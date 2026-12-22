using System.Text;
using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Links;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Rules;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.PlanWaves;

/// <summary>
///     The conflict-free parallel slices of a consumer: one slice per aggregate
///     use-case set, the waves in dependency order, and the shared paths every
///     slice leaves alone. The command prints this plan; nothing writes it.
/// </summary>
/// <follows>litespec/core/model#compute-proof-statuses-in-the-builder</follows>
static class PlanWavesPlan
{
    /// <summary>One parallel slice: the aggregate use-case set with its exclusive path globs.</summary>
    /// <param name="Id">The aggregate id, or the module id for a module-level slice.</param>
    /// <param name="Module">The module id the slice belongs to.</param>
    /// <param name="Records">The member record ids in ordinal order.</param>
    /// <param name="Paths">The exclusive path globs in print order.</param>
    public sealed record Slice(string Id, string Module, IReadOnlyList<string> Records, IReadOnlyList<string> Paths);

    /// <summary>The planned waves: the slices, the waves holding them, and the shared frozen paths.</summary>
    /// <param name="Slices">The slices in ordinal id order.</param>
    /// <param name="Waves">The wave per depth level, each holding its slice ids in ordinal order.</param>
    /// <param name="Frozen">The shared Kernel, Platform and Contracts globs, listed once.</param>
    /// <param name="Dependencies">The dependency slice ids by slice id, or null when the plan carries no dependency map.</param>
    public sealed record Plan(
        IReadOnlyList<Slice> Slices,
        IReadOnlyList<IReadOnlyList<string>> Waves,
        IReadOnlyList<string> Frozen,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? Dependencies = null);

    /// <summary>The result of building a diff-scoped wave plan against a git base revision.</summary>
    /// <param name="Plan">The filtered wave plan, or null when reading the git diff failed.</param>
    /// <param name="ChangedRecords">The record identifiers directly touched by the diff, in ordinal order.</param>
    /// <param name="Error">The git error when reading the diff failed, or null on success.</param>
    public sealed record DiffResult(
        Plan? Plan,
        IReadOnlyList<string> ChangedRecords,
        string? Error);

    /// <summary>
    ///     One row of a <c>plan-compile</c> ledger: a slice or a foundation path set with its
    ///     wave, tier, dependencies and owned globs.
    /// </summary>
    /// <param name="Id">The ledger row identifier, unique in the ledger.</param>
    /// <param name="Wave">The 1-based wave number; dependencies sit in strictly earlier waves.</param>
    /// <param name="Tier">The row tier: <c>judge</c> for foundation rows, <c>muse</c> for worker slices.</param>
    /// <param name="Status">The row status written for a freshly generated ledger: <c>todo</c>.</param>
    /// <param name="Depends">The row identifiers this row waits for, in ordinal order.</param>
    /// <param name="Source">The source the row was generated from.</param>
    /// <param name="Owns">The owned path globs, disjoint from every other row in the same wave.</param>
    /// <param name="Example">One owned path that exemplifies the row.</param>
    /// <param name="Note">One plain line describing the row work.</param>
    public sealed record LedgerRow(
        string Id,
        int Wave,
        string Tier,
        string Status,
        IReadOnlyList<string> Depends,
        string Source,
        IReadOnlyList<string> Owns,
        string Example,
        string Note);

    /// <summary>The result of building a repair ledger from check findings.</summary>
    /// <param name="Plan">The repair slices plan, or null when the findings text did not parse.</param>
    /// <param name="Rows">The ledger rows, or null when the findings text did not parse.</param>
    /// <param name="FindingCount">How many findings the findings text held.</param>
    /// <param name="Error">Why the findings text did not parse, or null on success.</param>
    public sealed record FindingsResult(
        Plan? Plan,
        IReadOnlyList<LedgerRow>? Rows,
        int FindingCount,
        string? Error);

    /// <summary>The header row of a <c>plan-compile</c> <c>ledger.tsv</c>, tab-separated.</summary>
    public const string LedgerHeader = "id\twave\ttier\tstatus\tdepends\tsource\towns\texample\tnote";

    /// <summary>Builds the slices, waves and frozen paths from the built project model.</summary>
    /// <param name="model">The built project model the slices read.</param>
    /// <returns>The planned slices, waves and frozen paths.</returns>
    public static Plan Build(ProjectModel model)
    {
        var graph = BuildGraph(model);
        var waves = ComputeWaves(graph.Slices, graph.Dependencies);
        return new Plan(graph.Slices, waves, FrozenFor(model.Config), SortedDependencies(graph.Dependencies));
    }

    /// <summary>
    ///     Builds a wave plan filtered to the slices transitively impacted by files changed
    ///     since <paramref name="diffBase"/>.
    /// </summary>
    /// <param name="model">The built project model the slices read.</param>
    /// <param name="diffBase">The git revision to diff the working tree against.</param>
    /// <param name="optionName">The option name the missing-base error names.</param>
    /// <returns>The filtered plan, directly changed record ids, and any git error.</returns>
    public static DiffResult BuildForDiff(ProjectModel model, string diffBase, string optionName = "--diff")
    {
        if (string.IsNullOrWhiteSpace(diffBase))
        {
            return new DiffResult(null, [], $"Option {optionName} needs a git base revision.");
        }

        var (changedFiles, error) = RulesSince.ChangedFiles(model.Config.Root, diffBase.Trim());

        if (changedFiles is null)
        {
            return new DiffResult(null, [], error);
        }

        var graph = BuildGraph(model);
        var frozen = FrozenFor(model.Config);

        if (changedFiles.Count == 0)
        {
            return new DiffResult(new Plan([], [], frozen), [], null);
        }

        var changedRecords = DirectlyChangedRecords(model, changedFiles);
        var impactedRecords = TransitiveImpactedRecords(model, changedRecords);
        var impactedSlices = new HashSet<string>(StringComparer.Ordinal);

        foreach (var recordId in impactedRecords)
        {
            if (graph.SliceByRecordId.TryGetValue(recordId, out var sliceId))
            {
                impactedSlices.Add(sliceId);
            }
            else if (graph.ModuleById.TryGetValue(recordId, out var moduleRecord))
            {
                foreach (var owned in graph.Slices.Where(slice => slice.Module == moduleRecord.Id))
                {
                    impactedSlices.Add(owned.Id);
                }
            }
        }

        // A file changed directly inside a slice's exclusive path globs also marks that slice impacted.
        var changedRelative = changedFiles
            .Select(path => Slashed(PathText.Relative(model.Config.Root, path)))
            .ToList();

        foreach (var slice in graph.Slices)
        {
            if (slice.Paths.Any(glob => changedRelative.Any(rel => MatchesGlob(rel, glob))))
            {
                impactedSlices.Add(slice.Id);
            }
        }

        // Propagate impact across slice dependencies: if slice B is impacted and slice A depends on B, A is also impacted.
        var reverseSliceDeps = graph.Slices.ToDictionary(
            slice => slice.Id,
            _ => new HashSet<string>(StringComparer.Ordinal),
            StringComparer.Ordinal);

        foreach (var (sliceId, deps) in graph.Dependencies)
        {
            foreach (var dep in deps)
            {
                if (reverseSliceDeps.TryGetValue(dep, out var dependents))
                {
                    dependents.Add(sliceId);
                }
            }
        }

        var queue = new Queue<string>(impactedSlices);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();

            if (reverseSliceDeps.TryGetValue(current, out var dependents))
            {
                foreach (var dependent in dependents)
                {
                    if (impactedSlices.Add(dependent))
                    {
                        queue.Enqueue(dependent);
                    }
                }
            }
        }

        var keptSlices = graph.Slices
            .Where(slice => impactedSlices.Contains(slice.Id))
            .ToList();
        var keptDeps = keptSlices.ToDictionary(
            slice => slice.Id,
            slice => (ISet<string>)new HashSet<string>(
                graph.Dependencies[slice.Id].Where(impactedSlices.Contains),
                StringComparer.Ordinal),
            StringComparer.Ordinal);
        var waves = ComputeWaves(keptSlices, keptDeps);

        return new DiffResult(
            new Plan(keptSlices, waves, frozen, SortedDependencies(keptDeps)),
            [.. changedRecords.OrderBy(id => id, StringComparer.Ordinal)],
            null);
    }

    /// <summary>
    ///     Builds the ledger rows of one wave plan: one foundation row per shared frozen glob in
    ///     wave 1, then one row per slice in its topological wave behind the foundation rows.
    ///     Owned globs are disjoint within every wave; an overlap drops the later row glob, and
    ///     a row left with no glob falls back to its record folders before the build fails loudly.
    /// </summary>
    /// <param name="model">The built project model the fallback record folders read.</param>
    /// <param name="plan">The wave plan the rows read.</param>
    /// <param name="source">The source every row names.</param>
    /// <param name="scopeNote">An optional scope sentence every slice row note carries, such as the diff base of a scoped plan.</param>
    /// <returns>The ledger rows in wave and identifier order.</returns>
    /// <exception cref="InvalidOperationException">A slice sits in no wave, depends on a slice in no wave, or owns no disjoint path in its wave.</exception>
    public static IReadOnlyList<LedgerRow> BuildLedgerRows(
        ProjectModel model,
        Plan plan,
        string source,
        string? scopeNote = null)
    {
        var rows = new List<LedgerRow>();
        var usedIds = new HashSet<string>(StringComparer.Ordinal);
        var foundationIds = new List<string>();

        foreach (var glob in plan.Frozen)
        {
            var id = UniqueId(FoundationIdOf(glob), usedIds);
            foundationIds.Add(id);
            rows.Add(new LedgerRow(id, 1, "judge", "todo", [], source, [Slashed(glob)], Slashed(glob), FoundationNoteOf(glob)));
        }

        var rowIdBySlice = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var slice in plan.Slices)
        {
            rowIdBySlice[slice.Id] = UniqueId(LedgerIdOf(slice.Id), usedIds);
        }

        var waveBySlice = WaveBySlice(plan);
        var offset = foundationIds.Count > 0 ? 1 : 0;
        var recordById = new Dictionary<string, Record>(StringComparer.Ordinal);

        foreach (var record in model.Records)
        {
            recordById.TryAdd(record.Id, record);
        }

        var fallbackByRow = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

        foreach (var slice in plan.Slices)
        {
            if (!waveBySlice.TryGetValue(slice.Id, out var modelWave))
            {
                throw new InvalidOperationException($"Slice '{slice.Id}' sits in no wave of the plan, so its ledger row has no wave.");
            }

            var rowId = rowIdBySlice[slice.Id];
            var depends = new SortedSet<string>(StringComparer.Ordinal);

            foreach (var dependency in DependenciesOf(plan, slice.Id))
            {
                if (!rowIdBySlice.TryGetValue(dependency, out var dependencyRow)
                    || !waveBySlice.TryGetValue(dependency, out var dependencyWave))
                {
                    throw new InvalidOperationException($"Slice '{slice.Id}' depends on '{dependency}', which sits in no wave of the plan.");
                }

                // Mutual citations between aggregates in a real model form a dependency cycle;
                // drop only the cycle back-edge so emitted ledger dependencies stay strictly topological.
                if (dependencyWave < modelWave)
                {
                    depends.Add(dependencyRow);
                }
            }

            if (modelWave == 1)
            {
                foreach (var foundationId in foundationIds)
                {
                    depends.Add(foundationId);
                }
            }

            var owns = DistinctSlashed(slice.Paths);
            var fallback = FallbackOwnsOf(model.Config.Root, recordById, slice);
            fallbackByRow[rowId] = fallback;

            if (owns.Count == 0)
            {
                owns = fallback;
            }

            var note = scopeNote is { Length: > 0 } scope
                ? $"{scope} Slice {slice.Id} of module {slice.Module}."
                : $"Slice {slice.Id} of module {slice.Module}.";

            rows.Add(new LedgerRow(
                rowId,
                modelWave + offset,
                "muse",
                "todo",
                [.. depends],
                source,
                owns,
                owns.Count > 0 ? owns[0] : "",
                note));
        }

        var disjoint = MakeWaveDisjoint(rows, fallbackByRow);
        return [.. disjoint.OrderBy(row => row.Wave).ThenBy(row => row.Id, StringComparer.Ordinal)];
    }

    /// <summary>
    ///     Builds conflict-free parallel repair slices from <c>litespec check --format json</c> output:
    ///     findings group by the slice or frozen glob their file falls under, files under no slice group
    ///     per file, and owned files are disjoint in every wave by construction.
    /// </summary>
    /// <param name="model">The built project model the finding paths resolve against.</param>
    /// <param name="findingsJson">The check JSON text holding a <c>findings</c> array, or a bare findings array.</param>
    /// <param name="sourceLabel">The source every repair row names.</param>
    /// <returns>The repair plan and ledger rows, or the reason the findings text cannot be read.</returns>
    /// <exception cref="InvalidOperationException">The repair row dependencies cycle, or a row owns no disjoint file in its wave.</exception>
    public static FindingsResult BuildForFindings(ProjectModel model, string findingsJson, string sourceLabel)
    {
        var (findings, parseError) = ParseFindings(model, findingsJson);

        if (parseError is not null)
        {
            return new FindingsResult(null, null, 0, parseError);
        }

        var graph = BuildGraph(model);
        var frozen = FrozenFor(model.Config);
        var groups = new Dictionary<string, RepairGroup>(StringComparer.Ordinal);

        foreach (var finding in findings)
        {
            var group = GroupOf(finding, graph, frozen, groups);
            group.Files.Add(finding.Path);
            group.Codes.Add(finding.Code);
            group.Count++;

            if (finding.Subject is { Length: > 0 } subject)
            {
                group.Subjects.Add(subject);
            }
        }

        var orderedGroups = groups.Values.OrderBy(group => group.Key, StringComparer.Ordinal).ToList();
        var usedIds = new HashSet<string>(StringComparer.Ordinal);
        var rowIdByKey = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var group in orderedGroups)
        {
            var baseId = group.Key.StartsWith("frozen:", StringComparison.Ordinal)
                ? FoundationIdOf(group.Key["frozen:".Length..])
                : group.Key.StartsWith("slice:", StringComparison.Ordinal)
                    ? LedgerIdOf(group.Key["slice:".Length..])
                    : RepairIdOf(group.Key["file:".Length..]);
            rowIdByKey[group.Key] = UniqueId(baseId, usedIds);
        }

        var rows = new List<LedgerRow>();
        var slices = new List<Slice>();
        var rawDeps = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var rawIdByRow = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var group in orderedGroups)
        {
            var rowId = rowIdByKey[group.Key];
            var files = group.Files.OrderBy(path => path, StringComparer.Ordinal).ToList();
            var codes = group.Codes.OrderBy(code => code, StringComparer.Ordinal).ToList();
            var codesText = codes.Count <= 3
                ? string.Join(", ", codes)
                : $"{string.Join(", ", codes.Take(3))} and {codes.Count - 3} more";
            var subjects = group.Subjects.OrderBy(id => id, StringComparer.Ordinal).ToList();

            if (group.Key.StartsWith("frozen:", StringComparison.Ordinal))
            {
                var glob = group.Key["frozen:".Length..];
                rows.Add(new LedgerRow(rowId, 1, "judge", "todo", [], sourceLabel, files, files[0],
                    $"Repair {group.Count} findings under shared foundation paths ({codesText})."));
                slices.Add(new Slice(glob, "foundation", subjects, files));
                rawDeps[glob] = [];
                rawIdByRow[rowId] = glob;
            }
            else if (group.Key.StartsWith("slice:", StringComparison.Ordinal))
            {
                var sliceId = group.Key["slice:".Length..];
                var slice = graph.Slices.First(candidate => candidate.Id == sliceId);
                var rawDepends = graph.Dependencies[sliceId]
                    .Where(dep => rowIdByKey.ContainsKey("slice:" + dep))
                    .OrderBy(dep => dep, StringComparer.Ordinal)
                    .ToList();
                var depends = rawDepends
                    .Select(dep => rowIdByKey["slice:" + dep])
                    .OrderBy(id => id, StringComparer.Ordinal)
                    .ToList();
                rows.Add(new LedgerRow(rowId, 1, "muse", "todo", depends, sourceLabel, files, files[0],
                    $"Repair {group.Count} findings in slice {sliceId} ({codesText})."));
                slices.Add(new Slice(sliceId, slice.Module, subjects, files));
                rawDeps[sliceId] = rawDepends;
                rawIdByRow[rowId] = sliceId;
            }
            else
            {
                var path = group.Key["file:".Length..];
                rows.Add(new LedgerRow(rowId, 1, "muse", "todo", [], sourceLabel, files, files[0],
                    $"Repair {group.Count} findings in {path} ({codesText})."));
                slices.Add(new Slice(path, "repair", subjects, files));
                rawDeps[path] = [];
                rawIdByRow[rowId] = path;
            }
        }

        var leveled = LevelRows(rows);
        var disjoint = MakeWaveDisjoint(leveled, new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal));
        var planFrozen = orderedGroups
            .Where(group => group.Key.StartsWith("frozen:", StringComparison.Ordinal))
            .Select(group => group.Key["frozen:".Length..])
            .OrderBy(glob => glob, StringComparer.Ordinal)
            .ToList();
        var planWaves = disjoint
            .GroupBy(row => row.Wave)
            .OrderBy(group => group.Key)
            .Select(group => (IReadOnlyList<string>)[.. group.Select(row => rawIdByRow[row.Id]).OrderBy(id => id, StringComparer.Ordinal)])
            .ToList();
        var plan = new Plan(
            [.. slices.OrderBy(slice => slice.Id, StringComparer.Ordinal)],
            planWaves,
            planFrozen,
            rawDeps);
        return new FindingsResult(
            plan,
            [.. disjoint.OrderBy(row => row.Wave).ThenBy(row => row.Id, StringComparer.Ordinal)],
            findings.Count,
            null);
    }

    /// <summary>
    ///     Renders ledger rows as <c>plan-compile</c> <c>ledger.tsv</c> text: the header row,
    ///     then one tab-separated row per ledger row in wave and identifier order. The rows must
    ///     already validate; an invalid row set fails loudly instead of writing a bad ledger.
    /// </summary>
    /// <param name="rows">The ledger rows to render.</param>
    /// <returns>The ledger text without a trailing newline.</returns>
    /// <exception cref="InvalidOperationException">The rows are not a valid ledger, or an owned glob cannot be written in a row.</exception>
    public static string RenderLedger(IReadOnlyList<LedgerRow> rows)
    {
        var error = ValidateLedgerRows(rows);

        if (error is not null)
        {
            throw new InvalidOperationException(error);
        }

        var lines = new List<string> { LedgerHeader };

        foreach (var row in rows.OrderBy(row => row.Wave).ThenBy(row => row.Id, StringComparer.Ordinal))
        {
            lines.Add(string.Join("\t", [
                FieldOf(row.Id),
                $"{row.Wave}",
                FieldOf(row.Tier),
                FieldOf(row.Status),
                row.Depends.Count == 0 ? "-" : string.Join(",", row.Depends.Select(FieldOf)),
                FieldOf(row.Source),
                string.Join(";", row.Owns.Select(OwnsFieldOf)),
                FieldOf(row.Example),
                FieldOf(row.Note),
            ]));
        }

        return string.Join("\n", lines);
    }

    /// <summary>Validates ledger rows: unique identifiers, earlier-wave dependencies, and disjoint owned globs per wave.</summary>
    /// <param name="rows">The rows to validate.</param>
    /// <returns>The first validation failure, or null when the rows form a valid ledger.</returns>
    public static string? ValidateLedgerRows(IReadOnlyList<LedgerRow> rows)
    {
        var byId = new Dictionary<string, LedgerRow>(StringComparer.Ordinal);

        foreach (var row in rows)
        {
            if (row.Id.Length == 0 || row.Id.Contains('\t') || row.Id.Contains('\n'))
            {
                return "A ledger row names no usable identifier.";
            }

            if (!byId.TryAdd(row.Id, row))
            {
                return $"Ledger row '{row.Id}' appears twice.";
            }

            if (row.Wave < 1)
            {
                return $"Ledger row '{row.Id}' sits in wave {row.Wave}; waves start at 1.";
            }

            if (row.Owns.Count == 0 || row.Owns.Any(glob => glob.Length == 0))
            {
                return $"Ledger row '{row.Id}' owns no path.";
            }

            if (row.Example.Length == 0)
            {
                return $"Ledger row '{row.Id}' names no example path.";
            }
        }

        foreach (var row in rows)
        {
            foreach (var dependency in row.Depends)
            {
                if (!byId.TryGetValue(dependency, out var target))
                {
                    return $"Ledger row '{row.Id}' depends on '{dependency}', which the ledger holds no row for.";
                }

                if (target.Wave >= row.Wave)
                {
                    return $"Ledger row '{row.Id}' in wave {row.Wave} depends on '{dependency}' in wave {target.Wave}; dependencies sit in earlier waves.";
                }
            }
        }

        foreach (var wave in rows.GroupBy(row => row.Wave))
        {
            var claimed = new List<string>();

            foreach (var row in wave.OrderBy(row => row.Id, StringComparer.Ordinal))
            {
                foreach (var glob in row.Owns)
                {
                    var clash = claimed.FirstOrDefault(other => GlobsOverlap(glob, other));

                    if (clash is not null)
                    {
                        return $"Ledger rows in wave {wave.Key} both own '{clash}' or a path under it ('{row.Id}' owns '{glob}').";
                    }

                    claimed.Add(glob);
                }
            }
        }

        return null;
    }

    /// <summary>
    ///     Reads <c>plan-compile</c> <c>ledger.tsv</c> text back into rows. Blank lines and
    ///     <c>#</c> comment lines are skipped; the first data line must be the ledger header and
    ///     every data line must hold nine tab-separated columns forming a valid ledger.
    /// </summary>
    /// <param name="text">The ledger text.</param>
    /// <returns>The rows in file order, or the first reading failure.</returns>
    public static (IReadOnlyList<LedgerRow> Rows, string? Error) ParseLedger(string text)
    {
        var rows = new List<LedgerRow>();
        var headerSeen = false;
        var lines = text.Split('\n');

        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index].TrimEnd('\r');

            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            if (!headerSeen)
            {
                if (!string.Equals(line, LedgerHeader, StringComparison.Ordinal))
                {
                    return ([], $"Ledger line {index + 1} is not the ledger header (id, wave, tier, status, depends, source, owns, example, note).");
                }

                headerSeen = true;
                continue;
            }

            var fields = line.Split('\t');

            if (fields.Length != 9)
            {
                return ([], $"Ledger line {index + 1} has {fields.Length} columns; a ledger row holds 9.");
            }

            if (!int.TryParse(fields[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var wave)
                || wave < 1)
            {
                return ([], $"Ledger line {index + 1} names wave '{fields[1]}'; a row wave is a positive integer.");
            }

            var depends = fields[4] is "-" or "" ? [] : fields[4].Split(',').Where(id => id.Length > 0).ToList();
            var owns = fields[6].Split(';').Where(glob => glob.Length > 0).ToList();
            rows.Add(new LedgerRow(fields[0], wave, fields[2], fields[3], depends, fields[5], owns, fields[7], fields[8]));
        }

        if (!headerSeen)
        {
            return ([], "The ledger holds no header row.");
        }

        var error = ValidateLedgerRows(rows);
        return error is null ? (rows, null) : ([], error);
    }

    /// <summary>The JSON text of a ledger plan: the slices with waves, dependencies and owned globs, the waves, the frozen paths, and the ledger rows.</summary>
    /// <param name="plan">The plan the slices read.</param>
    /// <param name="rows">The ledger rows.</param>
    /// <param name="sinceRef">The diff base when the plan is diff-scoped.</param>
    /// <param name="changedRecords">The directly changed records when diff-scoped.</param>
    /// <param name="workers">The requested worker count, when passed.</param>
    /// <param name="findingCount">How many findings the plan repairs, for a findings plan.</param>
    /// <returns>The JSON text.</returns>
    public static string RenderLedgerJson(
        Plan plan,
        IReadOnlyList<LedgerRow> rows,
        string? sinceRef,
        IReadOnlyList<string>? changedRecords,
        int? workers,
        int? findingCount)
    {
        var waveBySlice = WaveBySlice(plan);

        using var stream = new MemoryStream();

        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = CliJson.Options.Encoder }))
        {
            writer.WriteStartObject();
            writer.WriteStartArray("slices");

            foreach (var slice in plan.Slices)
            {
                writer.WriteStartObject();
                writer.WriteString("id", slice.Id);
                writer.WriteNumber("wave", waveBySlice.GetValueOrDefault(slice.Id));
                WriteStrings(writer, "depends", DependenciesOf(plan, slice.Id));
                WriteStrings(writer, "owns", slice.Paths);
                WriteStrings(writer, "paths", slice.Paths);
                writer.WriteString("module", slice.Module);
                WriteStrings(writer, "records", slice.Records);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteStartArray("waves");

            foreach (var wave in plan.Waves)
            {
                writer.WriteStartArray();

                foreach (var sliceId in wave)
                {
                    writer.WriteStringValue(sliceId);
                }

                writer.WriteEndArray();
            }

            writer.WriteEndArray();
            WriteStrings(writer, "frozen", plan.Frozen);

            if (findingCount is not null)
            {
                writer.WriteNumber("findings", findingCount.Value);
            }

            if (sinceRef is not null)
            {
                writer.WriteString("since", sinceRef);
                WriteStrings(writer, "changedRecords", changedRecords ?? []);
            }

            if (workers is not null)
            {
                writer.WriteNumber("workers", workers.Value);
            }

            writer.WriteStartArray("rows");

            foreach (var row in rows)
            {
                writer.WriteStartObject();
                writer.WriteString("id", row.Id);
                writer.WriteNumber("wave", row.Wave);
                writer.WriteString("tier", row.Tier);
                writer.WriteString("status", row.Status);
                WriteStrings(writer, "depends", row.Depends);
                writer.WriteString("source", row.Source);
                WriteStrings(writer, "owns", row.Owns);
                writer.WriteString("example", row.Example);
                writer.WriteString("note", row.Note);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>The text form of a ledger plan: the mode line, each slice with its wave, dependencies and owned globs, then the waves and frozen paths.</summary>
    /// <param name="plan">The plan to print.</param>
    /// <param name="sinceRef">The diff base when the plan is diff-scoped.</param>
    /// <param name="changedRecords">The directly changed records when diff-scoped.</param>
    /// <param name="findingCount">How many findings the plan repairs, for a findings plan.</param>
    /// <param name="findingsSource">The findings path as passed, for a findings plan.</param>
    /// <returns>The text without a trailing newline.</returns>
    public static string RenderPlanText(
        Plan plan,
        string? sinceRef,
        IReadOnlyList<string>? changedRecords,
        int? findingCount,
        string? findingsSource)
    {
        var waveBySlice = WaveBySlice(plan);
        var lines = new List<string>();

        if (findingCount is not null)
        {
            lines.Add($"Findings: {findingCount} from {findingsSource}.");
        }

        if (sinceRef is not null)
        {
            lines.Add($"Diff base: {sinceRef}");
            lines.Add($"Changed records ({changedRecords?.Count ?? 0}): {(changedRecords is { Count: > 0 } ? string.Join(", ", changedRecords) : "none")}");
        }

        if (plan.Slices.Count == 0)
        {
            lines.Add(findingCount is not null
                ? "No repair slices: the findings file holds no findings."
                : sinceRef is not null
                    ? "No impacted slices: no slice is affected by the diff."
                    : "No slices: the project holds no aggregates with use cases.");
        }
        else
        {
            lines.Add($"Slices ({plan.Slices.Count}), waves ({plan.Waves.Count}):");

            foreach (var slice in plan.Slices)
            {
                var depends = DependenciesOf(plan, slice.Id);
                lines.Add($"- {slice.Id} (wave {waveBySlice.GetValueOrDefault(slice.Id)}): depends {(depends.Count == 0 ? "none" : string.Join(", ", depends))}");
                lines.Add("  owns:");

                foreach (var path in slice.Paths)
                {
                    lines.Add($"  - {path}");
                }
            }

            lines.Add($"Waves ({plan.Waves.Count}):");

            for (var wave = 0; wave < plan.Waves.Count; wave++)
            {
                lines.Add($"- wave {wave + 1}: {string.Join(", ", plan.Waves[wave])}");
            }
        }

        if (plan.Frozen.Count > 0)
        {
            lines.Add("Frozen:");

            foreach (var path in plan.Frozen)
            {
                lines.Add($"- {path}");
            }
        }

        return string.Join("\n", lines);
    }

    /// <summary>Builds the full slice list, record-to-slice map, module index, and dependency graph.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The internal slice graph.</returns>
    static SliceGraph BuildGraph(ProjectModel model)
    {
        var aggregates = model.Records
            .Where(record => record.Type == RecordTypes.Aggregate && !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal)
            .ToList();

        var aggregateByDir = new Dictionary<string, Record>(StringComparer.Ordinal);

        foreach (var aggregate in aggregates)
        {
            var folder = Path.GetDirectoryName(aggregate.File) ?? "";

            if (!aggregateByDir.TryGetValue(folder, out var held)
                || string.CompareOrdinal(aggregate.Id, held.Id) < 0)
            {
                aggregateByDir[folder] = aggregate;
            }
        }

        var moduleById = model.Records
            .Where(record => record.Type == RecordTypes.Module && !record.Derived)
            .ToDictionary(record => record.Id, StringComparer.Ordinal);

        var membersByAggregate = new Dictionary<string, List<Record>>(StringComparer.Ordinal);
        var membersByModule = new Dictionary<string, List<Record>>(StringComparer.Ordinal);

        foreach (var member in model.Records
                     .Where(record => !record.Derived
                         && record.Type is RecordTypes.UseCase or RecordTypes.Reaction or RecordTypes.Job)
                     .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            var owner = member.File.Length > 0 ? AggregateFolderNames.OwnerDirectory(member.File) : null;

            if (owner is not null && aggregateByDir.ContainsKey(owner))
            {
                if (!membersByAggregate.TryGetValue(owner, out var held))
                {
                    held = [];
                    membersByAggregate[owner] = held;
                }

                held.Add(member);
            }
            else if (member.Module is { Length: > 0 } moduleName)
            {
                if (!membersByModule.TryGetValue(moduleName, out var held))
                {
                    held = [];
                    membersByModule[moduleName] = held;
                }

                held.Add(member);
            }
        }

        var slices = new List<Slice>();
        var sliceByRecordId = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var aggregate in aggregates)
        {
            var folder = Path.GetDirectoryName(aggregate.File) ?? "";

            if (!membersByAggregate.TryGetValue(folder, out var members))
            {
                continue;
            }

            var module = ModuleOf(aggregate.Id, moduleById);
            var slice = new Slice(
                aggregate.Id,
                module,
                [.. members.Select(member => member.Id)],
                PathsFor(model.Config, aggregate, null, members));
            slices.Add(slice);
            sliceByRecordId[aggregate.Id] = aggregate.Id;

            foreach (var member in members)
            {
                sliceByRecordId[member.Id] = aggregate.Id;
            }
        }

        foreach (var (moduleName, members) in membersByModule.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var moduleId = moduleById.Values
                .Where(record => Identifiers.TrySplit(record.Id, out _, out _, out var name)
                    && string.Equals(name, moduleName, StringComparison.Ordinal))
                .Select(record => record.Id)
                .OrderBy(id => id, StringComparer.Ordinal)
                .FirstOrDefault() ?? $"module/{moduleName}";

            var slice = new Slice(
                moduleId,
                moduleId,
                [.. members.Select(member => member.Id)],
                PathsFor(model.Config, null, moduleName, members));
            slices.Add(slice);

            foreach (var member in members)
            {
                sliceByRecordId[member.Id] = moduleId;
            }
        }

        // Every other record under an aggregate folder resolves to that aggregate's
        // slice, so an event or rule a member cites pulls in the owning slice.
        foreach (var record in model.Records.Where(record => !record.Derived && record.File.Length > 0))
        {
            if (sliceByRecordId.ContainsKey(record.Id))
            {
                continue;
            }

            var owner = AggregateFolderNames.OwnerDirectory(record.File);

            if (owner is not null
                && aggregateByDir.TryGetValue(owner, out var aggregate)
                && sliceByRecordId.ContainsKey(aggregate.Id))
            {
                sliceByRecordId[record.Id] = aggregate.Id;
            }
        }

        var dependencies = slices.ToDictionary(
            slice => slice.Id,
            _ => (ISet<string>)new HashSet<string>(StringComparer.Ordinal),
            StringComparer.Ordinal);

        foreach (var slice in slices)
        {
            foreach (var record in model.Records.Where(record =>
                         !record.Derived && sliceByRecordId.TryGetValue(record.Id, out var owner) && owner == slice.Id))
            {
                foreach (var reference in ReferencesOf(record))
                {
                    if (sliceByRecordId.TryGetValue(reference, out var target) && target != slice.Id)
                    {
                        dependencies[slice.Id].Add(target);
                    }
                    else if (moduleById.TryGetValue(reference, out var module))
                    {
                        foreach (var owned in slices.Where(candidate => candidate.Module == module.Id))
                        {
                            if (owned.Id != slice.Id)
                            {
                                dependencies[slice.Id].Add(owned.Id);
                            }
                        }
                    }
                }
            }
        }

        return new SliceGraph(slices, sliceByRecordId, moduleById, dependencies);
    }

    /// <summary>Computes the 1-based depth-ordered waves from a slice list and dependency map.</summary>
    /// <param name="slices">The slices to schedule.</param>
    /// <param name="dependencies">The slice dependencies by slice id.</param>
    /// <returns>The wave lists in ascending wave order.</returns>
    /// <exception cref="InvalidOperationException">The slice dependencies cycle.</exception>
    static List<IReadOnlyList<string>> ComputeWaves(
        IReadOnlyList<Slice> slices,
        IReadOnlyDictionary<string, ISet<string>> dependencies)
    {
        var depths = new Dictionary<string, int>(StringComparer.Ordinal);
        var stack = new List<string>();

        foreach (var slice in slices)
        {
            DepthOf(slice.Id, dependencies, depths, stack);
        }

        return depths.Values
            .Distinct()
            .OrderBy(depth => depth)
            .Select(depth => (IReadOnlyList<string>)slices
                .Where(slice => depths[slice.Id] == depth)
                .Select(slice => slice.Id)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList())
            .ToList();
    }

    /// <summary>Finds all record identifiers whose specification, implementation, screen, or test file is in <paramref name="changedFiles"/>.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="changedFiles">The changed absolute file paths.</param>
    /// <returns>The directly changed record identifiers.</returns>
    static HashSet<string> DirectlyChangedRecords(ProjectModel model, HashSet<string> changedFiles)
    {
        var changed = new HashSet<string>(StringComparer.Ordinal);

        foreach (var record in model.Records)
        {
            if (record.Id.Length == 0)
            {
                continue;
            }

            if ((record.File.Length > 0 && changedFiles.Contains(Path.GetFullPath(record.File)))
                || (record.ExplanationFile is { Length: > 0 } && changedFiles.Contains(Path.GetFullPath(record.ExplanationFile))))
            {
                changed.Add(record.Id);

                if (record.PageId is { Length: > 0 })
                {
                    changed.Add(record.PageId);
                }
            }
        }

        foreach (var link in model.Implements)
        {
            var full = Path.GetFullPath(Path.Combine(model.Config.Root, link.Path));

            if (changedFiles.Contains(full))
            {
                changed.Add(link.To);
            }
        }

        foreach (var test in model.Tests)
        {
            if (test.File.Length > 0 && changedFiles.Contains(Path.GetFullPath(test.File)))
            {
                foreach (var claim in test.Claims)
                {
                    changed.Add(Identifiers.BaseId(claim));
                }
            }
        }

        foreach (var browserTest in model.BrowserTests)
        {
            if (browserTest.File.Length > 0 && changedFiles.Contains(Path.GetFullPath(browserTest.File)))
            {
                foreach (var claim in browserTest.Proves)
                {
                    changed.Add(Identifiers.BaseId(claim));
                }
            }
        }

        foreach (var screen in model.Screens)
        {
            if (screen.ScreenId is not { Length: > 0 })
            {
                continue;
            }

            var frontendRoot = model.Config.Frontends
                .FirstOrDefault(f => string.Equals(f.Name, screen.Frontend, StringComparison.Ordinal))
                ?.Path;

            if (frontendRoot is null)
            {
                continue;
            }

            var full = Path.GetFullPath(Path.Combine(frontendRoot, screen.File.Replace('/', Path.DirectorySeparatorChar)));

            if (changedFiles.Contains(full))
            {
                changed.Add(screen.ScreenId);
            }
        }

        return changed;
    }

    /// <summary>Computes every record transitively impacted by changes to <paramref name="seedRecords"/>.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="seedRecords">The directly changed record identifiers.</param>
    /// <returns>All transitively impacted record identifiers.</returns>
    static HashSet<string> TransitiveImpactedRecords(ProjectModel model, HashSet<string> seedRecords)
    {
        var reverseLinks = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        void AddImpact(string target, string impacted)
        {
            var baseTarget = Identifiers.BaseId(target);

            if (baseTarget.Length == 0 || impacted.Length == 0 || baseTarget == impacted)
            {
                return;
            }

            if (!reverseLinks.TryGetValue(baseTarget, out var set))
            {
                set = new HashSet<string>(StringComparer.Ordinal);
                reverseLinks[baseTarget] = set;
            }

            set.Add(impacted);
        }

        foreach (var record in model.Records)
        {
            if (record.Id.Length == 0)
            {
                continue;
            }

            if (record.PageId is { Length: > 0 } pageId)
            {
                // Changing a scenario/result impacts its parent use-case, and changing a use-case impacts its entries.
                AddImpact(record.Id, pageId);
                AddImpact(pageId, record.Id);
            }

            foreach (var (_, targets) in ModelLinks.ResolvedLinks(model, record))
            {
                foreach (var target in targets)
                {
                    AddImpact(target, record.Id);
                }
            }

            foreach (var reference in ReferencesOf(record))
            {
                AddImpact(reference, record.Id);
            }
        }

        var impacted = new HashSet<string>(seedRecords, StringComparer.Ordinal);
        var queue = new Queue<string>(impacted);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();

            if (!reverseLinks.TryGetValue(current, out var nextSet))
            {
                continue;
            }

            foreach (var next in nextSet)
            {
                if (impacted.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return impacted;
    }

    /// <summary>Whether a root-relative slashed file path matches a slice glob ending in <c>/**</c> or an exact path.</summary>
    /// <param name="relativePath">The root-relative path with forward slashes.</param>
    /// <param name="glob">The slice path glob.</param>
    /// <returns>True when the path falls under the glob.</returns>
    static bool MatchesGlob(string relativePath, string glob)
    {
        var slashedGlob = Slashed(glob);

        if (slashedGlob.EndsWith("/**", StringComparison.Ordinal))
        {
            var prefix = slashedGlob[..^2];
            return relativePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                || string.Equals(relativePath, slashedGlob[..^3], StringComparison.OrdinalIgnoreCase);
        }

        return string.Equals(relativePath, slashedGlob, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Normalizes directory separators to forward slashes.</summary>
    /// <param name="path">The path to normalize.</param>
    /// <returns>The path with forward slashes.</returns>
    static string Slashed(string path) => path.Replace('\\', '/');

    /// <summary>The depth of a slice: one more than its deepest dependency, or zero with none.</summary>
    /// <param name="slice">The slice id.</param>
    /// <param name="dependencies">The slice dependencies by slice id.</param>
    /// <param name="depths">The computed depths by slice id.</param>
    /// <param name="stack">The slice ids on the current recursion path, in visit order.</param>
    /// <returns>The depth of the slice.</returns>
    /// <exception cref="InvalidOperationException">The slice is already on the recursion path, so the dependencies cycle.</exception>
    static int DepthOf(
        string slice,
        IReadOnlyDictionary<string, ISet<string>> dependencies,
        Dictionary<string, int> depths,
        List<string> stack)
    {
        if (depths.TryGetValue(slice, out var depth))
        {
            return depth;
        }

        if (stack.Contains(slice))
        {
            return 0;
        }

        stack.Add(slice);

        var deepest = 0;

        foreach (var dependency in dependencies[slice])
        {
            deepest = Math.Max(deepest, DepthOf(dependency, dependencies, depths, stack) + 1);
        }

        stack.RemoveAt(stack.Count - 1);
        depths[slice] = deepest;
        return deepest;
    }

    /// <summary>The module id of an aggregate id, or the id itself when it names no module record.</summary>
    /// <param name="aggregateId">The aggregate id.</param>
    /// <param name="moduleById">The module records by id.</param>
    /// <returns>The owning module id.</returns>
    static string ModuleOf(string aggregateId, IReadOnlyDictionary<string, Record> moduleById)
    {
        if (Identifiers.TrySplit(aggregateId, out _, out var home, out _)
            && home is not null)
        {
            var module = moduleById.Values
                .Where(record => Identifiers.TrySplit(record.Id, out _, out _, out var name)
                    && string.Equals(name, home, StringComparison.Ordinal))
                .Select(record => record.Id)
                .OrderBy(id => id, StringComparer.Ordinal)
                .FirstOrDefault();

            if (module is not null)
            {
                return module;
            }

            return $"module/{home}";
        }

        return aggregateId;
    }

    /// <summary>Every record id one record points at across modules or aggregates.</summary>
    /// <param name="record">The record to read.</param>
    /// <returns>The referenced record ids.</returns>
    static List<string> ReferencesOf(Record record)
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
            if (input.ValueKind != System.Text.Json.JsonValueKind.Object)
            {
                continue;
            }

            if (input.TryGetProperty(RecordFields.Identifies, out var identifies))
            {
                if (identifies.ValueKind == System.Text.Json.JsonValueKind.String
                    && identifies.GetString() is { Length: > 0 } single)
                {
                    references.Add(single);
                }
                else if (identifies.ValueKind == System.Text.Json.JsonValueKind.Array)
                {
                    references.AddRange(identifies.EnumerateArray()
                        .Where(entry => entry.ValueKind == System.Text.Json.JsonValueKind.String)
                        .Select(entry => entry.GetString()!));
                }
            }
        }

        foreach (var transition in record.Objects(RecordFields.Transitions))
        {
            if (transition.ValueKind == System.Text.Json.JsonValueKind.Object
                && transition.TryGetProperty(RecordFields.MovedBy, out var movedBy)
                && movedBy.ValueKind == System.Text.Json.JsonValueKind.String
                && movedBy.GetString() is { Length: > 0 } mover)
            {
                references.Add(mover);
            }
        }

        return references;
    }

    /// <summary>The exclusive path globs of one slice: its record folder, then its code folders.</summary>
    /// <param name="config">The consumer configuration holding the roots.</param>
    /// <param name="aggregate">The aggregate record, or null for a module-level slice.</param>
    /// <param name="moduleName">The module folder name for a module-level slice, else null.</param>
    /// <param name="members">The member records of the slice.</param>
    /// <returns>The globs in print order.</returns>
    static List<string> PathsFor(
        ConsumerConfig config,
        Record? aggregate,
        string? moduleName,
        IReadOnlyList<Record> members)
    {
        var paths = new List<string>();

        if (aggregate is not null)
        {
            var folder = Path.GetDirectoryName(aggregate.File) ?? "";

            if (folder.Length > 0)
            {
                paths.Add(PathText.Relative(config.Root, folder) + "/**");
            }

            if (Identifiers.TrySplit(aggregate.Id, out _, out var home, out var name) && home is not null)
            {
                paths.AddRange(CodeGlobs(config, home, Naming.PluralPascal(name), includeDomain: true, moduleLevel: false));
            }

            foreach (var frontend in config.Frontends)
            {
                var relative = PathText.Relative(config.Root, frontend.ModulesRoot);

                if (!LeavesRoot(relative) && Identifiers.TrySplit(aggregate.Id, out _, out var owner, out var owned) && owner is not null)
                {
                    paths.Add($"{relative}/{owner}/{Naming.PluralKebab(owned)}/**");
                }
            }
        }
        else if (moduleName is not null)
        {
            foreach (var member in members)
            {
                var folder = Path.GetDirectoryName(member.File) ?? "";

                if (folder.Length > 0
                    && !paths.Contains(PathText.Relative(config.Root, folder) + "/**", StringComparer.Ordinal))
                {
                    paths.Add(PathText.Relative(config.Root, folder) + "/**");
                }

                if (Identifiers.TrySplit(member.Id, out _, out var home, out var name) && home is not null)
                {
                    foreach (var glob in CodeGlobs(config, home, Naming.Pascal(name), includeDomain: false, moduleLevel: true))
                    {
                        if (!paths.Contains(glob, StringComparer.Ordinal))
                        {
                            paths.Add(glob);
                        }
                    }
                }
            }
        }

        return paths;
    }

    /// <summary>The code globs of one aggregate or use case folder across the module layers.</summary>
    /// <param name="config">The consumer configuration holding the module roots.</param>
    /// <param name="moduleName">The record module name.</param>
    /// <param name="folder">The PascalCase code folder.</param>
    /// <param name="includeDomain">Whether the slice is an aggregate slice that owns a Domain folder.</param>
    /// <param name="moduleLevel">Whether the folder is a module-level use case stem under the Module folder.</param>
    /// <returns>
    ///     The Domain, Application, WebApi, Infrastructure/Persistence and Infrastructure globs, or none outside
    ///     the root.
    /// </returns>
    static List<string> CodeGlobs(ConsumerConfig config, string moduleName, string folder, bool includeDomain, bool moduleLevel)
    {
        var root = ModuleRootFor(config, moduleName);

        if (root.Length == 0)
        {
            return [];
        }

        var relative = PathText.Relative(config.Root, root);

        if (LeavesRoot(relative))
        {
            return [];
        }

        var globs = new List<string>();

        if (includeDomain)
        {
            globs.Add($"{relative}/Domain/{folder}/**");
        }

        globs.Add(moduleLevel
            ? $"{relative}/Application/UseCases/Module/{folder}/**"
            : $"{relative}/Application/UseCases/{folder}/**");
        globs.Add(moduleLevel
            ? $"{relative}/WebApi/Module/{folder}/**"
            : $"{relative}/WebApi/{folder}/**");
        globs.Add($"{relative}/Infrastructure/Persistence/{folder}/**");
        globs.Add($"{relative}/Infrastructure/{folder}/**");
        return globs;
    }

    /// <summary>The module root holding a record module: the root whose folder names it, else the first.</summary>
    /// <param name="config">The consumer configuration holding the module roots.</param>
    /// <param name="moduleName">The record module name.</param>
    /// <returns>The absolute module root, or empty when the project declares none.</returns>
    static string ModuleRootFor(ConsumerConfig config, string moduleName)
    {
        var pascal = Naming.Pascal(moduleName);

        foreach (var root in config.ModulesRoots)
        {
            var folder = Path.GetFileName(root.TrimEnd(Path.DirectorySeparatorChar));

            if (string.Equals(folder, pascal, StringComparison.OrdinalIgnoreCase)
                || folder.EndsWith("." + pascal, StringComparison.OrdinalIgnoreCase))
            {
                return root;
            }
        }

        return config.ModulesRoots.Count > 0 ? config.ModulesRoots[0] : "";
    }

    /// <summary>The shared frozen globs: the Kernel, the Platform and the Contracts projects that exist.</summary>
    /// <param name="config">The consumer configuration holding the roots.</param>
    /// <returns>The frozen globs in print order.</returns>
    static List<string> FrozenFor(ConsumerConfig config)
    {
        var frozen = new List<string>();

        if (config.KernelRoot.Length > 0 && Directory.Exists(config.KernelRoot))
        {
            var relative = PathText.Relative(config.Root, config.KernelRoot);

            if (!LeavesRoot(relative))
            {
                frozen.Add(relative + "/**");
            }
        }

        if (config.PlatformRoot.Length > 0 && Directory.Exists(config.PlatformRoot))
        {
            var relative = PathText.Relative(config.Root, config.PlatformRoot);

            if (!LeavesRoot(relative))
            {
                frozen.Add(relative + "/**");
            }
        }

        foreach (var root in config.ModulesRoots)
        {
            var parent = Path.GetDirectoryName(root.TrimEnd(Path.DirectorySeparatorChar));

            if (parent is null || !Directory.Exists(parent))
            {
                continue;
            }

            var folder = Path.GetFileName(root.TrimEnd(Path.DirectorySeparatorChar));

            foreach (var contracts in Directory.GetDirectories(parent, folder + ".Contracts"))
            {
                var relative = PathText.Relative(config.Root, contracts);

                if (!LeavesRoot(relative) && !frozen.Contains(relative + "/**", StringComparer.Ordinal))
                {
                    frozen.Add(relative + "/**");
                }
            }
        }

        frozen.Sort(StringComparer.Ordinal);
        return frozen;
    }

    /// <summary>Whether a consumer-relative path leaves the consumer root.</summary>
    /// <param name="relative">The relative path with forward slashes.</param>
    /// <returns>True when the path climbs above the root.</returns>
    static bool LeavesRoot(string relative) =>
        relative == ".." || relative.StartsWith("../", StringComparison.Ordinal);

    /// <summary>
    ///     Reads check JSON findings: a document holding a <c>findings</c> array, or a bare
    ///     findings array. Each entry names a code and a root-relative or rooted path; a relative
    ///     path reads against the consumer root, and a path outside the root fails loudly.
    /// </summary>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="findingsJson">The findings JSON text.</param>
    /// <returns>The findings, or the reason the text is no findings document.</returns>
    static (List<FindingInput> Findings, string? Error) ParseFindings(ProjectModel model, string findingsJson)
    {
        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(findingsJson);
        }
        catch (JsonException)
        {
            return ([], "The findings file is not valid JSON.");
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
                && rootElement.TryGetProperty("findings", out var findingsElement)
                && findingsElement.ValueKind == JsonValueKind.Array)
            {
                entries = findingsElement;
            }
            else
            {
                return ([], "The findings file must be a check JSON document or a JSON array of findings.");
            }

            var findings = new List<FindingInput>();
            var index = 0;

            foreach (var entry in entries.EnumerateArray())
            {
                index++;

                if (entry.ValueKind != JsonValueKind.Object)
                {
                    return ([], $"Finding {index} must be an object.");
                }

                if (!entry.TryGetProperty("code", out var codeElement)
                    || codeElement.ValueKind != JsonValueKind.String
                    || codeElement.GetString() is not { Length: > 0 } code)
                {
                    return ([], $"Finding {index} names no code.");
                }

                if (!entry.TryGetProperty("path", out var pathElement)
                    || pathElement.ValueKind != JsonValueKind.String
                    || pathElement.GetString() is not { Length: > 0 } rawPath)
                {
                    return ([], $"Finding {index} names no path.");
                }

                string? subject = null;

                if (entry.TryGetProperty("subject", out var subjectElement)
                    && subjectElement.ValueKind != JsonValueKind.Null)
                {
                    if (subjectElement.ValueKind != JsonValueKind.String)
                    {
                        return ([], $"Finding {index} holds a non-string subject.");
                    }

                    subject = subjectElement.GetString();
                }

                if (entry.TryGetProperty("line", out var lineElement)
                    && lineElement.ValueKind != JsonValueKind.Number)
                {
                    return ([], $"Finding {index} holds a non-integer line.");
                }

                var fullPath = Path.IsPathRooted(rawPath)
                    ? Path.GetFullPath(rawPath)
                    : Path.GetFullPath(Path.Combine(model.Config.Root, rawPath.Replace('/', Path.DirectorySeparatorChar)));
                var relative = Slashed(PathText.Relative(model.Config.Root, fullPath));

                if (LeavesRoot(relative))
                {
                    return ([], $"Finding {index} path '{rawPath}' sits outside the consumer root.");
                }

                findings.Add(new FindingInput(code, relative, subject));
            }

            return (findings, null);
        }
    }

    /// <summary>Finds or creates the repair group one finding belongs to, by the slice or frozen glob its file falls under.</summary>
    /// <param name="finding">The finding.</param>
    /// <param name="graph">The slice graph the file globs read.</param>
    /// <param name="frozen">The shared frozen globs.</param>
    /// <param name="groups">The groups by key.</param>
    /// <returns>The finding group.</returns>
    static RepairGroup GroupOf(
        FindingInput finding,
        SliceGraph graph,
        IReadOnlyList<string> frozen,
        Dictionary<string, RepairGroup> groups)
    {
        string key;
        var frozenGlob = frozen.FirstOrDefault(glob => MatchesGlob(finding.Path, glob));

        if (frozenGlob is not null)
        {
            key = "frozen:" + frozenGlob;
        }
        else
        {
            var slice = graph.Slices
                .OrderBy(candidate => candidate.Id, StringComparer.Ordinal)
                .FirstOrDefault(candidate => candidate.Paths.Any(glob => MatchesGlob(finding.Path, glob)));
            key = slice is not null ? "slice:" + slice.Id : "file:" + finding.Path;
        }

        if (!groups.TryGetValue(key, out var group))
        {
            group = new RepairGroup { Key = key };
            groups[key] = group;
        }

        return group;
    }

    /// <summary>Assigns each row the wave one past its deepest dependency, or wave 1 with none; a dependency cycle fails loudly.</summary>
    /// <param name="rows">The rows with placeholder waves.</param>
    /// <returns>The rows at their computed waves.</returns>
    /// <exception cref="InvalidOperationException">The row dependencies cycle.</exception>
    static List<LedgerRow> LevelRows(IReadOnlyList<LedgerRow> rows)
    {
        var byId = rows.ToDictionary(row => row.Id, StringComparer.Ordinal);
        var depths = new Dictionary<string, int>(StringComparer.Ordinal);
        var active = new HashSet<string>(StringComparer.Ordinal);

        int DepthOfRow(string id)
        {
            if (depths.TryGetValue(id, out var depth))
            {
                return depth;
            }

            if (!active.Add(id))
            {
                throw new InvalidOperationException($"Ledger row dependencies cycle at '{id}'.");
            }

            var deepest = 0;

            foreach (var dependency in byId[id].Depends)
            {
                deepest = Math.Max(deepest, DepthOfRow(dependency) + 1);
            }

            active.Remove(id);
            depths[id] = deepest;
            return deepest;
        }

        return rows.Select(row => row with { Wave = DepthOfRow(row.Id) + 1 }).ToList();
    }

    /// <summary>
    ///     Makes owned globs disjoint within every wave: rows claim their globs in identifier
    ///     order, an overlapping glob drops out, and a row left empty claims its fallback globs.
    /// </summary>
    /// <param name="rows">The ledger rows before disjointness.</param>
    /// <param name="fallbackByRow">The fallback owned globs by row identifier.</param>
    /// <returns>The rows with disjoint owned globs, examples reset to the first kept glob.</returns>
    /// <exception cref="InvalidOperationException">A row owns no glob disjoint from its wave.</exception>
    static List<LedgerRow> MakeWaveDisjoint(
        IReadOnlyList<LedgerRow> rows,
        Dictionary<string, IReadOnlyList<string>> fallbackByRow)
    {
        var claimedByWave = new Dictionary<int, List<string>>();
        var result = new List<LedgerRow>();

        foreach (var row in rows.OrderBy(row => row.Wave).ThenBy(row => row.Id, StringComparer.Ordinal))
        {
            if (!claimedByWave.TryGetValue(row.Wave, out var claimed))
            {
                claimed = [];
                claimedByWave[row.Wave] = claimed;
            }

            var kept = row.Owns.Where(glob => !claimed.Any(other => GlobsOverlap(glob, other))).ToList();

            if (kept.Count == 0
                && fallbackByRow.TryGetValue(row.Id, out var fallback))
            {
                kept = fallback.Where(glob => !claimed.Any(other => GlobsOverlap(glob, other))).ToList();
            }

            if (kept.Count == 0)
            {
                throw new InvalidOperationException(
                    $"Ledger row '{row.Id}' in wave {row.Wave} owns no path disjoint from the rows before it in that wave.");
            }

            claimed.AddRange(kept);
            result.Add(row with { Owns = kept, Example = kept[0] });
        }

        return result;
    }

    /// <summary>Whether two owned globs claim a common path: equal globs, or one <c>/**</c> prefix holding the other.</summary>
    /// <param name="first">The first glob or exact path.</param>
    /// <param name="second">The second glob or exact path.</param>
    /// <returns>True when the two claim a common path.</returns>
    static bool GlobsOverlap(string first, string second)
    {
        var firstPrefix = GlobPrefix(first);
        var secondPrefix = GlobPrefix(second);

        return firstPrefix == secondPrefix
            || firstPrefix.StartsWith(secondPrefix + "/", StringComparison.OrdinalIgnoreCase)
            || secondPrefix.StartsWith(firstPrefix + "/", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The claimed prefix of one glob: the folder before a trailing <c>/**</c>, else the path itself.</summary>
    /// <param name="glob">The glob or exact path.</param>
    /// <returns>The claimed prefix with forward slashes.</returns>
    static string GlobPrefix(string glob)
    {
        var slashed = Slashed(glob);
        return slashed.EndsWith("/**", StringComparison.Ordinal) ? slashed[..^3] : slashed;
    }

    /// <summary>The ledger identifier of a record or slice identifier: slashes become dots and every other unsafe character becomes a dash.</summary>
    /// <param name="rawId">The record or slice identifier.</param>
    /// <returns>The ledger identifier.</returns>
    static string LedgerIdOf(string rawId)
    {
        var chars = rawId.Select(character => character == '/' || character == '\\'
            ? '.'
            : char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '_'
                ? character
                : '-').ToArray();
        return new string(chars);
    }

    /// <summary>Reserves one ledger identifier, suffixing a counter when the plain identifier is taken.</summary>
    /// <param name="baseId">The preferred identifier.</param>
    /// <param name="usedIds">The reserved identifiers.</param>
    /// <returns>The reserved identifier.</returns>
    static string UniqueId(string baseId, HashSet<string> usedIds)
    {
        var candidate = baseId;
        var counter = 2;

        while (!usedIds.Add(candidate))
        {
            candidate = $"{baseId}-{counter}";
            counter++;
        }

        return candidate;
    }

    /// <summary>The foundation row identifier of one shared frozen glob, from its last folder segment.</summary>
    /// <param name="glob">The frozen glob.</param>
    /// <returns>The foundation row identifier without its reserved suffix.</returns>
    static string FoundationIdOf(string glob)
    {
        var directory = GlobPrefix(glob);
        var lastSegment = directory[(directory.LastIndexOf('/') + 1)..];
        var slug = new string(lastSegment.Select(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '-'
            ? char.ToLowerInvariant(character)
            : '-').ToArray()).Trim('-', '.');
        return $"foundation.{(slug.Length > 0 ? slug : "shared")}";
    }

    /// <summary>The note of one foundation row, naming the shared path kind the glob holds.</summary>
    /// <param name="glob">The frozen glob.</param>
    /// <returns>The foundation row note.</returns>
    static string FoundationNoteOf(string glob)
    {
        var kind = glob.Contains("Contracts", StringComparison.OrdinalIgnoreCase)
            ? "Contracts"
            : glob.Contains("Kernel", StringComparison.OrdinalIgnoreCase)
                ? "Kernel"
                : glob.Contains("Platform", StringComparison.OrdinalIgnoreCase)
                    ? "Platform"
                    : "shared";
        return kind == "shared"
            ? "Shared foundation paths held by the foundation slice; slices leave them unchanged."
            : $"Shared {kind} paths held by the foundation slice; slices leave them unchanged.";
    }

    /// <summary>The repair row identifier of one unassigned finding file, from its path without its extension.</summary>
    /// <param name="path">The root-relative finding path.</param>
    /// <returns>The repair row identifier without its reserved suffix.</returns>
    static string RepairIdOf(string path)
    {
        var dot = path.LastIndexOf('.');
        var slash = path.LastIndexOf('/');
        var stem = dot > slash ? path[..dot] : path;
        return $"repair.{LedgerIdOf(stem)}";
    }

    /// <summary>The distinct globs of a slice, slashed and in first-seen order.</summary>
    /// <param name="paths">The slice path globs.</param>
    /// <returns>The distinct globs.</returns>
    static List<string> DistinctSlashed(IReadOnlyList<string> paths)
    {
        var distinct = new List<string>();

        foreach (var path in paths)
        {
            var slashed = Slashed(path);

            if (slashed.Length > 0 && !distinct.Contains(slashed, StringComparer.Ordinal))
            {
                distinct.Add(slashed);
            }
        }

        return distinct;
    }

    /// <summary>The fallback owned globs of one slice: the record folders of its member records.</summary>
    /// <param name="root">The consumer root the record folders are relative to.</param>
    /// <param name="recordById">The records by identifier.</param>
    /// <param name="slice">The slice.</param>
    /// <returns>The distinct record folder globs in ordinal order.</returns>
    static List<string> FallbackOwnsOf(string root, Dictionary<string, Record> recordById, Slice slice)
    {
        var folders = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var recordId in slice.Records)
        {
            if (!recordById.TryGetValue(recordId, out var record) || record.File.Length == 0)
            {
                continue;
            }

            var folder = Path.GetDirectoryName(record.File) ?? "";

            if (folder.Length == 0)
            {
                continue;
            }

            var relative = Slashed(PathText.Relative(root, folder));

            if (!LeavesRoot(relative))
            {
                folders.Add(relative + "/**");
            }
        }

        return [.. folders];
    }

    /// <summary>The dependency slice ids of one slice, or none when the plan carries no dependency map.</summary>
    /// <param name="plan">The wave plan.</param>
    /// <param name="sliceId">The slice identifier.</param>
    /// <returns>The dependency slice ids in ordinal order.</returns>
    static IReadOnlyList<string> DependenciesOf(Plan plan, string sliceId) =>
        plan.Dependencies is not null && plan.Dependencies.TryGetValue(sliceId, out var depends)
            ? depends
            : [];

    /// <summary>Sorts a slice dependency map into ordinal lists by slice identifier.</summary>
    /// <param name="dependencies">The dependency sets by slice identifier.</param>
    /// <returns>The dependency lists by slice identifier.</returns>
    static Dictionary<string, IReadOnlyList<string>> SortedDependencies(IReadOnlyDictionary<string, ISet<string>> dependencies)
    {
        var sorted = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

        foreach (var sliceId in dependencies.Keys.OrderBy(id => id, StringComparer.Ordinal))
        {
            sorted[sliceId] = [.. dependencies[sliceId].OrderBy(id => id, StringComparer.Ordinal)];
        }

        return sorted;
    }

    /// <summary>The 1-based wave number of every slice of a plan.</summary>
    /// <param name="plan">The plan.</param>
    /// <returns>The wave numbers by slice identifier.</returns>
    static Dictionary<string, int> WaveBySlice(Plan plan)
    {
        var waveBySlice = new Dictionary<string, int>(StringComparer.Ordinal);

        for (var wave = 0; wave < plan.Waves.Count; wave++)
        {
            foreach (var sliceId in plan.Waves[wave])
            {
                waveBySlice[sliceId] = wave + 1;
            }
        }

        return waveBySlice;
    }

    /// <summary>Writes one string array property of a JSON object.</summary>
    /// <param name="writer">The JSON writer.</param>
    /// <param name="name">The property name.</param>
    /// <param name="values">The string values.</param>
    static void WriteStrings(Utf8JsonWriter writer, string name, IEnumerable<string> values)
    {
        writer.WriteStartArray(name);

        foreach (var value in values)
        {
            writer.WriteStringValue(value);
        }

        writer.WriteEndArray();
    }

    /// <summary>One ledger field with tab and newline characters read as spaces, so one row stays one line.</summary>
    /// <param name="value">The field value.</param>
    /// <returns>The single-line field value.</returns>
    static string FieldOf(string value) => value.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');

    /// <summary>One owned glob as a ledger field item; a glob holding the owns separator cannot round-trip and fails loudly.</summary>
    /// <param name="value">The glob.</param>
    /// <returns>The single-line glob.</returns>
    /// <exception cref="InvalidOperationException">The glob contains a semicolon, tab or newline.</exception>
    static string OwnsFieldOf(string value)
    {
        if (value.Contains(';') || value.Contains('\t') || value.Contains('\n') || value.Contains('\r'))
        {
            throw new InvalidOperationException($"Owned glob '{value}' cannot be written in a ledger row.");
        }

        return value;
    }

    /// <summary>One finding read from check JSON output, with its path relative to the consumer root.</summary>
    /// <param name="Code">The finding code.</param>
    /// <param name="Path">The root-relative slashed finding path.</param>
    /// <param name="Subject">The subject record identifier, or null when the finding holds none.</param>
    sealed record FindingInput(string Code, string Path, string? Subject);

    /// <summary>One repair group while findings collect into it.</summary>
    sealed class RepairGroup
    {
        /// <summary>Gets the group key: a slice identifier key, a frozen glob key, or a file path key.</summary>
        public required string Key { get; init; }

        /// <summary>Gets the distinct finding paths in the group.</summary>
        public HashSet<string> Files { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the distinct finding codes in the group.</summary>
        public HashSet<string> Codes { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the distinct subject record identifiers in the group.</summary>
        public HashSet<string> Subjects { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets or sets how many findings the group holds.</summary>
        public int Count { get; set; }
    }

    /// <summary>Internal graph state produced before wave depth calculation.</summary>
    /// <param name="Slices">All slices in ordinal order.</param>
    /// <param name="SliceByRecordId">Maps record id to its owning slice id.</param>
    /// <param name="ModuleById">Module records by id.</param>
    /// <param name="Dependencies">Slice dependency edges by slice id.</param>
    sealed record SliceGraph(
        IReadOnlyList<Slice> Slices,
        Dictionary<string, string> SliceByRecordId,
        Dictionary<string, Record> ModuleById,
        Dictionary<string, ISet<string>> Dependencies);
}
