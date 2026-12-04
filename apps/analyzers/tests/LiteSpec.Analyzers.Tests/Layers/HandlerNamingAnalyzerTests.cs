using LiteSpec.Analyzers.Rules.Layers.Naming;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers;

/// <summary>Tests for LS2005, handler command and query suffixes.</summary>
public sealed class HandlerNamingAnalyzerTests
{
    /// <summary>LS2005 reports a command handler without its suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2005 reports a command handler without its suffix")]
    public Task ReportsACommandHandlerWithoutItsSuffix() =>
        Verify.AnalyzerAsync<HandlerNamingAnalyzer>("""
            namespace Shop.Orders;

            public interface ICommandHandler<TCommand, TResult> { }

            public sealed record PlaceOrderCommand(int Quantity);

            internal sealed class {|LS2005:PlaceOrderUseCase|} : ICommandHandler<PlaceOrderCommand, int>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2005 reports a query handler without its suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2005 reports a query handler without its suffix")]
    public Task ReportsAQueryHandlerWithoutItsSuffix() =>
        Verify.AnalyzerAsync<HandlerNamingAnalyzer>("""
            namespace Shop.Orders;

            public interface IQueryHandler<TQuery, TResult> { }

            public sealed record GetOrderQuery(int OrderId);

            internal sealed class {|LS2005:GetOrderReader|} : IQueryHandler<GetOrderQuery, int>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2005 accepts handlers with their full suffixes.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2005 accepts handlers with their full suffixes")]
    public Task AcceptsHandlersWithFullSuffixes() =>
        Verify.AnalyzerAsync<HandlerNamingAnalyzer>("""
            namespace Shop.Orders;

            public interface ICommandHandler<TCommand, TResult> { }

            public interface IQueryHandler<TQuery, TResult> { }

            public sealed record PlaceOrderCommand(int Quantity);

            public sealed record GetOrderQuery(int OrderId);

            internal sealed class PlaceOrderCommandHandler : ICommandHandler<PlaceOrderCommand, int>
            {
            }

            internal sealed class GetOrderQueryHandler : IQueryHandler<GetOrderQuery, int>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2005 reports a reaction without the event handler suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2005 reports a reaction without the event handler suffix")]
    public Task ReportsAReactionWithoutTheEventHandlerSuffix() =>
        Verify.AnalyzerAsync<HandlerNamingAnalyzer>("""
            namespace Shop.Orders;

            public interface IEventHandler<TEvent> { }

            public sealed record OrderPlacedEvent(int OrderId);

            internal sealed class {|LS2005:NotifySubscribersOnOrderPlacedHandler|} : IEventHandler<OrderPlacedEvent>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2005 accepts a reaction with the event handler suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2005 accepts a reaction with the event handler suffix")]
    public Task AcceptsAReactionWithTheEventHandlerSuffix() =>
        Verify.AnalyzerAsync<HandlerNamingAnalyzer>("""
            namespace Shop.Orders;

            public interface IEventHandler<TEvent> { }

            public sealed record OrderPlacedEvent(int OrderId);

            internal sealed class NotifySubscribersOnOrderPlacedEventHandler : IEventHandler<OrderPlacedEvent>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2005 ignores a projection that implements the event handler contract.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2005 ignores a projection that implements the event handler contract")]
    public Task IgnoresAProjectionThatImplementsTheEventHandlerContract() =>
        Verify.AnalyzerAsync<HandlerNamingAnalyzer>("""
            namespace Shop.Orders;

            public interface IEventHandler<TEvent> { }

            public sealed record OrderPlacedEvent(int OrderId);

            internal sealed class ReimbursedExpenseOnOrderPlacedProjection : IEventHandler<OrderPlacedEvent>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2005 ignores a Handler name that implements neither contract.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2005 ignores a Handler name that implements neither contract")]
    public Task IgnoresABareHandlerName() =>
        Verify.AnalyzerAsync<HandlerNamingAnalyzer>("""
            namespace Shop.Orders;

            internal sealed class NotifySubscribersOnPostPublishedHandler
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2005 ignores an interface extending a handler contract.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2005 ignores an interface extending a handler contract")]
    public Task IgnoresAnInterface() =>
        Verify.AnalyzerAsync<HandlerNamingAnalyzer>("""
            namespace Shop.Orders;

            public interface ICommandHandler<TCommand, TResult> { }

            public interface IPlaceOrder : ICommandHandler<int, int>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2005 ignores a handler outside Application and Infrastructure.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2005 ignores a handler outside Application and Infrastructure")]
    public Task IgnoresHandlerOutsideItsLayers() =>
        Verify.AnalyzerAsync<HandlerNamingAnalyzer>("""
            namespace Shop.Orders;

            public interface ICommandHandler<TCommand, TResult> { }

            public sealed record PlaceOrderCommand(int Quantity);

            public sealed class PlaceOrderUseCase : ICommandHandler<PlaceOrderCommand, int>
            {
            }
            """, path: "Shop.Spending/Domain/Source.cs");

}
