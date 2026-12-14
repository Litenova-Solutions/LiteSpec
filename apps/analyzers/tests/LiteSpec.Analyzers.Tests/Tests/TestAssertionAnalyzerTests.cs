using LiteSpec.Analyzers.Rules.Tests;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Tests;

/// <summary>Tests for LS4001, assertion presence in tests.</summary>
public sealed class TestAssertionAnalyzerTests
{
    /// <summary>LS4001 reports a test without an assertion.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 reports a test without an assertion")]
    public Task ReportsATestWithoutAnAssertion() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class Order
            {
                public void Place() { }
            }

            public sealed class OrderTests
            {
                [Fact]
                public void {|LS4001:PlaceWhenDraftMarksPlaced|}()
                {
                    var order = new Order();
                    order.Place();
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 accepts a test that asserts.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 accepts a test that asserts")]
    public Task AcceptsATestThatAsserts() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Assert
            {
                public static void True(bool condition) { }
            }

            public sealed class Order
            {
                public bool Placed { get; private set; }

                public void Place() => Placed = true;
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var order = new Order();
                    order.Place();
                    Assert.True(order.Placed);
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 accepts a test calling a custom Assert helper.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 accepts a test calling a custom Assert helper")]
    public Task AcceptsACustomAssertHelper() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class Order
            {
                public void Place() { }
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var order = new Order();
                    order.Place();
                    AssertOrderPlaced(order);
                }

                private static void AssertOrderPlaced(Order order) { }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 accepts a theory that asserts.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 accepts a theory that asserts")]
    public Task AcceptsATheoryThatAsserts() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class TheoryAttribute : Attribute;

            public static class Assert
            {
                public static void True(bool condition) { }
            }

            public sealed class OrderTests
            {
                [Theory]
                public void PlaceWhenDraftMarksPlaced()
                {
                    Assert.True(true);
                }
            }
            """, assemblyName: "Shop.Integration.Tests");

    /// <summary>LS4001 ignores a helper without a test attribute.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 ignores a helper without a test attribute")]
    public Task IgnoresAHelperWithoutAnAttribute() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            namespace Shop.Orders.Tests;

            public sealed class Order
            {
                public void Place() { }
            }

            public sealed class OrderTests
            {
                public void PlaceWhenDraftMarksPlaced()
                {
                    var order = new Order();
                    order.Place();
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 ignores a test outside test projects.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 ignores a test outside test projects")]
    public Task IgnoresATestOutsideTestProjects() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public sealed class FactAttribute : Attribute;

            public sealed class Order
            {
                public void Place() { }
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var order = new Order();
                    order.Place();
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");


    /// <summary>LS4001 reports a scenario whose steps assert nothing.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 reports a scenario whose steps assert nothing")]
    public Task ReportsAScenarioWithoutAnAssertion() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class ScenarioAttribute : Attribute;

            public sealed class OrderSteps
            {
                public void Given_a_draft_order() { }

                public void When_the_order_is_placed() { }
            }

            public sealed class PlaceOrderScenarios
            {
                private readonly OrderSteps _steps = new();

                [Scenario]
                public void {|LS4001:Placing_a_draft_order_succeeds|}()
                {
                    _steps.Given_a_draft_order();
                    _steps.When_the_order_is_placed();
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4001 accepts a scenario whose step asserts.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 accepts a scenario whose step asserts")]
    public Task AcceptsAScenarioWhoseStepAsserts() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class ScenarioAttribute : Attribute;

            public static class Assert
            {
                public static void True(bool condition) { }
            }

            public sealed class OrderSteps
            {
                public bool Placed { get; private set; }

                public void When_the_order_is_placed() => Placed = true;

                public void Then_the_order_is_placed() => Assert.True(Placed);
            }

            public sealed class PlaceOrderScenarios
            {
                private readonly OrderSteps _steps = new();

                [Scenario]
                public void Placing_a_draft_order_succeeds()
                {
                    _steps.When_the_order_is_placed();
                    _steps.Then_the_order_is_placed();
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

/// <summary>LS4001 accepts a test that asserts through a Should chain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 accepts a test that asserts through a Should chain")]
    public Task AcceptsATestThatAssertsThroughAShouldChain() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;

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

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var placed = true;
                    placed.Should().Be(true);
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 accepts a test that asserts through a ShouldBe call.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 accepts a test that asserts through a ShouldBe call")]
    public Task AcceptsATestThatAssertsThroughAShouldBeCall() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class BooleanAssertionExtensions
            {
                public static void ShouldBe(this bool value, bool expected) { }
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var placed = true;
                    placed.ShouldBe(true);
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 accepts a scenario whose step asserts through a Should chain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 accepts a scenario whose step asserts through a Should chain")]
    public Task AcceptsAScenarioWhoseStepAssertsThroughAShouldChain() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class ScenarioAttribute : Attribute;

            public sealed class BooleanAssertions
            {
                public void Be(bool expected) { }
            }

            public static class BooleanAssertionExtensions
            {
                public static BooleanAssertions Should(this bool value) => new BooleanAssertions();
            }

            public sealed class OrderSteps
            {
                public bool Placed { get; private set; }

                public void When_the_order_is_placed() => Placed = true;

                public void Then_the_order_is_placed() => Placed.Should().Be(true);
            }

            public sealed class PlaceOrderScenarios
            {
                private readonly OrderSteps _steps = new();

                [Scenario]
                public void Placing_a_draft_order_succeeds()
                {
                    _steps.When_the_order_is_placed();
                    _steps.Then_the_order_is_placed();
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");
}
