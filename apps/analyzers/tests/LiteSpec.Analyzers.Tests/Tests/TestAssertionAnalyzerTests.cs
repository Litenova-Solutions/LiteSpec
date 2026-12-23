using LiteSpec.Analyzers.Rules.Tests;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Tests;

/// <summary>Tests for LS4001, assertion presence in tests.</summary>
public sealed class TestAssertionAnalyzerTests
{
    /// <summary>The AwesomeAssertions int assertions the bare Should tests reference as metadata.</summary>
    private static readonly Verify.ReferencedAssembly IntAssertionsModel = new(
        "AwesomeAssertions",
        [
            ("AwesomeAssertions/IntAssertions.cs", """
                namespace AwesomeAssertions;

                public sealed class IntAssertions
                {
                    public void Be(int expected)
                    {
                    }
                }

                public static class IntAssertionExtensions
                {
                    public static IntAssertions Should(this int value) => new IntAssertions();
                }
                """),
        ]);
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

    /// <summary>LS4001 accepts a test that asserts through AwesomeAssertions Should().Be.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 accepts a test that asserts through AwesomeAssertions Should().Be")]
    public Task AcceptsATestThatAssertsThroughAwesomeAssertionsShouldBe() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;

            namespace AwesomeAssertions
            {
                public sealed class StringAssertions
                {
                    public void Be(string expected) { }

                    public void BeEquivalentTo(string expected) { }
                }

                public static class StringAssertionExtensions
                {
                    public static StringAssertions Should(this string value) => new StringAssertions();
                }
            }

            namespace Shop.Orders.Tests
            {
                using AwesomeAssertions;

                public sealed class FactAttribute : Attribute;

                public sealed class Order
                {
                    public string Status { get; private set; } = "draft";

                    public void Place() => Status = "placed";
                }

                public sealed class OrderTests
                {
                    [Fact]
                    public void PlaceWhenDraftMarksPlaced()
                    {
                        var order = new Order();
                        order.Place();
                        order.Status.Should().Be("placed");
                    }
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 accepts a test that asserts through AwesomeAssertions ContainSingle and BeEquivalentTo.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 accepts a test that asserts through AwesomeAssertions ContainSingle and BeEquivalentTo")]
    public Task AcceptsATestThatAssertsThroughAwesomeAssertionsCollectionAssertions() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;
            using System.Collections.Generic;

            namespace AwesomeAssertions
            {
                public sealed class CollectionAssertions
                {
                    public void ContainSingle() { }

                    public void BeEquivalentTo(IEnumerable<string> expected) { }
                }

                public static class CollectionAssertionExtensions
                {
                    public static CollectionAssertions Should(this List<string> value) => new CollectionAssertions();
                }
            }

            namespace Shop.Orders.Tests
            {
                using AwesomeAssertions;

                public sealed class FactAttribute : Attribute;

                public sealed class OrderTests
                {
                    [Fact]
                    public void PlaceWhenDraftAddsOneCode()
                    {
                        var codes = new List<string> { "placed" };
                        codes.Should().ContainSingle();
                        codes.Should().BeEquivalentTo(new[] { "placed" });
                    }
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 accepts a test that asserts through AwesomeAssertions ThrowAsync().Where().</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 accepts a test that asserts through AwesomeAssertions ThrowAsync().Where()")]
    public Task AcceptsATestThatAssertsThroughAwesomeAssertionsThrowAsyncWhere() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace AwesomeAssertions
            {
                public sealed class AsyncFunctionAssertions
                {
                    public TaskExceptionAssertions<TException> ThrowAsync<TException>()
                        where TException : Exception => new TaskExceptionAssertions<TException>();
                }

                public sealed class TaskExceptionAssertions<TException>
                    where TException : Exception
                {
                    public TaskExceptionAssertions<TException> Where(Func<TException, bool> predicate) => this;
                }

                public static class AsyncFunctionAssertionExtensions
                {
                    public static AsyncFunctionAssertions Should(this Func<Task> act) => new AsyncFunctionAssertions();
                }
            }

            namespace Shop.Orders.Tests
            {
                using AwesomeAssertions;

