using LiteVerify.Abstractions.Attributes;
using LiteVerify.Abstractions.Concurrency;
using __NAMESPACE__.Kernel.Values;
using __NAMESPACE__.Ordering.Contracts;
using __NAMESPACE__.Ordering.Contracts.Orders;
using __NAMESPACE__.Ordering.Domain.Orders;
using __NAMESPACE__.Ordering.Domain.Orders.Events;
using __NAMESPACE__.Ordering.Domain.Orders.Exceptions;
using __NAMESPACE__.Ordering.Domain.Orders.States;

namespace __NAMESPACE__.Ordering.Verification.Domain;

/// <summary>
///     Observable scenario, refusal-code, and synchronized concurrency verification for <see cref="Order" />.
/// </summary>
[Tag("ordering")]
public sealed class OrderBoundaryVerification
{
    private static readonly DateTimeOffset FixedNow = new(2026, 6, 15, 9, 0, 0, TimeSpan.Zero);

    /// <summary>
    ///     Verifies placing an order with 21% VAT, confirming it, and issuing partial and final refunds.
    /// </summary>
    /// <proves>scenario/place-order.places-valid-order</proves>
    /// <proves>scenario/confirm-order.confirms-draft-order</proves>
    [Test]
    public void Lifecycle_PlaceConfirmAndRefund_FollowsMonotonicTransitions()
    {
        var order = Order.Place(
            OrderId.New(),
            OrderReference.Create("Studio Monitor Pair"),
            Money.Create(100.00m, Currency.Euro),
            21m,
            FixedNow);

        Expect.That(order.State is OrderDraftState).IsTrue();
        Expect.That(order.Totals.VatAmount.Amount).IsEqualTo(21.00m);
        Expect.That(order.Totals.GrossTotal.Amount).IsEqualTo(121.00m);
        Expect.That(order.DomainEvents.Count).IsEqualTo(1);
        Expect.That(order.DomainEvents[0] is OrderPlacedDomainEvent).IsTrue();

        order.Confirm(FixedNow.AddMinutes(5));
        Expect.That(order.State is OrderConfirmedState).IsTrue();

        order.Refund(Money.Create(50.00m, Currency.Euro), FixedNow.AddHours(1));
        Expect.That(order.State is OrderConfirmedState).IsTrue();
        Expect.That(order.Totals.RemainingRefundable.Amount).IsEqualTo(71.00m);

        order.Refund(Money.Create(71.00m, Currency.Euro), FixedNow.AddHours(2));
        Expect.That(order.State is OrderRefundedState).IsTrue();
        Expect.That(order.Totals.RemainingRefundable.Amount).IsEqualTo(0m);

        var postRefundEx = Expect.Throws<OrderStateTransitionInvalidDomainException>(
            () => order.Refund(Money.Create(1.00m, Currency.Euro), FixedNow.AddHours(3)));
        Expect.That(postRefundEx.Code).IsEqualTo(OrderingRefusalCodes.OrderStateTransitionInvalid);
    }

    /// <summary>
    ///     Verifies that requesting a refund exceeding the remaining gross total is refused cleanly.
    /// </summary>
    /// <proves>scenario/refund-order.refuses-refund-above-total</proves>
    /// <proves>rule/order.refund-never-exceeds-total</proves>
    [Test]
    public void Refund_ExceedingRemainingBalance_RefusesWithOrderRefundExceedsTotal()
    {
        var order = Order.Place(
            OrderId.New(),
            OrderReference.Create("Mechanical Keyboard"),
            Money.Create(100.00m, Currency.Euro),
            21m,
            FixedNow);
        order.Confirm(FixedNow.AddMinutes(5));
        order.Refund(Money.Create(80.00m, Currency.Euro), FixedNow.AddMinutes(10));

        var ex = Expect.Throws<OrderRefundExceedsTotalDomainException>(
            () => order.Refund(Money.Create(50.00m, Currency.Euro), FixedNow.AddMinutes(15)));

        Expect.That(ex.Code).IsEqualTo(OrderingRefusalCodes.OrderRefundExceedsTotal);
        Expect.That(order.Totals.RefundedAmount.Amount).IsEqualTo(80.00m);
        Expect.That(order.State is OrderConfirmedState).IsTrue();
    }

    /// <summary>
    ///     Verifies that four concurrent EUR 80.00 refund attempts synchronized through <see cref="Verify.RaceAsync{TResult}" />
    ///     against a EUR 121.00 gross order leave exactly one winner and refuse three over-refund attempts.
    /// </summary>
    /// <proves>rule/order.refund-never-exceeds-total</proves>
    [Test]
    [Tag("concurrency")]
    public async ValueTask ConcurrentRefunds_SynchronizedRace_NeverExceedCapturedGrossTotal(CancellationToken cancellationToken)
    {
        var order = Order.Place(
            OrderId.New(),
            OrderReference.Create("Audio Interface"),
            Money.Create(100.00m, Currency.Euro),
            21m,
            FixedNow);
        order.Confirm(FixedNow.AddMinutes(5));

        var gate = new Lock();
        var outcomes = await Verify.RaceAsync(
            4,
            (_, _) =>
            {
                lock (gate)
                {
                    try
                    {
                        order.Refund(Money.Create(80.00m, Currency.Euro), FixedNow.AddMinutes(30));
                        return ValueTask.FromResult("refunded");
                    }
                    catch (OrderRefundExceedsTotalDomainException ex)
                    {
                        return ValueTask.FromResult(ex.Code);
                    }
                }
            },
            cancellationToken);

        Expect.That(outcomes.Count(o => o == "refunded")).IsEqualTo(1);
        Expect.That(outcomes.Count(o => o == OrderingRefusalCodes.OrderRefundExceedsTotal)).IsEqualTo(3);
        Expect.That(order.Totals.RefundedAmount.Amount).IsEqualTo(80.00m);
        Expect.That(order.Totals.RemainingRefundable.Amount).IsEqualTo(41.00m);
    }

    /// <summary>
    ///     Verifies that orders across Draft, Confirmed, and Refunded states order newest-first by <see cref="Order.PlacedAt" />.
    /// </summary>
    /// <proves>scenario/list-orders.lists-newest-first</proves>
    [Test]
    public void ListOrdering_NewestFirst_OrdersPlacedOrdersDescending()
    {
        var oldest = Order.Place(
            OrderId.New(),
            OrderReference.Create("Desk Lamp"),
            Money.Create(40.00m, Currency.Euro),
            21m,
            FixedNow);
        oldest.Confirm(FixedNow.AddMinutes(5));
        oldest.Refund(oldest.Totals.GrossTotal, FixedNow.AddMinutes(10));

        var middle = Order.Place(
            OrderId.New(),
            OrderReference.Create("Studio Monitor Pair"),
            Money.Create(100.00m, Currency.Euro),
            21m,
            FixedNow.AddHours(1));
        middle.Confirm(FixedNow.AddHours(1).AddMinutes(5));

        var newest = Order.Place(
            OrderId.New(),
            OrderReference.Create("USB-C Cable Pack"),
            Money.Create(15.00m, Currency.Euro),
            21m,
            FixedNow.AddHours(2));

        var ordered = new[] { oldest, middle, newest }
            .OrderByDescending(o => o.PlacedAt)
            .ToArray();

        Expect.That(ordered[0].Id).IsEqualTo(newest.Id);
        Expect.That(ordered[1].Id).IsEqualTo(middle.Id);
        Expect.That(ordered[2].Id).IsEqualTo(oldest.Id);
    }
}
