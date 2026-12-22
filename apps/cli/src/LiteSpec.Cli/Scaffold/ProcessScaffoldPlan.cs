using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Scaffold;

/// <summary>
///     The files <c>litespec scaffold</c> writes for one process: the plan the command
///     renders in memory from the built model before it touches the disk.
/// </summary>
/// <follows>litespec/packs/dotnet/architecture#place-each-process-orchestrator-in-application-processes</follows>
static class ProcessScaffoldPlan
{
    /// <summary>One participant command the orchestrator sends, with the names the skeleton writes.</summary>
    /// <param name="UseCaseId">The use case identifier the process step names.</param>
    /// <param name="Namespace">The Contracts namespace holding the message.</param>
    /// <param name="Message">The message type name.</param>
    /// <param name="Inputs">The record inputs in record order.</param>
    public sealed record ProcessCommand(string UseCaseId, string Namespace, string Message, IReadOnlyList<ScaffoldPlan.ScaffoldInput> Inputs);

    /// <summary>One ordered step of the process, with the steps it waits for.</summary>
    /// <param name="Id">The step key as written.</param>
    /// <param name="Runs">The command use case the step runs.</param>
    /// <param name="After">The keys of the steps this step waits for, in record order.</param>
    public sealed record ProcessStep(string Id, string Runs, IReadOnlyList<string> After);

    /// <summary>The resolved process scaffold: every name, record value and file the renderer needs.</summary>
    /// <param name="ProcessId">The process identifier.</param>
    /// <param name="Title">The process title.</param>
    /// <param name="Module">The record module name.</param>
    /// <param name="Stem">The process stem in PascalCase.</param>
    /// <param name="ModuleProject">The absolute module project folder the files go under.</param>
    /// <param name="NamespaceBase">The namespace root from the module project folder name.</param>
    /// <param name="TriggerId">The event identifier the process is triggered by.</param>
    /// <param name="TriggerType">The trigger event type name.</param>
    /// <param name="TriggerNamespace">The namespace holding the trigger event type.</param>
    /// <param name="CorrelationProperty">The trigger property keying one instance, in PascalCase.</param>
    /// <param name="TriggerFields">The trigger field names in record order, for state wiring.</param>
    /// <param name="StateInputs">The union of the required command inputs in first-seen order.</param>
    /// <param name="Steps">The process steps in record order.</param>
    /// <param name="CompletesWith">The completion command the orchestrator sends last.</param>
    /// <param name="Commands">The participant commands by use case id, in first-seen order.</param>
    /// <param name="Files">The rendered files in write order.</param>
    public sealed record ScaffoldedProcess(
        string ProcessId,
        string Title,
        string Module,
        string Stem,
        string ModuleProject,
        string NamespaceBase,
        string TriggerId,
        string TriggerType,
        string TriggerNamespace,
        string CorrelationProperty,
        IReadOnlyList<string> TriggerFields,
        IReadOnlyList<ScaffoldPlan.ScaffoldInput> StateInputs,
        IReadOnlyList<ProcessStep> Steps,
        ProcessCommand CompletesWith,
        IReadOnlyList<ProcessCommand> Commands,
        IReadOnlyList<ScaffoldPlan.ScaffoldFile> Files);

