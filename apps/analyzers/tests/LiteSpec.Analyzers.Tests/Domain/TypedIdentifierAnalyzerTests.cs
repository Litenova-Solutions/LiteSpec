using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Domain;

/// <summary>Tests for LS1012, strongly typed identifiers.</summary>
public sealed class TypedIdentifierAnalyzerTests
{
    /// <summary>LS1012 accepts a readonly record struct wrapping one Guid, implementing ITypedId and IParsable with a private constructor and a Guid.Empty guard.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers</proves>
    [Fact(DisplayName = "LS1012 accepts a readonly record struct wrapping one Guid")]
    public Task AcceptsAReadonlyRecordStruct() =>
        Verify.AnalyzerAsync<TypedIdentifierAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public interface ITypedId
            {
                Guid Value { get; }
            }

            public abstract class AggregateRoot<TId>
            {
                protected AggregateRoot(TId id) { Id = id; }
                public TId Id { get; }
            }

            public readonly record struct OrderId : ITypedId, IParsable<OrderId>
            {
                private OrderId(Guid value)
                {
                    Value = value;
                }

                public Guid Value { get; }

                public static OrderId From(Guid value)
                {
                    if (value == Guid.Empty)
                    {
                        throw new ArgumentException("The order identifier is empty.", nameof(value));
                    }

                    return new OrderId(value);
                }

                public static OrderId Parse(string value, IFormatProvider? provider) => From(Guid.Parse(value));

                public static bool TryParse(string? value, IFormatProvider? provider, out OrderId result)
                {
                    if (Guid.TryParse(value, out var parsed) && parsed != Guid.Empty)
                    {
                        result = new OrderId(parsed);
                        return true;
                    }

                    result = default;
                    return false;
                }
            }

            public sealed class Order : AggregateRoot<OrderId>
            {
                public Order(OrderId id) : base(id) { }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1012 reports a record class identifier.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers</proves>
    [Fact(DisplayName = "LS1012 reports a record class identifier")]
    public Task ReportsARecordClass() =>
        Verify.AnalyzerAsync<TypedIdentifierAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public abstract class AggregateRoot<TId>
            {
                protected AggregateRoot(TId id) { Id = id; }
                public TId Id { get; }
            }

            public record {|LS1012:OrderId|}(Guid Value);

