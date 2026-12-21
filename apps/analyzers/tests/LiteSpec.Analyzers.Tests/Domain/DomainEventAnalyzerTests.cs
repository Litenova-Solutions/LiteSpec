using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Domain;

/// <summary>Tests for LS1007, domain events.</summary>
public sealed class DomainEventAnalyzerTests
{
    /// <summary>LS1007 accepts a sealed immutable class event with an explicit constructor.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact(DisplayName = "LS1007 accepts a sealed immutable class event with an explicit constructor")]
    public Task AcceptsImmutableSealedClassEvent() =>
        Verify.AnalyzerAsync<DomainEventAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public interface IDomainEvent;

            public readonly record struct OrderId(Guid Value);

            public sealed class OrderPlacedEvent : IDomainEvent
            {
                public OrderPlacedEvent(OrderId orderId, string note)
                {
                    OrderId = orderId;
                    Note = note;
                }

                public OrderId OrderId { get; init; }

                public string Note { get; }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1007 accepts an empty sealed class event with an explicit parameterless constructor.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact(DisplayName = "LS1007 accepts an empty sealed class event with an explicit parameterless constructor")]
    public Task AcceptsEmptySealedClassEvent() =>
        Verify.AnalyzerAsync<DomainEventAnalyzer>("""
            namespace Shop.Orders;

            public interface IDomainEvent;

            public sealed class OrderPlacedEvent : IDomainEvent
            {
                public OrderPlacedEvent()
                {
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1007 accepts a sealed class event with init, readonly and const members.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact(DisplayName = "LS1007 accepts a sealed class event with init, readonly and const members")]
    public Task AcceptsInitReadonlyAndConst() =>
        Verify.AnalyzerAsync<DomainEventAnalyzer>("""
            namespace Shop.Orders;

            public interface IDomainEvent;

            public sealed class OrderPlacedEvent : IDomainEvent
            {
                public OrderPlacedEvent(string note)
                {
                    Note = note;
                }

                public const int Version = 1;

                private readonly int _version = Version;

                public string Note { get; init; }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1007 reports a record class event.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact(DisplayName = "LS1007 reports a record class event")]
    public Task ReportsRecordClassEvent() =>
        Verify.AnalyzerAsync<DomainEventAnalyzer>("""
            namespace Shop.Orders;

            public interface IDomainEvent;

            public sealed record {|LS1007:OrderPlacedEvent|} : IDomainEvent
            {
                public string Note { get; init; } = string.Empty;
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1007 reports a sealed class event with a primary constructor.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact(DisplayName = "LS1007 reports a sealed class event with a primary constructor")]
    public Task ReportsPrimaryConstructorEvent() =>
        Verify.AnalyzerAsync<DomainEventAnalyzer>("""
            namespace Shop.Orders;

            public interface IDomainEvent;

            public sealed class {|LS1007:OrderPlacedEvent|}(string note) : IDomainEvent
            {
                public string Note { get; init; } = note;
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1007 reports a non-sealed class event.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact(DisplayName = "LS1007 reports a non-sealed class event")]
    public Task ReportsNonSealedClassEvent() =>
        Verify.AnalyzerAsync<DomainEventAnalyzer>("""
            namespace Shop.Orders;

            public interface IDomainEvent;

            public class {|LS1007:OrderPlacedEvent|} : IDomainEvent
            {
                public OrderPlacedEvent(string note)
                {
                    Note = note;
                }

                public string Note { get; init; }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1007 reports a sealed class event without an explicit constructor.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact(DisplayName = "LS1007 reports a sealed class event without an explicit constructor")]
    public Task ReportsClassWithoutExplicitConstructor() =>
        Verify.AnalyzerAsync<DomainEventAnalyzer>("""
            namespace Shop.Orders;

            public interface IDomainEvent;

            public sealed class {|LS1007:OrderPlacedEvent|} : IDomainEvent
            {
                public string Note { get; init; } = string.Empty;
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1007 reports an event with a settable property.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact(DisplayName = "LS1007 reports an event with a settable property")]
    public Task ReportsSettableProperty() =>
        Verify.AnalyzerAsync<DomainEventAnalyzer>("""
            namespace Shop.Orders;

            public interface IDomainEvent;

            public sealed class {|LS1007:OrderPlacedEvent|} : IDomainEvent
            {
                public OrderPlacedEvent(string note)
                {
                    Note = note;
                }

                public string Note { get; set; }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1007 ignores an interface deriving IDomainEvent.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact(DisplayName = "LS1007 ignores an interface deriving IDomainEvent")]
    public Task IgnoresDerivedInterface() =>
        Verify.AnalyzerAsync<DomainEventAnalyzer>("""
            namespace Shop.Orders;

            public interface IDomainEvent;

            public interface IOrderEvent : IDomainEvent;
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1007 reports an event with a mutable field.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact(DisplayName = "LS1007 reports an event with a mutable field")]
    public Task ReportsMutableField() =>
        Verify.AnalyzerAsync<DomainEventAnalyzer>("""
            namespace Shop.Orders;

            public interface IDomainEvent;

            public sealed class {|LS1007:OrderPlacedEvent|} : IDomainEvent
            {
                public OrderPlacedEvent()
                {
                }

                private int _attempts;
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1007 reports an event with a mutable static field.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact(DisplayName = "LS1007 reports an event with a mutable static field")]
    public Task ReportsMutableStaticField() =>
        Verify.AnalyzerAsync<DomainEventAnalyzer>("""
            namespace Shop.Orders;

            public interface IDomainEvent;

            public sealed class {|LS1007:OrderPlacedEvent|} : IDomainEvent
            {
                public OrderPlacedEvent(string note)
                {
                    Note = note;
                }

                public static int Attempts;

                public string Note { get; init; }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1007 reports an event that inherits a settable property from a base class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact(DisplayName = "LS1007 reports an event that inherits a settable property from a base class")]
    public Task ReportsInheritedSettableProperty() =>
        Verify.AnalyzerAsync<DomainEventAnalyzer>("""
            namespace Shop.Orders;

            public interface IDomainEvent;

            public abstract class OrderEventBase
            {
                public string Note { get; set; } = string.Empty;
            }

            public sealed class {|LS1007:OrderPlacedEvent|} : OrderEventBase, IDomainEvent
            {
                public OrderPlacedEvent()
                {
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1007 reports an event that inherits a mutable field from a base class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact(DisplayName = "LS1007 reports an event that inherits a mutable field from a base class")]
    public Task ReportsInheritedMutableField() =>
        Verify.AnalyzerAsync<DomainEventAnalyzer>("""
            namespace Shop.Orders;

            public interface IDomainEvent;

            public abstract class OrderEventBase
            {
                public int Attempts;
            }

            public sealed class {|LS1007:OrderPlacedEvent|} : OrderEventBase, IDomainEvent
            {
                public OrderPlacedEvent()
                {
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1007 accepts an event that inherits only immutable members from a base class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact(DisplayName = "LS1007 accepts an event that inherits only immutable members from a base class")]
    public Task AcceptsInheritedImmutableMembers() =>
        Verify.AnalyzerAsync<DomainEventAnalyzer>("""
            namespace Shop.Orders;

            public interface IDomainEvent;

            public abstract class OrderEventBase
            {
                protected OrderEventBase(string note)
                {
                    Note = note;
                }

                public string Note { get; init; }
            }

            public sealed class OrderPlacedEvent : OrderEventBase, IDomainEvent
            {
                public OrderPlacedEvent(string note)
                    : base(note)
                {
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1007 ignores an event outside Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact(DisplayName = "LS1007 ignores an event outside Domain")]
    public Task IgnoresEventOutsideDomain() =>
        Verify.AnalyzerAsync<DomainEventAnalyzer>("""
            namespace Shop.Orders;

            public interface IDomainEvent;

            public sealed class OrderPlacedEvent : IDomainEvent
            {
                public string Note { get; set; } = string.Empty;
            }
            """, assemblyName: "Shop.WebApi");

    /// <summary>LS1007 reports a multiply breaching event once.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact(DisplayName = "LS1007 reports a multiply breaching event once")]
    public Task ReportsMultipleBreachesOnce() =>
        Verify.AnalyzerAsync<DomainEventAnalyzer>("""
            namespace Shop.Orders;

            public interface IDomainEvent;

            public sealed class {|LS1007:OrderPlaced|} : IDomainEvent
            {
                public string Note { get; set; } = string.Empty;
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1007 reports a record struct event.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact(DisplayName = "LS1007 reports a record struct event")]
    public Task ReportsRecordStructEvent() =>
        Verify.AnalyzerAsync<DomainEventAnalyzer>("""
            namespace Shop.Orders;

            public interface IDomainEvent;

            public readonly record struct {|LS1007:OrderPlacedEvent|}(string Note) : IDomainEvent;
            """, path: "Shop.Spending/Domain/Source.cs");
}
