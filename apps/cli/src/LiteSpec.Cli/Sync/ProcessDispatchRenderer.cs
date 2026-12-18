using System.Globalization;
using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Scaffold;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders continuous dispatch code for process orchestrators from the records: one
///     <c>internal sealed partial record {Stem}ProcessState</c> and one
///     <c>internal sealed partial class {Stem}ProcessOrchestrator</c> under
///     <c>Application/Processes/{Stem}/</c> carrying <c>Steps</c>, <c>after</c> waits,
///     <c>onHeld.retryAfter</c>, tenant-bearing <c>CorrelationKey</c>, and
///     <c>completesWith</c>.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ProcessDispatchRenderer
{
    /// <summary>One ordered step of a process orchestrator.</summary>
    /// <param name="Id">The step key as written in YAML.</param>
    /// <param name="MethodName">The private C# method name executing this step.</param>
    /// <param name="Dispatch">The mapped command dispatch for this step.</param>
    /// <param name="After">The step keys this step waits for, in record order.</param>
    public sealed record ProcessStepSpec(
        string Id,
        string MethodName,
        ReactionDispatchRenderer.MappedDispatch Dispatch,
        IReadOnlyList<string> After);

    /// <summary>One state input carried by the generated <c>{Stem}ProcessState</c> record.</summary>
    /// <param name="Name">The input name as written in YAML.</param>
    /// <param name="PropertyName">The PascalCase property name on the state record.</param>
    /// <param name="Meaning">The field meaning from the record.</param>
    /// <param name="CSharpType">The resolved C# type name.</param>
    /// <param name="Identifies">The optional <c>identifies</c> target.</param>
    /// <param name="TriggerPropertyName">The PascalCase property name on the trigger event.</param>
    /// <param name="TriggerIsText">Whether the trigger field is a plain text string.</param>
    public sealed record ProcessStateField(
        string Name,
        string PropertyName,
        string Meaning,
        string CSharpType,
        string? Identifies,
        string TriggerPropertyName,
        bool TriggerIsText);

    /// <summary>Resolved specification for one process orchestrator and its state record.</summary>
    /// <param name="ProcessId">The process record identifier.</param>
    /// <param name="Title">The process title.</param>
    /// <param name="Module">The owning module name.</param>
    /// <param name="Stem">The PascalCase process stem.</param>
    /// <param name="ProcessNamespace">The C# namespace of the orchestrator and state.</param>
    /// <param name="RootNamespace">The product root namespace.</param>
    /// <param name="Trigger">The trigger event descriptor.</param>
    /// <param name="CorrelationProperty">The PascalCase trigger property keying one instance.</param>
    /// <param name="CorrelationIncludesTenant">Whether the correlation key includes the tenant identity.</param>
    /// <param name="TenantStateProperty">The state property carrying tenant identity, or null when absent.</param>
    /// <param name="TenantStateIsText">Whether the tenant state property is plain text.</param>
    /// <param name="RetryAfterTicks">The held retry delay in ticks from <c>onHeld.retryAfter</c>, or null.</param>
    /// <param name="StateFields">The state record fields in first-seen order.</param>
    /// <param name="StateUsings">Additional namespaces needed by the state record.</param>
    /// <param name="Steps">The ordered process steps.</param>
    /// <param name="CompletesWith">The mapped completion command dispatch.</param>
    public sealed record ProcessSpec(
        string ProcessId,
        string Title,
        string Module,
        string Stem,
        string ProcessNamespace,
        string RootNamespace,
        ReactionDispatchRenderer.ResolvedTrigger Trigger,
        string CorrelationProperty,
        bool CorrelationIncludesTenant,
        string? TenantStateProperty,
        bool TenantStateIsText,
        long? RetryAfterTicks,
        IReadOnlyList<ProcessStateField> StateFields,
        IReadOnlyList<string> StateUsings,
        IReadOnlyList<ProcessStepSpec> Steps,
        ReactionDispatchRenderer.MappedDispatch CompletesWith);

    /// <summary>
    ///     Collects generated partial process state and orchestrator files for every
    ///     declared process record in the model.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated <c>reaction-dispatch</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list to append sync-time contract errors to.</param>
    internal static void Collect(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        List<string> errors)
    {
        foreach (var process in model.Records
            .Where(candidate => candidate.Type == RecordTypes.Process && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(process.Id, out _, out var module, out var processName)
                || module is null
                || processName.Length == 0)
            {
                continue;
            }

            if (!SyncPlan.MatchesModuleFilter(module))
            {
                continue;
            }

            if (!TryBuildSpec(model, target, process, module, processName, out var spec, errors) || spec is null)
            {
                continue;
            }

            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var dir = Path.Combine(moduleFolder, "Application", "Processes", spec.Stem);
            var stateName = spec.Stem + "ProcessState";
            var orchestratorName = spec.Stem + "ProcessOrchestrator";

            if (!ReactionDispatchRenderer.HandWrittenTypeOverrides(
                    Path.Combine(dir, stateName + ".cs"),
                    stateName,
                    []))
            {
                files.Add(new SyncPlan.SyncedFile(
                    Path.Combine(dir, stateName + ".generated.cs"),
                    RenderStateDotnet(spec)));
            }

            if (!ReactionDispatchRenderer.HandWrittenTypeOverrides(
                    Path.Combine(dir, orchestratorName + ".cs"),
                    orchestratorName,
                    ["Steps", "CompleteAsync", "CorrelationKey", "CreateInitialState"]))
            {
                files.Add(new SyncPlan.SyncedFile(
                    Path.Combine(dir, orchestratorName + ".generated.cs"),
                    RenderOrchestratorDotnet(spec)));
            }
        }
    }

    /// <summary>Renders the generated partial process state record.</summary>
    /// <param name="spec">The resolved process specification.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderStateDotnet(ProcessSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated/>",
            "#nullable enable",
            "",
        };

        var usings = spec.StateUsings
            .Where(ns => !string.Equals(ns, spec.ProcessNamespace, StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(ns => ns, StringComparer.Ordinal)
            .ToList();

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        if (usings.Count > 0)
        {
            lines.Add("");
        }

        lines.Add($"namespace {spec.ProcessNamespace};");
        lines.Add("");
        var title = spec.Title.Length > 0 ? spec.Title : spec.ProcessId;
        lines.Add($"/// <summary>The saga state of {SyncNaming.EscapeXml(title)}.</summary>");

        foreach (var field in spec.StateFields)
        {
            var meaning = field.Meaning.Length > 0 ? field.Meaning : $"The {field.Name} state value.";
            lines.Add($"/// <param name=\"{SyncNaming.EscapeXml(field.PropertyName)}\">{SyncNaming.EscapeXml(meaning)}</param>");
        }

        lines.Add(SyncNaming.ImplementsLine(spec.ProcessId, "state"));

        if (spec.StateFields.Count == 0)
        {
            lines.Add($"internal sealed partial record {spec.Stem}ProcessState;");
        }
        else
        {
            lines.Add($"internal sealed partial record {spec.Stem}ProcessState(");

            for (var index = 0; index < spec.StateFields.Count; index++)
            {
                var field = spec.StateFields[index];
                var suffix = index + 1 < spec.StateFields.Count ? "," : ");";
                lines.Add($"    {field.CSharpType} {field.PropertyName}{suffix}");
            }
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the generated partial process orchestrator class.</summary>
    /// <param name="spec">The resolved process specification.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderOrchestratorDotnet(ProcessSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var orchestratorName = spec.Stem + "ProcessOrchestrator";
        var stateName = spec.Stem + "ProcessState";
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "LiteBus.Commands.Abstractions",
            "LiteBus.Messaging.Abstractions",
            "LiteBus.Saga.Abstractions",
            "System",
            "System.Collections.Generic",
            "System.Threading",
            "System.Threading.Tasks",
            spec.RootNamespace + ".Kernel.Domain",
            spec.Trigger.EventNamespace,
            spec.CompletesWith.Command.InputsNamespace,
        };

        foreach (var step in spec.Steps)
        {
            usings.Add(step.Dispatch.Command.InputsNamespace);
        }

        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated/>",
            "#nullable enable",
            "",
        };

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {spec.ProcessNamespace};");
        lines.Add("");

        var summary = spec.Title.Length > 0
            ? (spec.Title.EndsWith('.') ? spec.Title : spec.Title + ".")
            : $"Orchestrates {spec.ProcessId}.";
        lines.AddRange(SyncNaming.XmlDocLines(summary, ""));
        lines.Add(SyncNaming.ImplementsLine(spec.ProcessId));
        lines.Add($"internal sealed partial class {orchestratorName} : ISagaOrchestrator<{stateName}, {spec.Trigger.EventType}>");
        lines.Add("{");
        lines.Add("    /// <summary>The saga definition identifier: the process record this orchestrator drives.</summary>");
        lines.Add($"    public string SagaDefinitionId => \"{SyncNaming.EscapeLiteral(spec.ProcessId)}\";");

        if (spec.RetryAfterTicks is { } retryTicks)
        {
            lines.Add("");
            lines.Add("    /// <summary>The delay before retrying a step held by a domain refusal.</summary>");
            lines.Add($"    public TimeSpan RetryAfter => TimeSpan.FromTicks({retryTicks.ToString(CultureInfo.InvariantCulture)}L);");
        }

        lines.Add("");
        lines.Add("    /// <summary>Keys one saga instance from the trigger event.</summary>");
        lines.Add("    /// <param name=\"trigger\">The event starting or resuming the instance.</param>");
        lines.Add("    /// <returns>The correlation key value.</returns>");

        if (spec.CorrelationIncludesTenant && spec.TenantStateProperty is { Length: > 0 })
        {
            var triggerTenant = spec.StateFields.First(field => field.PropertyName == spec.TenantStateProperty).TriggerPropertyName;
            lines.Add($"    public string CorrelationKey({spec.Trigger.EventType} trigger) => $\"{{trigger.{triggerTenant}}}:{{trigger.{spec.CorrelationProperty}}}\";");
        }
        else if (spec.CorrelationIncludesTenant)
        {
            lines.Add($"    public string CorrelationKey({spec.Trigger.EventType} trigger)");
            lines.Add("    {");
            lines.Add("        string? tenantId = null;");
            lines.Add("        ResolveCorrelationTenant(trigger, ref tenantId);");
            lines.Add($"        return string.IsNullOrWhiteSpace(tenantId) ? $\"{{trigger.{spec.CorrelationProperty}}}\" : $\"{{tenantId}}:{{trigger.{spec.CorrelationProperty}}}\";");
            lines.Add("    }");
        }
        else
        {
            lines.Add($"    public string CorrelationKey({spec.Trigger.EventType} trigger) => $\"{{trigger.{spec.CorrelationProperty}}}\";");
        }

        lines.Add("");
        lines.Add("    /// <summary>Creates the initial orchestrator state from the trigger event.</summary>");
        lines.Add("    /// <param name=\"trigger\">The event starting the workflow.</param>");
        lines.Add("    /// <returns>The initial state snapshot.</returns>");
        var initialArgs = string.Join(", ", spec.StateFields.Select(field => $"trigger.{field.TriggerPropertyName}"));
        lines.Add($"    public {stateName} CreateInitialState({spec.Trigger.EventType} trigger) => new({initialArgs});");
        lines.Add("");
        lines.Add("    /// <summary>The ordered process steps with their wait dependencies.</summary>");
        lines.Add($"    public IReadOnlyList<SagaStep<{stateName}>> Steps =>");
        lines.Add("    [");

        for (var index = 0; index < spec.Steps.Count; index++)
        {
            var step = spec.Steps[index];
            var afterList = step.After.Count == 0
                ? "[]"
                : $"[{string.Join(", ", step.After.Select(key => $"\"{SyncNaming.EscapeLiteral(key)}\""))}]";
            var comma = index + 1 < spec.Steps.Count ? "," : "";

            lines.Add($"        new SagaStep<{stateName}>(");
            lines.Add($"            \"{SyncNaming.EscapeLiteral(step.Id)}\",");
            lines.Add($"            {step.MethodName},");
            lines.Add($"            {afterList}){comma}");
        }

        lines.Add("    ];");
        lines.Add("");
        lines.Add("    /// <summary>Sends the completion command after every step reports done.</summary>");
        lines.Add("    /// <param name=\"state\">The saga state after the final step checkpoint.</param>");
        lines.Add("    /// <param name=\"commands\">The command mediator sending the completion command.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>A task representing the asynchronous operation.</returns>");
        lines.Add($"    public async Task CompleteAsync({stateName} state, ICommandMediator commands, CancellationToken cancellationToken = default)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(state);");
        lines.Add("        ArgumentNullException.ThrowIfNull(commands);");
        lines.Add($"        var command = {ReactionDispatchRenderer.BuildCommandConstruction(spec.CompletesWith.Command, spec.CompletesWith.ArgumentExpressions)};");
        ReactionDispatchRenderer.EmitSettingsBlock(lines, "settings", spec.CompletesWith.IdempotencyKeyExpression, spec.CompletesWith.TenantIdExpression, "        ");
        lines.Add("        ConfigureCompleteSettings(state, ref settings);");
        lines.Add("        await commands.SendAsync(command, settings, cancellationToken).ConfigureAwait(false);");
        lines.Add("    }");

        foreach (var step in spec.Steps)
        {
            lines.Add("");
            lines.Add($"    /// <summary>Executes the '{SyncNaming.EscapeXml(step.Id)}' process step.</summary>");
            lines.Add("    /// <param name=\"state\">The saga state.</param>");
            lines.Add("    /// <param name=\"commands\">The command mediator.</param>");
            lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
            lines.Add("    /// <returns>The step outcome.</returns>");
            lines.Add("    " + SyncNaming.ImplementsLine(spec.ProcessId, "step-" + step.Id));
            lines.Add($"    private async Task<StepOutcome> {step.MethodName}({stateName} state, ICommandMediator commands, CancellationToken cancellationToken)");
            lines.Add("    {");
            lines.Add($"        var command = {ReactionDispatchRenderer.BuildCommandConstruction(step.Dispatch.Command, step.Dispatch.ArgumentExpressions)};");
            ReactionDispatchRenderer.EmitSettingsBlock(lines, "settings", step.Dispatch.IdempotencyKeyExpression, step.Dispatch.TenantIdExpression, "        ");
            lines.Add($"        Configure{step.MethodName}Settings(state, ref settings);");
            lines.Add("");
            lines.Add("        try");
            lines.Add("        {");
            lines.Add("            await commands.SendAsync(command, settings, cancellationToken).ConfigureAwait(false);");
            lines.Add("            return new StepOutcome.Completed();");
            lines.Add("        }");
            lines.Add("        catch (DomainException refusal)");
            lines.Add("        {");
            lines.Add(spec.RetryAfterTicks is not null
                ? "            return new StepOutcome.Held(refusal.Code, RetryAfter);"
                : "            return new StepOutcome.Faulted(refusal, refusal.Code);");
            lines.Add("        }");
            lines.Add("        catch (Exception exception) when (exception is not OperationCanceledException)");
            lines.Add("        {");
            lines.Add("            return new StepOutcome.Faulted(exception, exception.Message);");
            lines.Add("        }");
            lines.Add("    }");
        }

        if (spec.CorrelationIncludesTenant && spec.TenantStateProperty is null)
        {
            lines.Add("");
            lines.Add("    /// <summary>Resolves the tenant identifier included in the saga correlation key when the trigger carries no tenant field.</summary>");
            lines.Add("    /// <param name=\"trigger\">The trigger event instance.</param>");
            lines.Add("    /// <param name=\"tenantId\">The tenant identifier to prepend to the correlation key.</param>");
            lines.Add($"    partial void ResolveCorrelationTenant({spec.Trigger.EventType} trigger, ref string? tenantId);");
        }

        foreach (var step in spec.Steps)
        {
            lines.Add("");
            lines.Add($"    /// <summary>Adjusts command mediation settings for the '{SyncNaming.EscapeXml(step.Id)}' step.</summary>");
            lines.Add("    /// <param name=\"state\">The saga state.</param>");
            lines.Add("    /// <param name=\"settings\">The mediation settings to customize.</param>");
            lines.Add($"    partial void Configure{step.MethodName}Settings({stateName} state, ref CommandMediationSettings settings);");
        }

        lines.Add("");
        lines.Add("    /// <summary>Adjusts command mediation settings for the completion command.</summary>");
        lines.Add("    /// <param name=\"state\">The saga state.</param>");
        lines.Add("    /// <param name=\"settings\">The mediation settings to customize.</param>");
        lines.Add($"    partial void ConfigureCompleteSettings({stateName} state, ref CommandMediationSettings settings);");
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Builds and validates a <see cref="ProcessSpec"/> from a process record.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The active sync target.</param>
    /// <param name="process">The process record.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="processName">The process name.</param>
    /// <param name="spec">The resolved process specification on success.</param>
    /// <param name="errors">The error list to append validation errors to.</param>
    /// <returns>True when built without errors; otherwise false.</returns>
    private static bool TryBuildSpec(
        ProjectModel model,
        SyncTarget target,
        Record process,
        string module,
        string processName,
        out ProcessSpec? spec,
        List<string> errors)
    {
        spec = null;
        var triggeredBy = process.Field(RecordFields.TriggeredBy);

        if (string.IsNullOrWhiteSpace(triggeredBy))
        {
            errors.Add($"Process '{process.Id}' states no trigger in 'triggeredBy'.");
            return false;
        }

        if (!ReactionDispatchRenderer.TryResolveTrigger(model, target, process.Id, triggeredBy, allowIntegration: false, out var trigger, out var triggerError)
            || trigger is null)
        {
            errors.Add(triggerError!);
            return false;
        }

        var correlationKey = process.Field(RecordFields.CorrelationKey);

        if (string.IsNullOrWhiteSpace(correlationKey))
        {
            errors.Add($"Process '{process.Id}' states no 'correlationKey'.");
            return false;
        }

        var triggerLookup = trigger.Fields.ToDictionary(field => field.Name, StringComparer.OrdinalIgnoreCase);

        if (!triggerLookup.TryGetValue(correlationKey, out var correlationField))
        {
            errors.Add($"Process '{process.Id}' names correlation key '{correlationKey}', which trigger '{trigger.EventId}' does not carry.");
            return false;
        }

        var correlationIncludesTenant = process.Raw.ValueKind == JsonValueKind.Object
            && process.Raw.TryGetProperty(RecordFields.CorrelationIncludesTenant, out var tenantFlag)
            && tenantFlag.ValueKind == JsonValueKind.True;

        long? retryAfterTicks = null;

        if (process.Raw.ValueKind == JsonValueKind.Object
            && process.Raw.TryGetProperty(RecordFields.OnHeld, out var onHeld)
            && onHeld.ValueKind == JsonValueKind.Object)
        {
            var retryRaw = SyncPlan.EntryText(onHeld, RecordFields.RetryAfter);

            if (retryRaw.Length == 0 || !ReactionDispatchRenderer.TryParseIsoDuration(retryRaw, out var retryDuration))
            {
                errors.Add($"Process '{process.Id}' declares invalid 'onHeld.retryAfter' duration '{retryRaw}'.");
                return false;
            }

            retryAfterTicks = retryDuration.Ticks;
        }

        var rawSteps = new List<(string Id, string Runs, List<string> After)>();

        foreach (var entry in process.Objects(RecordFields.Steps))
        {
            var stepId = SyncPlan.EntryText(entry, RecordFields.Id);
            var runs = SyncPlan.EntryText(entry, RecordFields.Runs);

            if (stepId.Length == 0)
            {
                errors.Add($"Process '{process.Id}' declares a step with no id.");
                return false;
            }

            if (runs.Length == 0)
            {
                errors.Add($"Process '{process.Id}' step '{stepId}' states no command in 'runs'.");
                return false;
            }

            var after = SyncPlan.EntryStrings(entry, RecordFields.After);
            rawSteps.Add((stepId, runs, after));
        }

        if (rawSteps.Count == 0)
        {
            errors.Add($"Process '{process.Id}' declares no steps.");
            return false;
        }

        var completesRuns = CompletesWithRunsOf(process);

        if (string.IsNullOrWhiteSpace(completesRuns))
        {
            errors.Add($"Process '{process.Id}' states no completion command in 'completesWith.runs'.");
            return false;
        }

        var resolvedCommands = new Dictionary<string, ReactionDispatchRenderer.ResolvedCommand>(StringComparer.Ordinal);
        var orderedCommands = new List<ReactionDispatchRenderer.ResolvedCommand>();

        foreach (var useCaseId in rawSteps.Select(step => step.Runs).Append(completesRuns))
        {
            var bare = Naming.StripFragment(useCaseId);

            if (resolvedCommands.ContainsKey(bare))
            {
                continue;
            }

            if (!ReactionDispatchRenderer.TryResolveCommand(model, target, process.Id, bare, out var command, out var cmdError)
                || command is null)
            {
                errors.Add(cmdError!);
                return false;
            }

            resolvedCommands[bare] = command;
            orderedCommands.Add(command);
        }

        var stateFields = new List<ProcessStateField>();
        var stateDomainFields = new List<DomainEventsRenderer.DomainEventField>();
        var seenProps = new HashSet<string>(StringComparer.Ordinal);

        foreach (var command in orderedCommands)
        {
            foreach (var input in command.Inputs)
            {
                if (!input.Required)
                {
                    continue;
                }

                var propName = ScaffoldNaming.PropertyName(input.Name);

                if (!seenProps.Add(propName))
                {
                    continue;
                }

                if (!triggerLookup.TryGetValue(input.Name, out var triggerField))
                {
                    errors.Add($"Process '{process.Id}' cannot map required state input '{input.Name}' of '{command.UseCaseId}' from trigger '{trigger.EventId}'.");
                    return false;
                }

                var csharpType = StateTypeOf(command, input);
                stateFields.Add(new ProcessStateField(
                    input.Name,
                    propName,
                    input.Meaning,
                    csharpType,
                    input.Identifies,
                    triggerField.PropertyName,
                    triggerField.Type == "text"));
                stateDomainFields.Add(new DomainEventsRenderer.DomainEventField(
                    input.Name,
                    csharpType,
                    input.Identifies));
            }
        }

        string? tenantStateProp = null;
        var tenantStateIsText = false;

        foreach (var stateField in stateFields)
        {
            if (ReactionDispatchRenderer.IsTenantField(stateField.Name, stateField.Identifies))
            {
                tenantStateProp = stateField.PropertyName;
                tenantStateIsText = stateField.TriggerIsText;
                break;
            }
        }

        if (tenantStateProp is null
            && ReactionDispatchRenderer.FindTenantProperty(trigger.Fields) is { } triggerTenantProp)
        {
            var triggerTenantField = trigger.Fields.First(field => field.PropertyName == triggerTenantProp);

            if (seenProps.Add(triggerTenantField.PropertyName))
            {
                var tenantCSharpType = triggerTenantField.Identifies is { Length: > 0 }
                    ? ScaffoldNaming.IdType(triggerTenantField.Identifies)
                    : ScaffoldNaming.FieldType(triggerTenantField.Type, true);
                stateFields.Add(new ProcessStateField(
                    triggerTenantField.Name,
                    triggerTenantField.PropertyName,
                    "The tenant scope carrying this process instance.",
                    tenantCSharpType,
                    triggerTenantField.Identifies,
                    triggerTenantField.PropertyName,
                    triggerTenantField.Type == "text"));
                stateDomainFields.Add(new DomainEventsRenderer.DomainEventField(
                    triggerTenantField.Name,
                    tenantCSharpType,
                    triggerTenantField.Identifies));
            }

            tenantStateProp = triggerTenantField.PropertyName;
            tenantStateIsText = triggerTenantField.Type == "text";
        }

        var stateFieldByProp = stateFields.ToDictionary(field => field.PropertyName, StringComparer.Ordinal);
        var stateTriggerFields = stateFields
            .Select(field => new ReactionDispatchRenderer.TriggerField(
                field.Name,
                field.PropertyName,
                field.TriggerIsText ? "text" : "id",
                field.Identifies,
                true))
            .ToList();

        var stepMethodNames = new HashSet<string>(StringComparer.Ordinal);
        var steps = new List<ProcessStepSpec>(rawSteps.Count);

        foreach (var rawStep in rawSteps)
        {
            var command = resolvedCommands[Naming.StripFragment(rawStep.Runs)];

            if (!TryMapProcessCommand(
                    process.Id,
                    command,
                    stateFieldByProp,
                    stateTriggerFields,
                    tenantStateProp,
                    tenantStateIsText,
                    out var mapped,
                    errors))
            {
                return false;
            }

            var methodName = SyncNaming.UniqueName($"Execute{Naming.Pascal(rawStep.Id)}Async", stepMethodNames);
            steps.Add(new ProcessStepSpec(rawStep.Id, methodName, mapped!, rawStep.After));
        }

        var completesCommand = resolvedCommands[Naming.StripFragment(completesRuns)];

        if (!TryMapProcessCommand(
                process.Id,
                completesCommand,
                stateFieldByProp,
                stateTriggerFields,
                tenantStateProp,
                tenantStateIsText,
                out var completesMapped,
                errors))
        {
            return false;
        }

        var stem = ScaffoldNaming.Stem(processName);
        var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
        var rootNamespace = moduleNamespace.Split('.')[0];
        var processNamespace = $"{moduleNamespace}.Application.Processes.{stem}";
        var stateUsings = SyncPlan.FieldUsingsOf(stateDomainFields, moduleNamespace, model, target);

        spec = new ProcessSpec(
            process.Id,
            process.Title,
            module,
            stem,
            processNamespace,
            rootNamespace,
            trigger,
            correlationField.PropertyName,
            correlationIncludesTenant,
            tenantStateProp,
            tenantStateIsText,
            retryAfterTicks,
            stateFields,
            stateUsings,
            steps,
            completesMapped!);

        return true;
    }

    /// <summary>Maps one process step or completion command against the process state record.</summary>
    /// <param name="processId">The process identifier.</param>
    /// <param name="command">The command descriptor to map.</param>
    /// <param name="stateFieldByProp">Process state fields keyed by PascalCase property name.</param>
    /// <param name="stateTriggerFields">Trigger field descriptors representing the state record.</param>
    /// <param name="tenantStateProp">Optional tenant property name on state.</param>
    /// <param name="tenantStateIsText">Whether the tenant property is plain text.</param>
    /// <param name="mapped">The mapped dispatch descriptor on success.</param>
    /// <param name="errors">The error list to append mapping failures to.</param>
    /// <returns>True when all required inputs mapped; otherwise false.</returns>
    private static bool TryMapProcessCommand(
        string processId,
        ReactionDispatchRenderer.ResolvedCommand command,
        Dictionary<string, ProcessStateField> stateFieldByProp,
        IReadOnlyList<ReactionDispatchRenderer.TriggerField> stateTriggerFields,
        string? tenantStateProp,
        bool tenantStateIsText,
        out ReactionDispatchRenderer.MappedDispatch? mapped,
        List<string> errors)
    {
        mapped = null;
        var args = new List<string>(command.Inputs.Count);

        foreach (var input in command.Inputs)
        {
            var propName = ScaffoldNaming.PropertyName(input.Name);

            if (input.Required && stateFieldByProp.ContainsKey(propName))
            {
                args.Add($"state.{propName}");
            }
            else if (!input.Required)
            {
                args.Add(stateFieldByProp.ContainsKey(propName) ? $"state.{propName}" : "default");
            }
            else
            {
                errors.Add($"Process '{processId}' cannot map required input '{input.Name}' of '{command.UseCaseId}' from process state.");
                return false;
            }
        }

        string? tenantExpr = null;

        if (tenantStateProp is { Length: > 0 })
        {
            tenantExpr = tenantStateIsText ? $"state.{tenantStateProp}" : $"$\"{{state.{tenantStateProp}}}\"";
        }

        if (command.RequiresTenant && tenantExpr is null)
        {
            errors.Add($"Process '{processId}' dispatches tenant-scoped command '{command.UseCaseId}' (access.tenant: own), which requires a tenant field on the trigger or process state.");
            return false;
        }

        string? keyExpr = null;

        if (command.KeyedIdempotency && command.IdempotencyKeyTemplate is { Length: > 0 } template)
        {
            if (!ReactionDispatchRenderer.TryBuildKeyExpression(
                    processId,
                    template,
                    "state",
                    stateTriggerFields,
                    null,
                    out var resolvedKeyExpr,
                    out var keyError))
            {
                errors.Add(keyError!);
                return false;
            }

            keyExpr = resolvedKeyExpr;
        }

        mapped = new ReactionDispatchRenderer.MappedDispatch(command, args, keyExpr, tenantExpr);
        return true;
    }

    /// <summary>Reads <c>completesWith.runs</c> from a process record.</summary>
    /// <param name="process">The process record.</param>
    /// <returns>The completion command use case identifier, or null.</returns>
    private static string? CompletesWithRunsOf(Record process)
    {
        if (process.Raw.ValueKind != JsonValueKind.Object
            || !process.Raw.TryGetProperty(RecordFields.CompletesWith, out var completes)
            || completes.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var runs = SyncPlan.EntryText(completes, RecordFields.Runs);
        return runs.Length > 0 ? runs : null;
    }

    /// <summary>Resolves the C# type of a process state field.</summary>
    /// <param name="command">The owning command descriptor.</param>
    /// <param name="input">The input field descriptor.</param>
    /// <returns>The C# type name.</returns>
    private static string StateTypeOf(ReactionDispatchRenderer.ResolvedCommand command, ScaffoldPlan.ScaffoldInput input)
    {
        if (input.RowFields is not null && input.Type == "object")
        {
            return $"{command.InputsNamespace}.{command.MessageName}{ScaffoldNaming.PropertyName(input.Name)}";
        }

        if (input.RowFields is not null)
        {
            return ScaffoldNaming.FieldType(
                "list",
                true,
                $"{command.InputsNamespace}.{command.MessageName}{ScaffoldNaming.PropertyName(ScaffoldNaming.Singular(input.Name))}Row");
        }

        if (input.Type == "list")
        {
            return ScaffoldNaming.FieldType("list", true, ScaffoldNaming.FieldType(input.ScalarItem ?? "string", true));
        }

        if (input.Type == "id")
        {
            return ScaffoldNaming.IdType(input.Identifies);
        }

        return ScaffoldNaming.FieldType(input.Type, true);
    }
}
