using System.Text.Json;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Model.Checks;

/// <summary>Reads the values the checks judge out of records: string fields, id links, exception and effect entries, reaction triggers, aggregate transitions and data, and the screens and claims they reach.</summary>
/// <follows>litespec/core/model#mark-every-check-with-its-level</follows>
internal static class RecordEntries
{
    /// <summary>The declared data scope of an aggregate, defaulting to <c>tenant</c>.</summary>
    /// <param name="aggregate">The aggregate record to inspect.</param>
    /// <returns>The declared data scope, or <c>tenant</c> when omitted.</returns>
    internal static string DataScopeOf(Record aggregate) =>
        aggregate.Field(RecordFields.DataScope) is { Length: > 0 } scope ? scope : "tenant";

    /// <summary>The strongest evidence kind on a problem record: observed, reported, assumed, or none.</summary>
    /// <param name="record">The problem record to inspect.</param>
    /// <returns>The strongest evidence kind, or <c>none</c>.</returns>
    internal static string EvidenceStrengthOf(Record record)
    {
        var kinds = new HashSet<string>(StringComparer.Ordinal);

        if (record.Raw.ValueKind == JsonValueKind.Object
            && record.Raw.TryGetProperty(RecordFields.Evidence, out var evidence)
            && evidence.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in evidence.EnumerateArray())
            {
                if (Str(entry, RecordFields.Kind) is { } kind)
                {
                    kinds.Add(kind);
                }
            }
        }

        if (kinds.Contains("observed"))
        {
            return "observed";
        }

        if (kinds.Contains("reported"))
        {
            return "reported";
        }

