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

    /// <summary>LS4007 reports true.Should().BeTrue() through AwesomeAssertions.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 reports true.Should().BeTrue() through AwesomeAssertions")]
    public Task ReportsTrueShouldBeTrueThroughAwesomeAssertions() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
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
                    public void PlaceWhenDraftMarksPlaced()
                    {
                        {|LS4007:true.Should().BeTrue()|};
                    }
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 reports false.Should().BeFalse() through AwesomeAssertions.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 reports false.Should().BeFalse() through AwesomeAssertions")]
    public Task ReportsFalseShouldBeFalseThroughAwesomeAssertions() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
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
                    public void PlaceWhenPlacedIsRejected()
                    {
                        {|LS4007:false.Should().BeFalse()|};
                    }
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 reports 1.Should().Be(1) through AwesomeAssertions.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 reports 1.Should().Be(1) through AwesomeAssertions")]
    public Task ReportsOneShouldBeOneThroughAwesomeAssertions() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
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
                    public void PlaceWhenDraftMarksPlaced()
                    {
                        {|LS4007:1.Should().Be(1)|};
                    }
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 reports a fluent NotBe against a refusal code through AwesomeAssertions.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 reports a fluent NotBe against a refusal code through AwesomeAssertions")]
    public Task ReportsAnAwesomeAssertionsNotBeAgainstARefusalCode() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
            using System;

            namespace AwesomeAssertions
            {
                public sealed class StringAssertions
                {
                    public void Be(string expected) { }

                    public void NotBe(string expected) { }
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

                public static class OrderRefusalCodes
                {
                    public const string AlreadyPlaced = "order-already-placed";
                }

                public sealed class OrderRefusedException : Exception
                {
                    public string Code => "order-refused";
                }

                public sealed class OrderTests
                {
                    [Fact]
                    public void PlaceWhenPlacedIsRefused()
                    {
                        var exception = new OrderRefusedException();
                        {|LS4007:exception.Code.Should().NotBe(OrderRefusalCodes.AlreadyPlaced)|};
                    }
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 accepts a positive fluent refusal code assertion through AwesomeAssertions.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 accepts a positive fluent refusal code assertion through AwesomeAssertions")]
    public Task AcceptsAPositiveFluentRefusalCodeAssertionThroughAwesomeAssertions() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
            using System;

            namespace AwesomeAssertions
            {
                public sealed class StringAssertions
                {
                    public void Be(string expected) { }

                    public void NotBe(string expected) { }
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

                public static class OrderRefusalCodes
                {
                    public const string AlreadyPlaced = "order-already-placed";
                }

                public sealed class OrderRefusedException : Exception
                {
                    public string Code => "order-refused";
                }

                public sealed class OrderTests
                {
                    [Fact]
                    public void PlaceWhenPlacedIsRefused()
                    {
                        var exception = new OrderRefusedException();
                        exception.Code.Should().Be(OrderRefusalCodes.AlreadyPlaced);
                    }
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 accepts AwesomeAssertions assertions on observed state.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 accepts AwesomeAssertions assertions on observed state")]
    public Task AcceptsAwesomeAssertionsAssertionsOnObservedState() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
            using System;
            using System.Collections.Generic;
            using System.Threading.Tasks;

            namespace AwesomeAssertions
            {
                public sealed class BooleanAssertions
                {
                    public void BeTrue() { }

                    public void Be(bool expected) { }
                }

                public sealed class StringAssertions
                {
                    public void Be(string expected) { }
                }

                public sealed class CollectionAssertions
                {
                    public void ContainSingle() { }

                    public void BeEquivalentTo(IEnumerable<string> expected) { }
                }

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

                public static class AssertionExtensions
                {
                    public static BooleanAssertions Should(this bool value) => new BooleanAssertions();

                    public static StringAssertions Should(this string value) => new StringAssertions();

                    public static CollectionAssertions Should(this List<string> value) => new CollectionAssertions();

                    public static AsyncFunctionAssertions Should(this Func<Task> act) => new AsyncFunctionAssertions();
                }
            }

            namespace Shop.Orders.Tests
            {
                using AwesomeAssertions;

                public sealed class FactAttribute : Attribute;

                public static class OrderRefusalCodes
                {
                    public const string AlreadyPlaced = "order-already-placed";
                }

                public sealed class OrderRefusedException : Exception
                {
                    public string Code = "order-refused";
                }

                public sealed class Order
                {
                    public bool Placed { get; private set; }

                    public string Status { get; private set; } = "draft";

                    public void Place()
                    {
                        Placed = true;
                        Status = "placed";
                    }
                }

                public sealed class OrderTests
                {
                    [Fact]
                    public void PlaceWhenDraftMarksPlaced()
                    {
                        var order = new Order();
                        order.Place();
                        order.Placed.Should().BeTrue();
                        order.Status.Should().Be("placed");
                        var codes = new List<string> { "placed" };
                        codes.Should().ContainSingle();
                        codes.Should().BeEquivalentTo(new[] { "placed" });
                        Func<Task> act = () => Task.CompletedTask;
                        act.Should().ThrowAsync<OrderRefusedException>().Where(exception => exception.Code == OrderRefusalCodes.AlreadyPlaced);
                    }
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 reports a fluent NotBe on a code member against a refusal-like string literal.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 reports NotBe on a code member against a refusal-like literal")]
    public Task ReportsNotBeOnACodeMemberAgainstARefusalLikeLiteral() =>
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

            public sealed class OrderRefusedException : Exception
            {
                public string Code => "order-refused";
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenPlacedIsRefused()
                {
                    var ex = new OrderRefusedException();
                    {|LS4007:ex.Code.Should().NotBe("receipt-missing")|};
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 reports a fluent NotBe on a code member against a member of a codes type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 reports NotBe on a code member against a codes type member")]
    public Task ReportsNotBeOnACodeMemberAgainstACodesTypeMember() =>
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

            public static class Codes
            {
                public const string ReceiptMissing = "receipt-missing";
            }

            public sealed class OrderRefusedException : Exception
            {
                public string Code => "order-refused";
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenPlacedIsRefused()
                {
                    var ex = new OrderRefusedException();
                    {|LS4007:ex.Code.Should().NotBe(Codes.ReceiptMissing)|};
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 accepts a fluent NotBe on a code member against a single-word literal.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 accepts NotBe on a code member against a single-word literal")]
    public Task AcceptsNotBeOnACodeMemberAgainstASingleWordLiteral() =>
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

            public sealed class OrderState
            {
                public string Code { get; set; } = "draft";
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var state = new OrderState();
                    state.Code.Should().NotBe("open");
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 accepts a fluent NotBeNullOrWhiteSpace on a code member.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 accepts NotBeNullOrWhiteSpace on a code member")]
    public Task AcceptsNotBeNullOrWhiteSpaceOnACodeMember() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class StringAssertions
            {
                public void NotBeNullOrWhiteSpace() { }
            }

            public static class StringAssertionExtensions
            {
                public static StringAssertions Should(this string value) => new StringAssertions();
            }

            public sealed class OrderRefusedException : Exception
            {
                public string Code => "order-refused";
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenPlacedIsRefused()
                {
                    var ex = new OrderRefusedException();
                    ex.Code.Should().NotBeNullOrWhiteSpace();
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 reports a fluent self-comparison through AwesomeAssertions.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 reports a fluent self-comparison through AwesomeAssertions")]
    public Task ReportsAFluentSelfComparisonThroughAwesomeAssertions() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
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
                    public void PlaceWhenDraftMarksPlaced()
                    {
                        var total = 42;
                        {|LS4007:total.Should().Be(total)|};
                    }
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 reports Assert.Equal against itself with a variable.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 reports Assert.Equal against itself with a variable")]
    public Task ReportsAssertEqualAgainstItselfWithAVariable() =>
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
                    var status = "placed";
                    {|LS4007:Assert.Equal(status, status)|};
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 reports ShouldBe against itself.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 reports ShouldBe against itself")]
    public Task ReportsShouldBeAgainstItself() =>
        Verify.AnalyzerAsync<TautologicalAssertionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class ShouldBeExtensions
            {
                public static void ShouldBe<T>(this T actual, T expected) { }
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var status = "placed";
                    {|LS4007:status.ShouldBe(status)|};
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4007 reports a negated refusal literal without a Code member.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4007 reports a negated refusal literal without a Code member")]
    public Task ReportsANegatedRefusalLiteralWithoutACodeMember() =>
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
                public void PlaceWhenPlacedIsRefused()
                {
                    var code = "order-refused";
                    {|LS4007:Assert.NotEqual("order-already-placed", code)|};
                }
            }
            """, assemblyName: "Shop.Domain.Tests");
}