                public sealed class FactAttribute : Attribute;

                public sealed class OrderRefusedException : Exception
                {
                    public string Code => "order-refused";
                }

                public sealed class OrderTests
                {
                    [Fact]
                    public void PlaceWhenPlacedIsRefused()
                    {
                        Func<Task> act = () => Task.CompletedTask;
                        act.Should().ThrowAsync<OrderRefusedException>().Where(exception => exception.Code == "order-refused");
                    }
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 accepts a test that asserts through AwesomeAssertions ThrowExactly().Which.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 accepts a test that asserts through AwesomeAssertions ThrowExactly().Which")]
    public Task AcceptsATestThatAssertsThroughAwesomeAssertionsThrowExactlyWhich() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;

            namespace AwesomeAssertions
            {
                public sealed class FunctionAssertions
                {
                    public ExceptionAssertions<TException> ThrowExactly<TException>()
                        where TException : Exception => new ExceptionAssertions<TException>();
                }

                public sealed class ExceptionAssertions<TException>
                    where TException : Exception
                {
                    public TException Which => default!;
                }

                public sealed class StringAssertions
                {
                    public void Be(string expected) { }
                }

                public static class FunctionAssertionExtensions
                {
                    public static FunctionAssertions Should(this Action act) => new FunctionAssertions();

                    public static StringAssertions Should(this string value) => new StringAssertions();
                }
            }

            namespace Shop.Orders.Tests
            {
                using AwesomeAssertions;

                public sealed class FactAttribute : Attribute;

                public sealed class OrderRefusedException : Exception
                {
                    public string Code => "order-refused";
                }

                public sealed class OrderTests
                {
                    [Fact]
                    public void PlaceWhenPlacedIsRefused()
                    {
                        Action act = () => { };
                        act.Should().ThrowExactly<OrderRefusedException>().Which.Code.Should().Be("order-refused");
                    }
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 accepts a test that asserts inside an AwesomeAssertions AssertionScope.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 accepts a test that asserts inside an AwesomeAssertions AssertionScope")]
    public Task AcceptsATestThatAssertsInsideAnAwesomeAssertionsAssertionScope() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;

            namespace AwesomeAssertions
            {
                public sealed class StringAssertions
                {
                    public void Be(string expected) { }
                }

                public static class StringAssertionExtensions
                {
                    public static StringAssertions Should(this string value) => new StringAssertions();
                }
            }

            namespace AwesomeAssertions.Execution
            {
                public sealed class AssertionScope : IDisposable
                {
                    public void Dispose() { }
                }
            }

            namespace Shop.Orders.Tests
            {
                using AwesomeAssertions;
                using AwesomeAssertions.Execution;

                public sealed class FactAttribute : Attribute;

                public sealed class Order
                {
                    public string Status { get; private set; } = "draft";

                    public void Place() => Status = "placed";
                }

                public sealed class OrderTests
                {
                    [Fact]
                    public void PlaceWhenDraftMarksPlaced()
                    {
                        using var scope = new AssertionScope();
                        var order = new Order();
                        order.Place();
                        order.Status.Should().Be("placed");
                        _ = scope;
                    }
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 reports a test whose only assertion is true.Should().BeTrue().</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 reports a test whose only assertion is true.Should().BeTrue()")]
    public Task ReportsATestWithOnlyATrueShouldBeTrueTautology() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;

            namespace AwesomeAssertions
            {
                public sealed class BooleanAssertions
                {
                    public void BeTrue() { }

                    public void BeFalse() { }

                    public void Be(bool expected) { }
                }

                public static class BooleanAssertionExtensions
                {
                    public static BooleanAssertions Should(this bool value) => new BooleanAssertions();
                }
            }

            namespace Shop.Orders.Tests
            {
                using AwesomeAssertions;

                public sealed class FactAttribute : Attribute;

                public sealed class OrderTests
                {
                    [Fact]
                    public void {|LS4001:PlaceWhenDraftMarksPlaced|}()
                    {
                        true.Should().BeTrue();
                    }
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 reports a test whose only assertion is false.Should().BeFalse().</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 reports a test whose only assertion is false.Should().BeFalse()")]
    public Task ReportsATestWithOnlyAFalseShouldBeFalseTautology() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;