            public sealed class Order : AggregateRoot<OrderId>
            {
                public Order(OrderId id) : base(id) { }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1012 reports a record struct without readonly.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers</proves>
    [Fact(DisplayName = "LS1012 reports a record struct without readonly")]
    public Task ReportsARecordStructWithoutReadonly() =>
        Verify.AnalyzerAsync<TypedIdentifierAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public record struct {|LS1012:OrderId|}(Guid Value);
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1012 reports an identifier wrapping two values.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers</proves>
    [Fact(DisplayName = "LS1012 reports an identifier wrapping two values")]
    public Task ReportsAnIdentifierWithTwoValues() =>
        Verify.AnalyzerAsync<TypedIdentifierAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public readonly record struct {|LS1012:OrderId|}(Guid First, Guid Second);
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1012 reports an identifier wrapping a string.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers</proves>
    [Fact(DisplayName = "LS1012 reports an identifier wrapping a string")]
    public Task ReportsAnIdentifierWithAStringValue() =>
        Verify.AnalyzerAsync<TypedIdentifierAnalyzer>("""
            namespace Shop.Orders;

            public readonly record struct {|LS1012:OrderId|}(string Value);
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1012 reports an identifier with an implicit conversion.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers</proves>
    [Fact(DisplayName = "LS1012 reports an identifier with an implicit conversion")]
    public Task ReportsAnIdentifierWithAnImplicitConversion() =>
        Verify.AnalyzerAsync<TypedIdentifierAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public readonly record struct {|LS1012:OrderId|}(Guid Value)
            {
                public static implicit operator Guid(OrderId id) => id.Value;
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1012 accepts an identifier with an explicit conversion.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers</proves>
    [Fact(DisplayName = "LS1012 accepts an identifier with an explicit conversion")]
    public Task AcceptsAnIdentifierWithAnExplicitConversion() =>
        Verify.AnalyzerAsync<TypedIdentifierAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public interface ITypedId
            {
                Guid Value { get; }
            }

            public readonly record struct OrderId : ITypedId, IParsable<OrderId>
            {
                private OrderId(Guid value)
                {
                    Value = value;
                }

                public Guid Value { get; }

                public static explicit operator Guid(OrderId id) => id.Value;

                public static OrderId From(Guid value)
                {
                    if (value == Guid.Empty)
                    {
                        throw new ArgumentException("The order identifier is empty.", nameof(value));
                    }

                    return new OrderId(value);
                }

                public static OrderId Parse(string value, IFormatProvider? provider) => From(Guid.Parse(value));

                public static bool TryParse(string? value, IFormatProvider? provider, out OrderId result)
                {
                    if (Guid.TryParse(value, out var parsed) && parsed != Guid.Empty)
                    {
                        result = new OrderId(parsed);
                        return true;
                    }

                    result = default;
                    return false;
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1012 reports a Guid used directly as the identity.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers</proves>
    [Fact(DisplayName = "LS1012 reports a Guid used directly as the identity")]
    public Task ReportsAGuidUsedDirectlyAsTheIdentity() =>
        Verify.AnalyzerAsync<TypedIdentifierAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public abstract class AggregateRoot<TId>
            {
                protected AggregateRoot(TId id) { Id = id; }
                public TId Id { get; }
            }

            public sealed class Order : {|LS1012:AggregateRoot<Guid>|}
            {
                public Order(Guid id) : base(id) { }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1012 accepts a child entity with a typed identity.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers</proves>
    [Fact(DisplayName = "LS1012 accepts a child entity with a typed identity")]
    public Task AcceptsAChildEntityWithATypedIdentity() =>
        Verify.AnalyzerAsync<TypedIdentifierAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public interface ITypedId
            {
                Guid Value { get; }
            }

            public abstract class Entity<TId>
            {
                protected Entity(TId id) { Id = id; }
                public TId Id { get; }
            }

            public readonly record struct OrderLineId : ITypedId, IParsable<OrderLineId>
            {
                private OrderLineId(Guid value)
                {
                    Value = value;
                }

                public Guid Value { get; }

                public static OrderLineId From(Guid value)
                {
                    if (value == Guid.Empty)
                    {
                        throw new ArgumentException("The order line identifier is empty.", nameof(value));
                    }

                    return new OrderLineId(value);
                }

                public static OrderLineId Parse(string value, IFormatProvider? provider) => From(Guid.Parse(value));

                public static bool TryParse(string? value, IFormatProvider? provider, out OrderLineId result)
                {
                    if (Guid.TryParse(value, out var parsed) && parsed != Guid.Empty)
                    {
                        result = new OrderLineId(parsed);
                        return true;
                    }

                    result = default;
                    return false;
                }
            }

            public sealed class OrderLine : Entity<OrderLineId>
            {
                public OrderLine(OrderLineId id) : base(id) { }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1012 reports a Guid used directly as a child entity identity.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers</proves>
    [Fact(DisplayName = "LS1012 reports a Guid used directly as a child entity identity")]
    public Task ReportsAGuidUsedDirectlyAsAChildEntityIdentity() =>
        Verify.AnalyzerAsync<TypedIdentifierAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public abstract class Entity<TId>
            {
                protected Entity(TId id) { Id = id; }
                public TId Id { get; }
            }

            public sealed class OrderLine : {|LS1012:Entity<Guid>|}
            {
                public OrderLine(Guid id) : base(id) { }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1012 ignores identifiers outside Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers</proves>
    [Fact(DisplayName = "LS1012 ignores identifiers outside Domain")]
    public Task IgnoresIdentifiersOutsideDomain() =>
        Verify.AnalyzerAsync<TypedIdentifierAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public abstract class AggregateRoot<TId>
            {
                protected AggregateRoot(TId id) { Id = id; }
                public TId Id { get; }
            }

            public record struct OrderId(Guid Value);

            public sealed class Order : AggregateRoot<Guid>
            {
                public Order(Guid id) : base(id) { }
            }
            """, assemblyName: "Shop.WebApi");

