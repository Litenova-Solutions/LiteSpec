using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>
///     Proves sealed reaction dispatch renders <c>skippedWhen</c> field predicates as early
///     returns, renders <c>sends</c> notification effects as typed dispatcher calls with
///     arguments and bindings mapped from the trigger event (including literal bindings), and
///     refuses prose skip conditions instead of dropping them; and proves process dispatch
///     renders <c>compensatedBy</c> compensation wiring, binds integration event triggers to
///     their contract event type, captures <c>fromOutcome</c> fields into process state, and
///     emits a slash-free <c>SagaDefinitionId</c> behind a public parameterless constructor.
/// </summary>
/// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
public sealed class ReactionsAndProcessesWideningsTests
{
    /// <summary>A reaction declaring a string <c>skippedWhen</c> field predicate generates a guarded handler instead of shape-refusing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReactionSkippedWhenStringPredicateGeneratesGuardedHandler()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var reaction = TestModel.Record(
            "reaction",
            "reaction/lending.extend-on-borrow",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "extend-on-borrow", "extend-on-borrow.yaml"),
            """
            {
              "title": "Extend On Borrow",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "skippedWhen": "event.status != \"Active\"",
              "effects": [{"runs": "use-case/lending.extend-loan", "from": {"days": "extensionDays"}}]
            }
            """);

        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            DomainBorrowedEvent(temp.Path),
            ExtendLoanCommand(temp.Path),
            reaction));

        Assert.Empty(plan.Errors);
        var handler = Assert.Single(plan.Files);
        Assert.Contains("if (@event.Status != \"Active\")", handler.Content);
        Assert.Contains("            return;", handler.Content);
        Assert.Contains("new ExtendLoanCommand(", handler.Content);
    }

    /// <summary>A reaction declaring a structured <c>skippedWhen</c> object generates a guarded handler over the named field.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReactionSkippedWhenStructuredObjectGeneratesGuardedHandler()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var reaction = TestModel.Record(
            "reaction",
            "reaction/lending.extend-on-borrow",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "extend-on-borrow", "extend-on-borrow.yaml"),
            """
            {
              "title": "Extend On Borrow",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "skippedWhen": {"field": "isSilent", "equals": true},
              "effects": [{"runs": "use-case/lending.extend-loan", "from": {"days": "extensionDays"}}]
            }
            """);

        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            DomainBorrowedEvent(temp.Path),
            ExtendLoanCommand(temp.Path),
            reaction));

        Assert.Empty(plan.Errors);
        var handler = Assert.Single(plan.Files);
        Assert.Contains("if (@event.IsSilent == true)", handler.Content);
    }

    /// <summary>A reaction declaring a prose <c>skippedWhen</c> condition still shape-refuses instead of emitting an unguarded handler.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReactionSkippedWhenProseShapeRefuses()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var reaction = TestModel.Record(
            "reaction",
            "reaction/lending.extend-on-borrow",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "extend-on-borrow", "extend-on-borrow.yaml"),
            """
            {
              "title": "Extend On Borrow",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "skippedWhen": "when the loan is already back",
              "effects": [{"runs": "use-case/lending.extend-loan", "from": {"days": "extensionDays"}}]
            }
            """);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            DomainBorrowedEvent(temp.Path),
            ExtendLoanCommand(temp.Path),
            reaction);
        var plan = BuildPlan(model);

        Assert.Empty(plan.Errors);
        Assert.Empty(plan.Files);

        var report = SyncAudit.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "reaction-dispatch", FilterModule: "lending"));
        Assert.Contains(report.Entries, entry => entry.RecordId == "reaction/lending.extend-on-borrow" && entry.Status == "shape-refused" && entry.Trigger == "shape-gate");
    }

    /// <summary>A reaction sending a notification whose dispatcher exists generates a handler injecting the dispatcher and sending the typed notification with bound arguments.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReactionSendsNotificationGeneratesDispatcherCallWithBindings()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var notificationFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Notifications", "DueReminder");
        Directory.CreateDirectory(notificationFolder);
        File.WriteAllText(
            Path.Combine(notificationFolder, "DueReminderNotificationDispatcher.cs"),
            "namespace Library.Lending.Application.Notifications.DueReminder;\n\ninternal sealed partial class DueReminderNotificationDispatcher\n{\n    internal System.Threading.Tasks.Task SendAsync(DueReminderNotification notification, System.Threading.CancellationToken cancellationToken = default) => System.Threading.Tasks.Task.CompletedTask;\n}\n");

        var reaction = TestModel.Record(
            "reaction",
            "reaction/lending.notify-borrow",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "notify-borrow", "notify-borrow.yaml"),
            """
            {
              "title": "Notify Borrow",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "effects": [{"sends": "notification/lending.due-reminder", "bindings": {"loanId": "event.loanId"}}]
            }
            """);

        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            DomainBorrowedEvent(temp.Path),
            DueReminderNotification(temp.Path),
            MailSystem(temp.Path),
            reaction));

        Assert.Empty(plan.Errors);
        var handler = Assert.Single(plan.Files);
        Assert.Contains("private readonly DueReminderNotificationDispatcher _dueReminderNotificationDispatcher;", handler.Content);
        Assert.Contains("SendAsync(", handler.Content);
        Assert.Contains("new DueReminderNotification(@event.LoanId, [], \"en\")", handler.Content);
    }

    /// <summary>A reaction binding command inputs from <c>event.</c>-prefixed paths and quoted or numeric literals generates those argument expressions.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReactionBindingsResolveEventPathsAndLiterals()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var command = TestModel.Record(
            "use-case",
            "use-case/lending.extend-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
            """
            {
              "title": "Extend Loan",
              "kind": "command",
              "access": {"grant": "permission/borrow-copy", "tenant": "own"},
              "inputs": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."},
                {"name": "days", "type": "integer", "required": true, "origin": "caller", "meaning": "Days."},
                {"name": "note", "type": "text", "required": false, "origin": "caller", "meaning": "Note."},
                {"name": "priority", "type": "integer", "required": false, "origin": "caller", "meaning": "Priority."}
              ]
            }
            """);

        var reaction = TestModel.Record(
            "reaction",
            "reaction/lending.extend-on-borrow",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "extend-on-borrow", "extend-on-borrow.yaml"),
            """
            {
              "title": "Extend On Borrow",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "effects": [{"runs": "use-case/lending.extend-loan", "from": {"days": "event.extensionDays", "note": "\"rush\"", "priority": "3"}}]
            }
            """);

        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            DomainBorrowedEvent(temp.Path),
            command,
            reaction));

        Assert.Empty(plan.Errors);
        var handler = Assert.Single(plan.Files);
        Assert.Contains("new ExtendLoanCommand(@event.LoanId, @event.ExtensionDays, \"rush\", 3)", handler.Content);
    }

    /// <summary>Rendering a handler spec carrying a skip predicate and a notification dispatch emits the guard, the dispatcher injection, and the send call.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RenderedHandlerEmitsSkipGuardAndNotificationDispatch()
    {
        var command = new ReactionDispatchRenderer.ResolvedCommand(
            "use-case/lending.extend-loan",
            "lending",
            "ExtendLoanCommand",
            "Library.Lending.Contracts.Loans.ExtendLoan.Inputs",
            "positional",
            [],
            false,
            null,
            false);
        var spec = new ReactionDispatchRenderer.ReactionHandlerSpec(
            "reaction/lending.extend-on-event",
            "Extend on event.",
            "lending",
            "ExtendOnEventHandler",
            "Library.Lending.Application.Reactions.OnLoanBorrowed",
            "Library",
            new ReactionDispatchRenderer.ResolvedTrigger(
                "domain-event/loan.loan-borrowed",
                "LoanBorrowed",
                "Library.Lending.Domain.Loans.Events",
                "OnLoanBorrowed",
                []),
            [new ReactionDispatchRenderer.MappedEffectPair(new ReactionDispatchRenderer.MappedDispatch(command, [], null, null), null)],
            false,
            true,
            SkippedWhenExpression: "@event.Status != \"Active\"",
            NotificationDispatches:
            [
                new ReactionDispatchRenderer.NotificationDispatchSpec(
                    "DueReminderNotificationDispatcher",
                    "DueReminderNotification",
                    ["@event.LoanId"],
                    "[]",
                    "en"),
            ]);

        var text = ReactionDispatchRenderer.RenderReactionDotnet(spec);

        Assert.Contains("if (@event.Status != \"Active\")", text);
        Assert.Contains("private readonly DueReminderNotificationDispatcher _dueReminderNotificationDispatcher;", text);
        Assert.Contains("new DueReminderNotification(@event.LoanId, [], \"en\")", text);
    }

    /// <summary>A process triggered by an integration event with a compensated step and a <c>fromOutcome</c> mapping generates a saga bound to the contract event type, capturing the outcome field into state and wiring compensation.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ProcessWithIntegrationTriggerCompensationAndFromOutcomeGeneratesSaga()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            CopyAggregateRecord(temp.Path),
            DomainBorrowedEvent(temp.Path),
            IntegrationBorrowedEvent(temp.Path),
            PlaceHoldCommand(temp.Path),
            ReleaseHoldCommand(temp.Path),
            ExtendLoanCommand(temp.Path),
            CompleteFollowUpCommand(temp.Path),
            LoanFollowUpProcess(temp.Path)));

        Assert.Empty(plan.Errors);
        var orchestrator = Assert.Single(
            plan.Files,
            file => file.AbsolutePath.EndsWith("LoanFollowUpProcessOrchestrator.generated.cs", StringComparison.Ordinal));
        var state = Assert.Single(
            plan.Files,
            file => file.AbsolutePath.EndsWith("LoanFollowUpProcessState.generated.cs", StringComparison.Ordinal));

        Assert.Contains("LoanBorrowedIntegrationEvent", orchestrator.Content);
        Assert.Contains("SagaDefinitionId => \"process.lending.loan-follow-up\"", orchestrator.Content);
        Assert.DoesNotContain("\"process/lending.loan-follow-up\"", orchestrator.Content);
        Assert.Contains("public LoanFollowUpProcessOrchestrator()", orchestrator.Content);
        Assert.Contains("CompensateWithAsync", orchestrator.Content);
        Assert.Contains("CompensatePlaceHoldAsync", orchestrator.Content);
        Assert.Contains("new ReleaseHoldCommand(state.CopyId)", orchestrator.Content);
        Assert.Contains("new ExtendLoanCommand(state.LoanId, state.ExtensionDays)", orchestrator.Content);
        Assert.Contains("ExtensionDays", state.Content);
    }

    /// <summary>Rendering an orchestrator spec with a compensated step emits a slash-free definition id, a public parameterless constructor, and the compensation wiring.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RenderedOrchestratorEmitsSlashFreeIdPublicConstructorAndCompensation()
    {
        var placeHold = new ReactionDispatchRenderer.ResolvedCommand(
            "use-case/lending.place-hold",
            "lending",
            "PlaceHoldCommand",
            "Library.Lending.Application.UseCases.Holds.PlaceHold.Inputs",
            "positional",
            [],
            false,
            null,
            false);
        var releaseHold = new ReactionDispatchRenderer.ResolvedCommand(
            "use-case/lending.release-hold",
            "lending",
            "ReleaseHoldCommand",
            "Library.Lending.Application.UseCases.Holds.PlaceHold.Inputs",
            "positional",
            [],
            false,
            null,
            false);
        var completes = new ReactionDispatchRenderer.ResolvedCommand(
            "use-case/lending.complete-follow-up",
            "lending",
            "CompleteFollowUpCommand",
            "Library.Lending.Application.UseCases.Loans.CompleteFollowUp.Inputs",
            "positional",
            [],
            false,
            null,
            false);
        var spec = new ProcessDispatchRenderer.ProcessSpec(
            "process/lending.loan-follow-up",
            "Loan follow up.",
            "lending",
            "LoanFollowUp",
            "Library.Lending.Application.Processes.LoanFollowUp",
            "Library",
            new ReactionDispatchRenderer.ResolvedTrigger(
                "domain-event/loan.loan-borrowed",
                "LoanBorrowed",
                "Library.Lending.Domain.Loans.Events",
                "OnLoanBorrowed",
                []),
            "LoanId",
            false,
            null,
            false,
            null,
            [
                new ProcessDispatchRenderer.ProcessStateField("loanId", "LoanId", "The loan identifier.", "string", null, "LoanId", true),
                new ProcessDispatchRenderer.ProcessStateField("copyId", "CopyId", "The copy identifier.", "string", null, "CopyId", true),
            ],
            ["System"],
            [
                new ProcessDispatchRenderer.ProcessStepSpec(
                    "place-hold",
                    "ExecutePlaceHoldAsync",
                    new ReactionDispatchRenderer.MappedDispatch(placeHold, ["state.CopyId"], null, null),
                    [],
                    new ReactionDispatchRenderer.MappedDispatch(releaseHold, ["state.CopyId"], null, null)),
            ],
            new ReactionDispatchRenderer.MappedDispatch(completes, ["state.LoanId"], null, null));

        var text = ProcessDispatchRenderer.RenderOrchestratorDotnet(spec);

        Assert.Contains("SagaDefinitionId => \"process.lending.loan-follow-up\"", text);
        Assert.DoesNotContain("\"process/lending.loan-follow-up\"", text);
        Assert.Contains("public LoanFollowUpProcessOrchestrator()", text);
        Assert.Contains("public async Task CompensateWithAsync(", text);
        Assert.Contains("case \"place-hold\":", text);
        Assert.Contains("new ReleaseHoldCommand(state.CopyId)", text);
    }

    /// <summary>Builds the sync plan of one model filtered to reaction-dispatch.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The rendered sync plan.</returns>
    private static SyncPlan.Plan BuildPlan(LiteSpec.Cli.Model.ProjectModel model) =>
        SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "reaction-dispatch"));

    /// <summary>Enables the reaction-dispatch sync target in the fixture project.</summary>
    /// <param name="root">The fixture root folder.</param>
    private static void EnableReactionDispatchSync(string root)
    {
        var fixtureEvents = Path.Combine(root, "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Loans", "Events");

        if (Directory.Exists(fixtureEvents))
        {
            Directory.Delete(fixtureEvents, recursive: true);
        }

        var text =
            "sync:\n"
            + "- kind: reaction-dispatch\n"
            + "  stack: dotnet\n"
            + "  path: apps/api/src/Modules/Library.{Module}\n"
            + "  namespace: Library.{Module}\n";

        SyncCommandTests.AppendGenerate(root, text);
    }

    /// <summary>The lending loan aggregate record of the fixture.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The loan aggregate record.</returns>
    private static Record LoanAggregateRecord(string root) =>
        TestModel.Record(
            "aggregate",
            "aggregate/lending.loan",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loans.yaml"),
            """{"title": "Loans", "states": ["active", "returned"]}""");

    /// <summary>The lending copy aggregate record of the fixture.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The copy aggregate record.</returns>
    private static Record CopyAggregateRecord(string root) =>
        TestModel.Record(
            "aggregate",
            "aggregate/lending.copy",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "copies", "copies.yaml"),
            """{"title": "Copies", "states": ["available", "held"]}""");

    /// <summary>The loan borrowed domain event record carrying a status, a silence flag, and an extension count.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The domain event record.</returns>
    private static Record DomainBorrowedEvent(string root) =>
        TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed",
              "fields": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true},
                {"name": "copyId", "type": "id", "identifies": "aggregate/lending.copy", "required": true},
                {"name": "tenantId", "type": "id", "identifies": "aggregate/tenancy.tenant", "required": true},
                {"name": "extensionDays", "type": "integer", "required": true},
                {"name": "status", "type": "text", "required": true},
                {"name": "isSilent", "type": "boolean", "required": true}
              ]
            }
            """);

    /// <summary>The loan borrowed integration event record translating the loan borrowed domain event.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The integration event record.</returns>
    private static Record IntegrationBorrowedEvent(string root) =>
        TestModel.Record(
            "integration-event",
            "integration-event/lending.loan-borrowed",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "integration-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed Integration Event",
              "visibility": "integration",
              "direction": "send",
              "translates": "domain-event/loan.loan-borrowed",
              "fields": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true},
                {"name": "copyId", "type": "id", "identifies": "aggregate/lending.copy", "required": true},
                {"name": "tenantId", "type": "id", "identifies": "aggregate/tenancy.tenant", "required": true},
                {"name": "extensionDays", "type": "integer", "required": true}
              ]
            }
            """);

    /// <summary>The extend loan command use case record.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The command use case record.</returns>
    private static Record ExtendLoanCommand(string root) =>
        TestModel.Record(
            "use-case",
            "use-case/lending.extend-loan",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
            """
            {
              "title": "Extend Loan",
              "kind": "command",
              "access": {"grant": "permission/borrow-copy", "tenant": "own"},
              "inputs": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."},
                {"name": "days", "type": "integer", "required": true, "origin": "caller", "meaning": "Days."}
              ]
            }
            """);

    /// <summary>The place hold command use case record.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The command use case record.</returns>
    private static Record PlaceHoldCommand(string root) => CopyCommand(root, "place-hold", "Place Hold");

    /// <summary>The release hold command use case record compensating the place hold step.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The command use case record.</returns>
    private static Record ReleaseHoldCommand(string root) => CopyCommand(root, "release-hold", "Release Hold");

    /// <summary>One lending command use case record whose only input is the copy identifier.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="name">The command name segment.</param>
    /// <param name="title">The command title.</param>
    /// <returns>The command use case record.</returns>
    private static Record CopyCommand(string root, string name, string title) =>
        TestModel.Record(
            "use-case",
            $"use-case/lending.{name}",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "holds", "use-cases", name, $"{name}.yaml"),
            $$"""
            {
              "title": "{{title}}",
              "kind": "command",
              "inputs": [
                {"name": "copyId", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller", "meaning": "Copy."}
              ]
            }
            """);

    /// <summary>The complete follow up command use case record completing the process.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The command use case record.</returns>
    private static Record CompleteFollowUpCommand(string root) =>
        TestModel.Record(
            "use-case",
            "use-case/lending.complete-follow-up",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "complete-follow-up", "complete-follow-up.yaml"),
            """
            {
              "title": "Complete Follow Up",
              "kind": "command",
              "inputs": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."}
              ]
            }
            """);

    /// <summary>The loan follow up process record triggered by the integration event, compensating its first step and mapping its second step from the first step outcome.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The process record.</returns>
    private static Record LoanFollowUpProcess(string root) =>
        TestModel.Record(
            "process",
            "process/lending.loan-follow-up",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "processes", "loan-follow-up", "loan-follow-up.yaml"),
            """
            {
              "title": "Loan Follow Up",
              "triggeredBy": "integration-event/lending.loan-borrowed",
              "correlationKey": "loanId",
              "participants": ["module/lending"],
              "steps": [
                {"id": "place-hold", "runs": "use-case/lending.place-hold", "compensatedBy": "use-case/lending.release-hold"},
                {"id": "extend-loan", "runs": "use-case/lending.extend-loan", "after": ["place-hold"], "fromOutcome": {"days": "place-hold.extensionDays"}}
              ],
              "completesWith": {"runs": "use-case/lending.complete-follow-up"}
            }
            """);

    /// <summary>The due reminder notification record carrying the loan identifier.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The notification record.</returns>
    private static Record DueReminderNotification(string root) =>
        TestModel.Record(
            "notification",
            "notification/lending.due-reminder",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "notifications", "due-reminder", "due-reminder.yaml"),
            """
            {
              "title": "Due Reminder",
              "summary": "The reader hears that a loan is due soon.",
              "template": "due-reminder-reader",
              "audience": ["actor/reader"],
              "channels": ["email"],
              "via": "external-system/mail",
              "consentRule": "rule/lending.reader-consent",
              "frequency": "once",
              "deduplicationKey": "due-{loanId}",
              "parameters": ["loanId"],
              "typedParameters": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true}],
              "locale": "en"
            }
            """);

    /// <summary>The mail external system record the notification sends via.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The external system record.</returns>
    private static Record MailSystem(string root) =>
        TestModel.Record(
            "external-system",
            "external-system/mail",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "external-systems", "mail", "mail.yaml"),
            """{"summary": "Sends the mail.", "vendor": "Fixture mail", "represents": "actor/reader"}""");
}
