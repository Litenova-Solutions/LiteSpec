using LiteSpec.Analyzers.Rules.Layers.Naming;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers;

/// <summary>Tests for LS2007, reaction and job names.</summary>
public sealed class AutomationNamingAnalyzerTests
{
    /// <summary>LS2007 reports a reaction without a reaction name.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2007 reports a reaction without a reaction name")]
    public Task ReportsAReactionWithoutAReactionName() =>
        Verify.AnalyzerAsync<AutomationNamingAnalyzer>("""
            namespace Shop.Orders;

            public interface IEventHandler<TEvent> { }

            public sealed record OrderPlacedEvent(int OrderId);

            internal sealed class {|LS2007:SubscriberNotifier|} : IEventHandler<OrderPlacedEvent>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2007 accepts the On event handler shape.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2007 accepts the On event handler shape")]
    public Task AcceptsTheOnEventHandlerShape() =>
        Verify.AnalyzerAsync<AutomationNamingAnalyzer>("""
            namespace Shop.Orders;

            public interface IEventHandler<TEvent> { }

            public sealed record OrderPlacedEvent(int OrderId);

            internal sealed class NotifySubscribersOnOrderPlacedEventHandler : IEventHandler<OrderPlacedEvent>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2007 accepts a handler for an I-prefixed integration event named for the Integration kind.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2007 accepts a handler for an IIntegrationEvent named OnIntegration")]
    public Task AcceptsAHandlerForAnIIntegrationEvent() =>
        Verify.AnalyzerAsync<AutomationNamingAnalyzer>("""
            namespace Shop.Orders;

            public interface IEventHandler<TEvent> { }

            public interface IIntegrationEvent { }

            internal sealed class PublishToTransportOnIntegrationEventHandler : IEventHandler<IIntegrationEvent>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2007 accepts a handler for an I-prefixed domain event named for the Domain kind.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2007 accepts a handler for an IDomainEvent named OnDomain")]
    public Task AcceptsAHandlerForAnIDomainEvent() =>
        Verify.AnalyzerAsync<AutomationNamingAnalyzer>("""
            namespace Shop.Orders;

            public interface IEventHandler<TEvent> { }

            public interface IDomainEvent { }

            internal sealed class NotifySubscribersOnDomainEventHandler : IEventHandler<IDomainEvent>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2007 accepts a reaction whose action verb contains On when the trailing On names the fact.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2007 accepts a reaction whose action verb contains On")]
    public Task AcceptsAReactionWhoseActionVerbContainsOn() =>
        Verify.AnalyzerAsync<AutomationNamingAnalyzer>("""
            namespace Shop.Orders;

            public interface IEventHandler<TEvent> { }

            public sealed record LoanBorrowedEvent(int LoanId);

            internal sealed class ConfirmOnboardingOnLoanBorrowedEventHandler : IEventHandler<LoanBorrowedEvent>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2007 reports a reaction whose handler lacks the event handler suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2007 reports a reaction whose handler lacks the event handler suffix")]
    public Task ReportsAReactionWhoseHandlerLacksTheEventHandlerSuffix() =>
        Verify.AnalyzerAsync<AutomationNamingAnalyzer>("""
            namespace Shop.Orders;

            public interface IEventHandler<TEvent> { }

            public sealed record OrderPlacedEvent(int OrderId);

            internal sealed class {|LS2007:NotifySubscribersOnOrderPlacedHandler|} : IEventHandler<OrderPlacedEvent>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2007 reports a reaction whose event handler names no event.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2007 reports a reaction whose event handler names no event")]
    public Task ReportsAReactionWhoseEventHandlerNamesNoEvent() =>
        Verify.AnalyzerAsync<AutomationNamingAnalyzer>("""
            namespace Shop.Orders;

            public interface IEventHandler<TEvent> { }

            public sealed record OrderPlacedEvent(int OrderId);

            internal sealed class {|LS2007:SubscriberEventHandler|} : IEventHandler<OrderPlacedEvent>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2007 reports a reaction without a reaction name on either contract.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2007 reports a reaction without a reaction name on either contract")]
    public Task ReportsAReactionWithoutAReactionNameOnEitherContract() =>
        Verify.AnalyzerAsync<AutomationNamingAnalyzer>("""
            namespace Shop.Orders;

            public interface IDomainEventReaction { }

            internal sealed class {|LS2007:OrderPlacedNotifier|} : IDomainEventReaction
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2007 accepts the On event handler shape on either contract.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2007 accepts the On event handler shape on either contract")]
    public Task AcceptsTheOnEventHandlerShapeOnEitherContract() =>
        Verify.AnalyzerAsync<AutomationNamingAnalyzer>("""
            namespace Shop.Orders;

            public interface IDomainEventReaction { }

            internal sealed class NotifySubscribersOnOrderPlacedEventHandler : IDomainEventReaction
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2007 reports a job without a job name.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2007 reports a job without a job name")]
    public Task ReportsAJobWithoutAJobName() =>
        Verify.AnalyzerAsync<AutomationNamingAnalyzer>("""
            namespace Shop.Orders;

            public abstract class BackgroundService { }

            internal sealed class {|LS2007:ReminderLoop|} : BackgroundService
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2007 reports a job without a job name in Worker.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2007 reports a job without a job name in Worker")]
    public Task ReportsAJobWithoutAJobNameInWorker() =>
        Verify.AnalyzerAsync<AutomationNamingAnalyzer>("""
            namespace Shop.Orders;

            public abstract class BackgroundService { }

            internal sealed class {|LS2007:ReminderLoop|} : BackgroundService
            {
            }
            """, assemblyName: "Shop.Worker");

    /// <summary>LS2007 ignores a bare hosted service without a job name.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2007 ignores a bare hosted service without a job name")]
    public Task IgnoresABareHostedServiceWithoutAJobName() =>
        Verify.AnalyzerAsync<AutomationNamingAnalyzer>("""
            namespace Shop.Orders;

            public interface IHostedService { }

            internal sealed class ReminderLoop : IHostedService
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2007 ignores a one-shot startup hook.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2007 ignores a one-shot startup hook")]
    public Task IgnoresAOneShotStartupHook() =>
        Verify.AnalyzerAsync<AutomationNamingAnalyzer>("""
            using System.Threading;
            using System.Threading.Tasks;

            namespace Shop.Orders;

            public interface IHostedService
            {
                Task StartAsync(CancellationToken cancellationToken);
                Task StopAsync(CancellationToken cancellationToken);
            }

            internal sealed class DemoTopology : IHostedService
            {
                public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

                public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
            }
            """, path: "Shop.Spending/Infrastructure/Source.cs");

    /// <summary>LS2007 accepts a job named Job.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2007 accepts a job named Job")]
    public Task AcceptsAJobNamedJob() =>
        Verify.AnalyzerAsync<AutomationNamingAnalyzer>("""
            namespace Shop.Orders;

            public abstract class BackgroundService { }

            internal sealed class ReminderJob : BackgroundService
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2007 ignores a class that is neither reaction nor job.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2007 ignores a class that is neither reaction nor job")]
    public Task IgnoresAnOrdinaryClass() =>
        Verify.AnalyzerAsync<AutomationNamingAnalyzer>("""
            namespace Shop.Orders;

            internal sealed class ReminderLoop
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2007 ignores a reaction outside Application and Infrastructure.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2007 ignores a reaction outside Application and Infrastructure")]
    public Task IgnoresAReactionOutsideItsLayers() =>
        Verify.AnalyzerAsync<AutomationNamingAnalyzer>("""
            namespace Shop.Orders;

            public interface IEventHandler<TEvent> { }

            public sealed record OrderPlacedEvent(int OrderId);

            public sealed class SubscriberNotifier : IEventHandler<OrderPlacedEvent>
            {
            }
            """, path: "Shop.Spending/Domain/Source.cs");


    /// <summary>LS2007 accepts a read-model projection filed in a module ReadModels folder, whatever its name.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2007 accepts a read-model projection filed in a module ReadModels folder")]
    public Task AcceptsAReadModelProjectionInAReadModelsFolder() =>
        Verify.AnalyzerAsync<AutomationNamingAnalyzer>(
            [
                ("Claimwick.Modules/Reporting/Application/ReadModels/ReimbursedExpenses/ReimbursedExpenseProjector.cs", """
                    namespace Claimwick.Reporting.ReadModels.ReimbursedExpenses;

                    public interface IEventHandler<TEvent> { }

                    public sealed record ExpenseReimbursedEvent(int ExpenseId);

                    internal sealed class ReimbursedExpenseProjector : IEventHandler<ExpenseReimbursedEvent>
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2007 accepts a projection named {ReadModel}On{Fact}Projection outside a ReadModels folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2007 accepts a projection named for its read model and fact")]
    public Task AcceptsAProjectionNamedForItsReadModelAndFact() =>
        Verify.AnalyzerAsync<AutomationNamingAnalyzer>(
            [
                ("Claimwick.Modules/Reporting/Application/ReimbursedExpenseOnExpenseReimbursedProjection.cs", """
                    namespace Claimwick.Reporting;

                    public interface IEventHandler<TEvent> { }

                    public sealed record ExpenseReimbursedEvent(int ExpenseId);

                    internal sealed class ReimbursedExpenseOnExpenseReimbursedProjection : IEventHandler<ExpenseReimbursedEvent>
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");
}
