using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Tests.Support;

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

    /// <summary>An unresolved subscription reports nothing.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void UnresolvedSubscriptionReportsNothing()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithHandler(temp.Path, "module-event", null, "LoanBorrowedModuleEvent");
        model.Code.Reactions[0] = model.Code.Reactions[0] with { RecordId = null };

        Assert.DoesNotContain("event-producer-missing", TestModel.Codes(model));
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
