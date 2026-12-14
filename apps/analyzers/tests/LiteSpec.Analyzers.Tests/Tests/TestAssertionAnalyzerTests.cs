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

    /// <summary>LS4001 accepts a test calling a custom Assert helper that asserts.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 accepts a test calling a custom Assert helper that asserts")]
    public Task AcceptsACustomAssertHelper() =>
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
                    AssertOrderPlaced(order);
                }

                private static void AssertOrderPlaced(Order order) => Assert.True(order.Placed);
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
                public void PlaceWhenDraftMarksPlaced(bool placed)
                {
                    Assert.True(placed);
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

    /// <summary>LS4001 accepts a test that asserts through a ShouldBe call whose body asserts.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 accepts a test that asserts through a ShouldBe call whose body asserts")]
    public Task AcceptsATestThatAssertsThroughAShouldBeCall() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Assert
            {
                public static void True(bool condition) { }
            }

            public static class BooleanAssertionExtensions
            {
                public static void ShouldBe(this bool value, bool expected) => Assert.True(value == expected);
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

    /// <summary>LS4001 reports a test that calls an empty Assert helper declared in source.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 reports a test that calls an empty Assert helper")]
    public Task ReportsATestThatCallsAnEmptyAssertHelper() =>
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
                    AssertOrderPlaced(order);
                }

                private static void AssertOrderPlaced(Order order) { }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 reports a test that calls an empty Should helper declared in source.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 reports a test that calls an empty Should helper")]
    public Task ReportsATestThatCallsAnEmptyShouldHelper() =>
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
                public void {|LS4001:PlaceWhenDraftMarksPlaced|}()
                {
                    var placed = true;
                    placed.ShouldBe(true);
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 reports a test whose only assertion is Assert.True(true).</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 reports a test whose only assertion is Assert.True(true)")]
    public Task ReportsATestWithOnlyATrueTautology() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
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
                public void {|LS4001:PlaceWhenDraftMarksPlaced|}()
                {
                    Assert.True(true);
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 reports a test whose only assertion is Assert.False(false).</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 reports a test whose only assertion is Assert.False(false)")]
    public Task ReportsATestWithOnlyAFalseTautology() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Assert
            {
                public static void False(bool condition) { }
            }

            public sealed class OrderTests
            {
                [Fact]
                public void {|LS4001:PlaceWhenDraftMarksPlaced|}()
                {
                    Assert.False(false);
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 reports a test whose only assertion is Assert.Equal with identical literals.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 reports a test whose only assertion is Assert.Equal with identical literals")]
    public Task ReportsATestWithOnlyAnEqualTautology() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Assert
            {
                public static void Equal(int expected, int actual) { }
            }

            public sealed class OrderTests
            {
                [Fact]
                public void {|LS4001:PlaceWhenDraftMarksPlaced|}()
                {
                    Assert.Equal(1, 1);
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 reports a test whose only assertion is a negated literal tautology.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 reports a test whose only assertion is a negated literal tautology")]
    public Task ReportsATestWithOnlyANegatedTautology() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Assert
            {
                public static void True(bool condition) { }

                public static void False(bool condition) { }
            }

            public sealed class OrderTests
            {
                [Fact]
                public void {|LS4001:PlaceWhenDraftMarksPlaced|}()
                {
                    Assert.False(!true);
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 accepts a test with a tautology beside a real assertion.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 accepts a test with a tautology beside a real assertion")]
    public Task AcceptsATestWithATautologyAndARealAssertion() =>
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
                    Assert.True(true);
                    Assert.True(order.Placed);
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 reports a test calling an Assert helper whose only assertion is tautological.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 reports a test calling an Assert helper whose only assertion is tautological")]
    public Task ReportsATestCallingAHelperWithOnlyATautology() =>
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
                public void Place() { }
            }

            public sealed class OrderTests
            {
                [Fact]
                public void {|LS4001:PlaceWhenDraftMarksPlaced|}()
                {
                    var order = new Order();
                    order.Place();
                    AssertOrderPlaced(order);
                }

                private static void AssertOrderPlaced(Order order) => Assert.True(true);
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 accepts a test calling an Assert helper that calls another asserting helper.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 accepts a test calling an Assert helper that calls another asserting helper")]
    public Task AcceptsATestCallingANestedAssertHelper() =>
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
                    AssertOrderPlaced(order);
                }

                private static void AssertOrderPlaced(Order order) => AssertPlaced(order);

                private static void AssertPlaced(Order order) => Assert.True(order.Placed);
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 reports a test that calls an empty Assert local function.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 reports a test that calls an empty Assert local function")]
    public Task ReportsATestThatCallsAnEmptyAssertLocalFunction() =>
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
                    AssertOrderPlaced(order);

                    static void AssertOrderPlaced(Order placed) { }
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 accepts a test that asserts for real after calling an empty Assert helper.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 accepts a test that asserts for real after calling an empty Assert helper")]
    public Task AcceptsATestThatAssertsAfterAnEmptyHelper() =>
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
                    AssertOrderPlaced(order);
                    Assert.True(order.Placed);
                }

                private static void AssertOrderPlaced(Order order) { }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 reports a test whose only assertion is a literal Should chain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 reports a test whose only assertion is a literal Should chain")]
    public Task ReportsATestWithOnlyALiteralShouldChain() =>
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
                public void {|LS4001:PlaceWhenDraftMarksPlaced|}()
                {
                    true.Should().Be(true);
                }
            }
            """, assemblyName: "Shop.Domain.Tests");
}
