using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>
///     Proves generated reaction handlers subscribe strictly to the contract event type of the
///     publishing event visibility, that a publisher declaring a visibility its type does not
///     carry refuses instead of emitting the wrong subscription, and that a module event with
///     no subscriber is never staged for the outbox.
/// </summary>
/// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
public sealed class ReactionDispatchVisibilityTests
{
    /// <summary>An integration publisher yields a handler subscribed to its integration contract event and never to a module contract event.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationPublisherYieldsIntegrationEventHandler()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            DomainBorrowedEvent(temp.Path),
            IntegrationBorrowedEvent(temp.Path),
            ExtendLoanCommand(temp.Path),
            Reaction(
                temp.Path,
                "reaction/lending.extend-on-integration-event",
                "integration-event/lending.loan-borrowed",
                "Extend On Integration Event"));

        var plan = BuildPlan(model);

        Assert.Empty(plan.Errors);
        var generated = Assert.Single(plan.Files);
        Assert.Contains("IEventHandler<LoanBorrowedIntegrationEvent>", generated.Content);
        Assert.DoesNotContain("ModuleEvent", generated.Content);
    }

    /// <summary>A module publisher yields a handler subscribed to its module contract event and never to an integration contract event.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ModulePublisherYieldsModuleEventHandler()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            DomainBorrowedEvent(temp.Path),
            ModuleBorrowedEvent(temp.Path, "module"),
            ExtendLoanCommand(temp.Path),
            Reaction(
                temp.Path,
                "reaction/lending.extend-on-module-event",
                "module-event/lending.loan-borrowed",
                "Extend On Module Event"));

        var plan = BuildPlan(model);

        Assert.Empty(plan.Errors);
        var generated = Assert.Single(plan.Files);
        Assert.Contains("IEventHandler<LoanBorrowedModuleEvent>", generated.Content);
        Assert.DoesNotContain("IntegrationEvent", generated.Content);
    }

    /// <summary>A module event declaring integration visibility refuses sync loudly instead of emitting a module event handler.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ModuleEventDeclaringIntegrationVisibilityRefusesHandler()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            DomainBorrowedEvent(temp.Path),
            ModuleBorrowedEvent(temp.Path, "integration"),
            ExtendLoanCommand(temp.Path),
            Reaction(
                temp.Path,
                "reaction/lending.extend-on-module-event",
                "module-event/lending.loan-borrowed",
                "Extend On Module Event"));

        var plan = BuildPlan(model);

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("declares visibility 'integration'", StringComparison.Ordinal)
            && error.Contains("carry visibility 'module'", StringComparison.Ordinal));
    }

    /// <summary>An integration event declaring module visibility refuses sync loudly instead of emitting a module event handler.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationEventDeclaringModuleVisibilityRefusesHandler()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            DomainBorrowedEvent(temp.Path),
            IntegrationBorrowedEvent(temp.Path, "module"),
            ExtendLoanCommand(temp.Path),
            Reaction(
                temp.Path,
                "reaction/lending.extend-on-integration-event",
                "integration-event/lending.loan-borrowed",
                "Extend On Integration Event"));

        var plan = BuildPlan(model);

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("declares visibility 'module'", StringComparison.Ordinal)
            && error.Contains("carry visibility 'integration'", StringComparison.Ordinal));
    }

    /// <summary>An event declaring a visibility no event type carries refuses sync loudly.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EventWithUnknownVisibilityRefusesHandler()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            DomainBorrowedEvent(temp.Path),
            ModuleBorrowedEvent(temp.Path, "public"),
            ExtendLoanCommand(temp.Path),
            Reaction(
                temp.Path,
                "reaction/lending.extend-on-module-event",
                "module-event/lending.loan-borrowed",
                "Extend On Module Event"));

        var plan = BuildPlan(model);

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("declares visibility 'public'", StringComparison.Ordinal));
    }

    /// <summary>Trigger resolution records the effective visibility and publisher record type of a module trigger.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ResolvedModuleTriggerCarriesModuleVisibility()
    {
        using var temp = TestCli.Temp("sync");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            DomainBorrowedEvent(temp.Path),
            ModuleBorrowedEvent(temp.Path, "module"));

        var resolved = ResolveTrigger(model, "module-event/lending.loan-borrowed");

        Assert.Equal("module", resolved.Visibility);
        Assert.Equal("module-event", resolved.EventRecordType);
        Assert.EndsWith("ModuleEvent", resolved.EventType, StringComparison.Ordinal);
    }

    /// <summary>Trigger resolution records the effective visibility and publisher record type of an integration trigger.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ResolvedIntegrationTriggerCarriesIntegrationVisibility()
    {
        using var temp = TestCli.Temp("sync");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            DomainBorrowedEvent(temp.Path),
            IntegrationBorrowedEvent(temp.Path));

        var resolved = ResolveTrigger(model, "integration-event/lending.loan-borrowed");

        Assert.Equal("integration", resolved.Visibility);
        Assert.Equal("integration-event", resolved.EventRecordType);
        Assert.Equal("LoanBorrowedIntegrationEvent", resolved.EventType);
    }

    /// <summary>Trigger resolution refuses a publisher whose declared visibility contradicts its record type.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ResolvedTriggerRefusesVisibilityMismatch()
    {
        using var temp = TestCli.Temp("sync");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            DomainBorrowedEvent(temp.Path),
            ModuleBorrowedEvent(temp.Path, "integration"));

        var ok = ReactionDispatchRenderer.TryResolveTrigger(
            model,
            ReactionTarget(),
            "reaction/lending.extend-on-module-event",
            "module-event/lending.loan-borrowed",
            allowIntegration: true,
            out var resolved,
            out var error);

        Assert.False(ok);
        Assert.Null(resolved);
        Assert.Contains("declares visibility 'integration'", error!);
        Assert.Contains("carry visibility 'module'", error!);
    }

    /// <summary>Rendering a handler whose trigger carries integration visibility subscribes to the integration contract type only.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RenderedIntegrationHandlerSubscribesOnlyToIntegrationEvent()
    {
        var spec = HandlerSpec(new ReactionDispatchRenderer.ResolvedTrigger(
            "integration-event/lending.loan-borrowed",
            "LoanBorrowedIntegrationEvent",
            "Library.Lending.Contracts.Loans.Events",
            "OnLendingLoanBorrowed",
            [],
            "integration",
            "integration-event"));

        var text = ReactionDispatchRenderer.RenderReactionDotnet(spec);

        Assert.Contains("IEventHandler<LoanBorrowedIntegrationEvent>", text);
        Assert.DoesNotContain("ModuleEvent", text);
    }

    /// <summary>Rendering a handler whose trigger carries module visibility subscribes to the module contract type only.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RenderedModuleHandlerSubscribesOnlyToModuleEvent()
    {
        var spec = HandlerSpec(new ReactionDispatchRenderer.ResolvedTrigger(
            "module-event/lending.loan-borrowed",
            "LoanLoanBorrowedModuleEvent",
            "Library.Lending.Contracts.Loans.Events",
            "OnLendingLoanBorrowed",
            [],
            "module",
            "module-event"));

        var text = ReactionDispatchRenderer.RenderReactionDotnet(spec);

        Assert.Contains("IEventHandler<LoanLoanBorrowedModuleEvent>", text);
        Assert.DoesNotContain("IntegrationEvent", text);
    }

    /// <summary>Rendering never emits a module event handler for an integration publisher.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RenderRefusesModuleEventHandlerForIntegrationVisibility()
    {
        var spec = HandlerSpec(new ReactionDispatchRenderer.ResolvedTrigger(
            "integration-event/lending.loan-borrowed",
            "LoanBorrowedModuleEvent",
            "Library.Lending.Contracts.Loans.Events",
            "OnLendingLoanBorrowed",
            [],
            "integration",
            "integration-event"));

        var error = Assert.Throws<ArgumentException>(() => ReactionDispatchRenderer.RenderReactionDotnet(spec));

        Assert.Contains("visibility 'integration'", error.Message, StringComparison.Ordinal);
        Assert.Contains("*IntegrationEvent", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Rendering never emits an integration event handler for a module publisher.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RenderRefusesIntegrationEventHandlerForModuleVisibility()
    {
        var spec = HandlerSpec(new ReactionDispatchRenderer.ResolvedTrigger(
            "module-event/lending.loan-borrowed",
            "LoanBorrowedIntegrationEvent",
            "Library.Lending.Contracts.Loans.Events",
            "OnLendingLoanBorrowed",
            [],
            "module",
            "module-event"));

        var error = Assert.Throws<ArgumentException>(() => ReactionDispatchRenderer.RenderReactionDotnet(spec));

        Assert.Contains("visibility 'module'", error.Message, StringComparison.Ordinal);
        Assert.Contains("*ModuleEvent", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Rendering refuses a trigger declaring a visibility no event type carries.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RenderRefusesUnknownVisibility()
    {
        var spec = HandlerSpec(new ReactionDispatchRenderer.ResolvedTrigger(
            "module-event/lending.loan-borrowed",
            "LoanLoanBorrowedModuleEvent",
            "Library.Lending.Contracts.Loans.Events",
            "OnLendingLoanBorrowed",
            [],
            "public",
            "module-event"));

        var error = Assert.Throws<ArgumentException>(() => ReactionDispatchRenderer.RenderReactionDotnet(spec));

        Assert.Contains("unknown visibility 'public'", error.Message, StringComparison.Ordinal);
    }

    /// <summary>A hand-built trigger stating no visibility still renders, deriving its visibility from the subscribed type name.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RenderDerivesVisibilityForHandBuiltTriggerWithoutVisibility()
    {
        var moduleSpec = HandlerSpec(new ReactionDispatchRenderer.ResolvedTrigger(
            "module-event/lending.loan-borrowed",
            "LoanLoanBorrowedModuleEvent",
            "Library.Lending.Contracts.Loans.Events",
            "OnLendingLoanBorrowed",
            []));
        var domainSpec = HandlerSpec(new ReactionDispatchRenderer.ResolvedTrigger(
            "domain-event/loan.loan-borrowed",
            "LoanBorrowed",
            "Library.Lending.Domain.Loans.Events",
            "OnLoanBorrowed",
            []));

        Assert.Contains("IEventHandler<LoanLoanBorrowedModuleEvent>", ReactionDispatchRenderer.RenderReactionDotnet(moduleSpec));
        Assert.Contains("IEventHandler<LoanBorrowed>", ReactionDispatchRenderer.RenderReactionDotnet(domainSpec));
    }

    /// <summary>A module event named by a reaction may be staged, because its handler receives it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SubscribedModuleEventMayBeStaged()
    {
        using var temp = TestCli.Temp("sync");
        var moduleEvent = ModuleBorrowedEvent(temp.Path, "module");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            DomainBorrowedEvent(temp.Path),
            moduleEvent,
            Reaction(
                temp.Path,
                "reaction/lending.extend-on-module-event",
                "module-event/lending.loan-borrowed",
                "Extend On Module Event"));

        Assert.True(ReactionDispatchRenderer.HasSubscriber(model, "module-event/lending.loan-borrowed"));
        Assert.True(ReactionDispatchRenderer.ShouldStageModuleEvent(model, moduleEvent));
        Assert.Empty(ReactionDispatchRenderer.UnsubscribedModuleEvents(model));
    }

    /// <summary>A module event no subscriber names is suppressed from staging, so no outbox entry stages an event no handler receives.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void UnsubscribedModuleEventIsSuppressedFromStaging()
    {
        using var temp = TestCli.Temp("sync");
        var moduleEvent = ModuleBorrowedEvent(temp.Path, "module");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            DomainBorrowedEvent(temp.Path),
            moduleEvent);

        Assert.False(ReactionDispatchRenderer.HasSubscriber(model, "module-event/lending.loan-borrowed"));
        Assert.False(ReactionDispatchRenderer.ShouldStageModuleEvent(model, moduleEvent));
        var suppressed = Assert.Single(ReactionDispatchRenderer.UnsubscribedModuleEvents(model));
        Assert.Equal("module-event/lending.loan-borrowed", suppressed.Id);
    }

    /// <summary>A process trigger naming a module event counts as its subscriber for staging.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ProcessTriggerCountsAsModuleEventSubscriber()
    {
        using var temp = TestCli.Temp("sync");
        var moduleEvent = ModuleBorrowedEvent(temp.Path, "module");
        var process = TestModel.Record(
            "process",
            "process/lending.follow-up",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "processes", "follow-up", "follow-up.yaml"),
            """{"title": "Follow Up", "triggeredBy": "module-event/lending.loan-borrowed"}""");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            DomainBorrowedEvent(temp.Path),
            moduleEvent,
            process);

        Assert.True(ReactionDispatchRenderer.HasSubscriber(model, "module-event/lending.loan-borrowed"));
        Assert.True(ReactionDispatchRenderer.ShouldStageModuleEvent(model, moduleEvent));
    }

    /// <summary>A read model field taken from a module event counts as its subscriber for staging.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReadModelFieldCountsAsModuleEventSubscriber()
    {
        using var temp = TestCli.Temp("sync");
        var moduleEvent = ModuleBorrowedEvent(temp.Path, "module");
        var readModel = TestModel.Record(
            "read-model",
            "read-model/lending.loan-summary",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "loan-summary", "loan-summary.yaml"),
            """{"title": "Loan Summary", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "from": "module-event/lending.loan-borrowed#loanId"}]}""");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            DomainBorrowedEvent(temp.Path),
            moduleEvent,
            readModel);

        Assert.True(ReactionDispatchRenderer.HasSubscriber(model, "module-event/lending.loan-borrowed"));
        Assert.True(ReactionDispatchRenderer.ShouldStageModuleEvent(model, moduleEvent));
    }

    /// <summary>An integration event may be staged without an in-product subscriber, because it leaves the product boundary.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationEventMayBeStagedWithoutSubscriber()
    {
        using var temp = TestCli.Temp("sync");
        var integrationEvent = IntegrationBorrowedEvent(temp.Path);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            DomainBorrowedEvent(temp.Path),
            integrationEvent);

        Assert.False(ReactionDispatchRenderer.HasSubscriber(model, "integration-event/lending.loan-borrowed"));
        Assert.True(ReactionDispatchRenderer.ShouldStageModuleEvent(model, integrationEvent));
        Assert.Empty(ReactionDispatchRenderer.UnsubscribedModuleEvents(model));
    }

    /// <summary>Generated outbox wiring omits the translator of a module event no subscriber names, so no translator entry stages it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void UnsubscribedModuleEventTranslatorIsOmittedFromGeneratedOutboxWiring()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableOutboxWiringSync(temp.Path);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            DomainBorrowedEvent(temp.Path),
            StagedModuleBorrowedEvent(temp.Path));

        AddLendingRefusal(model, temp.Path);

        var plan = BuildOutboxPlan(model);

        Assert.Empty(plan.Errors);
        var wiring = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("OutboxWiring.generated.cs", StringComparison.Ordinal));
        Assert.Contains("LendingOutboxWiring", wiring.Content);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedTranslator.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.Content.Contains("LoanBorrowedTranslator", StringComparison.Ordinal));
    }

    /// <summary>Generated outbox wiring keeps the translator of a module event a reaction subscribes to.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SubscribedModuleEventTranslatorIsGeneratedInOutboxWiring()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableOutboxWiringSync(temp.Path);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            DomainBorrowedEvent(temp.Path),
            StagedModuleBorrowedEvent(temp.Path),
            ExtendLoanCommand(temp.Path),
            Reaction(
                temp.Path,
                "reaction/lending.extend-on-module-event",
                "module-event/lending.loan-borrowed",
                "Extend On Module Event"));

        AddLendingRefusal(model, temp.Path);

        var plan = BuildOutboxPlan(model);

        Assert.Empty(plan.Errors);
        var translator = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedTranslator.generated.cs", StringComparison.Ordinal));
        Assert.Contains("internal sealed class LoanBorrowedTranslator : IDomainEventTranslator<LoanBorrowedDomainEvent>", translator.Content);
        Assert.Contains("LoanBorrowedModuleEvent.From(domainEvent)", translator.Content);
        var wiring = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("OutboxWiring.generated.cs", StringComparison.Ordinal));
        Assert.Contains("outbox.TranslateDomainEvent<LoanBorrowedDomainEvent, LoanBorrowedTranslator>();", wiring.Content);
    }

    /// <summary>Generated translator output omits an unsubscribed module event while keeping the integration event translated from the same domain event.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void UnsubscribedModuleEventIsOmittedWhileIntegrationTranslatorRemains()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableOutboxWiringSync(temp.Path);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            DomainBorrowedEvent(temp.Path),
            StagedModuleBorrowedEvent(temp.Path),
            StagedIntegrationBorrowedEvent(temp.Path));

        AddLendingRefusal(model, temp.Path);

        var plan = BuildOutboxPlan(model);

        Assert.Empty(plan.Errors);
        var translator = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedTranslator.generated.cs", StringComparison.Ordinal));
        Assert.Contains("LoanBorrowedIntegrationEvent.From(domainEvent).WithEnvelope(", translator.Content);
        Assert.DoesNotContain("LoanBorrowedModuleEvent", translator.Content);
        Assert.DoesNotContain("LoanBorrowedModuleEvent.From(domainEvent)", translator.Content);
        var wiring = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("OutboxWiring.generated.cs", StringComparison.Ordinal));
        Assert.Contains("outbox.TranslateDomainEvent<LoanBorrowedDomainEvent, LoanBorrowedTranslator>();", wiring.Content);
    }

    /// <summary>A recurring-command job emits no schedule or job dispatch files under reaction-dispatch, because the recurring-jobs renderer owns that kind.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RecurringCommandJobIsSkippedByReactionDispatch()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ExtendLoanCommand(temp.Path),
            Job(temp.Path, "expire-stale-loans", "Expire Stale Loans", "recurring-command"));

        var plan = BuildPlan(model);

        Assert.Empty(plan.Errors);
        Assert.Empty(plan.Files);
    }

    /// <summary>A fan-out-worker job emits no schedule or job dispatch files under reaction-dispatch, because the recurring-jobs renderer owns that kind.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void FanOutWorkerJobIsSkippedByReactionDispatch()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ExtendLoanCommand(temp.Path),
            Job(temp.Path, "expire-stale-loans", "Expire Stale Loans", "fan-out-worker"));

        var plan = BuildPlan(model);

        Assert.Empty(plan.Errors);
        Assert.Empty(plan.Files);
    }

    /// <summary>A scheduled job still emits its schedule and job dispatch files under reaction-dispatch, so the recurring-command and fan-out-worker skip stays specific to those kinds.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ScheduledJobStillEmitsScheduleAndJobFilesInReactionDispatch()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ExtendLoanCommand(temp.Path),
            Job(temp.Path, "expire-stale-loans", "Expire Stale Loans", "scheduled"));

        var plan = BuildPlan(model);

        Assert.Empty(plan.Errors);
        var schedule = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ExpireStaleLoansSchedule.generated.cs", StringComparison.Ordinal));
        Assert.Contains("class ExpireStaleLoansSchedule", schedule.Content);
        var jobFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ExpireStaleLoansJob.generated.cs", StringComparison.Ordinal));
        Assert.Contains("class ExpireStaleLoansJob", jobFile.Content);
        Assert.Contains("RunBatchAsync", jobFile.Content);
    }

    /// <summary>Trigger resolution succeeds for a home-less integration event and resolves the publisher module from the domain event it translates.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HomeLessIntegrationEventTriggerResolvesPublisherModuleFromTranslates()
    {
        using var temp = TestCli.Temp("sync");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            DomainBorrowedEvent(temp.Path),
            HomeLessIntegrationBorrowedEvent(temp.Path));

        var resolved = ResolveTrigger(model, "integration-event/loan-borrowed");

        Assert.Equal("integration", resolved.Visibility);
        Assert.Equal("integration-event", resolved.EventRecordType);
        Assert.Equal("LoanBorrowedIntegrationEvent", resolved.EventType);
        Assert.Contains("Lending", resolved.EventNamespace);
        Assert.EndsWith(".Contracts.Loans.Events", resolved.EventNamespace, StringComparison.Ordinal);
        Assert.Contains(resolved.Fields, field => field.Name == "extensionDays");
    }

    /// <summary>A reaction triggered by a home-less integration event generates a handler subscribed to the typed integration contract event.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HomeLessIntegrationEventReactionGeneratesIntegrationEventHandler()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            DomainBorrowedEvent(temp.Path),
            HomeLessIntegrationBorrowedEvent(temp.Path),
            ExtendLoanCommand(temp.Path),
            Reaction(
                temp.Path,
                "reaction/lending.extend-on-integration-event",
                "integration-event/loan-borrowed",
                "Extend On Integration Event"));

        var plan = BuildPlan(model);

        Assert.Empty(plan.Errors);
        var generated = Assert.Single(plan.Files);
        Assert.Contains("IEventHandler<LoanBorrowedIntegrationEvent>", generated.Content);
        Assert.DoesNotContain("ModuleEvent", generated.Content);
    }

    /// <summary>A text integration event field feeding a plain Guid command input emits a Guid.Parse conversion of the event property.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void TextIntegrationEventFieldMapsToGuidCommandInputViaGuidParse()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            DomainBorrowedEvent(temp.Path),
            TextLoanIntegrationEvent(temp.Path),
            GuidLoanCommand(temp.Path, loanIdRequired: true),
            Reaction(
                temp.Path,
                "reaction/lending.extend-on-integration-event",
                "integration-event/lending.loan-borrowed",
                "Extend On Integration Event"));

        var plan = BuildPlan(model);

        Assert.Empty(plan.Errors);
        var generated = Assert.Single(plan.Files);
        Assert.Contains("Guid.Parse(@event.LoanId)", generated.Content);
        Assert.Contains("using System;", generated.Content);
    }

    /// <summary>A text integration event field feeding a typed identifier command input emits the typed identifier factory over a Guid.Parse conversion, importing the identifier namespace.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void TextIntegrationEventFieldMapsToTypedIdCommandInputViaFromGuidParse()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            DomainBorrowedEvent(temp.Path),
            TextLoanIntegrationEvent(temp.Path),
            ExtendLoanCommand(temp.Path),
            Reaction(
                temp.Path,
                "reaction/lending.extend-on-integration-event",
                "integration-event/lending.loan-borrowed",
                "Extend On Integration Event"));

        var plan = BuildPlan(model);

        Assert.Empty(plan.Errors);
        var generated = Assert.Single(plan.Files);
        Assert.Contains("LoanId.From(Guid.Parse(@event.LoanId))", generated.Content);
        Assert.Contains("using System;", generated.Content);
        Assert.Contains("using Library.Lending.Domain.Loans.Identifiers;", generated.Content);
    }

    /// <summary>A text integration event field feeding an optional Guid command input emits a null-or-whitespace guard yielding null before the Guid.Parse conversion.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void TextIntegrationEventFieldMapsToOptionalGuidCommandInputWithNullGuard()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            DomainBorrowedEvent(temp.Path),
            TextLoanIntegrationEvent(temp.Path),
            GuidLoanCommand(temp.Path, loanIdRequired: false),
            Reaction(
                temp.Path,
                "reaction/lending.extend-on-integration-event",
                "integration-event/lending.loan-borrowed",
                "Extend On Integration Event"));

        var plan = BuildPlan(model);

        Assert.Empty(plan.Errors);
        var generated = Assert.Single(plan.Files);
        Assert.Contains("string.IsNullOrWhiteSpace(@event.LoanId) ? null : Guid.Parse(@event.LoanId)", generated.Content);
    }

    /// <summary>When a hand-written contract event implements an integration-event record with a custom type name, reaction dispatch binds to that declared type name instead of synthesizing the default aggregate-prefixed name.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationEventTriggerResolvesDeclaredHandWrittenContractEventType()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var contractEventsDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending.Contracts", "Loans", "Events");
        Directory.CreateDirectory(contractEventsDir);
        File.WriteAllText(
            Path.Combine(contractEventsDir, "CustomLoanBorrowedIntegrationEvent.cs"),
            """
            namespace Library.Lending.Contracts.Loans.Events;

            /// <implements>integration-event/lending.loan-borrowed</implements>
            [MessageContract("lending.loan-borrowed", 1)]
            public sealed record CustomLoanBorrowedIntegrationEvent(Guid LoanId, Guid TenantId, int ExtensionDays);
            """);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            DomainBorrowedEvent(temp.Path),
            IntegrationBorrowedEvent(temp.Path),
            ExtendLoanCommand(temp.Path),
            Reaction(
                temp.Path,
                "reaction/lending.extend-on-integration-event",
                "integration-event/lending.loan-borrowed",
                "Extend On Integration Event"));

        var plan = BuildPlan(model);

        Assert.Empty(plan.Errors);
        var generated = Assert.Single(plan.Files);
        Assert.Contains("IEventHandler<CustomLoanBorrowedIntegrationEvent>", generated.Content);
        Assert.Contains("HandleAsync(CustomLoanBorrowedIntegrationEvent @event", generated.Content);
    }

    /// <summary>Adds one lending refusal entry, so the lending module counts as a wiring module the way a refusals.yaml entry makes it one in a built model; the hand-built records carry no module folder.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="root">The fixture root folder.</param>
    private static void AddLendingRefusal(LiteSpec.Cli.Model.ProjectModel model, string root) =>
        model.RefusalSets.Add(new RefusalEntry(
            "lending",
            "lending.loan-not-available",
            "The loan is not available.",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "refusals.yaml"),
            "loans") { Status = 409 });

    /// <summary>Builds the sync plan of one model filtered to reaction-dispatch.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The rendered sync plan.</returns>
    private static SyncPlan.Plan BuildPlan(LiteSpec.Cli.Model.ProjectModel model) =>
        SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "reaction-dispatch"));

    /// <summary>Builds the sync plan of one model filtered to outbox-wiring.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The rendered sync plan.</returns>
    private static SyncPlan.Plan BuildOutboxPlan(LiteSpec.Cli.Model.ProjectModel model) =>
        SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "outbox-wiring"));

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

    /// <summary>Enables the contract-events and outbox-wiring sync targets in the fixture project.</summary>
    /// <param name="root">The fixture root folder.</param>
    private static void EnableOutboxWiringSync(string root)
    {
        var fixtureEvents = Path.Combine(root, "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Loans", "Events");

        if (Directory.Exists(fixtureEvents))
        {
            Directory.Delete(fixtureEvents, recursive: true);
        }

        var text =
            "sync:\n"
            + "- kind: contract-events\n"
            + "  stack: dotnet\n"
            + "  path: apps/api/src/Modules/Library.{Module}\n"
            + "  namespace: Library.{Module}\n"
            + "- kind: outbox-wiring\n"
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

    /// <summary>The loan borrowed domain event record.</summary>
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
                {"name": "tenantId", "type": "id", "identifies": "aggregate/tenancy.tenant", "required": true}
              ]
            }
            """);

    /// <summary>The loan borrowed module event record with one declared visibility.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="visibility">The declared visibility value.</param>
    /// <returns>The module event record.</returns>
    private static Record ModuleBorrowedEvent(string root, string visibility) =>
        TestModel.Record(
            "module-event",
            "module-event/lending.loan-borrowed",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "module-events", "loan-borrowed", "loan-borrowed.yaml"),
            $$"""
            {
              "title": "Loan Borrowed Module Event",
              "visibility": "{{visibility}}",
              "translates": "domain-event/loan.loan-borrowed",
              "fields": [
                "loanId",
                "tenantId",
                {"name": "extensionDays", "type": "integer", "required": true}
              ]
            }
            """);

    /// <summary>The loan borrowed integration event record with one declared visibility.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="visibility">The declared visibility value.</param>
    /// <returns>The integration event record.</returns>
    private static Record IntegrationBorrowedEvent(string root, string visibility = "integration") =>
        TestModel.Record(
            "integration-event",
            "integration-event/lending.loan-borrowed",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "integration-events", "loan-borrowed", "loan-borrowed.yaml"),
            $$"""
            {
              "title": "Loan Borrowed Integration Event",
              "visibility": "{{visibility}}",
              "direction": "send",
              "translates": "domain-event/loan.loan-borrowed",
              "fields": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true},
                {"name": "tenantId", "type": "id", "identifies": "aggregate/tenancy.tenant", "required": true},
                {"name": "extensionDays", "type": "integer", "required": true}
              ]
            }
            """);

    /// <summary>The loan borrowed integration event record with no home segment in its identifier, translating the loan borrowed domain event.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The home-less integration event record.</returns>
    private static Record HomeLessIntegrationBorrowedEvent(string root) =>
        TestModel.Record(
            "integration-event",
            "integration-event/loan-borrowed",
            Path.Combine(root, ".litespec", "behavior", "integration-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed Integration Event",
              "visibility": "integration",
              "direction": "send",
              "translates": "domain-event/loan.loan-borrowed",
              "fields": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true},
                {"name": "tenantId", "type": "id", "identifies": "aggregate/tenancy.tenant", "required": true},
                {"name": "extensionDays", "type": "integer", "required": true}
              ]
            }
            """);

    /// <summary>The loan borrowed module event record carrying only fields the domain event carries, so translator generation matches every field.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The module event record.</returns>
    private static Record StagedModuleBorrowedEvent(string root) =>
        TestModel.Record(
            "module-event",
            "module-event/lending.loan-borrowed",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "module-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed Module Event",
              "visibility": "module",
              "translates": "domain-event/loan.loan-borrowed",
              "fields": [
                "loanId",
                "tenantId"
              ]
            }
            """);

    /// <summary>The loan borrowed integration event record carrying only fields the domain event carries, so translator generation matches every field.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The integration event record.</returns>
    private static Record StagedIntegrationBorrowedEvent(string root) =>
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
                {"name": "tenantId", "type": "id", "identifies": "aggregate/tenancy.tenant", "required": true}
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

    /// <summary>The loan borrowed integration event record carrying its loan identifier as text, as integration contracts do.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The integration event record.</returns>
    private static Record TextLoanIntegrationEvent(string root) =>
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
                {"name": "loanId", "type": "text", "required": true},
                {"name": "tenantId", "type": "id", "identifies": "aggregate/tenancy.tenant", "required": true},
                {"name": "extensionDays", "type": "integer", "required": true}
              ]
            }
            """);

    /// <summary>The extend loan command use case record whose loan identifier input is a plain Guid with one declared requiredness.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="loanIdRequired">Whether the loan identifier input is required.</param>
    /// <returns>The command use case record.</returns>
    private static Record GuidLoanCommand(string root, bool loanIdRequired) =>
        TestModel.Record(
            "use-case",
            "use-case/lending.extend-loan",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
            $$"""
            {
              "title": "Extend Loan",
              "kind": "command",
              "access": {"grant": "permission/borrow-copy", "tenant": "own"},
              "inputs": [
                {"name": "loanId", "type": "id", "required": {{(loanIdRequired ? "true" : "false")}}, "origin": "caller", "meaning": "Loan."},
                {"name": "days", "type": "integer", "required": true, "origin": "caller", "meaning": "Days."}
              ]
            }
            """);

    /// <summary>One lending job record of one declared kind, dispatching the extend loan command on a five minute schedule.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="name">The job name segment.</param>
    /// <param name="title">The job title.</param>
    /// <param name="kind">The declared job kind.</param>
    /// <returns>The job record.</returns>
    private static Record Job(string root, string name, string title, string kind) =>
        TestModel.Record(
            "job",
            $"job/lending.{name}",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "jobs", name, $"{name}.yaml"),
            $$$"""{"title": "{{{title}}}", "kind": "{{{kind}}}", "batchSize": 25, "schedule": {"every": "PT5M"}, "effects": [{"runs": "use-case/lending.extend-loan"}]}""");

    /// <summary>One reaction record dispatching the extend loan command from one trigger.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="id">The reaction identifier.</param>
    /// <param name="triggerId">The trigger event identifier.</param>
    /// <param name="title">The reaction title.</param>
    /// <returns>The reaction record.</returns>
    private static Record Reaction(string root, string id, string triggerId, string title) =>
        TestModel.Record(
            "reaction",
            id,
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "reactions", "extend-on-event", "extend-on-event.yaml"),
            $$$"""{"title": "{{{title}}}", "triggeredBy": ["{{{triggerId}}}"], "effects": [{"runs": "use-case/lending.extend-loan", "from": {"days": "extensionDays"}}]}""");

    /// <summary>The reaction-dispatch sync target used by direct trigger resolution.</summary>
    /// <returns>The sync target.</returns>
    private static SyncTarget ReactionTarget() =>
        new("reaction-dispatch", "dotnet", "apps/api/src/Modules/Library.{Module}", "Library.{Module}", "");

    /// <summary>Resolves one trigger of one model, failing the test when resolution refuses.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="triggerId">The trigger event identifier.</param>
    /// <returns>The resolved trigger.</returns>
    private static ReactionDispatchRenderer.ResolvedTrigger ResolveTrigger(LiteSpec.Cli.Model.ProjectModel model, string triggerId)
    {
        var ok = ReactionDispatchRenderer.TryResolveTrigger(
            model,
            ReactionTarget(),
            "reaction/lending.extend-on-event",
            triggerId,
            allowIntegration: true,
            out var resolved,
            out var error);

        Assert.True(ok, error);
        return resolved!;
    }

    /// <summary>The handler stem strips the trailing fact segment the action already ends with, so one fact segment never repeats across the join seam.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReactionStemDeduplicatesSharedTrailingFactSegment()
    {
        Assert.Equal(
            "RecordPersonUnnamedOnPersonUnnamedOnWorkspace",
            ReactionDispatchRenderer.ReactionStemOf("RecordPersonUnnamedOnPersonUnnamed", "OnWorkspacePersonUnnamed"));
        Assert.Equal(
            "RecordPersonUnnamed",
            ReactionDispatchRenderer.ReactionStemOf("RecordPersonUnnamed", "OnPersonUnnamed"));
    }

    /// <summary>The handler stem keeps the action unchanged when it already ends with the whole fact folder or its fact segment.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReactionStemKeepsActionWhenFactSegmentAlreadyPresent()
    {
        Assert.Equal(
            "NotifyBorrowOnLoanBorrowed",
            ReactionDispatchRenderer.ReactionStemOf("NotifyBorrowOnLoanBorrowed", "OnLoanBorrowed"));
        Assert.Equal(
            "RecordPersonUnnamedOnWorkspacePersonUnnamed",
            ReactionDispatchRenderer.ReactionStemOf("RecordPersonUnnamedOnWorkspacePersonUnnamed", "OnWorkspacePersonUnnamed"));
    }

    /// <summary>The handler stem joins the action and the fact folder unchanged when they share no segment.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReactionStemJoinsActionAndFactFolderWithoutSharedSegment()
    {
        Assert.Equal(
            "FollowUpCirculationOnLoanBorrowed",
            ReactionDispatchRenderer.ReactionStemOf("FollowUpCirculation", "OnLoanBorrowed"));
    }

    /// <summary>A rendered reaction handler opens with the unified header and keeps every line within the wrapping bound even for long names.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RenderedReactionHandlerHasUnifiedHeaderAndWrappedLongLines()
    {
        var trigger = new ReactionDispatchRenderer.ResolvedTrigger(
            "domain-event/workspace.person-unnamed",
            "WorkspacePersonUnnamedDomainEvent",
            "Library.Workspace.Domain.People.Events",
            "OnWorkspacePersonUnnamed",
            [],
            "domain",
            "domain-event");
        var spec = new ReactionDispatchRenderer.ReactionHandlerSpec(
            "reaction/workspace.record-person-unnamed-on-person-unnamed",
            "Records the person.",
            "workspace",
            "RecordPersonUnnamedOnPersonUnnamedOnWorkspacePersonUnnamedEventHandler",
            "Library.Workspace.Application.Reactions.OnWorkspacePersonUnnamed",
            "Library",
            trigger,
            [],
            false,
            false,
            NotificationDispatchers:
            [
                "PersonUnnamedNotificationDispatcher",
                "WorkspaceUnnamedNotificationDispatcher",
            ]);

        var text = ReactionDispatchRenderer.RenderReactionDotnet(spec);
        var lines = text.Split('\n');

        Assert.Equal("// Written by litespec sync from the records. Edit the records, then run litespec sync.", lines[0]);
        Assert.Equal("// <auto-generated/>", lines[1]);
        Assert.Equal("#nullable enable", lines[2]);
        Assert.DoesNotContain("// <auto-generated />", text);
        Assert.Contains("    : IEventHandler<WorkspacePersonUnnamedDomainEvent>", lines);
        Assert.Contains("    public RecordPersonUnnamedOnPersonUnnamedOnWorkspacePersonUnnamedEventHandler(", lines);

        foreach (var line in lines)
        {
            Assert.True(line.Length <= 140, $"Line exceeds 140 characters: {line}");
        }
    }

    /// <summary>Builds one handler specification with no effects for one resolved trigger.</summary>
    /// <param name="trigger">The resolved trigger.</param>
    /// <returns>The handler specification.</returns>
    private static ReactionDispatchRenderer.ReactionHandlerSpec HandlerSpec(ReactionDispatchRenderer.ResolvedTrigger trigger) =>
        new(
            "reaction/lending.extend-on-event",
            "Extend on event.",
            "lending",
            "ExtendOnEventHandler",
            $"Library.Lending.Application.Reactions.{trigger.FactFolder}",
            "Library",
            trigger,
            [],
            false,
            false);
}