            namespace AwesomeAssertions
            {
                public sealed class BooleanAssertions
                {
                    public void BeTrue() { }

                    public void BeFalse() { }

                    public void Be(bool expected) { }
                }

                public static class BooleanAssertionExtensions
                {
                    public static BooleanAssertions Should(this bool value) => new BooleanAssertions();
                }
            }

            namespace Shop.Orders.Tests
            {
                using AwesomeAssertions;

                public sealed class FactAttribute : Attribute;

                public sealed class OrderTests
                {
                    [Fact]
                    public void {|LS4001:PlaceWhenDraftMarksPlaced|}()
                    {
                        false.Should().BeFalse();
                    }
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 reports a test whose only assertion is 1.Should().Be(1).</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 reports a test whose only assertion is 1.Should().Be(1)")]
    public Task ReportsATestWithOnlyAOneShouldBeOneTautology() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;

            namespace AwesomeAssertions
            {
                public sealed class IntAssertions
                {
                    public void Be(int expected) { }
                }

                public static class IntAssertionExtensions
                {
                    public static IntAssertions Should(this int value) => new IntAssertions();
                }
            }

            namespace Shop.Orders.Tests
            {
                using AwesomeAssertions;

                public sealed class FactAttribute : Attribute;

                public sealed class OrderTests
                {
                    [Fact]
                    public void {|LS4001:PlaceWhenDraftMarksPlaced|}()
                    {
                        1.Should().Be(1);
                    }
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 reports a test whose only call is a bare Should with no chained assertion.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 reports a test whose only call is a bare Should")]
    public Task ReportsATestWithOnlyABareShouldCall() =>
        Verify.AnalyzerWithMetadataAsync<TestAssertionAnalyzer>(
            [
                ("Shop.Domain.Tests/OrderTests.cs", """
                    using System;
                    using AwesomeAssertions;

                    namespace Shop.Orders.Tests;

                    public sealed class FactAttribute : Attribute;

                    public sealed class OrderTests
                    {
                        [Fact]
                        public void {|LS4001:PlaceWhenDraftMarksPlaced|}()
                        {
                            var result = 41;
                            result.Should();
                        }
                    }
                    """),
            ],
            [IntAssertionsModel],
            assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 accepts a test that calls Should then Be on the result.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 accepts a test that calls Should then Be on the result")]
    public Task AcceptsATestThatCallsShouldThenBeOnTheResult() =>
        Verify.AnalyzerWithMetadataAsync<TestAssertionAnalyzer>(
            [
                ("Shop.Domain.Tests/OrderTests.cs", """
                    using System;
                    using AwesomeAssertions;

                    namespace Shop.Orders.Tests;

                    public sealed class FactAttribute : Attribute;

                    public sealed class OrderTests
                    {
                        [Fact]
                        public void PlaceWhenDraftMarksPlaced()
                        {
                            var result = 41;
                            result.Should().Be(42);
                        }
                    }
                    """),
            ],
            [IntAssertionsModel],
            assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4001 accepts a declarative BDD scenario invoking a step inside a then lambda.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4001 accepts a declarative scenario invoking a step in a then lambda")]
    public Task AcceptsADeclarativeScenarioWithThenStep() =>
        Verify.AnalyzerAsync<TestAssertionAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class Runner
            {
                public Task RunScenarioAsync(params Func<object?, Task>[] steps) => Task.CompletedTask;
            }

            public sealed class StepDriver
            {
                public Task PlaceOrder() => Task.CompletedTask;
                public Task RequestSucceeds() => Task.CompletedTask;
            }

            public sealed class OrderScenarioTests
            {
                private readonly Runner _runner = new();
                private readonly StepDriver _steps = new();

                [Fact]
                public Task OrderPlacedSucceeds() => _runner.RunScenarioAsync(
                    when => _steps.PlaceOrder(),
                    then => _steps.RequestSucceeds());
            }
            """, assemblyName: "Shop.AcceptanceTests");
}
