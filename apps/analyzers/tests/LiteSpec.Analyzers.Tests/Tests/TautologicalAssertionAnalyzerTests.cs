using LiteSpec.Analyzers.Rules.Tests;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Tests;

/// <summary>Tests for LS4007, tautological and negated refusal assertions in tests.</summary>
public sealed class TautologicalAssertionAnalyzerTests
{
    /// <summary>LS4007 reports Assert.True(true).</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 reports Assert.True(true)")]
    public Task ReportsAssertTrueTrue() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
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
                    {|LS4007:Assert.True(true)|};
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 reports Assert.False(false).</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 reports Assert.False(false)")]
    public Task ReportsAssertFalseFalse() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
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
                public void PlaceWhenDraftMarksRejected()
                {
                    {|LS4007:Assert.False(false)|};
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 reports Assert.Equal with identical literal operands.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 reports Assert.Equal with identical literal operands")]
    public Task ReportsAssertEqualWithIdenticalLiterals() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Assert
            {
                public static void Equal<T>(T expected, T actual) { }
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    {|LS4007:Assert.Equal(1, 1)|};
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 reports Assert.NotEqual against a refusal code constant.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 reports Assert.NotEqual against a refusal code constant")]
    public Task ReportsAssertNotEqualAgainstARefusalCode() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Assert
            {
                public static void NotEqual<T>(T notExpected, T actual) { }
            }

            public static class OrderRefusalCodes
            {
                public const string AlreadyPlaced = "order-already-placed";
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var code = "placed";
                    {|LS4007:Assert.NotEqual(OrderRefusalCodes.AlreadyPlaced, code)|};
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 reports Assert.DoesNotContain against a refusal code constant.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 reports Assert.DoesNotContain against a refusal code constant")]
    public Task ReportsAssertDoesNotContainAgainstARefusalCode() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
            using System;
            using System.Collections.Generic;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Assert
            {
                public static void DoesNotContain<T>(T expected, IEnumerable<T> collection) { }
            }

            public static class OrderRefusalCodes
            {
                public const string AlreadyPlaced = "order-already-placed";
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var codes = new List<string>();
                    {|LS4007:Assert.DoesNotContain(OrderRefusalCodes.AlreadyPlaced, codes)|};
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 reports a fluent NotBe against a refusal code constant.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 reports a fluent NotBe against a refusal code constant")]
    public Task ReportsAFluentNotBeAgainstARefusalCode() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class StringAssertions
            {
                public void NotBe(string expected) { }
            }

            public static class StringAssertionExtensions
            {
                public static StringAssertions Should(this string value) => new StringAssertions();
            }

            public static class OrderRefusalCodes
            {
                public const string AlreadyPlaced = "order-already-placed";
            }

            public sealed class OrderResult
            {
                public string Code { get; set; } = "";
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var result = new OrderResult();
                    {|LS4007:result.Code.Should().NotBe(OrderRefusalCodes.AlreadyPlaced)|};
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 reports a tautology inside a step method the test calls.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 reports a tautology inside a step method the test calls")]
    public Task ReportsATautologyInsideACalledStepMethod() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class ScenarioAttribute : Attribute;

            public static class Assert
            {
                public static void True(bool condition) { }
            }

            public sealed class OrderSteps
            {
                public void Then_the_order_is_placed()
                {
                    {|LS4007:Assert.True(true)|};
                }
            }

            public sealed class PlaceOrderScenarios
            {
                private readonly OrderSteps _steps = new();

                [Scenario]
                public void Placing_a_draft_order_succeeds()
                {
                    _steps.Then_the_order_is_placed();
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4007 accepts Assert.True on observed state.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 accepts Assert.True on observed state")]
    public Task AcceptsAssertTrueOnObservedState() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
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

    /// <summary>LS4007 accepts Assert.False on observed state.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 accepts Assert.False on observed state")]
    public Task AcceptsAssertFalseOnObservedState() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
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
                public void PlaceWhenPlacedMarksRejected()
                {
                    var placed = true;
                    Assert.False(!placed);
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 accepts Assert.Equal on different operands.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 accepts Assert.Equal on different operands")]
    public Task AcceptsAssertEqualOnDifferentOperands() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Assert
            {
                public static void Equal<T>(T expected, T actual) { }
            }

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
                    Assert.Equal("placed", order.Status);
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 accepts a positive refusal code assertion.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 accepts a positive refusal code assertion")]
    public Task AcceptsAPositiveRefusalCodeAssertion() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Assert
            {
                public static void Equal<T>(T expected, T actual) { }
            }

            public static class OrderRefusalCodes
            {
                public const string AlreadyPlaced = "order-already-placed";
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenPlacedIsRefused()
                {
                    var code = OrderRefusalCodes.AlreadyPlaced;
                    Assert.Equal(OrderRefusalCodes.AlreadyPlaced, code);
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 accepts Assert.NotEqual on different non-refusal operands.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 accepts Assert.NotEqual on different non-refusal operands")]
    public Task AcceptsAssertNotEqualOnDifferentOperands() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Assert
            {
                public static void NotEqual<T>(T notExpected, T actual) { }
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var status = "placed";
                    Assert.NotEqual("draft", status);
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 ignores a tautology in a helper no test calls.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 ignores a tautology in a helper no test calls")]
    public Task IgnoresATautologyInAnUncalledHelper() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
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
                    Assert.True(Placed());
                }

                private static bool Placed() => true;

                private static void UnusedCheck()
                {
                    Assert.True(true);
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 ignores a tautology outside test projects.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 ignores a tautology outside test projects")]
    public Task IgnoresATautologyOutsideTestProjects() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders;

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
                    Assert.True(true);
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");
}
