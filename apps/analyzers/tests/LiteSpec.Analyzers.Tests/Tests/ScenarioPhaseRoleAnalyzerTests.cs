using LiteSpec.Analyzers.Rules.Tests;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Tests;

/// <summary>Tests for LS4002, scenario phase roles.</summary>
public sealed class ScenarioPhaseRoleAnalyzerTests
{
    /// <summary>LS4002 reports an assertion inside the Given lambda.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4002 reports an assertion inside the Given lambda")]
    public Task ReportsAnAssertionInsideTheGivenLambda() =>
        Verify.AnalyzerAsync<ScenarioPhaseRoleAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Assert
            {
                public static void True(bool condition) { }
            }

            public sealed class World
            {
            }

            public sealed class GivenScope<TWorld>
            {
                public void AddDraftOrder() { }
            }

            public sealed class WhenScope<TWorld>
            {
            }

            public sealed class ThenScope<TWorld>
            {
            }

            public sealed class ScenarioContext<TWorld>
            {
                public Task Given(Func<GivenScope<TWorld>, Task> given) => Task.CompletedTask;

                public Task When(Func<WhenScope<TWorld>, Task> when) => Task.CompletedTask;

                public Task Then(Func<ThenScope<TWorld>, Task> then) => Task.CompletedTask;
            }

