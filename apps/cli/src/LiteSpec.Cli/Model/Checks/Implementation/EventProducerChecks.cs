using LiteSpec.Cli.Model.Code;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>
///     The event producer check: each concrete handler subscribed to a module event or an outbound
///     integration event has at least one producer in code, matched by qualified event type or,
///     unambiguously, by simple name. Inbound integration events and open-interface subscriptions
///     are produced outside this system and are exempt.
/// </summary>
/// <follows>litespec/core/outbox#decide-every-domain-event-outcome</follows>
internal static class EventProducerChecks
{
    /// <summary>Reports each subscribed module or outbound integration event that no code produces.</summary>
    /// <param name="model">The loaded project model that holds every record, each scanned event handler, and each produced event type.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var eventsByClass = EventsByClass(model);
        var producerQualified = new HashSet<string>(StringComparer.Ordinal);
        var producerSimples = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        foreach (var producer in model.Code.EventProducers)
        {
            if (producer.QualifiedEventType.Length > 0)
            {
                producerQualified.Add(producer.QualifiedEventType);
            }

            AddSimple(producerSimples, producer.EventType, producer.QualifiedEventType);
        }

        foreach (var decision in model.Code.OutboxDecisions)
        {
            if (!decision.Ignored)
            {
                AddSimple(producerSimples, decision.EventType, decision.EventType);
            }
        }

        var reported = new HashSet<string>(StringComparer.Ordinal);

