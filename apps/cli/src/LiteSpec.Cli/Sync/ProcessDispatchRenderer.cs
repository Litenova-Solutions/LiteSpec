using System.Globalization;
using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Scaffold;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders continuous dispatch code for process orchestrators from the records: one
///     <c>internal sealed record {Stem}ProcessState</c> and one
///     <c>internal sealed class {Stem}ProcessOrchestrator</c> under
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
    ///     Collects generated sealed process state and orchestrator files for every
    ///     declared process record in the model, plus one generated
    ///     <c>{Command}Dispatch</c> factory in the owning module's <c>Contracts</c>
    ///     folder for every cross-module command a process step, its completion
    ///     command, a reaction effect, or a job effect dispatches, so a hand-written
    ///     caller in another module always has the factory LS2072 names. Process
    ///     factories come from the raw record before the orchestrator specification
    ///     is built, so a process whose generated orchestrator is shape-refused or
    ///     suppressed still leaves every factory its steps and completion command
    ///     need. A public command (one whose <c>via</c> names a consuming module)
    ///     keeps the single factory the <c>use-case-messages</c> collect emits in a
    ///     full build; this collect emits it only when that collect does not run.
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
        var emittedDispatchPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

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

            AddProcessRecordCrossModuleDispatchFactories(model, target, process, module, files, emittedDispatchPaths);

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

            AddCrossModuleDispatchFactories(model, target, spec, files, emittedDispatchPaths);
        }

        AddReactionCrossModuleDispatchFactories(model, target, files, emittedDispatchPaths);
        AddJobCrossModuleDispatchFactories(model, target, files, emittedDispatchPaths);
    }

    /// <summary>
    ///     Appends one generated <c>{Command}Dispatch</c> factory file in the owning
    ///     module's <c>Contracts</c> folder for every distinct command this process
    ///     dispatches from another module, in step order then the completion command.
    ///     A hand-written <c>{Command}Dispatch.cs</c> beside the generated file
    ///     suppresses generation, and one factory renders per command across every
    ///     process in the collect pass.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated <c>reaction-dispatch</c> sync target.</param>
    /// <param name="spec">The resolved process specification.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="emittedDispatchPaths">The dispatch factory paths already emitted in this collect pass.</param>
    private static void AddCrossModuleDispatchFactories(
        ProjectModel model,
        SyncTarget target,
        ProcessSpec spec,
        List<SyncPlan.SyncedFile> files,
        HashSet<string> emittedDispatchPaths)
    {
        var seenCommands = new HashSet<string>(StringComparer.Ordinal);

        foreach (var command in spec.Steps.Select(step => step.Dispatch.Command).Append(spec.CompletesWith.Command))
        {
            if (command.Module.Equals(spec.Module, StringComparison.OrdinalIgnoreCase)
                || !seenCommands.Add(command.UseCaseId)
                || !model.ById.TryGetValue(command.UseCaseId, out var record))
            {
                continue;
            }

            EmitDispatchFactory(model, target, record, command, files, emittedDispatchPaths);
        }
    }

    /// <summary>
    ///     Appends one generated <c>{Command}Dispatch</c> factory file for every
    ///     cross-module command the raw process record names in a step <c>runs</c>
    ///     or in <c>completesWith.runs</c>, before the orchestrator specification
    ///     is built. A process demoted to shape-refused by a hand-written
    ///     orchestrator suppressor, or refused for any other specification
    ///     failure, therefore still leaves the factories a hand-written caller
    ///     in another module needs. A target that does not resolve is skipped
    ///     here because the process collect reports that failure once.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated <c>reaction-dispatch</c> sync target.</param>
    /// <param name="process">The process record.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="emittedDispatchPaths">The dispatch factory paths already emitted in this collect pass.</param>
    private static void AddProcessRecordCrossModuleDispatchFactories(
        ProjectModel model,
        SyncTarget target,
        Record process,
        string module,
        List<SyncPlan.SyncedFile> files,
        HashSet<string> emittedDispatchPaths)
    {
        var rawCommands = new List<string>();

        foreach (var entry in process.Objects(RecordFields.Steps))
        {
            var runs = SyncPlan.EntryText(entry, RecordFields.Runs);

            if (runs.Length > 0)
            {
                rawCommands.Add(runs);
            }
        }

        if (CompletesWithRunsOf(process) is { Length: > 0 } completesRuns)
        {
            rawCommands.Add(completesRuns);
        }

        var seenCommands = new HashSet<string>(StringComparer.Ordinal);

        foreach (var raw in rawCommands)
        {
            if (!seenCommands.Add(Naming.StripFragment(raw))
                || !ReactionDispatchRenderer.TryResolveCommand(model, target, process.Id, raw, out var command, out _)
                || command is null
                || command.Module.Equals(module, StringComparison.OrdinalIgnoreCase)
                || !model.ById.TryGetValue(command.UseCaseId, out var record))
            {
                continue;
            }

            EmitDispatchFactory(model, target, record, command, files, emittedDispatchPaths);
        }
    }

    /// <summary>
    ///     Appends one generated <c>{Command}Dispatch</c> factory file for every
    ///     cross-module command a reaction effect (<c>runs</c> or <c>onRefusal</c>)
    ///     dispatches. A target that does not resolve is skipped here because the
    ///     reaction collect reports that failure once; a hand-written
    ///     <c>{Command}Dispatch.cs</c> beside the generated file suppresses it.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated <c>reaction-dispatch</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="emittedDispatchPaths">The dispatch factory paths already emitted in this collect pass.</param>
    private static void AddReactionCrossModuleDispatchFactories(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        HashSet<string> emittedDispatchPaths)
    {
        foreach (var reaction in model.Records
            .Where(candidate => candidate.Type == RecordTypes.Reaction && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(reaction.Id, out _, out var module, out var reactionName)
                || module is null
                || reactionName.Length == 0
                || !SyncPlan.MatchesModuleFilter(module))
            {
                continue;
            }

            foreach (var entry in reaction.Objects(RecordFields.Effects))
            {
                foreach (var verb in new[] { RecordFields.Runs, RecordFields.OnRefusal })
                {
                    var runs = SyncPlan.EntryText(entry, verb);

                    if (runs.Length == 0
                        || !ReactionDispatchRenderer.TryResolveCommand(model, target, reaction.Id, runs, out var command, out _)
                        || command is null
                        || command.Module.Equals(module, StringComparison.OrdinalIgnoreCase)
                        || !model.ById.TryGetValue(command.UseCaseId, out var record))
                    {
                        continue;
                    }

                    EmitDispatchFactory(model, target, record, command, files, emittedDispatchPaths);
                }
            }
        }
    }

    /// <summary>
    ///     Appends one generated <c>{Command}Dispatch</c> factory file for every
    ///     cross-module command a job effect (<c>effects[].runs</c>,
    ///     <c>effects[].onRefusal</c>, or a top-level <c>runs</c>) dispatches, so a
    ///     generated or hand-written job handler in another module always has the
    ///     factory LS2072 names. A target that does not resolve is skipped here
    ///     because the job collect reports that failure once; a hand-written
    ///     <c>{Command}Dispatch.cs</c> beside the generated file suppresses it.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated <c>reaction-dispatch</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="emittedDispatchPaths">The dispatch factory paths already emitted in this collect pass.</param>
    private static void AddJobCrossModuleDispatchFactories(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        HashSet<string> emittedDispatchPaths)
    {
        foreach (var job in model.Records
            .Where(candidate => candidate.Type == RecordTypes.Job && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(job.Id, out _, out var module, out var jobName)
                || module is null
                || jobName.Length == 0
                || !SyncPlan.MatchesModuleFilter(module))
            {
                continue;
            }

            var rawCommands = new List<string>();

            foreach (var entry in job.Objects(RecordFields.Effects))
            {
                foreach (var verb in new[] { RecordFields.Runs, RecordFields.OnRefusal })
                {
                    var runs = SyncPlan.EntryText(entry, verb);

                    if (runs.Length > 0)
                    {
                        rawCommands.Add(runs);
                    }
                }
            }

            var topLevelRuns = SyncPlan.EntryText(job.Raw, RecordFields.Runs);

            if (topLevelRuns.Length > 0)
            {
                rawCommands.Add(topLevelRuns);
            }

            var seenCommands = new HashSet<string>(StringComparer.Ordinal);

            foreach (var raw in rawCommands)
            {
                if (!seenCommands.Add(Naming.StripFragment(raw))
                    || !ReactionDispatchRenderer.TryResolveCommand(model, target, job.Id, raw, out var command, out _)
                    || command is null
                    || command.Module.Equals(module, StringComparison.OrdinalIgnoreCase)
                    || !model.ById.TryGetValue(command.UseCaseId, out var record))
                {
                    continue;
                }

                EmitDispatchFactory(model, target, record, command, files, emittedDispatchPaths);
            }
        }
    }

    /// <summary>Appends the generated dispatch factory file for one cross-module command unless a hand-written factory suppresses it or the collect pass already emitted it.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated <c>reaction-dispatch</c> sync target.</param>
    /// <param name="record">The command use case record.</param>
    /// <param name="command">The resolved command descriptor.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="emittedDispatchPaths">The dispatch factory paths already emitted in this collect pass.</param>
    private static void EmitDispatchFactory(
        ProjectModel model,
        SyncTarget target,
        Record record,
        ReactionDispatchRenderer.ResolvedCommand command,
        List<SyncPlan.SyncedFile> files,
        HashSet<string> emittedDispatchPaths)
    {
        if (!TryCrossModuleDispatchHome(
                model,
                target,
                record,
                command,
                out var dispatchPath,
                out var inputsFolder,
                out var inputsNamespace,
                out var messagesTarget))
        {
            return;
        }

        if (!SyncPlan.CurrentOptions.BypassSuppression
            && File.Exists(Path.Combine(inputsFolder, command.MessageName + "Dispatch.cs")))
        {
            return;
        }

        if (WillUseCaseMessagesEmitDispatchFactory(model, record, command, inputsFolder))
        {
            return;
        }

        if (!emittedDispatchPaths.Add(dispatchPath))
        {
            return;
        }

        var fields = UseCaseMessagesRenderer.InputFieldsOf(record, command.MessageName);
        var typedIdSegment = SyncPlan.TypedIdSegmentOf(SyncPlan.TypedIdsPlacementOf(model, messagesTarget));
        var (tenantIdType, tenantIdNamespace) = TenantIdSpecOf(model, messagesTarget, fields, typedIdSegment);
        var rendered = UseCaseMessagesRenderer.RenderDispatchDotnet(
            command.MessageName,
            fields,
            inputsNamespace,
            messagesTarget.Namespace,
            command.RecordStyle,
            IsKeyedIdempotency(record),
            typedIdSegment,
            tenantIdType,
            tenantIdNamespace,
            model,
            IsTenantNone(record),
            messagesTarget);
        files.Add(new SyncPlan.SyncedFile(
            dispatchPath,
            DispatchTextWithCommandUsing(rendered, record, command, inputsNamespace)));
    }

    /// <summary>Returns true when an unfiltered full build also runs the <c>use-case-messages</c> collect for this public command, so that collect emits the one factory and this collect must not emit it again at the same path.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="record">The command use case record.</param>
    /// <param name="command">The resolved command descriptor.</param>
    /// <param name="inputsFolder">The Contracts Inputs folder holding the factory.</param>
    /// <returns>True when the <c>use-case-messages</c> collect emits this factory in the same build; otherwise false.</returns>
    private static bool WillUseCaseMessagesEmitDispatchFactory(
        ProjectModel model,
        Record record,
        ReactionDispatchRenderer.ResolvedCommand command,
        string inputsFolder)
    {
        if (!string.IsNullOrWhiteSpace(SyncPlan.CurrentOptions.FilterKind)
            || !IsPublicCommand(record)
            || !SyncPlan.MatchesModuleFilter(command.Module)
            || !SyncPlan.MatchesRecordFilter(command.UseCaseId)
            || !model.Config.Sync.Any(item => item.Kind == "use-case-messages" && item.Stack == "dotnet"))
        {
            return false;
        }

        if (!SyncPlan.CurrentOptions.BypassSuppression)
        {
            var messageFile = Path.Combine(inputsFolder, command.MessageName + ".cs");

            if (File.Exists(messageFile) && !SyncPlan.IsDeletedPath(messageFile))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether one command record renders public in Contracts: true when its <c>via</c> names a consuming module, otherwise false.</summary>
    /// <param name="record">The command use case record.</param>
    /// <returns>True when the command is public.</returns>
    private static bool IsPublicCommand(Record record) =>
        record.Ids(RecordFields.Via).Any(id =>
            Identifiers.TrySplit(id, out var prefix, out _, out _) && prefix == RecordTypes.Module);

    /// <summary>Adjusts one rendered dispatch factory so a command declared outside the factory namespace still resolves and keeps a legal visibility.</summary>
    /// <param name="rendered">The factory text from <see cref="UseCaseMessagesRenderer.RenderDispatchDotnet"/>.</param>
    /// <param name="record">The command use case record.</param>
    /// <param name="command">The resolved command descriptor.</param>
    /// <param name="factoryNamespace">The namespace the factory is declared in.</param>
    /// <returns>The factory text with the command namespace imported and, for a module-private command, internal visibility.</returns>
    private static string DispatchTextWithCommandUsing(
        string rendered,
        Record record,
        ReactionDispatchRenderer.ResolvedCommand command,
        string factoryNamespace)
    {
        var text = rendered;

        if (command.InputsNamespace.Length > 0
            && !string.Equals(command.InputsNamespace, factoryNamespace, StringComparison.Ordinal))
        {
            text = InsertUsingSorted(text, command.InputsNamespace);
        }

        if (!IsPublicCommand(record) && !HasDotSegment(command.InputsNamespace, "Contracts"))
        {
            text = text.Replace(
                $"public static class {command.MessageName}Dispatch",
                $"internal static class {command.MessageName}Dispatch",
                StringComparison.Ordinal);
        }

        return text;
    }

    /// <summary>Inserts one using directive into the sorted using block of one rendered factory file.</summary>
    /// <param name="rendered">The rendered file text with LF line endings.</param>
    /// <param name="usingNamespace">The namespace to import.</param>
    /// <returns>The file text with the new using in ordinal order among the existing usings.</returns>
    private static string InsertUsingSorted(string rendered, string usingNamespace)
    {
        var lines = rendered.Split('\n').ToList();
        var namespaceIndex = lines.FindIndex(line => line.StartsWith("namespace ", StringComparison.Ordinal));

        if (namespaceIndex < 0)
        {
            return rendered;
        }

        var usingLine = $"using {usingNamespace};";
        var insertAt = namespaceIndex;

        for (var index = 0; index < namespaceIndex; index++)
        {
            if (lines[index].StartsWith("using ", StringComparison.Ordinal)
                && string.CompareOrdinal(lines[index], usingLine) > 0)
            {
                insertAt = index;
                break;
            }
        }

        if (insertAt == namespaceIndex)
        {
            insertAt = namespaceIndex - 1;

            while (insertAt >= 0 && lines[insertAt].Length == 0)
            {
                insertAt--;
            }

            insertAt++;
        }

        lines.Insert(insertAt, usingLine);
        return string.Join("\n", lines);
    }

    /// <summary>Returns true when the dotted namespace contains the exact segment; otherwise false.</summary>
    /// <param name="dotted">The dotted namespace string.</param>
    /// <param name="segment">The segment name.</param>
    /// <returns>True when present.</returns>
    private static bool HasDotSegment(string dotted, string segment)
    {
        foreach (var part in dotted.Split('.'))
        {
            if (part.Equals(segment, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Resolves the Contracts dispatch factory path, folder, and namespace of one cross-module command.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated <c>reaction-dispatch</c> sync target.</param>
    /// <param name="record">The command use case record.</param>
    /// <param name="command">The resolved command descriptor.</param>
    /// <param name="dispatchPath">The generated factory file path on success.</param>
    /// <param name="inputsFolder">The Contracts Inputs folder holding the factory on success.</param>
    /// <param name="inputsNamespace">The Contracts Inputs namespace of the factory on success.</param>
    /// <param name="messagesTarget">The effective use-case-messages target on success.</param>
    /// <returns>True when the home resolved; otherwise false.</returns>
    private static bool TryCrossModuleDispatchHome(
        ProjectModel model,
        SyncTarget target,
        Record record,
        ReactionDispatchRenderer.ResolvedCommand command,
        out string dispatchPath,
        out string inputsFolder,
        out string inputsNamespace,
        out SyncTarget messagesTarget)
    {
        dispatchPath = string.Empty;
        inputsFolder = string.Empty;
        inputsNamespace = string.Empty;
        messagesTarget = target;

        if (!Identifiers.TrySplit(command.UseCaseId, out _, out var module, out var useCaseName)
            || module is null
            || useCaseName.Length == 0)
        {
            return false;
        }

        messagesTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "use-case-messages" && item.Stack == "dotnet")
            ?? target;
        var stem = Naming.Pascal(useCaseName);
        var segment = AggregateSegmentOf(model, record) ?? "Module";
        var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, messagesTarget, module);
        var contractsRoot = SyncPlan.ResolveContractsFolder(moduleFolder);
        inputsFolder = Path.Combine(contractsRoot, segment, stem, "Inputs");
        inputsNamespace = ContractsInputsNamespaceOf(messagesTarget, module, segment, stem, command);
        dispatchPath = Path.Combine(inputsFolder, command.MessageName + "Dispatch.generated.cs");
        return true;
    }

    /// <summary>Resolves the Contracts Inputs namespace of one dispatch factory, preferring a declared Contracts namespace beside the command type.</summary>
    /// <param name="messagesTarget">The effective use-case-messages target.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="segment">The aggregate folder segment, or <c>Module</c>.</param>
    /// <param name="stem">The PascalCase use case stem.</param>
    /// <param name="command">The resolved command descriptor.</param>
    /// <returns>The Contracts Inputs namespace holding the factory.</returns>
    private static string ContractsInputsNamespaceOf(
        SyncTarget messagesTarget,
        string module,
        string segment,
        string stem,
        ReactionDispatchRenderer.ResolvedCommand command)
    {
        var segments = command.InputsNamespace.Split('.');

        for (var index = 1; index < segments.Length; index++)
        {
            if (segments[index].Equals("Contracts", StringComparison.Ordinal))
            {
                return command.InputsNamespace;
            }
        }

        var moduleNamespace = SyncNaming.ResolveModule(messagesTarget.Namespace, module);
        return $"{moduleNamespace}.Contracts.{segment}.{stem}.Inputs";
    }

    /// <summary>The plural PascalCase folder segment of the aggregate holding one use case, or null for a module-level use case.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="record">The command use case record.</param>
    /// <returns>The aggregate segment, or null.</returns>
    private static string? AggregateSegmentOf(ProjectModel model, Record record)
    {
        var aggregate = UseCaseQueries.AggregateOf(model, record);

        return aggregate is not null
            && Identifiers.TrySplit(aggregate.Id, out _, out _, out var holder)
            && holder.Length > 0
                ? Naming.PluralPascal(holder)
                : null;
    }

    /// <summary>Whether a command record declares keyed idempotency (<c>mode: key</c>).</summary>
    /// <param name="record">The command use case record.</param>
    /// <returns>True when the command declares keyed idempotency.</returns>
    private static bool IsKeyedIdempotency(Record record) =>
        record.Raw.ValueKind == JsonValueKind.Object
        && record.Raw.TryGetProperty(RecordFields.Idempotency, out var idempotency)
        && idempotency.ValueKind == JsonValueKind.Object
        && idempotency.TryGetProperty(RecordFields.Mode, out var mode)
        && mode.ValueKind == JsonValueKind.String
        && mode.GetString() == "key";

    /// <summary>Whether a command record explicitly declares <c>access.tenant: none</c>.</summary>
    /// <param name="record">The command use case record.</param>
    /// <returns>True when <c>access.tenant</c> is <c>none</c>.</returns>
    private static bool IsTenantNone(Record record) =>
        record.Raw.ValueKind == JsonValueKind.Object
        && record.Raw.TryGetProperty(RecordFields.Access, out var access)
        && access.ValueKind == JsonValueKind.Object
        && access.TryGetProperty("tenant", out var tenant)
        && tenant.ValueKind == JsonValueKind.String
        && tenant.GetString() == "none";

    /// <summary>Resolves the tenant identifier parameter type and optional Contracts namespace for one generated dispatch factory.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The active sync target.</param>
    /// <param name="fields">The command input fields.</param>
    /// <param name="typedIdSegment">The resolved typed-ID namespace segment (<c>Contracts</c> or <c>Domain</c>).</param>
    /// <returns>The C# type name (<c>TenantId</c> or <c>Guid</c>) and the optional using namespace for <c>TenantId</c>.</returns>
    private static (string TypeName, string? Namespace) TenantIdSpecOf(
        ProjectModel model,
        SyncTarget target,
        IReadOnlyList<UseCaseMessagesRenderer.MessageField> fields,
        string typedIdSegment)
    {
        if (typedIdSegment != "Contracts")
        {
            return ("Guid", null);
        }

        foreach (var field in fields)
        {
            if (SyncNaming.TrySplitAggregateIdentifies(field.Identifies, out var fieldModule, out var fieldAggregate)
                && fieldAggregate == "tenant"
                && fieldModule is { Length: > 0 })
            {
                return ("TenantId", KernelTenantNamespaceOf(model) ?? SyncPlan.TypedIdNamespaceOf(model, target, fieldModule, "tenant"));
            }
        }

        var tenantAggregate = model.Records
            .Where(candidate => candidate.Type == RecordTypes.Aggregate && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal)
            .FirstOrDefault(candidate =>
                Identifiers.TrySplit(candidate.Id, out _, out _, out var aggName) && aggName == "tenant");

        if (tenantAggregate is not null
            && Identifiers.TrySplit(tenantAggregate.Id, out _, out var home, out _))
        {
            var ownerModule = home is { Length: > 0 } ? home : tenantAggregate.Module;

            if (ownerModule is { Length: > 0 })
            {
                return ("TenantId", KernelTenantNamespaceOf(model) ?? SyncPlan.TypedIdNamespaceOf(model, target, ownerModule, "tenant"));
            }
        }

        return ("Guid", null);
    }

    /// <summary>The Kernel namespace declaring the tenant identifier type, or null when the Kernel declares none.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The Kernel namespace of <c>TenantId</c>, or null.</returns>
    private static string? KernelTenantNamespaceOf(ProjectModel model) =>
        PlatformTypeLocator.ResolveKernelTypeNamespace(model, "TenantId") is { Length: > 0 } kernelNamespace
            ? kernelNamespace
            : null;

    /// <summary>Renders the generated sealed process state record.</summary>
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
            lines.Add($"internal sealed record {spec.Stem}ProcessState;");
        }
        else
        {
            lines.Add($"internal sealed record {spec.Stem}ProcessState(");

            for (var index = 0; index < spec.StateFields.Count; index++)
            {
                var field = spec.StateFields[index];
                var suffix = index + 1 < spec.StateFields.Count ? "," : ");";
                lines.Add($"    {field.CSharpType} {field.PropertyName}{suffix}");
            }
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the generated sealed process orchestrator class.</summary>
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
        lines.Add($"internal sealed class {orchestratorName} : ISagaOrchestrator<{stateName}, {spec.Trigger.EventType}>");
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
