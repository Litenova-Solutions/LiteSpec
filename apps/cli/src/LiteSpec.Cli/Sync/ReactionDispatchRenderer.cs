using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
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
///     Renders continuous dispatch code for reactions and recurring jobs from the records:
///     one <c>internal sealed class</c> per declared trigger of each reaction under
///     <c>Application/Reactions/On{Fact}/{Name}EventHandler.generated.cs</c> dispatching
///     every declared <c>runs</c> and <c>onRefusal</c> effect with <c>from</c> input mappings
///     and idempotency key forwarding, and one sealed schedule and job pair per declared
///     job under <c>Application/Jobs/{Job}/</c> carrying <c>every</c> (duration or setting),
///     <c>cron</c>, <c>at: startup</c>, <c>timeZone</c>, <c>batchSize</c>, and <c>lease</c>.
///     Each handler subscribes strictly to the contract type of its publishing event visibility, so an integration publisher yields an <c>IEventHandler</c> of its <c>*IntegrationEvent</c> and a module publisher yields one of its <c>*ModuleEvent</c>, and a publisher declaring a visibility its type does not carry refuses instead of emitting the wrong subscription. Sealed dispatch declares no companion hooks: a reaction declaring a <c>skippedWhen</c> field predicate renders an early return over that predicate, and a <c>sends</c> effect naming a notification whose dispatcher exists renders a typed notification dispatch with arguments mapped from the trigger event, while a reaction declaring an unrenderable <c>skippedWhen</c>, a <c>sends</c> effect whose notification cannot be dispatched, or <c>calls</c> or <c>queries</c> effects shape-refuses instead of emitting a handler that would silently drop the declared behavior.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ReactionDispatchRenderer
{
    /// <summary>The domain visibility: the event stays inside its publishing module.</summary>
    internal const string DomainVisibility = "domain";

    /// <summary>The module visibility: the event crosses between modules of the product.</summary>
    internal const string ModuleVisibility = "module";

    /// <summary>The integration visibility: the event crosses the product boundary.</summary>
    internal const string IntegrationVisibility = "integration";

    /// <summary>One resolved trigger event with its C# type, namespace, fact folder, and carried fields.</summary>
    /// <param name="EventId">The bare trigger event identifier.</param>
    /// <param name="EventType">The C# event type name.</param>
    /// <param name="EventNamespace">The C# namespace declaring <paramref name="EventType"/>.</param>
    /// <param name="FactFolder">The <c>On{Fact}</c> folder name under <c>Application/Reactions/</c>.</param>
    /// <param name="Fields">The fields carried by the event in declaration order.</param>
    /// <param name="Visibility">The effective visibility of the publishing event (<c>domain</c>, <c>module</c>, or <c>integration</c>), or empty when a hand-built trigger states none and rendering derives it from <paramref name="EventType"/>.</param>
    /// <param name="EventRecordType">The publisher record type (<c>domain-event</c>, <c>module-event</c>, or <c>integration-event</c>), or empty when a hand-built trigger states none.</param>
    internal sealed record ResolvedTrigger(
        string EventId,
        string EventType,
        string EventNamespace,
        string FactFolder,
        IReadOnlyList<TriggerField> Fields,
        string Visibility = "",
        string EventRecordType = "");

    /// <summary>One field carried by a trigger event.</summary>
    /// <param name="Name">The field name as written in YAML.</param>
    /// <param name="PropertyName">The PascalCase C# property name on the event record.</param>
    /// <param name="Type">The LiteSpec field type, or empty when inferred from a string list.</param>
    /// <param name="Identifies">The optional aggregate or actor identifier target.</param>
    /// <param name="Required">Whether the field is required.</param>
    /// <param name="IsRawGuid">Whether the emitted CLR event property carries a plain <see cref="Guid" /> instead of a typed identifier.</param>
    internal sealed record TriggerField(
        string Name,
        string PropertyName,
        string Type,
        string? Identifies,
        bool Required,
        bool IsRawGuid = false);

    /// <summary>One resolved command use case dispatched by a reaction, process step, or job.</summary>
    /// <param name="UseCaseId">The use case identifier.</param>
    /// <param name="Module">The owning module name.</param>
    /// <param name="MessageName">The command type name.</param>
    /// <param name="InputsNamespace">The C# namespace declaring <paramref name="MessageName"/>.</param>
    /// <param name="RecordStyle">The effective record style (<c>positional</c> or <c>init-properties</c>), or null when none is stated, which constructs positionally.</param>
    /// <param name="Inputs">The non-derived inputs of the command in record order.</param>
    /// <param name="KeyedIdempotency">Whether the command declares <c>idempotency.mode: key</c>.</param>
    /// <param name="IdempotencyKeyTemplate">The command's declared idempotency key template, or null.</param>
    /// <param name="RequiresTenant">Whether the command requires a tenant scope.</param>
    /// <param name="CanConstructWithDefaults">Whether the declared command type, when one exists in source, can be constructed from the declared inputs with default arguments; true when no declaration exists and the generated message follows the record.</param>
    internal sealed record ResolvedCommand(
        string UseCaseId,
        string Module,
        string MessageName,
        string InputsNamespace,
        string? RecordStyle,
        IReadOnlyList<ScaffoldPlan.ScaffoldInput> Inputs,
        bool KeyedIdempotency,
        string? IdempotencyKeyTemplate,
        bool RequiresTenant,
        bool CanConstructWithDefaults = true);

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

    /// <summary>One mapped notification dispatch a reaction handler sends through one notification dispatcher.</summary>
    /// <param name="DispatcherName">The notification dispatcher type name injected by the handler.</param>
    /// <param name="NotificationTypeName">The typed notification type name the dispatch constructs.</param>
    /// <param name="ArgumentExpressions">One C# expression per typed notification parameter, in parameter order.</param>
    /// <param name="AudienceExpression">The C# expression producing the notification audience list.</param>
    /// <param name="Locale">The locale literal the notification carries.</param>
    public sealed record NotificationDispatchSpec(
        string DispatcherName,
        string NotificationTypeName,
        IReadOnlyList<string> ArgumentExpressions,
        string AudienceExpression,
        string Locale);

    /// <summary>One <c>sends</c> notification effect of a reaction with its resolved dispatcher, specification, and argument mappings.</summary>
    /// <param name="SendsId">The declared notification identifier as written in the effect.</param>
    /// <param name="NotificationName">The kebab-case notification name segment the effect sends.</param>
    /// <param name="DispatcherName">The dispatcher type name of the notification.</param>
    /// <param name="NotificationTypeName">The typed notification type name of the notification.</param>
    /// <param name="FromMap">Explicit argument mappings of the effect entry (<c>from</c>, <c>arguments</c>, and <c>bindings</c> merged).</param>
    /// <param name="NotificationRecord">The notification record the effect names, or null when none is declared.</param>
    /// <param name="Spec">The built notification specification, or null when the record cannot generate.</param>
    /// <param name="DispatcherWillExist">Whether the dispatcher type will exist for the handler to inject.</param>
    private sealed record NotificationSendCandidate(
        string SendsId,
        string NotificationName,
        string DispatcherName,
        string NotificationTypeName,
        IReadOnlyDictionary<string, string> FromMap,
        Record? NotificationRecord,
        NotificationsRenderer.NotificationSpec? Spec,
        bool DispatcherWillExist);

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
    /// <param name="SkippedWhenExpression">Optional C# predicate over the trigger event; when it holds, the handler returns without dispatching.</param>
    /// <param name="NotificationDispatches">Optional mapped notification dispatches the handler sends.</param>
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
        IReadOnlyList<string>? NotificationDispatchers = null,
        string? SkippedWhenExpression = null,
        IReadOnlyList<NotificationDispatchSpec>? NotificationDispatches = null);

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
    ///     Collects generated sealed reaction handlers and recurring job schedules/dispatchers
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

    /// <summary>Collects generated sealed reaction handlers across all reaction records.</summary>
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
            var hasSkippedWhen = reaction.Raw.ValueKind == JsonValueKind.Object
                && reaction.Raw.TryGetProperty(RecordFields.SkippedWhen, out var skippedWhenNode)
                && (skippedWhenNode.ValueKind == JsonValueKind.Object
                    || skippedWhenNode.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(skippedWhenNode.GetString()));
            var action = Naming.Pascal(name);
            var declaredNotificationDispatchers = new List<string>();
            var existingNotificationDispatchers = new List<string>();
            var takenClasses = new HashSet<string>(StringComparer.Ordinal);
            var triggerPlans = new List<(ResolvedTrigger Trigger, string ClassName, string Dir, string GeneratedPath, (string File, string TypeName)? Suppressor)>();

            foreach (var plannedTrigger in triggers)
            {
                var plannedStem = ReactionStemOf(action, plannedTrigger.FactFolder);
                var plannedClassName = SyncNaming.UniqueName(
                    SyncNaming.AppendSuffixOnce(plannedStem, "EventHandler"),
                    takenClasses);
                var plannedDir = Path.Combine(moduleFolder, "Application", "Reactions", plannedTrigger.FactFolder);
                var plannedGeneratedPath = Path.Combine(plannedDir, plannedClassName + ".generated.cs");
                var plannedSuppressor = FindReactionSuppressor(plannedDir, plannedClassName, reaction.Id);
                triggerPlans.Add((plannedTrigger, plannedClassName, plannedDir, plannedGeneratedPath, plannedSuppressor));
            }

            var effectErrors = new List<string>();

            if (!TryReadReactionEffects(model, target, reaction, out var reactionEffects, out _, effectErrors))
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

            var notificationCandidates = ReadNotificationSendCandidates(
                model, target, module, moduleNamespace, reaction, declaredNotificationDispatchers, existingNotificationDispatchers);
            var hasCallsOrQueries = reaction.Objects(RecordFields.Effects).Any(entry =>
                SyncPlan.EntryText(entry, RecordFields.Calls).Length > 0
                || SyncPlan.EntryText(entry, RecordFields.Queries).Length > 0);
            var hasUnparsedSends = reaction.Objects(RecordFields.Effects).Any(entry =>
                SyncPlan.EntryText(entry, RecordFields.Sends) is { Length: > 0 } sendsText
                && !sendsText.StartsWith("notification/", StringComparison.Ordinal));
            var blockingCustomEffects = hasCallsOrQueries
                || hasUnparsedSends
                || notificationCandidates.Any(candidate => !candidate.DispatcherWillExist || candidate.Spec is null);

            foreach (var (trigger, className, _, generatedPath, suppressor) in triggerPlans)
            {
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

                string? skippedExpression = null;
                var skippedUnrenderable = false;

                if (hasSkippedWhen)
                {
                    skippedUnrenderable = !TryBuildSkippedWhenExpression(reaction, trigger, out skippedExpression);
                }

                if ((skippedUnrenderable || blockingCustomEffects)
                    && !(suppressor is not null && SyncPlan.CurrentOptions.BypassSuppression))
                {
                    if (suppressor is { } customSuppressor)
                    {
                        RecordSuppressed(
                            model,
                            module,
                            reaction.Id,
                            generatedPath,
                            customSuppressor.File,
                            "A hand-written handler already declares the generated handler type or handles this trigger in the reaction folder.");
                    }
                    else
                    {
                        RecordShapeRefused(
                            model,
                            module,
                            reaction.Id,
                            generatedPath,
                            suppressor?.File,
                            skippedUnrenderable
                                ? $"Reaction '{reaction.Id}' declares 'skippedWhen', which sealed reaction-dispatch does not render; keep the hand-written handler."
                                : $"Reaction '{reaction.Id}' declares 'sends', 'calls', or 'queries' effects, which sealed reaction-dispatch does not render; keep the hand-written handler.");
                    }

                    continue;
                }

                if (skippedUnrenderable)
                {
                    RecordShapeRefused(
                        model,
                        module,
                        reaction.Id,
                        generatedPath,
                        suppressor?.File,
                        $"Reaction '{reaction.Id}' declares 'skippedWhen', which sealed reaction-dispatch does not render; keep the hand-written handler.");
                    continue;
                }

                if (reactionEffects.Count == 0 && declaredNotificationDispatchers.Count == 0)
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

                var notificationDispatches = new List<NotificationDispatchSpec>();
                var notificationMappingErrors = new List<string>();
                var notificationMappingFailed = false;

                foreach (var candidate in notificationCandidates.Where(candidate => candidate.DispatcherWillExist && candidate.Spec is not null))
                {
                    if (TryMapNotificationDispatch(reaction.Id, trigger, candidate, out var notificationDispatch, notificationMappingErrors)
                        && notificationDispatch is not null)
                    {
                        notificationDispatches.Add(notificationDispatch);
                    }
                    else
                    {
                        notificationMappingFailed = true;
                    }
                }

                if (notificationMappingFailed)
                {
                    if (suppressor is { } notificationSuppressor && !SyncPlan.CurrentOptions.BypassSuppression)
                    {
                        RecordShapeRefused(
                            model,
                            module,
                            reaction.Id,
                            generatedPath,
                            notificationSuppressor.File,
                            string.Join("; ", notificationMappingErrors));
                    }
                    else
                    {
                        errors.AddRange(notificationMappingErrors);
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
                    blockingCustomEffects,
                    hasSkippedWhen,
                    SubscriberNameAttribute: false,
                    SystemIdentityExpression: null,
                    NotificationDispatchers: existingNotificationDispatchers,
                    SkippedWhenExpression: skippedExpression,
                    NotificationDispatches: notificationDispatches);

                files.Add(new SyncPlan.SyncedFile(
                    generatedPath,
                    RenderReactionDotnet(spec, model, target)));
            }
        }
    }

    /// <summary>Reads the <c>sends</c> notification candidates of one reaction, resolving each declared notification record and specification and recording the dispatcher names the handler declares and can inject.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated <c>reaction-dispatch</c> sync target.</param>
    /// <param name="module">The owning module name of the reaction.</param>
    /// <param name="moduleNamespace">The C# namespace of the owning module.</param>
    /// <param name="reaction">The reaction record.</param>
    /// <param name="declaredNotificationDispatchers">The dispatcher names declared by the reaction effects, appended in declaration order.</param>
    /// <param name="existingNotificationDispatchers">The dispatcher names that will exist, appended in declaration order.</param>
    /// <returns>The notification send candidates in declaration order.</returns>
    private static List<NotificationSendCandidate> ReadNotificationSendCandidates(
        ProjectModel model,
        SyncTarget target,
        string module,
        string moduleNamespace,
        Record reaction,
        List<string> declaredNotificationDispatchers,
        List<string> existingNotificationDispatchers)
    {
        var candidates = new List<NotificationSendCandidate>();
        var notificationTarget = model.Config.Sync.FirstOrDefault(candidate =>
                candidate.Kind == "notifications" && candidate.Stack == "dotnet")
            ?? target;

        foreach (var entry in reaction.Objects(RecordFields.Effects))
        {
            var sends = SyncPlan.EntryText(entry, RecordFields.Sends);

            if (!sends.StartsWith("notification/", StringComparison.Ordinal))
            {
                continue;
            }

            var notificationName = sends["notification/".Length..];
            var dot = notificationName.IndexOf('.');

            if (dot >= 0)
            {
                notificationName = notificationName[(dot + 1)..];
            }

            var stem = Naming.Pascal(notificationName);
            var dispatcherName = stem + "NotificationDispatcher";

            if (!declaredNotificationDispatchers.Contains(dispatcherName, StringComparer.Ordinal))
            {
                declaredNotificationDispatchers.Add(dispatcherName);
            }

            var willExist = NotificationDispatcherWillExist(model, target, module, moduleNamespace, notificationName);

            if (!existingNotificationDispatchers.Contains(dispatcherName, StringComparer.Ordinal) && willExist)
            {
                existingNotificationDispatchers.Add(dispatcherName);
            }

            Record? notificationRecord = null;

            if (model.ById.TryGetValue(Naming.StripFragment(sends), out var byId)
                && byId.Type == RecordTypes.Notification
                && !byId.Derived)
            {
                notificationRecord = byId;
            }
            else
            {
                foreach (var candidate in model.Records
                    .Where(candidate => candidate.Type == RecordTypes.Notification && !candidate.Derived))
                {
                    if (!Identifiers.TrySplit(candidate.Id, out _, out var home, out var candidateName)
                        || candidateName.Length == 0
                        || !string.Equals(candidateName, notificationName, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var candidateModule = candidate.Module ?? home;

                    if (candidateModule is not null
                        && !string.Equals(candidateModule, module, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    notificationRecord = candidate;
                    break;
                }
            }

            NotificationsRenderer.NotificationSpec? spec = null;

            if (notificationRecord is not null)
            {
                var specErrors = new List<string>();

                if (NotificationsRenderer.TryBuildSpec(notificationRecord, model, specErrors, out var built, notificationTarget))
                {
                    spec = built;
                }
            }

            candidates.Add(new NotificationSendCandidate(
                sends,
                notificationName,
                dispatcherName,
                stem + "Notification",
                ReadBindingMapOf(entry),
                notificationRecord,
                spec,
                willExist));
        }

        return candidates;
    }

    /// <summary>Reads the explicit argument mappings of one effect entry, merging its <c>from</c>, <c>arguments</c>, and <c>bindings</c> maps in that order.</summary>
    /// <param name="entry">The effect entry JSON object.</param>
    /// <returns>The merged target-name to binding-text mappings.</returns>
    private static Dictionary<string, string> ReadBindingMapOf(JsonElement entry)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var fieldName in new[] { RecordFields.From, "arguments", "bindings" })
        {
            if (entry.ValueKind != JsonValueKind.Object
                || !entry.TryGetProperty(fieldName, out var node)
                || node.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            foreach (var prop in node.EnumerateObject())
            {
                if (BindingTextOf(prop.Value) is { Length: > 0 } text)
                {
                    map[prop.Name] = text;
                }
            }
        }

        return map;
    }

    /// <summary>Renders one binding value as binding text: a string as written, a boolean, number, or null as its literal.</summary>
    /// <param name="value">The binding JSON value.</param>
    /// <returns>The binding text, or null for composite values.</returns>
    private static string? BindingTextOf(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Number => value.GetRawText(),
        JsonValueKind.Null => "null",
        _ => null,
    };

    /// <summary>
    ///     Whether the <c>{Stem}NotificationDispatcher</c> type of one notification will exist for a
    ///     reaction handler of one module to inject. The type exists when a hand-written declaration
    ///     stands in the notification folder, a previously generated dispatcher file stands there, or
    ///     one of the model's source trees declares it in the expected notification namespace. It also
    ///     exists when notification sync will generate it: a <c>notifications</c> target is configured,
    ///     the notification record of the module builds cleanly, no hand-written notification type
    ///     suppresses the generated files, and the platform messenger interface is present. Those are
    ///     the same gates <c>CollectNotifications</c> applies before emitting a dispatcher file.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The active <c>reaction-dispatch</c> sync target.</param>
    /// <param name="module">The owning module name of the reaction.</param>
    /// <param name="moduleNamespace">The C# namespace of the owning module.</param>
    /// <param name="notificationName">The kebab-case notification name segment the reaction sends.</param>
    /// <returns>True when the dispatcher type will exist; otherwise false.</returns>
    private static bool NotificationDispatcherWillExist(
        ProjectModel model,
        SyncTarget target,
        string module,
        string moduleNamespace,
        string notificationName)
    {
        var stem = Naming.Pascal(notificationName);
        var dispatcherName = stem + "NotificationDispatcher";
        var notificationTypeName = stem + "Notification";
        var notificationTarget = model.Config.Sync.FirstOrDefault(candidate =>
            candidate.Kind == "notifications" && candidate.Stack == "dotnet");
        var effectiveTarget = notificationTarget ?? target;
        var folder = Path.Combine(
            SyncPlan.ResolveDotnetFolder(model.Config.Root, effectiveTarget, module),
            "Application",
            "Notifications",
            stem);

        if (NotificationsRenderer.SuppressorOf(folder, dispatcherName, ["SendAsync"]) is not null
            || File.Exists(Path.Combine(folder, dispatcherName + ".generated.cs")))
        {
            return true;
        }

        var expectedNamespace = moduleNamespace + ".Application.Notifications." + stem;

        if (SourceTreesDeclareType(model, expectedNamespace, dispatcherName))
        {
            return true;
        }

        if (notificationTarget is null)
        {
            return false;
        }

        Record? notificationRecord = null;

        foreach (var candidate in model.Records
            .Where(candidate => candidate.Type == RecordTypes.Notification && !candidate.Derived))
        {
            if (!Identifiers.TrySplit(candidate.Id, out _, out var home, out var candidateName)
                || candidateName.Length == 0
                || !string.Equals(candidateName, notificationName, StringComparison.Ordinal))
            {
                continue;
            }

            var candidateModule = candidate.Module ?? home;

            if (candidateModule is not null
                && !string.Equals(candidateModule, module, StringComparison.Ordinal))
            {
                continue;
            }

            notificationRecord = candidate;
            break;
        }

        if (notificationRecord is null
            || NotificationsRenderer.SuppressorOf(folder, notificationTypeName, []) is not null
            || !NotificationsRenderer.MessengerPresent(model, "IMessenger"))
        {
            return false;
        }

        var specErrors = new List<string>();

        return NotificationsRenderer.TryBuildSpec(
            notificationRecord,
            model,
            specErrors,
            out _,
            notificationTarget);
    }

    /// <summary>Whether one of the model's source trees declares a top-level type of one name in one namespace, read through Roslyn.</summary>
    /// <param name="model">The built project model holding the source trees.</param>
    /// <param name="expectedNamespace">The namespace the declaration must stand in.</param>
    /// <param name="typeName">The simple type name under consideration.</param>
    /// <returns>True when a source tree declares the type in that namespace; otherwise false.</returns>
    private static bool SourceTreesDeclareType(ProjectModel model, string expectedNamespace, string typeName)
    {
        var declared = SyncPlan.Memoize(
            "reaction-dispatch-declared-types",
            () =>
            {
                var types = new HashSet<(string TypeName, string? NamespaceName)>();

                foreach (var tree in model.SourceTrees.Values)
                {
                    foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
                    {
                        if (declaration.Parent is TypeDeclarationSyntax)
                        {
                            continue;
                        }

                        types.Add((declaration.Identifier.ValueText, DeclaredNamespaceOf(declaration)));
                    }
                }

                return types;
            });

        return declared.Contains((typeName, expectedNamespace));
    }

    /// <summary>Gets the declared namespace of a top-level type declaration, or null when no namespace declares it.</summary>
    /// <param name="declaration">The type declaration to inspect.</param>
    /// <returns>The declared namespace, or null when the declaration stands in no namespace.</returns>
    private static string? DeclaredNamespaceOf(TypeDeclarationSyntax declaration)
    {
        var parts = declaration.Ancestors()
            .OfType<BaseNamespaceDeclarationSyntax>()
            .Select(space => space.Name.ToString())
            .Reverse()
            .Where(name => name.Length > 0)
            .ToList();

        return parts.Count > 0 ? string.Join('.', parts) : null;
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

            // recurring-command and fan-out-worker jobs are owned by RecurringJobsRenderer.
            if (job.Raw.TryGetProperty("kind", out var jobKindNode)
                && jobKindNode.ValueKind == JsonValueKind.String
                && jobKindNode.GetString() is "recurring-command" or "fan-out-worker")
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

    /// <summary>Renders one generated sealed reaction handler class.</summary>
    /// <param name="spec">The resolved reaction handler specification.</param>
    /// <param name="model">Optional built project model used to resolve typed-identifier namespaces.</param>
    /// <param name="target">Optional active sync target used to resolve typed-identifier namespaces.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderReactionDotnet(ReactionHandlerSpec spec, ProjectModel? model = null, SyncTarget? target = null)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ValidateTriggerVisibility(spec);

        var hasCommands = spec.Effects.Count > 0;
        var hasAnyRefusal = spec.Effects.Any(effect => effect.Refusal is not null);
        var notificationDispatcherNames = new List<string>();

        foreach (var dispatcher in spec.NotificationDispatchers ?? [])
        {
            if (!notificationDispatcherNames.Contains(dispatcher, StringComparer.Ordinal))
            {
                notificationDispatcherNames.Add(dispatcher);
            }
        }

        foreach (var dispatch in spec.NotificationDispatches ?? [])
        {
            if (!notificationDispatcherNames.Contains(dispatch.DispatcherName, StringComparer.Ordinal))
            {
                notificationDispatcherNames.Add(dispatch.DispatcherName);
            }
        }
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

        foreach (var effect in spec.Effects)
        {
            foreach (var dispatch in new MappedDispatch?[] { effect.Primary, effect.Refusal })
            {
                if (dispatch is null)
                {
                    continue;
                }

                if (dispatch.ArgumentExpressions.Any(expression => expression.Contains("Guid.Parse(", StringComparison.Ordinal)))
                {
                    usings.Add("System");
                }

                for (var index = 0; index < dispatch.ArgumentExpressions.Count && index < dispatch.Command.Inputs.Count; index++)
                {
                    var dispatchInput = dispatch.Command.Inputs[index];

                    if (dispatchInput.Type != "id"
                        || dispatchInput.HeldOpaque
                        || !dispatch.ArgumentExpressions[index].Contains(".From(", StringComparison.Ordinal)
                        || ScaffoldNaming.IdType(dispatchInput.Identifies) == "Guid"
                        || dispatchInput.Identifies is not { Length: > 0 } identifies
                        || !Identifiers.TrySplit(identifies, out _, out var identifiesModule, out var identifiesName)
                        || identifiesName.Length == 0)
                    {
                        continue;
                    }

                    var module = identifiesModule is { Length: > 0 } ? identifiesModule : spec.Module;
                    var ownerNamespace = $"{spec.RootNamespace}.{SyncNaming.ModulePascal(module)}";
                    usings.Add(SyncPlan.TypedIdUsingNamespaceOf(model, target, module, identifiesName, "Domain", ownerNamespace));
                }
            }
        }

        if ((spec.NotificationDispatches ?? []).Any(dispatch =>
                dispatch.ArgumentExpressions.Any(expression => expression.Contains("Guid.Parse(", StringComparison.Ordinal))))
        {
            usings.Add("System");
        }

        if (notificationDispatcherNames is { Count: > 0 })
        {
            var moduleNamespace = spec.HandlerNamespace.Split(".Application.", StringSplitOptions.None)[0];
            foreach (var dispatcher in notificationDispatcherNames)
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

        var lines = new List<string>(SyncNaming.FileHeaderLines());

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

        var classDeclaration = $"internal sealed class {spec.ClassName} : IEventHandler<{spec.Trigger.EventType}>";
        if (classDeclaration.Length <= 140)
        {
            lines.Add(classDeclaration);
        }
        else
        {
            lines.Add($"internal sealed class {spec.ClassName}");
            lines.Add($"    : IEventHandler<{spec.Trigger.EventType}>");
        }
        lines.Add("{");

        if (hasCommands || (notificationDispatcherNames is { Count: > 0 }))
        {
            if (hasCommands)
            {
                lines.Add("    /// <summary>The command mediator the handler dispatches its effect through.</summary>");
                lines.Add("    private readonly ICommandMediator _commands;");
                lines.Add("");
            }

            if (notificationDispatcherNames is { Count: > 0 })
            {
                foreach (var dispatcher in notificationDispatcherNames)
                {
                    var fieldName = "_" + char.ToLowerInvariant(dispatcher[0]) + dispatcher[1..];
                    lines.Add($"    /// <summary>The dispatcher for {dispatcher}.</summary>");
                    lines.Add($"    private readonly {dispatcher} {fieldName};");
                    lines.Add("");
                }
            }

            var constructorSummary = $"    /// <summary>Initializes a new instance of the <see cref=\"{spec.ClassName}\"/> class.</summary>";
            if (constructorSummary.Length <= 140)
            {
                lines.Add(constructorSummary);
            }
            else
            {
                lines.Add("    /// <summary>Initializes a new instance of the");
                lines.Add($"    /// <see cref=\"{spec.ClassName}\"/> class.</summary>");
            }

            if (hasCommands)
            {
                lines.Add("    /// <param name=\"commands\">The command mediator the handler dispatches its effect through.</param>");
            }

            if (notificationDispatcherNames is { Count: > 0 })
            {
                foreach (var dispatcher in notificationDispatcherNames)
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

            if (notificationDispatcherNames is { Count: > 0 })
            {
                foreach (var dispatcher in notificationDispatcherNames)
                {
                    var paramName = char.ToLowerInvariant(dispatcher[0]) + dispatcher[1..];
                    constructorParams.Add($"{dispatcher} {paramName}");
                }
            }

            lines.AddRange(SyncNaming.WrapArguments(
                $"public {spec.ClassName}(",
                constructorParams,
                ")",
                "    "));
            lines.Add("    {");

            if (hasCommands)
            {
                lines.Add("        _commands = commands ?? throw new global::System.ArgumentNullException(nameof(commands));");
            }

            if (notificationDispatcherNames is { Count: > 0 })
            {
                foreach (var dispatcher in notificationDispatcherNames)
                {
                    var fieldName = "_" + char.ToLowerInvariant(dispatcher[0]) + dispatcher[1..];
                    var paramName = char.ToLowerInvariant(dispatcher[0]) + dispatcher[1..];
                    var assignment = $"        {fieldName} = {paramName} ?? throw new global::System.ArgumentNullException(nameof({paramName}));";
                    if (assignment.Length <= 140)
                    {
                        lines.Add(assignment);
                    }
                    else
                    {
                        lines.Add($"        {fieldName} = {paramName}");
                        lines.Add($"            ?? throw new global::System.ArgumentNullException(nameof({paramName}));");
                    }
                }
            }

            lines.Add("    }");
            lines.Add("");
        }

        lines.Add($"    /// <summary>Handles the <see cref=\"{spec.Trigger.EventType}\"/> fact through the reaction's declared effects.</summary>");
        lines.Add("    /// <param name=\"event\">The trigger event instance.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>A task representing the asynchronous operation.</returns>");
        lines.AddRange(SyncNaming.WrapArguments(
            "public async Task HandleAsync(",
            [$"{spec.Trigger.EventType} @event", "CancellationToken cancellationToken = default"],
            ")",
            "    "));
        lines.Add("    {");
        lines.Add("        global::System.ArgumentNullException.ThrowIfNull(@event);");

        if (spec.SkippedWhenExpression is { Length: > 0 } skippedExpression)
        {
            var guardLine = $"        if ({skippedExpression})";

            if (guardLine.Length <= 140)
            {
                lines.Add(guardLine);
            }
            else
            {
                lines.Add("        if (");
                lines.Add($"            {skippedExpression}");
                lines.Add("        )");
            }

            lines.Add("        {");
            lines.Add("            return;");
            lines.Add("        }");
            lines.Add("");
        }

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

            if (effect.Refusal is { } refusal)
            {
                var refusalCmdVar = "refusalCommand" + suffix;
                var refusalSettingsVar = "refusalSettings" + suffix;

                lines.Add("");
                lines.Add("        try");
                lines.Add("        {");
                lines.Add($"            await _commands.SendAsync({cmdVar}, {settingsVar}, cancellationToken).ConfigureAwait(false);");
                lines.Add("        }");
                var refusalUsed = refusal.ArgumentExpressions.Any(expression => expression.Contains("refusal.", StringComparison.Ordinal))
                    || refusal.IdempotencyKeyExpression?.Contains("refusal.", StringComparison.Ordinal) == true
                    || refusal.TenantIdExpression?.Contains("refusal.", StringComparison.Ordinal) == true;
                lines.Add(refusalUsed
                    ? "        catch (LiteBusMessageDeniedException refusal)"
                    : "        catch (LiteBusMessageDeniedException)");
                lines.Add("        {");
                lines.Add($"            var {refusalCmdVar} = {BuildCommandConstruction(refusal.Command, refusal.ArgumentExpressions)};");
                EmitSettingsBlock(lines, refusalSettingsVar, refusal.IdempotencyKeyExpression, refusal.TenantIdExpression, "            ", spec.SystemIdentityExpression);
                lines.Add($"            await _commands.SendAsync({refusalCmdVar}, {refusalSettingsVar}, cancellationToken).ConfigureAwait(false);");
                lines.Add("        }");
            }
            else
            {
                lines.Add($"        await _commands.SendAsync({cmdVar}, {settingsVar}, cancellationToken).ConfigureAwait(false);");
            }
        }

        foreach (var dispatch in spec.NotificationDispatches ?? [])
        {
            var fieldName = "_" + char.ToLowerInvariant(dispatch.DispatcherName[0]) + dispatch.DispatcherName[1..];
            var arguments = dispatch.ArgumentExpressions
                .Append(dispatch.AudienceExpression)
                .Append($"\"{SyncNaming.EscapeLiteral(dispatch.Locale)}\"")
                .ToList();
            var construction = $"new {dispatch.NotificationTypeName}({string.Join(", ", arguments)})";

            lines.Add("");
            lines.AddRange(SyncNaming.WrapArguments(
                $"await {fieldName}.SendAsync(",
                [construction, "cancellationToken"],
                ").ConfigureAwait(false);",
                "        "));
        }

        lines.Add("    }");
        lines.Add("}");

        TrimRenderedUsings(lines, spec.HandlerNamespace);

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the generated sealed schedule class for a job.</summary>
    /// <param name="spec">The resolved job dispatch specification.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderJobScheduleDotnet(JobDispatchSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var kebab = Naming.Kebab(spec.Folder);
        var lines = new List<string>(SyncNaming.FileHeaderLines())
        {
            "using System;",
            "",
            $"namespace {spec.JobNamespace};",
            "",
            $"/// <summary>The schedule of the {SyncNaming.EscapeXml(kebab)} job ({SyncNaming.EscapeXml(spec.JobId)}).</summary>",
            SyncNaming.ImplementsLine(spec.JobId, "schedule"),
            $"internal sealed class {spec.Folder}Schedule",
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
                ? $"            return TimeSpan.FromTicks({intervalTicks.ToString(CultureInfo.InvariantCulture)}L);"
                : "            return null;",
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
                ? $"            return \"{SyncNaming.EscapeLiteral(tzLiteral)}\";"
                : "            return null;",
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
            "}",
        };

        TrimRenderedUsings(lines, spec.JobNamespace);

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the generated sealed job dispatcher class.</summary>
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

        var lines = new List<string>(SyncNaming.FileHeaderLines());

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
        lines.Add($"internal sealed class {spec.Folder}Job");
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

        lines.Add("    /// <summary>Runs one batch over the selected items within the declared batch size, dispatching each item's command.</summary>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>A task representing the asynchronous batch run.</returns>");
        lines.Add("    public async Task RunBatchAsync(CancellationToken cancellationToken = default)");
        lines.Add("    {");

        if (spec.PrimaryCommand is { } primary)
        {
            lines.Add("        var items = new List<object?>();");
            lines.Add("        var processed = 0;");
            lines.Add("");
            lines.Add("        foreach (var item in items)");
            lines.Add("        {");
            lines.Add("            cancellationToken.ThrowIfCancellationRequested();");

            if (primary.Inputs.All(input => !input.Required) && primary.CanConstructWithDefaults)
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
                lines.Add("            catch (LiteBusMessageDeniedException)");
                lines.Add("            {");
                lines.Add($"                {refusal.MessageName}? refusalCommand = null;");
                EmitSettingsBlock(lines, "refusalSettings", null, null, "            ", spec.SystemIdentityExpression);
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

        lines.Add("    }");
        lines.Add("}");

        TrimRenderedUsings(lines, spec.JobNamespace);

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    ///     Joins the reaction action name and one trigger fact folder into a handler stem,
    ///     deduplicating the seam with <see cref="SyncNaming.JoinPascalNames" /> and stripping
    ///     any trailing fact segment the action already ends with, so a reaction named for one
    ///     fact and triggered by a longer fact sharing that segment does not repeat the segment.
    /// </summary>
    /// <param name="action">The PascalCase reaction action name.</param>
    /// <param name="factFolder">The <c>On{Fact}</c> trigger folder name.</param>
    /// <returns>The deduplicated handler stem without the <c>EventHandler</c> suffix.</returns>
    internal static string ReactionStemOf(string action, string factFolder)
    {
        var factWords = SyncNaming.SplitPascalWords(factFolder);
        var coreWords = (factWords.Count > 0
            && string.Equals(factWords[0], "On", StringComparison.OrdinalIgnoreCase)
                ? factWords.Skip(1)
                : factWords).ToList();
        var actionWords = SyncNaming.SplitPascalWords(action);
        var overlap = 0;
        var maxOverlap = Math.Min(coreWords.Count, actionWords.Count);

        for (var candidate = maxOverlap; candidate >= 1; candidate--)
        {
            var matched = true;
            for (var index = 0; index < candidate; index++)
            {
                if (!string.Equals(
                    coreWords[coreWords.Count - candidate + index],
                    actionWords[actionWords.Count - candidate + index],
                    StringComparison.OrdinalIgnoreCase))
                {
                    matched = false;
                    break;
                }
            }

            if (matched)
            {
                overlap = candidate;
                break;
            }
        }

        if (overlap == 0)
        {
            return SyncNaming.JoinPascalNames(action, factFolder);
        }

        if (overlap == coreWords.Count)
        {
            return action;
        }

        var remainder = string.Concat(coreWords.Take(coreWords.Count - overlap));
        return SyncNaming.JoinPascalNames(action, "On" + remainder);
    }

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
            || eventName.Length == 0
            || (kind == RecordTypes.IntegrationEvent ? !allowIntegration : (home is null || kind is not ("module-event" or "domain-event"))))
        {
            error = $"Record '{ownerId}' trigger '{rawTriggerId}' names no valid event identifier.";
            return false;
        }

        if (!model.ById.TryGetValue(bare, out var trigger) || trigger.Derived || trigger.Type != kind)
        {
            error = $"Record '{ownerId}' trigger '{rawTriggerId}' names no declared {kind} record.";
            return false;
        }

        var visibility = EffectiveVisibilityOf(trigger);

        if (!TryValidatePublisherVisibility(ownerId, rawTriggerId, trigger, visibility, out error))
        {
            return false;
        }

        var factStem = home is null || eventName.StartsWith(home + "-", StringComparison.OrdinalIgnoreCase)
            ? eventName
            : home + "-" + eventName;
        var factFolder = "On" + Naming.Pascal(factStem);

        if (kind == RecordTypes.DomainEvent)
        {
            var domainModule = ResolveDomainEventModule(model, trigger, home!);
            var domainTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "domain-events" && item.Stack == "dotnet")
                ?? target;
            var domainModuleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, domainTarget, domainModule);
            var fallbackNamespace = ResolveDomainModuleNamespace(model, target, domainModule)
                + ".Domain." + Naming.PluralPascal(home!) + ".Events";
            var (eventType, eventNamespace) = SyncPlan.ResolveDomainEventType(
                model,
                domainModuleFolder,
                bare,
                home!,
                eventName,
                fallbackNamespace);
            var fields = ReadTriggerObjectFields(trigger.Objects(RecordFields.Fields));

            resolved = new ResolvedTrigger(bare, eventType, eventNamespace, factFolder, fields, visibility, kind);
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

            var module = trigger.Module ?? home!;
            var plural = Naming.PluralPascal(aggregate);
            var defaultNamespace = SyncNaming.ResolveModule(contractTarget.Namespace, module) + $".Contracts.{plural}.Events";
            var defaultTypeName = ContractEventsRenderer.ResolveTypeName(model, trigger, aggregate, domainEventName, eventName, isIntegrationEvent: false);
            var (eventType, eventNamespace) = ResolveDeclaredContractEventType(
                model,
                contractTarget,
                module,
                bare,
                defaultTypeName,
                defaultNamespace,
                isIntegration: false);
            var domainFields = ReadTriggerObjectFields(
                    domainEvent.Objects(RecordFields.Fields),
                    isContractEvent: true,
                    model: model,
                    contractTarget: contractTarget,
                    eventModule: module)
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
                        fields.AddRange(ReadTriggerObjectFields(
                            [entry],
                            isContractEvent: true,
                            model: model,
                            contractTarget: contractTarget,
                            eventModule: module));
                    }
                }
            }

            resolved = new ResolvedTrigger(bare, eventType, eventNamespace, factFolder, fields, visibility, kind);
            return true;
        }

        // Integration event
        var integrationTranslates = trigger.Field(RecordFields.Translates);
        string? integrationAggregate = null;
        string? integrationDomainEventName = null;
        string? translatedModule = null;

        if (integrationTranslates is { Length: > 0 }
            && Identifiers.TrySplit(Naming.StripFragment(integrationTranslates), out var intKind, out var intAgg, out var intDomName)
            && intKind == RecordTypes.DomainEvent
            && intAgg is { Length: > 0 }
            && intDomName.Length > 0)
        {
            integrationAggregate = intAgg;
            integrationDomainEventName = intDomName;
            if (model.ById.TryGetValue(Naming.StripFragment(integrationTranslates), out var translatedDomain))
            {
                translatedModule = ResolveDomainEventModule(model, translatedDomain, intAgg);
            }
        }

        var intModule = trigger.Module ?? home ?? translatedModule ?? "";
        var intPlural = Naming.PluralPascal(integrationAggregate ?? eventName);
        var defaultIntNamespace = SyncNaming.ResolveModule(contractTarget.Namespace, intModule) + $".Contracts.{intPlural}.Events";
        var defaultIntType = ContractEventsRenderer.ResolveTypeName(model, trigger, integrationAggregate, integrationDomainEventName, eventName, isIntegrationEvent: true);
        var (intType, intNamespace) = ResolveDeclaredContractEventType(
            model,
            contractTarget,
            intModule,
            bare,
            defaultIntType,
            defaultIntNamespace,
            isIntegration: true);
        var intObjectFields = ReadTriggerObjectFields(
            trigger.Objects(RecordFields.Fields),
            isContractEvent: true,
            model: model,
            contractTarget: contractTarget,
            eventModule: intModule);
        var intFields = intObjectFields.Count > 0
            ? intObjectFields
            : trigger.Strings(RecordFields.Fields)
                .Where(value => value.Length > 0)
                .Select(value => new TriggerField(value, ScaffoldNaming.PropertyName(value), "text", null, true))
                .ToList();

        resolved = new ResolvedTrigger(bare, intType, intNamespace, factFolder, intFields, visibility, kind);
        return true;
    }

    /// <summary>
    ///     Resolves the CLR type name and namespace of a module or integration contract event, honoring
    ///     any hand-written contract event implementing the record or declaring its wire contract before
    ///     falling back to the default synthesized type name.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="contractTarget">The contract-events sync target.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="recordId">The contract event record identifier.</param>
    /// <param name="defaultTypeName">The default synthesized CLR type name.</param>
    /// <param name="defaultNamespace">The default synthesized CLR namespace.</param>
    /// <param name="isIntegration">Whether the event is an integration event.</param>
    /// <returns>The resolved CLR type name and namespace.</returns>
    private static (string TypeName, string Namespace) ResolveDeclaredContractEventType(
        ProjectModel model,
        SyncTarget contractTarget,
        string module,
        string recordId,
        string defaultTypeName,
        string defaultNamespace,
        bool isIntegration)
    {
        if (string.IsNullOrWhiteSpace(module))
        {
            return (defaultTypeName, defaultNamespace);
        }

        var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, contractTarget, module);
        var contractsFolder = SyncPlan.ResolveContractsFolder(moduleFolder);

        if (SyncPlan.FindDeclaredContractEvent(model, moduleFolder, contractsFolder, recordId) is { } declaredEvent)
        {
            return declaredEvent;
        }

        var wireContractName = ContractEventsRenderer.ContractNameOf(recordId, defaultTypeName, isIntegration, defaultNamespace);
        if (SyncPlan.FindDeclaredMessageContract(model, moduleFolder, contractsFolder, wireContractName) is { } declaredContract)
        {
            return (declaredContract.TypeName, declaredContract.Namespace);
        }

        return (defaultTypeName, defaultNamespace);
    }

    /// <summary>The visibility an event record type carries: domain, module or integration by type, and null for a record that is no event.</summary>
    /// <param name="recordType">The record type to read.</param>
    /// <returns>The visibility the type implies, or null when the type is no event type.</returns>
    internal static string? ImpliedVisibilityOf(string recordType) => recordType switch
    {
        RecordTypes.DomainEvent => DomainVisibility,
        RecordTypes.ModuleEvent => ModuleVisibility,
        RecordTypes.IntegrationEvent => IntegrationVisibility,
        _ => null,
    };

    /// <summary>The visibility an event carries: its declared <c>visibility</c> when it states one, otherwise the visibility its type implies.</summary>
    /// <param name="published">The event record whose visibility is read.</param>
    /// <returns>The declared visibility, or the type-implied visibility when none is declared.</returns>
    internal static string EffectiveVisibilityOf(Record published) =>
        published.Field(RecordFields.Visibility) is { Length: > 0 } declared
            ? declared
            : ImpliedVisibilityOf(published.Type) ?? "";

    /// <summary>Validates that a publishing event declares the visibility its record type carries, so a reaction subscribes to the contract type that publisher actually emits.</summary>
    /// <param name="ownerId">The reaction or process identifier for error reporting.</param>
    /// <param name="rawTriggerId">The raw trigger identifier as declared.</param>
    /// <param name="trigger">The resolved publishing event record.</param>
    /// <param name="effectiveVisibility">The effective visibility of <paramref name="trigger"/>.</param>
    /// <param name="error">The sync error message on failure.</param>
    /// <returns>True when the declared visibility matches the event type; otherwise false.</returns>
    private static bool TryValidatePublisherVisibility(
        string ownerId,
        string rawTriggerId,
        Record trigger,
        string effectiveVisibility,
        out string? error)
    {
        error = null;
        var implied = ImpliedVisibilityOf(trigger.Type);

        if (implied is null
            || effectiveVisibility is not (DomainVisibility or ModuleVisibility or IntegrationVisibility)
            || (trigger.Field(RecordFields.Visibility) is { Length: > 0 } declared && declared != implied))
        {
            error = $"Record '{ownerId}' trigger '{rawTriggerId}' names event '{trigger.Id}' of type '{trigger.Type}' which declares visibility '{trigger.Field(RecordFields.Visibility)}'; events of that type carry visibility '{implied ?? "none"}'. Align the declared visibility with the event type, or trigger on an event whose type matches the declared visibility.";
            return false;
        }

        return true;
    }

    /// <summary>The visibility a contract event type name carries from its suffix: integration for <c>*IntegrationEvent</c>, module for <c>*ModuleEvent</c>, and domain for every other event type name.</summary>
    /// <param name="eventType">The C# event type name to read.</param>
    /// <returns>The visibility the type name carries.</returns>
    internal static string VisibilityOfTypeName(string eventType) =>
        eventType.EndsWith("IntegrationEvent", StringComparison.Ordinal)
            ? IntegrationVisibility
            : eventType.EndsWith("ModuleEvent", StringComparison.Ordinal)
                ? ModuleVisibility
                : DomainVisibility;

    /// <summary>Refuses a hand-built handler specification whose subscribed event type contradicts the publishing event visibility, so rendering never emits a <c>*ModuleEvent</c> handler for an integration publisher or the reverse.</summary>
    /// <param name="spec">The handler specification to validate.</param>
    /// <exception cref="ArgumentException">The trigger visibility contradicts the subscribed event type or the publisher record type.</exception>
    private static void ValidateTriggerVisibility(ReactionHandlerSpec spec)
    {
        var trigger = spec.Trigger;
        ArgumentNullException.ThrowIfNull(trigger);
        var effective = trigger.Visibility.Length > 0
            ? trigger.Visibility
            : VisibilityOfTypeName(trigger.EventType);

        if (effective is not (DomainVisibility or ModuleVisibility or IntegrationVisibility))
        {
            throw new ArgumentException(
                $"Reaction handler '{spec.ClassName}' trigger '{trigger.EventId}' declares unknown visibility '{effective}'; a publishing event carries visibility 'domain', 'module', or 'integration'.",
                nameof(spec));
        }

        if (trigger.EventRecordType.Length > 0
            && ImpliedVisibilityOf(trigger.EventRecordType) is { } implied
            && implied != effective)
        {
            throw new ArgumentException(
                $"Reaction handler '{spec.ClassName}' trigger '{trigger.EventId}' has visibility '{effective}', but events of type '{trigger.EventRecordType}' carry visibility '{implied}'.",
                nameof(spec));
        }

        var mismatch = effective switch
        {
            IntegrationVisibility => !trigger.EventType.EndsWith("IntegrationEvent", StringComparison.Ordinal),
            ModuleVisibility => !trigger.EventType.EndsWith("ModuleEvent", StringComparison.Ordinal),
            _ => trigger.EventType.EndsWith("IntegrationEvent", StringComparison.Ordinal)
                || trigger.EventType.EndsWith("ModuleEvent", StringComparison.Ordinal),
        };

        if (mismatch)
        {
            var required = effective switch
            {
                IntegrationVisibility => "*IntegrationEvent",
                ModuleVisibility => "*ModuleEvent",
                _ => "a domain event type",
            };
            throw new ArgumentException(
                $"Reaction handler '{spec.ClassName}' subscribes to '{trigger.EventType}' for trigger '{trigger.EventId}', but the publishing event has visibility '{effective}', which requires {required}.",
                nameof(spec));
        }
    }

    /// <summary>The bare identifiers of every event a reaction, process trigger, or read model in the model subscribes to.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The subscribed event identifiers, fragments stripped.</returns>
    internal static HashSet<string> SubscribedEventIds(ProjectModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var subscribed = new HashSet<string>(StringComparer.Ordinal);

        foreach (var reaction in model.Records.Where(record => record.Type == RecordTypes.Reaction))
        {
            foreach (var trigger in reaction.Ids(RecordFields.TriggeredBy))
            {
                if (trigger.Length > 0)
                {
                    subscribed.Add(Identifiers.BaseId(trigger));
                }
            }
        }

        foreach (var process in model.Records.Where(record => record.Type == RecordTypes.Process && !record.Derived))
        {
            if (process.Field(RecordFields.TriggeredBy) is { Length: > 0 } triggeredBy)
            {
                subscribed.Add(Identifiers.BaseId(triggeredBy));
            }
        }

        foreach (var readModel in model.Records.Where(record => record.Type == RecordTypes.ReadModel))
        {
            foreach (var field in readModel.Objects(RecordFields.Fields))
            {
                if (field.ValueKind == JsonValueKind.Object
                    && field.TryGetProperty(RecordFields.From, out var from)
                    && from.ValueKind == JsonValueKind.String
                    && from.GetString() is { Length: > 0 } fromId)
                {
                    var hash = fromId.IndexOf('#');

                    subscribed.Add(Identifiers.BaseId(hash < 0 ? fromId : fromId[..hash]));
                }

                if (field.ValueKind == JsonValueKind.Object
                    && field.TryGetProperty(RecordFields.ErasedBy, out var erasedBy)
                    && erasedBy.ValueKind == JsonValueKind.String
                    && erasedBy.GetString() is { Length: > 0 } erasedId)
                {
                    subscribed.Add(Identifiers.BaseId(erasedId));
                }
            }

            foreach (var removedBy in readModel.Ids(RecordFields.RemovedBy))
            {
                if (removedBy.Length > 0)
                {
                    subscribed.Add(Identifiers.BaseId(removedBy));
                }
            }
        }

        return subscribed;
    }

    /// <summary>Whether any reaction, process trigger, or read model in the model subscribes to one event.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="eventId">The event identifier, with or without a fragment.</param>
    /// <returns>True when a subscriber names the event; otherwise false.</returns>
    internal static bool HasSubscriber(ProjectModel model, string eventId) =>
        SubscribedEventIds(model).Contains(Identifiers.BaseId(eventId));

    /// <summary>Whether an outbox translator may stage one contract event: integration events always, and a module event only when a subscriber answers it, so staging never produces an event no handler receives. The outbox translator generation path in <see cref="OutboxWiringRenderer"/> calls this before adding a translation target for a contract event record.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="candidate">The contract event record considered for staging.</param>
    /// <returns>True when the event may be staged; otherwise false.</returns>
    internal static bool ShouldStageModuleEvent(ProjectModel model, Record candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);

        return candidate.Type != RecordTypes.ModuleEvent
            || HasSubscriber(model, candidate.Id);
    }

    /// <summary>Every module event no reaction, process trigger, or read model in the model subscribes to, in identifier order. The outbox translator generation path in <see cref="OutboxWiringRenderer"/> stages none of these records.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The unsubscribed module event records.</returns>
    internal static IReadOnlyList<Record> UnsubscribedModuleEvents(ProjectModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var subscribed = SubscribedEventIds(model);

        return
        [
            .. model.Records
                .Where(record => record.Type == RecordTypes.ModuleEvent
                    && !record.Derived
                    && !subscribed.Contains(Identifiers.BaseId(record.Id)))
                .OrderBy(record => record.Id, StringComparer.Ordinal),
        ];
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
        var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, messagesTarget, module);
        var contractsFolder = SyncPlan.ResolveContractsFolder(moduleFolder);
        var (fallbackInputsNamespace, _) = SyncPlan.MessageNamespacesOf(model, target, record, module, segment, stem);
        var inputsNamespace = fallbackInputsNamespace;
        var messageTypeName = messageName;

        if (SyncPlan.FindDeclaredType(model, moduleFolder, contractsFolder, messageName, ignoreCase: true) is { } declaredMessage)
        {
            messageTypeName = declaredMessage.TypeName;
            inputsNamespace = declaredMessage.Namespace;
        }

        var inputs = ScaffoldPlan.ReadInputs(record)
            .Where(input => !string.Equals(input.Origin, "derived", StringComparison.Ordinal))
            .ToList();
        var (keyed, keyTemplate) = IdempotencyOf(record);
        var requiresTenant = RequiresTenant(record);
        var canConstructWithDefaults = CanConstructCommandWithDefaults(
            model,
            moduleFolder,
            contractsFolder,
            messageTypeName,
            inputsNamespace,
            inputs,
            recordStyle: null);

        resolved = new ResolvedCommand(
            bare,
            module,
            messageTypeName,
            inputsNamespace,
            null,
            inputs,
            keyed,
            keyTemplate,
            requiresTenant,
            canConstructWithDefaults);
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

        var useInit = string.Equals(command.RecordStyle, "init-properties", StringComparison.Ordinal);

        if (useInit)
        {
            var assignments = command.Inputs
                .Select((input, index) => $"{ScaffoldNaming.PropertyName(input.Name)} = {argumentExpressions[index]}");
            return $"new {command.MessageName} {{ {string.Join(", ", assignments)} }}";
        }

        return $"new {command.MessageName}({string.Join(", ", argumentExpressions)})";
    }

    /// <summary>One declared command type found in source under a module folder, with its namespace and generated-file flag.</summary>
    /// <param name="Declaration">The type declaration syntax.</param>
    /// <param name="Namespace">The enclosing namespace text, or null when no namespace wraps the declaration.</param>
    /// <param name="IsGenerated">Whether the declaring file is a generated file.</param>
    private sealed record DeclaredCommandType(TypeDeclarationSyntax Declaration, string? Namespace, bool IsGenerated);

    /// <summary>Checks whether the declared command type can be constructed from the declared inputs with default arguments.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="moduleFolder">The resolved module project directory of the command module.</param>
    /// <param name="contractsFolder">The optional Contracts directory of the command module.</param>
    /// <param name="messageTypeName">The declared command type name.</param>
    /// <param name="inputsNamespace">The resolved namespace of the command type.</param>
    /// <param name="inputs">The non-derived inputs of the command in record order.</param>
    /// <param name="recordStyle">The declared record style of the command, or null when none is stated, which constructs positionally.</param>
    /// <returns>True when no declaration exists in source or the declared type accepts the default construction; otherwise false.</returns>
    private static bool CanConstructCommandWithDefaults(
        ProjectModel model,
        string moduleFolder,
        string? contractsFolder,
        string messageTypeName,
        string inputsNamespace,
        List<ScaffoldPlan.ScaffoldInput> inputs,
        string? recordStyle)
    {
        var declarations = FindDeclaredCommandTypes(model, moduleFolder, contractsFolder, messageTypeName, inputsNamespace);

        if (declarations.Count == 0)
        {
            return true;
        }

        return string.Equals(recordStyle, "init-properties", StringComparison.Ordinal)
            ? SupportsInitConstruction(declarations, inputs)
            : SupportsPositionalConstruction(declarations, inputs.Count);
    }

    /// <summary>Finds declarations of one command type in the model source trees and on disk, preferring the resolved namespace and hand-written files.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="moduleFolder">The resolved module project directory of the command module.</param>
    /// <param name="contractsFolder">The optional Contracts directory of the command module.</param>
    /// <param name="messageTypeName">The declared command type name.</param>
    /// <param name="inputsNamespace">The resolved namespace of the command type.</param>
    /// <returns>The matching type declarations in deterministic file order.</returns>
    private static List<DeclaredCommandType> FindDeclaredCommandTypes(
        ProjectModel model,
        string moduleFolder,
        string? contractsFolder,
        string messageTypeName,
        string inputsNamespace)
    {
        var roots = new List<string>();

        void AddRoot(string? candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                return;
            }

            var full = Path.GetFullPath(candidate);

            if (Directory.Exists(full) && !roots.Contains(full, StringComparer.OrdinalIgnoreCase))
            {
                roots.Add(full);
            }
        }

        AddRoot(moduleFolder);
        AddRoot(contractsFolder);
        var found = new List<DeclaredCommandType>();

        void Collect(string filePath, SyntaxTree tree)
        {
            var isGenerated = Path.GetFileName(filePath).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase);

            foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declaration.Parent is TypeDeclarationSyntax
                    || !string.Equals(declaration.Identifier.ValueText, messageTypeName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                found.Add(new DeclaredCommandType(declaration, DeclaredNamespaceOf(declaration), isGenerated));
            }
        }

        var seenFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var rootPrefixes = roots
            .Select(root => root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar)
            .ToList();

        foreach (var (normalized, tree) in SyncPlan.GetNormalizedSourceTrees(model).SortedEntries)
        {
            if (!Path.IsPathFullyQualified(normalized)
                || !rootPrefixes.Any(prefix => normalized.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                || SyncPlan.IsDeletedPath(normalized)
                || !seenFiles.Add(normalized))
            {
                continue;
            }

            Collect(normalized, tree);
        }

        foreach (var root in roots)
        {
            foreach (var file in SourceTree.Files(root, ".cs").OrderBy(path => path, StringComparer.Ordinal))
            {
                var full = Path.GetFullPath(file);

                if (SyncPlan.IsDeletedPath(full) || !seenFiles.Add(full))
                {
                    continue;
                }

                if (Path.GetRelativePath(root, full).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    .Any(segment => string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase)))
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

                Collect(full, CSharpSyntaxTree.ParseText(text));
            }
        }

        var matchingNamespace = found
            .Where(item => string.Equals(item.Namespace, inputsNamespace, StringComparison.Ordinal))
            .ToList();
        var active = matchingNamespace.Count > 0 ? matchingNamespace : found;
        var nonGenerated = active.Where(item => !item.IsGenerated).ToList();

        return nonGenerated.Count > 0 ? nonGenerated : active;
    }

    /// <summary>Whether the declared types accept positional construction with the given number of default arguments and no required members.</summary>
    /// <param name="declarations">The declared command type parts.</param>
    /// <param name="argumentCount">The number of default arguments the construction passes.</param>
    /// <returns>True when an accessible constructor accepts that many arguments; otherwise false.</returns>
    private static bool SupportsPositionalConstruction(IReadOnlyList<DeclaredCommandType> declarations, int argumentCount)
    {
        if (RequiredMemberNames(declarations).Count > 0)
        {
            return false;
        }

        return ConstructorSignatures(declarations).Any(parameters => CallableWithArgumentCount(parameters, argumentCount));
    }

    /// <summary>Whether the declared types accept init construction assigning a default to every declared input.</summary>
    /// <param name="declarations">The declared command type parts.</param>
    /// <param name="inputs">The non-derived inputs of the command in record order.</param>
    /// <returns>True when a parameterless constructor exists, every input names a settable member, and every required member is assigned; otherwise false.</returns>
    private static bool SupportsInitConstruction(
        IReadOnlyList<DeclaredCommandType> declarations,
        List<ScaffoldPlan.ScaffoldInput> inputs)
    {
        if (!ConstructorSignatures(declarations).Any(parameters => CallableWithArgumentCount(parameters, 0)))
        {
            return false;
        }

        var assigned = inputs
            .Select(input => ScaffoldNaming.PropertyName(input.Name))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (!assigned.All(name => SettableMemberNames(declarations).Contains(name)))
        {
            return false;
        }

        return RequiredMemberNames(declarations).All(name => assigned.Contains(name));
    }

    /// <summary>Collects the accessible instance constructor signatures of the declared types, including a record primary constructor and the implicit parameterless constructor.</summary>
    /// <param name="declarations">The declared command type parts.</param>
    /// <returns>The accessible constructor parameter lists.</returns>
    private static List<IReadOnlyList<ParameterSyntax>> ConstructorSignatures(IReadOnlyList<DeclaredCommandType> declarations)
    {
        var explicitConstructors = declarations
            .SelectMany(item => item.Declaration.Members.OfType<ConstructorDeclarationSyntax>())
            .Where(ctor => !ctor.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword)))
            .Where(ctor => !ctor.Modifiers.Any(modifier =>
                modifier.IsKind(SyntaxKind.PrivateKeyword) || modifier.IsKind(SyntaxKind.ProtectedKeyword)))
            .ToList();

        if (explicitConstructors.Count > 0)
        {
            return explicitConstructors
                .Select(ctor => (IReadOnlyList<ParameterSyntax>)ctor.ParameterList.Parameters.ToList())
                .ToList();
        }

        var primaryConstructors = declarations
            .Select(item => item.Declaration.ParameterList?.Parameters)
            .Where(parameters => parameters is not null)
            .Select(parameters => (IReadOnlyList<ParameterSyntax>)parameters!.Value.ToList())
            .ToList();

        if (primaryConstructors.Count > 0)
        {
            return primaryConstructors;
        }

        return [Array.Empty<ParameterSyntax>()];
    }

    /// <summary>Whether a constructor parameter list accepts the given number of positional arguments.</summary>
    /// <param name="parameters">The constructor parameters.</param>
    /// <param name="argumentCount">The number of arguments passed.</param>
    /// <returns>True when the count fits and every trailing parameter has a default; otherwise false.</returns>
    private static bool CallableWithArgumentCount(IReadOnlyList<ParameterSyntax> parameters, int argumentCount) =>
        argumentCount <= parameters.Count
        && parameters.Skip(argumentCount).All(parameter => parameter.Default is not null);

    /// <summary>Collects the names of settable members of the declared types: init or set properties, public fields, and record primary constructor parameters.</summary>
    /// <param name="declarations">The declared command type parts.</param>
    /// <returns>The settable member names.</returns>
    private static HashSet<string> SettableMemberNames(IReadOnlyList<DeclaredCommandType> declarations)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in declarations)
        {
            if (item.Declaration.ParameterList is { } primaryParameters)
            {
                foreach (var parameter in primaryParameters.Parameters)
                {
                    names.Add(parameter.Identifier.ValueText);
                }
            }

            foreach (var member in item.Declaration.Members)
            {
                if (member is PropertyDeclarationSyntax property
                    && !property.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword))
                    && property.AccessorList is { Accessors: var accessors }
                    && accessors.Any(accessor => accessor.IsKind(SyntaxKind.InitAccessorDeclaration) || accessor.IsKind(SyntaxKind.SetAccessorDeclaration)))
                {
                    names.Add(property.Identifier.ValueText);
                }
                else if (member is FieldDeclarationSyntax field
                    && field.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PublicKeyword))
                    && !field.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword)))
                {
                    foreach (var variable in field.Declaration.Variables)
                    {
                        names.Add(variable.Identifier.ValueText);
                    }
                }
            }
        }

        return names;
    }

    /// <summary>Collects the names of required properties and fields of the declared types.</summary>
    /// <param name="declarations">The declared command type parts.</param>
    /// <returns>The required member names.</returns>
    private static HashSet<string> RequiredMemberNames(IReadOnlyList<DeclaredCommandType> declarations)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var member in declarations.SelectMany(item => item.Declaration.Members))
        {
            if (member is PropertyDeclarationSyntax property
                && property.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.RequiredKeyword)))
            {
                names.Add(property.Identifier.ValueText);
            }
            else if (member is FieldDeclarationSyntax field
                && field.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.RequiredKeyword)))
            {
                foreach (var variable in field.Declaration.Variables)
                {
                    names.Add(variable.Identifier.ValueText);
                }
            }
        }

        return names;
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
                if (MentionsRecordId(error, candidateId))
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
    ///     does not mark a different process. Any hand-written declaration of the generated
    ///     orchestrator type suppresses generation, because the generated type is sealed.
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

    /// <summary>Whether one sync error text mentions one record identifier as a whole token, so a longer identifier sharing its prefix never matches it.</summary>
    /// <param name="error">The sync error text to search.</param>
    /// <param name="recordId">The record identifier to find.</param>
    /// <returns>True when the identifier stands in the text bounded by non-identifier characters.</returns>
    private static bool MentionsRecordId(string error, string recordId)
    {
        var index = 0;

        while (index <= error.Length - recordId.Length)
        {
            var found = error.IndexOf(recordId, index, StringComparison.Ordinal);

            if (found < 0)
            {
                return false;
            }

            var beforeOk = found == 0 || !IsRecordIdChar(error[found - 1]);
            var afterIndex = found + recordId.Length;
            var afterOk = afterIndex >= error.Length || !IsRecordIdChar(error[afterIndex]);

            if (beforeOk && afterOk)
            {
                return true;
            }

            index = found + 1;
        }

        return false;
    }

    /// <summary>Whether one character can continue a record identifier token.</summary>
    /// <param name="value">The character to judge.</param>
    /// <returns>True when the character is a letter, digit, slash, dot, dash, or underscore.</returns>
    private static bool IsRecordIdChar(char value) =>
        char.IsLetterOrDigit(value) || value is '/' or '.' or '-' or '_';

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
    ///     a different reaction or declares <paramref name="className"/> without overriding it).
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

    /// <summary>Whether a hand-written file declares the generated type name, so sealed generation is suppressed.</summary>
    /// <param name="handFile">The absolute path to the hand-written file.</param>
    /// <param name="className">The expected type name.</param>
    /// <param name="generatedMembers">Member names generated by sync.</param>
    /// <returns>True when the hand-written file replaces the generated file; false when generation should proceed.</returns>
    internal static bool HandWrittenTypeOverrides(string handFile, string className, IReadOnlyList<string> generatedMembers)
    {
        _ = generatedMembers;

        if (SyncPlan.IsDeletedPath(handFile) || !File.Exists(handFile))
        {
            return false;
        }

        try
        {
            var text = File.ReadAllText(handFile);
            var tree = CSharpSyntaxTree.ParseText(text);
            var root = tree.GetCompilationUnitRoot();

            return root.DescendantNodes()
                .OfType<TypeDeclarationSyntax>()
                .Where(candidate => candidate.Parent is not TypeDeclarationSyntax)
                .Any(candidate => string.Equals(candidate.Identifier.ValueText, className, StringComparison.Ordinal));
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

    /// <summary>Builds the guard predicate of one declared <c>skippedWhen</c> field predicate over one trigger event: a string predicate such as <c>event.status != "Active"</c>, <c>event.isSilent == true</c>, <c>event.code == ""</c>, or <c>event.note == null</c>, or a structured object with a <c>field</c> and one of <c>equals</c>, <c>notEquals</c>, <c>isNullOrEmpty</c>, or <c>isNull</c>.</summary>
    /// <param name="reaction">The reaction record declaring <c>skippedWhen</c>.</param>
    /// <param name="trigger">The resolved trigger event the predicate reads.</param>
    /// <param name="expression">The C# guard predicate on success.</param>
    /// <returns>True when the declared predicate resolves against the trigger fields; otherwise false.</returns>
    internal static bool TryBuildSkippedWhenExpression(Record reaction, ResolvedTrigger trigger, out string? expression)
    {
        expression = null;

        if (reaction.Raw.ValueKind != JsonValueKind.Object
            || !reaction.Raw.TryGetProperty(RecordFields.SkippedWhen, out var node))
        {
            return false;
        }

        return node.ValueKind switch
        {
            JsonValueKind.String => TryBuildStringSkippedWhen(node.GetString() ?? "", trigger, out expression),
            JsonValueKind.Object => TryBuildObjectSkippedWhen(node, trigger, out expression),
            _ => false,
        };
    }

    /// <summary>Builds the guard predicate of one string <c>skippedWhen</c> field predicate.</summary>
    /// <param name="text">The declared predicate text.</param>
    /// <param name="trigger">The resolved trigger event the predicate reads.</param>
    /// <param name="expression">The C# guard predicate on success.</param>
    /// <returns>True when the predicate parses as one field comparison against a trigger field; otherwise false.</returns>
    private static bool TryBuildStringSkippedWhen(string text, ResolvedTrigger trigger, out string? expression)
    {
        expression = null;
        var trimmed = text.Trim();

        if (trimmed.Length == 0)
        {
            return false;
        }

        var emptyMatch = Regex.Match(trimmed, @"^(?<neg>!\s*)?string\.IsNullOrEmpty\s*\(\s*(?:@?event\.)?(?<field>[A-Za-z_][A-Za-z0-9_]*)\s*\)$");

        if (emptyMatch.Success)
        {
            if (!TrySkippedField(trigger, emptyMatch.Groups["field"].Value, out var emptyField) || !IsTextLikeField(emptyField))
            {
                return false;
            }

            expression = emptyMatch.Groups["neg"].Success
                ? $"!string.IsNullOrEmpty(@event.{emptyField.PropertyName})"
                : $"string.IsNullOrEmpty(@event.{emptyField.PropertyName})";
            return true;
        }

        var compareMatch = Regex.Match(trimmed, @"^(?:@?event\.)?(?<field>[A-Za-z_][A-Za-z0-9_]*)\s*(?<op>==|!=|is\s+not|is)\s*(?<value>.+)$");

        if (!compareMatch.Success
            || !TrySkippedField(trigger, compareMatch.Groups["field"].Value, out var field))
        {
            return false;
        }

        var op = compareMatch.Groups["op"].Value;
        var negated = op.StartsWith('!') || op.Contains("not", StringComparison.Ordinal);
        var rhs = compareMatch.Groups["value"].Value.Trim();

        if (string.Equals(rhs, "null", StringComparison.Ordinal))
        {
            expression = negated ? $"@event.{field.PropertyName} is not null" : $"@event.{field.PropertyName} is null";
            return true;
        }

        if (!TryRenderPredicateLiteral(rhs, out var literal))
        {
            return false;
        }

        expression = $"@event.{field.PropertyName} {(negated ? "!=" : "==")} {literal}";
        return true;
    }

    /// <summary>Builds the guard predicate of one structured-object <c>skippedWhen</c> field predicate.</summary>
    /// <param name="node">The structured predicate object.</param>
    /// <param name="trigger">The resolved trigger event the predicate reads.</param>
    /// <param name="expression">The C# guard predicate on success.</param>
    /// <returns>True when the object names a trigger field and one comparison; otherwise false.</returns>
    private static bool TryBuildObjectSkippedWhen(JsonElement node, ResolvedTrigger trigger, out string? expression)
    {
        expression = null;
        var fieldName = SyncPlan.EntryText(node, RecordFields.Field);

        if (fieldName.Length == 0 || !TrySkippedField(trigger, fieldName, out var field))
        {
            return false;
        }

        if (node.TryGetProperty("isNullOrEmpty", out var emptyNode) && emptyNode.ValueKind == JsonValueKind.True)
        {
            if (!IsTextLikeField(field))
            {
                return false;
            }

            expression = $"string.IsNullOrEmpty(@event.{field.PropertyName})";
            return true;
        }

        if (node.TryGetProperty("isNull", out var nullNode))
        {
            expression = nullNode.ValueKind == JsonValueKind.False
                ? $"@event.{field.PropertyName} is not null"
                : $"@event.{field.PropertyName} is null";
            return true;
        }

        foreach (var key in new[] { "equals", "equalTo", "value", "is" })
        {
            if (node.TryGetProperty(key, out var equalsNode))
            {
                return TrySkippedComparisonExpression(field, equalsNode, negated: false, out expression);
            }
        }

        foreach (var key in new[] { "notEquals", "notEqualTo", "isNot" })
        {
            if (node.TryGetProperty(key, out var notEqualsNode))
            {
                return TrySkippedComparisonExpression(field, notEqualsNode, negated: true, out expression);
            }
        }

        return false;
    }

    /// <summary>Builds one field comparison guard from a structured literal value.</summary>
    /// <param name="field">The trigger field the comparison reads.</param>
    /// <param name="value">The literal JSON value compared against.</param>
    /// <param name="negated">Whether the comparison negates the equality.</param>
    /// <param name="expression">The C# guard predicate on success.</param>
    /// <returns>True when the literal renders; otherwise false.</returns>
    private static bool TrySkippedComparisonExpression(TriggerField field, JsonElement value, bool negated, out string? expression)
    {
        expression = null;

        if (value.ValueKind == JsonValueKind.Null)
        {
            expression = negated ? $"@event.{field.PropertyName} is not null" : $"@event.{field.PropertyName} is null";
            return true;
        }

        if (!TryRenderJsonPredicateLiteral(value, out var literal))
        {
            return false;
        }

        expression = $"@event.{field.PropertyName} {(negated ? "!=" : "==")} {literal}";
        return true;
    }

    /// <summary>Finds one trigger field by its YAML name or its PascalCase property name.</summary>
    /// <param name="trigger">The resolved trigger event.</param>
    /// <param name="name">The field name as written in the predicate.</param>
    /// <param name="field">The matched trigger field on success.</param>
    /// <returns>True when the trigger carries the field; otherwise false.</returns>
    private static bool TrySkippedField(ResolvedTrigger trigger, string name, out TriggerField field)
    {
        foreach (var candidate in trigger.Fields)
        {
            if (string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase)
                || string.Equals(candidate.PropertyName, name, StringComparison.OrdinalIgnoreCase))
            {
                field = candidate;
                return true;
            }
        }

        field = null!;
        return false;
    }

    /// <summary>Whether one trigger field carries text a null-or-empty predicate can read.</summary>
    /// <param name="field">The trigger field.</param>
    /// <returns>True for text-like fields; otherwise false.</returns>
    private static bool IsTextLikeField(TriggerField field) =>
        field.Type is "text" or "email" or "choice" or "";

    /// <summary>Renders one predicate literal written in a string predicate as a C# literal.</summary>
    /// <param name="text">The literal text as written.</param>
    /// <param name="literal">The C# literal on success.</param>
    /// <returns>True when the text is a quoted string, boolean, number, or bare word string; otherwise false.</returns>
    private static bool TryRenderPredicateLiteral(string text, out string literal)
    {
        literal = "";

        if (text.StartsWith('"'))
        {
            try
            {
                using var document = JsonDocument.Parse(text);

                if (document.RootElement.ValueKind == JsonValueKind.String)
                {
                    literal = $"\"{SyncNaming.EscapeLiteral(document.RootElement.GetString() ?? "")}\"";
                    return true;
                }
            }
            catch (JsonException)
            {
                return false;
            }

            return false;
        }

        if (string.Equals(text, "true", StringComparison.OrdinalIgnoreCase))
        {
            literal = "true";
            return true;
        }

        if (string.Equals(text, "false", StringComparison.OrdinalIgnoreCase))
        {
            literal = "false";
            return true;
        }

        if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var integer))
        {
            literal = integer.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        if (decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
        {
            literal = number.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        if (Regex.IsMatch(text, @"^[A-Za-z0-9][A-Za-z0-9 _\-]*$"))
        {
            literal = $"\"{SyncNaming.EscapeLiteral(text)}\"";
            return true;
        }

        return false;
    }

    /// <summary>Renders one structured predicate literal value as a C# literal.</summary>
    /// <param name="value">The literal JSON value.</param>
    /// <param name="literal">The C# literal on success.</param>
    /// <returns>True when the value is a string, boolean, or number; otherwise false.</returns>
    private static bool TryRenderJsonPredicateLiteral(JsonElement value, out string literal)
    {
        literal = "";

        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                literal = $"\"{SyncNaming.EscapeLiteral(value.GetString() ?? "")}\"";
                return true;
            case JsonValueKind.True:
                literal = "true";
                return true;
            case JsonValueKind.False:
                literal = "false";
                return true;
            case JsonValueKind.Number when decimal.TryParse(value.GetRawText(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number):
                literal = number.ToString(CultureInfo.InvariantCulture);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Maps one notification send candidate against one trigger event into its dispatch invocation.</summary>
    /// <param name="reactionId">The reaction identifier.</param>
    /// <param name="trigger">The resolved trigger event.</param>
    /// <param name="candidate">The notification send candidate.</param>
    /// <param name="dispatch">The mapped notification dispatch on success.</param>
    /// <param name="errors">The error list to append mapping failures to.</param>
    /// <returns>True when every required notification parameter mapped; otherwise false.</returns>
    private static bool TryMapNotificationDispatch(
        string reactionId,
        ResolvedTrigger trigger,
        NotificationSendCandidate candidate,
        out NotificationDispatchSpec? dispatch,
        List<string> errors)
    {
        dispatch = null;
        var spec = candidate.Spec!;
        var fieldLookup = trigger.Fields.ToDictionary(field => field.Name, StringComparer.OrdinalIgnoreCase);
        var args = new List<string>(spec.Parameters.Count);

        foreach (var parameter in spec.Parameters)
        {
            string? expr = null;
            TriggerField? sourceField = null;

            if (candidate.FromMap.TryGetValue(parameter.Name, out var mapped))
            {
                if (!TryResolveBindingValue(mapped, fieldLookup, trigger.Fields, out expr, out sourceField))
                {
                    errors.Add($"Reaction '{reactionId}' trigger '{trigger.EventId}' maps notification argument '{parameter.Name}' from '{mapped}', which '{trigger.EventId}' does not carry.");
                    return false;
                }
            }
            else if (fieldLookup.TryGetValue(parameter.Name, out var directField))
            {
                expr = $"@event.{directField.PropertyName}";
                sourceField = directField;
            }

            if (expr is null)
            {
                if (parameter.Required)
                {
                    errors.Add($"Reaction '{reactionId}' trigger '{trigger.EventId}' cannot map required notification parameter '{parameter.Name}' of '{candidate.SendsId}'. Declare a binding for it or carry '{parameter.Name}' on the event.");
                    return false;
                }

                args.Add("default");
                continue;
            }

            if (sourceField is not null)
            {
                expr = ConvertNotificationFieldExpression(expr, sourceField, parameter);
            }

            args.Add(expr);
        }

        dispatch = new NotificationDispatchSpec(
            candidate.DispatcherName,
            candidate.NotificationTypeName,
            args,
            AudienceExpressionOf(candidate, trigger),
            spec.Locale);
        return true;
    }

    /// <summary>Builds the audience expression of one notification dispatch from the trigger field identifying its audience actor.</summary>
    /// <param name="candidate">The notification send candidate.</param>
    /// <param name="trigger">The resolved trigger event.</param>
    /// <returns>The C# audience list expression, or an empty collection expression when no audience field resolves.</returns>
    private static string AudienceExpressionOf(NotificationSendCandidate candidate, ResolvedTrigger trigger)
    {
        var spec = candidate.Spec!;
        string? audienceId = null;

        if (candidate.NotificationRecord is not null)
        {
            audienceId = candidate.NotificationRecord.Ids(RecordFields.Audience)
                .FirstOrDefault(id => id.StartsWith("actor/", StringComparison.Ordinal));
        }

        var field = (audienceId is not null
                ? trigger.Fields.FirstOrDefault(candidateField => string.Equals(candidateField.Identifies, audienceId, StringComparison.OrdinalIgnoreCase))
                : null)
            ?? trigger.Fields.FirstOrDefault(candidateField => candidateField.Identifies is not null
                && candidateField.Identifies.StartsWith("actor/", StringComparison.OrdinalIgnoreCase))
            ?? trigger.Fields.FirstOrDefault(candidateField =>
                string.Equals(candidateField.Name, "audience", StringComparison.OrdinalIgnoreCase)
                || string.Equals(candidateField.Name, "recipient", StringComparison.OrdinalIgnoreCase));

        if (field is null || !field.Required)
        {
            return "[]";
        }

        if (string.Equals(spec.ActorTypeName, "string", StringComparison.Ordinal))
        {
            if (field.Type is "text" or "email" or "choice" or "")
            {
                return $"[@event.{field.PropertyName}]";
            }

            if (field.Type == "id")
            {
                return field.IsRawGuid
                    ? $"[@event.{field.PropertyName}.ToString()]"
                    : $"[@event.{field.PropertyName}.Value.ToString()]";
            }

            return "[]";
        }

        if (field.Type != "id")
        {
            return "[]";
        }

        var fieldType = field.IsRawGuid ? "Guid" : ScaffoldNaming.IdType(field.Identifies);

        if (string.Equals(fieldType, spec.ActorTypeName, StringComparison.Ordinal))
        {
            return $"[@event.{field.PropertyName}]";
        }

        return fieldType == "Guid"
            ? $"[{spec.ActorTypeName}.From(@event.{field.PropertyName})]"
            : "[]";
    }

    /// <summary>Converts a mapped trigger-field expression to the type a notification parameter carries when an identifier parameter reads a text or differently typed identifier field.</summary>
    /// <param name="accessor">The C# event field access expression.</param>
    /// <param name="sourceField">The trigger field the accessor reads.</param>
    /// <param name="parameter">The notification parameter the accessor feeds.</param>
    /// <returns>The converted C# expression, or <paramref name="accessor"/> unchanged when no conversion applies.</returns>
    private static string ConvertNotificationFieldExpression(
        string accessor,
        TriggerField sourceField,
        NotificationsRenderer.NotificationParameter parameter)
    {
        if (parameter.RecordType != "id")
        {
            return accessor;
        }

        var targetIdType = parameter.CSharpType;

        if (sourceField.Type is "text" or "email" or "choice" or "")
        {
            var parseArgument = sourceField.Required ? accessor : accessor + "!";
            var core = targetIdType == "Guid" ? $"Guid.Parse({parseArgument})" : $"{targetIdType}.From(Guid.Parse({parseArgument}))";

            return parameter.Required ? core : $"string.IsNullOrWhiteSpace({accessor}) ? null : {core}";
        }

        if (sourceField.Type == "id")
        {
            var sourceIdType = sourceField.IsRawGuid ? "Guid" : ScaffoldNaming.IdType(sourceField.Identifies);

            if (string.Equals(sourceIdType, targetIdType, StringComparison.Ordinal))
            {
                return accessor;
            }

            if (sourceIdType == "Guid" && targetIdType != "Guid")
            {
                if (sourceField.Required)
                {
                    return $"{targetIdType}.From({accessor})";
                }

                return parameter.Required
                    ? $"{targetIdType}.From({accessor}!.Value)"
                    : $"{accessor} is {{ }} value ? {targetIdType}.From(value) : null";
            }

            if (sourceIdType != "Guid" && targetIdType == "Guid")
            {
                if (sourceField.Required)
                {
                    return $"{accessor}.Value";
                }

                return parameter.Required
                    ? $"{accessor}!.Value.Value"
                    : $"{accessor}?.Value";
            }
        }

        return accessor;
    }

    /// <summary>Resolves one binding value to a C# expression: a trigger field path (with an optional <c>event.</c> prefix), the <c>tenant</c> context field, or a string, boolean, number, or null literal.</summary>
    /// <param name="rawValue">The binding text as written.</param>
    /// <param name="fieldLookup">Trigger field lookup keyed case-insensitively by field name.</param>
    /// <param name="fields">The trigger fields for tenant context lookup.</param>
    /// <param name="expression">The resolved C# expression on success.</param>
    /// <param name="sourceField">The root trigger field the expression reads, or null for literals.</param>
    /// <returns>True when the binding resolves; otherwise false.</returns>
    private static bool TryResolveBindingValue(
        string rawValue,
        Dictionary<string, TriggerField> fieldLookup,
        IReadOnlyList<TriggerField> fields,
        out string expression,
        out TriggerField? sourceField)
    {
        expression = "";
        sourceField = null;
        var trimmed = rawValue.Trim();

        if (trimmed.Length == 0)
        {
            return false;
        }

        if (string.Equals(trimmed, "tenant", StringComparison.OrdinalIgnoreCase))
        {
            if (FindTenantProperty(fields) is not { Length: > 0 } tenantProp)
            {
                return false;
            }

            expression = $"@event.{tenantProp}";
            sourceField = fields.First(field => field.PropertyName == tenantProp);
            return true;
        }

        if (TryRenderBindingLiteral(trimmed, out var literal))
        {
            expression = literal;
            return true;
        }

        if (!TryResolveFieldAccess("@event", trimmed, fieldLookup, out var accessor))
        {
            return false;
        }

        expression = accessor;
        var parts = trimmed.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var rootIndex = parts.Length > 1 && parts[0] is "event" or "@event" ? 1 : 0;

        if (rootIndex < parts.Length && fieldLookup.TryGetValue(parts[rootIndex], out var rootField))
        {
            sourceField = rootField;
        }

        return true;
    }

    /// <summary>Renders one binding text as a C# literal when it is a quoted string, boolean, number, or null.</summary>
    /// <param name="text">The binding text as written.</param>
    /// <param name="literal">The C# literal on success.</param>
    /// <returns>True when the text is a literal; otherwise false.</returns>
    private static bool TryRenderBindingLiteral(string text, out string literal)
    {
        literal = "";

        if (text.StartsWith('"'))
        {
            try
            {
                using var document = JsonDocument.Parse(text);

                if (document.RootElement.ValueKind == JsonValueKind.String)
                {
                    literal = $"\"{SyncNaming.EscapeLiteral(document.RootElement.GetString() ?? "")}\"";
                    return true;
                }
            }
            catch (JsonException)
            {
                return false;
            }

            return false;
        }

        if (string.Equals(text, "true", StringComparison.OrdinalIgnoreCase))
        {
            literal = "true";
            return true;
        }

        if (string.Equals(text, "false", StringComparison.OrdinalIgnoreCase))
        {
            literal = "false";
            return true;
        }

        if (string.Equals(text, "null", StringComparison.Ordinal))
        {
            literal = "null";
            return true;
        }

        if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var integer))
        {
            literal = integer.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        if (decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
        {
            literal = number.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        return false;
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

                var entryFrom = ReadBindingMapOf(entry);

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

                var trimmedSource = sourcePath.Trim();

                if (TryRenderBindingLiteral(trimmedSource, out _)
                    || string.Equals(trimmedSource, "tenant", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var sourceParts = trimmedSource.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var rootIndex = sourceParts.Length > 1 && sourceParts[0] is "event" or "@event" ? 1 : 0;
                var rootField = rootIndex < sourceParts.Length ? sourceParts[rootIndex] : "";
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
            TriggerField? sourceField = null;

            if (fromMap.TryGetValue(input.Name, out var mappedPath))
            {
                if (TryResolveBindingValue(mappedPath, fieldLookup, trigger.Fields, out var mappedExpr, out var mappedField))
                {
                    matchedExpr = mappedExpr;
                    sourceField = mappedField;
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
                sourceField = directField;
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

            if (matchedExpr is not null && sourceField is not null)
            {
                matchedExpr = ConvertEventFieldExpression(matchedExpr, sourceField, input);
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
            SystemIdentityExpression: null);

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

        var trimmed = raw.Trim();

        if (TryParseWeekDuration(trimmed, out var weekDuration))
        {
            duration = weekDuration;
            return duration > TimeSpan.Zero;
        }

        try
        {
            duration = XmlConvert.ToTimeSpan(trimmed);
            return duration > TimeSpan.Zero;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>Parses a pure ISO 8601 week duration such as <c>P1W</c> or <c>P2W</c> into days, one week being seven days.</summary>
    /// <param name="raw">The trimmed ISO 8601 duration string.</param>
    /// <param name="duration">The parsed duration on success.</param>
    /// <returns>True when the value is a positive number of weeks; otherwise false.</returns>
    private static bool TryParseWeekDuration(string raw, out TimeSpan duration)
    {
        duration = TimeSpan.Zero;

        if (raw.Length < 3
            || (raw[0] != 'P' && raw[0] != 'p')
            || (raw[^1] != 'W' && raw[^1] != 'w')
            || !long.TryParse(raw[1..^1], NumberStyles.None, CultureInfo.InvariantCulture, out var weeks)
            || weeks <= 0
            || weeks > (long)(TimeSpan.MaxValue.TotalDays / 7))
        {
            return false;
        }

        duration = TimeSpan.FromDays(weeks * 7);
        return true;
    }

    /// <summary>Reads the trigger field list from YAML object nodes.</summary>
    /// <param name="nodes">The JSON field object nodes.</param>
    /// <param name="isContractEvent">Whether the trigger is a module or integration contract event whose unreferenced cross-module identifiers downgrade to raw <see cref="Guid" />.</param>
    /// <param name="model">Optional built project model.</param>
    /// <param name="contractTarget">Optional contract-events sync target.</param>
    /// <param name="eventModule">Optional owning module of the contract event.</param>
    /// <returns>The parsed trigger fields.</returns>
    private static List<TriggerField> ReadTriggerObjectFields(
        IEnumerable<JsonElement> nodes,
        bool isContractEvent = false,
        ProjectModel? model = null,
        SyncTarget? contractTarget = null,
        string? eventModule = null)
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
            var opaque = string.Equals(SyncPlan.EntryText(node, "held"), "opaque", StringComparison.Ordinal);
            var isRawGuid = type == "id" && (opaque
                || string.Equals(ScaffoldNaming.IdType(identifies.Length > 0 ? identifies : null), "Guid", StringComparison.Ordinal)
                || (isContractEvent
                    && model is not null
                    && contractTarget is not null
                    && eventModule is { Length: > 0 }
                    && SyncPlan.IsCrossModuleContractIdDowngraded(model, contractTarget, eventModule, identifies)));

            fields.Add(new TriggerField(
                name,
                ScaffoldNaming.PropertyName(name),
                type.Length > 0 ? type : "text",
                identifies.Length > 0 ? identifies : null,
                required,
                isRawGuid));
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

        if (parts.Length > 1
            && parts[0] is "event" or "@event"
            && !fieldLookup.ContainsKey(parts[0])
            && fieldLookup.ContainsKey(parts[1]))
        {
            parts = parts[1..];
        }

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

    /// <summary>Converts a mapped trigger-field expression to the type a command input carries when a text event field feeds an id input: <c>Guid.Parse</c> for a plain <c>Guid</c> input and <c>{IdType}.From(Guid.Parse(...))</c> for a typed identifier input, guarded by a null-or-whitespace check yielding null when the input is optional.</summary>
    /// <param name="accessor">The C# event field access expression.</param>
    /// <param name="sourceField">The trigger field the accessor reads.</param>
    /// <param name="input">The command input the accessor feeds.</param>
    /// <returns>The converted C# expression, or <paramref name="accessor"/> unchanged when no conversion applies.</returns>
    private static string ConvertEventFieldExpression(string accessor, TriggerField sourceField, ScaffoldPlan.ScaffoldInput input)
    {
        if (input.Type != "id")
        {
            return accessor;
        }

        var targetIdType = input.HeldOpaque ? "Guid" : ScaffoldNaming.IdType(input.Identifies);

        if (sourceField.Type is "text" or "email" or "choice" or "")
        {
            var parseArgument = sourceField.Required ? accessor : accessor + "!";
            var core = targetIdType == "Guid" ? $"Guid.Parse({parseArgument})" : $"{targetIdType}.From(Guid.Parse({parseArgument}))";

            return input.Required ? core : $"string.IsNullOrWhiteSpace({accessor}) ? null : {core}";
        }

        if (sourceField.Type == "id")
        {
            var sourceIdType = sourceField.IsRawGuid ? "Guid" : ScaffoldNaming.IdType(sourceField.Identifies);

            if (string.Equals(sourceIdType, targetIdType, StringComparison.Ordinal))
            {
                return accessor;
            }

            if (sourceIdType == "Guid" && targetIdType != "Guid")
            {
                if (sourceField.Required)
                {
                    return $"{targetIdType}.From({accessor})";
                }

                return input.Required
                    ? $"{targetIdType}.From({accessor}!.Value)"
                    : $"{accessor} is {{ }} value ? {targetIdType}.From(value) : null";
            }

            if (sourceIdType != "Guid" && targetIdType == "Guid")
            {
                if (sourceField.Required)
                {
                    return $"{accessor}.Value";
                }

                return input.Required
                    ? $"{accessor}!.Value.Value"
                    : $"{accessor}?.Value";
            }
        }

        return accessor;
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
