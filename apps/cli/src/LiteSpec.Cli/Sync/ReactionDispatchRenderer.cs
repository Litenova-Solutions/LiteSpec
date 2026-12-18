using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Xml;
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
///     Renders continuous dispatch code for reactions and recurring jobs from the records:
///     one <c>internal sealed partial class</c> per declared trigger of each reaction under
///     <c>Application/Reactions/On{Fact}/{Name}EventHandler.generated.cs</c> dispatching
///     every declared <c>runs</c> and <c>onRefusal</c> effect with <c>from</c> input mappings
///     and idempotency key forwarding, and one schedule and job companion pair per declared
///     job under <c>Application/Jobs/{Job}/</c> carrying <c>every</c> (duration or setting),
///     <c>cron</c>, <c>at: startup</c>, <c>timeZone</c>, <c>batchSize</c>, and <c>lease</c>
///     with <c>partial</c> hooks for custom selection and effects.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ReactionDispatchRenderer
{
    /// <summary>The threshold above which a command message without an explicit record style uses init properties.</summary>
    private const int InitPropertiesThreshold = 6;

    /// <summary>One resolved trigger event with its C# type, namespace, fact folder, and carried fields.</summary>
    /// <param name="EventId">The bare trigger event identifier.</param>
    /// <param name="EventType">The C# event type name.</param>
    /// <param name="EventNamespace">The C# namespace declaring <paramref name="EventType"/>.</param>
    /// <param name="FactFolder">The <c>On{Fact}</c> folder name under <c>Application/Reactions/</c>.</param>
    /// <param name="Fields">The fields carried by the event in declaration order.</param>
    internal sealed record ResolvedTrigger(
        string EventId,
        string EventType,
        string EventNamespace,
        string FactFolder,
        IReadOnlyList<TriggerField> Fields);

    /// <summary>One field carried by a trigger event.</summary>
    /// <param name="Name">The field name as written in YAML.</param>
    /// <param name="PropertyName">The PascalCase C# property name on the event record.</param>
    /// <param name="Type">The LiteSpec field type, or empty when inferred from a string list.</param>
    /// <param name="Identifies">The optional aggregate or actor identifier target.</param>
    /// <param name="Required">Whether the field is required.</param>
    internal sealed record TriggerField(
        string Name,
        string PropertyName,
        string Type,
        string? Identifies,
        bool Required);

    /// <summary>One resolved command use case dispatched by a reaction, process step, or job.</summary>
    /// <param name="UseCaseId">The use case identifier.</param>
    /// <param name="Module">The owning module name.</param>
    /// <param name="MessageName">The command type name.</param>
    /// <param name="InputsNamespace">The C# namespace declaring <paramref name="MessageName"/>.</param>
    /// <param name="RecordStyle">The effective record style (<c>positional</c> or <c>init-properties</c>).</param>
    /// <param name="Inputs">The non-derived inputs of the command in record order.</param>
    /// <param name="KeyedIdempotency">Whether the command declares <c>idempotency.mode: key</c>.</param>
    /// <param name="IdempotencyKeyTemplate">The command's declared idempotency key template, or null.</param>
    /// <param name="RequiresTenant">Whether the command requires a tenant scope.</param>
    internal sealed record ResolvedCommand(
        string UseCaseId,
        string Module,
        string MessageName,
        string InputsNamespace,
        string? RecordStyle,
        IReadOnlyList<ScaffoldPlan.ScaffoldInput> Inputs,
        bool KeyedIdempotency,
        string? IdempotencyKeyTemplate,
        bool RequiresTenant);

    /// <summary>One resolved command dispatch with mapped arguments, idempotency key expression, and tenant expression.</summary>
    /// <param name="Command">The target command descriptor.</param>
    /// <param name="ArgumentExpressions">One C# expression per input of <paramref name="Command"/>, in input order.</param>
    /// <param name="IdempotencyKeyExpression">An optional C# string expression producing the supplied idempotency key.</param>
    /// <param name="TenantIdExpression">An optional C# string expression producing the tenant identifier.</param>
    internal sealed record MappedDispatch(
        ResolvedCommand Command,
        IReadOnlyList<string> ArgumentExpressions,
        string? IdempotencyKeyExpression,
        string? TenantIdExpression);

    /// <summary>One resolved command effect pair (<c>runs</c>, optional <c>onRefusal</c>, and its <c>from</c> mappings) on a reaction or job.</summary>
    /// <param name="Primary">The primary <c>runs</c> command descriptor.</param>
    /// <param name="Refusal">The optional <c>onRefusal</c> command descriptor.</param>
    /// <param name="FromMap">Explicit <c>targetInput -> eventFieldPath</c> mappings for this effect entry.</param>
    internal sealed record ReactionEffectSpec(
        ResolvedCommand Primary,
        ResolvedCommand? Refusal,
        IReadOnlyDictionary<string, string> FromMap);

    /// <summary>One mapped primary/refusal command dispatch pair for a single trigger event.</summary>
    /// <param name="Primary">The mapped primary <c>runs</c> command dispatch.</param>
    /// <param name="Refusal">The mapped <c>onRefusal</c> command dispatch, or null when omitted.</param>
    public sealed record MappedEffectPair(
        MappedDispatch Primary,
        MappedDispatch? Refusal);

    /// <summary>One resolved reaction handler specification for a single trigger event.</summary>
    /// <param name="ReactionId">The reaction record identifier.</param>
    /// <param name="Title">The reaction title.</param>
    /// <param name="Module">The owning module name.</param>
    /// <param name="ClassName">The handler class name.</param>
    /// <param name="HandlerNamespace">The handler namespace.</param>
    /// <param name="RootNamespace">The product root namespace.</param>
    /// <param name="Trigger">The trigger event handled by this class.</param>
    /// <param name="Effects">The mapped <c>runs</c> and <c>onRefusal</c> command pairs for this trigger.</param>
    /// <param name="HasCustomEffects">Whether the reaction declares <c>sends</c>, <c>calls</c>, or <c>queries</c> effects.</param>
    /// <param name="HasSkippedWhen">Whether the reaction declares a <c>skippedWhen</c> condition.</param>
    /// <param name="SubscriberNameAttribute">Whether the handler carries a <c>[SubscriberName]</c> attribute naming its module and reaction.</param>
    /// <param name="SystemIdentityExpression">Optional C# expression supplying the system mediation identity for dispatched commands.</param>
    /// <param name="NotificationDispatchers">Optional notification dispatcher class names invoked by this handler.</param>
    public sealed record ReactionHandlerSpec(
        string ReactionId,
        string Title,
        string Module,
        string ClassName,
        string HandlerNamespace,
        string RootNamespace,
        ResolvedTrigger Trigger,
        IReadOnlyList<MappedEffectPair> Effects,
        bool HasCustomEffects,
        bool HasSkippedWhen,
        bool SubscriberNameAttribute = false,
        string? SystemIdentityExpression = null,
        IReadOnlyList<string>? NotificationDispatchers = null);

    /// <summary>One resolved recurring or one-off job schedule specification.</summary>
    /// <param name="JobId">The job record identifier.</param>
    /// <param name="Title">The job title.</param>
    /// <param name="Module">The owning module name.</param>
    /// <param name="Folder">The PascalCase job folder name.</param>
    /// <param name="JobNamespace">The C# namespace of the job and its schedule.</param>
    /// <param name="RootNamespace">The product root namespace.</param>
    /// <param name="Kind">The job kind (<c>scheduled</c> or <c>one-off</c>).</param>
    /// <param name="EveryRaw">The raw <c>schedule.every</c> duration or setting identifier, or empty.</param>
    /// <param name="EverySettingId">The <c>setting/...</c> identifier when <c>every</c> names a setting, else null.</param>
    /// <param name="IntervalTicks">The interval duration in ticks, or null when unset or setting-backed without default.</param>
    /// <param name="Cron">The cron expression, or null.</param>
    /// <param name="RunAtStartup">Whether the schedule specifies <c>at: startup</c>.</param>
    /// <param name="TimeZoneLiteral">The literal IANA time zone or default setting value, or null.</param>
    /// <param name="TimeZoneSettingId">The <c>setting/...</c> identifier when <c>timeZone</c> names a setting, else null.</param>
    /// <param name="TimeZoneField">The aggregate field reference when <c>timeZone</c> names a field, else null.</param>
    /// <param name="BatchSize">The configured batch size, or null.</param>
    /// <param name="LeaseName">The declared lease name, or null.</param>
    /// <param name="LeaseDurationTicks">The declared lease duration in ticks, or null.</param>
    /// <param name="PrimaryCommand">The <c>runs</c> command if declared, or null.</param>
    /// <param name="RefusalCommand">The <c>onRefusal</c> command if declared, or null.</param>
    /// <param name="HasCustomEffects">Whether the job declares <c>sends</c>, <c>calls</c>, or <c>queries</c> effects.</param>
    /// <param name="IdempotencyKeyTemplate">The job's declared idempotency key template, or null.</param>
    /// <param name="SystemIdentityExpression">Optional C# expression supplying the system mediation identity for dispatched commands.</param>
    public sealed record JobDispatchSpec(
        string JobId,
        string Title,
        string Module,
        string Folder,
        string JobNamespace,
        string RootNamespace,
        string Kind,
        string EveryRaw,
        string? EverySettingId,
        long? IntervalTicks,
        string? Cron,
        bool RunAtStartup,
        string? TimeZoneLiteral,
        string? TimeZoneSettingId,
        string? TimeZoneField,
        int? BatchSize,
        string? LeaseName,
        long? LeaseDurationTicks,
        ResolvedCommand? PrimaryCommand,
        ResolvedCommand? RefusalCommand,
        bool HasCustomEffects,
        string? IdempotencyKeyTemplate,
        string? SystemIdentityExpression = null);

    /// <summary>
    ///     Collects generated partial reaction handlers and recurring job schedules/dispatchers
    ///     for every reaction and job record in the model.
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
        CollectReactions(model, target, files, errors);
        CollectJobs(model, target, files, errors);
    }

    /// <summary>Collects generated partial reaction handlers across all reaction records.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated <c>reaction-dispatch</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list to append sync-time contract errors to.</param>
    private static void CollectReactions(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        List<string> errors)
    {
        foreach (var reaction in model.Records
            .Where(candidate => candidate.Type == RecordTypes.Reaction && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(reaction.Id, out _, out var module, out var name)
                || module is null
                || name.Length == 0)
            {
                continue;
            }

            if (!SyncPlan.MatchesModuleFilter(module))
            {
                continue;
            }

            var triggerIds = reaction.Ids(RecordFields.TriggeredBy)
                .Select(Naming.StripFragment)
                .Where(value => value.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (triggerIds.Count == 0)
            {
                errors.Add($"Reaction '{reaction.Id}' declares no triggers in 'triggeredBy'.");
                continue;
            }

            var triggers = new List<ResolvedTrigger>(triggerIds.Count);
            var triggerFailed = false;

            foreach (var triggerId in triggerIds)
            {
                if (!TryResolveTrigger(model, target, reaction.Id, triggerId, allowIntegration: true, out var resolved, out var triggerError)
                    || resolved is null)
                {
                    errors.Add(triggerError!);
                    triggerFailed = true;
                    continue;
                }

                triggers.Add(resolved);
            }

            if (triggerFailed)
            {
                continue;
            }

            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var rootNamespace = moduleNamespace.Split('.')[0];
            var reactionKeyTemplate = IdempotencyKeyTemplateOf(reaction);
            var hasSkippedWhen = !string.IsNullOrWhiteSpace(reaction.Field(RecordFields.SkippedWhen));
            var action = Naming.Pascal(name);
            var notificationDispatchers = new List<string>();
            var takenClasses = new HashSet<string>(StringComparer.Ordinal);
            var triggerPlans = new List<(ResolvedTrigger Trigger, string ClassName, string Dir, string GeneratedPath, (string File, string TypeName)? Suppressor)>();

            foreach (var plannedTrigger in triggers)
            {
                var plannedStem = action.EndsWith(plannedTrigger.FactFolder, StringComparison.OrdinalIgnoreCase)
                    ? action
                    : action + plannedTrigger.FactFolder;
                var plannedClassName = SyncNaming.UniqueName(plannedStem + "EventHandler", takenClasses);
                var plannedDir = Path.Combine(moduleFolder, "Application", "Reactions", plannedTrigger.FactFolder);
                var plannedGeneratedPath = Path.Combine(plannedDir, plannedClassName + ".generated.cs");
                var plannedSuppressor = FindReactionSuppressor(plannedDir, plannedClassName, reaction.Id);
                triggerPlans.Add((plannedTrigger, plannedClassName, plannedDir, plannedGeneratedPath, plannedSuppressor));
            }

            var effectErrors = new List<string>();

            if (!TryReadReactionEffects(model, target, reaction, out var reactionEffects, out var hasCustomEffects, effectErrors))
            {
                ReportReactionMappingFailures(model, module, reaction.Id, triggerPlans, effectErrors, errors);
                continue;
            }

            ValidateEffectsAgainstTriggers(reaction.Id, triggers, reactionEffects, effectErrors, out var fromValid);

            if (!fromValid)
            {
                ReportReactionMappingFailures(model, module, reaction.Id, triggerPlans, effectErrors, errors);
                continue;
            }

            foreach (var entry in reaction.Objects(RecordFields.Effects))
            {
                var sends = SyncPlan.EntryText(entry, RecordFields.Sends);

                if (sends.StartsWith("notification/", StringComparison.Ordinal))
                {
                    var notificationName = sends["notification/".Length..];
                    var dot = notificationName.IndexOf('.');

                    if (dot >= 0)
                    {
                        notificationName = notificationName[(dot + 1)..];
                    }

                    var dispatcherName = Naming.Pascal(notificationName) + "NotificationDispatcher";

                    if (!notificationDispatchers.Contains(dispatcherName, StringComparer.Ordinal))
                    {
                        notificationDispatchers.Add(dispatcherName);
                    }
                }
            }

            foreach (var (trigger, className, _, generatedPath, suppressor) in triggerPlans)
            {
                if (reactionEffects.Count == 0 && notificationDispatchers.Count == 0)
                {
                    RecordShapeRefused(
                        model,
                        module,
                        reaction.Id,
                        generatedPath,
                        suppressor?.File,
                        $"Reaction '{reaction.Id}' dispatches no command or notification; keep the hand-written handler.");
                    continue;
                }

                if (suppressor is { } foundSuppressor)
                {
                    var unrenderedAttributes = UnrenderedClassAttributes(foundSuppressor.File, foundSuppressor.TypeName);

                    if (unrenderedAttributes.Count > 0)
                    {
                        RecordShapeRefused(
                            model,
                            module,
                            reaction.Id,
                            generatedPath,
                            foundSuppressor.File,
                            $"Hand-written handler '{Path.GetFileName(foundSuppressor.File)}' declares unrendered attribute(s) ({string.Join(", ", unrenderedAttributes)}).");
                        continue;
                    }
                }

                var mappingErrors = new List<string>();

                if (!TryMapReactionDispatches(
                        reaction.Id,
                        trigger,
                        reactionEffects,
                        reactionKeyTemplate,
                        out var mappedEffects,
                        mappingErrors))
                {
                    if (suppressor is { } mappingSuppressor && !SyncPlan.CurrentOptions.BypassSuppression)
                    {
                        RecordShapeRefused(
                            model,
                            module,
                            reaction.Id,
                            generatedPath,
                            mappingSuppressor.File,
                            string.Join("; ", mappingErrors));
                    }
                    else
                    {
                        errors.AddRange(mappingErrors);
                    }

                    continue;
                }

                if (HasUnmappedCommandShape(model, target, mappedEffects, out var unmappedReason))
                {
                    RecordShapeRefused(
                        model,
                        module,
                        reaction.Id,
                        generatedPath,
                        suppressor?.File,
                        unmappedReason);
                    continue;
                }

                if (suppressor is { } activeSuppressor && !SyncPlan.CurrentOptions.BypassSuppression)
                {
                    RecordSuppressed(
                        model,
                        module,
                        reaction.Id,
                        generatedPath,
                        activeSuppressor.File,
                        "A hand-written handler already declares the generated handler type or handles this trigger in the reaction folder.");
                    continue;
                }

                var spec = new ReactionHandlerSpec(
                    reaction.Id,
                    reaction.Title,
                    module,
                    className,
                    $"{moduleNamespace}.Application.Reactions.{trigger.FactFolder}",
                    rootNamespace,
                    trigger,
                    mappedEffects,
                    hasCustomEffects,
                    hasSkippedWhen,
                    SubscriberNameAttribute: target.SubscriberNameAttribute,
                    SystemIdentityExpression: target.SystemIdentityExpression,
                    NotificationDispatchers: notificationDispatchers);

                files.Add(new SyncPlan.SyncedFile(
                    generatedPath,
                    RenderReactionDotnet(spec)));
            }
        }
    }

    /// <summary>Collects generated recurring job schedule and job dispatch companions across all job records.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated <c>reaction-dispatch</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list to append sync-time contract errors to.</param>
    private static void CollectJobs(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        List<string> errors)
    {
        foreach (var job in model.Records
            .Where(candidate => candidate.Type == RecordTypes.Job && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(job.Id, out _, out var module, out var name)
                || module is null
                || name.Length == 0)
            {
                continue;
            }

            if (!SyncPlan.MatchesModuleFilter(module))
            {
                continue;
            }

            if (!TryReadJobSpec(model, target, job, module, name, out var spec, errors) || spec is null)
            {
                continue;
            }

            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var dir = Path.Combine(moduleFolder, "Application", "Jobs", spec.Folder);
            var scheduleName = spec.Folder + "Schedule";
            var jobClassName = spec.Folder + "Job";

            if (RecurringJobsRenderer.FindCustomBatchJobFile(dir) is { } customBatchFile)
            {
                RecordShapeRefused(model, module, job.Id, Path.Combine(dir, scheduleName + ".generated.cs"), customBatchFile, "Hand-written recurring batch job uses IRecurringCommandBatchSource or custom batch selection.");
                RecordShapeRefused(model, module, job.Id, Path.Combine(dir, jobClassName + ".generated.cs"), customBatchFile, "Hand-written recurring batch job uses IRecurringCommandBatchSource or custom batch selection.");
                continue;
            }

            var bypassJobs = SyncPlan.CurrentOptions.BypassSuppression;
            var scheduleFile = Path.Combine(dir, scheduleName + ".cs");
            var scheduleOverrides = HandWrittenTypeOverrides(
                    scheduleFile,
                    scheduleName,
                    ["Every", "Cron", "RunAtStartup", "TimeZone", "BatchSize", "LeaseName", "LeaseDuration"]);

            if (!scheduleOverrides || bypassJobs)
            {
                files.Add(new SyncPlan.SyncedFile(
                    Path.Combine(dir, scheduleName + ".generated.cs"),
                    RenderJobScheduleDotnet(spec)));
            }
            else
            {
                RecordSuppressed(model, module, job.Id, Path.Combine(dir, scheduleName + ".generated.cs"), scheduleFile, "A hand-written schedule already declares the generated schedule type or its members.");
            }

            var jobFile = Path.Combine(dir, jobClassName + ".cs");
            var jobOverrides = HandWrittenTypeOverrides(
                    jobFile,
                    jobClassName,
                    ["RunBatchAsync", "ExecuteAsync"]);

            if (!jobOverrides || bypassJobs)
            {
                files.Add(new SyncPlan.SyncedFile(
                    Path.Combine(dir, jobClassName + ".generated.cs"),
                    RenderJobDotnet(spec)));
            }
            else
            {
                RecordSuppressed(model, module, job.Id, Path.Combine(dir, jobClassName + ".generated.cs"), jobFile, "A hand-written job already declares the generated job type or its dispatch members.");
            }
        }
    }

    /// <summary>Renders one generated partial reaction handler class.</summary>
    /// <param name="spec">The resolved reaction handler specification.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderReactionDotnet(ReactionHandlerSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var hasCommands = spec.Effects.Count > 0;
        var hasAnyRefusal = spec.Effects.Any(effect => effect.Refusal is not null);
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "LiteBus.Events.Abstractions",
            "System.Threading",
            "System.Threading.Tasks",
            spec.Trigger.EventNamespace,
        };

        if (hasCommands)
        {
            usings.Add("LiteBus.Commands.Abstractions");
            usings.Add("LiteBus.Messaging.Abstractions");
        }

        if (spec.SubscriberNameAttribute)
        {
            usings.Add("LiteBus.Messaging.Abstractions");
        }

        if (SystemIdentityNamespaceOf(spec.SystemIdentityExpression) is { Length: > 0 } identityNamespace
            && !string.Equals(identityNamespace, spec.HandlerNamespace, StringComparison.Ordinal)
            && !spec.HandlerNamespace.StartsWith(identityNamespace + ".", StringComparison.Ordinal))
        {
            usings.Add(identityNamespace);
        }

        foreach (var effect in spec.Effects)
        {
            usings.Add(effect.Primary.Command.InputsNamespace);

            if (effect.Refusal is { } refusal)
            {
                usings.Add(refusal.Command.InputsNamespace);
            }
        }

        if (spec.NotificationDispatchers is { Count: > 0 })
        {
            var moduleNamespace = spec.HandlerNamespace.Split(".Application.", StringSplitOptions.None)[0];
            foreach (var dispatcher in spec.NotificationDispatchers)
            {
                var notification = dispatcher.EndsWith("NotificationDispatcher", StringComparison.Ordinal)
                    ? dispatcher[..^"NotificationDispatcher".Length]
                    : dispatcher;
                usings.Add($"{moduleNamespace}.Application.Notifications.{notification}");
            }
        }

        if (hasAnyRefusal)
        {
            usings.Add(spec.RootNamespace + ".Kernel.Domain");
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
        lines.Add($"namespace {spec.HandlerNamespace};");
        lines.Add("");

        var summary = spec.Title.Length > 0
            ? (spec.Title.EndsWith('.') ? spec.Title : spec.Title + ".")
            : $"Answers {spec.Trigger.EventId}.";
        lines.AddRange(SyncNaming.XmlDocLines(summary, ""));
        lines.Add(SyncNaming.ImplementsLine(spec.ReactionId));

        if (spec.SubscriberNameAttribute)
        {
            var reactionName = spec.ReactionId[(spec.ReactionId.LastIndexOf('.') + 1)..];
            lines.Add($"[SubscriberName(\"{SyncNaming.EscapeLiteral(spec.Module + "." + reactionName)}\")]");
        }

        lines.Add($"internal sealed partial class {spec.ClassName} : IEventHandler<{spec.Trigger.EventType}>");
        lines.Add("{");

        if (hasCommands || (spec.NotificationDispatchers is { Count: > 0 }))
        {
            if (hasCommands)
            {
                lines.Add("    /// <summary>The command mediator the handler dispatches its effect through.</summary>");
                lines.Add("    private readonly ICommandMediator _commands;");
                lines.Add("");
            }

            if (spec.NotificationDispatchers is { Count: > 0 })
            {
                foreach (var dispatcher in spec.NotificationDispatchers)
                {
                    var fieldName = "_" + char.ToLowerInvariant(dispatcher[0]) + dispatcher[1..];
                    lines.Add($"    /// <summary>The dispatcher for {dispatcher}.</summary>");
                    lines.Add($"    private readonly {dispatcher} {fieldName};");
                    lines.Add("");
                }
            }

            lines.Add($"    /// <summary>Initializes a new instance of the <see cref=\"{spec.ClassName}\"/> class.</summary>");

            if (hasCommands)
            {
                lines.Add("    /// <param name=\"commands\">The command mediator the handler dispatches its effect through.</param>");
            }

            if (spec.NotificationDispatchers is { Count: > 0 })
            {
                foreach (var dispatcher in spec.NotificationDispatchers)
                {
                    var paramName = char.ToLowerInvariant(dispatcher[0]) + dispatcher[1..];
                    lines.Add($"    /// <param name=\"{paramName}\">The dispatcher for {dispatcher}.</param>");
                }
            }

            var constructorParams = new List<string>();

            if (hasCommands)
            {
                constructorParams.Add("ICommandMediator commands");
            }

            if (spec.NotificationDispatchers is { Count: > 0 })
            {
                foreach (var dispatcher in spec.NotificationDispatchers)
                {
                    var paramName = char.ToLowerInvariant(dispatcher[0]) + dispatcher[1..];
                    constructorParams.Add($"{dispatcher} {paramName}");
                }
            }

            lines.Add($"    public {spec.ClassName}({string.Join(", ", constructorParams)})");
            lines.Add("    {");

            if (hasCommands)
            {
                lines.Add("        _commands = commands ?? throw new global::System.ArgumentNullException(nameof(commands));");
            }

            if (spec.NotificationDispatchers is { Count: > 0 })
            {
                foreach (var dispatcher in spec.NotificationDispatchers)
                {
                    var fieldName = "_" + char.ToLowerInvariant(dispatcher[0]) + dispatcher[1..];
                    var paramName = char.ToLowerInvariant(dispatcher[0]) + dispatcher[1..];
                    lines.Add($"        {fieldName} = {paramName} ?? throw new global::System.ArgumentNullException(nameof({paramName}));");
                }
            }

            lines.Add("    }");
            lines.Add("");
        }

        lines.Add($"    /// <summary>Handles the <see cref=\"{spec.Trigger.EventType}\"/> fact through the reaction's declared effects.</summary>");
        lines.Add("    /// <param name=\"event\">The trigger event instance.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>A task representing the asynchronous operation.</returns>");
        lines.Add($"    public async Task HandleAsync({spec.Trigger.EventType} @event, CancellationToken cancellationToken = default)");
        lines.Add("    {");
        lines.Add("        global::System.ArgumentNullException.ThrowIfNull(@event);");
        lines.Add("        var skip = false;");
        lines.Add("        ShouldSkip(@event, ref skip);");
        lines.Add("");
        lines.Add("        if (skip)");
        lines.Add("        {");
        lines.Add("            return;");
        lines.Add("        }");

        var multiEffect = spec.Effects.Count > 1;

        for (var index = 0; index < spec.Effects.Count; index++)
        {
            var effect = spec.Effects[index];
            var primary = effect.Primary;
            var suffix = multiEffect ? (index + 1).ToString(CultureInfo.InvariantCulture) : "";
            var cmdVar = "command" + suffix;
            var settingsVar = "settings" + suffix;

            lines.Add("");
            lines.Add($"        var {cmdVar} = {BuildCommandConstruction(primary.Command, primary.ArgumentExpressions)};");
            EmitSettingsBlock(lines, settingsVar, primary.IdempotencyKeyExpression, primary.TenantIdExpression, "        ", spec.SystemIdentityExpression);
            lines.Add(multiEffect
                ? $"        ConfigureSettings(@event, \"{SyncNaming.EscapeLiteral(primary.Command.UseCaseId)}\", ref {settingsVar});"
                : $"        ConfigureSettings(@event, ref {settingsVar});");

            if (effect.Refusal is { } refusal)
            {
                var refusalCmdVar = "refusalCommand" + suffix;
                var refusalSettingsVar = "refusalSettings" + suffix;

                lines.Add("");
                lines.Add("        try");
                lines.Add("        {");
                lines.Add($"            await _commands.SendAsync({cmdVar}, {settingsVar}, cancellationToken).ConfigureAwait(false);");
                lines.Add("        }");
                lines.Add("        catch (LiteBusMessageDeniedException refusal)");
                lines.Add("        {");
                lines.Add($"            var {refusalCmdVar} = {BuildCommandConstruction(refusal.Command, refusal.ArgumentExpressions)};");
                EmitSettingsBlock(lines, refusalSettingsVar, refusal.IdempotencyKeyExpression, refusal.TenantIdExpression, "            ", spec.SystemIdentityExpression);
                lines.Add(multiEffect
                    ? $"            ConfigureRefusalSettings(@event, \"{SyncNaming.EscapeLiteral(refusal.Command.UseCaseId)}\", refusal, ref {refusalSettingsVar});"
                    : $"            ConfigureRefusalSettings(@event, refusal, ref {refusalSettingsVar});");
                lines.Add($"            await _commands.SendAsync({refusalCmdVar}, {refusalSettingsVar}, cancellationToken).ConfigureAwait(false);");
                lines.Add("        }");
            }
            else
            {
                lines.Add($"        await _commands.SendAsync({cmdVar}, {settingsVar}, cancellationToken).ConfigureAwait(false);");
            }
        }

        lines.Add("");
        lines.Add("        Task? customTask = null;");
        lines.Add("        HandleCustomEffects(@event, cancellationToken, ref customTask);");
        lines.Add("");
        lines.Add("        if (customTask is not null)");
        lines.Add("        {");
        lines.Add("            await customTask.ConfigureAwait(false);");
        lines.Add("        }");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Evaluates whether this event delivery should be skipped.</summary>");
        lines.Add("    /// <param name=\"event\">The trigger event instance.</param>");
        lines.Add("    /// <param name=\"skip\">Set to true to skip handling the event.</param>");
        lines.Add($"    partial void ShouldSkip({spec.Trigger.EventType} @event, ref bool skip);");

        if (hasCommands)
        {
            lines.Add("");
            lines.Add("    /// <summary>Adjusts command mediation settings before dispatching a primary command.</summary>");
            lines.Add("    /// <param name=\"event\">The trigger event instance.</param>");

            if (multiEffect)
            {
                lines.Add("    /// <param name=\"commandUseCaseId\">The use case identifier of the command being dispatched.</param>");
                lines.Add("    /// <param name=\"settings\">The mediation settings to customize.</param>");
                lines.Add($"    partial void ConfigureSettings({spec.Trigger.EventType} @event, string commandUseCaseId, ref CommandMediationSettings settings);");
            }
            else
            {
                lines.Add("    /// <param name=\"settings\">The mediation settings to customize.</param>");
                lines.Add($"    partial void ConfigureSettings({spec.Trigger.EventType} @event, ref CommandMediationSettings settings);");
            }
        }

        if (hasAnyRefusal)
        {
            lines.Add("");
            lines.Add("    /// <summary>Adjusts command mediation settings before dispatching a refusal command.</summary>");
            lines.Add("    /// <param name=\"event\">The trigger event instance.</param>");

            if (multiEffect)
            {
                lines.Add("    /// <param name=\"commandUseCaseId\">The use case identifier of the refusal command being dispatched.</param>");
                lines.Add("    /// <param name=\"refusal\">The domain refusal raised by the primary command.</param>");
                lines.Add("    /// <param name=\"settings\">The mediation settings to customize.</param>");
                lines.Add($"    partial void ConfigureRefusalSettings({spec.Trigger.EventType} @event, string commandUseCaseId, LiteBusMessageDeniedException refusal, ref CommandMediationSettings settings);");
            }
            else
            {
                lines.Add("    /// <param name=\"refusal\">The domain refusal raised by the primary command.</param>");
                lines.Add("    /// <param name=\"settings\">The mediation settings to customize.</param>");
                lines.Add($"    partial void ConfigureRefusalSettings({spec.Trigger.EventType} @event, LiteBusMessageDeniedException refusal, ref CommandMediationSettings settings);");
            }
        }

        lines.Add("");
        lines.Add("    /// <summary>Executes custom notification, external-system, or query effects declared by the reaction.</summary>");
        lines.Add("    /// <param name=\"event\">The trigger event instance.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <param name=\"customTask\">Optional task returned by custom effects.</param>");
        lines.Add($"    partial void HandleCustomEffects({spec.Trigger.EventType} @event, CancellationToken cancellationToken, ref Task? customTask);");
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the generated partial schedule class for a job.</summary>
    /// <param name="spec">The resolved job dispatch specification.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderJobScheduleDotnet(JobDispatchSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var kebab = Naming.Kebab(spec.Folder);
        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated/>",
            "#nullable enable",
            "",
            "using System;",
            "",
            $"namespace {spec.JobNamespace};",
            "",
            $"/// <summary>The schedule of the {SyncNaming.EscapeXml(kebab)} job ({SyncNaming.EscapeXml(spec.JobId)}).</summary>",
            SyncNaming.ImplementsLine(spec.JobId, "schedule"),
            $"internal sealed partial class {spec.Folder}Schedule",
            "{",
            "    /// <summary>Gets the job record identifier.</summary>",
            $"    public string JobId => \"{SyncNaming.EscapeLiteral(spec.JobId)}\";",
            "",
            "    /// <summary>Gets the job kind (<c>scheduled</c> or <c>one-off</c>).</summary>",
            $"    public string Kind => \"{SyncNaming.EscapeLiteral(spec.Kind)}\";",
            "",
            "    /// <summary>Gets the ISO 8601 duration or setting identifier the job repeats on.</summary>",
            $"    public string Every => \"{SyncNaming.EscapeLiteral(spec.EveryRaw)}\";",
            "",
            "    /// <summary>Gets the setting identifier supplying the repeat interval, or null when a literal duration is declared.</summary>",
            $"    public string? EverySettingId => {(spec.EverySettingId is { Length: > 0 } everySetting ? $"\"{SyncNaming.EscapeLiteral(everySetting)}\"" : "null")};",
            "",
            "    /// <summary>Gets the resolved repeat interval, or null when the job repeats on cron or startup.</summary>",
            "    public TimeSpan? Interval",
            "    {",
            "        get",
            "        {",
            spec.IntervalTicks is { } intervalTicks
                ? $"            TimeSpan? interval = TimeSpan.FromTicks({intervalTicks.ToString(CultureInfo.InvariantCulture)}L);"
                : "            TimeSpan? interval = null;",
            "            OverrideInterval(ref interval);",
            "            return interval;",
            "        }",
            "    }",
            "",
            "    /// <summary>Gets a value indicating whether the job repeats on a cron expression.</summary>",
            "    public bool HasCron => Cron is not null;",
            "",
            "    /// <summary>Gets the cron expression the job repeats on, or null.</summary>",
            $"    public string? Cron => {(spec.Cron is { Length: > 0 } cron ? $"\"{SyncNaming.EscapeLiteral(cron)}\"" : "null")};",
            "",
            "    /// <summary>Gets a value indicating whether the job runs once at deployment startup.</summary>",
            $"    public bool RunAtStartup => {(spec.RunAtStartup ? "true" : "false")};",
            "",
            "    /// <summary>Gets the setting identifier supplying the schedule time zone, or null.</summary>",
            $"    public string? TimeZoneSettingId => {(spec.TimeZoneSettingId is { Length: > 0 } tzSetting ? $"\"{SyncNaming.EscapeLiteral(tzSetting)}\"" : "null")};",
            "",
            "    /// <summary>Gets the aggregate field reference supplying the schedule time zone, or null.</summary>",
            $"    public string? TimeZoneField => {(spec.TimeZoneField is { Length: > 0 } tzField ? $"\"{SyncNaming.EscapeLiteral(tzField)}\"" : "null")};",
            "",
            "    /// <summary>Gets the resolved IANA time zone identifier, or null when UTC or unresolved.</summary>",
            "    public string? TimeZone",
            "    {",
            "        get",
            "        {",
            spec.TimeZoneLiteral is { Length: > 0 } tzLiteral
                ? $"            string? timeZone = \"{SyncNaming.EscapeLiteral(tzLiteral)}\";"
                : "            string? timeZone = null;",
            "            OverrideTimeZone(ref timeZone);",
            "            return timeZone;",
            "        }",
            "    }",
            "",
            "    /// <summary>Gets the declared batch size limit per pass, or null when unbounded.</summary>",
            $"    public int? BatchSize => {(spec.BatchSize is { } batchSize ? batchSize.ToString(CultureInfo.InvariantCulture) : "null")};",
            "",
            "    /// <summary>Gets a value indicating whether each pass acquires a distributed single-flight lease.</summary>",
            $"    public bool RequiresLease => {(spec.LeaseName is { Length: > 0 } ? "true" : "false")};",
            "",
            "    /// <summary>Gets the declared distributed lease name, or null when no lease is declared.</summary>",
            $"    public string? LeaseName => {(spec.LeaseName is { Length: > 0 } leaseName ? $"\"{SyncNaming.EscapeLiteral(leaseName)}\"" : "null")};",
            "",
            "    /// <summary>Gets the declared distributed lease duration, or null when no lease is declared.</summary>",
            $"    public TimeSpan? LeaseDuration => {(spec.LeaseDurationTicks is { } leaseTicks ? $"TimeSpan.FromTicks({leaseTicks.ToString(CultureInfo.InvariantCulture)}L)" : "null")};",
            "",
            "    /// <summary>Allows a hand-written partial companion to supply or override the resolved repeat interval.</summary>",
            "    /// <param name=\"interval\">The interval value to update.</param>",
            "    partial void OverrideInterval(ref TimeSpan? interval);",
            "",
            "    /// <summary>Allows a hand-written partial companion to supply or override the resolved IANA time zone.</summary>",
            "    /// <param name=\"timeZone\">The time zone identifier to update.</param>",
            "    partial void OverrideTimeZone(ref string? timeZone);",
            "}",
        };

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the generated partial job dispatcher class with hooks for custom selection and effects.</summary>
    /// <param name="spec">The resolved job dispatch specification.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderJobDotnet(JobDispatchSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var hasCommands = spec.PrimaryCommand is not null || spec.RefusalCommand is not null;
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "System",
            "System.Collections.Generic",
            "System.Threading",
            "System.Threading.Tasks",
        };

        if (hasCommands)
        {
            usings.Add("LiteBus.Commands.Abstractions");
            usings.Add("LiteBus.Messaging.Abstractions");
        }

        if (spec.PrimaryCommand is not null)
        {
            usings.Add(spec.PrimaryCommand.InputsNamespace);
        }

        if (spec.RefusalCommand is not null)
        {
            usings.Add(spec.RefusalCommand.InputsNamespace);
            usings.Add(spec.RootNamespace + ".Kernel.Domain");
        }

        if (hasCommands
            && SystemIdentityNamespaceOf(spec.SystemIdentityExpression) is { Length: > 0 } jobIdentityNamespace
            && !string.Equals(jobIdentityNamespace, spec.JobNamespace, StringComparison.Ordinal)
            && !spec.JobNamespace.StartsWith(jobIdentityNamespace + ".", StringComparison.Ordinal))
        {
            usings.Add(jobIdentityNamespace);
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
        lines.Add($"namespace {spec.JobNamespace};");
        lines.Add("");

        var summary = spec.Title.Length > 0
            ? (spec.Title.EndsWith('.') ? spec.Title : spec.Title + ".")
            : $"Runs the {Naming.Kebab(spec.Folder)} job.";
        lines.AddRange(SyncNaming.XmlDocLines(summary, ""));
        lines.Add(SyncNaming.ImplementsLine(spec.JobId));
        lines.Add($"internal sealed partial class {spec.Folder}Job");
        lines.Add("{");

        if (hasCommands)
        {
            lines.Add("    /// <summary>The command mediator the job dispatches each item's command through.</summary>");
            lines.Add("    private readonly ICommandMediator _commands;");
            lines.Add("");
            lines.Add($"    /// <summary>Initializes a new instance of the <see cref=\"{spec.Folder}Job\"/> class.</summary>");
            lines.Add("    /// <param name=\"commands\">The command mediator the job dispatches commands through.</param>");
            lines.Add($"    public {spec.Folder}Job(ICommandMediator commands)");
            lines.Add("    {");
            lines.Add("        _commands = commands ?? throw new ArgumentNullException(nameof(commands));");
            lines.Add("    }");
            lines.Add("");
        }

        lines.Add("    /// <summary>Runs one batch: selects items within the declared batch size, dispatches each command, executes custom effects, and stores the cursor.</summary>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>A task representing the asynchronous batch run.</returns>");
        lines.Add("    public async Task RunBatchAsync(CancellationToken cancellationToken = default)");
        lines.Add("    {");
        lines.Add("        var items = new List<object?>();");
        lines.Add($"        SelectBatch(items, {(spec.BatchSize is { } batchSize ? batchSize.ToString(CultureInfo.InvariantCulture) : "null")});");
        lines.Add("        var processed = 0;");

        if (spec.PrimaryCommand is { } primary)
        {
            lines.Add("");
            lines.Add("        foreach (var item in items)");
            lines.Add("        {");
            lines.Add("            cancellationToken.ThrowIfCancellationRequested();");

            if (primary.Inputs.All(input => !input.Required))
            {
                var emptyArgs = primary.Inputs.Select(_ => "default").ToList();
                lines.Add($"            {primary.MessageName}? command = {BuildCommandConstruction(primary, emptyArgs)};");
            }
            else
            {
                lines.Add($"            {primary.MessageName}? command = null;");
            }

            var hasLiteralJobKey = spec.IdempotencyKeyTemplate is { Length: > 0 } jobKeyTemplate
                && !jobKeyTemplate.Contains('{', StringComparison.Ordinal);
            var initialKeyExpr = hasLiteralJobKey
                ? $"\"{SyncNaming.EscapeLiteral(spec.IdempotencyKeyTemplate!)}\""
                : null;
            EmitSettingsBlock(lines, "settings", initialKeyExpr, null, "            ", spec.SystemIdentityExpression);
            lines.Add("            CreateCommand(item, ref command, ref settings);");
            lines.Add("");
            lines.Add("            if (command is null)");
            lines.Add("            {");
            lines.Add("                continue;");
            lines.Add("            }");

            if (spec.RefusalCommand is { } refusal)
            {
                lines.Add("");
                lines.Add("            try");
                lines.Add("            {");
                lines.Add("                await _commands.SendAsync(command, settings, cancellationToken).ConfigureAwait(false);");
                lines.Add("            }");
                lines.Add("            catch (LiteBusMessageDeniedException refusal)");
                lines.Add("            {");
                lines.Add($"                {refusal.MessageName}? refusalCommand = null;");
                EmitSettingsBlock(lines, "refusalSettings", null, null, "            ", spec.SystemIdentityExpression);
                lines.Add("                CreateRefusalCommand(item, refusal, ref refusalCommand, ref refusalSettings);");
                lines.Add("");
                lines.Add("                if (refusalCommand is not null)");
                lines.Add("                {");
                lines.Add("                    await _commands.SendAsync(refusalCommand, refusalSettings, cancellationToken).ConfigureAwait(false);");
                lines.Add("                }");
                lines.Add("            }");
            }
            else
            {
                lines.Add("");
                lines.Add("            await _commands.SendAsync(command, settings, cancellationToken).ConfigureAwait(false);");
            }

            lines.Add("");
            lines.Add("            processed++;");
            lines.Add("        }");
        }

        lines.Add("");
        lines.Add("        Task? customTask = null;");
        lines.Add("        ExecuteCustomEffects(processed, cancellationToken, ref customTask);");
        lines.Add("");
        lines.Add("        if (customTask is not null)");
        lines.Add("        {");
        lines.Add("            await customTask.ConfigureAwait(false);");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        StoreCursor(processed);");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Selects the next batch of items for this job run.</summary>");
        lines.Add("    /// <param name=\"items\">The list receiving selected items.</param>");
        lines.Add("    /// <param name=\"batchSize\">The configured batch size limit, or null.</param>");
        lines.Add("    partial void SelectBatch(List<object?> items, int? batchSize);");

        if (spec.PrimaryCommand is { } primaryCmd)
        {
            lines.Add("");
            lines.Add("    /// <summary>Builds the command and mediation settings for one selected item.</summary>");
            lines.Add("    /// <param name=\"item\">The selected item.</param>");
            lines.Add("    /// <param name=\"command\">The command instance to dispatch, or null to skip the item.</param>");
            lines.Add("    /// <param name=\"settings\">The mediation settings carrying tenant identity and occurrence idempotency key.</param>");
            lines.Add($"    partial void CreateCommand(object? item, ref {primaryCmd.MessageName}? command, ref CommandMediationSettings settings);");
        }

        if (spec.RefusalCommand is { } refusalCmd)
        {
            lines.Add("");
            lines.Add("    /// <summary>Builds the refusal-recording command when the primary command raises a domain refusal.</summary>");
            lines.Add("    /// <param name=\"item\">The selected item.</param>");
            lines.Add("    /// <param name=\"refusal\">The domain refusal exception.</param>");
            lines.Add("    /// <param name=\"command\">The refusal command to dispatch, or null to ignore.</param>");
            lines.Add("    /// <param name=\"settings\">The mediation settings for the refusal command.</param>");
            lines.Add($"    partial void CreateRefusalCommand(object? item, LiteBusMessageDeniedException refusal, ref {refusalCmd.MessageName}? command, ref CommandMediationSettings settings);");
        }

        lines.Add("");
        lines.Add("    /// <summary>Executes custom notification, external-system, or query effects declared by the job.</summary>");
        lines.Add("    /// <param name=\"processedCount\">The number of items processed in this batch.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <param name=\"customTask\">Optional task returned by custom effects.</param>");
        lines.Add("    partial void ExecuteCustomEffects(int processedCount, CancellationToken cancellationToken, ref Task? customTask);");
        lines.Add("");
        lines.Add("    /// <summary>Persists the batch cursor after processing completes.</summary>");
        lines.Add("    /// <param name=\"processedCount\">The number of items processed in this batch.</param>");
        lines.Add("    partial void StoreCursor(int processedCount);");
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Resolves one trigger event record (<c>domain-event</c>, <c>module-event</c>, or <c>integration-event</c>).</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The active sync target.</param>
    /// <param name="ownerId">The reaction or process identifier for error reporting.</param>
    /// <param name="rawTriggerId">The raw trigger identifier.</param>
    /// <param name="allowIntegration">Whether <c>integration-event</c> triggers are allowed.</param>
    /// <param name="resolved">The resolved trigger descriptor on success.</param>
    /// <param name="error">The sync error message on failure.</param>
    /// <returns>True when resolved; otherwise false.</returns>
    internal static bool TryResolveTrigger(
        ProjectModel model,
        SyncTarget target,
        string ownerId,
        string rawTriggerId,
        bool allowIntegration,
        out ResolvedTrigger? resolved,
        out string? error)
    {
        resolved = null;
        error = null;
        var bare = Naming.StripFragment(rawTriggerId);

        if (!Identifiers.TrySplit(bare, out var kind, out var home, out var eventName)
            || home is null
            || eventName.Length == 0
            || (kind is not ("module-event" or "domain-event") && (!allowIntegration || kind != "integration-event")))
        {
            error = $"Record '{ownerId}' trigger '{rawTriggerId}' names no valid event identifier.";
            return false;
        }

        if (!model.ById.TryGetValue(bare, out var trigger) || trigger.Derived || trigger.Type != kind)
        {
            error = $"Record '{ownerId}' trigger '{rawTriggerId}' names no declared {kind} record.";
            return false;
        }

        var factStem = eventName.StartsWith(home + "-", StringComparison.OrdinalIgnoreCase)
            ? eventName
            : home + "-" + eventName;
        var factFolder = "On" + Naming.Pascal(factStem);

        if (kind == RecordTypes.DomainEvent)
        {
            var domainModule = ResolveDomainEventModule(model, trigger, home);
            var domainTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "domain-events" && item.Stack == "dotnet")
                ?? target;
            var domainModuleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, domainTarget, domainModule);
            var fallbackNamespace = ResolveDomainModuleNamespace(model, target, domainModule)
                + ".Domain." + Naming.PluralPascal(home) + ".Events";
            var (eventType, eventNamespace) = SyncPlan.ResolveDomainEventType(
                model,
                domainModuleFolder,
                bare,
                home,
                eventName,
                fallbackNamespace);
            var fields = ReadTriggerObjectFields(trigger.Objects(RecordFields.Fields));

            resolved = new ResolvedTrigger(bare, eventType, eventNamespace, factFolder, fields);
            return true;
        }

        var contractTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "contract-events" && item.Stack == "dotnet")
            ?? target;

        if (kind == RecordTypes.ModuleEvent)
        {
            var translates = trigger.Field(RecordFields.Translates);
            Record? domainEvent = null;
            string? aggregate = null;
            string? domainEventName = null;

            if (translates is { Length: > 0 }
                && Identifiers.TrySplit(Naming.StripFragment(translates), out var translatedKind, out var domAgg, out var domName)
                && translatedKind == RecordTypes.DomainEvent
                && domAgg is { Length: > 0 }
                && domName.Length > 0
                && model.ById.TryGetValue(Naming.StripFragment(translates), out domainEvent)
                && !domainEvent.Derived
                && domainEvent.Type == RecordTypes.DomainEvent)
            {
                aggregate = domAgg;
                domainEventName = domName;
            }
            else
            {
                error = $"Record '{ownerId}' trigger '{rawTriggerId}' translates no declared domain event.";
                return false;
            }

            var module = trigger.Module ?? home;
            var plural = Naming.PluralPascal(aggregate);
            var eventNamespace = SyncNaming.ResolveModule(contractTarget.Namespace, module) + $".Contracts.{plural}.Events";
            var eventType = SyncNaming.ModulePascal(aggregate) + SyncNaming.ModulePascal(domainEventName) + "ModuleEvent";
            var domainFields = ReadTriggerObjectFields(domainEvent.Objects(RecordFields.Fields))
                .ToDictionary(field => field.Name, StringComparer.OrdinalIgnoreCase);
            var fields = new List<TriggerField>();

            if (trigger.Raw.ValueKind == JsonValueKind.Object
                && trigger.Raw.TryGetProperty(RecordFields.Fields, out var entries)
                && entries.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in entries.EnumerateArray())
                {
                    if (entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 } fieldName)
                    {
                        if (domainFields.TryGetValue(fieldName, out var matched))
                        {
                            fields.Add(matched);
                        }
                        else
                        {
                            fields.Add(new TriggerField(fieldName, ScaffoldNaming.PropertyName(fieldName), "text", null, true));
                        }
                    }
                    else if (entry.ValueKind == JsonValueKind.Object)
                    {
                        fields.AddRange(ReadTriggerObjectFields([entry]));
                    }
                }
            }

            resolved = new ResolvedTrigger(bare, eventType, eventNamespace, factFolder, fields);
            return true;
        }

        // Integration event
        var integrationTranslates = trigger.Field(RecordFields.Translates);
        string? integrationAggregate = null;

        if (integrationTranslates is { Length: > 0 }
            && Identifiers.TrySplit(Naming.StripFragment(integrationTranslates), out var intKind, out var intAgg, out _)
            && intKind == RecordTypes.DomainEvent
            && intAgg is { Length: > 0 })
        {
            integrationAggregate = intAgg;
        }

        var intModule = trigger.Module ?? home;
        var intPlural = Naming.PluralPascal(integrationAggregate ?? eventName);
        var intNamespace = SyncNaming.ResolveModule(contractTarget.Namespace, intModule) + $".Contracts.{intPlural}.Events";
        var intType = SyncNaming.ModulePascal(eventName) + "IntegrationEvent";
        var intObjectFields = ReadTriggerObjectFields(trigger.Objects(RecordFields.Fields));
        var intFields = intObjectFields.Count > 0
            ? intObjectFields
            : trigger.Strings(RecordFields.Fields)
                .Where(value => value.Length > 0)
                .Select(value => new TriggerField(value, ScaffoldNaming.PropertyName(value), "text", null, true))
                .ToList();

        resolved = new ResolvedTrigger(bare, intType, intNamespace, factFolder, intFields);
        return true;
    }

    /// <summary>Resolves one command use case record with its message type, namespace, inputs, and idempotency settings.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The active sync target.</param>
    /// <param name="ownerId">The owner record identifier for error messages.</param>
    /// <param name="rawUseCaseId">The command use case identifier.</param>
    /// <param name="resolved">The resolved command descriptor on success.</param>
    /// <param name="error">The error message on failure.</param>
    /// <returns>True when resolved; otherwise false.</returns>
    internal static bool TryResolveCommand(
        ProjectModel model,
        SyncTarget target,
        string ownerId,
        string rawUseCaseId,
        out ResolvedCommand? resolved,
        out string? error)
    {
        resolved = null;
        error = null;
        var bare = Naming.StripFragment(rawUseCaseId);

        if (!Identifiers.TrySplit(bare, out var kind, out var module, out var useCaseName)
            || module is null
            || useCaseName.Length == 0
            || kind != RecordTypes.UseCase)
        {
            error = $"Record '{ownerId}' references '{rawUseCaseId}', which is not a use case.";
            return false;
        }

        if (!model.ById.TryGetValue(bare, out var record) || record.Derived || record.Type != RecordTypes.UseCase)
        {
            error = $"Record '{ownerId}' references '{rawUseCaseId}', which names no declared use case record.";
            return false;
        }

        if (record.Field(RecordFields.Kind) != "command")
        {
            error = $"Record '{ownerId}' references '{rawUseCaseId}', which is a {record.Field(RecordFields.Kind) ?? "typeless"} use case, not a command.";
            return false;
        }

        var messagesTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "use-case-messages" && item.Stack == "dotnet")
            ?? target;
        var stem = Naming.Pascal(useCaseName);
        var messageName = stem + "Command";
        var segment = AggregateSegmentOf(model, record);
        var isPublic = IsPublicMessage(messagesTarget, record);
        var moduleNamespace = SyncNaming.ResolveModule(messagesTarget.Namespace, module);
        var homeNamespace = isPublic
            ? segment is null
                ? $"{moduleNamespace}.Contracts.Module.{stem}"
                : $"{moduleNamespace}.Contracts.{segment}.{stem}"
            : segment is null
                ? $"{moduleNamespace}.Application.UseCases.Module.{stem}"
                : $"{moduleNamespace}.Application.UseCases.{segment}.{stem}";
        var inputs = ScaffoldPlan.ReadInputs(record)
            .Where(input => !string.Equals(input.Origin, "derived", StringComparison.Ordinal))
            .ToList();
        var (keyed, keyTemplate) = IdempotencyOf(record);
        var requiresTenant = RequiresTenant(record);

        resolved = new ResolvedCommand(
            bare,
            module,
            messageName,
            homeNamespace + ".Inputs",
            messagesTarget.RecordStyle,
            inputs,
            keyed,
            keyTemplate,
            requiresTenant);
        return true;
    }

    /// <summary>Builds a command construction expression using either positional arguments or init properties.</summary>
    /// <param name="command">The target command descriptor.</param>
    /// <param name="argumentExpressions">The argument expressions in input order.</param>
    /// <returns>The C# construction expression.</returns>
    internal static string BuildCommandConstruction(ResolvedCommand command, IReadOnlyList<string> argumentExpressions)
    {
        if (argumentExpressions.Count == 0)
        {
            return $"new {command.MessageName}()";
        }

        var useInit = command.RecordStyle == "init-properties"
            || (command.RecordStyle is null && command.Inputs.Count > InitPropertiesThreshold);

        if (useInit)
        {
            var assignments = command.Inputs
                .Select((input, index) => $"{ScaffoldNaming.PropertyName(input.Name)} = {argumentExpressions[index]}");
            return $"new {command.MessageName} {{ {string.Join(", ", assignments)} }}";
        }

        return $"new {command.MessageName}({string.Join(", ", argumentExpressions)})";
    }

    /// <summary>Emits a <c>CommandMediationSettings</c> local variable declaration with optional tenant identity and supplied idempotency key.</summary>
    /// <param name="lines">The output lines list.</param>
    /// <param name="variableName">The variable name to emit.</param>
    /// <param name="idempotencyKeyExpression">Optional idempotency key expression.</param>
    /// <param name="tenantIdExpression">Optional tenant identifier expression.</param>
    /// <param name="indent">The indentation prefix.</param>
    /// <param name="systemIdentityExpression">Optional C# expression supplying the system mediation identity; defaults to <c>ExecutionIdentity.System</c>.</param>
    internal static void EmitSettingsBlock(
        List<string> lines,
        string variableName,
        string? idempotencyKeyExpression,
        string? tenantIdExpression,
        string indent,
        string? systemIdentityExpression = null)
    {
        var systemBase = systemIdentityExpression?.Trim() is { Length: > 0 } configured ? configured : "ExecutionIdentity.System";
        var identityExpression = tenantIdExpression is { Length: > 0 }
            ? $"{systemBase} with {{ TenantId = {tenantIdExpression} }}"
            : systemBase;

        if (idempotencyKeyExpression is null)
        {
            lines.Add($"{indent}var {variableName} = new CommandMediationSettings {{ Identity = {identityExpression} }};");
            return;
        }

        lines.Add($"{indent}var {variableName} = new CommandMediationSettings");
        lines.Add($"{indent}{{");
        lines.Add($"{indent}    Identity = {identityExpression},");
        lines.Add($"{indent}    Items =");
        lines.Add($"{indent}    {{");
        lines.Add($"{indent}        [nameof(SuppliedIdempotencyKey)] = new SuppliedIdempotencyKey({idempotencyKeyExpression}),");
        lines.Add($"{indent}    }},");
        lines.Add($"{indent}}};");
    }

    /// <summary>Finds a tenant-carrying field among trigger event fields or process state inputs.</summary>
    /// <param name="fields">The candidate fields.</param>
    /// <returns>The PascalCase property name of the tenant field, or null when none exists.</returns>
    internal static string? FindTenantProperty(IEnumerable<TriggerField> fields)
    {
        foreach (var field in fields)
        {
            if (IsTenantField(field.Name, field.Identifies))
            {
                return field.PropertyName;
            }
        }

        return null;
    }

    /// <summary>Whether a field name or <c>identifies</c> value denotes a tenant scope field.</summary>
    /// <param name="name">The field name.</param>
    /// <param name="identifies">The optional <c>identifies</c> target.</param>
    /// <returns>True when the field identifies a tenant or workspace scope.</returns>
    internal static bool IsTenantField(string name, string? identifies)
    {
        if (SyncNaming.TrySplitAggregateIdentifies(identifies, out _, out var aggName)
            && aggName is "tenant" or "workspace" or "organization")
        {
            return true;
        }

        return name.Equals("tenantId", StringComparison.OrdinalIgnoreCase)
            || name.Equals("workspaceId", StringComparison.OrdinalIgnoreCase)
            || name.Equals("organizationId", StringComparison.OrdinalIgnoreCase)
            || name.Equals("tenant", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Reports the mapping failures of one reaction: a <c>shape-refused</c> audit entry for every
    ///     trigger a hand-written handler already suppresses, and sync errors only when an unsuppressed
    ///     trigger still needs the generated dispatch.
    /// </summary>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="reactionId">The reaction record identifier.</param>
    /// <param name="triggerPlans">The per-trigger generated paths and hand-written suppressors, computed before mapping.</param>
    /// <param name="mappingErrors">The mapping failures collected locally instead of the sync error list.</param>
    /// <param name="errors">The sync error list appended to when an unsuppressed trigger remains.</param>
    private static void ReportReactionMappingFailures(
        ProjectModel model,
        string module,
        string reactionId,
        IReadOnlyList<(ResolvedTrigger Trigger, string ClassName, string Dir, string GeneratedPath, (string File, string TypeName)? Suppressor)> triggerPlans,
        List<string> mappingErrors,
        List<string> errors)
    {
        var bypass = SyncPlan.CurrentOptions.BypassSuppression;
        var reason = string.Join("; ", mappingErrors);
        var hasUnsuppressed = false;

        foreach (var plan in triggerPlans)
        {
            if (plan.Suppressor is { } found && !bypass)
            {
                RecordShapeRefused(model, module, reactionId, plan.GeneratedPath, found.File, reason);
            }
            else
            {
                hasUnsuppressed = true;
            }
        }

        if (hasUnsuppressed)
        {
            errors.AddRange(mappingErrors);
        }
    }

    /// <summary>
    ///     Collects generated process files through <see cref="ProcessDispatchRenderer" />, demoting a
    ///     process mapping failure to a <c>shape-refused</c> audit entry when a hand-written
    ///     <c>*ProcessOrchestrator.cs</c>, <c>*Orchestrator.cs</c>, or <c>*Saga.cs</c> file already
    ///     handles the process, instead of reporting it as a sync error.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated <c>reaction-dispatch</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list to append sync-time contract errors to.</param>
    internal static void CollectProcesses(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        List<string> errors)
    {
        var suppressed = new Dictionary<string, (string Module, string GeneratedPath, string SuppressorPath)>(StringComparer.Ordinal);

        if (!SyncPlan.CurrentOptions.BypassSuppression)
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

                var stem = Naming.Pascal(processName);
                var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
                var dir = Path.Combine(moduleFolder, "Application", "Processes", stem);
                var orchestratorName = stem + "ProcessOrchestrator";
                var suppressorPath = FindProcessSuppressor(dir, orchestratorName, process.Id);

                if (suppressorPath is not null)
                {
                    suppressed[process.Id] = (module, Path.Combine(dir, orchestratorName + ".generated.cs"), suppressorPath);
                }
            }
        }

        var processErrors = new List<string>();
        ProcessDispatchRenderer.Collect(model, target, files, processErrors);
        var refused = new HashSet<string>(StringComparer.Ordinal);

        foreach (var error in processErrors)
        {
            string? matchedId = null;

            foreach (var candidateId in suppressed.Keys)
            {
                if (error.Contains(candidateId, StringComparison.Ordinal))
                {
                    matchedId = candidateId;
                    break;
                }
            }

            if (matchedId is null)
            {
                errors.Add(error);
                continue;
            }

            if (refused.Add(matchedId))
            {
                var (module, generatedPath, suppressorPath) = suppressed[matchedId];
                RecordShapeRefused(model, module, matchedId, generatedPath, suppressorPath, error);
            }
        }
    }

    /// <summary>
    ///     Finds a hand-written process orchestrator file in <paramref name="dir"/> that handles
    ///     <paramref name="processId"/>: the exact overriding <c>{Stem}ProcessOrchestrator.cs</c>, or any
    ///     other non-generated <c>*Orchestrator.cs</c> or <c>*Saga.cs</c> file in the process folder that
    ///     does not mark a different process. A thin partial companion of the generated orchestrator
    ///     does not suppress, because the generated half is still needed.
    /// </summary>
    /// <param name="dir">The process folder under <c>Application/Processes/</c>.</param>
    /// <param name="orchestratorName">The generated orchestrator class name.</param>
    /// <param name="processId">The process record identifier.</param>
    /// <returns>The hand-written orchestrator file path, or null when none handles the process.</returns>
    private static string? FindProcessSuppressor(string dir, string orchestratorName, string processId)
    {
        var exactHandFile = Path.Combine(dir, orchestratorName + ".cs");

        if (HandWrittenTypeOverrides(exactHandFile, orchestratorName, ["Steps", "CompleteAsync", "CorrelationKey", "CreateInitialState"]))
        {
            return exactHandFile;
        }

        if (!Directory.Exists(dir))
        {
            return null;
        }

        IEnumerable<string> candidates;

        try
        {
            candidates = Directory.EnumerateFiles(dir, "*.cs", SearchOption.TopDirectoryOnly)
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        foreach (var candidate in candidates)
        {
            var fileName = Path.GetFileName(candidate);

            if (candidate.Contains(".generated.", StringComparison.OrdinalIgnoreCase)
                || SyncPlan.IsDeletedPath(candidate)
                || (!fileName.EndsWith("Orchestrator.cs", StringComparison.OrdinalIgnoreCase)
                    && !fileName.EndsWith("Saga.cs", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            string text;

            try
            {
                text = File.ReadAllText(candidate);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            var markedProcesses = ExtractImplementedProcessIds(text);

            if (markedProcesses.Count > 0 && !markedProcesses.Contains(processId))
            {
                continue;
            }

            var root = CSharpSyntaxTree.ParseText(text, path: candidate).GetCompilationUnitRoot();
            var orchestratorType = root.DescendantNodes()
                .OfType<TypeDeclarationSyntax>()
                .FirstOrDefault(type => type.Identifier.ValueText.EndsWith("Orchestrator", StringComparison.Ordinal)
                    || type.Identifier.ValueText.EndsWith("Saga", StringComparison.Ordinal));

            if (orchestratorType is null)
            {
                continue;
            }

            if (string.Equals(orchestratorType.Identifier.ValueText, orchestratorName, StringComparison.Ordinal)
                && !HandWrittenTypeOverrides(candidate, orchestratorName, ["Steps", "CompleteAsync", "CorrelationKey", "CreateInitialState"]))
            {
                continue;
            }

            return candidate;
        }

        return null;
    }

    /// <summary>Extracts <c>&lt;implements&gt;process/...&lt;/implements&gt;</c> process identifiers from source text.</summary>
    /// <param name="text">The C# source text.</param>
    /// <returns>The normalized process identifiers declared in XML <c>&lt;implements&gt;</c> marks.</returns>
    private static HashSet<string> ExtractImplementedProcessIds(string text)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        const string openTag = "<implements>";
        const string closeTag = "</implements>";
        var index = 0;

        while (index < text.Length)
        {
            var start = text.IndexOf(openTag, index, StringComparison.Ordinal);

            if (start < 0)
            {
                break;
            }

            start += openTag.Length;
            var end = text.IndexOf(closeTag, start, StringComparison.Ordinal);

            if (end < 0)
            {
                break;
            }

            var value = Naming.StripFragment(text[start..end].Trim());

            if (value.StartsWith("process/", StringComparison.Ordinal))
            {
                ids.Add(value);
            }

            index = end + closeTag.Length;
        }

        return ids;
    }

    /// <summary>Records one shape-refused audit entry for a reaction-dispatch file that cannot be safely generated or adopted.</summary>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="recordId">The reaction or job record identifier.</param>
    /// <param name="targetPath">The absolute generated file path.</param>
    /// <param name="suppressorPath">The optional absolute hand-written file path.</param>
    /// <param name="reason">The refusal reason.</param>
    private static void RecordShapeRefused(ProjectModel model, string module, string recordId, string targetPath, string? suppressorPath, string reason) =>
        SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
            "reaction-dispatch",
            module,
            recordId,
            RelativePathOf(model, targetPath),
            "shape-refused",
            suppressorPath is null ? null : RelativePathOf(model, suppressorPath),
            "shape-gate",
            reason));

    /// <summary>Records one suppressed audit entry for a reaction-dispatch file a hand-written file replaces.</summary>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="recordId">The reaction or job record identifier.</param>
    /// <param name="targetPath">The absolute generated file path.</param>
    /// <param name="suppressorPath">The absolute hand-written suppressor path.</param>
    /// <param name="reason">The suppression reason.</param>
    private static void RecordSuppressed(ProjectModel model, string module, string recordId, string targetPath, string suppressorPath, string reason) =>
        SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
            "reaction-dispatch",
            module,
            recordId,
            RelativePathOf(model, targetPath),
            "suppressed",
            RelativePathOf(model, suppressorPath),
            "non-partial-type",
            reason));

    /// <summary>
    ///     Finds an existing hand-written <c>*EventHandler.cs</c> in <paramref name="dir"/> that suppresses
    ///     generating <paramref name="className"/>: either the exact <c>{className}.cs</c> overriding handler,
    ///     or any non-generated <c>*EventHandler.cs</c> in the same trigger folder (unless it explicitly marks
    ///     a different reaction or is a non-overriding partial companion of <paramref name="className"/>).
    /// </summary>
    /// <param name="dir">The trigger folder under <c>Application/Reactions/</c>.</param>
    /// <param name="className">The generated handler class name.</param>
    /// <param name="reactionId">The reaction record identifier.</param>
    /// <returns>The suppressing file path and declared type name, or null when none suppresses.</returns>
    private static (string File, string TypeName)? FindReactionSuppressor(string dir, string className, string reactionId)
    {
        var exactHandFile = Path.Combine(dir, className + ".cs");

        if (HandWrittenTypeOverrides(exactHandFile, className, ["HandleAsync", "Handle"]))
        {
            return (exactHandFile, className);
        }

        if (!Directory.Exists(dir))
        {
            return null;
        }

        IEnumerable<string> candidates;
        try
        {
            candidates = Directory.EnumerateFiles(dir, "*EventHandler.cs", SearchOption.TopDirectoryOnly)
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        foreach (var candidate in candidates)
        {
            if (candidate.Contains(".generated.", StringComparison.OrdinalIgnoreCase)
                || SyncPlan.IsDeletedPath(candidate)
                || string.Equals(candidate, exactHandFile, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string text;
            try
            {
                text = File.ReadAllText(candidate);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            var markedReactions = ExtractImplementedReactionIds(text);
            if (markedReactions.Count > 0 && !markedReactions.Contains(reactionId))
            {
                continue;
            }

            var root = CSharpSyntaxTree.ParseText(text, path: candidate).GetCompilationUnitRoot();
            var handlerType = root.DescendantNodes()
                .OfType<TypeDeclarationSyntax>()
                .FirstOrDefault(type => type.Identifier.ValueText.EndsWith("EventHandler", StringComparison.Ordinal));

            if (handlerType is null)
            {
                continue;
            }

            var declaredName = handlerType.Identifier.ValueText;

            if (string.Equals(declaredName, className, StringComparison.Ordinal)
                && !HandWrittenTypeOverrides(candidate, className, ["HandleAsync", "Handle"]))
            {
                continue;
            }

            return (candidate, declaredName);
        }

        return null;
    }

    /// <summary>Extracts <c>&lt;implements&gt;reaction/...&lt;/implements&gt;</c> reaction identifiers from source text.</summary>
    /// <param name="text">The C# source text.</param>
    /// <returns>The normalized reaction identifiers declared in XML <c>&lt;implements&gt;</c> marks.</returns>
    private static HashSet<string> ExtractImplementedReactionIds(string text)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        const string openTag = "<implements>";
        const string closeTag = "</implements>";
        var index = 0;

        while (index < text.Length)
        {
            var start = text.IndexOf(openTag, index, StringComparison.Ordinal);
            if (start < 0)
            {
                break;
            }

            start += openTag.Length;
            var end = text.IndexOf(closeTag, start, StringComparison.Ordinal);
            if (end < 0)
            {
                break;
            }

            var value = Naming.StripFragment(text[start..end].Trim());
            if (value.StartsWith("reaction/", StringComparison.Ordinal))
            {
                ids.Add(value);
            }

            index = end + closeTag.Length;
        }

        return ids;
    }

    /// <summary>Returns any class-level attributes on <paramref name="typeName"/> in <paramref name="filePath"/> that <c>reaction-dispatch</c> does not emit.</summary>
    /// <param name="filePath">The hand-written handler file path.</param>
    /// <param name="typeName">The handler type name.</param>
    /// <returns>The unrendered attribute names in source order.</returns>
    private static List<string> UnrenderedClassAttributes(string filePath, string typeName)
    {
        if (SyncPlan.IsDeletedPath(filePath) || !File.Exists(filePath))
        {
            return [];
        }

        string text;
        try
        {
            text = File.ReadAllText(filePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }

        var root = CSharpSyntaxTree.ParseText(text, path: filePath).GetCompilationUnitRoot();
        var declaration = root.DescendantNodes()
            .OfType<TypeDeclarationSyntax>()
            .FirstOrDefault(candidate => string.Equals(candidate.Identifier.ValueText, typeName, StringComparison.Ordinal));

        if (declaration is null)
        {
            return [];
        }

        var unrendered = new List<string>();

        foreach (var list in declaration.AttributeLists)
        {
            foreach (var attribute in list.Attributes)
            {
                var rawName = attribute.Name.ToString();
                var dot = rawName.LastIndexOf('.');
                var simple = dot >= 0 ? rawName[(dot + 1)..] : rawName;

                if (simple is "SubscriberName" or "SubscriberNameAttribute"
                    or "GeneratedCode" or "GeneratedCodeAttribute"
                    or "Implements" or "ImplementsAttribute"
                    or "CompilerGenerated" or "CompilerGeneratedAttribute")
                {
                    continue;
                }

                unrendered.Add(simple);
            }
        }

        return unrendered;
    }

    /// <summary>Checks whether any dispatched command has required, positional, or declared inputs that reaction dispatch could not map from the event.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The active sync target.</param>
    /// <param name="mappedEffects">The mapped dispatch pairs for one trigger.</param>
    /// <param name="reason">The refusal reason when an unmappable command shape is found.</param>
    /// <returns>True when any command construction would be incomplete or invalid; otherwise false.</returns>
    private static bool HasUnmappedCommandShape(
        ProjectModel model,
        SyncTarget target,
        IReadOnlyList<MappedEffectPair> mappedEffects,
        out string reason)
    {
        foreach (var effect in mappedEffects)
        {
            if (IsUnmappedCommandDispatch(model, target, effect.Primary, out reason))
            {
                return true;
            }

            if (effect.Refusal is not null && IsUnmappedCommandDispatch(model, target, effect.Refusal, out reason))
            {
                return true;
            }
        }

        reason = "";
        return false;
    }

    /// <summary>Checks one mapped command dispatch against its YAML inputs and any on-disk C# message declaration.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The active sync target.</param>
    /// <param name="dispatch">The mapped command dispatch.</param>
    /// <param name="reason">The refusal reason when unmapped inputs or required/positional members exist.</param>
    /// <returns>True when the dispatch cannot safely construct the target command; otherwise false.</returns>
    private static bool IsUnmappedCommandDispatch(
        ProjectModel model,
        SyncTarget target,
        MappedDispatch dispatch,
        out string reason)
    {
        var command = dispatch.Command;
        model.ById.TryGetValue(command.UseCaseId, out var cmdRecord);

        if (dispatch.ArgumentExpressions.Count == 0
            && cmdRecord is not null
            && cmdRecord.Objects(RecordFields.Inputs).Any(node => SyncPlan.IsTopLevelFieldName(SyncPlan.EntryText(node, RecordFields.Name))))
        {
            reason = $"Command '{command.MessageName}' ({command.UseCaseId}) declares inputs omitted by reaction-dispatch (such as origin: derived inputs); refusing empty command construction.";
            return true;
        }

        var mappedProperties = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var passedProperties = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var index = 0; index < command.Inputs.Count; index++)
        {
            var propName = ScaffoldNaming.PropertyName(command.Inputs[index].Name);
            passedProperties.Add(propName);

            if (index < dispatch.ArgumentExpressions.Count
                && !string.Equals(dispatch.ArgumentExpressions[index], "default", StringComparison.Ordinal))
            {
                mappedProperties.Add(propName);
            }
        }

        foreach (var file in FindCommandMessageFiles(model, target, cmdRecord, command))
        {
            string text;
            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            var root = CSharpSyntaxTree.ParseText(text, path: file).GetCompilationUnitRoot();

            foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (!string.Equals(declaration.Identifier.ValueText, command.MessageName, StringComparison.Ordinal))
                {
                    continue;
                }

                var positionalCount = 0;

                if (declaration.ParameterList is { Parameters: var parameters })
                {
                    for (var index = 0; index < parameters.Count; index++)
                    {
                        var parameter = parameters[index];
                        if (parameter.Default is not null)
                        {
                            continue;
                        }

                        positionalCount++;
                        var paramName = parameter.Identifier.ValueText;

                        if (index >= dispatch.ArgumentExpressions.Count)
                        {
                            reason = $"Command '{command.MessageName}' on disk declares positional parameter '{paramName}' that reaction-dispatch cannot populate.";
                            return true;
                        }
                    }
                }

                var settableCount = 0;

                foreach (var property in declaration.Members.OfType<PropertyDeclarationSyntax>())
                {
                    if (property.ExplicitInterfaceSpecifier is not null
                        || property.Identifier.IsMissing
                        || property.ExpressionBody is not null
                        || property.Initializer is not null
                        || !property.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PublicKeyword))
                        || property.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword)))
                    {
                        continue;
                    }

                    var hasSetOrInit = property.AccessorList is { Accessors: var accessors }
                        && accessors.Any(accessor => accessor.IsKind(SyntaxKind.InitAccessorDeclaration) || accessor.IsKind(SyntaxKind.SetAccessorDeclaration));

                    if (!hasSetOrInit)
                    {
                        continue;
                    }

                    var propName = property.Identifier.ValueText;

                    if (string.Equals(propName, "IdempotencyKey", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    settableCount++;
                    var isRequired = property.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.RequiredKeyword));

                    if (!passedProperties.Contains(propName) && (isRequired || !IsNullableTypeSyntax(property.Type)))
                    {
                        reason = $"Command '{command.MessageName}' on disk declares property '{propName}' that reaction-dispatch cannot populate.";
                        return true;
                    }

                    if (isRequired && !mappedProperties.Contains(propName))
                    {
                        reason = $"Command '{command.MessageName}' on disk requires '{propName}', which is not mapped from the trigger event.";
                        return true;
                    }
                }

                if (dispatch.ArgumentExpressions.Count == 0 && (positionalCount > 0 || settableCount > 0))
                {
                    reason = $"Command '{command.MessageName}' on disk requires inputs; refusing empty command construction.";
                    return true;
                }
            }
        }

        reason = "";
        return false;
    }

    /// <summary>Returns whether a C# type syntax node is syntactically nullable (for example <c>string?</c> or <c>Nullable&lt;T&gt;</c>).</summary>
    /// <param name="type">The type syntax node, or null.</param>
    /// <returns>True when nullable; otherwise false.</returns>
    private static bool IsNullableTypeSyntax(TypeSyntax? type) =>
        type is NullableTypeSyntax
        || (type is GenericNameSyntax generic && string.Equals(generic.Identifier.ValueText, "Nullable", StringComparison.Ordinal));

    /// <summary>Locates non-deleted C# files declaring <paramref name="command"/>'s message type on disk.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The active sync target.</param>
    /// <param name="cmdRecord">The target command use-case record, or null.</param>
    /// <param name="command">The resolved command descriptor.</param>
    /// <returns>The existing message source file paths in deterministic order.</returns>
    private static List<string> FindCommandMessageFiles(ProjectModel model, SyncTarget target, Record? cmdRecord, ResolvedCommand command)
    {
        var messagesTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "use-case-messages" && item.Stack == "dotnet")
            ?? target;
        var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, messagesTarget, command.Module);
        var contractsFolder = SyncPlan.ResolveContractsFolder(moduleFolder);
        var segment = cmdRecord is not null ? AggregateSegmentOf(model, cmdRecord) ?? "Module" : "Module";
        var stem = command.MessageName.EndsWith("Command", StringComparison.Ordinal)
            ? command.MessageName[..^"Command".Length]
            : command.MessageName;

        string[] folders =
        [
            Path.Combine(moduleFolder, "Application", "UseCases", segment, stem, "Inputs"),
            Path.Combine(contractsFolder, segment, stem, "Inputs"),
            Path.Combine(moduleFolder, "Contracts", segment, stem, "Inputs"),
        ];

        var found = new List<string>();

        foreach (var folder in folders.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(folder))
            {
                continue;
            }

            try
            {
                foreach (var file in Directory.EnumerateFiles(folder, command.MessageName + "*.cs", SearchOption.TopDirectoryOnly)
                    .OrderBy(path => path, StringComparer.Ordinal))
                {
                    if (!SyncPlan.IsDeletedPath(file))
                    {
                        found.Add(file);
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Ignore unreadable directories.
            }
        }

        return found;
    }

    /// <summary>The consumer-relative path of one absolute file path, with forward slashes.</summary>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="path">The absolute file path.</param>
    /// <returns>The relative path text.</returns>
    private static string RelativePathOf(ProjectModel model, string path) =>
        Path.GetRelativePath(model.Config.Root, path).Replace('\\', '/');

    /// <summary>The namespace a qualified system identity expression needs imported: every segment before the type and member segments.</summary>
    /// <param name="expression">The configured system identity expression, or null.</param>
    /// <returns>The namespace to import, or null when the expression needs none.</returns>
    private static string? SystemIdentityNamespaceOf(string? expression)
    {
        if (expression?.Trim() is not { Length: > 0 } trimmed)
        {
            return null;
        }

        var segments = trimmed.Split('.', StringSplitOptions.RemoveEmptyEntries);

        return segments.Length >= 3 ? string.Join('.', segments[..^2]) : null;
    }

    /// <summary>Whether a hand-written file exists and overrides generation (either non-partial or declaring one of the generated members).</summary>
    /// <param name="handFile">The absolute path to the hand-written file.</param>
    /// <param name="className">The expected type name.</param>
    /// <param name="generatedMembers">Member names generated by sync.</param>
    /// <returns>True when the hand-written file replaces the generated file; false when generation should proceed.</returns>
    internal static bool HandWrittenTypeOverrides(string handFile, string className, IReadOnlyList<string> generatedMembers)
    {
        if (SyncPlan.IsDeletedPath(handFile) || !File.Exists(handFile))
        {
            return false;
        }

        try
        {
            var text = File.ReadAllText(handFile);
            var tree = CSharpSyntaxTree.ParseText(text);
            var root = tree.GetCompilationUnitRoot();
            var declaration = root.DescendantNodes()
                .OfType<TypeDeclarationSyntax>()
                .FirstOrDefault(candidate => string.Equals(candidate.Identifier.ValueText, className, StringComparison.Ordinal));

            if (declaration is null)
            {
                return false;
            }

            if (!declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword)))
            {
                return true;
            }

            if (declaration is RecordDeclarationSyntax { ParameterList.Parameters.Count: > 0 })
            {
                return true;
            }

            var memberSet = generatedMembers.ToHashSet(StringComparer.Ordinal);

            foreach (var member in declaration.Members)
            {
                var name = member switch
                {
                    MethodDeclarationSyntax method => method.Identifier.ValueText,
                    PropertyDeclarationSyntax property => property.Identifier.ValueText,
                    FieldDeclarationSyntax field => field.Declaration.Variables.FirstOrDefault()?.Identifier.ValueText,
                    _ => null,
                };

                if (name is not null && memberSet.Contains(name))
                {
                    return true;
                }
            }

            return false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Builds an interpolated C# string expression from an idempotency key template over resolved trigger fields.</summary>
    /// <param name="ownerId">The owning record identifier for error reporting.</param>
    /// <param name="template">The idempotency key template with <c>{field}</c> placeholders.</param>
    /// <param name="receiver">The receiver variable name (such as <c>@event</c> or <c>state</c>).</param>
    /// <param name="fields">The available fields on <paramref name="receiver"/>.</param>
    /// <param name="fromMap">Optional explicit <c>from</c> mappings when placeholders name target inputs.</param>
    /// <param name="expression">The resulting C# string expression, or null on failure.</param>
    /// <param name="error">The sync error message on failure.</param>
    /// <returns>True when all placeholders resolved; otherwise false.</returns>
    internal static bool TryBuildKeyExpression(
        string ownerId,
        string template,
        string receiver,
        IReadOnlyList<TriggerField> fields,
        IReadOnlyDictionary<string, string>? fromMap,
        out string? expression,
        out string? error)
    {
        expression = null;
        error = null;
        var fieldLookup = fields.ToDictionary(field => field.Name, StringComparer.OrdinalIgnoreCase);
        var builder = new StringBuilder();
        var index = 0;

        while (index < template.Length)
        {
            var open = template.IndexOf('{', index);

            if (open < 0)
            {
                builder.Append(SyncNaming.EscapeLiteral(template[index..]));
                break;
            }

            var close = template.IndexOf('}', open + 1);

            if (close < 0)
            {
                builder.Append(SyncNaming.EscapeLiteral(template[index..]));
                break;
            }

            builder.Append(SyncNaming.EscapeLiteral(template[index..open]));
            var placeholder = template[(open + 1)..close].Trim();
            string? accessor = null;

            if (fieldLookup.TryGetValue(placeholder, out var direct))
            {
                accessor = $"{receiver}.{direct.PropertyName}";
            }
            else if (fromMap is not null
                && fromMap.TryGetValue(placeholder, out var mappedPath)
                && TryResolveFieldAccess(receiver, mappedPath, fieldLookup, out var mappedAccessor))
            {
                accessor = mappedAccessor;
            }

            if (accessor is null)
            {
                var sourceKind = string.Equals(receiver, "state", StringComparison.Ordinal) ? "process state" : "trigger";
                error = $"Record '{ownerId}' idempotency key '{template}' references placeholder '{placeholder}', which is not carried by the {sourceKind}.";
                return false;
            }

            builder.Append('{');
            builder.Append(accessor);
            builder.Append('}');
            index = close + 1;
        }

        expression = $"$\"{builder}\"";
        return true;
    }

    /// <summary>Reads all reaction or job effects (<c>runs</c>, <c>onRefusal</c>, per-entry <c>from</c> mappings, and custom effects flag).</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The active sync target.</param>
    /// <param name="reaction">The reaction or job record.</param>
    /// <param name="effects">The resolved command effect pairs.</param>
    /// <param name="hasCustomEffects">Whether the record declares custom effects.</param>
    /// <param name="errors">The error list to append resolution failures to.</param>
    /// <returns>True when all declared effects resolved; otherwise false.</returns>
    private static bool TryReadReactionEffects(
        ProjectModel model,
        SyncTarget target,
        Record reaction,
        out List<ReactionEffectSpec> effects,
        out bool hasCustomEffects,
        List<string> errors)
    {
        effects = [];
        hasCustomEffects = false;

        foreach (var entry in reaction.Objects(RecordFields.Effects))
        {
            var runs = SyncPlan.EntryText(entry, RecordFields.Runs);
            var onRefusal = SyncPlan.EntryText(entry, RecordFields.OnRefusal);

            if (runs.Length > 0)
            {
                if (!TryResolveCommand(model, target, reaction.Id, runs, out var runsCommand, out var runsError) || runsCommand is null)
                {
                    errors.Add(runsError!);
                    return false;
                }

                ResolvedCommand? refusalCommand = null;

                if (onRefusal.Length > 0)
                {
                    if (!TryResolveCommand(model, target, reaction.Id, onRefusal, out refusalCommand, out var refusalError))
                    {
                        errors.Add(refusalError!);
                        return false;
                    }
                }

                var entryFrom = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                if (entry.TryGetProperty(RecordFields.From, out var fromNode) && fromNode.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in fromNode.EnumerateObject())
                    {
                        if (prop.Value.ValueKind == JsonValueKind.String
                            && prop.Value.GetString() is { Length: > 0 } mapped)
                        {
                            entryFrom[prop.Name] = mapped;
                        }
                    }
                }

                effects.Add(new ReactionEffectSpec(runsCommand, refusalCommand, entryFrom));
            }

            if (SyncPlan.EntryText(entry, RecordFields.Sends).Length > 0
                || SyncPlan.EntryText(entry, RecordFields.Calls).Length > 0
                || SyncPlan.EntryText(entry, RecordFields.Queries).Length > 0)
            {
                hasCustomEffects = true;
            }
        }

        return true;
    }

    /// <summary>Validates that every declared <c>from</c> entry maps a known command input from a trigger field.</summary>
    /// <param name="reactionId">The reaction identifier.</param>
    /// <param name="triggers">The resolved trigger descriptors.</param>
    /// <param name="effects">The resolved command effects.</param>
    /// <param name="errors">The error list to append invalid mapping messages to.</param>
    /// <param name="valid">True when all mappings are valid; otherwise false.</param>
    private static void ValidateEffectsAgainstTriggers(
        string reactionId,
        IReadOnlyList<ResolvedTrigger> triggers,
        IReadOnlyList<ReactionEffectSpec> effects,
        List<string> errors,
        out bool valid)
    {
        valid = true;

        foreach (var effect in effects)
        {
            foreach (var (targetInput, sourcePath) in effect.FromMap.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                var knownTarget = effect.Primary.Inputs.Any(input => string.Equals(input.Name, targetInput, StringComparison.OrdinalIgnoreCase))
                    || (effect.Refusal?.Inputs.Any(input => string.Equals(input.Name, targetInput, StringComparison.OrdinalIgnoreCase)) ?? false);

                if (!knownTarget)
                {
                    errors.Add($"Reaction '{reactionId}' declares 'from.{targetInput}' which does not match any input of its target command.");
                    valid = false;
                    continue;
                }

                var rootField = sourcePath.Split('.')[0].Trim();
                var matchesAnyTrigger = triggers.Any(trigger =>
                    trigger.Fields.Any(field => string.Equals(field.Name, rootField, StringComparison.OrdinalIgnoreCase)));

                if (!matchesAnyTrigger)
                {
                    errors.Add($"Reaction '{reactionId}' maps 'from.{targetInput}' from '{sourcePath}', which no declared trigger carries.");
                    valid = false;
                }
            }
        }
    }

    /// <summary>Maps all <c>runs</c> and <c>onRefusal</c> effects against one trigger event, failing via <paramref name="errors"/> when any required input is unmatched.</summary>
    /// <param name="reactionId">The reaction identifier.</param>
    /// <param name="trigger">The resolved trigger descriptor.</param>
    /// <param name="effects">The resolved command effects.</param>
    /// <param name="reactionKeyTemplate">The optional reaction-level idempotency key template.</param>
    /// <param name="mappedEffects">The mapped effect dispatch pairs on success.</param>
    /// <param name="errors">The error list to append mapping failures to.</param>
    /// <returns>True when every effect mapped cleanly; otherwise false.</returns>
    private static bool TryMapReactionDispatches(
        string reactionId,
        ResolvedTrigger trigger,
        IReadOnlyList<ReactionEffectSpec> effects,
        string? reactionKeyTemplate,
        out List<MappedEffectPair> mappedEffects,
        List<string> errors)
    {
        mappedEffects = [];
        var fieldLookup = trigger.Fields.ToDictionary(field => field.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var effect in effects)
        {
            if (!TryMapCommandForTrigger(
                    reactionId,
                    trigger,
                    effect.Primary,
                    effect.FromMap,
                    fieldLookup,
                    reactionKeyTemplate,
                    isRefusal: false,
                    out var primaryDispatch,
                    errors)
                || primaryDispatch is null)
            {
                return false;
            }

            MappedDispatch? refusalDispatch = null;

            if (effect.Refusal is not null)
            {
                if (!TryMapCommandForTrigger(
                        reactionId,
                        trigger,
                        effect.Refusal,
                        effect.FromMap,
                        fieldLookup,
                        reactionKeyTemplate,
                        isRefusal: true,
                        out refusalDispatch,
                        errors))
                {
                    return false;
                }
            }

            mappedEffects.Add(new MappedEffectPair(primaryDispatch, refusalDispatch));
        }

        return true;
    }

    /// <summary>Maps all inputs, idempotency key, and tenant identity of one command from a trigger event.</summary>
    /// <param name="reactionId">The reaction identifier.</param>
    /// <param name="trigger">The resolved trigger descriptor.</param>
    /// <param name="command">The resolved command descriptor.</param>
    /// <param name="fromMap">Explicit <c>targetInput -> eventFieldPath</c> mappings.</param>
    /// <param name="fieldLookup">Trigger field lookup keyed case-insensitively by field name.</param>
    /// <param name="reactionKeyTemplate">Optional reaction-level idempotency key template.</param>
    /// <param name="isRefusal">Whether <paramref name="command"/> is an <c>onRefusal</c> command.</param>
    /// <param name="dispatch">The mapped dispatch descriptor on success.</param>
    /// <param name="errors">The error list to append mapping failures to.</param>
    /// <returns>True when all required inputs and keys resolved; otherwise false.</returns>
    private static bool TryMapCommandForTrigger(
        string reactionId,
        ResolvedTrigger trigger,
        ResolvedCommand command,
        IReadOnlyDictionary<string, string> fromMap,
        Dictionary<string, TriggerField> fieldLookup,
        string? reactionKeyTemplate,
        bool isRefusal,
        out MappedDispatch? dispatch,
        List<string> errors)
    {
        dispatch = null;
        var args = new List<string>(command.Inputs.Count);
        string? tenantExpr = null;

        foreach (var input in command.Inputs)
        {
            string? matchedExpr = null;

            if (fromMap.TryGetValue(input.Name, out var mappedPath))
            {
                if (TryResolveFieldAccess("@event", mappedPath, fieldLookup, out var mappedAccessor))
                {
                    matchedExpr = mappedAccessor;
                }
                else
                {
                    errors.Add($"Reaction '{reactionId}' trigger '{trigger.EventId}' maps 'from.{input.Name}' from '{mappedPath}', which '{trigger.EventId}' does not carry.");
                    return false;
                }
            }
            else if (fieldLookup.TryGetValue(input.Name, out var directField))
            {
                matchedExpr = $"@event.{directField.PropertyName}";
            }
            else if (isRefusal && IsRefusalCodeInput(input.Name))
            {
                matchedExpr = "refusal.Code";
            }
            else if (isRefusal && IsRefusalMessageInput(input.Name))
            {
                matchedExpr = "refusal.Message";
            }

            if (matchedExpr is null && input.Required)
            {
                errors.Add($"Reaction '{reactionId}' trigger '{trigger.EventId}' cannot map required input '{input.Name}' of '{command.UseCaseId}'. Declare 'from.{input.Name}' or carry '{input.Name}' on the event.");
                return false;
            }

            if (matchedExpr is not null && tenantExpr is null && IsTenantField(input.Name, input.Identifies))
            {
                tenantExpr = WrapAsStringExpression(matchedExpr, input.Type == "text");
            }

            args.Add(matchedExpr ?? "default");
        }

        if (tenantExpr is null && FindTenantProperty(trigger.Fields) is { } triggerTenantProp)
        {
            var isText = trigger.Fields.First(field => field.PropertyName == triggerTenantProp).Type == "text";
            tenantExpr = WrapAsStringExpression($"@event.{triggerTenantProp}", isText);
        }

        if (command.RequiresTenant && tenantExpr is null)
        {
            errors.Add($"Reaction '{reactionId}' trigger '{trigger.EventId}' dispatches tenant-scoped command '{command.UseCaseId}' (access.tenant: own), which requires a tenant field on the trigger or mapped inputs.");
            return false;
        }

        string? keyExpr = null;
        var effectiveTemplate = reactionKeyTemplate ?? (command.KeyedIdempotency ? command.IdempotencyKeyTemplate : null);

        if (effectiveTemplate is { Length: > 0 })
        {
            if (!TryBuildKeyExpression(reactionId, effectiveTemplate, "@event", trigger.Fields, fromMap, out keyExpr, out var keyError))
            {
                errors.Add(keyError!);
                return false;
            }
        }

        dispatch = new MappedDispatch(command, args, keyExpr, tenantExpr);
        return true;
    }

    /// <summary>Reads and validates one job record into a <see cref="JobDispatchSpec"/>.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The active sync target.</param>
    /// <param name="job">The job record.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="name">The job record name.</param>
    /// <param name="spec">The resolved job specification on success.</param>
    /// <param name="errors">The error list to append validation errors to.</param>
    /// <returns>True when resolved without errors; otherwise false.</returns>
    private static bool TryReadJobSpec(
        ProjectModel model,
        SyncTarget target,
        Record job,
        string module,
        string name,
        out JobDispatchSpec? spec,
        List<string> errors)
    {
        spec = null;
        var kind = job.Field(RecordFields.Kind) ?? "scheduled";
        var folder = Naming.Pascal(name);
        var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
        var rootNamespace = moduleNamespace.Split('.')[0];
        var jobNamespace = $"{moduleNamespace}.Application.Jobs.{folder}";

        var everyRaw = "";
        string? everySettingId = null;
        long? intervalTicks = null;
        string? cron = null;
        var runAtStartup = false;
        string? tzLiteral = null;
        string? tzSettingId = null;
        string? tzField = null;

        if (job.Raw.ValueKind == JsonValueKind.Object
            && job.Raw.TryGetProperty(RecordFields.Schedule, out var schedule)
            && schedule.ValueKind == JsonValueKind.Object)
        {
            everyRaw = SyncPlan.EntryText(schedule, RecordFields.Every);
            var cronRaw = SyncPlan.EntryText(schedule, RecordFields.Cron);
            var atRaw = SyncPlan.EntryText(schedule, RecordFields.At);

            if (everyRaw.Length > 0)
            {
                if (everyRaw.StartsWith("setting/", StringComparison.Ordinal))
                {
                    if (!model.ById.TryGetValue(everyRaw, out var settingRecord)
                        || settingRecord.Derived
                        || settingRecord.Type != RecordTypes.Setting)
                    {
                        errors.Add($"Job '{job.Id}' schedule 'every' names unknown setting '{everyRaw}'.");
                        return false;
                    }

                    everySettingId = everyRaw;

                    if (TryReadSettingDefaultDuration(settingRecord, out var defaultTicks))
                    {
                        intervalTicks = defaultTicks;
                    }
                }
                else if (TryParseIsoDuration(everyRaw, out var parsedInterval))
                {
                    intervalTicks = parsedInterval.Ticks;
                }
                else
                {
                    errors.Add($"Job '{job.Id}' schedule 'every' value '{everyRaw}' is neither a valid ISO 8601 duration nor a setting identifier.");
                    return false;
                }
            }

            if (cronRaw.Length > 0)
            {
                cron = cronRaw;
            }

            if (string.Equals(atRaw, "startup", StringComparison.Ordinal))
            {
                runAtStartup = true;
            }

            if (schedule.TryGetProperty(RecordFields.TimeZone, out var tzNode))
            {
                if (tzNode.ValueKind == JsonValueKind.String && tzNode.GetString() is { Length: > 0 } tzText)
                {
                    tzLiteral = tzText;
                }
                else if (tzNode.ValueKind == JsonValueKind.Object)
                {
                    var settingRef = SyncPlan.EntryText(tzNode, RecordFields.Setting);
                    var fieldRef = SyncPlan.EntryText(tzNode, RecordFields.Field);

                    if (settingRef.Length > 0)
                    {
                        if (!model.ById.TryGetValue(settingRef, out var tzSettingRecord)
                            || tzSettingRecord.Derived
                            || tzSettingRecord.Type != RecordTypes.Setting)
                        {
                            errors.Add($"Job '{job.Id}' schedule 'timeZone.setting' names unknown setting '{settingRef}'.");
                            return false;
                        }

                        tzSettingId = settingRef;
                        tzLiteral = ReadSettingDefaultString(tzSettingRecord);
                    }
                    else if (fieldRef.Length > 0)
                    {
                        tzField = fieldRef;
                    }
                }
            }
        }

        int? batchSize = null;

        if (job.Raw.ValueKind == JsonValueKind.Object
            && job.Raw.TryGetProperty(RecordFields.BatchSize, out var batchNode)
            && batchNode.ValueKind == JsonValueKind.Number
            && batchNode.TryGetInt32(out var parsedBatch))
        {
            if (parsedBatch <= 0)
            {
                errors.Add($"Job '{job.Id}' declares non-positive batchSize '{parsedBatch}'.");
                return false;
            }

            batchSize = parsedBatch;
        }

        string? leaseName = null;
        long? leaseDurationTicks = null;

        if (job.Raw.ValueKind == JsonValueKind.Object
            && job.Raw.TryGetProperty(RecordFields.Lease, out var leaseNode)
            && leaseNode.ValueKind == JsonValueKind.Object)
        {
            var rawLeaseName = SyncPlan.EntryText(leaseNode, RecordFields.Name);
            var rawLeaseDuration = SyncPlan.EntryText(leaseNode, RecordFields.Duration);

            if (rawLeaseName.Length == 0)
            {
                errors.Add($"Job '{job.Id}' declares a lease without a name.");
                return false;
            }

            if (rawLeaseDuration.Length == 0 || !TryParseIsoDuration(rawLeaseDuration, out var parsedLease))
            {
                errors.Add($"Job '{job.Id}' lease duration '{rawLeaseDuration}' is not a valid ISO 8601 duration.");
                return false;
            }

            leaseName = rawLeaseName;
            leaseDurationTicks = parsedLease.Ticks;
        }

        if (!TryReadReactionEffects(model, target, job, out var jobEffects, out var hasCustomEffects, errors))
        {
            return false;
        }

        var primaryEffect = jobEffects.FirstOrDefault();
        var runsCommand = primaryEffect?.Primary;
        var refusalCommand = primaryEffect?.Refusal;

        spec = new JobDispatchSpec(
            job.Id,
            job.Title,
            module,
            folder,
            jobNamespace,
            rootNamespace,
            kind,
            everyRaw,
            everySettingId,
            intervalTicks,
            cron,
            runAtStartup,
            tzLiteral,
            tzSettingId,
            tzField,
            batchSize,
            leaseName,
            leaseDurationTicks,
            runsCommand,
            refusalCommand,
            hasCustomEffects,
            IdempotencyKeyTemplateOf(job),
            SystemIdentityExpression: target.SystemIdentityExpression);

        return true;
    }

    /// <summary>Parses an ISO 8601 duration string into a positive <see cref="TimeSpan"/>.</summary>
    /// <param name="raw">The raw ISO 8601 duration string.</param>
    /// <param name="duration">The parsed duration on success.</param>
    /// <returns>True when valid and positive; otherwise false.</returns>
    internal static bool TryParseIsoDuration(string raw, out TimeSpan duration)
    {
        duration = TimeSpan.Zero;

        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        try
        {
            duration = XmlConvert.ToTimeSpan(raw.Trim());
            return duration > TimeSpan.Zero;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>Reads the trigger field list from YAML object nodes.</summary>
    /// <param name="nodes">The JSON field object nodes.</param>
    /// <returns>The parsed trigger fields.</returns>
    private static List<TriggerField> ReadTriggerObjectFields(IEnumerable<JsonElement> nodes)
    {
        var fields = new List<TriggerField>();

        foreach (var node in nodes)
        {
            var name = SyncPlan.EntryText(node, RecordFields.Name);

            if (name.Length == 0)
            {
                continue;
            }

            var type = SyncPlan.EntryText(node, RecordFields.Type);
            var identifies = SyncPlan.EntryText(node, RecordFields.Identifies);
            var required = node.ValueKind == JsonValueKind.Object
                && (!node.TryGetProperty(RecordFields.Required, out var req) || req.ValueKind != JsonValueKind.False);

            fields.Add(new TriggerField(
                name,
                ScaffoldNaming.PropertyName(name),
                type.Length > 0 ? type : "text",
                identifies.Length > 0 ? identifies : null,
                required));
        }

        return fields;
    }

    /// <summary>Resolves an event property access path (with optional nested dotted segments) against trigger fields.</summary>
    /// <param name="receiver">The C# receiver identifier (such as <c>@event</c> or <c>state</c>).</param>
    /// <param name="path">The dotted YAML field path.</param>
    /// <param name="fieldLookup">Trigger field lookup keyed by field name.</param>
    /// <param name="accessor">The resulting C# member access expression.</param>
    /// <returns>True when the root field exists in <paramref name="fieldLookup"/>; otherwise false.</returns>
    private static bool TryResolveFieldAccess(
        string receiver,
        string path,
        Dictionary<string, TriggerField> fieldLookup,
        out string accessor)
    {
        accessor = "";
        var parts = path.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (parts.Length == 0 || !fieldLookup.TryGetValue(parts[0], out var rootField))
        {
            return false;
        }

        var builder = new StringBuilder($"{receiver}.{rootField.PropertyName}");

        for (var index = 1; index < parts.Length; index++)
        {
            builder.Append('.');
            builder.Append(ScaffoldNaming.PropertyName(parts[index]));
        }

        accessor = builder.ToString();
        return true;
    }

    /// <summary>Resolves the module owning a domain event from its module metadata, its aggregate record, or its folder path.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="trigger">The domain-event record.</param>
    /// <param name="aggregateName">The aggregate segment from the domain-event id.</param>
    /// <returns>The resolved module name.</returns>
    private static string ResolveDomainEventModule(ProjectModel model, Record trigger, string aggregateName)
    {
        if (trigger.Module is { Length: > 0 } declaredModule)
        {
            return declaredModule;
        }

        foreach (var candidate in model.Records)
        {
            if (candidate.Type == RecordTypes.Aggregate
                && !candidate.Derived
                && Identifiers.TrySplit(candidate.Id, out _, out var aggModule, out var aggName)
                && aggModule is { Length: > 0 }
                && string.Equals(aggName, aggregateName, StringComparison.OrdinalIgnoreCase))
            {
                return aggModule;
            }
        }

        var segments = trigger.File.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
        var modulesIndex = Array.IndexOf(segments, "modules");

        if (modulesIndex >= 0 && modulesIndex + 1 < segments.Length && segments[modulesIndex + 1].Length > 0)
        {
            return segments[modulesIndex + 1];
        }

        return aggregateName;
    }

    /// <summary>Resolves the module namespace prefix for a domain event's module.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="fallbackTarget">The fallback sync target.</param>
    /// <param name="module">The domain module name.</param>
    /// <returns>The resolved module namespace prefix.</returns>
    private static string ResolveDomainModuleNamespace(ProjectModel model, SyncTarget fallbackTarget, string module)
    {
        var domainTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "domain-events" && item.Stack == "dotnet")
            ?? fallbackTarget;
        return SyncNaming.ResolveModule(domainTarget.Namespace, module);
    }

    /// <summary>Whether a command use case is public in <c>Contracts</c>, matching <see cref="UseCaseMessagesRenderer"/>.</summary>
    /// <param name="target">The active <c>use-case-messages</c> or fallback sync target.</param>
    /// <param name="record">The use case record.</param>
    /// <returns>True when the message belongs in <c>Contracts</c>; otherwise false.</returns>
    private static bool IsPublicMessage(SyncTarget target, Record record)
    {
        if (target.Visibility == "internal" || target.Placement == "domain")
        {
            return false;
        }

        return target.Visibility == "public"
            || target.Placement == "contracts"
            || record.Ids(RecordFields.Via).Any(id =>
                Identifiers.TrySplit(id, out var prefix, out _, out _) && prefix == RecordTypes.Module);
    }

    /// <summary>The plural aggregate folder segment of a use case, or null for a module-level use case.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="record">The use case record.</param>
    /// <returns>The plural PascalCase aggregate segment, or null.</returns>
    private static string? AggregateSegmentOf(ProjectModel model, Record record)
    {
        var aggregate = UseCaseQueries.AggregateOf(model, record);

        return aggregate is not null
            && Identifiers.TrySplit(aggregate.Id, out _, out _, out var holder)
            && holder.Length > 0
                ? Naming.PluralPascal(holder)
                : null;
    }

    /// <summary>Reads the idempotency mode and template of a record.</summary>
    /// <param name="record">The record to inspect.</param>
    /// <returns>A tuple indicating whether mode is keyed and the key template string if present.</returns>
    private static (bool Keyed, string? KeyTemplate) IdempotencyOf(Record record)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Idempotency, out var idempotency)
            || idempotency.ValueKind != JsonValueKind.Object)
        {
            return (false, null);
        }

        var mode = SyncPlan.EntryText(idempotency, RecordFields.Mode);
        var key = SyncPlan.EntryText(idempotency, RecordFields.Key);

        return (mode == "key", key.Length > 0 ? key : null);
    }

    /// <summary>Reads the idempotency key template of a record, or null when absent.</summary>
    /// <param name="record">The record to inspect.</param>
    /// <returns>The idempotency key template, or null.</returns>
    private static string? IdempotencyKeyTemplateOf(Record record)
    {
        var (_, key) = IdempotencyOf(record);
        return key;
    }

    /// <summary>Whether a use case declares <c>access.tenant: own</c>.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>True when the command requires tenant scoping; otherwise false.</returns>
    private static bool RequiresTenant(Record useCase) =>
        useCase.Raw.ValueKind == JsonValueKind.Object
        && useCase.Raw.TryGetProperty(RecordFields.Access, out var access)
        && access.ValueKind == JsonValueKind.Object
        && SyncPlan.EntryText(access, RecordFields.Tenant) == "own";

    /// <summary>Reads a duration default in ticks from a setting record, if present and valid.</summary>
    /// <param name="setting">The setting record.</param>
    /// <param name="ticks">The parsed default duration ticks on success.</param>
    /// <returns>True when a valid positive duration default was found; otherwise false.</returns>
    private static bool TryReadSettingDefaultDuration(Record setting, out long ticks)
    {
        ticks = 0;

        if (setting.Raw.ValueKind != JsonValueKind.Object
            || !setting.Raw.TryGetProperty(RecordFields.Value, out var valueNode)
            || valueNode.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var defaultText = SyncPlan.EntryText(valueNode, RecordFields.Default);

        if (TryParseIsoDuration(defaultText, out var parsed))
        {
            ticks = parsed.Ticks;
            return true;
        }

        return false;
    }

    /// <summary>Reads a string default from a setting record, if present.</summary>
    /// <param name="setting">The setting record.</param>
    /// <returns>The default string value, or null.</returns>
    private static string? ReadSettingDefaultString(Record setting)
    {
        if (setting.Raw.ValueKind != JsonValueKind.Object
            || !setting.Raw.TryGetProperty(RecordFields.Value, out var valueNode)
            || valueNode.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var text = SyncPlan.EntryText(valueNode, RecordFields.Default);
        return text.Length > 0 ? text : null;
    }

    /// <summary>Wraps a C# expression as a string expression unless it is already a text field.</summary>
    /// <param name="expression">The C# property expression.</param>
    /// <param name="isText">True when the expression is already a string.</param>
    /// <returns>A string-valued C# expression.</returns>
    private static string WrapAsStringExpression(string expression, bool isText) =>
        isText ? expression : $"$\"{{{expression}}}\"";

    /// <summary>Whether an <c>onRefusal</c> command input name maps to <c>refusal.Code</c>.</summary>
    /// <param name="name">The command input name.</param>
    /// <returns>True when the input captures the refusal code.</returns>
    private static bool IsRefusalCodeInput(string name) =>
        name.Equals("refusalCode", StringComparison.OrdinalIgnoreCase)
        || name.Equals("code", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether an <c>onRefusal</c> command input name maps to <c>refusal.Message</c>.</summary>
    /// <param name="name">The command input name.</param>
    /// <returns>True when the input captures the refusal reason message.</returns>
    private static bool IsRefusalMessageInput(string name) =>
        name.Equals("reason", StringComparison.OrdinalIgnoreCase)
        || name.Equals("refusalReason", StringComparison.OrdinalIgnoreCase)
        || name.Equals("message", StringComparison.OrdinalIgnoreCase)
        || name.Equals("detail", StringComparison.OrdinalIgnoreCase);
}

/// <summary>The reaction-dispatch part of the sync plan: collects generated reaction, process, and job dispatch files.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated reaction, process, and job dispatch files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectReactionDispatch(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors)
    {
        ReactionDispatchRenderer.Collect(model, target, files, errors);
        ReactionDispatchRenderer.CollectProcesses(model, target, files, errors);
    }
}
#pragma warning restore SA1402
