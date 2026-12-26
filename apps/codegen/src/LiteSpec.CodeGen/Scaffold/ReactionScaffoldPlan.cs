using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Scaffold;

/// <summary>
///     The production files <c>litespec scaffold reaction/&lt;id&gt;</c> writes for one reaction: the
///     plan the command renders in memory from the built model before it touches the disk.
/// </summary>
/// <follows>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</follows>
static class ReactionScaffoldPlan
{
    /// <summary>The command a reaction runs for its fact, with the names the handler writes.</summary>
    /// <param name="UseCaseId">The use case identifier the reaction effect names.</param>
    /// <param name="Namespace">The Application Inputs namespace holding the message.</param>
    /// <param name="Message">The command message type name.</param>
    /// <param name="Inputs">The command inputs in record order.</param>
    public sealed record ReactionCommand(string UseCaseId, string Namespace, string Message, IReadOnlyList<ScaffoldPlan.ScaffoldInput> Inputs);

    /// <summary>The resolved reaction scaffold: every name, event fact and file the renderer needs.</summary>
    /// <param name="ReactionId">The reaction identifier.</param>
    /// <param name="Title">The reaction title.</param>
    /// <param name="Module">The record module name.</param>
    /// <param name="ModuleProject">The absolute module project folder the files go under.</param>
    /// <param name="NamespaceBase">The namespace root from the module project folder name.</param>
    /// <param name="ClassName">The handler class name, such as SchedulePayoutOnLoanBorrowedEventHandler.</param>
    /// <param name="FactFolder">The On fact folder under Application Reactions, such as OnLoanBorrowed.</param>
    /// <param name="EventId">The trigger event identifier.</param>
    /// <param name="EventType">The trigger event type name.</param>
    /// <param name="EventNamespace">The namespace holding the trigger event type.</param>
    /// <param name="EventFields">The trigger field names in record order.</param>
    /// <param name="Command">The command the reaction runs, or null when its record names no runs effect.</param>
    /// <param name="Files">The rendered files in write order.</param>
    public sealed record ScaffoldedReaction(
        string ReactionId,
        string Title,
        string Module,
        string ModuleProject,
        string NamespaceBase,
        string ClassName,
        string FactFolder,
        string EventId,
        string EventType,
        string EventNamespace,
        IReadOnlyList<string> EventFields,
        ReactionCommand? Command,
        IReadOnlyList<ScaffoldPlan.ScaffoldFile> Files);