    /// <summary>Builds the scaffold plan for one process id, without touching the disk.</summary>
    /// <param name="model">The built project model the files render from.</param>
    /// <param name="rawId">The process id, with or without the process prefix.</param>
    /// <param name="plan">The resolved plan, or null when the id cannot scaffold.</param>
    /// <param name="error">Why the id cannot scaffold, or null when it can.</param>
    /// <param name="includeTests">Whether the process test file is included when its test project exists; true by default.</param>
    /// <returns>True when the plan built; otherwise false.</returns>
    public static bool TryBuild(ProjectModel model, string rawId, out ScaffoldedProcess? plan, out string? error, bool includeTests = true)
    {
        plan = null;
        error = null;

        var id = rawId.Contains('/', StringComparison.Ordinal) ? rawId : $"process/{rawId}";

        if (!model.ById.TryGetValue(id, out var record) || record.Derived)
        {
            error = $"Process '{id}' not found.";
            return false;
        }

        if (record.Type != RecordTypes.Process)
        {
            error = $"Record '{id}' is a {record.Type}, not a process.";
            return false;
        }

        if (!Identifiers.TrySplit(id, out _, out var module, out var processName)
            || module is null
            || processName.Length == 0)
        {
            error = $"Process id '{id}' names no module and process.";
            return false;
        }

        var project = ScaffoldPlan.ModuleProjectOf(model, module);

        if (project is null)
        {
            error = $"No module project for module '{module}': declare it in stackConfig.dotnet.modules.";
            return false;
        }

        if (!ReadTrigger(model, record, id, out var triggerId, out var triggerType, out var triggerNamespace, out var triggerFields, out error))
        {
            return false;
        }

        var correlationKey = record.Field(RecordFields.CorrelationKey);

        if (correlationKey is not { Length: > 0 })
        {
            error = $"Process '{id}' states no correlation key.";
            return false;
        }

        if (!triggerFields.Contains(correlationKey, StringComparer.OrdinalIgnoreCase))
        {
            error = $"Process '{id}' names correlation key '{correlationKey}' the trigger '{triggerId}' does not declare.";
            return false;
        }

        if (!ReadSteps(record, id, out var steps, out error))
        {
            return false;
        }

        var completesWith = CompletesWithOf(record);

        if (completesWith is not { Length: > 0 })
        {
            error = $"Process '{id}' states no completion command in 'completesWith.runs'.";
            return false;
        }

        if (!ReadCommands(model, id, steps, completesWith, out var commands, out error))
        {
            return false;
        }

        var stem = ScaffoldNaming.Stem(processName);
        var files = new List<ScaffoldPlan.ScaffoldFile>();
        var resolved = new ScaffoldedProcess(
            id,
            record.Title,
            module,
            stem,
            project,
            Path.GetFileName(project.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
            triggerId,
            triggerType,
            triggerNamespace,
            ScaffoldNaming.PropertyName(correlationKey),
            triggerFields,
            StateInputsOf(commands),
            steps,
            commands.Single(command => string.Equals(command.UseCaseId, completesWith, StringComparison.Ordinal)),
            commands,
            files);

        files.AddRange(ProcessScaffoldRender.Render(resolved, model.Config.Root));

        if (includeTests)
        {
            files.AddRange(TestScaffoldRender.RenderProcessTests(model, resolved));
        }

        plan = resolved;

        return true;
    }

    /// <summary>Reads the trigger event with the type name and namespace the skeleton writes.</summary>
    /// <param name="model">The built project model holding the trigger and translated records.</param>
    /// <param name="record">The process record.</param>
    /// <param name="id">The process identifier, for error messages.</param>
    /// <param name="triggerId">The trigger identifier.</param>
    /// <param name="triggerType">The trigger event type name.</param>
    /// <param name="triggerNamespace">The namespace holding the trigger event type.</param>
    /// <param name="triggerFields">The trigger field names in record order.</param>
    /// <param name="error">Why the trigger cannot scaffold, or null when it can.</param>
    /// <returns>True when the trigger resolved; otherwise false.</returns>
    private static bool ReadTrigger(
        ProjectModel model,
        Record record,
        string id,
        out string triggerId,
        out string triggerType,
        out string triggerNamespace,
        out IReadOnlyList<string> triggerFields,
        out string? error)
    {
        triggerId = "";
        triggerType = "";
        triggerNamespace = "";
        triggerFields = [];
        error = null;

        var triggeredBy = record.Field(RecordFields.TriggeredBy);

        if (triggeredBy is not { Length: > 0 })
        {
            error = $"Process '{id}' states no trigger in 'triggeredBy'.";
            return false;
        }

        if (!Identifiers.TrySplit(triggeredBy, out var kind, out var home, out var eventName)
            || home is null
            || eventName.Length == 0
            || kind is not ("module-event" or "domain-event"))
        {
            error = $"Process '{id}' is triggered by '{triggeredBy}', which names no module or domain event.";
            return false;
        }

        if (!model.ById.TryGetValue(triggeredBy, out var trigger) || trigger.Derived || trigger.Type != kind)
        {
            error = $"Process '{id}' is triggered by '{triggeredBy}', which names no {kind} record.";
            return false;
        }

        var project = ScaffoldPlan.ModuleProjectOf(model, home);

        if (project is null)
        {
            error = $"No module project for module '{home}': declare it in stackConfig.dotnet.modules.";
            return false;
        }

        var baseName = Path.GetFileName(project.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

        if (kind == "module-event")
        {
            var translates = trigger.Field(RecordFields.Translates);

            if (translates is not { Length: > 0 }
                || !Identifiers.TrySplit(translates, out var translatedKind, out var domainAggregate, out _)
                || domainAggregate is null
                || translatedKind != RecordTypes.DomainEvent
                || !model.ById.TryGetValue(translates, out var translated)
                || translated.Derived
                || translated.Type != RecordTypes.DomainEvent)
            {
                error = $"Process '{id}' trigger '{triggeredBy}' translates no domain event.";
                return false;
            }

            triggerType = Naming.Pascal(domainAggregate) + Naming.Pascal(eventName) + "ModuleEvent";
            triggerNamespace = $"{baseName}.Contracts.{Naming.PluralPascal(domainAggregate)}.On{Naming.Pascal(eventName)}";
            triggerFields = trigger.Strings(RecordFields.Fields).ToList();
        }
        else
        {
            triggerType = Naming.Pascal(home) + Naming.Pascal(eventName) + "DomainEvent";
            triggerNamespace = $"{baseName}.Domain.{Naming.PluralPascal(home)}.Events";
            triggerFields = trigger.Objects(RecordFields.Fields)
                .Select(entry => TextOf(entry, RecordFields.Name))
                .Where(name => name is { Length: > 0 })
                .Select(name => name!)
                .ToList();
        }

        triggerId = triggeredBy;

        return true;
    }

    /// <summary>Reads the process steps in record order.</summary>
    /// <param name="record">The process record.</param>
    /// <param name="id">The process identifier, for error messages.</param>
    /// <param name="steps">The steps, or null when a step states none of its shape.</param>
    /// <param name="error">Why the steps cannot scaffold, or null when they can.</param>
    /// <returns>True when every step states its id and command; otherwise false.</returns>
    private static bool ReadSteps(Record record, string id, out IReadOnlyList<ProcessStep> steps, out string? error)
    {
        steps = [];
        error = null;

        var built = new List<ProcessStep>();

        foreach (var entry in record.Objects(RecordFields.Steps))
        {
            var stepId = TextOf(entry, RecordFields.Id);
            var runs = TextOf(entry, RecordFields.Runs);

            if (stepId is not { Length: > 0 })
            {
                error = $"Process '{id}' has a step with no id.";
                return false;
            }

            if (runs is not { Length: > 0 })
            {
                error = $"Process step '{stepId}' states no command in 'runs'.";
                return false;
            }

            if (!TryAfter(entry, stepId, out var after, out error))
            {
                return false;
            }

            built.Add(new ProcessStep(stepId, runs, after));
        }

        if (built.Count == 0)
        {
            error = $"Process '{id}' states no steps.";
            return false;
        }

        steps = built;

        return true;
    }

    /// <summary>Reads the step keys the step waits for, in record order.</summary>
    /// <param name="entry">The step object.</param>
    /// <param name="stepId">The step key, for error messages.</param>
    /// <param name="after">The after keys, or null when the entry states none of its shape.</param>
    /// <param name="error">Why the after list cannot scaffold, or null when it can.</param>
    /// <returns>True when the after list read; otherwise false.</returns>
    private static bool TryAfter(JsonElement entry, string stepId, out List<string> after, out string? error)
    {
        after = [];
        error = null;

        if (!entry.TryGetProperty(RecordFields.After, out var value))
        {
            return true;
        }

        if (value.ValueKind != JsonValueKind.Array
            || value.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.String || item.GetString() is not { Length: > 0 }))
        {
            error = $"Process step '{stepId}' states 'after' that is no step list.";
            return false;
        }

        after = value.EnumerateArray().Select(item => item.GetString()!).ToList();

        return true;
    }

    /// <summary>The completion command the process record names, or null when it names none.</summary>
    /// <param name="record">The process record.</param>
    /// <returns>The completion use case id, or null.</returns>
    private static string? CompletesWithOf(Record record)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.CompletesWith, out var completes)
            || completes.ValueKind != JsonValueKind.Object
            || !completes.TryGetProperty(RecordFields.Runs, out var runs)
            || runs.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return runs.GetString() is { Length: > 0 } id ? id : null;
    }

    /// <summary>Resolves every participant command the steps and the completion name, in first-seen order.</summary>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="id">The process identifier, for error messages.</param>
    /// <param name="steps">The process steps in record order.</param>
    /// <param name="completesWith">The completion use case id.</param>
    /// <param name="commands">The resolved commands, or null when one names no command use case.</param>
    /// <param name="error">Why the commands cannot scaffold, or null when they can.</param>
    /// <returns>True when every command resolved; otherwise false.</returns>
    private static bool ReadCommands(
        ProjectModel model,
        string id,
        IReadOnlyList<ProcessStep> steps,
        string completesWith,
        out IReadOnlyList<ProcessCommand> commands,
        out string? error)
    {
        commands = [];
        error = null;

        var built = new List<ProcessCommand>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var runs in steps.Select(step => (Runs: step.Runs, Owner: $"Process step '{step.Id}'"))
            .Append((Runs: completesWith, Owner: $"Process '{id}'")))
        {
            if (!seen.Add(runs.Runs))
            {
                continue;
            }

            if (!ResolveCommand(model, runs.Runs, out var command, out error))
            {
                error = $"{runs.Owner} runs '{runs.Runs}', which {error}";
                return false;
            }

            built.Add(command!);
        }

        commands = built;

        return true;
    }

    /// <summary>Resolves one participant command with the names the skeleton writes.</summary>
    /// <param name="model">The built project model holding the use case record.</param>
    /// <param name="runs">The command use case id.</param>
    /// <param name="command">The resolved command, or null when the id names no command use case.</param>
    /// <param name="error">The reason after the use case id, or null when the id resolved.</param>
    /// <returns>True when the id resolved; otherwise false.</returns>
    private static bool ResolveCommand(ProjectModel model, string runs, out ProcessCommand? command, out string? error)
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
        var contracts = baseName + ".Contracts";
        var space = aggregateName is null ? $"{contracts}.{stem}" : $"{contracts}.{Naming.PluralPascal(aggregateName)}.{stem}";

        command = new ProcessCommand(runs, space, stem + "Command", ScaffoldPlan.ReadInputs(record));

        return true;
    }

    /// <summary>The union of the required command inputs in first-seen order, each once by property name.</summary>
    /// <param name="commands">The participant commands in first-seen order.</param>
    /// <returns>The state inputs the orchestrator carries.</returns>
    private static List<ScaffoldPlan.ScaffoldInput> StateInputsOf(IReadOnlyList<ProcessCommand> commands)
    {
        var state = new List<ScaffoldPlan.ScaffoldInput>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var command in commands)
        {
            foreach (var input in command.Inputs)
            {
                if (input.Required && seen.Add(ScaffoldNaming.PropertyName(input.Name)))
                {
                    state.Add(input);
                }
            }
        }

        return state;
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