    /// <summary>LS1012 reports an identifier that does not implement ITypedId.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers</proves>
    [Fact(DisplayName = "LS1012 reports an identifier that does not implement ITypedId")]
    public Task ReportsAnIdentifierWithoutTheTypedIdContract() =>
        Verify.AnalyzerAsync<TypedIdentifierAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public readonly record struct {|LS1012:OrderId|} : IParsable<OrderId>
            {
                private OrderId(Guid value)
                {
                    Value = value;
                }

                public Guid Value { get; }

                public static OrderId From(Guid value)
                {
                    if (value == Guid.Empty)
                    {
                        throw new ArgumentException("The order identifier is empty.", nameof(value));
                    }

                    return new OrderId(value);
                }

                public static OrderId Parse(string value, IFormatProvider? provider) => From(Guid.Parse(value));

                public static bool TryParse(string? value, IFormatProvider? provider, out OrderId result)
                {
                    if (Guid.TryParse(value, out var parsed) && parsed != Guid.Empty)
                    {
                        result = new OrderId(parsed);
                        return true;
                    }

                    result = default;
                    return false;
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1012 reports an identifier that does not implement IParsable of itself.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers</proves>
    [Fact(DisplayName = "LS1012 reports an identifier that does not implement IParsable of itself")]
    public Task ReportsAnIdentifierWithoutParsable() =>
        Verify.AnalyzerAsync<TypedIdentifierAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public interface ITypedId
            {
                Guid Value { get; }
            }

            public readonly record struct {|LS1012:OrderId|} : ITypedId
            {
                private OrderId(Guid value)
                {
                    Value = value;
                }

                public Guid Value { get; }

                public static OrderId From(Guid value)
                {
                    if (value == Guid.Empty)
                    {
                        throw new ArgumentException("The order identifier is empty.", nameof(value));
                    }

                    return new OrderId(value);
                }

                public static OrderId Parse(string value, IFormatProvider? provider) => From(Guid.Parse(value));

                public static bool TryParse(string? value, IFormatProvider? provider, out OrderId result)
                {
                    if (Guid.TryParse(value, out var parsed) && parsed != Guid.Empty)
                    {
                        result = new OrderId(parsed);
                        return true;
                    }

                    result = default;
                    return false;
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1012 reports an identifier with a public constructor.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers</proves>
    [Fact(DisplayName = "LS1012 reports an identifier with a public constructor")]
    public Task ReportsAnIdentifierWithAPublicConstructor() =>
        Verify.AnalyzerAsync<TypedIdentifierAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public interface ITypedId
            {
                Guid Value { get; }
            }

            public readonly record struct {|LS1012:OrderId|} : ITypedId, IParsable<OrderId>
            {
                public OrderId(Guid value)
                {
                    Value = value;
                }

                public Guid Value { get; }

                public static OrderId From(Guid value)
                {
                    if (value == Guid.Empty)
                    {
                        throw new ArgumentException("The order identifier is empty.", nameof(value));
                    }

                    return new OrderId(value);
                }

                public static OrderId Parse(string value, IFormatProvider? provider) => From(Guid.Parse(value));

                public static bool TryParse(string? value, IFormatProvider? provider, out OrderId result)
                {
                    if (Guid.TryParse(value, out var parsed) && parsed != Guid.Empty)
                    {
                        result = new OrderId(parsed);
                        return true;
                    }

                    result = default;
                    return false;
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1012 reports an identifier with no Guid.Empty guard in any constructor or factory.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers</proves>
    [Fact(DisplayName = "LS1012 reports an identifier with no Guid.Empty guard")]
    public Task ReportsAnIdentifierWithoutAnEmptyGuidGuard() =>
        Verify.AnalyzerAsync<TypedIdentifierAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public interface ITypedId
            {
                Guid Value { get; }
            }

            public readonly record struct {|LS1012:OrderId|} : ITypedId, IParsable<OrderId>
            {
                private OrderId(Guid value)
                {
                    Value = value;
                }

                public Guid Value { get; }

                public static OrderId From(Guid value) => new OrderId(value);

                public static OrderId Parse(string value, IFormatProvider? provider) => From(Guid.Parse(value));

                public static bool TryParse(string? value, IFormatProvider? provider, out OrderId result)
                {
                    if (Guid.TryParse(value, out var parsed))
                    {
                        result = new OrderId(parsed);
                        return true;
                    }

                    result = default;
                    return false;
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1012 accepts an identifier whose constructor guards Guid.Empty.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers</proves>
    [Fact(DisplayName = "LS1012 accepts an identifier whose constructor guards Guid.Empty")]
    public Task AcceptsAnIdentifierGuardedInItsConstructor() =>
        Verify.AnalyzerAsync<TypedIdentifierAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public interface ITypedId
            {
                Guid Value { get; }
            }

            public readonly record struct OrderId : ITypedId, IParsable<OrderId>
            {
                private OrderId(Guid value)
                {
                    if (value == Guid.Empty)
                    {
                        throw new ArgumentException("The order identifier is empty.", nameof(value));
                    }

                    Value = value;
                }

                public Guid Value { get; }

                public static OrderId From(Guid value) => new OrderId(value);

                public static OrderId Parse(string value, IFormatProvider? provider) => From(Guid.Parse(value));

                public static bool TryParse(string? value, IFormatProvider? provider, out OrderId result)
                {
                    if (Guid.TryParse(value, out var parsed) && parsed != Guid.Empty)
                    {
                        result = new OrderId(parsed);
                        return true;
                    }

                    result = default;
                    return false;
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");
}
