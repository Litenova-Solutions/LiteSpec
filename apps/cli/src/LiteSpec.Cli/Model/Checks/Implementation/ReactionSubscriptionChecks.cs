using LiteSpec.Cli.Model.Code;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>The reaction subscription checks: each marked handler subscribes to a declared trigger, and each declared trigger has a marked handler.</summary>
/// <follows>litespec/packs/dotnet/application#subscribe-each-reaction-handler-to-its-declared-triggers</follows>
internal static class ReactionSubscriptionChecks
{
    /// <summary>Runs reaction-subscription-drift and reaction-trigger-unhandled.</summary>
    /// <param name="model">The loaded project model that holds every reaction record and each scanned event handler.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var (eventsByClass, eventsByQualified) = EventsByClass(model);
        var handlersByReaction = model.Code.Reactions
            .Where(handler => handler.RecordId is not null)
            .GroupBy(handler => handler.RecordId!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);

        foreach (var reaction in model.Records)
        {
            if (reaction.Type != RecordTypes.Reaction)
            {
                continue;
            }

            // A reaction with no marked handler yields nothing: that case is reaction-unimplemented.
            if (!handlersByReaction.TryGetValue(reaction.Id, out var handlers) || handlers.Count == 0)
            {
                continue;
            }

            var triggers = ReactionEventTriggers(reaction)
                .Select(Identifiers.BaseId)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();
            var handled = new HashSet<string>(StringComparer.Ordinal);
            var unresolved = false;
            var reportedUnknown = new HashSet<string>(StringComparer.Ordinal);

            foreach (var handler in handlers)
            {
                var displayName = handler.EventType.Length > 0
                    ? handler.EventType
                    : SimpleOf(handler.QualifiedEventType);
                var subscribed = ResolveEventId(
                    handler, displayName, eventsByClass, eventsByQualified, triggers, model);

                if (subscribed is null)
                {
                    // A handler subscribed to something no declared event class resolves may
                    // answer a declared trigger, so no absence is claimed below; the
                    // unresolved subscription is reported instead of skipped. A
                    // handler with no event type subscribes to nothing at all.
                    if (displayName.Length > 0)
                    {
                        unresolved = true;

                        if (!handler.IsAbstract
                            && !IsInterfaceEventName(SimpleOf(displayName))
                            && reportedUnknown.Add(handler.Class + "|" + handler.File + "|" + handler.Line + "|" + displayName))
                        {
                            findings.Add(new Finding(
                                "event-resolution-unknown",
                                $"Event handler '{handler.Class}' marked with reaction '{reaction.Id}' subscribes to '{displayName}', which resolves to no declared domain, module, or integration event.",
                                handler.File,
                                handler.Line,
                                reaction.Id));
                        }
                    }

                    continue;
                }

                handled.Add(subscribed);

                if (!triggers.Contains(subscribed, StringComparer.Ordinal))
                {
                    findings.Add(new Finding(
                        "reaction-subscription-drift",
                        $"Event handler '{handler.Class}' marked with reaction '{reaction.Id}' subscribes to '{subscribed}', which the reaction does not name in `triggeredBy`.",
                        handler.File,
                        handler.Line,
                        reaction.Id));
                }
            }

            if (unresolved)
            {
                continue;
            }

            foreach (var trigger in triggers)
            {
                if (handled.Contains(trigger))
                {
                    continue;
                }

                if (!model.ById.TryGetValue(trigger, out _))
                {
                    continue;
                }

                findings.Add(new Finding(
                    "reaction-trigger-unhandled",
                    $"Reaction '{reaction.Id}' names trigger '{trigger}' with no marked handler subscribed to it.",
                    reaction.File,
                    reaction.Line,
                    SubjectOf(reaction)));
            }
        }
    }

    /// <summary>
    ///     The event record one handler subscribes to: the record its qualified event type names,
    ///     else the record of the declared event class with its simple name when one record claims
    ///     that name, else the one trigger of its reaction when the reaction names exactly one
    ///     declared trigger. Null when none resolves, so the caller reports
    ///     <c>event-resolution-unknown</c> for the subscription.
    /// </summary>
    /// <param name="handler">The event handler to resolve.</param>
    /// <param name="displayName">The subscribed event type as written, or its simple name.</param>
    /// <param name="eventsByClass">The event record identifier of each unambiguous event class, by simple class name.</param>
    /// <param name="eventsByQualified">The event record identifier of each unambiguous event class, by qualified class name.</param>
    /// <param name="triggers">The event record identifiers the handler's reaction names in <c>triggeredBy</c>.</param>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <returns>The subscribed event record identifier, or null when it cannot be reliably identified.</returns>
    private static string? ResolveEventId(
        CodeReaction handler,
        string displayName,
        Dictionary<string, string> eventsByClass,
        Dictionary<string, string> eventsByQualified,
        List<string> triggers,
        ProjectModel model)
    {
        if (handler.QualifiedEventType.Length > 0
            && eventsByQualified.TryGetValue(handler.QualifiedEventType, out var byQualified))
        {
            return byQualified;
        }

        if (handler.EventType.Length > 0
            && eventsByQualified.TryGetValue(handler.EventType, out var byEventQualified))
        {
            return byEventQualified;
        }

        if (eventsByClass.TryGetValue(SimpleOf(displayName), out var byClass))
        {
            return byClass;
        }

        return triggers.Count == 1 && model.ById.TryGetValue(triggers[0], out _)
            ? triggers[0]
            : null;
    }

    /// <summary>The event record each marked event class carries, by simple and by qualified class name: domain events from the event rows and their elements, module and integration events from their contract or technical elements.</summary>
    /// <param name="model">The loaded project model that holds each scanned event class and marked element.</param>
    /// <returns>The event record identifiers of each marked event class, by simple name and by qualified name.</returns>
    private static (Dictionary<string, string> ByClass, Dictionary<string, string> ByQualified) EventsByClass(ProjectModel model)
    {
        var eventsByClass = new Dictionary<string, string>(StringComparer.Ordinal);
        var ambiguousClass = new HashSet<string>(StringComparer.Ordinal);
        var eventsByQualified = new Dictionary<string, string>(StringComparer.Ordinal);
        var ambiguousQualified = new HashSet<string>(StringComparer.Ordinal);

        foreach (var domainEvent in model.Code.Events)
        {
            if (domainEvent.EventId is not null)
            {
                Add(eventsByClass, ambiguousClass, domainEvent.Class, domainEvent.EventId);
            }
        }

        foreach (var element in model.Code.Elements)
        {
            if (element.Member is not null
                || element.Kind is not (CodeKind.Technical or CodeKind.ContractEvent or CodeKind.DomainEvent))
            {
                continue;
            }

            foreach (var mark in element.Marks)
            {
                if (mark.Verb != MarkVerb.Follows
                    && (mark.RecordId.StartsWith("domain-event/", StringComparison.Ordinal)
                        || mark.RecordId.StartsWith("module-event/", StringComparison.Ordinal)
                        || mark.RecordId.StartsWith("integration-event/", StringComparison.Ordinal)))
                {
                    Add(eventsByClass, ambiguousClass, element.Class, mark.RecordId);

                    if (element.QualifiedName is { Length: > 0 } qualified)
                    {
                        Add(eventsByQualified, ambiguousQualified, qualified, mark.RecordId);
                    }
                }
            }
        }

        return (eventsByClass, eventsByQualified);
    }

    /// <summary>The simple name at the end of a qualified name.</summary>
    /// <param name="qualified">The qualified name.</param>
    /// <returns>The text after the last dot, or the whole name.</returns>
    private static string SimpleOf(string qualified)
    {
        var dot = qualified.LastIndexOf('.');

        return dot >= 0 ? qualified.Substring(dot + 1) : qualified;
    }

    /// <summary>Whether a simple event name is an open interface event name.</summary>
    /// <param name="simple">The simple event type name.</param>
    /// <returns>True when the name opens with <c>I</c> before a capital letter and closes with <c>Event</c>.</returns>
    private static bool IsInterfaceEventName(string simple) =>
        simple.Length > 2
        && simple[0] == 'I'
        && char.IsUpper(simple[1])
        && simple.EndsWith("Event", StringComparison.Ordinal);

    /// <summary>Adds the event record of one event class, leaving out a name two records claim.</summary>
    /// <param name="eventsByName">The event record identifier of each unambiguous event class, by class name.</param>
    /// <param name="ambiguous">The names two records claim, which no handler resolves through.</param>
    /// <param name="name">The class name, simple or qualified.</param>
    /// <param name="id">The event record identifier the class carries.</param>
    private static void Add(Dictionary<string, string> eventsByName, HashSet<string> ambiguous, string name, string id)
    {
        if (ambiguous.Contains(name))
        {
            return;
        }

        if (eventsByName.TryGetValue(name, out var held))
        {
            if (!string.Equals(held, id, StringComparison.Ordinal))
            {
                eventsByName.Remove(name);
                ambiguous.Add(name);
            }

            return;
        }

        eventsByName[name] = id;
    }
}
