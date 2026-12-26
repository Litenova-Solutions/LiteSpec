using System.Text.Json;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Behavior;

/// <summary>The effect-loop check: the unified async effect graph that use cases, reactions, jobs, processes, read models and events declare holds no loop without a stated bound.</summary>
/// <follows>litespec/core/principles#end-every-effect-cycle-in-a-domain-event</follows>
internal static class EffectLoopChecks
{
    /// <summary>Reports an effect loop with no stated bound.</summary>
    /// <param name="model">The loaded project model that holds every record and its effect edges.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var graph = EffectGraph(model);
        var reported = new HashSet<string>(StringComparer.Ordinal);

        foreach (var start in graph.Keys.Order(StringComparer.Ordinal))
        {
            var path = new List<string> { start };
            var inPath = new HashSet<string>(StringComparer.Ordinal) { start };

            WalkLoop(model, graph, start, path, inPath, reported, findings);
        }
    }

    /// <summary>
    ///     The unified async effect edges: use-case effects and raises, each raised event into the module
    ///     events and integration events that translate it, reaction triggers reversed into event edges with
    ///     the reaction effects, job effects, process triggers with each step run and the completion run,
    ///     and read-model source events into the read model.
    /// </summary>
    /// <param name="model">The loaded project model that holds every record and its effect edges.</param>
    /// <returns>The effect graph by source identifier, with each target list in ordinal order.</returns>
    private static Dictionary<string, List<string>> EffectGraph(ProjectModel model)
    {
        var graph = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        void Edge(string from, string to)
        {
            var baseId = Identifiers.BaseId(to);

            if (!model.ById.ContainsKey(baseId))
            {
                return;
            }

            if (!graph.TryGetValue(from, out var targets))
            {
                targets = [];
                graph[from] = targets;
            }

            if (!targets.Contains(baseId, StringComparer.Ordinal))
            {
                targets.Add(baseId);
            }
        }

        foreach (var record in model.Records)
        {
            if (record.Type == RecordTypes.UseCase)
            {
                foreach (var entry in EffectEntries(record))
                {
                    foreach (var target in EffectTargets(entry))
                    {
                        Edge(record.Id, target);
                    }
                }

                foreach (var raised in record.Ids(RecordFields.Raises))
                {
                    Edge(record.Id, raised);
                }
            }
            else if (record.Type == RecordTypes.Reaction)
            {
                foreach (var trigger in ReactionEventTriggers(record))
                {
                    var baseId = Identifiers.BaseId(trigger);

                    if (model.ById.TryGetValue(baseId, out var resolved)
                        && resolved.Type is RecordTypes.DomainEvent or RecordTypes.ModuleEvent or RecordTypes.IntegrationEvent)
                    {
                        Edge(baseId, record.Id);
                    }
                }

                foreach (var entry in EffectEntries(record))
                {
                    foreach (var target in EffectTargets(entry))
                    {
                        Edge(record.Id, target);
                    }
                }
            }
            else if (record.Type == RecordTypes.Job)
            {
                foreach (var entry in EffectEntries(record))
                {
                    foreach (var target in EffectTargets(entry))
                    {
                        Edge(record.Id, target);
                    }
                }
            }
            else if (record.Type == RecordTypes.Process && !record.Derived)
            {
                foreach (var trigger in record.Ids(RecordFields.TriggeredBy))
                {
                    var baseId = Identifiers.BaseId(trigger);

                    if (model.ById.TryGetValue(baseId, out var resolved)
                        && resolved.Type is RecordTypes.DomainEvent or RecordTypes.ModuleEvent or RecordTypes.IntegrationEvent)
                    {
                        Edge(baseId, record.Id);
                    }
                }

                foreach (var step in ProcessStepChecks.StepsOf(record))
                {
                    if (step.Runs.Length > 0)
                    {
                        Edge(record.Id, step.Runs);
                    }
                }

                if (ProcessStepChecks.CompletesWithRunOf(record) is { } completes)
                {
                    Edge(record.Id, completes);
                }
            }
            else if (record.Type == RecordTypes.ReadModel)
            {
                foreach (var field in record.Objects(RecordFields.Fields))
                {
                    if (Str(field, RecordFields.From) is { Length: > 0 } from)
                    {
                        Edge(Identifiers.BaseId(from), record.Id);
                    }

                    if (Str(field, RecordFields.ErasedBy) is { Length: > 0 } erasedBy)
                    {
                        Edge(Identifiers.BaseId(erasedBy), record.Id);
                    }
                }

                foreach (var removedBy in record.Ids(RecordFields.RemovedBy))
                {
                    Edge(removedBy, record.Id);
                }
            }
        }

        // A raised domain event reaches each module event and each outbound integration event that translates it.
        foreach (var published in model.Records.Where(record => record.Type is RecordTypes.ModuleEvent or RecordTypes.IntegrationEvent))
        {
            foreach (var translated in published.Ids(RecordFields.Translates))
            {
                Edge(Identifiers.BaseId(translated), published.Id);
            }
        }

        foreach (var targets in graph.Values)
        {
            targets.Sort(StringComparer.Ordinal);
        }

        return graph;
    }

    /// <summary>Walks the effect graph depth-first from one node, reporting each loop back to the start.</summary>
    /// <param name="model">The loaded project model that resolves each record in a found loop.</param>
    /// <param name="graph">The effect graph by source identifier.</param>
    /// <param name="current">The node the walk stands on.</param>
    /// <param name="path">The nodes on the current walk, starting with the start node.</param>
    /// <param name="inPath">The nodes on the current walk, for constant-time membership.</param>
    /// <param name="reported">The loop keys already reported, so each loop reports once.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void WalkLoop(
        ProjectModel model,
        Dictionary<string, List<string>> graph,
        string current,
        List<string> path,
        HashSet<string> inPath,
        HashSet<string> reported,
        List<Finding> findings)
    {
        if (!graph.TryGetValue(current, out var targets))
        {
            return;
        }

        foreach (var next in targets)
        {
            if (next == path[0] && path.Count >= 1)
            {
                ReportLoop(model, path, reported, findings);
            }
            else if (inPath.Add(next))
            {
                path.Add(next);
                WalkLoop(model, graph, next, path, inPath, reported, findings);
                path.RemoveAt(path.Count - 1);
                inPath.Remove(next);
            }
        }
    }

    /// <summary>Reports one found effect loop once, unless a domain event and a stated bound on a reaction or job in the loop exempt it.</summary>
    /// <param name="model">The loaded project model that resolves each record in the loop.</param>
    /// <param name="path">The nodes on the walk that closes the loop.</param>
    /// <param name="reported">The loop keys already reported, so each loop reports once.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void ReportLoop(
        ProjectModel model, List<string> path, HashSet<string> reported, List<Finding> findings)
    {
        var turn = path.IndexOf(path.Min(StringComparer.Ordinal)!);
        var rotated = path.Skip(turn).Concat(path.Take(turn)).ToList();
        var key = string.Join(" -> ", rotated);

        if (!reported.Add(key) || LoopExempt(model, rotated))
        {
            return;
        }

        var holders = rotated
            .Where(id => model.ById.ContainsKey(id))
            .Select(id => model.ById[id])
            .ToList();

        if (holders.Count == 0)
        {
            return;
        }

        var holder = holders.FirstOrDefault(record => record.Type is RecordTypes.UseCase or RecordTypes.Reaction or RecordTypes.Job or RecordTypes.Process)
            ?? holders[0];

        findings.Add(new Finding("effect-loop-invalid", $"{Label(holder.Type)} '{holder.Id}' holds an effect loop with no stated bound: {key} -> {rotated[0]}.", holder.File, holder.Line, holder.Id));
    }

    /// <summary>
    ///     Whether the loop is allowed: it passes through a domain event, and a reaction or job in the loop
    ///     states a bound, either a skip condition naming a field of its trigger event or a retry
    ///     maximum attempt count in its failure handling. Prose alone is no bound.
    /// </summary>
    /// <param name="model">The loaded project model that resolves each record in the loop.</param>
    /// <param name="rotated">The loop nodes in canonical order, starting at the smallest identifier.</param>
    /// <returns>True when the loop passes through a domain event and a reaction or job in it states a bound; otherwise false.</returns>
    private static bool LoopExempt(ProjectModel model, IReadOnlyList<string> rotated) =>
        rotated.Any(id => model.ById.TryGetValue(id, out var record) && record.Type == RecordTypes.DomainEvent)
        && rotated.Any(id => model.ById.TryGetValue(id, out var record)
            && record.Type is RecordTypes.Reaction or RecordTypes.Job
            && HasStatedBound(model, record));

    /// <summary>Whether one reaction or job states the bound that ends a loop.</summary>
    /// <param name="model">The loaded project model that resolves the trigger events of the record.</param>
    /// <param name="record">The reaction or job whose bound is read.</param>
    /// <returns>True when a reaction skip condition names a field of its trigger event, or its failure handling states a retry maximum attempt count; otherwise false.</returns>
    private static bool HasStatedBound(ProjectModel model, Record record)
    {
        if (record.Type == RecordTypes.Reaction
            && record.Field(RecordFields.SkippedWhen) is { Length: > 0 } skipped
            && NamesTriggerField(model, record, skipped))
        {
            return true;
        }

        if (record.Raw.ValueKind == JsonValueKind.Object
            && record.Raw.TryGetProperty(RecordFields.OnFailure, out var failure)
            && failure.ValueKind == JsonValueKind.Object
            && failure.TryGetProperty(RecordFields.Retry, out var retry)
            && retry.ValueKind == JsonValueKind.Object
            && PositiveCount(retry, RecordFields.MaxAttempts))
        {
            return true;
        }

        return false;
    }

    /// <summary>Whether a skip condition names a field the reaction trigger events declare.</summary>
    /// <param name="model">The loaded project model that resolves each trigger event.</param>
    /// <param name="reaction">The reaction whose skip condition is read.</param>
    /// <param name="skipped">The skip condition text.</param>
    /// <returns>True when a word of the condition is a field name of a trigger event; otherwise false.</returns>
    private static bool NamesTriggerField(ProjectModel model, Record reaction, string skipped)
    {
        var fields = new HashSet<string>(StringComparer.Ordinal);

        foreach (var trigger in ReactionEventTriggers(reaction))
        {
            if (model.ById.TryGetValue(Identifiers.BaseId(trigger), out var resolved))
            {
                fields.UnionWith(EventFieldNames(resolved));
            }
        }

        return fields.Count > 0 && WordsOf(skipped).Any(word => fields.Contains(word));
    }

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

    /// <summary>The words of one condition text.</summary>
    /// <param name="text">The condition text whose words are read.</param>
    /// <returns>Each word in order, split on characters that are no letter, digit or underscore.</returns>
    private static IEnumerable<string> WordsOf(string text)
    {
        var word = new System.Text.StringBuilder();

        foreach (var character in text)
        {
            if (char.IsLetterOrDigit(character) || character == '_')
            {
                word.Append(character);
            }
            else if (word.Length > 0)
            {
                yield return word.ToString();
                word.Clear();
            }
        }

        if (word.Length > 0)
        {
            yield return word.ToString();
        }
    }

    /// <summary>Whether one object states a positive whole-number count under one field name.</summary>
    /// <param name="element">The JSON object whose count is read.</param>
    /// <param name="name">The count field name.</param>
    /// <returns>True when the field holds a whole number of at least one; otherwise false.</returns>
    private static bool PositiveCount(JsonElement element, string name) =>
        element.TryGetProperty(name, out var count)
        && count.ValueKind == JsonValueKind.Number
        && count.TryGetInt32(out var value)
        && value >= 1;

    /// <summary>Every target one effect entry names, across its verbs: runs, sends, calls, queries and onRefusal.</summary>
    /// <param name="entry">The effect entry whose targets are read.</param>
    /// <returns>Each non-empty target across the edge verbs, in verb order.</returns>
    private static IEnumerable<string> EffectTargets(JsonElement entry)
    {
        foreach (var verb in new[] { RecordFields.Runs, RecordFields.Sends, RecordFields.Calls, RecordFields.Queries, RecordFields.OnRefusal })
        {
            if (Str(entry, verb) is { Length: > 0 } target)
            {
                yield return target;
            }
        }
    }
}
