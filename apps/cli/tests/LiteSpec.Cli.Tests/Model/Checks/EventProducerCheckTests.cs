using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the event producer check against hand-built models.</summary>
public sealed class EventProducerCheckTests
{
    /// <summary>An orphan module event handler reports the missing producer.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void OrphanModuleEventHandlerReportsMissingProducer()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithHandler(temp.Path, "module-event", null, "LoanBorrowedModuleEvent");

        var missing = Checker.Check(model).Findings.Single(finding => finding.Code == "event-producer-missing");

        Assert.Contains("LoanBorrowedModuleEvent", missing.Message, StringComparison.Ordinal);
        Assert.Equal("module-event/lending.loan-borrowed", missing.Subject);
    }

    /// <summary>An orphan outbound integration event handler reports the missing producer.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void OrphanOutboundIntegrationEventHandlerReportsMissingProducer()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithHandler(temp.Path, "integration-event", "send", "LoanBorrowedIntegrationEvent");

        var missing = Checker.Check(model).Findings.Single(finding => finding.Code == "event-producer-missing");

        Assert.Contains("LoanBorrowedIntegrationEvent", missing.Message, StringComparison.Ordinal);
        Assert.Equal("integration-event/lending.loan-borrowed", missing.Subject);
    }

    /// <summary>An inbound integration event handler is exempt, because the event is produced outside this system.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void InboundIntegrationEventHandlerIsExempt()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithHandler(temp.Path, "integration-event", "receive", "LoanBorrowedIntegrationEvent");

        Assert.DoesNotContain("event-producer-missing", TestModel.Codes(model));
    }

    /// <summary>An open-interface event handler is exempt.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void OpenInterfaceEventHandlerIsExempt()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithHandler(temp.Path, "integration-event", "send", "IIntegrationEvent");

        Assert.DoesNotContain("event-producer-missing", TestModel.Codes(model));
    }

    /// <summary>An unresolved subscription reports event-resolution-unknown instead of event-producer-missing.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void UnresolvedSubscriptionReportsResolutionUnknown()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithHandler(temp.Path, "module-event", null, "LoanBorrowedModuleEvent");
        model.Code.Reactions[0] = model.Code.Reactions[0] with { RecordId = null };

        Assert.Contains("event-resolution-unknown", TestModel.Codes(model));
        Assert.DoesNotContain("event-producer-missing", TestModel.Codes(model));
    }

    /// <summary>A marked handler whose event class resolves to nothing reports event-resolution-unknown.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void MarkedUnresolvedSubscriptionReportsResolutionUnknown()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("reaction", "reaction/lending.notify-reader-on-borrow", Path.Combine(temp.Path, "notify.yaml"), """{"status": "reviewed", "triggeredBy": ["module-event/lending.loan-borrowed", "module-event/lending.loan-returned"], "effects": [{"runs": "use-case/lending.notify-overdue", "timing": "async"}]}"""),
            TestModel.Record("module-event", "module-event/lending.loan-borrowed", Path.Combine(temp.Path, "borrowed.yaml"), """{"status": "reviewed", "meaning": "A copy was lent.", "fields": []}"""),
            TestModel.Record("module-event", "module-event/lending.loan-returned", Path.Combine(temp.Path, "returned.yaml"), """{"status": "reviewed", "meaning": "A copy came back.", "fields": []}"""));
        model.Code.Reactions.Add(new CodeReaction(
            "NotifyOnBorrowedHandler", Path.Combine(temp.Path, "NotifyOnBorrowedHandler.cs"), 5, null, "reaction/lending.notify-reader-on-borrow",
            EventType: "LoanBorrowedModuleEvent",
            QualifiedEventType: "Lending.Events.LoanBorrowedModuleEvent",
            HandlerName: "Lending.NotifyOnBorrowedHandler"));

        Assert.Contains("event-resolution-unknown", TestModel.Codes(model));
        Assert.DoesNotContain("event-producer-missing", TestModel.Codes(model));
    }

    /// <summary>A module-event trigger with no subscriber reports reaction-trigger-unhandled.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void ModuleEventTriggerWithoutSubscriberReportsUnhandled()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("reaction", "reaction/lending.notify-reader-on-borrow", Path.Combine(temp.Path, "notify.yaml"), """{"status": "reviewed", "triggeredBy": ["module-event/lending.loan-borrowed"], "effects": [{"runs": "use-case/lending.notify-overdue", "timing": "async"}]}"""),
            TestModel.Record("module-event", "module-event/lending.loan-borrowed", Path.Combine(temp.Path, "borrowed.yaml"), """{"status": "reviewed", "meaning": "A copy was lent.", "fields": []}"""),
            TestModel.Record("domain-event", "domain-event/loan.loan-borrowed", Path.Combine(temp.Path, "loan-borrowed.yaml"), """{"status": "reviewed", "meaning": "A copy was lent.", "fields": []}"""));
        model.Code.Events.Add(new CodeDomainEvent(
            "LoanBorrowedEvent", Path.Combine(temp.Path, "LoanBorrowedEvent.cs"), 3, "domain-event/loan.loan-borrowed"));
        model.Code.Reactions.Add(new CodeReaction(
            "NotifyOnBorrowedHandler", Path.Combine(temp.Path, "NotifyOnBorrowedHandler.cs"), 5, null, "reaction/lending.notify-reader-on-borrow",
            EventType: "LoanBorrowedEvent",
            QualifiedEventType: "Lending.Domain.LoanBorrowedEvent",
            HandlerName: "Lending.NotifyOnBorrowedHandler"));

        var unhandled = Checker.Check(model).Findings.Single(finding => finding.Code == "reaction-trigger-unhandled");

        Assert.Equal("reaction/lending.notify-reader-on-borrow", unhandled.Subject);
    }

    /// <summary>A shadow integration event class outside .Contracts duplicating the contract class reports contract-event-type-drift.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void ShadowIntegrationEventOutsideContractsReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithPublishedEvent(temp.Path, "loan.borrowed.v1");
        AddIntegrationElement(
            model,
            Path.Combine(temp.Path, "Library.Lending.Contracts", "LoanBorrowedIntegrationEvent.cs"),
            "Library.Lending.Contracts.LoanBorrowedIntegrationEvent");
        var shadowFile = Path.Combine(temp.Path, "Library.Lending.Application", "LoanBorrowedIntegrationEvent.cs");
        AddIntegrationElement(
            model,
            shadowFile,
            "Library.Lending.Application.LoanBorrowedIntegrationEvent");

        var findings = Checker.Check(model).Findings;

        Assert.Contains(findings, finding => finding.Code == "contract-event-type-drift"
            && finding.Path == shadowFile
            && finding.Subject == "integration-event/lending.loan-borrowed");
    }

    /// <summary>A shadow integration event class with a different simple name but the same published name reports contract-event-type-drift.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void ShadowIntegrationEventWithDifferentNameButSamePublishedNameReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithPublishedEvent(temp.Path, "loan.borrowed.v1");
        AddIntegrationElement(
            model,
            Path.Combine(temp.Path, "Library.Lending.Contracts", "LoanBorrowedIntegrationEvent.cs"),
            "Library.Lending.Contracts.LoanBorrowedIntegrationEvent");
        var shadowFile = Path.Combine(temp.Path, "Library.Lending.Application", "BorrowedLoanIntegrationEvent.cs");
        AddIntegrationElement(
            model,
            shadowFile,
            "Library.Lending.Application.BorrowedLoanIntegrationEvent");

        var drift = Checker.Check(model).Findings.Single(finding => finding.Code == "contract-event-type-drift");

        Assert.Equal(shadowFile, drift.Path);
        Assert.Equal("integration-event/lending.loan-borrowed", drift.Subject);
        Assert.Contains("loan.borrowed.v1", drift.Message, StringComparison.Ordinal);
    }

    /// <summary>A shadow integration event class in a test project reports no drift.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void ShadowIntegrationEventInTestsReportsNothing()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithPublishedEvent(temp.Path, "loan.borrowed.v1");
        AddIntegrationElement(
            model,
            Path.Combine(temp.Path, "Library.Lending.Contracts", "LoanBorrowedIntegrationEvent.cs"),
            "Library.Lending.Contracts.LoanBorrowedIntegrationEvent");
        AddIntegrationElement(
            model,
            Path.Combine(temp.Path, "Library.Lending.Application", "LoanBorrowedIntegrationEvent.cs"),
            "Library.Lending.Application.LoanBorrowedIntegrationEvent",
            inTests: true);

        Assert.DoesNotContain("contract-event-type-drift", TestModel.Codes(model));
    }

    /// <summary>A published outbound integration event with no concrete class reports webhook-event-unproduced.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void PublishedEventWithoutClassReportsWebhookUnproduced()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithPublishedEvent(temp.Path, "loan.borrowed.v1");

        var unproduced = Checker.Check(model).Findings.Single(finding => finding.Code == "webhook-event-unproduced");

        Assert.Contains("loan.borrowed.v1", unproduced.Message, StringComparison.Ordinal);
        Assert.Equal("integration-event/lending.loan-borrowed", unproduced.Subject);
    }

    /// <summary>A published outbound integration event class with no producer reports webhook-event-unproduced.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void PublishedEventWithClassButNoProducerReportsWebhookUnproduced()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithPublishedEvent(temp.Path, "loan.borrowed.v1");
        AddIntegrationElement(
            model,
            Path.Combine(temp.Path, "Library.Lending.Contracts", "LoanBorrowedIntegrationEvent.cs"),
            "Library.Lending.Contracts.LoanBorrowedIntegrationEvent");

        Assert.Contains("webhook-event-unproduced", TestModel.Codes(model));
    }

    /// <summary>A published outbound integration event with a concrete produced class passes the webhook check.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void PublishedEventWithProducerPassesWebhookCheck()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithPublishedEvent(temp.Path, "loan.borrowed.v1");
        AddIntegrationElement(
            model,
            Path.Combine(temp.Path, "Library.Lending.Contracts", "LoanBorrowedIntegrationEvent.cs"),
            "Library.Lending.Contracts.LoanBorrowedIntegrationEvent");
        AddProducer(temp.Path, model, "LoanBorrowedIntegrationEvent", "outbox");

        Assert.DoesNotContain("webhook-event-unproduced", TestModel.Codes(model));
    }

    /// <summary>A published inbound integration event with no class stays silent on the webhook check.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void InboundPublishedEventWithoutClassStaysSilentOnWebhookCheck()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithPublishedEvent(temp.Path, "loan.borrowed.v1", "receive");

        Assert.DoesNotContain("webhook-event-unproduced", TestModel.Codes(model));
    }

    /// <summary>A published outbound integration event with an empty eventType stays silent on the webhook check.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void PublishedEventWithEmptyEventTypeStaysSilentOnWebhookCheck()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithPublishedEvent(temp.Path, "");

        Assert.DoesNotContain("webhook-event-unproduced", TestModel.Codes(model));
    }

    /// <summary>With a semantic model a factory receiver resolves in its declaring namespace, not the caller's.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void SemanticFactoryReceiverResolvesInDeclaringNamespace()
    {
        var eventTree = ParseText("""
            namespace Spending.Events;
            public sealed record LoanBorrowedIntegrationEvent
            {
                public static LoanBorrowedIntegrationEvent From(string id) => new();
            }
            """);
        var callerTree = ParseText("""
            using Spending.Events;
            namespace Spending.Application;
            public sealed class Handler
            {
                public void Handle(IDomainEventCollector collector)
                {
                    collector.Collect(LoanBorrowedIntegrationEvent.From("loan-1"));
                }
            }
            """);
        var compilation = CSharpCompilation.Create(
            "Tests",
            [eventTree, callerTree],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)]);
        var semanticModel = compilation.GetSemanticModel(callerTree);

        Assert.Equal(
            [new EventProducer("LoanBorrowedIntegrationEvent", "Spending.Events.LoanBorrowedIntegrationEvent", 7, "collect")],
            EventProducers.Of(callerTree, semanticModel));
    }

    /// <summary>With a semantic model a constructed event resolves in its declaring namespace, not the caller's.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void SemanticConstructionResolvesInDeclaringNamespace()
    {
        var eventTree = ParseText("""
            namespace Spending.Events;
            public sealed record LoanBorrowedIntegrationEvent;
            """);
        var callerTree = ParseText("""
            using Spending.Events;
            namespace Spending.Application;
            public sealed class Loan
            {
                public void Borrow()
                {
                    RaiseDomainEvent(new LoanBorrowedIntegrationEvent());
                }
            }
            """);
        var compilation = CSharpCompilation.Create(
            "Tests",
            [eventTree, callerTree],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)]);
        var semanticModel = compilation.GetSemanticModel(callerTree);

        Assert.Equal(
            [new EventProducer("LoanBorrowedIntegrationEvent", "Spending.Events.LoanBorrowedIntegrationEvent", 7, "raise")],
            EventProducers.Of(callerTree, semanticModel));
    }

    /// <summary>On the syntax-only path a factory argument inside Collect is traced to its receiver type, unqualified.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void SyntaxOnlyFactoryArgumentInsideCollectIsTraced()
    {
        var tree = ParseText("""
            using Spending.Events;
            namespace Spending.Application;
            public sealed class Handler
            {
                public void Handle(IDomainEventCollector collector)
                {
                    collector.Collect(LoanBorrowedIntegrationEvent.From("loan-1"));
                }
            }
            """);

        Assert.Equal(
            [new EventProducer("LoanBorrowedIntegrationEvent", "LoanBorrowedIntegrationEvent", 7, "collect")],
            EventProducers.Of(tree));
    }

    /// <summary>On the syntax-only path a For factory argument inside PublishAsync is traced as an outbox producer.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void SyntaxOnlyForFactoryArgumentInsidePublishIsTraced()
    {
        var tree = ParseText("""
            using Spending.Events;
            namespace Spending.Application;
            public sealed class Handler
            {
                public void Handle(IOutbox outbox)
                {
                    outbox.PublishAsync(LoanBorrowedIntegrationEvent.For("loan-1"));
                }
            }
            """);

        Assert.Equal(
            [new EventProducer("LoanBorrowedIntegrationEvent", "LoanBorrowedIntegrationEvent", 7, "outbox")],
            EventProducers.Of(tree));
    }

    /// <summary>On the syntax-only path a From factory argument inside StageAsync is traced as an outbox producer.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void SyntaxOnlyFromFactoryArgumentInsideStageIsTraced()
    {
        var tree = ParseText("""
            using Spending.Events;
            namespace Spending.Application;
            public sealed class Handler
            {
                public void Handle(IOutbox outbox)
                {
                    outbox.StageAsync(LoanBorrowedIntegrationEvent.From("loan-1"));
                }
            }
            """);

        Assert.Equal(
            [new EventProducer("LoanBorrowedIntegrationEvent", "LoanBorrowedIntegrationEvent", 7, "outbox")],
            EventProducers.Of(tree));
    }

    /// <summary>On the syntax-only path a For factory argument inside StageAsync is traced as an outbox producer.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void SyntaxOnlyForFactoryArgumentInsideStageIsTraced()
    {
        var tree = ParseText("""
            using Spending.Events;
            namespace Spending.Application;
            public sealed class Handler
            {
                public void Handle(IOutbox outbox)
                {
                    outbox.StageAsync(LoanBorrowedIntegrationEvent.For("loan-1"));
                }
            }
            """);

        Assert.Equal(
            [new EventProducer("LoanBorrowedIntegrationEvent", "LoanBorrowedIntegrationEvent", 7, "outbox")],
            EventProducers.Of(tree));
    }

    /// <summary>With a semantic model that binds no symbol, a factory receiver stays a simple name instead of taking the caller's namespace.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void SemanticUnboundFactoryReceiverStaysSimpleName()
    {
        var callerTree = ParseText("""
            namespace Spending.Application;
            public sealed class Handler
            {
                public void Handle(IDomainEventCollector collector)
                {
                    collector.Collect(LoanBorrowedIntegrationEvent.From("loan-1"));
                }
            }
            """);
        var compilation = CSharpCompilation.Create(
            "Tests",
            [callerTree],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)]);
        var semanticModel = compilation.GetSemanticModel(callerTree);

        Assert.Equal(
            [new EventProducer("LoanBorrowedIntegrationEvent", "LoanBorrowedIntegrationEvent", 6, "collect")],
            EventProducers.Of(callerTree, semanticModel));
    }

    /// <summary>An uncalled static factory definition produces nothing.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void UncalledFactoryDefinitionProducesNothing()
    {
        var tree = ParseText("""
            namespace Spending.Domain;
            public static class Erasure
            {
                public static ExpenseErasedDomainEvent Create() => new ExpenseErasedDomainEvent();
            }
            """);

        Assert.Empty(EventProducers.Of(tree));
    }

    /// <summary>A handler in a test project is exempt.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void TestProjectHandlerIsExempt()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithHandler(temp.Path, "module-event", null, "LoanBorrowedModuleEvent");
        var file = Path.Combine(temp.Path, "App.Tests", "NotifyOnBorrowedHandler.cs");
        model.Code.Reactions[0] = model.Code.Reactions[0] with { File = file };

        Assert.DoesNotContain("event-producer-missing", TestModel.Codes(model));
    }

    /// <summary>An event produced by a translator passes.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void TranslatedEventPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithHandler(temp.Path, "module-event", null, "LoanBorrowedModuleEvent");
        AddProducer(temp.Path, model, "LoanBorrowedModuleEvent", "translator");

        Assert.DoesNotContain("event-producer-missing", TestModel.Codes(model));
    }

    /// <summary>An event produced by harvesting passes.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void HarvestedEventPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithHandler(temp.Path, "module-event", null, "LoanBorrowedModuleEvent");
        AddProducer(temp.Path, model, "LoanBorrowedModuleEvent", "harvest");

        Assert.DoesNotContain("event-producer-missing", TestModel.Codes(model));
    }

    /// <summary>An event produced by a collector passes.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void CollectedEventPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithHandler(temp.Path, "module-event", null, "LoanBorrowedModuleEvent");
        AddProducer(temp.Path, model, "LoanBorrowedModuleEvent", "collect");

        Assert.DoesNotContain("event-producer-missing", TestModel.Codes(model));
    }

    /// <summary>An event produced through the outbox passes.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void OutboxEventPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithHandler(temp.Path, "integration-event", "send", "LoanBorrowedIntegrationEvent");
        AddProducer(temp.Path, model, "LoanBorrowedIntegrationEvent", "outbox");

        Assert.DoesNotContain("event-producer-missing", TestModel.Codes(model));
    }

    /// <summary>An event produced by a host bridge handler passes.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void BridgedEventPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithHandler(temp.Path, "integration-event", "send", "LoanBorrowedIntegrationEvent");
        AddProducer(temp.Path, model, "LoanBorrowedIntegrationEvent", "bridge");

        Assert.DoesNotContain("event-producer-missing", TestModel.Codes(model));
    }

    /// <summary>An event staged by an outbox decision passes.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void DecidedEventPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithHandler(temp.Path, "module-event", null, "LoanBorrowedModuleEvent");
        model.Code.OutboxDecisions.Add(new CodeOutboxDecision(
            "LoanBorrowedModuleEvent", Path.Combine(temp.Path, "OutboxComposition.cs"), 5, Ignored: false));

        Assert.DoesNotContain("event-producer-missing", TestModel.Codes(model));
    }

    /// <summary>Parses one source snippet for the producer tests.</summary>
    /// <param name="code">The source text to parse.</param>
    /// <returns>The parsed syntax tree.</returns>
    static SyntaxTree ParseText(string code) =>
        CSharpSyntaxTree.ParseText(code, cancellationToken: TestContext.Current.CancellationToken);

    /// <summary>Adds one marked integration event class for the published loan-borrowed record.</summary>
    /// <param name="model">The project model the class adds to.</param>
    /// <param name="file">The class file path.</param>
    /// <param name="qualified">The qualified class name.</param>
    /// <param name="inTests">Whether the class sits in a test project.</param>
    static void AddIntegrationElement(ProjectModel model, string file, string qualified, bool inTests = false)
    {
        var simple = qualified[(qualified.LastIndexOf('.') + 1)..];
        model.Code.Elements.Add(new MarkedElement(
            CodeKind.Technical, simple, null, file, 3,
            [new CodeMark("integration-event/lending.loan-borrowed", MarkStyle.Xml, MarkVerb.Implements, file, 3)],
            inTests, null, qualified));
    }

    /// <summary>A model with one published integration event record.</summary>
    /// <param name="root">The consumer root folder holding the record file.</param>
    /// <param name="eventType">The published event name the record advertises.</param>
    /// <param name="direction">The integration event direction the record declares.</param>
    /// <returns>The project model holding the record.</returns>
    static ProjectModel ModelWithPublishedEvent(string root, string eventType, string direction = "send") =>
        TestModel.Model(
            TestModel.Config(root),
            TestModel.Record("integration-event", "integration-event/lending.loan-borrowed", Path.Combine(root, "borrowed.yaml"), "{\"status\": \"reviewed\", \"meaning\": \"A copy was lent.\", \"direction\": \"" + direction + "\", \"eventType\": \"" + eventType + "\", \"fields\": []}"));

    /// <summary>Adds one producer row for the given event type.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <param name="model">The project model the producer adds to.</param>
    /// <param name="eventType">The simple produced event type name.</param>
    /// <param name="kind">The producing shape.</param>
    static void AddProducer(string root, ProjectModel model, string eventType, string kind)
    {
        model.Code.EventProducers.Add(new CodeEventProducer(
            eventType,
            "Lending.Events." + eventType,
            Path.Combine(root, "Producer.cs"),
            9,
            kind));
    }

    /// <summary>A model with one reaction, its one event record, and one marked handler subscribed to the given event type.</summary>
    /// <param name="root">The consumer root folder holding the record files.</param>
    /// <param name="type">The event record type: module-event or integration-event.</param>
    /// <param name="direction">The integration event direction, or null for a module event.</param>
    /// <param name="eventType">The simple name of the event type the handler subscribes to.</param>
    /// <returns>The project model holding the records and the scanned handler.</returns>
    static ProjectModel ModelWithHandler(string root, string type, string? direction, string eventType)
    {
        var eventId = type + "/lending.loan-borrowed";
        var directionField = direction is null ? "" : ", \"direction\": \"" + direction + "\"";
        var model = TestModel.Model(
            TestModel.Config(root),
            TestModel.Record("reaction", "reaction/lending.notify-reader-on-borrow", Path.Combine(root, "notify.yaml"), """{"status": "reviewed", "triggeredBy": [""" + "\"" + eventId + "\"" + """], "effects": [{"runs": "use-case/lending.notify-overdue", "timing": "async"}]}"""),
            TestModel.Record(type, eventId, Path.Combine(root, "borrowed.yaml"), "{\"status\": \"reviewed\", \"meaning\": \"A copy was lent.\"" + directionField + ", \"fields\": []}"));

        var file = Path.Combine(root, "NotifyOnBorrowedHandler.cs");
        model.Code.Reactions.Add(new CodeReaction(
            "NotifyOnBorrowedHandler", file, 5, null, "reaction/lending.notify-reader-on-borrow",
            EventType: eventType,
            QualifiedEventType: "Lending.Events." + eventType,
            HandlerName: "Lending.NotifyOnBorrowedHandler"));

        return model;
    }
}
