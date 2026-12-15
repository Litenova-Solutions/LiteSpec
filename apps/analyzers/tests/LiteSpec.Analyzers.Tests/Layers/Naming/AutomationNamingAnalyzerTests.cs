using LiteSpec.Analyzers.Rules.Layers.Naming;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Naming;

/// <summary>Tests for LS2007, reaction and job names.</summary>
public sealed class AutomationNamingAnalyzerTests
{
    /// <summary>LS2007 accepts a reaction whose fact matches the handled event stem.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2007 accepts a reaction whose fact matches the handled event stem")]
    public Task AcceptsAReactionWhoseFactMatchesTheHandledEventStem() =>
        Verify.AnalyzerAsync<AutomationNamingAnalyzer>("""
            namespace Shop.Orders;

            public interface IEventHandler<TEvent> { }

            public sealed record OrderPlacedDomainEvent(int OrderId);

            internal sealed class NotifySubscribersOnOrderPlacedEventHandler : IEventHandler<OrderPlacedDomainEvent>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2007 reports a reaction whose fact does not match the handled event stem.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2007 reports a reaction whose fact does not match the handled event stem")]
    public Task ReportsAReactionWhoseFactDoesNotMatchTheHandledEventStem() =>
        Verify.AnalyzerAsync<AutomationNamingAnalyzer>("""
            namespace Shop.Orders;

            public interface IEventHandler<TEvent> { }

            public sealed record OrderPlacedEvent(int OrderId);

            internal sealed class {|LS2007:NotifySubscribersOnOrderShippedEventHandler|} : IEventHandler<OrderPlacedEvent>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2007 reports a job named Worker.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2007 reports a job named Worker")]
    public Task ReportsAJobNamedWorker() =>
        Verify.AnalyzerAsync<AutomationNamingAnalyzer>("""
            namespace Shop.Orders;

            public abstract class BackgroundService { }

            internal sealed class {|LS2007:ReminderWorker|} : BackgroundService
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2007 reports a job whose name carries Recurring.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2007 reports a job whose name carries Recurring")]
    public Task ReportsAJobWhoseNameCarriesRecurring() =>
        Verify.AnalyzerAsync<AutomationNamingAnalyzer>("""
            namespace Shop.Orders;

            public abstract class BackgroundService { }

            internal sealed class {|LS2007:RecurringReminderSender|} : BackgroundService
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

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
}
