using LiteSpec.Analyzers.Rules.Tests;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Tests;

/// <summary>Tests for LS4003, one proved act in a scenario When phase.</summary>
public sealed class SingleProvedActAnalyzerTests
{
    /// <summary>LS4003 reports a When phase that sends two commands.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4003 reports a When phase that sends two commands")]
    public Task ReportsAWhenPhaseThatSendsTwoCommands() =>
        Verify.AnalyzerAsync<SingleProvedActAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed record PlaceOrderCommand(string OrderId);

            public sealed class Sender
            {
                public Task SendAsync(object command) => Task.CompletedTask;
            }

            public sealed class ScenarioContext
            {
                public Task When(Func<Task> act) => act();
            }

            public sealed class PlaceOrderScenarios
            {
                private readonly Sender _sender = new();

                [Fact]
                public async Task Placing_a_draft_order_succeeds()
                {
                    var context = new ScenarioContext();
                    await context.{|LS4003:When|}(async () =>
                    {
                        await _sender.SendAsync(new PlaceOrderCommand("order-1"));
                        await _sender.SendAsync(new PlaceOrderCommand("order-2"));
                    });
                }
            }
            """, assemblyName: "Shop.Orders.Tests");

    /// <summary>LS4003 reports a When scope that sends a command and runs a query.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4003 reports a When scope that sends a command and runs a query")]
    public Task ReportsAWhenScopeThatSendsACommandAndRunsAQuery() =>
        Verify.AnalyzerAsync<SingleProvedActAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed record PlaceOrderCommand(string OrderId);

            public sealed record OrderStatusQuery(string OrderId);

            public sealed class Sender
            {
                public Task SendAsync(object command) => Task.CompletedTask;

                public Task QueryAsync(object query) => Task.CompletedTask;
            }

            public sealed class WhenScope
            {
                public Sender Sender { get; } = new Sender();
            }

            public sealed class ScenarioContext
            {
                public Task When(Func<WhenScope, Task> act) => act(new WhenScope());
            }

            public sealed class PlaceOrderScenarios
            {
                [Fact]
                public async Task Placing_a_draft_order_succeeds()
                {
                    var context = new ScenarioContext();
                    await context.{|LS4003:When|}(async when =>
                    {
                        await when.Sender.SendAsync(new PlaceOrderCommand("order-1"));
                        await when.Sender.QueryAsync(new OrderStatusQuery("order-1"));
                    });
                }
            }
            """, assemblyName: "Shop.Orders.Tests");

    /// <summary>LS4003 reports a When phase that calls the synchronous Send and Query forms.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4003 reports a When phase that calls the synchronous Send and Query forms")]
    public Task ReportsAWhenPhaseThatCallsTheSynchronousSendAndQueryForms() =>
        Verify.AnalyzerAsync<SingleProvedActAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed record PlaceOrderCommand(string OrderId);

            public sealed class Sender
            {
                public void Send(object command) { }

                public object Query(object query) => new object();
            }

            public sealed class ScenarioContext
            {
                public Task When(Func<Task> act) => act();
            }

            public sealed class PlaceOrderScenarios
            {
                private readonly Sender _sender = new();

                [Fact]
                public async Task Placing_a_draft_order_succeeds()
                {
                    var context = new ScenarioContext();
                    await context.{|LS4003:When|}(() =>
                    {
                        _sender.Send(new PlaceOrderCommand("order-1"));
                        _sender.Query(new PlaceOrderCommand("order-1"));
                        return Task.CompletedTask;
                    });
                }
            }
            """, assemblyName: "Shop.Orders.Tests");

    /// <summary>LS4003 reports a When phase that executes three proved acts as one violation.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4003 reports a When phase that executes three proved acts as one violation")]
    public Task ReportsAWhenPhaseThatExecutesThreeProvedActsAsOneViolation() =>
        Verify.AnalyzerAsync<SingleProvedActAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed record PlaceOrderCommand(string OrderId);

            public sealed class Sender
            {
                public Task SendAsync(object command) => Task.CompletedTask;

                public Task TrySendAsync(object command) => Task.CompletedTask;

                public Task TryQueryAsync(object query) => Task.CompletedTask;
            }

            public sealed class ScenarioContext
            {
                public Task When(Func<Task> act) => act();
            }

            public sealed class PlaceOrderScenarios
            {
                private readonly Sender _sender = new();

                [Fact]
                public async Task Placing_a_draft_order_succeeds()
                {
                    var context = new ScenarioContext();
                    await context.{|LS4003:When|}(async () =>
                    {
                        await _sender.TrySendAsync(new PlaceOrderCommand("order-1"));
                        await _sender.TryQueryAsync(new PlaceOrderCommand("order-1"));
                        await _sender.SendAsync(new PlaceOrderCommand("order-2"));
                    });
                }
            }
            """, assemblyName: "Shop.Orders.Tests");

    /// <summary>LS4003 accepts a When phase that sends one command.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4003 accepts a When phase that sends one command")]
    public Task AcceptsAWhenPhaseThatSendsOneCommand() =>
        Verify.AnalyzerAsync<SingleProvedActAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed record PlaceOrderCommand(string OrderId);

            public sealed class Sender
            {
                public Task SendAsync(object command) => Task.CompletedTask;
            }

            public sealed class ScenarioContext
            {
                public Task When(Func<Task> act) => act();
            }

            public sealed class PlaceOrderScenarios
            {
                private readonly Sender _sender = new();

                [Fact]
                public async Task Placing_a_draft_order_succeeds()
                {
                    var context = new ScenarioContext();
                    await context.When(async () =>
                    {
                        await _sender.SendAsync(new PlaceOrderCommand("order-1"));
                    });
                }
            }
            """, assemblyName: "Shop.Orders.Tests");

    /// <summary>LS4003 accepts one send in Given and one send in When.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4003 accepts one send in Given and one send in When")]
    public Task AcceptsOneSendInGivenAndOneSendInWhen() =>
        Verify.AnalyzerAsync<SingleProvedActAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed record PlaceOrderCommand(string OrderId);

            public sealed class Sender
            {
                public Task SendAsync(object command) => Task.CompletedTask;
            }

            public sealed class ScenarioContext
            {
                public Task Given(Func<Task> act) => act();

                public Task When(Func<Task> act) => act();
            }

            public sealed class PlaceOrderScenarios
            {
                private readonly Sender _sender = new();

                [Fact]
                public async Task Placing_a_draft_order_succeeds()
                {
                    var context = new ScenarioContext();
                    await context.Given(async () =>
                    {
                        await _sender.SendAsync(new PlaceOrderCommand("order-1"));
                    });
                    await context.When(async () =>
                    {
                        await _sender.SendAsync(new PlaceOrderCommand("order-2"));
                    });
                }
            }
            """, assemblyName: "Shop.Orders.Tests");

    /// <summary>LS4003 accepts one send in each of two When blocks.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4003 accepts one send in each of two When blocks")]
    public Task AcceptsOneSendInEachOfTwoWhenBlocks() =>
        Verify.AnalyzerAsync<SingleProvedActAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed record PlaceOrderCommand(string OrderId);

            public sealed class Sender
            {
                public Task SendAsync(object command) => Task.CompletedTask;
            }

            public sealed class ScenarioContext
            {
                public Task When(Func<Task> act) => act();
            }

            public sealed class PlaceOrderScenarios
            {
                private readonly Sender _sender = new();

                [Fact]
                public async Task Placing_a_draft_order_succeeds()
                {
                    var context = new ScenarioContext();
                    await context.When(async () =>
                    {
                        await _sender.SendAsync(new PlaceOrderCommand("order-1"));
                    });
                    await context.When(async () =>
                    {
                        await _sender.SendAsync(new PlaceOrderCommand("order-2"));
                    });
                }
            }
            """, assemblyName: "Shop.Orders.Tests");

    /// <summary>LS4003 accepts a When phase without a send or query.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4003 accepts a When phase without a send or query")]
    public Task AcceptsAWhenPhaseWithoutASendOrQuery() =>
        Verify.AnalyzerAsync<SingleProvedActAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class ScenarioContext
            {
                public Task When(Action act)
                {
                    act();
                    return Task.CompletedTask;
                }
            }

            public sealed class PlaceOrderScenarios
            {
                private bool _placed;

                [Fact]
                public async Task Placing_a_draft_order_succeeds()
                {
                    var context = new ScenarioContext();
                    await context.When(() => _placed = true);
                }
            }
            """, assemblyName: "Shop.Orders.Tests");

    /// <summary>LS4003 accepts a process saga When phase that sends two commands.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4003 accepts a process saga When phase that sends two commands")]
    public Task AcceptsAProcessSagaWhenPhaseThatSendsTwoCommands() =>
        Verify.AnalyzerAsync<SingleProvedActAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.AccountClosure.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed record CloseAccountCommand(string AccountId);

            public sealed class Sender
            {
                public Task SendAsync(object command) => Task.CompletedTask;
            }

            public sealed class ScenarioContext
            {
                public Task When(Func<Task> act) => act();
            }

            public sealed class CloseAccountScenarios
            {
                private readonly Sender _sender = new();

                [Fact]
                public async Task Closing_an_account_succeeds()
                {
                    var context = new ScenarioContext();
                    await context.When(async () =>
                    {
                        await _sender.SendAsync(new CloseAccountCommand("account-1"));
                        await _sender.SendAsync(new CloseAccountCommand("account-2"));
                    });
                }
            }
            """, assemblyName: "Shop.AccountClosure.Tests", path: "Shop.AccountClosure.Tests/Processes/Source.cs");

    /// <summary>LS4003 ignores a When phase outside test projects.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4003 ignores a When phase outside test projects")]
    public Task IgnoresAWhenPhaseOutsideTestProjects() =>
        Verify.AnalyzerAsync<SingleProvedActAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders;

            public sealed class FactAttribute : Attribute;

            public sealed record PlaceOrderCommand(string OrderId);

            public sealed class Sender
            {
                public Task SendAsync(object command) => Task.CompletedTask;
            }

            public sealed class ScenarioContext
            {
                public Task When(Func<Task> act) => act();
            }

            public sealed class PlaceOrderScenarios
            {
                private readonly Sender _sender = new();

                [Fact]
                public async Task Placing_a_draft_order_succeeds()
                {
                    var context = new ScenarioContext();
                    await context.When(async () =>
                    {
                        await _sender.SendAsync(new PlaceOrderCommand("order-1"));
                        await _sender.SendAsync(new PlaceOrderCommand("order-2"));
                    });
                }
            }
            """, assemblyName: "Shop.Orders", path: "Shop.Orders/Domain/Source.cs");

    /// <summary>LS4003 reports a named when argument that sends two commands.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4003 reports a named when argument that sends two commands")]
    public Task ReportsANamedWhenArgumentThatSendsTwoCommands() =>
        Verify.AnalyzerAsync<SingleProvedActAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed record PlaceOrderCommand(string OrderId);

            public sealed class Sender
            {
                public Task SendAsync(object command) => Task.CompletedTask;
            }

            public static class Scenario
            {
                public static Task Run(Func<Task> given, Func<Task> when, Func<Task> then) => when();
            }

            public sealed class PlaceOrderScenarios
            {
                private readonly Sender _sender = new();

                [Fact]
                public async Task Placing_a_draft_order_succeeds()
                {
                    await Scenario.Run(
                        given: () => Task.CompletedTask,
                        {|LS4003:when|}: async () =>
                        {
                            await _sender.SendAsync(new PlaceOrderCommand("order-1"));
                            await _sender.SendAsync(new PlaceOrderCommand("order-2"));
                        },
                        then: () => Task.CompletedTask);
                }
            }
            """, assemblyName: "Shop.Orders.Tests");

    /// <summary>LS4003 reports a nested When phase on its own count and not on the outer count.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4003 reports a nested When phase on its own count and not on the outer count")]
    public Task ReportsANestedWhenPhaseOnItsOwnCountAndNotOnTheOuterCount() =>
        Verify.AnalyzerAsync<SingleProvedActAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed record PlaceOrderCommand(string OrderId);

            public sealed class Sender
            {
                public Task SendAsync(object command) => Task.CompletedTask;
            }

            public sealed class ScenarioContext
            {
                public Task When(Func<Task> act) => act();
            }

            public sealed class PlaceOrderScenarios
            {
                private readonly Sender _sender = new();

                [Fact]
                public async Task Placing_a_draft_order_succeeds()
                {
                    var context = new ScenarioContext();
                    await context.When(async () =>
                    {
                        await _sender.SendAsync(new PlaceOrderCommand("order-1"));
                        await context.{|LS4003:When|}(async () =>
                        {
                            await _sender.SendAsync(new PlaceOrderCommand("order-2"));
                            await _sender.SendAsync(new PlaceOrderCommand("order-3"));
                        });
                    });
                }
            }
            """, assemblyName: "Shop.Orders.Tests");

    /// <summary>LS4003 reports a When phase whose helper method sends two commands.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4003 reports a When phase whose helper method sends two commands")]
    public Task ReportsAWhenPhaseWhoseHelperMethodSendsTwoCommands() =>
        Verify.AnalyzerAsync<SingleProvedActAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed record PlaceOrderCommand(string OrderId);

            public sealed class Sender
            {
                public Task SendAsync(object command) => Task.CompletedTask;
            }

            public sealed class ScenarioContext
            {
                public Task When(Func<Task> act) => act();
            }

            public sealed class PlaceOrderScenarios
            {
                private readonly Sender _sender = new();

                [Fact]
                public async Task Placing_a_draft_order_succeeds()
                {
                    var context = new ScenarioContext();
                    await context.{|LS4003:When|}(async () =>
                    {
                        await PlaceBothOrdersAsync();
                    });
                }

                private async Task PlaceBothOrdersAsync()
                {
                    await _sender.SendAsync(new PlaceOrderCommand("order-1"));
                    await _sender.SendAsync(new PlaceOrderCommand("order-2"));
                }
            }
            """, assemblyName: "Shop.Orders.Tests");

    /// <summary>LS4003 reports a When phase that calls a one-send helper twice.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4003 reports a When phase that calls a one-send helper twice")]
    public Task ReportsAWhenPhaseThatCallsAOneSendHelperTwice() =>
        Verify.AnalyzerAsync<SingleProvedActAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed record PlaceOrderCommand(string OrderId);

            public sealed class Sender
            {
                public Task SendAsync(object command) => Task.CompletedTask;
            }

            public sealed class ScenarioContext
            {
                public Task When(Func<Task> act) => act();
            }

            public sealed class PlaceOrderScenarios
            {
                private readonly Sender _sender = new();

                [Fact]
                public async Task Placing_a_draft_order_succeeds()
                {
                    var context = new ScenarioContext();
                    await context.{|LS4003:When|}(async () =>
                    {
                        await PlaceOneOrderAsync("order-1");
                        await PlaceOneOrderAsync("order-2");
                    });
                }

                private async Task PlaceOneOrderAsync(string orderId)
                {
                    await _sender.SendAsync(new PlaceOrderCommand(orderId));
                }
            }
            """, assemblyName: "Shop.Orders.Tests");

    /// <summary>LS4003 accepts a When phase whose helper method sends one command.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4003 accepts a When phase whose helper method sends one command")]
    public Task AcceptsAWhenPhaseWhoseHelperMethodSendsOneCommand() =>
        Verify.AnalyzerAsync<SingleProvedActAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed record PlaceOrderCommand(string OrderId);

            public sealed class Sender
            {
                public Task SendAsync(object command) => Task.CompletedTask;
            }

            public sealed class ScenarioContext
            {
                public Task When(Func<Task> act) => act();
            }

            public sealed class PlaceOrderScenarios
            {
                private readonly Sender _sender = new();

                [Fact]
                public async Task Placing_a_draft_order_succeeds()
                {
                    var context = new ScenarioContext();
                    await context.When(async () =>
                    {
                        await PlaceOneOrderAsync("order-1");
                    });
                }

                private async Task PlaceOneOrderAsync(string orderId)
                {
                    await _sender.SendAsync(new PlaceOrderCommand(orderId));
                }
            }
            """, assemblyName: "Shop.Orders.Tests");
}
