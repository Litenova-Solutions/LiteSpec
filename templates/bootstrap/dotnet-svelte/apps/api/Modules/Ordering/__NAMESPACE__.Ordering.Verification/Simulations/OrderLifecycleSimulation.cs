using LiteVerify.Abstractions.Attributes;
using LiteVerify.Abstractions.Determinism;
using LiteVerify.Simulation;
using __NAMESPACE__.Kernel.Values;
using __NAMESPACE__.Ordering.Contracts;
using __NAMESPACE__.Ordering.Contracts.Orders;
using __NAMESPACE__.Ordering.Domain.Orders;
using __NAMESPACE__.Ordering.Domain.Orders.Exceptions;
using __NAMESPACE__.Ordering.Domain.Orders.States;
using __NAMESPACE__.Ordering.Options;

namespace __NAMESPACE__.Ordering.Verification.Simulations;

/// <summary>
///     Deterministic state-machine simulation driving real <see cref="Order" /> aggregates across
///     valid and adversarial place, confirm, and partial-refund sequences with <c>SimulatedClock</c>.
/// </summary>
[Tag("ordering")]
[Tag("simulation")]
public sealed class OrderLifecycleSimulation
{
    /// <summary>
    ///     Proves that no sequence of valid or adversarial operations ever regresses lifecycle state,
    ///     breaks gross-equals-subtotal-plus-VAT identity, or over-refunds a captured order.
    /// </summary>
    /// <proves>rule/order.order-state-transition-invalid</proves>
    /// <proves>rule/order.refund-never-exceeds-total</proves>
    [Simulation(Runs = 100, MaxSteps = 120)]
    public ValueTask Lifecycle_PreservesMonotonicStatesAndRefundCaps(
        SimulationContext sim,
        CancellationToken cancellationToken)
    {
        var vatRatePercent = new OrderingOptions().DefaultVatRatePercent;

        var machine = new StateMachine<OrderUniverse>(
            createInitialState: () => new OrderUniverse(vatRatePercent),
            actions:
            [
                new StateAction<OrderUniverse>("place-order", static (u, s, _) => u.Place(s)),
                new StateAction<OrderUniverse>("confirm-random", static (u, s, _) => u.ConfirmRandom(s)),
                new StateAction<OrderUniverse>("refund-random", static (u, s, _) => u.RefundRandom(s)),
                new StateAction<OrderUniverse>("advance-clock", static (_, s, _) =>
                {
                    s.Clock.Advance(TimeSpan.FromMinutes(s.Random.NextInt(1, 180)));
                    return ValueTask.CompletedTask;
                }),
            ],
            invariants:
            [
                new StateInvariant<OrderUniverse>("monotonic-states-and-refund-caps", static u =>
                {
                    foreach (var (order, highWaterStage) in u.Orders)
                    {
                        var stage = order.State switch
                        {
                            OrderDraftState => 0,
                            OrderConfirmedState => 1,
                            OrderRefundedState => 2,
                            _ => -1,
                        };

                        Expect.That(stage).IsAtLeast(highWaterStage);
                        Expect.That(order.Totals.Subtotal.IsPositive()).IsTrue();
                        Expect.That(order.Totals.GrossTotal.Amount).IsEqualTo(order.Totals.Subtotal.Amount + order.Totals.VatAmount.Amount);
                        Expect.That(order.Totals.RefundedAmount.Amount >= 0m).IsTrue();
                        Expect.That(order.Totals.RefundedAmount <= order.Totals.GrossTotal).IsTrue();
                    }
                }),
            ]);

        return machine.RunAsync(sim, cancellationToken);
    }

    private sealed class OrderUniverse
    {
        private readonly decimal _vatRatePercent;
        private readonly List<(Order Order, int HighWaterStage)> _orders = [];

        public OrderUniverse(decimal vatRatePercent)
        {
            _vatRatePercent = vatRatePercent;
        }

        public IReadOnlyList<(Order Order, int HighWaterStage)> Orders => _orders;

        public ValueTask Place(SimulationContext sim)
        {
            if (_orders.Count >= 16)
            {
                return ValueTask.CompletedTask;
            }

            var subtotalCents = sim.Random.NextInt(500, 25_000);
            var order = Order.Place(
                OrderId.New(),
                OrderReference.Create($"ORD-2026-{_orders.Count + 1:D4}"),
                Money.Create(subtotalCents / 100m, Currency.Euro),
                _vatRatePercent,
                sim.Clock.GetUtcNow());

            _orders.Add((order, 0));
            return ValueTask.CompletedTask;
        }

        public ValueTask ConfirmRandom(SimulationContext sim)
        {
            if (_orders.Count == 0)
            {
                return ValueTask.CompletedTask;
            }

            var index = sim.Random.NextInt(0, _orders.Count);
            var (order, _) = _orders[index];

            if (order.State is not OrderDraftState)
            {
                var ex = Expect.Throws<OrderStateTransitionInvalidDomainException>(
                    () => order.Confirm(sim.Clock.GetUtcNow()));
                Expect.That(ex.Code).IsEqualTo(OrderingRefusalCodes.OrderStateTransitionInvalid);
                return ValueTask.CompletedTask;
            }

            order.Confirm(sim.Clock.GetUtcNow());
            _orders[index] = (order, 1);
            return ValueTask.CompletedTask;
        }

        public ValueTask RefundRandom(SimulationContext sim)
        {
            if (_orders.Count == 0)
            {
                return ValueTask.CompletedTask;
            }

            var index = sim.Random.NextInt(0, _orders.Count);
            var (order, _) = _orders[index];
            var grossCents = (int)(order.Totals.GrossTotal.Amount * 100m);
            var requestCents = sim.Random.NextInt(1, grossCents + 500);
            var requested = Money.Create(requestCents / 100m, Currency.Euro);

            if (order.State is not OrderConfirmedState)
            {
                var ex = Expect.Throws<OrderStateTransitionInvalidDomainException>(
                    () => order.Refund(requested, sim.Clock.GetUtcNow()));
                Expect.That(ex.Code).IsEqualTo(OrderingRefusalCodes.OrderStateTransitionInvalid);
                return ValueTask.CompletedTask;
            }

            if (requested > order.Totals.RemainingRefundable)
            {
                var ex = Expect.Throws<OrderRefundExceedsTotalDomainException>(
                    () => order.Refund(requested, sim.Clock.GetUtcNow()));
                Expect.That(ex.Code).IsEqualTo(OrderingRefusalCodes.OrderRefundExceedsTotal);
                return ValueTask.CompletedTask;
            }

            order.Refund(requested, sim.Clock.GetUtcNow());
            if (order.State is OrderRefundedState)
            {
                _orders[index] = (order, 2);
            }

            return ValueTask.CompletedTask;
        }
    }
}
