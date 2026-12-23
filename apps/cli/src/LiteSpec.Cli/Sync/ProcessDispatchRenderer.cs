using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Scaffold;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders continuous dispatch code for process orchestrators from the records: one
///     <c>internal sealed record {Stem}ProcessState</c> and one
///     <c>internal sealed class {Stem}ProcessOrchestrator</c> under
///     <c>Application/Processes/{Stem}/</c> carrying <c>Steps</c>, <c>after</c> waits,
///     <c>onHeld.retryAfter</c>, tenant-bearing <c>CorrelationKey</c>, and
///     <c>completesWith</c>. A step declaring <c>compensatedBy</c> renders a compensation
///     method sending the compensating command behind <c>CompensateWithAsync</c>; a trigger
///     naming an integration event binds the saga to its contract event type in Contracts;
///     and a step declaring <c>fromOutcome</c> mappings captures the named earlier outcome
///     fields into the process state and builds its command from them. The orchestrator
///     carries a public parameterless constructor and a slash-free <c>SagaDefinitionId</c>.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ProcessDispatchRenderer
{
    /// <summary>One ordered step of a process orchestrator.</summary>
    /// <param name="Id">The step key as written in YAML.</param>
    /// <param name="MethodName">The private C# method name executing this step.</param>
    /// <param name="Dispatch">The mapped command dispatch for this step.</param>
    /// <param name="After">The step keys this step waits for, in record order.</param>
    /// <param name="Compensation">The mapped compensating command dispatch declared by <c>compensatedBy</c>, or null.</param>
    public sealed record ProcessStepSpec(
        string Id,
        string MethodName,
        ReactionDispatchRenderer.MappedDispatch Dispatch,
        IReadOnlyList<string> After,
        ReactionDispatchRenderer.MappedDispatch? Compensation = null);

    /// <summary>One constructor parameter or settable property of one command declaration found in source.</summary>
    /// <param name="TypeText">The parameter or property type text exactly as the declaration writes it.</param>
    /// <param name="Name">The parameter or property name exactly as the declaration writes it.</param>
    private sealed record CommandParameter(string TypeText, string Name);

    /// <summary>One using alias directive of one command declaration found in source.</summary>
    /// <param name="Name">The alias name.</param>
    /// <param name="Target">The aliased type or namespace text.</param>
    private sealed record CommandUsingAlias(string Name, string Target);

    /// <summary>One command declaration found in source: its constructor parameters or settable properties, its using directives, and every type name its file declares.</summary>
    /// <param name="FilePath">The absolute path of the declaring file.</param>
    /// <param name="IsGenerated">Whether the declaring file is a generated file.</param>
    /// <param name="Rank">The candidate priority: 0 for a hand-written file, 1 for a file synced in this build, and 2 for a generated file on disk.</param>
    /// <param name="ConstructorParameters">The chosen constructor parameters in declaration order, or none for an init-properties declaration.</param>
    /// <param name="InitProperties">The settable properties in declaration order, used when the declaration carries no constructor parameters.</param>
    /// <param name="UsingNamespaces">The plain using namespaces the declaring file writes, in file order.</param>
    /// <param name="Aliases">The using alias directives the declaring file writes.</param>
    /// <param name="DeclaredTypeNames">Every type name the declaring file declares, nested types included.</param>
    private sealed record CommandDeclaration(
        string FilePath,
        bool IsGenerated,
        int Rank,
        IReadOnlyList<CommandParameter> ConstructorParameters,
        IReadOnlyList<CommandParameter> InitProperties,
        IReadOnlyList<string> UsingNamespaces,
        IReadOnlyList<CommandUsingAlias> Aliases,
        IReadOnlyList<string> DeclaredTypeNames);

    /// <summary>Per-model cache of indexed C# source file paths and declared type names under each scanned root directory.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, ConcurrentDictionary<string, RootTypeFileIndex>> RootTypeFileCache = new();

    /// <summary>Cached C# file index under one scanned directory root, avoiding repeated recursive walks and re-parsing of shared typed identifier files across dispatch factories.</summary>
    /// <param name="FilesByFileName">File paths keyed case-insensitively by file name.</param>
    /// <param name="TypedIdFiles">Paths of per-aggregate typed identifier files (<c>{Plural}/{Pascal}Id.generated.cs</c> and hand-written <c>*Id.cs</c>), legacy combined <c>Generated/TypedIds.generated.cs</c> and <c>TypedIds.cs</c> files, with their parsed top-level type names.</param>
    private sealed record RootTypeFileIndex(
        Dictionary<string, List<string>> FilesByFileName,
        List<(string Path, HashSet<string> TypeNames)> TypedIdFiles);

    /// <summary>The simple type names that need no declaration lookup when a Contracts dispatch factory names them: framework primitives, framework values, and generic wrappers.</summary>
    private static readonly HashSet<string> FrameworkTypeNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "bool", "Boolean", "byte", "Byte", "char", "Char", "DateOnly", "DateTime", "DateTimeOffset", "decimal", "Decimal",
        "double", "Double", "dynamic", "float", "Guid", "int", "Int16", "Int32", "Int64", "long", "nint", "nuint",
        "object", "Object", "sbyte", "SByte", "short", "Single", "string", "String", "TimeOnly", "TimeSpan", "uint",
        "UInt16", "UInt32", "UInt64", "ulong", "ushort", "Uri", "Version", "void",
        "Action", "Dictionary", "Func", "HashSet", "ICollection", "IDictionary", "IEnumerable", "IReadOnlyCollection",
        "IReadOnlyDictionary", "IReadOnlyList", "ISet", "List", "Nullable", "Queue", "Stack", "Task", "ValueTask",
    };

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

            AddProcessRecordCrossModuleDispatchFactories(model, target, process, module, files, emittedDispatchPaths, errors);

            if (!TryBuildSpec(model, target, process, module, processName, out var spec, errors) || spec is null)
            {
                continue;
            }

            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var dir = Path.Combine(moduleFolder, "Application", "Processes", spec.Stem);
            var stateName = SyncNaming.JoinPascalNames(spec.Stem, "ProcessState");
            var orchestratorName = SyncNaming.JoinPascalNames(spec.Stem, "ProcessOrchestrator");

            var bypass = SyncPlan.CurrentOptions.BypassSuppression;
            var stateFile = Path.Combine(dir, stateName + ".cs");
            var statePath = Path.Combine(dir, stateName + ".generated.cs");

            if (ReactionDispatchRenderer.HandWrittenTypeOverrides(stateFile, stateName, []) && !bypass)
            {
                RecordSuppressedAudit(model, target.Kind, module, process.Id, statePath, stateFile, "non-partial-type", $"Hand-written {stateName} suppresses the generated process state.");
            }
            else
            {
                files.Add(new SyncPlan.SyncedFile(statePath, RenderStateDotnet(spec)));
            }

            var orchestratorFile = Path.Combine(dir, orchestratorName + ".cs");
            var orchestratorPath = Path.Combine(dir, orchestratorName + ".generated.cs");

            if (ReactionDispatchRenderer.HandWrittenTypeOverrides(
                    orchestratorFile,
                    orchestratorName,
                    ["Steps", "CompleteAsync", "CorrelationKey", "CreateInitialState"]) && !bypass)
            {
                RecordSuppressedAudit(model, target.Kind, module, process.Id, orchestratorPath, orchestratorFile, "non-partial-type", $"Hand-written {orchestratorName} suppresses the generated process orchestrator.");
            }
            else
            {
                files.Add(new SyncPlan.SyncedFile(orchestratorPath, RenderOrchestratorDotnet(spec)));
            }

            AddCrossModuleDispatchFactories(model, target, spec, files, emittedDispatchPaths, errors);
        }

        AddReactionCrossModuleDispatchFactories(model, target, files, emittedDispatchPaths, errors);
        AddJobCrossModuleDispatchFactories(model, target, files, emittedDispatchPaths, errors);
        AddViaCrossModuleDispatchFactories(model, target, files, emittedDispatchPaths, errors);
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
    /// <param name="errors">The error list to append skipped dispatch factory warnings to.</param>
    private static void AddCrossModuleDispatchFactories(
        ProjectModel model,
        SyncTarget target,
        ProcessSpec spec,
        List<SyncPlan.SyncedFile> files,
        HashSet<string> emittedDispatchPaths,
        List<string> errors)
    {
        var seenCommands = new HashSet<string>(StringComparer.Ordinal);

        foreach (var command in spec.Steps.Select(step => step.Dispatch.Command)
            .Concat(spec.Steps.Where(step => step.Compensation is not null).Select(step => step.Compensation!.Command))
            .Append(spec.CompletesWith.Command))
        {
            if (command.Module.Equals(spec.Module, StringComparison.OrdinalIgnoreCase)
                || !seenCommands.Add(command.UseCaseId)
                || !model.ById.TryGetValue(command.UseCaseId, out var record))
            {
                continue;
            }

            EmitDispatchFactory(model, target, record, command, files, emittedDispatchPaths, errors);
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
    /// <param name="errors">The error list to append skipped dispatch factory warnings to.</param>
    private static void AddProcessRecordCrossModuleDispatchFactories(
        ProjectModel model,
        SyncTarget target,
        Record process,
        string module,
        List<SyncPlan.SyncedFile> files,
        HashSet<string> emittedDispatchPaths,
        List<string> errors)
    {
        var rawCommands = new List<string>();

        foreach (var entry in process.Objects(RecordFields.Steps))
        {
            var runs = SyncPlan.EntryText(entry, RecordFields.Runs);

            if (runs.Length > 0)
            {
                rawCommands.Add(runs);
            }

            var compensatedBy = SyncPlan.EntryText(entry, RecordFields.CompensatedBy);

            if (compensatedBy.Length > 0)
            {
                rawCommands.Add(compensatedBy);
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

            EmitDispatchFactory(model, target, record, command, files, emittedDispatchPaths, errors);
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
    /// <param name="errors">The error list to append skipped dispatch factory warnings to.</param>
    private static void AddReactionCrossModuleDispatchFactories(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        HashSet<string> emittedDispatchPaths,
        List<string> errors)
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

                    EmitDispatchFactory(model, target, record, command, files, emittedDispatchPaths, errors);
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
    /// <param name="errors">The error list to append skipped dispatch factory warnings to.</param>
    private static void AddJobCrossModuleDispatchFactories(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        HashSet<string> emittedDispatchPaths,
        List<string> errors)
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

                EmitDispatchFactory(model, target, record, command, files, emittedDispatchPaths, errors);
            }
        }
    }

    /// <summary>
    ///     Appends one generated <c>{Command}Dispatch</c> factory file for every command
    ///     use case declaring another module in <c>via</c>, so hand-written cross-module
    ///     orchestrators and handlers calling that command always have the factory LS2072
    ///     names even when the command itself is hand-written in Contracts.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated <c>reaction-dispatch</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="emittedDispatchPaths">The dispatch factory paths already emitted in this collect pass.</param>
    /// <param name="errors">The error list to append skipped dispatch factory warnings to.</param>
    private static void AddViaCrossModuleDispatchFactories(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        HashSet<string> emittedDispatchPaths,
        List<string> errors)
    {
        foreach (var record in model.Records
            .Where(candidate => candidate.Type == RecordTypes.UseCase
                && !candidate.Derived
                && string.Equals(candidate.Field(RecordFields.Kind), "command", StringComparison.Ordinal))
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out var module, out var useCaseName)
                || module is null
                || useCaseName.Length == 0
                || !SyncPlan.MatchesModuleFilter(module))
            {
                continue;
            }

            var hasOtherModuleVia = record.Ids(RecordFields.Via).Any(via =>
                via.StartsWith("module/", StringComparison.Ordinal)
                && !string.Equals(via["module/".Length..], module, StringComparison.OrdinalIgnoreCase));

            if (!hasOtherModuleVia
                || !ReactionDispatchRenderer.TryResolveCommand(model, target, record.Id, record.Id, out var command, out _)
                || command is null)
            {
                continue;
            }

            EmitDispatchFactory(model, target, record, command, files, emittedDispatchPaths, errors);
        }
    }

    /// <summary>Appends the generated dispatch factory file for one cross-module command unless a hand-written factory suppresses it or the collect pass already emitted it. The factory mirrors the constructor the command declaration in source actually carries, including derived parameters the record inputs omit, and carries the using directives that declaration writes; a command in a separate Contracts project whose parameter type is unreachable there skips the factory with a warning instead of emitting uncompilable code.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated <c>reaction-dispatch</c> sync target.</param>
    /// <param name="record">The command use case record.</param>
    /// <param name="command">The resolved command descriptor.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="emittedDispatchPaths">The dispatch factory paths already emitted in this collect pass.</param>
    /// <param name="errors">The error list to append skipped dispatch factory warnings to.</param>
    private static void EmitDispatchFactory(
        ProjectModel model,
        SyncTarget target,
        Record record,
        ReactionDispatchRenderer.ResolvedCommand command,
        List<SyncPlan.SyncedFile> files,
        HashSet<string> emittedDispatchPaths,
        List<string> errors)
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

        var handDispatchFile = Path.Combine(inputsFolder, command.MessageName + "Dispatch.cs");

        if (HandWrittenDispatchSuppressorOf(handDispatchFile, command.MessageName + "Dispatch") is { } dispatchSuppressor
            && !SyncPlan.CurrentOptions.BypassSuppression)
        {
            RecordSuppressedAudit(model, target.Kind, command.Module, command.UseCaseId, dispatchPath, dispatchSuppressor.Path, dispatchSuppressor.Trigger, $"Hand-written {command.MessageName}Dispatch suppresses the generated dispatch factory.");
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

        var declaration = LocateCommandDeclaration(model, messagesTarget, record, command, files);
        var (fields, recordStyle) = DispatchFieldsOf(record, command, declaration);
        var typedIdSegment = SyncPlan.TypedIdSegmentOf(SyncPlan.TypedIdsPlacementOf(model, messagesTarget));

        if (declaration is not null
            && UnreachableParameterTypeOf(model, messagesTarget, record, command, declaration, dispatchPath, files, typedIdSegment) is { Length: > 0 } unreachableType)
        {
            var warning = $"Command dispatch factory '{command.MessageName}Dispatch' was skipped because parameter type '{unreachableType}' of '{command.MessageName}' ({command.UseCaseId}) is not reachable from the Contracts project; declare the type in Contracts or Kernel, then run sync again.";
            errors.Add(warning);
            SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
                target.Kind,
                command.Module,
                command.UseCaseId,
                RelativePathOf(model, dispatchPath),
                "shape-refused",
                declaration.FilePath.Length > 0 ? RelativePathOf(model, declaration.FilePath) : null,
                "shape-gate",
                warning));
            return;
        }

        var (tenantIdType, tenantIdNamespace) = TenantIdSpecOf(model, messagesTarget, fields, typedIdSegment);
        var rendered = UseCaseMessagesRenderer.RenderDispatchDotnet(
            command.MessageName,
            fields,
            inputsNamespace,
            messagesTarget.Namespace,
            recordStyle,
            IsKeyedIdempotency(record),
            typedIdSegment,
            tenantIdType,
            tenantIdNamespace,
            model,
            IsTenantNone(record),
            messagesTarget);
        files.Add(new SyncPlan.SyncedFile(
            dispatchPath,
            DispatchTextWithCommandUsing(rendered, record, command, inputsNamespace, declaration)));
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

    /// <summary>Adjusts one rendered dispatch factory so a command declared outside the factory namespace still resolves, every using directive the command declaration writes is carried into the factory, and the factory keeps a legal visibility.</summary>
    /// <param name="rendered">The factory text from <see cref="UseCaseMessagesRenderer.RenderDispatchDotnet"/>.</param>
    /// <param name="record">The command use case record.</param>
    /// <param name="command">The resolved command descriptor.</param>
    /// <param name="factoryNamespace">The namespace the factory is declared in.</param>
    /// <param name="declaration">The command declaration found in source, or null when none was found.</param>
    /// <returns>The factory text with the command and declaration usings imported and, for a module-private command, internal visibility.</returns>
    private static string DispatchTextWithCommandUsing(
        string rendered,
        Record record,
        ReactionDispatchRenderer.ResolvedCommand command,
        string factoryNamespace,
        CommandDeclaration? declaration)
    {
        var text = rendered;

        if (command.InputsNamespace.Length > 0
            && !string.Equals(command.InputsNamespace, factoryNamespace, StringComparison.Ordinal))
        {
            text = InsertUsingSorted(text, $"using {command.InputsNamespace};");
        }

        if (declaration is not null)
        {
            foreach (var usingNamespace in declaration.UsingNamespaces)
            {
                if (!string.Equals(usingNamespace, factoryNamespace, StringComparison.Ordinal))
                {
                    text = InsertUsingSorted(text, $"using {usingNamespace};");
                }
            }

            var parameterTypes = declaration.ConstructorParameters
                .Concat(declaration.InitProperties)
                .Select(parameter => parameter.TypeText)
                .ToList();

            foreach (var alias in declaration.Aliases)
            {
                if (parameterTypes.Any(typeText => TypeTextHoldsToken(typeText, alias.Name)))
                {
                    text = InsertUsingSorted(text, $"using {alias.Name} = {alias.Target};");
                }
            }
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

    /// <summary>Inserts one using directive line into the sorted using block of one rendered factory file, unless the line is already present.</summary>
    /// <param name="rendered">The rendered file text with LF line endings.</param>
    /// <param name="usingLine">The full using directive line to import, ending with a semicolon.</param>
    /// <returns>The file text with the new using in ordinal order among the existing usings.</returns>
    private static string InsertUsingSorted(string rendered, string usingLine)
    {
        var lines = rendered.Split('\n').ToList();

        if (lines.Contains(usingLine, StringComparer.Ordinal))
        {
            return rendered;
        }

        var namespaceIndex = lines.FindIndex(line => line.StartsWith("namespace ", StringComparison.Ordinal));

        if (namespaceIndex < 0)
        {
            return rendered;
        }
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

    /// <summary>Locates the declaration of one command in source: a hand-written or generated file in a candidate Inputs folder, a file synced in this build, or a model source tree under the module or Contracts folder. Hand-written declarations win, then synced files, then generated files; among those, the first declaration carrying constructor parameters wins, then the first carrying settable properties.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="messagesTarget">The effective use-case-messages target.</param>
    /// <param name="record">The command use case record.</param>
    /// <param name="command">The resolved command descriptor.</param>
    /// <param name="files">The files synced so far in this collect pass.</param>
    /// <returns>The chosen command declaration, or null when no declaration exists in source.</returns>
    private static CommandDeclaration? LocateCommandDeclaration(
        ProjectModel model,
        SyncTarget messagesTarget,
        Record record,
        ReactionDispatchRenderer.ResolvedCommand command,
        List<SyncPlan.SyncedFile> files)
    {
        var candidates = new List<CommandDeclaration>();
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, messagesTarget, command.Module);
        var contractsFolder = SyncPlan.ResolveContractsFolder(moduleFolder);
        var segment = AggregateSegmentOf(model, record) ?? "Module";
        var stem = CommandStemOf(command);

        string[] folders =
        [
            SyncPlan.ResolveCaseInsensitivePath(contractsFolder, segment, stem, "Inputs"),
            Path.Combine(contractsFolder, segment, stem, "Inputs"),
            Path.Combine(contractsFolder, "Module", stem, "Inputs"),
            SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Application", "UseCases", segment, stem, "Inputs"),
            Path.Combine(moduleFolder, "Application", "UseCases", segment, stem, "Inputs"),
            Path.Combine(moduleFolder, "Application", "UseCases", "Module", stem, "Inputs"),
            Path.Combine(moduleFolder, "Contracts", segment, stem, "Inputs"),
            Path.Combine(moduleFolder, "Contracts", "Module", stem, "Inputs"),
        ];

        foreach (var folder in folders.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            AddDiskCandidates(folder, command.MessageName, candidates, seenPaths);
        }

        foreach (var file in files)
        {
            var name = Path.GetFileName(file.AbsolutePath);

            if (!string.Equals(name, command.MessageName + ".cs", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(name, command.MessageName + ".generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var full = Path.GetFullPath(file.AbsolutePath);

            if (!seenPaths.Add(full))
            {
                continue;
            }

            var parsed = ParseCommandDeclaration(full, file.Content, command.MessageName, name.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase), 1);

            if (parsed is not null)
            {
                candidates.Add(parsed);
            }
        }

        var roots = new[] { moduleFolder, contractsFolder }
            .Select(folder => Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var (normalized, tree) in SyncPlan.GetNormalizedSourceTrees(model).SortedEntries)
        {
            var name = Path.GetFileName(normalized);

            if ((!string.Equals(name, command.MessageName + ".cs", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(name, command.MessageName + ".generated.cs", StringComparison.OrdinalIgnoreCase))
                || !roots.Any(root => normalized.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                || SyncPlan.IsDeletedPath(normalized)
                || !seenPaths.Add(normalized)
                || tree.GetRoot() is not CompilationUnitSyntax compilationUnit)
            {
                continue;
            }

            var parsed = ParseCommandDeclaration(normalized, compilationUnit, command.MessageName, name.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase), name.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase) ? 2 : 0);

            if (parsed is not null)
            {
                candidates.Add(parsed);
            }
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        var ordered = candidates
            .OrderBy(candidate => candidate.Rank)
            .ThenBy(candidate => candidate.FilePath, StringComparer.Ordinal)
            .ToList();

        return ordered.FirstOrDefault(candidate => candidate.ConstructorParameters.Count > 0)
            ?? ordered.FirstOrDefault(candidate => candidate.InitProperties.Count > 0)
            ?? ordered[0];
    }

    /// <summary>Appends the hand-written and generated command files of one Inputs folder to the declaration candidates.</summary>
    /// <param name="folder">The candidate Inputs folder.</param>
    /// <param name="messageName">The command type name.</param>
    /// <param name="candidates">The declaration candidates to append to.</param>
    /// <param name="seenPaths">The declaration file paths already considered.</param>
    private static void AddDiskCandidates(
        string folder,
        string messageName,
        List<CommandDeclaration> candidates,
        HashSet<string> seenPaths)
    {
        var found = new List<string>();

        foreach (var name in new[] { messageName + ".cs", messageName + ".generated.cs" })
        {
            var path = Path.Combine(folder, name);

            if (File.Exists(path))
            {
                found.Add(path);
            }
        }

        if (Directory.Exists(folder))
        {
            try
            {
                foreach (var path in Directory.EnumerateFiles(folder, "*.cs", SearchOption.TopDirectoryOnly).OrderBy(path => path, StringComparer.Ordinal))
                {
                    var name = Path.GetFileName(path);

                    if ((string.Equals(name, messageName + ".cs", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(name, messageName + ".generated.cs", StringComparison.OrdinalIgnoreCase))
                        && !found.Contains(path, StringComparer.OrdinalIgnoreCase))
                    {
                        found.Add(path);
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Ignore unreadable folders; the exact-name probes above already ran.
            }
        }

        foreach (var file in found.OrderBy(path => path, StringComparer.Ordinal))
        {
            var full = Path.GetFullPath(file);

            if (!seenPaths.Add(full) || SyncPlan.IsDeletedPath(full))
            {
                continue;
            }

            string text;

            try
            {
                text = File.ReadAllText(full);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            var isGenerated = Path.GetFileName(full).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase);
            var parsed = ParseCommandDeclaration(full, text, messageName, isGenerated, isGenerated ? 2 : 0);

            if (parsed is not null)
            {
                candidates.Add(parsed);
            }
        }
    }

    /// <summary>The PascalCase use case stem of one resolved command, falling back to the message name without its Command suffix.</summary>
    /// <param name="command">The resolved command descriptor.</param>
    /// <returns>The command stem.</returns>
    private static string CommandStemOf(ReactionDispatchRenderer.ResolvedCommand command)
    {
        if (Identifiers.TrySplit(command.UseCaseId, out _, out _, out var useCaseName) && useCaseName.Length > 0)
        {
            return Naming.Pascal(useCaseName);
        }

        return command.MessageName.EndsWith("Command", StringComparison.Ordinal)
            ? command.MessageName[..^"Command".Length]
            : command.MessageName;
    }

    /// <summary>Parses one command declaration from its file text with Roslyn syntax: its constructor parameters, its settable properties, its using directives, and every type name the file declares.</summary>
    /// <param name="filePath">The absolute path of the declaring file.</param>
    /// <param name="text">The declaring file text.</param>
    /// <param name="messageName">The command type name to find.</param>
    /// <param name="isGenerated">Whether the declaring file is a generated file.</param>
    /// <param name="rank">The candidate priority of the file.</param>
    /// <returns>The parsed declaration, or null when the file declares no such type.</returns>
    private static CommandDeclaration? ParseCommandDeclaration(
        string filePath,
        string text,
        string messageName,
        bool isGenerated,
        int rank) =>
        ParseCommandDeclaration(filePath, CSharpSyntaxTree.ParseText(text, path: filePath).GetCompilationUnitRoot(), messageName, isGenerated, rank);

    /// <summary>Parses one command declaration from its compilation unit syntax.</summary>
    /// <param name="filePath">The absolute path of the declaring file.</param>
    /// <param name="root">The compilation unit of the declaring file.</param>
    /// <param name="messageName">The command type name to find.</param>
    /// <param name="isGenerated">Whether the declaring file is a generated file.</param>
    /// <param name="rank">The candidate priority of the file.</param>
    /// <returns>The parsed declaration, or null when the file declares no such type.</returns>
    private static CommandDeclaration? ParseCommandDeclaration(
        string filePath,
        CompilationUnitSyntax root,
        string messageName,
        bool isGenerated,
        int rank)
    {
        var target = root.DescendantNodes().OfType<TypeDeclarationSyntax>()
                .Where(declaration => declaration.Parent is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax)
                .FirstOrDefault(declaration => string.Equals(declaration.Identifier.ValueText, messageName, StringComparison.Ordinal))
            ?? root.DescendantNodes().OfType<TypeDeclarationSyntax>()
                .Where(declaration => declaration.Parent is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax)
                .FirstOrDefault(declaration => string.Equals(declaration.Identifier.ValueText, messageName, StringComparison.OrdinalIgnoreCase));

        if (target is null)
        {
            return null;
        }

        var usingNamespaces = new List<string>();
        var aliases = new List<CommandUsingAlias>();

        foreach (var directive in root.DescendantNodes().OfType<UsingDirectiveSyntax>())
        {
            if (directive.Parent is not (CompilationUnitSyntax or BaseNamespaceDeclarationSyntax)
                || !directive.GlobalKeyword.IsKind(SyntaxKind.None)
                || !directive.StaticKeyword.IsKind(SyntaxKind.None))
            {
                continue;
            }

            if (directive.Name is not { } directiveName)
            {
                continue;
            }

            if (directive.Alias is not null)
            {
                aliases.Add(new CommandUsingAlias(directive.Alias.Name.Identifier.ValueText, directiveName.ToString().Trim()));
            }
            else
            {
                usingNamespaces.Add(directiveName.ToString().Trim());
            }
        }

        var declaredTypeNames = root.DescendantNodes().OfType<TypeDeclarationSyntax>()
            .Select(declaration => declaration.Identifier.ValueText)
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var constructorParameters = ConstructorParametersOf(target);
        var initProperties = constructorParameters.Count == 0 ? InitPropertiesOf(target) : [];

        return new CommandDeclaration(
            filePath,
            isGenerated,
            rank,
            constructorParameters,
            initProperties,
            usingNamespaces,
            aliases,
            declaredTypeNames);
    }

    /// <summary>Reads the constructor parameters one command declaration actually carries: the widest accessible explicit constructor when it carries parameters, otherwise the record primary constructor parameters.</summary>
    /// <param name="target">The command type declaration.</param>
    /// <returns>The constructor parameters in declaration order.</returns>
    private static List<CommandParameter> ConstructorParametersOf(TypeDeclarationSyntax target)
    {
        var explicitConstructors = target.Members.OfType<ConstructorDeclarationSyntax>()
            .Where(constructor => !constructor.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword)))
            .Where(constructor => !constructor.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PrivateKeyword))
                && !constructor.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.ProtectedKeyword)
                    && !constructor.Modifiers.Any(other => other.IsKind(SyntaxKind.InternalKeyword))))
            .ToList();
        var chosen = explicitConstructors
            .OrderByDescending(constructor => constructor.ParameterList.Parameters.Count)
            .FirstOrDefault();

        if (chosen is not null && chosen.ParameterList.Parameters.Count > 0)
        {
            return ParametersOf(chosen.ParameterList.Parameters);
        }

        var primary = target switch
        {
            RecordDeclarationSyntax record => record.ParameterList?.Parameters,
            ClassDeclarationSyntax declaration => declaration.ParameterList?.Parameters,
            _ => null,
        };

        if (primary is { } primaryParameters && primaryParameters.Count > 0)
        {
            return ParametersOf(primaryParameters);
        }

        return [];
    }

    /// <summary>Reads the settable properties of one init-properties command declaration in declaration order.</summary>
    /// <param name="target">The command type declaration.</param>
    /// <returns>The settable properties in declaration order.</returns>
    private static List<CommandParameter> InitPropertiesOf(TypeDeclarationSyntax target)
    {
        var properties = new List<CommandParameter>();

        foreach (var property in target.Members.OfType<PropertyDeclarationSyntax>())
        {
            var hasSetOrInit = property.AccessorList is { Accessors: var accessors }
                && accessors.Any(accessor => accessor.IsKind(SyntaxKind.InitAccessorDeclaration) || accessor.IsKind(SyntaxKind.SetAccessorDeclaration));

            if (property.Identifier.IsMissing
                || property.ExplicitInterfaceSpecifier is not null
                || property.ExpressionBody is not null
                || property.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword))
                || !property.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PublicKeyword))
                || !hasSetOrInit
                || string.Equals(property.Identifier.ValueText, "IdempotencyKey", StringComparison.Ordinal))
            {
                continue;
            }

            properties.Add(new CommandParameter(NormalizeTypeText(property.Type.ToString()), property.Identifier.ValueText));
        }

        return properties;
    }

    /// <summary>Reads the type and name of every parameter of one constructor parameter list.</summary>
    /// <param name="parameters">The constructor parameter list.</param>
    /// <returns>The parameters in declaration order, with unnamed parameters left out.</returns>
    private static List<CommandParameter> ParametersOf(SeparatedSyntaxList<ParameterSyntax> parameters)
    {
        var result = new List<CommandParameter>();

        foreach (var parameter in parameters)
        {
            if (parameter.Identifier.ValueText.Length == 0 || parameter.Type is null)
            {
                continue;
            }

            result.Add(new CommandParameter(NormalizeTypeText(parameter.Type.ToString()), parameter.Identifier.ValueText));
        }

        return result;
    }

    /// <summary>Collapses the whitespace of one type text to single spaces so a copied parameter type renders on one line.</summary>
    /// <param name="typeText">The type text as the declaration writes it.</param>
    /// <returns>The normalized type text.</returns>
    private static string NormalizeTypeText(string typeText) =>
        string.Join(" ", typeText.ReplaceLineEndings(" ").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Builds the dispatch factory fields of one command: the constructor parameters its declaration in source actually carries, in declaration order and with their exact types, matched to the record inputs by property name for meaning and identifies; positional construction for a constructor declaration and init construction for an init-properties declaration. Without a declaration in source, the non-derived record inputs decide.</summary>
    /// <param name="record">The command use case record.</param>
    /// <param name="command">The resolved command descriptor.</param>
    /// <param name="declaration">The command declaration found in source, or null when none was found.</param>
    /// <returns>The dispatch fields and the record style the factory renders with.</returns>
    private static (List<UseCaseMessagesRenderer.MessageField> Fields, string? RecordStyle) DispatchFieldsOf(
        Record record,
        ReactionDispatchRenderer.ResolvedCommand command,
        CommandDeclaration? declaration)
    {
        if (declaration is null)
        {
            return (UseCaseMessagesRenderer.InputFieldsOf(record, command.MessageName), command.RecordStyle);
        }

        var useInit = declaration.ConstructorParameters.Count == 0 && declaration.InitProperties.Count > 0;
        var parameters = useInit ? declaration.InitProperties : declaration.ConstructorParameters;
        var byProperty = RecordInputsByProperty(record);
        var fields = new List<UseCaseMessagesRenderer.MessageField>(parameters.Count);

        foreach (var parameter in parameters)
        {
            var matched = byProperty.TryGetValue(ScaffoldNaming.PropertyName(parameter.Name), out var input) ? input : null;
            fields.Add(new UseCaseMessagesRenderer.MessageField(
                parameter.Name,
                matched?.Meaning ?? string.Empty,
                parameter.TypeText,
                matched?.Identifies));
        }

        return (fields, useInit ? "init-properties" : "positional");
    }

    /// <summary>Indexes every input of one command record by its PascalCase property name, derived inputs included.</summary>
    /// <param name="record">The command use case record.</param>
    /// <returns>The inputs by property name.</returns>
    private static Dictionary<string, ScaffoldPlan.ScaffoldInput> RecordInputsByProperty(Record record)
    {
        var byProperty = new Dictionary<string, ScaffoldPlan.ScaffoldInput>(StringComparer.OrdinalIgnoreCase);

        foreach (var input in ScaffoldPlan.ReadInputs(record))
        {
            byProperty.TryAdd(ScaffoldNaming.PropertyName(input.Name), input);
        }

        return byProperty;
    }

    /// <summary>Reads the simple type name tokens of one type text: the last segment of every qualified name, with generic markers, array markers, nullable markers, and parameter modifiers removed.</summary>
    /// <param name="typeText">The type text as a declaration writes it.</param>
    /// <returns>The simple type name tokens in text order.</returns>
    private static List<string> TypeTokensOf(string typeText)
    {
        var tokens = new List<string>();

        foreach (var chunk in typeText.Split(['<', '>', '[', ']', '?', ',', '(', ')', '*', '&'], StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var piece in chunk.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries))
            {
                var trimmed = piece.Trim();
                var dot = trimmed.LastIndexOf('.');
                var token = (dot >= 0 ? trimmed[(dot + 1)..] : trimmed).Trim().TrimStart('@');

                if (token.Length > 0 && !IsParameterModifier(token))
                {
                    tokens.Add(token);
                }
            }
        }

        return tokens;
    }

    /// <summary>Whether one type text writes one simple type name as a whole word.</summary>
    /// <param name="typeText">The type text to search.</param>
    /// <param name="token">The simple type name.</param>
    /// <returns>True when the type text holds the name as one token.</returns>
    private static bool TypeTextHoldsToken(string typeText, string token) =>
        TypeTokensOf(typeText).Any(candidate => string.Equals(candidate, token, StringComparison.Ordinal));

    /// <summary>Whether one word is a parameter modifier rather than a type name.</summary>
    /// <param name="token">The word to test.</param>
    /// <returns>True for <c>params</c>, <c>ref</c>, <c>out</c>, <c>in</c>, and <c>scoped</c>.</returns>
    private static bool IsParameterModifier(string token) =>
        token is "params" or "ref" or "out" or "in" or "scoped";

    /// <summary>Records one suppressed audit entry for a process-dispatch file a hand-written file replaces.</summary>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="kind">The sync target kind.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="recordId">The process or command record identifier.</param>
    /// <param name="targetPath">The absolute generated file path.</param>
    /// <param name="suppressorPath">The absolute hand-written suppressor path.</param>
    /// <param name="trigger">The suppression trigger identifier.</param>
    /// <param name="reason">The suppression reason.</param>
    private static void RecordSuppressedAudit(ProjectModel model, string kind, string module, string recordId, string targetPath, string suppressorPath, string trigger, string reason) =>
        SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
            kind,
            module,
            recordId,
            RelativePathOf(model, targetPath),
            "suppressed",
            RelativePathOf(model, suppressorPath),
            trigger,
            reason));

    /// <summary>The hand-written dispatch factory file suppressing one generated factory, when it stands: the exact factory file declaring the factory type at the top level, or declaring no type at all.</summary>
    /// <param name="handFile">The absolute path to the hand-written factory file.</param>
    /// <param name="typeName">The generated factory type name.</param>
    /// <returns>The suppressor path and trigger, or null when generation proceeds.</returns>
    private static (string Path, string Trigger)? HandWrittenDispatchSuppressorOf(string handFile, string typeName)
    {
        if (SyncPlan.IsDeletedPath(handFile) || !File.Exists(handFile))
        {
            return null;
        }

        try
        {
            var root = CSharpSyntaxTree.ParseText(File.ReadAllText(handFile)).GetRoot();
            var declarations = root.DescendantNodes().OfType<TypeDeclarationSyntax>()
                .Where(declaration => declaration.Parent is not TypeDeclarationSyntax)
                .ToList();
            var match = declarations.FirstOrDefault(declaration =>
                string.Equals(declaration.Identifier.ValueText, typeName, StringComparison.Ordinal));

            if (match is null)
            {
                return declarations.Count == 0 ? (handFile, "file-name") : null;
            }

            return (handFile, match.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                ? "partial-companion"
                : "non-partial-type");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The consumer-relative path of one absolute file path, with forward slashes.</summary>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="path">The absolute file path.</param>
    /// <returns>The relative path text, or the path itself when it cannot be made relative.</returns>
    private static string RelativePathOf(ProjectModel model, string path)
    {
        if (path.Length == 0)
        {
            return path;
        }

        try
        {
            return Path.GetRelativePath(model.Config.Root, path).Replace('\\', '/');
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException)
        {
            return path.Replace('\\', '/');
        }
    }

    /// <summary>Reads the first parameter type token of one command declaration that a dispatch factory in a separate Contracts project cannot reach, or null when every parameter type is reachable there. The gate applies only when the command declaration or the factory sits in a separate <c>*.Contracts</c> project; in a single module project every type shares one assembly.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="messagesTarget">The effective use-case-messages target.</param>
    /// <param name="record">The command use case record.</param>
    /// <param name="command">The resolved command descriptor.</param>
    /// <param name="declaration">The command declaration found in source.</param>
    /// <param name="dispatchPath">The generated factory file path.</param>
    /// <param name="files">The files synced so far in this collect pass.</param>
    /// <param name="typedIdSegment">The resolved typed-ID namespace segment (<c>Contracts</c> or <c>Domain</c>).</param>
    /// <returns>The unreachable simple type name, or null.</returns>
    private static string? UnreachableParameterTypeOf(
        ProjectModel model,
        SyncTarget messagesTarget,
        Record record,
        ReactionDispatchRenderer.ResolvedCommand command,
        CommandDeclaration declaration,
        string dispatchPath,
        List<SyncPlan.SyncedFile> files,
        string typedIdSegment)
    {
        if (!IsContractsProjectPath(declaration.FilePath) && !IsContractsProjectPath(dispatchPath))
        {
            return null;
        }

        var parameters = declaration.ConstructorParameters.Count > 0 ? declaration.ConstructorParameters : declaration.InitProperties;
        var byProperty = RecordInputsByProperty(record);
        var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, messagesTarget, command.Module);
        var contractsFolder = SyncPlan.ResolveContractsFolder(moduleFolder);

        foreach (var parameter in parameters)
        {
            var matched = byProperty.TryGetValue(ScaffoldNaming.PropertyName(parameter.Name), out var input) ? input : null;

            foreach (var rawToken in TypeTokensOf(parameter.TypeText))
            {
                var token = ResolveAliasToken(declaration, rawToken);

                if (!IsReachableFromContracts(model, messagesTarget, command, declaration, matched, token, files, typedIdSegment, moduleFolder, contractsFolder))
                {
                    return token;
                }
            }
        }

        return null;
    }

    /// <summary>Resolves one type token through the using aliases of one command declaration to the simple name it aliases.</summary>
    /// <param name="declaration">The command declaration found in source.</param>
    /// <param name="token">The simple type name as written.</param>
    /// <returns>The aliased simple type name, or the token itself when it names no alias.</returns>
    private static string ResolveAliasToken(CommandDeclaration declaration, string token)
    {
        var current = token;

        for (var step = 0; step < 4; step++)
        {
            var alias = declaration.Aliases.FirstOrDefault(candidate => string.Equals(candidate.Name, current, StringComparison.Ordinal));

            if (alias is null)
            {
                return current;
            }

            var target = alias.Target.Trim();
            var dot = target.LastIndexOf('.');
            current = dot >= 0 ? target[(dot + 1)..] : target;
        }

        return current;
    }

    /// <summary>Whether one simple parameter type name resolves from a separate Contracts project: a framework type, the command type, a type its own file declares, a nested part record of the command, the Kernel money value, a Kernel-declared type, a type declared in a Contracts or Kernel project, or a typed identifier the Contracts placement generates.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="messagesTarget">The effective use-case-messages target.</param>
    /// <param name="command">The resolved command descriptor.</param>
    /// <param name="declaration">The command declaration found in source.</param>
    /// <param name="matched">The record input matching the parameter, or null.</param>
    /// <param name="token">The simple type name to resolve.</param>
    /// <param name="files">The files synced so far in this collect pass.</param>
    /// <param name="typedIdSegment">The resolved typed-ID namespace segment (<c>Contracts</c> or <c>Domain</c>).</param>
    /// <param name="moduleFolder">The resolved module project directory of the command module.</param>
    /// <param name="contractsFolder">The Contracts directory of the command module.</param>
    /// <returns>True when a Contracts dispatch factory can name the type.</returns>
    private static bool IsReachableFromContracts(
        ProjectModel model,
        SyncTarget messagesTarget,
        ReactionDispatchRenderer.ResolvedCommand command,
        CommandDeclaration declaration,
        ScaffoldPlan.ScaffoldInput? matched,
        string token,
        List<SyncPlan.SyncedFile> files,
        string typedIdSegment,
        string moduleFolder,
        string contractsFolder)
    {
        if (FrameworkTypeNames.Contains(token)
            || string.Equals(token, command.MessageName, StringComparison.Ordinal)
            || declaration.DeclaredTypeNames.Contains(token, StringComparer.Ordinal)
            || token.StartsWith(command.MessageName, StringComparison.Ordinal)
            || string.Equals(token, "Money", StringComparison.Ordinal)
            || PlatformTypeLocator.ResolveKernelTypeNamespace(model, token) is { Length: > 0 })
        {
            return true;
        }

        var declaredPaths = DeclaredPathsOf(model, token, files, moduleFolder, contractsFolder);

        if (declaredPaths.Any(path => IsContractsProjectPath(path) || IsKernelProjectPath(path)))
        {
            return true;
        }

        if (declaredPaths.Count == 0 && DeclaredInContractsNamespace(model, messagesTarget, command, token))
        {
            return true;
        }

        return matched?.Identifies is { Length: > 0 } identifies
            && string.Equals(ScaffoldNaming.IdType(identifies), token, StringComparison.Ordinal)
            && string.Equals(typedIdSegment, "Contracts", StringComparison.Ordinal);
    }

    /// <summary>Whether any module declares one type in a Contracts namespace, by the cached module type index.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="messagesTarget">The effective use-case-messages target.</param>
    /// <param name="command">The resolved command descriptor.</param>
    /// <param name="token">The simple type name to find.</param>
    /// <returns>True when a declared namespace of the type carries a Contracts segment.</returns>
    private static bool DeclaredInContractsNamespace(
        ProjectModel model,
        SyncTarget messagesTarget,
        ReactionDispatchRenderer.ResolvedCommand command,
        string token)
    {
        var modules = new[] { command.Module }
            .Concat(model.Records.Select(candidate => candidate.Module).OfType<string>().Where(module => module.Length > 0))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var module in modules)
        {
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, messagesTarget, module);
            var namespaceOf = SyncPlan.FindDeclaredTypeNamespace(model, moduleFolder, SyncPlan.ResolveContractsFolder(moduleFolder), token);

            if (namespaceOf is { Length: > 0 } && HasDotSegment(namespaceOf, "Contracts"))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Reads the paths of the files that declare one simple type name, looking at files synced in this build, model source trees, and C# files named for the type under the module, Contracts, Kernel, and configured module roots on disk.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="token">The simple type name to find.</param>
    /// <param name="files">The files synced so far in this collect pass.</param>
    /// <param name="moduleFolder">The resolved module project directory of the command module.</param>
    /// <param name="contractsFolder">The Contracts directory of the command module.</param>
    /// <returns>The declaring file paths in deterministic order.</returns>
    private static List<string> DeclaredPathsOf(
        ProjectModel model,
        string token,
        List<SyncPlan.SyncedFile> files,
        string moduleFolder,
        string contractsFolder)
    {
        var paths = new List<string>();

        void Add(string path)
        {
            if (!paths.Contains(path, StringComparer.OrdinalIgnoreCase))
            {
                paths.Add(path);
            }
        }

        bool IsTypeFile(string path)
        {
            var name = Path.GetFileName(path);
            return string.Equals(name, token + ".cs", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, token + ".generated.cs", StringComparison.OrdinalIgnoreCase)
                || IsTypedIdFileName(name);
        }

        foreach (var file in files)
        {
            if (IsTypeFile(file.AbsolutePath) && DeclaresType(CSharpSyntaxTree.ParseText(file.Content, path: file.AbsolutePath).GetCompilationUnitRoot(), token))
            {
                Add(Path.GetFullPath(file.AbsolutePath));
            }
        }

        foreach (var (normalized, tree) in SyncPlan.GetNormalizedSourceTrees(model).SortedEntries)
        {
            if (IsTypeFile(normalized)
                && !SyncPlan.IsDeletedPath(normalized)
                && tree.GetRoot() is CompilationUnitSyntax compilationUnit
                && DeclaresType(compilationUnit, token))
            {
                Add(normalized);
            }
        }

        var roots = new List<string>();

        void AddRoot(string? candidate)
        {
            if (!string.IsNullOrWhiteSpace(candidate) && Directory.Exists(candidate))
            {
                var full = Path.GetFullPath(candidate);

                if (!roots.Contains(full, StringComparer.OrdinalIgnoreCase))
                {
                    roots.Add(full);
                }
            }
        }

        AddRoot(contractsFolder);
        AddRoot(moduleFolder);
        AddRoot(Path.GetDirectoryName(contractsFolder));
        AddRoot(Path.GetDirectoryName(moduleFolder));
        AddRoot(model.Config.KernelRoot);

        foreach (var modulesRoot in model.Config.ModulesRoots)
        {
            AddRoot(modulesRoot);
        }

        foreach (var root in roots)
        {
            var rootIndex = GetRootTypeFileIndex(model, root);

            foreach (var candidateName in new[] { token + ".cs", token + ".generated.cs" })
            {
                if (!rootIndex.FilesByFileName.TryGetValue(candidateName, out var candidateFiles))
                {
                    continue;
                }

                foreach (var file in candidateFiles)
                {
                    if (SyncPlan.IsDeletedPath(file))
                    {
                        continue;
                    }

                    string text;

                    try
                    {
                        text = File.ReadAllText(file);
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        continue;
                    }

                    if (DeclaresType(CSharpSyntaxTree.ParseText(text, path: file).GetCompilationUnitRoot(), token))
                    {
                        Add(Path.GetFullPath(file));
                    }
                }
            }

            foreach (var (typedIdFile, typeNames) in rootIndex.TypedIdFiles)
            {
                if (!SyncPlan.IsDeletedPath(typedIdFile) && typeNames.Contains(token))
                {
                    Add(typedIdFile);
                }
            }
        }

        return paths;
    }

    /// <summary>Returns the cached C# file-name and typed identifier index for one root directory under <paramref name="model"/>.</summary>
    /// <param name="model">The built project model owning the cache.</param>
    /// <param name="root">The normalized directory root to index.</param>
    /// <returns>The cached <see cref="RootTypeFileIndex"/>.</returns>
    private static RootTypeFileIndex GetRootTypeFileIndex(ProjectModel model, string root)
    {
        var cache = RootTypeFileCache.GetOrCreateValue(model);
        return cache.GetOrAdd(root, static dir =>
        {
            var filesByFileName = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var typedIdFiles = new List<(string Path, HashSet<string> TypeNames)>();

            foreach (var file in SourceTree.Files(dir, ".cs"))
            {
                var full = Path.GetFullPath(file);
                var name = Path.GetFileName(full);

                if (IsTypedIdFileName(name))
                {
                    try
                    {
                        var text = File.ReadAllText(full);
                        var parsedRoot = CSharpSyntaxTree.ParseText(text, path: full).GetCompilationUnitRoot();
                        var declared = new HashSet<string>(
                            parsedRoot.DescendantNodes().OfType<TypeDeclarationSyntax>()
                                .Select(declaration => declaration.Identifier.ValueText)
                                .Where(identifier => identifier.Length > 0),
                            StringComparer.Ordinal);
                        typedIdFiles.Add((full, declared));
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        // Ignore unreadable files.
                    }

                    continue;
                }

                if (!filesByFileName.TryGetValue(name, out var bucket))
                {
                    bucket = [];
                    filesByFileName[name] = bucket;
                }

                bucket.Add(full);
            }

            return new RootTypeFileIndex(filesByFileName, typedIdFiles);
        });
    }

    /// <summary>Whether one file name is a typed identifier file whose declared types the index parses instead of keying by file name: a per-aggregate generated or hand-written identifier file, or a legacy combined identifiers file.</summary>
    /// <param name="name">The file name as written on disk.</param>
    /// <returns>True when the file name names a typed identifier file; otherwise false.</returns>
    private static bool IsTypedIdFileName(string name) =>
        string.Equals(name, "TypedIds.generated.cs", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "TypedIds.cs", StringComparison.OrdinalIgnoreCase)
        || (name.Length > "Id.generated.cs".Length
            && name.EndsWith("Id.generated.cs", StringComparison.OrdinalIgnoreCase))
        || (name.Length > "Id.cs".Length
            && name.EndsWith("Id.cs", StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether one compilation unit declares one simple type name.</summary>
    /// <param name="root">The compilation unit to search.</param>
    /// <param name="token">The simple type name.</param>
    /// <returns>True when a type declaration in the unit carries the name.</returns>
    private static bool DeclaresType(CompilationUnitSyntax root, string token) =>
        root.DescendantNodes().OfType<TypeDeclarationSyntax>()
            .Any(declaration => string.Equals(declaration.Identifier.ValueText, token, StringComparison.Ordinal));

    /// <summary>Whether one file path sits in a sibling Contracts project: a folder segment that is a dotted owner name with a <c>.Contracts</c> suffix.</summary>
    /// <param name="path">The file path.</param>
    /// <returns>True when a path segment names a Contracts project folder.</returns>
    private static bool IsContractsProjectPath(string path) => HasProjectSuffixSegment(path, ".Contracts");

    /// <summary>Whether one file path sits in a Kernel project: a folder segment that is a dotted owner name with a <c>.Kernel</c> suffix.</summary>
    /// <param name="path">The file path.</param>
    /// <returns>True when a path segment names a Kernel project folder.</returns>
    private static bool IsKernelProjectPath(string path) => HasProjectSuffixSegment(path, ".Kernel");

    /// <summary>Whether one file path holds a folder segment that is a dotted owner name with the given project suffix.</summary>
    /// <param name="path">The file path.</param>
    /// <param name="suffix">The project folder suffix, such as <c>.Contracts</c>.</param>
    /// <returns>True when a path segment names such a project folder.</returns>
    private static bool HasProjectSuffixSegment(string path, string suffix)
    {
        if (path.Length == 0)
        {
            return false;
        }

        foreach (var segment in path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        {
            if (segment.Length > suffix.Length
                && segment.EndsWith(suffix, StringComparison.Ordinal)
                && segment[..^suffix.Length].Contains('.'))
            {
                return true;
            }
        }

        return false;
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

    /// <summary>
    ///     Rewrites the using block of one rendered file in place, keeping only the namespaces
    ///     <see cref="SyncNaming.TrimUsings" /> retains for the rendered body beyond the using block.
    /// </summary>
    /// <param name="lines">The rendered file lines, opening with the unified file header.</param>
    /// <param name="currentNamespace">The namespace the file declares.</param>
    private static void TrimRenderedUsings(List<string> lines, string currentNamespace)
    {
        const int headerLineCount = 4;

        if (lines.Count <= headerLineCount)
        {
            return;
        }

        var candidates = new List<string>();
        var index = headerLineCount;

        while (index < lines.Count
            && lines[index].StartsWith("using ", StringComparison.Ordinal)
            && lines[index].EndsWith(';'))
        {
            candidates.Add(lines[index]["using ".Length..^1].Trim());
            index++;
        }

        if (candidates.Count == 0)
        {
            return;
        }

        var restStart = index;

        if (restStart < lines.Count && lines[restStart].Length == 0)
        {
            restStart++;
        }

        var body = string.Join("\n", lines.Skip(restStart));
        var trimmed = SyncNaming.TrimUsings(candidates, body, currentNamespace);
        lines.RemoveRange(headerLineCount, restStart - headerLineCount);

        for (var position = 0; position < trimmed.Count; position++)
        {
            lines.Insert(headerLineCount + position, $"using {trimmed[position]};");
        }

        if (trimmed.Count > 0)
        {
            lines.Insert(headerLineCount + trimmed.Count, "");
        }
    }

    /// <summary>Renders the generated sealed process state record.</summary>
    /// <param name="spec">The resolved process specification.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderStateDotnet(ProcessSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var stateName = SyncNaming.JoinPascalNames(spec.Stem, "ProcessState");

        var lines = new List<string>(SyncNaming.FileHeaderLines());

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
            lines.Add($"internal sealed record {stateName};");
        }
        else
        {
            lines.Add($"internal sealed record {stateName}(");

            for (var index = 0; index < spec.StateFields.Count; index++)
            {
                var field = spec.StateFields[index];
                var suffix = index + 1 < spec.StateFields.Count ? "," : ");";
                lines.Add($"    {field.CSharpType} {field.PropertyName}{suffix}");
            }
        }

        TrimRenderedUsings(lines, spec.ProcessNamespace);

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the generated sealed process orchestrator class.</summary>
    /// <param name="spec">The resolved process specification.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderOrchestratorDotnet(ProcessSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var orchestratorName = SyncNaming.JoinPascalNames(spec.Stem, "ProcessOrchestrator");
        var stateName = SyncNaming.JoinPascalNames(spec.Stem, "ProcessState");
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

            if (step.Compensation is not null)
            {
                usings.Add(step.Compensation.Command.InputsNamespace);
            }
        }

        var lines = new List<string>(SyncNaming.FileHeaderLines());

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
        var classDeclaration = $"internal sealed class {orchestratorName} : ISagaOrchestrator<{stateName}, {spec.Trigger.EventType}>";
        if (classDeclaration.Length <= 140)
        {
            lines.Add(classDeclaration);
        }
        else
        {
            lines.Add($"internal sealed class {orchestratorName}");
            lines.Add($"    : ISagaOrchestrator<{stateName}, {spec.Trigger.EventType}>");
        }
        lines.Add("{");
        lines.Add("    /// <summary>The saga definition identifier: the process record this orchestrator drives.</summary>");
        lines.Add($"    public string SagaDefinitionId => \"{SyncNaming.EscapeLiteral(spec.ProcessId.Replace('/', '.'))}\";");
        lines.Add("");
        lines.Add($"    /// <summary>Initializes a new instance of the <see cref=\"{orchestratorName}\"/> class.</summary>");
        lines.Add($"    public {orchestratorName}()");
        lines.Add("    {");
        lines.Add("    }");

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
        lines.AddRange(SyncNaming.WrapArguments(
            $"public {stateName} CreateInitialState({spec.Trigger.EventType} trigger) => new(",
            spec.StateFields.Select(field => $"trigger.{field.TriggerPropertyName}").ToList(),
            ");",
            "    "));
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
        lines.AddRange(SyncNaming.WrapArguments(
            "public async Task CompleteAsync(",
            [$"{stateName} state", "ICommandMediator commands", "CancellationToken cancellationToken = default"],
            ")",
            "    "));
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
            lines.AddRange(SyncNaming.WrapArguments(
                $"private async Task<StepOutcome> {step.MethodName}(",
                [$"{stateName} state", "ICommandMediator commands", "CancellationToken cancellationToken"],
                ")",
                "    "));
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

        if (spec.Steps.Any(step => step.Compensation is not null))
        {
            lines.Add("");
            lines.Add("    /// <summary>Compensates one completed step by sending its declared compensating command.</summary>");
            lines.Add("    /// <param name=\"stepKey\">The key of the completed step to compensate.</param>");
            lines.Add("    /// <param name=\"state\">The saga state.</param>");
            lines.Add("    /// <param name=\"commands\">The command mediator.</param>");
            lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
            lines.Add("    /// <returns>A task representing the asynchronous operation.</returns>");
            lines.AddRange(SyncNaming.WrapArguments(
                "public async Task CompensateWithAsync(",
                ["string stepKey", $"{stateName} state", "ICommandMediator commands", "CancellationToken cancellationToken = default"],
                ")",
                "    "));
            lines.Add("    {");
            lines.Add("        ArgumentNullException.ThrowIfNull(state);");
            lines.Add("        ArgumentNullException.ThrowIfNull(commands);");
            lines.Add("        switch (stepKey)");
            lines.Add("        {");

            foreach (var step in spec.Steps.Where(step => step.Compensation is not null))
            {
                lines.Add($"            case \"{SyncNaming.EscapeLiteral(step.Id)}\":");
                lines.Add($"                await Compensate{Naming.Pascal(step.Id)}Async(state, commands, cancellationToken).ConfigureAwait(false);");
                lines.Add("                return;");
            }

            lines.Add("        }");
            lines.Add("");
            lines.Add("        throw new ArgumentOutOfRangeException(nameof(stepKey), stepKey, \"Unknown process step key.\");");
            lines.Add("    }");

            foreach (var step in spec.Steps.Where(step => step.Compensation is not null))
            {
                var compensation = step.Compensation!;
                lines.Add("");
                lines.Add($"    /// <summary>Compensates the '{SyncNaming.EscapeXml(step.Id)}' step by sending {SyncNaming.EscapeXml(compensation.Command.UseCaseId)}.</summary>");
                lines.Add("    /// <param name=\"state\">The saga state.</param>");
                lines.Add("    /// <param name=\"commands\">The command mediator.</param>");
                lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
                lines.Add("    /// <returns>A task representing the asynchronous operation.</returns>");
                lines.AddRange(SyncNaming.WrapArguments(
                    $"private async Task Compensate{Naming.Pascal(step.Id)}Async(",
                    [$"{stateName} state", "ICommandMediator commands", "CancellationToken cancellationToken"],
                    ")",
                    "    "));
                lines.Add("    {");
                lines.Add($"        var command = {ReactionDispatchRenderer.BuildCommandConstruction(compensation.Command, compensation.ArgumentExpressions)};");
                ReactionDispatchRenderer.EmitSettingsBlock(lines, "settings", compensation.IdempotencyKeyExpression, compensation.TenantIdExpression, "        ");
                lines.Add("");
                lines.Add("        await commands.SendAsync(command, settings, cancellationToken).ConfigureAwait(false);");
                lines.Add("    }");
            }
        }

        lines.Add("}");

        TrimRenderedUsings(lines, spec.ProcessNamespace);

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

        if (!ReactionDispatchRenderer.TryResolveTrigger(model, target, process.Id, triggeredBy, allowIntegration: true, out var trigger, out var triggerError)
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

        var rawSteps = new List<(string Id, string Runs, List<string> After, string CompensatedBy, Dictionary<string, string> FromOutcome)>();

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
            var compensatedBy = SyncPlan.EntryText(entry, RecordFields.CompensatedBy);
            var fromOutcome = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            if (entry.TryGetProperty(RecordFields.FromOutcome, out var fromOutcomeNode)
                && fromOutcomeNode.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in fromOutcomeNode.EnumerateObject())
                {
                    if (prop.Value.ValueKind == JsonValueKind.String
                        && prop.Value.GetString() is { Length: > 0 } source)
                    {
                        fromOutcome[prop.Name] = source;
                    }
                }
            }

            rawSteps.Add((stepId, runs, after, compensatedBy, fromOutcome));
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

        foreach (var useCaseId in rawSteps.Select(step => step.Runs)
            .Concat(rawSteps.Select(step => step.CompensatedBy).Where(id => id.Length > 0))
            .Append(completesRuns))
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

        var fromOutcomeTargetsByCommand = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        foreach (var rawStep in rawSteps)
        {
            if (rawStep.FromOutcome.Count == 0)
            {
                continue;
            }

            var targetKey = Naming.StripFragment(rawStep.Runs);

            if (!fromOutcomeTargetsByCommand.TryGetValue(targetKey, out var targets))
            {
                targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                fromOutcomeTargetsByCommand[targetKey] = targets;
            }

            foreach (var targetInput in rawStep.FromOutcome.Keys)
            {
                targets.Add(targetInput);
            }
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

                if (fromOutcomeTargetsByCommand.TryGetValue(command.UseCaseId, out var outcomeTargets)
                    && outcomeTargets.Contains(input.Name))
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

        var resolvedFromOutcomeByStep = new List<Dictionary<string, string>>(rawSteps.Count);

        for (var stepIndex = 0; stepIndex < rawSteps.Count; stepIndex++)
        {
            var rawStep = rawSteps[stepIndex];
            var resolvedSources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            resolvedFromOutcomeByStep.Add(resolvedSources);

            if (rawStep.FromOutcome.Count == 0)
            {
                continue;
            }

            var stepCommand = resolvedCommands[Naming.StripFragment(rawStep.Runs)];

            foreach (var (targetInput, sourceRaw) in rawStep.FromOutcome.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                if (!stepCommand.Inputs.Any(input => string.Equals(input.Name, targetInput, StringComparison.OrdinalIgnoreCase)))
                {
                    errors.Add($"Process '{process.Id}' step '{rawStep.Id}' maps 'fromOutcome.{targetInput}' onto no input of '{stepCommand.UseCaseId}'.");
                    return false;
                }

                var sourceSegments = sourceRaw.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                if (sourceSegments.Length > 1)
                {
                    var prefixIndex = rawSteps.FindIndex(candidate =>
                        string.Equals(candidate.Id, sourceSegments[0], StringComparison.OrdinalIgnoreCase));

                    if (prefixIndex >= 0 && prefixIndex >= stepIndex)
                    {
                        errors.Add($"Process '{process.Id}' step '{rawStep.Id}' maps 'fromOutcome.{targetInput}' from '{sourceRaw}', which names step '{sourceSegments[0]}' that is not an earlier step.");
                        return false;
                    }
                }

                var sourceName = FromOutcomeSourceNameOf(sourceRaw);

                if (!triggerLookup.TryGetValue(sourceName, out var sourceField))
                {
                    errors.Add($"Process '{process.Id}' step '{rawStep.Id}' maps 'fromOutcome.{targetInput}' from outcome field '{sourceRaw}', which trigger '{trigger.EventId}' does not carry.");
                    return false;
                }

                var sourceProp = ScaffoldNaming.PropertyName(sourceField.Name);
                resolvedSources[targetInput] = sourceProp;

                if (seenProps.Add(sourceProp))
                {
                    var csharpType = TriggerStateTypeOf(sourceField);
                    stateFields.Add(new ProcessStateField(
                        sourceField.Name,
                        sourceProp,
                        $"The outcome field '{sourceField.Name}' captured for step '{rawStep.Id}'.",
                        csharpType,
                        sourceField.Identifies,
                        sourceField.PropertyName,
                        sourceField.Type == "text"));
                    stateDomainFields.Add(new DomainEventsRenderer.DomainEventField(
                        sourceField.Name,
                        csharpType,
                        sourceField.Identifies));
                }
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

        for (var stepIndex = 0; stepIndex < rawSteps.Count; stepIndex++)
        {
            var rawStep = rawSteps[stepIndex];
            var command = resolvedCommands[Naming.StripFragment(rawStep.Runs)];

            if (!TryMapProcessCommand(
                    process.Id,
                    command,
                    stateFieldByProp,
                    stateTriggerFields,
                    tenantStateProp,
                    tenantStateIsText,
                    out var mapped,
                    errors,
                    resolvedFromOutcomeByStep[stepIndex]))
            {
                return false;
            }

            ReactionDispatchRenderer.MappedDispatch? compensation = null;

            if (rawStep.CompensatedBy.Length > 0
                && !TryMapProcessCommand(
                    process.Id,
                    resolvedCommands[Naming.StripFragment(rawStep.CompensatedBy)],
                    stateFieldByProp,
                    stateTriggerFields,
                    tenantStateProp,
                    tenantStateIsText,
                    out compensation,
                    errors))
            {
                return false;
            }

            var methodName = SyncNaming.UniqueName($"Execute{Naming.Pascal(rawStep.Id)}Async", stepMethodNames);
            steps.Add(new ProcessStepSpec(rawStep.Id, methodName, mapped!, rawStep.After, compensation));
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

    /// <summary>The outcome field name one <c>fromOutcome</c> source names: its last dotted segment, so step keys and the <c>outcome</c> segment are stripped.</summary>
    /// <param name="source">The <c>fromOutcome</c> source text as written.</param>
    /// <returns>The outcome field name.</returns>
    private static string FromOutcomeSourceNameOf(string source)
    {
        var segments = source.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return segments.Length > 0 ? segments[^1] : source.Trim();
    }

    /// <summary>Resolves the C# type of one process state field captured from one trigger field.</summary>
    /// <param name="field">The trigger field captured into state.</param>
    /// <returns>The C# type name.</returns>
    private static string TriggerStateTypeOf(ReactionDispatchRenderer.TriggerField field) =>
        field.Type == "id"
            ? ScaffoldNaming.IdType(field.Identifies)
            : ScaffoldNaming.FieldType(field.Type, true);

    /// <summary>Maps one process step or completion command against the process state record.</summary>
    /// <param name="processId">The process identifier.</param>
    /// <param name="command">The command descriptor to map.</param>
    /// <param name="stateFieldByProp">Process state fields keyed by PascalCase property name.</param>
    /// <param name="stateTriggerFields">Trigger field descriptors representing the state record.</param>
    /// <param name="tenantStateProp">Optional tenant property name on state.</param>
    /// <param name="tenantStateIsText">Whether the tenant property is plain text.</param>
    /// <param name="mapped">The mapped dispatch descriptor on success.</param>
    /// <param name="errors">The error list to append mapping failures to.</param>
    /// <param name="fromOutcomeSources">Optional <c>fromOutcome</c> mappings of target input name to captured state property name.</param>
    /// <returns>True when all required inputs mapped; otherwise false.</returns>
    private static bool TryMapProcessCommand(
        string processId,
        ReactionDispatchRenderer.ResolvedCommand command,
        Dictionary<string, ProcessStateField> stateFieldByProp,
        IReadOnlyList<ReactionDispatchRenderer.TriggerField> stateTriggerFields,
        string? tenantStateProp,
        bool tenantStateIsText,
        out ReactionDispatchRenderer.MappedDispatch? mapped,
        List<string> errors,
        Dictionary<string, string>? fromOutcomeSources = null)
    {
        mapped = null;
        var args = new List<string>(command.Inputs.Count);

        foreach (var input in command.Inputs)
        {
            var propName = ScaffoldNaming.PropertyName(input.Name);

            if (fromOutcomeSources is not null && fromOutcomeSources.TryGetValue(input.Name, out var sourceProp))
            {
                args.Add($"state.{sourceProp}");
            }
            else if (input.Required && stateFieldByProp.ContainsKey(propName))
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