        return kinds.Contains("assumed") ? "assumed" : "none";
    }

    /// <summary>The string value of one property on a JSON object, read without throwing on shape drift.</summary>
    /// <param name="element">The JSON value expected to hold the property.</param>
    /// <param name="name">The property name whose string value is wanted.</param>
    /// <returns>The property string, or null when the value is no object, the property is absent, or it holds no string.</returns>
    internal static string? Str(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>The record's exception entries: its single exception object or the objects in its exception array.</summary>
    /// <param name="record">The record whose exception field is read.</param>
    /// <returns>The exception objects, or an empty list when the record holds no exception field.</returns>
    internal static IReadOnlyList<JsonElement> ExceptEntries(Record record)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Except, out var except))
        {
            return [];
        }

        if (except.ValueKind == JsonValueKind.Object)
        {
            return [except];
        }

        return except.ValueKind == JsonValueKind.Array
            ? except.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object).ToList()
            : [];
    }

    /// <summary>The record's effect entries: objects in its effects array. A reaction or job entry without timing reads as async.</summary>
    /// <param name="record">The record whose effects array is read.</param>
    /// <returns>The effect objects in array order, or an empty list when the record holds no effects array.</returns>
    internal static IReadOnlyList<JsonElement> EffectEntries(Record record)
    {
        if (record.Raw.ValueKind == JsonValueKind.Object
            && record.Raw.TryGetProperty(RecordFields.Effects, out var effects)
            && effects.ValueKind == JsonValueKind.Array)
        {
            return effects.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object).ToList();
        }

        return [];
    }

    /// <summary>The aggregate's transitions; entries without both states are left to the shape check.</summary>
    /// <param name="aggregate">The aggregate record whose transitions array is read.</param>
    /// <returns>The transitions with both states named, or an empty list when the aggregate holds no transitions array.</returns>
    internal static IReadOnlyList<AggregateTransition> TransitionsOf(Record aggregate)
    {
        if (aggregate.Raw.ValueKind != JsonValueKind.Object
            || !aggregate.Raw.TryGetProperty(RecordFields.Transitions, out var value)
            || value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var found = new List<AggregateTransition>();

        foreach (var entry in value.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.Object
                && entry.TryGetProperty(RecordFields.From, out var from)
                && from.ValueKind == JsonValueKind.String
                && from.GetString() is { Length: > 0 } leave
                && entry.TryGetProperty(RecordFields.To, out var to)
                && to.ValueKind == JsonValueKind.String
                && to.GetString() is { Length: > 0 } enter)
            {
                found.Add(new AggregateTransition(
                    leave,
                    enter,
                    entry.TryGetProperty(RecordFields.MovedBy, out var movedBy) && movedBy.ValueKind == JsonValueKind.String ? movedBy.GetString() : null));
            }
        }

        return found;
    }

    /// <summary>The aggregate's data fields; entries without a name and classification are left to the shape check.</summary>
    /// <param name="aggregate">The aggregate record whose data array is read.</param>
    /// <returns>The data fields with a name and a classification, or an empty list when the aggregate holds no data array.</returns>
    internal static IReadOnlyList<AggregateField> DataOf(Record aggregate)
    {
        if (aggregate.Raw.ValueKind != JsonValueKind.Object
            || !aggregate.Raw.TryGetProperty(RecordFields.Data, out var value)
            || value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var found = new List<AggregateField>();

        foreach (var entry in value.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.Object
                && entry.TryGetProperty(RecordFields.Name, out var name)
                && name.ValueKind == JsonValueKind.String
                && name.GetString() is { Length: > 0 } field
                && entry.TryGetProperty(RecordFields.Classification, out var classification)
                && classification.ValueKind == JsonValueKind.String
                && classification.GetString() is { Length: > 0 } level)
            {
                found.Add(new AggregateField(field, level));
            }
        }

        return found;
    }

    /// <summary>The screen's absolute file: screens keep the path relative to the consumer root.</summary>
    /// <param name="model">The loaded project model that supplies the consumer root.</param>
    /// <param name="file">The screen path, rooted or relative to the consumer root with forward slashes.</param>
    /// <returns>The absolute screen file path.</returns>
    internal static string ScreenFile(ProjectModel model, string file) =>
        Path.IsPathRooted(file)
            ? file
            : Path.GetFullPath(Path.Combine(model.Config.Root, file.Replace('/', Path.DirectorySeparatorChar)));

    /// <summary>Whether the claim confirms through the test body: a scenario or a rule.</summary>
    /// <param name="claim">The claimed record identifier under test.</param>
    /// <returns>True when the claim names a scenario or a rule; otherwise false.</returns>
    internal static bool IsBehaviorClaim(string claim) =>
        claim.StartsWith("scenario/", StringComparison.Ordinal)
        || claim.StartsWith("rule/", StringComparison.Ordinal);


    /// <summary>The screen records of the model.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <returns>Each screen record in model order.</returns>
    internal static IReadOnlyList<Record> ScreenRecords(ProjectModel model) =>
        model.RecordsOfType(RecordTypes.Screen);

    /// <summary>The reaction event triggers: the events its triggeredBy names, one id or a list.</summary>
    /// <param name="record">The reaction record whose triggeredBy field is read.</param>
    /// <returns>The triggering event identifiers the reaction names.</returns>
    internal static List<string> ReactionEventTriggers(Record record) =>
        record.Ids(RecordFields.TriggeredBy).Where(id => id.Length > 0).ToList();

    /// <summary>The consumers of each domain event: the reactions naming it in triggeredBy, the module and integration events naming it in translates, and the read models taking a value from it in a field.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <returns>The consuming record identifiers of each consumed domain event, in sorted order, by event identifier.</returns>
    internal static IReadOnlyDictionary<string, IReadOnlyList<string>> DomainEventConsumers(ProjectModel model)
    {
        var consumers = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        foreach (var reaction in model.Records.Where(record => record.Type == RecordTypes.Reaction))
        {
            foreach (var trigger in ReactionEventTriggers(reaction))
            {
                AddConsumer(consumers, Identifiers.BaseId(trigger), reaction.Id);
            }
        }

        foreach (var published in model.Records.Where(record =>
            record.Type is RecordTypes.ModuleEvent or RecordTypes.IntegrationEvent))
        {
            if (published.Field(RecordFields.Translates) is { Length: > 0 } translates)
            {
                AddConsumer(consumers, translates, published.Id);
            }
        }

        foreach (var readModel in model.Records.Where(record => record.Type == RecordTypes.ReadModel))
        {
            ReadModelDomainEventNames(readModel, consumers);
        }

        return consumers.ToDictionary(
            entry => entry.Key,
            entry => (IReadOnlyList<string>)entry.Value.OrderBy(id => id, StringComparer.Ordinal).ToList(),
            StringComparer.Ordinal);
    }

    /// <summary>Adds a consuming record to one domain event.</summary>
    /// <param name="consumers">The consuming record identifiers by event identifier.</param>
    /// <param name="eventId">The consumed domain event identifier.</param>
    /// <param name="consumerId">The consuming record identifier.</param>
    private static void AddConsumer(Dictionary<string, HashSet<string>> consumers, string eventId, string consumerId)
    {
        if (!consumers.TryGetValue(eventId, out var held))
        {
            held = new HashSet<string>(StringComparer.Ordinal);
            consumers[eventId] = held;
        }

        held.Add(consumerId);
    }

    /// <summary>Adds a read model as a consumer of each domain event its fields, erasure, and removal entries name.</summary>
    /// <param name="readModel">The read model record whose event references are read.</param>
    /// <param name="consumers">The consuming record identifiers by event identifier.</param>
    private static void ReadModelDomainEventNames(Record readModel, Dictionary<string, HashSet<string>> consumers)
    {
        if (readModel.Raw.ValueKind != JsonValueKind.Object
            || !readModel.Raw.TryGetProperty(RecordFields.Fields, out var fields)
            || fields.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var field in fields.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object))
        {
            AddDomainEventName(consumers, Identifiers.BaseId(Str(field, RecordFields.From) ?? ""), readModel.Id);
            AddDomainEventName(consumers, Str(field, RecordFields.ErasedBy) ?? "", readModel.Id);
        }

        if (readModel.Raw.TryGetProperty(RecordFields.RemovedBy, out var removed)
            && removed.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in removed.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.String)
                {
                    AddDomainEventName(consumers, entry.GetString() ?? "", readModel.Id);
                }
            }
        }
    }

    /// <summary>Adds a read model as a consumer when the identifier names a domain event.</summary>
    /// <param name="consumers">The consuming record identifiers by event identifier.</param>
    /// <param name="id">The event identifier, without a fragment, that the reference names.</param>
    /// <param name="readModelId">The consuming read model identifier.</param>
    private static void AddDomainEventName(Dictionary<string, HashSet<string>> consumers, string id, string readModelId)
    {
        if (id.StartsWith(RecordTypes.DomainEvent + "/", StringComparison.Ordinal))
        {
            AddConsumer(consumers, id, readModelId);
        }
    }

    /// <summary>One field holding one id or an array of ids, read from any element.</summary>
    /// <param name="element">The JSON object that holds the field.</param>
    /// <param name="name">The field name whose identifiers are read.</param>
    /// <returns>The single identifier or the array identifiers, or an empty list when the field is absent or misshaped.</returns>
    internal static IReadOnlyList<string> LinkStrings(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value))
        {
            return [];
        }

        if (value.ValueKind == JsonValueKind.String && value.GetString() is { } single)
        {
            return [single];
        }

        if (value.ValueKind == JsonValueKind.Array)
        {
            return
            [
                .. value.EnumerateArray()
                          .Where(entry => entry.ValueKind == JsonValueKind.String)
                          .Select(entry => entry.GetString()!),
            ];
        }

        return [];
    }
}