        foreach (var handler in model.Code.Reactions)
        {
            if (handler.IsAbstract || IsTestFile(handler.File))
            {
                continue;
            }

            var simple = SimpleEventName(handler);
            var qualified = handler.QualifiedEventType;

            if (simple.Length == 0)
            {
                continue;
            }

            if (handler.IsInterfaceEvent || IsInterfaceEventName(simple))
            {
                continue;
            }

            var eventId = ResolvedEventId(model, eventsByClass, handler);

            if (eventId is null || !model.ById.TryGetValue(eventId, out var record))
            {
                // An unresolved subscription names no record this check can hold it to.
                continue;
            }

            if (record.Type == RecordTypes.IntegrationEvent
                && string.Equals(record.Field(RecordFields.Direction), "receive", StringComparison.Ordinal))
            {
                continue;
            }

            if (record.Type is not (RecordTypes.ModuleEvent or RecordTypes.IntegrationEvent))
            {
                continue;
            }

            var matched = (qualified.Length > 0 && producerQualified.Contains(qualified))
                || (producerSimples.TryGetValue(simple, out var produced) && produced.Count == 1);

            if (matched)
            {
                continue;
            }

            var identity = (handler.HandlerName.Length > 0 ? handler.HandlerName : handler.Class)
                + "|" + (qualified.Length > 0 ? qualified : simple);

            if (!reported.Add(identity))
            {
                continue;
            }

            findings.Add(new Finding(
                "event-producer-missing",
                $"Event handler '{handler.Class}' subscribes to '{simple}' ('{eventId}'), but no code produces that event. Raise it, translate it, stage it through the outbox, collect it, or bridge it from a host handler.",
                handler.File,
                handler.Line,
                eventId));
        }
    }

    /// <summary>The simple subscribed event type name of one handler.</summary>
    /// <param name="handler">The event handler to read.</param>
    /// <returns>The handler's event type, or the last segment of its qualified event type.</returns>
    private static string SimpleEventName(CodeReaction handler)
    {
        if (handler.EventType.Length > 0)
        {
            return handler.EventType;
        }

        var dot = handler.QualifiedEventType.LastIndexOf('.');

        return dot >= 0 ? handler.QualifiedEventType[(dot + 1)..] : handler.QualifiedEventType;
    }

    /// <summary>Whether a simple event name is an open interface event name.</summary>
    /// <param name="simple">The simple event type name.</param>
    /// <returns>True when the name opens with <c>I</c> before a capital letter and closes with <c>Event</c>.</returns>
    private static bool IsInterfaceEventName(string simple) =>
        simple.Length > 2
        && simple[0] == 'I'
        && char.IsUpper(simple[1])
        && simple.EndsWith("Event", StringComparison.Ordinal);

    /// <summary>Whether a file sits in a test project.</summary>
    /// <param name="file">The handler file path.</param>
    /// <returns>True when a path segment names a test project or folder.</returns>
    private static bool IsTestFile(string file) =>
        file.Contains(".Tests", StringComparison.OrdinalIgnoreCase)
        || file.Contains("/Tests/", StringComparison.OrdinalIgnoreCase)
        || file.Contains("\\Tests\\", StringComparison.OrdinalIgnoreCase);

    /// <summary>Counts one produced simple event type name, once per distinct qualified type.</summary>
    /// <param name="simples">The produced simple names and their distinct qualified counts.</param>
    /// <param name="simple">The produced simple event type name.</param>
    /// <param name="qualified">The produced qualified event type name, or the simple name when it has none.</param>
    private static void AddSimple(Dictionary<string, HashSet<string>> simples, string simple, string qualified)
    {
        if (simple.Length == 0)
        {
            return;
        }

        if (!simples.TryGetValue(simple, out var held))
        {
            held = new HashSet<string>(StringComparer.Ordinal);
            simples[simple] = held;
        }

        held.Add(qualified.Length > 0 ? qualified : simple);
    }

    /// <summary>
    ///     The event record one handler subscribes to: the record its event class carries, else the
    ///     one trigger of its reaction when it names exactly one. Null when neither resolves, so an
    ///     unresolved subscription reports nothing.
    /// </summary>
    /// <param name="model">The loaded project model that holds every record and each scanned event class.</param>
    /// <param name="eventsByClass">The event record identifier of each unambiguous event class, by simple class name.</param>
    /// <param name="handler">The event handler to resolve.</param>
    /// <returns>The subscribed event record identifier, or null when it cannot be reliably identified.</returns>
    private static string? ResolvedEventId(
        ProjectModel model,
        Dictionary<string, string> eventsByClass,
        CodeReaction handler)
    {
        var simple = SimpleEventName(handler);

        if (simple.Length > 0 && eventsByClass.TryGetValue(simple, out var byClass))
        {
            return byClass;
        }

        if (handler.RecordId is null || !model.ById.TryGetValue(handler.RecordId, out var reaction))
        {
            return null;
        }

        var triggers = ReactionEventTriggers(reaction)
            .Select(Identifiers.BaseId)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return triggers.Count == 1 ? triggers[0] : null;
    }

    /// <summary>The event record each marked event class carries: domain events from the event rows, module and integration events from their technical marks.</summary>
    /// <param name="model">The loaded project model that holds each scanned event class and marked element.</param>
    /// <returns>The event record identifier of each marked event class, by simple class name.</returns>
    private static Dictionary<string, string> EventsByClass(ProjectModel model)
    {
        var eventsByClass = new Dictionary<string, string>(StringComparer.Ordinal);
        var ambiguous = new HashSet<string>(StringComparer.Ordinal);

        foreach (var domainEvent in model.Code.Events)
        {
            if (domainEvent.EventId is not null)
            {
                Add(eventsByClass, ambiguous, domainEvent.Class, domainEvent.EventId);
            }
        }

        foreach (var element in model.Code.Elements)
        {
            if (element.Member is not null || element.Kind != CodeKind.Technical)
            {
                continue;
            }

            foreach (var mark in element.Marks)
            {
                if (mark.Verb != MarkVerb.Follows
                    && (mark.RecordId.StartsWith("module-event/", StringComparison.Ordinal)
                        || mark.RecordId.StartsWith("integration-event/", StringComparison.Ordinal)
                        || mark.RecordId.StartsWith("domain-event/", StringComparison.Ordinal)))
                {
                    Add(eventsByClass, ambiguous, element.Class, mark.RecordId);
                }
            }
        }

        return eventsByClass;
    }

    /// <summary>Adds the event record of one event class, leaving out a simple name two records claim.</summary>
    /// <param name="eventsByClass">The event record identifier of each unambiguous event class, by simple class name.</param>
    /// <param name="ambiguous">The simple names two records claim, which no handler resolves through.</param>
    /// <param name="name">The simple class name.</param>
    /// <param name="id">The event record identifier the class carries.</param>
    private static void Add(Dictionary<string, string> eventsByClass, HashSet<string> ambiguous, string name, string id)
    {
        if (ambiguous.Contains(name))
        {
            return;
        }

        if (eventsByClass.TryGetValue(name, out var held))
        {
            if (!string.Equals(held, id, StringComparison.Ordinal))
            {
                eventsByClass.Remove(name);
                ambiguous.Add(name);
            }

            return;
        }

        eventsByClass[name] = id;
    }
}