    /// <summary>Builds the scaffold plan for one reaction id, without touching the disk.</summary>
    /// <param name="model">The built project model the files render from.</param>
    /// <param name="rawId">The reaction id, with or without the reaction prefix.</param>
    /// <param name="plan">The resolved plan, or null when the id cannot scaffold.</param>
    /// <param name="error">Why the id cannot scaffold, or null when it can.</param>
    /// <returns>True when the plan built; otherwise false.</returns>
    public static bool TryBuild(ProjectModel model, string rawId, out ScaffoldedReaction? plan, out string? error)
    {
        plan = null;
        error = null;

        var id = rawId.Contains('/', StringComparison.Ordinal) ? rawId : $"reaction/{rawId}";

        if (!model.ById.TryGetValue(id, out var record) || record.Derived)
        {
            error = $"Reaction '{id}' not found.";
            return false;
        }

        if (record.Type != RecordTypes.Reaction)
        {
            error = $"Record '{id}' is a {record.Type}, not a reaction.";
            return false;
        }

        if (!Identifiers.TrySplit(id, out _, out var module, out var name)
            || module is null
            || name.Length == 0)
        {
            error = $"Reaction id '{id}' names no module and reaction.";
            return false;
        }

        var project = ScaffoldPlan.ModuleProjectOf(model, module);

        if (project is null)
        {
            error = $"No module project for module '{module}': declare it in stackConfig.dotnet.modules.";
            return false;
        }

        if (!ReadTrigger(model, record, id, out var eventId, out var eventType, out var eventNamespace, out var eventFields, out var factStem, out error))
        {
            return false;
        }

        ReactionCommand? command = null;

        if (RunsOf(record) is { } runs)
        {
            if (!ResolveCommand(model, runs, out command, out error))
            {
                error = $"Reaction '{id}' runs '{runs}', which {error}";
                return false;
            }
        }

        var factFolder = "On" + Naming.Pascal(factStem);
        var action = Naming.Pascal(name);
        var stem = action.EndsWith(factFolder, StringComparison.OrdinalIgnoreCase) ? action : action + factFolder;
        var files = new List<ScaffoldPlan.ScaffoldFile>();
        var resolved = new ScaffoldedReaction(
            id,
            record.Title,
            module,
            project,
            Path.GetFileName(project.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
            stem + "EventHandler",
            factFolder,
            eventId,
            eventType,
            eventNamespace,
            eventFields,
            command,
            files);

        files.AddRange(ReactionScaffoldRender.Render(resolved, model.Config.Root));

        plan = resolved;

        return true;
    }

    /// <summary>Reads the trigger event with the type name, namespace and fact stem the handler writes.</summary>
    /// <param name="model">The built project model holding the trigger records.</param>
    /// <param name="record">The reaction record.</param>
    /// <param name="id">The reaction identifier, for error messages.</param>
    /// <param name="eventId">The trigger identifier.</param>
    /// <param name="eventType">The trigger event type name.</param>
    /// <param name="eventNamespace">The namespace holding the trigger event type.</param>
    /// <param name="eventFields">The trigger field names in record order.</param>
    /// <param name="factStem">The fact stem in kebab case, such as loan-borrowed.</param>
    /// <param name="error">Why the trigger cannot scaffold, or null when it can.</param>
    /// <returns>True when the trigger resolved; otherwise false.</returns>
    private static bool ReadTrigger(
        ProjectModel model,
        Record record,
        string id,
        out string eventId,
        out string eventType,
        out string eventNamespace,
        out IReadOnlyList<string> eventFields,
        out string factStem,
        out string? error)
    {
        eventId = "";
        eventType = "";
        eventNamespace = "";
        eventFields = [];
        factStem = "";
        error = null;

        var triggeredBy = record.Ids(RecordFields.TriggeredBy).FirstOrDefault(value => value.Length > 0);

        if (triggeredBy is not { Length: > 0 })
        {
            error = $"Reaction '{id}' states no trigger in 'triggeredBy'.";
            return false;
        }

        var bare = Naming.StripFragment(triggeredBy);

        if (!Identifiers.TrySplit(bare, out var kind, out var home, out var eventName)
            || home is null
            || eventName.Length == 0
            || kind is not ("module-event" or "domain-event" or "integration-event"))
        {
            error = $"Reaction '{id}' is triggered by '{triggeredBy}', which names no module, domain or integration event.";
            return false;
        }

        if (!model.ById.TryGetValue(bare, out var trigger) || trigger.Derived || trigger.Type != kind)
        {
            error = $"Reaction '{id}' is triggered by '{triggeredBy}', which names no {kind} record.";
            return false;
        }

        var project = ScaffoldPlan.ModuleProjectOf(model, home);

        if (project is null)
        {
            error = $"No module project for module '{home}': declare it in stackConfig.dotnet.modules.";
            return false;
        }

        var baseName = Path.GetFileName(project.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        factStem = eventName.StartsWith(home + "-", StringComparison.OrdinalIgnoreCase) ? eventName : home + "-" + eventName;

        if (kind == "module-event")
        {
            var translates = trigger.Field(RecordFields.Translates);

            if (translates is not { Length: > 0 }
                || !Identifiers.TrySplit(Naming.StripFragment(translates), out var translatedKind, out var domainAggregate, out _)
                || domainAggregate is null
                || translatedKind != RecordTypes.DomainEvent
                || !model.ById.TryGetValue(Naming.StripFragment(translates), out var translated)
                || translated.Derived
                || translated.Type != RecordTypes.DomainEvent)
            {
                error = $"Reaction '{id}' trigger '{triggeredBy}' translates no domain event.";
                return false;
            }

            eventType = Naming.Pascal(domainAggregate) + Naming.Pascal(eventName) + "ModuleEvent";
            eventNamespace = $"{baseName}.Contracts.{Naming.PluralPascal(domainAggregate)}.On{Naming.Pascal(eventName)}";
            eventFields = trigger.Strings(RecordFields.Fields).ToList();
        }
        else if (kind == "domain-event")
        {
            eventType = Naming.Pascal(home) + Naming.Pascal(eventName) + "DomainEvent";
            eventNamespace = $"{baseName}.Domain.{Naming.PluralPascal(home)}.Events";
            eventFields = trigger.Objects(RecordFields.Fields)
                .Select(entry => TextOf(entry, RecordFields.Name))
                .Where(fieldName => fieldName is { Length: > 0 })
                .Select(fieldName => fieldName!)
                .ToList();
        }
        else
        {
            eventType = Naming.Pascal(home) + Naming.Pascal(eventName) + "IntegrationEvent";
            eventNamespace = $"{baseName}.Contracts.{Naming.PluralPascal(home)}.Events";
            var objectFields = trigger.Objects(RecordFields.Fields)
                .Select(entry => TextOf(entry, RecordFields.Name))
                .Where(fieldName => fieldName is { Length: > 0 })
                .Select(fieldName => fieldName!)
                .ToList();
            eventFields = objectFields.Count > 0 ? objectFields : trigger.Strings(RecordFields.Fields).ToList();
        }

        eventId = bare;

        return true;
    }

    /// <summary>The command use case the reaction runs through its first runs effect, or null when it names none.</summary>
    /// <param name="record">The reaction record.</param>
    /// <returns>The use case identifier, or null.</returns>
    private static string? RunsOf(Record record)
    {
        foreach (var entry in record.Objects(RecordFields.Effects))
        {
            if (TextOf(entry, RecordFields.Runs) is { Length: > 0 } runs)
            {
                return Naming.StripFragment(runs);
            }
        }

        return null;
    }

    /// <summary>Resolves the command a reaction runs, with the names the handler writes.</summary>
    /// <param name="model">The built project model holding the use case record.</param>
    /// <param name="runs">The command use case id.</param>
    /// <param name="command">The resolved command, or null when the id names no command use case.</param>
    /// <param name="error">The reason after the use case id, or null when the id resolved.</param>
    /// <returns>True when the id resolved; otherwise false.</returns>
    private static bool ResolveCommand(ProjectModel model, string runs, out ReactionCommand? command, out string? error)
    {
        command = null;
        error = null;

        if (!Identifiers.TrySplit(runs, out var kind, out var module, out var useCaseName)
            || module is null
            || useCaseName.Length == 0
            || kind != RecordTypes.UseCase)
        {
            error = "is not a use case.";
            return false;
        }

        if (!model.ById.TryGetValue(runs, out var record) || record.Derived || record.Type != RecordTypes.UseCase)
        {
            error = "names no use case record.";
            return false;
        }

        if (record.Field(RecordFields.Kind) != "command")
        {
            error = $"is a {record.Field(RecordFields.Kind) ?? "typeless"} use case, not a command.";
            return false;
        }

        var project = ScaffoldPlan.ModuleProjectOf(model, module);

        if (project is null)
        {
            error = $"names no module project for module '{module}'.";
            return false;
        }

        var baseName = Path.GetFileName(project.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        string? aggregateName = null;

        if (UseCaseQueries.AggregateOf(model, record) is { } aggregate
            && Identifiers.TrySplit(aggregate.Id, out _, out _, out var holder)
            && holder.Length > 0)
        {
            aggregateName = holder;
        }

        var stem = ScaffoldNaming.Stem(useCaseName);
        var segment = aggregateName is null ? "Module" : Naming.PluralPascal(aggregateName);
        var space = $"{baseName}.Application.UseCases.{segment}.{stem}.Inputs";

        command = new ReactionCommand(runs, space, stem + "Command", ScaffoldPlan.ReadInputs(record));

        return true;
    }

    /// <summary>Reads one string member of a JSON object, or null when it is missing or not a string.</summary>
    /// <param name="entry">The object to read.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The string value, or null.</returns>
    private static string? TextOf(JsonElement entry, string name) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
