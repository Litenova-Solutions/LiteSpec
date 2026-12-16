using System;
using LiteSpec.Model.Roslyn;

namespace LiteSpec.Model.Tests.Roslyn;

/// <summary>Tests for the shared event-producer extraction the CLI reader calls.</summary>
public sealed class EventProducersTests
{
    /// <summary>A RaiseDomainEvent construction is produced in the enclosing namespace.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact(DisplayName = "A RaiseDomainEvent construction is produced in the enclosing namespace")]
    public void RaiseCallProducesEvent()
    {
        var tree = TestTrees.Parse("""
            namespace Spending.Domain;
            public sealed class Expense
            {
                public void Submit()
                {
                    RaiseDomainEvent(new ExpenseSubmittedEvent());
                }
            }
            """);

        Assert.Equal(
            [new EventProducer("ExpenseSubmittedEvent", "Spending.Domain.ExpenseSubmittedEvent", 6, "raise")],
            EventProducers.Of(tree));
    }

    /// <summary>A using alias resolves to the qualified name it stands for.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact(DisplayName = "A using alias resolves to the qualified name it stands for")]
    public void AliasResolvesToQualifiedName()
    {
        var tree = TestTrees.Parse("""
            using Borrowed = Spending.Events.LoanBorrowedModuleEvent;
            namespace Spending.Domain;
            public sealed class Loan
            {
                public void Borrow()
                {
                    RaiseDomainEvent(new Borrowed());
                }
            }
            """);

        Assert.Equal(
            [new EventProducer("LoanBorrowedModuleEvent", "Spending.Events.LoanBorrowedModuleEvent", 7, "raise")],
            EventProducers.Of(tree));
    }

    /// <summary>A fully qualified construction keeps its written qualification.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact(DisplayName = "A fully qualified construction keeps its written qualification")]
    public void QualifiedConstructionKeepsWrittenName()
    {
        var tree = TestTrees.Parse("""
            public sealed class Loan
            {
                public void Return()
                {
                    RaiseDomainEvent(new Spending.Events.LoanReturnedDomainEvent());
                }
            }
            """);

        Assert.Equal(
            [new EventProducer("LoanReturnedDomainEvent", "Spending.Events.LoanReturnedDomainEvent", 5, "raise")],
            EventProducers.Of(tree));
    }

    /// <summary>A translator yields its module event as produced.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact(DisplayName = "A translator yields its module event as produced")]
    public void TranslatorYieldProducesEvent()
    {
        var tree = TestTrees.Parse("""
            namespace Spending.Outbox;
            public sealed class ExpenseSubmittedTranslator : IDomainEventTranslator<ExpenseSubmittedEvent>
            {
                public System.Collections.Generic.IEnumerable<object> Translate(ExpenseSubmittedEvent submitted)
                {
                    yield return new ExpenseSubmittedModuleEvent();
                }
            }
            """);

        Assert.Equal(
            [new EventProducer("ExpenseSubmittedModuleEvent", "Spending.Outbox.ExpenseSubmittedModuleEvent", 6, "translator")],
            EventProducers.Of(tree));
    }

    /// <summary>A translator collection expression produces each constructed event.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact(DisplayName = "A translator collection expression produces each constructed event")]
    public void TranslatorCollectionProducesEvents()
    {
        var tree = TestTrees.Parse("""
            namespace Spending.Outbox;
            public sealed class ExpenseTranslator : IDomainEventTranslator<ExpenseSubmittedEvent>
            {
                public object[] Translate(ExpenseSubmittedEvent submitted) => [new SubmittedModuleEvent(), new SubmittedIntegrationEvent()];
            }
            """);

        Assert.Equal(
            [
                new EventProducer("SubmittedModuleEvent", "Spending.Outbox.SubmittedModuleEvent", 4, "translator"),
                new EventProducer("SubmittedIntegrationEvent", "Spending.Outbox.SubmittedIntegrationEvent", 4, "translator"),
            ],
            EventProducers.Of(tree));
    }

    /// <summary>A TranslateDomainEvent call produces the event its translation stages, not the domain event it consumes.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact(DisplayName = "A TranslateDomainEvent call produces the staged event only")]
    public void TranslateCallProducesStagedEvent()
    {
        var tree = TestTrees.Parse("""
            namespace Spending.Outbox;
            public static class Composition
            {
                public static void Register(OutboxBuilder outbox)
                {
                    outbox.TranslateDomainEvent<ExpenseSubmittedEvent>(translate => translate.To<ExpenseSubmittedModuleEvent>());
                }
            }
            """);

        Assert.Equal(
            [new EventProducer("ExpenseSubmittedModuleEvent", "Spending.Outbox.ExpenseSubmittedModuleEvent", 6, "translate")],
            EventProducers.Of(tree));
    }

