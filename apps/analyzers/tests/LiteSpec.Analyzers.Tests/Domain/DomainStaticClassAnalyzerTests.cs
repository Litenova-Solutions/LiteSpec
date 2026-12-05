using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Domain;

/// <summary>Tests for LS1018, static helper classes in Domain.</summary>
public sealed class DomainStaticClassAnalyzerTests
{
    /// <summary>LS1018 reports a static helper class declared in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1018 reports a static helper class in Domain")]
    public Task ReportsAStaticHelperClassInDomain() =>
        Verify.AnalyzerAsync<DomainStaticClassAnalyzer>("""
            namespace Shop.Orders;

            public static class {|LS1018:OrderTotals|}
            {
                public static int Total(int first, int second) => first + second;
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1018 accepts a static class holding only extension methods.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1018 accepts a static class holding only extension methods")]
    public Task AcceptsAStaticClassHoldingOnlyExtensionMethods() =>
        Verify.AnalyzerAsync<DomainStaticClassAnalyzer>("""
            namespace Shop.Orders;

            public sealed class Order
            {
            }

            public static class OrderExtensions
            {
                public static bool IsEmpty(this Order order) => true;
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1018 reports a static class mixing an extension method with a helper method.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1018 reports a static class mixing an extension method with a helper")]
    public Task ReportsAStaticClassMixingAnExtensionMethodWithAHelper() =>
        Verify.AnalyzerAsync<DomainStaticClassAnalyzer>("""
            namespace Shop.Orders;

            public sealed class Order
            {
            }

            public static class {|LS1018:OrderHelpers|}
            {
                public static bool IsEmpty(this Order order) => true;

                public static int Total(int first, int second) => first + second;
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1018 reports a nested static helper class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1018 reports a nested static helper class")]
    public Task ReportsANestedStaticHelperClass() =>
        Verify.AnalyzerAsync<DomainStaticClassAnalyzer>("""
            namespace Shop.Orders;

            public sealed class OrderBook
            {
                public static class {|LS1018:NestedTotals|}
                {
                    public static int Total(int first, int second) => first + second;
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1018 reports a non-static class whose declared members are all static, a constructor aside.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1018 reports a class that declares only static members")]
    public Task ReportsAClassThatDeclaresOnlyStaticMembers() =>
        Verify.AnalyzerAsync<DomainStaticClassAnalyzer>("""
            namespace Shop.Orders;

            internal sealed class {|LS1018:OrderTotals|}
            {
                public OrderTotals()
                {
                }

                public const int Limit = 10;

                public static int Total(int first, int second) => first + second;
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1018 accepts a class with an instance member beside its static members.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1018 accepts a class with an instance member beside static members")]
    public Task AcceptsAClassWithAnInstanceMemberBesideStaticMembers() =>
        Verify.AnalyzerAsync<DomainStaticClassAnalyzer>("""
            namespace Shop.Orders;

            internal sealed class OrderTotals
            {
                public static OrderTotals Standard { get; } = new();

                public int Total(int first, int second) => first + second;
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1018 accepts a derived class that declares only a constructor and a static factory, such as a refusal.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1018 accepts a derived class with only a static factory")]
    public Task AcceptsADerivedClassWithOnlyAStaticFactory() =>
        Verify.AnalyzerAsync<DomainStaticClassAnalyzer>("""
            namespace Shop.Orders;

            public sealed class OrderNotFoundException : System.Exception
            {
                private OrderNotFoundException(string message)
                    : base(message)
                {
                }

                public static OrderNotFoundException For(int order) => new($"Order {order} was not found.");
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1018 stays quiet outside Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1018 stays quiet outside Domain")]
    public Task StaysQuietOutsideDomain() =>
        Verify.AnalyzerAsync<DomainStaticClassAnalyzer>("""
            namespace Shop.Orders;

            public static class OrderTotals
            {
                public static int Total(int first, int second) => first + second;
            }
            """, path: "Shop.Spending/Application/Source.cs");
}
