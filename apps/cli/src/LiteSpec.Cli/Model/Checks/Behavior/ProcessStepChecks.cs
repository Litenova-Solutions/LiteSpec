using System.Text.Json;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Behavior;

/// <summary>The process step checks: every step waits for steps the process holds in an order with no cycle, every step key is stated once and lies on a path from a first step to the completion, the correlation key names a trigger event field and includes the tenant when the process spans modules or a step command requires one, and every step and completion runs a command use case of a participant module that names the process module in via.</summary>
/// <follows>litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant</follows>
internal static class ProcessStepChecks
{
    /// <summary>One process step as the checks read it: its key, the command it runs, the steps it waits for, and the command that compensates it.</summary>
    /// <param name="Id">The step key inside its process.</param>
    /// <param name="Runs">The use case the step runs.</param>
    /// <param name="After">The step keys that finish before this step runs.</param>
    /// <param name="CompensatedBy">The use case that undoes this step, or empty when the step states none.</param>
    internal sealed record ProcessStep(string Id, string Runs, IReadOnlyList<string> After, string CompensatedBy = "");

    /// <summary>Reports process-step-invalid for a step after naming a missing step, a cycle in the step order, a runs that is no participant command, and a run command whose via names no process module; process-step-duplicate for a step key stated twice; process-step-unreachable for a step on no path from a first step to the completion; and process-correlation-unscoped for a correlation key naming no trigger field or a tenant-scoped process whose key omits the tenant.</summary>
    /// <param name="model">The loaded project model that holds every process, module and use case record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        foreach (var process in model.Records.Where(record => !record.Derived && record.Type == RecordTypes.Process).OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            CheckAfter(process, findings);
            CheckCycles(process, findings);
            CheckDuplicates(process, findings);
            CheckUnreachable(process, findings);
            CheckCorrelation(model, process, findings);
            CheckRuns(model, process, findings);
        }
    }

    /// <summary>The commands a process runs: its steps' runs, then its completion run.</summary>
    /// <param name="process">The process record whose runs are read.</param>
    /// <returns>Each runs target as written, in step order with the completion last.</returns>
    internal static IEnumerable<string> RunsOf(Record process)
    {
        foreach (var step in StepsOf(process))
        {
            if (step.Runs.Length > 0)
            {
                yield return step.Runs;
            }
        }

        if (CompletesWithRunOf(process) is { Length: > 0 } completes)
        {
            yield return completes;
        }
    }

    /// <summary>The steps a process declares, in declaration order.</summary>
    /// <param name="process">The process record whose steps are read.</param>
    /// <returns>Each step with its key, run target and waited-for steps.</returns>
    internal static IReadOnlyList<ProcessStep> StepsOf(Record process)
    {
        var steps = new List<ProcessStep>();

        foreach (var entry in process.Objects(RecordFields.Steps))
        {
            if (entry.TryGetProperty(RecordFields.Id, out var id)
                && id.ValueKind == System.Text.Json.JsonValueKind.String
                && id.GetString() is { Length: > 0 } key)
            {
                var runs = entry.TryGetProperty(RecordFields.Runs, out var target)
                    && target.ValueKind == System.Text.Json.JsonValueKind.String
                        ? target.GetString() ?? ""
                        : "";
                var after = new List<string>();

                if (entry.TryGetProperty(RecordFields.After, out var waits)
                    && waits.ValueKind == System.Text.Json.JsonValueKind.Array)
                {
                    after.AddRange(waits.EnumerateArray()
                        .Where(candidate => candidate.ValueKind == System.Text.Json.JsonValueKind.String)
                        .Select(candidate => candidate.GetString()!)
                        .Where(candidate => candidate.Length > 0));
                }

                var compensatedBy = entry.TryGetProperty(RecordFields.CompensatedBy, out var undo)
                    && undo.ValueKind == JsonValueKind.String
                        ? undo.GetString() ?? ""
                        : "";

                steps.Add(new ProcessStep(key, runs, after, compensatedBy));
            }
        }

        return steps;
    }

    /// <summary>The use cases that a step of the tenant-erasure process runs: their handlers erase through the repository, and their atomic groups may bind more than four aggregates.</summary>
    /// <param name="model">The loaded project model that holds every process record.</param>
    /// <returns>The identifiers of the use cases the tenant-erasure steps run.</returns>
    internal static HashSet<string> TenantErasureSteps(ProjectModel model)
    {
        var steps = new HashSet<string>(StringComparer.Ordinal);

        foreach (var process in model.Records.Where(record => !record.Derived && record.Type == RecordTypes.Process))
        {
            if (process.Field(RecordFields.Erases) != "tenant")
            {
                continue;
            }

            foreach (var step in StepsOf(process))
            {
                if (step.Runs.Length > 0)
                {
                    steps.Add(Identifiers.BaseId(step.Runs));
                }
            }
        }

        return steps;
    }

    /// <summary>The command the process runs to complete, or null when it states none.</summary>
    /// <param name="process">The process record whose completion is read.</param>
    /// <returns>The completion run target, or null when the record states none.</returns>
    internal static string? CompletesWithRunOf(Record process)
    {
        if (process.Raw.ValueKind != System.Text.Json.JsonValueKind.Object
            || !process.Raw.TryGetProperty(RecordFields.CompletesWith, out var completes)
            || completes.ValueKind != System.Text.Json.JsonValueKind.Object
            || !completes.TryGetProperty(RecordFields.Runs, out var target)
            || target.ValueKind != System.Text.Json.JsonValueKind.String)
        {
            return null;
        }

        return target.GetString() is { Length: > 0 } runs ? runs : null;
    }

    /// <summary>Reports a step after naming a step the process does not hold.</summary>
    /// <param name="process">The process record whose step order is read.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckAfter(Record process, List<Finding> findings)
    {
        var steps = StepsOf(process).Select(step => step.Id).ToHashSet(StringComparer.Ordinal);

        foreach (var step in StepsOf(process))
        {
            foreach (var waited in step.After.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
            {
                if (!steps.Contains(waited))
                {
                    findings.Add(new Finding(
                        "process-step-invalid",
                        $"Process '{process.Id}' runs step '{step.Id}' after '{waited}', which is no step of the process.",
                        process.File,
                        process.Line,
                        SubjectOf(process)));
                }
            }
        }
    }

    /// <summary>Reports each cycle in the step order once, in canonical order starting at the smallest step key.</summary>
    /// <param name="process">The process record whose step order is read.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckCycles(Record process, List<Finding> findings)
    {
        var steps = StepsOf(process).Select(step => step.Id).ToHashSet(StringComparer.Ordinal);
        var waits = StepsOf(process)
            .GroupBy(step => step.Id, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.SelectMany(step => step.After)
                    .Where(waited => steps.Contains(waited))
                    .Distinct(StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal)
                    .ToList(),
                StringComparer.Ordinal);
        var reported = new HashSet<string>(StringComparer.Ordinal);

        foreach (var start in waits.Keys.Order(StringComparer.Ordinal))
        {
            var path = new List<string> { start };
            var inPath = new HashSet<string>(StringComparer.Ordinal) { start };

            WalkCycle(process, waits, start, path, inPath, reported, findings);
        }
    }

    /// <summary>Walks the step order depth-first from one step, reporting each loop back to the start.</summary>
    /// <param name="process">The process record the finding is about.</param>
    /// <param name="waits">The waited-for steps by step key.</param>
    /// <param name="current">The step the walk stands on.</param>
    /// <param name="path">The steps on the current walk, starting with the start step.</param>
    /// <param name="inPath">The steps on the current walk, for constant-time membership.</param>
    /// <param name="reported">The cycle keys already reported, so each cycle reports once.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void WalkCycle(
        Record process,
        Dictionary<string, List<string>> waits,
        string current,
        List<string> path,
        HashSet<string> inPath,
        HashSet<string> reported,
        List<Finding> findings)
    {
        if (!waits.TryGetValue(current, out var targets))
        {
            return;
        }

        foreach (var next in targets)
        {
            if (next == path[0])
            {
                var turn = path.IndexOf(path.Min(StringComparer.Ordinal)!);
                var rotated = path.Skip(turn).Concat(path.Take(turn)).ToList();
                var key = string.Join(" -> ", rotated);

                if (reported.Add(key))
                {
                    findings.Add(new Finding(
                        "process-step-invalid",
                        $"Process '{process.Id}' holds a step cycle: {key} -> {rotated[0]}.",
                        process.File,
                        process.Line,
                        SubjectOf(process)));
                }
            }
            else if (inPath.Add(next))
            {
                path.Add(next);
                WalkCycle(process, waits, next, path, inPath, reported, findings);
                path.RemoveAt(path.Count - 1);
                inPath.Remove(next);
            }
        }
    }

    /// <summary>Reports each step key the process declares more than once.</summary>
    /// <param name="process">The process record whose step keys are read.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckDuplicates(Record process, List<Finding> findings)
    {
        foreach (var group in StepsOf(process)
            .GroupBy(step => step.Id, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            findings.Add(new Finding(
                "process-step-duplicate",
                $"Process '{process.Id}' declares step '{group.Key}' {group.Count()} times.",
                process.File,
                process.Line,
                SubjectOf(process)));
        }
    }

    /// <summary>Reports each step on no path from a first step to the completion: unreachable from a step with no waited-for step, or unable to reach a last step the completion follows.</summary>
    /// <param name="process">The process record whose step order is read.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckUnreachable(Record process, List<Finding> findings)
    {
        var steps = StepsOf(process);
        var ids = steps.Select(step => step.Id).ToHashSet(StringComparer.Ordinal);

        if (ids.Count == 0)
        {
            return;
        }

        var waitsFor = steps
            .GroupBy(step => step.Id, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.SelectMany(step => step.After).Where(waited => ids.Contains(waited)).Distinct(StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal),
                StringComparer.Ordinal);
        var entries = steps
            .GroupBy(step => step.Id, StringComparer.Ordinal)
            .Where(group => group.All(step => step.After.Count == 0))
            .Select(group => group.Key)
            .ToHashSet(StringComparer.Ordinal);
        var successors = ids.ToDictionary(
            id => id,
            id => ids.Where(candidate => waitsFor[candidate].Contains(id)).Order(StringComparer.Ordinal).ToList(),
            StringComparer.Ordinal);

        var reachable = ReachableFrom(entries, successors.ToDictionary(pair => pair.Key, pair => (IEnumerable<string>)pair.Value, StringComparer.Ordinal));
        var terminals = ids.Where(id => successors[id].Count == 0).ToHashSet(StringComparer.Ordinal);
        var canComplete = ReachableFrom(terminals, waitsFor.ToDictionary(pair => pair.Key, pair => (IEnumerable<string>)pair.Value, StringComparer.Ordinal));

        foreach (var id in ids.Order(StringComparer.Ordinal))
        {
            if (!reachable.Contains(id) || !canComplete.Contains(id))
            {
                findings.Add(new Finding(
                    "process-step-unreachable",
                    $"Process '{process.Id}' step '{id}' lies on no path from a first step to completesWith.",
                    process.File,
                    process.Line,
                    SubjectOf(process)));
            }
        }
    }

    /// <summary>Reports a correlation key that names no field of the trigger event, and a process whose participants span modules or whose step command requires a tenant while its correlation key omits the tenant.</summary>
    /// <param name="model">The loaded project model that resolves the trigger event and each step command.</param>
    /// <param name="process">The process record whose correlation is read.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckCorrelation(ProjectModel model, Record process, List<Finding> findings)
    {
        if (process.Field(RecordFields.TriggeredBy) is { Length: > 0 } trigger
            && model.ById.TryGetValue(Identifiers.BaseId(trigger), out var resolved))
        {
            var key = process.Field(RecordFields.CorrelationKey);

            if (key is { Length: > 0 } && !EventFieldNames(resolved).Contains(key))
            {
                findings.Add(new Finding(
                    "process-correlation-unscoped",
                    $"Process '{process.Id}' correlationKey '{key}' names no field of trigger '{resolved.Id}'.",
                    process.File,
                    process.Line,
                    SubjectOf(process)));
            }
        }

        var spansModules = process.Ids(RecordFields.Participants)
            .Select(Identifiers.BaseId)
            .Distinct(StringComparer.Ordinal)
            .Count() > 1;

        if ((spansModules || RequiresTenant(model, process))
            && !IsTrue(process, RecordFields.CorrelationIncludesTenant))
        {
            findings.Add(new Finding(
                "process-correlation-unscoped",
                $"Process '{process.Id}' coordinates steps across modules or for a tenant with correlationIncludesTenant not true.",
                process.File,
                process.Line,
                SubjectOf(process)));
        }
    }

    /// <summary>Whether any step command of the process requires a tenant, or the process erases a tenant.</summary>
    /// <param name="model">The loaded project model that resolves each step command.</param>
    /// <param name="process">The process record whose steps are read.</param>
    /// <returns>True when a step command runs in its own tenant scope, or the process erases a tenant; otherwise false.</returns>
    private static bool RequiresTenant(ProjectModel model, Record process)
    {
        if (process.Field(RecordFields.Erases) == "tenant")
        {
            return true;
        }

        foreach (var step in StepsOf(process))
        {
            if (step.Runs.Length == 0
                || !model.ById.TryGetValue(Identifiers.BaseId(step.Runs), out var resolved))
            {
                continue;
            }

            if (resolved.Raw.ValueKind == JsonValueKind.Object
                && resolved.Raw.TryGetProperty(RecordFields.Access, out var access)
                && access.ValueKind == JsonValueKind.Object
                && Str(access, RecordFields.Tenant) == "own")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether one record field states the JSON value true.</summary>
    /// <param name="record">The record whose field is read.</param>
    /// <param name="name">The field name.</param>
    /// <returns>True when the field holds true; otherwise false.</returns>
    private static bool IsTrue(Record record, string name) =>
        record.Raw.ValueKind == JsonValueKind.Object
        && record.Raw.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.True;

    /// <summary>The field names one event declares, in string or object form.</summary>
    /// <param name="record">The event record whose fields are read.</param>
    /// <returns>Each declared field name.</returns>
    private static HashSet<string> EventFieldNames(Record record)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Fields, out var fields)
            || fields.ValueKind != JsonValueKind.Array)
        {
            return names;
        }

        foreach (var entry in fields.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 } named)
            {
                names.Add(named);
            }
            else if (Str(entry, RecordFields.Name) is { Length: > 0 } name)
            {
                names.Add(name);
            }
        }

        return names;
    }

    /// <summary>The nodes reachable from a set of starts following one adjacency map.</summary>
    /// <param name="starts">The nodes the walk starts on.</param>
    /// <param name="next">The following nodes by node.</param>
    /// <returns>Each reachable node, starts included.</returns>
    private static HashSet<string> ReachableFrom(IEnumerable<string> starts, Dictionary<string, IEnumerable<string>> next)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<string>(starts);

        while (pending.Count > 0)
        {
            var current = pending.Pop();

            if (!seen.Add(current))
            {
                continue;
            }

            if (next.TryGetValue(current, out var following))
            {
                foreach (var node in following)
                {
                    pending.Push(node);
                }
            }
        }

        return seen;
    }

    /// <summary>Reports a runs that is no command use case of a participant module, and a run command whose via names no process module.</summary>
    /// <param name="model">The loaded project model that holds every use case and module record.</param>
    /// <param name="process">The process record whose runs are read.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckRuns(ProjectModel model, Record process, List<Finding> findings)
    {
        var participants = process.Ids(RecordFields.Participants)
            .Select(Identifiers.BaseId)
            .ToHashSet(StringComparer.Ordinal);
        var processModule = LocalityChecks.ModuleOf(model, process) is { Length: > 0 } home ? $"module/{home}" : null;

        foreach (var (label, target) in RunsLabeled(process))
        {
            if (!model.ById.TryGetValue(Identifiers.BaseId(target), out var resolved))
            {
                continue;
            }

            if (resolved.Type != RecordTypes.UseCase)
            {
                findings.Add(new Finding(
                    "process-step-invalid",
                    $"Process '{process.Id}' {label} '{target}', which is a {resolved.Type}; a process step runs a command use case of a participant module.",
                    process.File,
                    process.Line,
                    SubjectOf(process)));
                continue;
            }

            if (resolved.Field(RecordFields.Kind) == "query")
            {
                findings.Add(new Finding(
                    "process-step-invalid",
                    $"Process '{process.Id}' {label} '{target}', which is a query; a process step runs a command use case of a participant module.",
                    process.File,
                    process.Line,
                    SubjectOf(process)));
                continue;
            }

            if (resolved.Field(RecordFields.Kind) != "command")
            {
                continue;
            }

            var holder = LocalityChecks.ModuleOf(model, resolved) is { Length: > 0 } name ? $"module/{name}" : null;

            if (holder is null || !participants.Contains(holder))
            {
                findings.Add(new Finding(
                    "process-step-invalid",
                    holder is null
                        ? $"Process '{process.Id}' {label} '{target}', which sits in no participant module of the process."
                        : $"Process '{process.Id}' {label} '{target}' of module '{holder}', which is no participant of the process.",
                    process.File,
                    process.Line,
                    SubjectOf(process)));
                continue;
            }

            if (processModule is not null
                && !resolved.Ids(RecordFields.Via).Select(Identifiers.BaseId).Contains(processModule, StringComparer.Ordinal))
            {
                findings.Add(new Finding(
                    "process-step-invalid",
                    $"Process '{process.Id}' {label} '{target}', whose 'via' names no '{processModule}'.",
                    process.File,
                    process.Line,
                    SubjectOf(process)));
            }
        }
    }

    /// <summary>The runs a process declares, each labeled as a step run or the completion run.</summary>
    /// <param name="process">The process record whose runs are read.</param>
    /// <returns>Each runs target with its step label, in step order with the completion last.</returns>
    private static IEnumerable<(string Label, string Target)> RunsLabeled(Record process)
    {
        foreach (var step in StepsOf(process))
        {
            if (step.Runs.Length > 0)
            {
                yield return ($"step '{step.Id}' runs", step.Runs);
            }
        }

        if (CompletesWithRunOf(process) is { Length: > 0 } completes)
        {
            yield return ("completes with", completes);
        }
    }
}