    /// <summary>A StageDomainEvent call produces its type argument.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact(DisplayName = "A StageDomainEvent call produces its type argument")]
    public void StageCallProducesEvent()
    {
        var tree = TestTrees.Parse("""
            namespace Spending.Outbox;
            public static class Composition
            {
                public static void Register(OutboxBuilder outbox)
                {
                    outbox.StageDomainEvent<ExpenseSubmittedModuleEvent>();
                }
            }
            """);

        Assert.Equal(
            [new EventProducer("ExpenseSubmittedModuleEvent", "Spending.Outbox.ExpenseSubmittedModuleEvent", 6, "stage")],
            EventProducers.Of(tree));
    }

    /// <summary>Harvest and collected staging calls produce the events they carry.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact(DisplayName = "Harvest and collected staging calls produce the events they carry")]
    public void HarvestCallsProduceEvents()
    {
        var tree = TestTrees.Parse("""
            namespace Spending.Outbox;
            public static class Composition
            {
                public static void Register(OutboxBuilder outbox)
                {
                    outbox.HarvestDomainEvents(new ExpenseSubmittedDomainEvent());
                    outbox.StageCollectedEvents(new ExpenseCollectedDomainEvent());
                }
            }
            """);

        Assert.Equal(
            [
                new EventProducer("ExpenseSubmittedDomainEvent", "Spending.Outbox.ExpenseSubmittedDomainEvent", 6, "harvest"),
                new EventProducer("ExpenseCollectedDomainEvent", "Spending.Outbox.ExpenseCollectedDomainEvent", 7, "harvest"),
            ],
            EventProducers.Of(tree));
    }

    /// <summary>A collector call produces the event it takes.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact(DisplayName = "A collector call produces the event it takes")]
    public void CollectCallProducesEvent()
    {
        var tree = TestTrees.Parse("""
            namespace Spending.Outbox;
            public sealed class Handler
            {
                public void Handle(IDomainEventCollector collector)
                {
                    collector.Collect(new ExpenseCollectedEvent());
                }
            }
            """);

        Assert.Equal(
            [new EventProducer("ExpenseCollectedEvent", "Spending.Outbox.ExpenseCollectedEvent", 6, "collect")],
            EventProducers.Of(tree));
    }

    /// <summary>Outbox publish calls produce each constructed and generic event they carry.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact(DisplayName = "Outbox publish calls produce each carried event")]
    public void OutboxCallsProduceEvents()
    {
        var tree = TestTrees.Parse("""
            namespace Spending.Outbox;
            public sealed class Handler
            {
                public async System.Threading.Tasks.Task Handle(IOutbox outbox)
                {
                    await outbox.PublishAsync(new ExpenseSubmittedIntegrationEvent());
                    await outbox.EnqueueAsync<ExpenseQueuedIntegrationEvent>(new ExpenseQueuedIntegrationEvent());
                }
            }
            """);

        Assert.Equal(
            [
                new EventProducer("ExpenseSubmittedIntegrationEvent", "Spending.Outbox.ExpenseSubmittedIntegrationEvent", 6, "outbox"),
                new EventProducer("ExpenseQueuedIntegrationEvent", "Spending.Outbox.ExpenseQueuedIntegrationEvent", 7, "outbox"),
            ],
            EventProducers.Of(tree));
    }

    /// <summary>A host bridge handler produces each event it constructs.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact(DisplayName = "A host bridge handler produces each constructed event")]
    public void BridgeHandlerProducesEvents()
    {
        var tree = TestTrees.Parse("""
            namespace Host.Bridges;
            public sealed class BridgeLoanHandler
            {
                public void Handle()
                {
                    var borrowed = new LoanBorrowedIntegrationEvent();
                }
            }
            """);

        Assert.Equal(
            [new EventProducer("LoanBorrowedIntegrationEvent", "Host.Bridges.LoanBorrowedIntegrationEvent", 6, "bridge")],
            EventProducers.Of(tree));
    }

    /// <summary>A static factory returning a new event produces that event.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact(DisplayName = "A static factory returning a new event produces that event")]
    public void StaticFactoryProducesEvent()
    {
        var tree = TestTrees.Parse("""
            namespace Spending.Domain;
            public static class Erasure
            {
                public static ExpenseErasedDomainEvent Create() => new ExpenseErasedDomainEvent();
            }
            """);

        Assert.Equal(
            [new EventProducer("ExpenseErasedDomainEvent", "Spending.Domain.ExpenseErasedDomainEvent", 4, "raise")],
            EventProducers.Of(tree));
    }

    /// <summary>An IgnoreDomainEvent call produces nothing.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact(DisplayName = "An IgnoreDomainEvent call produces nothing")]
    public void IgnoreCallProducesNothing()
    {
        var tree = TestTrees.Parse("""
            namespace Spending.Outbox;
            public static class Composition
            {
                public static void Register(OutboxBuilder outbox)
                {
                    outbox.IgnoreDomainEvent<ExpenseApprovedEvent>();
                }
            }
            """);

        Assert.Empty(EventProducers.Of(tree));
    }
}