            public sealed class OrderTests
            {
                [Fact]
                public async Task PlaceWhenDraftMarksPlaced()
                {
                    var scenario = new ScenarioContext<World>();
                    var placed = false;
                    await scenario.Given(async given =>
                    {
                        given.AddDraftOrder();
                        Assert.{|LS4002:True|}(placed);
                    });
                }
            }
            """, assemblyName: "Shop.Orders.Tests");

    /// <summary>LS4002 reports an assertion inside the When lambda.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4002 reports an assertion inside the When lambda")]
    public Task ReportsAnAssertionInsideTheWhenLambda() =>
        Verify.AnalyzerAsync<ScenarioPhaseRoleAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Assert
            {
                public static void True(bool condition) { }
            }

            public sealed class World
            {
            }

            public sealed class GivenScope<TWorld>
            {
            }

            public sealed class WhenScope<TWorld>
            {
            }

            public sealed class ThenScope<TWorld>
            {
            }

            public sealed class ScenarioContext<TWorld>
            {
                public Task Given(Func<GivenScope<TWorld>, Task> given) => Task.CompletedTask;

                public Task When(Func<WhenScope<TWorld>, Task> when) => Task.CompletedTask;

                public Task Then(Func<ThenScope<TWorld>, Task> then) => Task.CompletedTask;
            }

            public sealed class OrderTests
            {
                [Fact]
                public async Task PlaceWhenDraftMarksPlaced()
                {
                    var scenario = new ScenarioContext<World>();
                    var placed = false;
                    await scenario.When(async when =>
                    {
                        Assert.{|LS4002:True|}(placed);
                    });
                }
            }
            """, assemblyName: "Shop.Orders.Tests");

    /// <summary>LS4002 reports a command dispatch inside the Then lambda.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4002 reports a command dispatch inside the Then lambda")]
    public Task ReportsASendInsideTheThenLambda() =>
        Verify.AnalyzerAsync<ScenarioPhaseRoleAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class World
            {
            }

            public sealed class GivenScope<TWorld>
            {
            }

            public sealed class WhenScope<TWorld>
            {
            }

            public sealed class ThenScope<TWorld>
            {
            }

            public sealed class ScenarioContext<TWorld>
            {
                public Task Given(Func<GivenScope<TWorld>, Task> given) => Task.CompletedTask;

                public Task When(Func<WhenScope<TWorld>, Task> when) => Task.CompletedTask;

                public Task Then(Func<ThenScope<TWorld>, Task> then) => Task.CompletedTask;
            }

            public interface ISender
            {
                Task SendAsync(object command);

                Task<bool> TrySendAsync(object command);
            }

            public sealed class SenderStub : ISender
            {
                public Task SendAsync(object command) => Task.CompletedTask;

                public Task<bool> TrySendAsync(object command) => Task.FromResult(true);
            }

            public sealed class PlaceOrderCommand
            {
            }

            public sealed class OrderTests
            {
                private readonly ISender _sender = new SenderStub();

                [Fact]
                public async Task PlaceWhenDraftMarksPlaced()
                {
                    var scenario = new ScenarioContext<World>();
                    await scenario.Then(async then =>
                    {
                        await _sender.{|LS4002:SendAsync|}(new PlaceOrderCommand());
                    });
                }
            }
            """, assemblyName: "Shop.Orders.Tests");

    /// <summary>LS4002 reports a try dispatch inside the Then lambda.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4002 reports a try dispatch inside the Then lambda")]
    public Task ReportsATrySendInsideTheThenLambda() =>
        Verify.AnalyzerAsync<ScenarioPhaseRoleAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class World
            {
            }

            public sealed class GivenScope<TWorld>
            {
            }

            public sealed class WhenScope<TWorld>
            {
            }

            public sealed class ThenScope<TWorld>
            {
            }

            public sealed class ScenarioContext<TWorld>
            {
                public Task Given(Func<GivenScope<TWorld>, Task> given) => Task.CompletedTask;

                public Task When(Func<WhenScope<TWorld>, Task> when) => Task.CompletedTask;

                public Task Then(Func<ThenScope<TWorld>, Task> then) => Task.CompletedTask;
            }

            public interface ISender
            {
                Task SendAsync(object command);

                Task<bool> TrySendAsync(object command);
            }

            public sealed class SenderStub : ISender
            {
                public Task SendAsync(object command) => Task.CompletedTask;

                public Task<bool> TrySendAsync(object command) => Task.FromResult(true);
            }

            public sealed class PlaceOrderCommand
            {
            }

            public sealed class OrderTests
            {
                private readonly ISender _sender = new SenderStub();

                [Fact]
                public async Task PlaceWhenDraftMarksPlaced()
                {
                    var scenario = new ScenarioContext<World>();
                    await scenario.Then(async then =>
                    {
                        await _sender.{|LS4002:TrySendAsync|}(new PlaceOrderCommand());
                    });
                }
            }
            """, assemblyName: "Shop.Orders.Tests");

    /// <summary>LS4002 reports world builder setup inside the When lambda.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4002 reports world builder setup inside the When lambda")]
    public Task ReportsWorldBuilderSetupInsideTheWhenLambda() =>
        Verify.AnalyzerAsync<ScenarioPhaseRoleAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class World
            {
            }

            public sealed class GivenScope<TWorld>
            {
            }

            public sealed class WhenScope<TWorld>
            {
            }

            public sealed class ThenScope<TWorld>
            {
            }

            public sealed class ScenarioContext<TWorld>
            {
                public Task Given(Func<GivenScope<TWorld>, Task> given) => Task.CompletedTask;

                public Task When(Func<WhenScope<TWorld>, Task> when) => Task.CompletedTask;

                public Task Then(Func<ThenScope<TWorld>, Task> then) => Task.CompletedTask;
            }

            public interface ISender
            {
                Task SendAsync(object command);
            }

            public sealed class SenderStub : ISender
            {
                public Task SendAsync(object command) => Task.CompletedTask;
            }

            public sealed class OrderBuilder
            {
                public void AddDraftOrder() { }
            }

            public sealed class PlaceOrderCommand
            {
            }

            public sealed class OrderTests
            {
                private readonly ISender _sender = new SenderStub();

                [Fact]
                public async Task PlaceWhenDraftMarksPlaced()
                {
                    var scenario = new ScenarioContext<World>();
                    var worldBuilder = new OrderBuilder();
                    await scenario.When(async when =>
                    {
                        worldBuilder.{|LS4002:AddDraftOrder|}();
                        var extra = new {|LS4002:OrderBuilder|}();
                        await _sender.SendAsync(new PlaceOrderCommand());
                    });
                }
            }
            """, assemblyName: "Shop.Orders.Tests");

    /// <summary>LS4002 reports an assertion chain inside the When lambda once.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4002 reports an assertion chain inside the When lambda once")]
    public Task ReportsAnAssertionChainInsideTheWhenLambda() =>
        Verify.AnalyzerAsync<ScenarioPhaseRoleAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class BooleanAssertions
            {
                public void Be(bool expected) { }
            }

            public static class BooleanAssertionExtensions
            {
                public static BooleanAssertions Should(this bool value) => new BooleanAssertions();
            }

            public sealed class World
            {
            }

            public sealed class GivenScope<TWorld>
            {
            }

            public sealed class WhenScope<TWorld>
            {
            }

            public sealed class ThenScope<TWorld>
            {
            }

            public sealed class ScenarioContext<TWorld>
            {
                public Task Given(Func<GivenScope<TWorld>, Task> given) => Task.CompletedTask;

                public Task When(Func<WhenScope<TWorld>, Task> when) => Task.CompletedTask;

                public Task Then(Func<ThenScope<TWorld>, Task> then) => Task.CompletedTask;
            }

            public sealed class OrderTests
            {
                [Fact]
                public async Task PlaceWhenDraftMarksPlaced()
                {
                    var scenario = new ScenarioContext<World>();
                    var placed = false;
                    await scenario.When(async when =>
                    {
                        placed.Should().{|LS4002:Be|}(true);
                    });
                }
            }
            """, assemblyName: "Shop.Orders.Tests");

    /// <summary>LS4002 reports an assertion inside a When step method.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4002 reports an assertion inside a When step method")]
    public Task ReportsAnAssertionInsideAWhenStepMethod() =>
        Verify.AnalyzerAsync<ScenarioPhaseRoleAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Assert
            {
                public static void True(bool condition) { }
            }

            public sealed class OrderSteps
            {
                public void When_the_order_is_placed()
                {
                    Assert.{|LS4002:True|}(true);
                }
            }

            public sealed class PlaceOrderScenarios
            {
                private readonly OrderSteps _steps = new OrderSteps();

                [Fact]
                public void Placing_a_draft_order_succeeds()
                {
                    _steps.When_the_order_is_placed();
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4002 reports a command dispatch inside a Then step method.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4002 reports a command dispatch inside a Then step method")]
    public Task ReportsASendInsideAThenStepMethod() =>
        Verify.AnalyzerAsync<ScenarioPhaseRoleAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public interface ISender
            {
                Task SendAsync(object command);
            }

            public sealed class SenderStub : ISender
            {
                public Task SendAsync(object command) => Task.CompletedTask;
            }

            public sealed class PlaceOrderCommand
            {
            }

            public sealed class OrderSteps
            {
                private readonly ISender _sender = new SenderStub();

                public async Task Then_the_order_is_sent_again()
                {
                    await _sender.{|LS4002:SendAsync|}(new PlaceOrderCommand());
                }
            }

            public sealed class PlaceOrderScenarios
            {
                private readonly OrderSteps _steps = new OrderSteps();

                [Fact]
                public async Task Placing_a_draft_order_succeeds()
                {
                    await _steps.Then_the_order_is_sent_again();
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4002 accepts phases that keep their roles.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4002 accepts phases that keep their roles")]
    public Task AcceptsPhasesThatKeepTheirRoles() =>
        Verify.AnalyzerAsync<ScenarioPhaseRoleAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Assert
            {
                public static void True(bool condition) { }
            }

            public sealed class World
            {
            }

            public sealed class GivenScope<TWorld>
            {
                public void AddDraftOrder() { }
            }

            public sealed class WhenScope<TWorld>
            {
            }

            public sealed class ThenScope<TWorld>
            {
                public Task AssertNothingElseStagedAsync() => Task.CompletedTask;
            }

            public sealed class ScenarioContext<TWorld>
            {
                public Task Given(Func<GivenScope<TWorld>, Task> given) => Task.CompletedTask;

                public Task When(Func<WhenScope<TWorld>, Task> when) => Task.CompletedTask;

                public Task Then(Func<ThenScope<TWorld>, Task> then) => Task.CompletedTask;
            }

            public interface ISender
            {
                Task SendAsync(object command);
            }

            public sealed class SenderStub : ISender
            {
                public Task SendAsync(object command) => Task.CompletedTask;
            }

            public sealed class PlaceOrderCommand
            {
            }

            public sealed class OrderTests
            {
                private readonly ISender _sender = new SenderStub();

                [Fact]
                public async Task PlaceWhenDraftMarksPlaced()
                {
                    var scenario = new ScenarioContext<World>();
                    var placed = true;
                    await scenario.Given(async given =>
                    {
                        given.AddDraftOrder();
                    });
                    await scenario.When(async when =>
                    {
                        await _sender.SendAsync(new PlaceOrderCommand());
                    });
                    await scenario.Then(async then =>
                    {
                        Assert.True(placed);
                        await then.AssertNothingElseStagedAsync();
                    });
                }
            }
            """, assemblyName: "Shop.Orders.Tests");

    /// <summary>LS4002 accepts calls outside phase regions.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4002 accepts calls outside phase regions")]
    public Task AcceptsCallsOutsidePhaseRegions() =>
        Verify.AnalyzerAsync<ScenarioPhaseRoleAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Assert
            {
                public static void True(bool condition) { }
            }

            public interface ISender
            {
                Task SendAsync(object command);
            }

            public sealed class SenderStub : ISender
            {
                public Task SendAsync(object command) => Task.CompletedTask;
            }

            public sealed class PlaceOrderCommand
            {
            }

            public sealed class OrderTests
            {
                private readonly ISender _sender = new SenderStub();

                [Fact]
                public async Task PlaceWhenDraftMarksPlaced()
                {
                    var placed = true;
                    await _sender.SendAsync(new PlaceOrderCommand());
                    Assert.True(placed);
                }
            }
            """, assemblyName: "Shop.Orders.Tests");

    /// <summary>LS4002 accepts an assertion in a method whose name only opens like a phase.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4002 accepts an assertion in a method whose name only opens like a phase")]
    public Task AcceptsAnAssertionInAWheneverMethod() =>
        Verify.AnalyzerAsync<ScenarioPhaseRoleAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Assert
            {
                public static void True(bool condition) { }
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    Whenever_the_clock_moves();
                }

                public void Whenever_the_clock_moves()
                {
                    Assert.True(true);
                }
            }
            """, assemblyName: "Shop.Orders.Tests");

    /// <summary>LS4002 accepts step methods that keep their roles.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4002 accepts step methods that keep their roles")]
    public Task AcceptsCleanStepMethods() =>
        Verify.AnalyzerAsync<ScenarioPhaseRoleAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Assert
            {
                public static void True(bool condition) { }
            }

            public interface ISender
            {
                Task SendAsync(object command);
            }

            public sealed class SenderStub : ISender
            {
                public Task SendAsync(object command) => Task.CompletedTask;
            }

            public sealed class OrderBuilder
            {
                public void AddDraftOrder() { }
            }

            public sealed class PlaceOrderCommand
            {
            }

            public sealed class OrderSteps
            {
                private readonly ISender _sender = new SenderStub();
                private readonly OrderBuilder _orders = new OrderBuilder();

                public void Given_a_draft_order() => _orders.AddDraftOrder();

                public async Task When_the_order_is_placed() => await _sender.SendAsync(new PlaceOrderCommand());

                public void Then_the_order_is_placed()
                {
                    Assert.True(true);
                }
            }

            public sealed class PlaceOrderScenarios
            {
                private readonly OrderSteps _steps = new OrderSteps();

                [Fact]
                public async Task Placing_a_draft_order_succeeds()
                {
                    _steps.Given_a_draft_order();
                    await _steps.When_the_order_is_placed();
                    _steps.Then_the_order_is_placed();
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4002 ignores phase violations outside test projects.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4002 ignores phase violations outside test projects")]
    public Task IgnoresPhaseViolationsOutsideTestProjects() =>
        Verify.AnalyzerAsync<ScenarioPhaseRoleAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders;

            public sealed class FactAttribute : Attribute;

            public static class Assert
            {
                public static void True(bool condition) { }
            }

            public sealed class World
            {
            }

            public sealed class GivenScope<TWorld>
            {
            }

            public sealed class WhenScope<TWorld>
            {
            }

            public sealed class ThenScope<TWorld>
            {
            }

            public sealed class ScenarioContext<TWorld>
            {
                public Task Given(Func<GivenScope<TWorld>, Task> given) => Task.CompletedTask;

                public Task When(Func<WhenScope<TWorld>, Task> when) => Task.CompletedTask;

                public Task Then(Func<ThenScope<TWorld>, Task> then) => Task.CompletedTask;
            }

            public sealed class OrderTests
            {
                [Fact]
                public async Task PlaceWhenDraftMarksPlaced()
                {
                    var scenario = new ScenarioContext<World>();
                    await scenario.Given(async given =>
                    {
                        Assert.True(true);
                    });
                }
            }
            """, assemblyName: "Shop.Spending", path: "Shop.Spending/Domain/Source.cs");
}
