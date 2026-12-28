namespace LiteSpec.Maintain.Rules;

/// <summary>
///     Curated compact before/after C# snippets attached to key Roslyn rules in
///     <c>RoslynRuleCatalog.generated.cs</c> and <c>docs/reference/rules.json</c>.
/// </summary>
internal static class RuleExamples
{
    /// <summary>One invalid/valid example pair for a rule.</summary>
    /// <param name="Invalid">Compact code that violates the rule.</param>
    /// <param name="Valid">Compact code that satisfies the rule.</param>
    internal sealed record Pair(string Invalid, string Valid);

    /// <summary>Curated Storefront examples keyed by Roslyn rule ID.</summary>
    private static readonly Dictionary<string, Pair> ById = new(StringComparer.Ordinal)
    {
        ["LS1002"] = new(
            """
            public enum OrderStatus { Draft, Confirmed, Refunded }
            """,
            """
            internal abstract record OrderState : IDomainState
            {
                public abstract string Code { get; }
            }

            internal sealed record OrderDraftState : OrderState
            {
                public override string Code => "draft";
            }
            """),
        ["LS1008"] = new(
            """
            internal sealed record OrderSubtotal { public double Total { get; init; } }
            """,
            """
            internal sealed record OrderSubtotal : IValueObject
            {
                private OrderSubtotal(decimal value) { Value = value; }
                public decimal Value { get; }
                public static OrderSubtotal Create(decimal value) => new(value);
            }
            """),
        ["LS1009"] = new(
            """
            public void Confirm() => ConfirmedAt = DateTimeOffset.UtcNow;
            """,
            """
            public void Confirm(DateTimeOffset confirmedAt) => ConfirmedAt = confirmedAt;
            """),
        ["LS1012"] = new(
            """
            public record struct OrderId(Guid Value);
            """,
            """
            public readonly record struct OrderId : ITypedId, IParsable<OrderId>
            {
                private OrderId(Guid value) { Value = value; }
                public Guid Value { get; }
                public static OrderId New() => new(Guid.CreateVersion7());
                public static OrderId From(Guid value) =>
                    value == Guid.Empty ? throw new ArgumentException("Empty id.", nameof(value)) : new(value);
            }
            """),
        ["LS1015"] = new(
            """
            internal sealed record OrderReference : IValueObject
            {
                public OrderReference(string value) { Value = value; }
                public string Value { get; set; }
            }
            """,
            """
            internal sealed record OrderReference : IValueObject
            {
                private OrderReference(string value) { Value = value; }
                public string Value { get; }
                public static OrderReference Create(string value) => new(value.Trim());
            }
            """),
        ["LS2001"] = new(
            """
            public class PlaceOrderCommandHandler : ICommandHandler<PlaceOrderCommand, PlaceOrderCommandResult> { }
            """,
            """
            internal sealed class PlaceOrderCommandHandler : ICommandHandler<PlaceOrderCommand, PlaceOrderCommandResult> { }
            """),
        ["LS2003"] = new(
            """
            [ApiController]
            public sealed class OrdersController : ControllerBase { }
            """,
            """
            internal sealed class PlaceOrderEndpoint : IOrderingEndpoint
            {
                public void MapEndpoint(IEndpointRouteBuilder endpoints) =>
                    endpoints.MapPost("/api/ordering/orders", HandleAsync).WithName("PlaceOrder");
            }
            """),
        ["LS2004"] = new(
            """
            internal sealed class PlaceOrderCommandHandler(IDocumentSession session)
            {
                public Task HandleAsync(PlaceOrderCommand command, CancellationToken ct) =>
                    session.StoreAsync(order, ct);
            }
            """,
            """
            internal sealed class PlaceOrderCommandHandler(IOrderRepository orders)
            {
                public Task HandleAsync(PlaceOrderCommand command, CancellationToken ct) =>
                    orders.StoreAsync(order, ct);
            }
            """),
        ["LS2018"] = new(
            """
            // In Application/Orders/PlaceOrder/PlaceOrderCommandHandler.cs
            using Microsoft.AspNetCore.Http;
            """,
            """
            // Keep HTTP binding in WebApi/Orders/PlaceOrder/PlaceOrderEndpoint.cs
            // and pass a pure PlaceOrderCommand into Application.
            """),
        ["LS2022"] = new(
            """
            await _eventMediator.PublishAsync(new OrderConfirmedIntegrationEvent(order.Id), cancellationToken);
            """,
            """
            // Raise the domain event inside the aggregate root;
            // the outbox pipeline stages and publishes integration events on commit.
            order.Confirm(confirmedAt);
            """),
        ["LS2076"] = new(
            """
            var label = state switch
            {
                OrderDraftState => "draft",
                _ => throw new InvalidOperationException("Unexpected state."),
            };
            """,
            """
            var label = state switch
            {
                OrderDraftState => "draft",
                _ => throw new UnreachableException($"Unexpected state {state.GetType().Name}."),
            };
            """),
        ["LS2098"] = new(
            """
            // Application/Orders/PlaceOrder/PlaceOrderCommandHandler.cs
            internal sealed class PlaceOrderCommandHandler { }
            file static class PlaceOrderHelper { }
            """,
            """
            // Keep one primary type per file and move business logic into Domain.
            internal sealed class PlaceOrderCommandHandler { }
            """),
        ["LS2099"] = new(
            """
            internal interface IOrderRepository
            {
                internal sealed record LookupFilter(string Status);
            }
            """,
            """
            internal interface IOrderRepository
            {
                Task<Order?> GetByIdAsync(OrderId id, CancellationToken cancellationToken);
            }
            """),
        ["LS2100"] = new(
            """
            public async Task<RefundOrderCommandResult> HandleAsync(RefundOrderCommand cmd, CancellationToken ct)
            {
                var total = 0m;
                foreach (var line in cmd.Lines) { total += line.Amount; }
                // ...
            }
            """,
            """
            public async Task<RefundOrderCommandResult> HandleAsync(RefundOrderCommand cmd, CancellationToken ct)
            {
                var order = await _orders.GetByIdAsync(cmd.OrderId, ct)
                    ?? throw new OrderNotFoundDomainException(cmd.OrderId);
                order.Refund(Money.Create(cmd.Amount, Currency.Euro), _clock.GetUtcNow());
                await _orders.StoreAsync(order, ct);
                return new RefundOrderCommandResult { OrderId = order.Id, State = order.State.Code };
            }
            """),
        ["LS2101"] = new(
            """
            internal sealed class ListOrdersQueryHandler(IOrderRepository orders) { }
            """,
            """
            internal sealed class ListOrdersQueryHandler(IReadSession readSession) { }
            """),
        ["LS2102"] = new(
            """
            internal sealed class ConfirmOrderCommandHandler(IMessageContext<ConfirmContext> context) { }
            """,
            """
            internal sealed class ConfirmOrderCommandHandler(IOrderRepository orders, TimeProvider clock) { }
            """),
        ["LS2103"] = new(
            """
            // Domain/Orders/ValueObjects/OrderReference.cs
            // Application/Settings/OrderingOptions.cs
            // Infrastructure/Persistence/Maps/OrderDocumentMap.cs
            """,
            """
            // Domain/Orders/OrderReference.cs
            // Options/OrderingOptions.cs
            // Infrastructure/Persistence/Orders/OrderDocumentMap.cs
            """),
        ["LS2104"] = new(
            """
            namespace Storefront.Ordering.Options;

            internal class OrderingOptions
            {
                public decimal DefaultVatRatePercent { get; init; } = 21m;
            }
            """,
            """
            namespace Storefront.Ordering.Options;

            public sealed class OrderingOptions
            {
                public const string SectionName = "Ordering";
                public decimal DefaultVatRatePercent { get; init; } = 21m;
            }
            """),
        ["LS2105"] = new(
            """
            // Domain/Payments/StripeChargeReference.cs
            internal sealed record StripeChargeReference { public string ChargeId { get; init; } = string.Empty; }
            """,
            """
            // Domain/Payments/PaymentExternalReference.cs
            internal sealed record PaymentExternalReference : IValueObject
            {
                public PaymentProvider Provider { get; }
                public string ExternalId { get; }
            }
            """),
        ["LS3011"] = new(
            """
            // Placeholder file with comments only and zero type declarations.
            """,
            """
            // Delete unused files rather than leaving empty comment husks in source trees.
            """),
        ["LS4001"] = new(
            """
            [Test]
            public void PlaceOrderRuns()
            {
                var order = Order.Place(OrderId.New(), OrderReference.Create("ORD-1"), Money.Create(100m, Currency.Euro), 21m, fixedNow);
            }
            """,
            """
            [Test]
            public void PlaceOrderStartsInDraftState()
            {
                var order = Order.Place(OrderId.New(), OrderReference.Create("ORD-1"), Money.Create(100m, Currency.Euro), 21m, fixedNow);
                Expect.That(order.State.Code).IsEqualTo("draft");
            }
            """),
        ["LS4002"] = new(
            """
            using Moq;

            internal sealed class InMemoryOrderRepository : IOrderRepository { }
            """,
            """
            [Test]
            [UseFixture<OrderingDatabaseFixture>(Isolation = IsolationMode.Savepoint)]
            public async ValueTask ConfirmsAgainstRealPostgresAsync(FixtureLease<OrderingDbState> db, CancellationToken ct)
            {
                await using var host = OrderingHostFactory.CreateHost(db.State.ConnectionString);
                // Exercise real LiteBus + LitePersist + PostgreSQL 18
            }
            """),
        ["LS4003"] = new(
            """
            [Simulation(Runs = 100, MaxSteps = 100)]
            public ValueTask SimulatesPrivateFake(SimulationContext sim, CancellationToken ct)
            {
                var fake = new PrivateFakeOrder();
                Expect.That(fake.Total).IsAtLeast(0);
                return ValueTask.CompletedTask;
            }
            """,
            """
            [Simulation(Runs = 100, MaxSteps = 100)]
            public ValueTask SimulatesRealOrderAggregate(SimulationContext sim, CancellationToken ct)
            {
                var machine = new StateMachine<OrderUniverse>(
                    createInitialState: static () => new OrderUniverse(),
                    actions: RealOrderActions(),
                    invariants: RealOrderInvariants());
                return machine.RunAsync(sim, ct);
            }
            """),
        ["LS4004"] = new(
            """
            [Test]
            public async ValueTask WaitsOnRealClockAsync()
            {
                var now = DateTimeOffset.UtcNow;
                await Task.Delay(250);
                Expect.That(now.Year).IsGreaterThan(2020);
            }
            """,
            """
            [Test]
            public async ValueTask AdvancesDeterministicClockAsync(CancellationToken ct)
            {
                var clock = new SimulatedClock(new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.Zero));
                clock.Advance(TimeSpan.FromMinutes(5));
                await outbox.DrainToSettledAsync(cancellationToken: ct);
                Expect.That(clock.GetUtcNow().Minute).IsEqualTo(5);
            }
            """),
        ["LS4005"] = new(
            """
            [Test]
            public async ValueTask SpinsUpPerTestContainerAsync()
            {
                await using var container = new PostgreSqlBuilder().Build();
                await container.StartAsync();
            }
            """,
            """
            public sealed class OrderingDatabaseFixture(PostgresServer server)
                : PostgresTemplate<OrderingDbState>(server) { }
            """),
        ["LS4007"] = new(
            """
            [Test]
            public void NegatedRefusalCheck(string code)
            {
                Expect.That(code).IsNotEqualTo(OrderingRefusalCodes.OrderRefundExceedsTotal);
            }
            """,
            """
            [Test]
            public void PositiveRefusalCheck(string code)
            {
                Expect.That(code).IsEqualTo(OrderingRefusalCodes.OrderRefundExceedsTotal);
            }
            """),
    };

    /// <summary>Looks up a curated invalid/valid example pair for <paramref name="ruleId" />.</summary>
    /// <param name="ruleId">The Roslyn rule ID.</param>
    /// <returns>The example pair, or null when no example is registered.</returns>
    public static Pair? Find(string ruleId) => ById.TryGetValue(ruleId, out var pair) ? pair : null;
}
