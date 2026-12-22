using LiteSpec.Analyzers.Rules.Style;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Style;

/// <summary>Tests for LS3004, sealed concrete classes.</summary>
public sealed class SealedClassAnalyzerTests
{
    /// <summary>LS3004 accepts a sealed class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3004 accepts a sealed class")]
    public Task AcceptsASealedClass() =>
        Verify.AnalyzerAsync<SealedClassAnalyzer>("""
            namespace Shop.Orders;

            public sealed class Order { }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS3004 reports an unsealed leaf class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3004 reports an unsealed leaf class")]
    public Task ReportsAnUnsealedLeafClass() =>
        Verify.AnalyzerAsync<SealedClassAnalyzer>("""
            namespace Shop.Orders;

            public class {|LS3004:Order|} { }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS3004 accepts a base with a derived class in another file.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3004 accepts a base with a derived class in another file")]
    public Task AcceptsABaseWithADerivedClassInAnotherFile() =>
        Verify.AnalyzerAsync<SealedClassAnalyzer>(
            [
                ("Shop.Spending/Domain/Order.cs", """
                    namespace Shop.Orders;

                    public class Order { }
                    """),
                ("Shop.Spending/Domain/PriorityOrder.cs", """
                    namespace Shop.Orders;

                    public class {|LS3004:PriorityOrder|} : Order { }
                    """),
            ]);

    /// <summary>LS3004 accepts an abstract class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3004 accepts an abstract class")]
    public Task AcceptsAnAbstractClass() =>
        Verify.AnalyzerAsync<SealedClassAnalyzer>("""
            namespace Shop.Orders;

            public abstract class OrderBase { }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS3004 accepts a static class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3004 accepts a static class")]
    public Task AcceptsAStaticClass() =>
        Verify.AnalyzerAsync<SealedClassAnalyzer>("""
            namespace Shop.Orders;

            public static class OrderRules { }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS3004 accepts a class with a virtual member.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3004 accepts a class with a virtual member")]
    public Task AcceptsAClassWithAVirtualMember() =>
        Verify.AnalyzerAsync<SealedClassAnalyzer>("""
            namespace Shop.Orders;

            public class Recorder
            {
                public virtual void Save() { }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS3004 accepts a class with a protected member.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3004 accepts a class with a protected member")]
    public Task AcceptsAClassWithAProtectedMember() =>
        Verify.AnalyzerAsync<SealedClassAnalyzer>("""
            namespace Shop.Orders;

            public class Recorder
            {
                protected void Save() { }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS3004 reports an unsealed record class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3004 reports an unsealed record class")]
    public Task ReportsAnUnsealedRecordClass() =>
        Verify.AnalyzerAsync<SealedClassAnalyzer>("""
            namespace Shop.Orders;

            public record {|LS3004:Order|}(int Id);
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS3004 accepts a sealed record class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3004 accepts a sealed record class")]
    public Task AcceptsASealedRecordClass() =>
        Verify.AnalyzerAsync<SealedClassAnalyzer>("""
            namespace Shop.Orders;

            public sealed record Order(int Id);
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS3004 ignores a record struct.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3004 ignores a record struct")]
    public Task IgnoresARecordStruct() =>
        Verify.AnalyzerAsync<SealedClassAnalyzer>("""
            namespace Shop.Orders;

            public readonly record struct Money(decimal Amount);
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS3004 reports an unsealed attribute class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3004 reports an unsealed attribute class")]
    public Task ReportsAnUnsealedAttributeClass() =>
        Verify.AnalyzerAsync<SealedClassAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public class {|LS3004:ValidateAttribute|} : Attribute { }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS3004 accepts a partial class sealed in any part.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3004 accepts a partial class sealed in any part")]
    public Task AcceptsAPartialClassSealedInAnyPart() =>
        Verify.AnalyzerAsync<SealedClassAnalyzer>(
            [
                ("Shop.Spending/Domain/Order.cs", """
                    namespace Shop.Orders;

                    public sealed partial class Order { }
                    """),
                ("Shop.Spending/Domain/Order.State.cs", """
                    namespace Shop.Orders;

                    public partial class Order { }
                    """),
            ]);

    /// <summary>LS3004 ignores the Program composition marker.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3004 ignores the Program composition marker")]
    public Task IgnoresTheProgramCompositionMarker() =>
        Verify.AnalyzerAsync<SealedClassAnalyzer>("""
            namespace Shop.Api;

            public class Program { }
            """, assemblyName: "Shop.WebApi");

    /// <summary>LS3004 ignores a breach in a file the layer rules cannot place.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3004 ignores a breach in a file the layer rules cannot place")]
    public Task IgnoresABreachInAnUnplacedFile() =>
        Verify.AnalyzerAsync<SealedClassAnalyzer>("""
            namespace Shop.Orders;

            public class Order { }
            """, assemblyName: "Shop.Unknown");

}
