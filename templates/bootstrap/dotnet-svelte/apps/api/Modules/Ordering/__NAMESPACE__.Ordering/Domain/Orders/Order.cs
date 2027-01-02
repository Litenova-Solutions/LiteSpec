using __NAMESPACE__.Kernel.Domain;
using __NAMESPACE__.Kernel.Values;
using __NAMESPACE__.Ordering.Contracts.Orders;
using __NAMESPACE__.Ordering.Domain.Orders.Events;
using __NAMESPACE__.Ordering.Domain.Orders.Exceptions;
using __NAMESPACE__.Ordering.Domain.Orders.States;

namespace __NAMESPACE__.Ordering.Domain.Orders;

/// <summary>
///     Customer order tracking reference, exact half-up VAT totals, cumulative partial refunds,
///     and strictly forward draft, confirmed, and refunded lifecycle states.
/// </summary>
/// <remarks>
///     <para>
///         Lifecycle transitions move strictly forward: <see cref="OrderDraftState" /> to
///         <see cref="OrderConfirmedState" /> via <see cref="Confirm" />, and partial or full
///         refunds via <see cref="Refund" /> moving to <see cref="OrderRefundedState" /> once
///         cumulative refunds equal <see cref="OrderTotals.GrossTotal" />.
///     </para>
///     <para>
///         Cumulative refunded amounts never exceed <see cref="OrderTotals.GrossTotal" />.
///     </para>
/// </remarks>
/// <implements>aggregate/ordering.order</implements>
internal sealed class Order : AggregateRoot<OrderId>
{
    private Order(
        OrderId id,
        OrderReference reference,
        OrderTotals totals,
        DateTimeOffset placedAt)
        : base(id)
    {
        Reference = reference;
        Totals = totals;
        State = new OrderDraftState();
        PlacedAt = placedAt;
    }

    /// <summary>
    ///     Validated short reference or summary identifying the order.
    /// </summary>
    public OrderReference Reference { get; private set; }

    /// <summary>
    ///     Exact subtotal, VAT, captured gross total, and cumulative refunded breakdown.
    /// </summary>
    public OrderTotals Totals { get; private set; }

    /// <summary>
    ///     Current lifecycle state carrying confirmation and full-refund timestamps once reached.
    /// </summary>
    public OrderState State { get; private set; }

    /// <summary>
    ///     UTC timestamp when the order was placed.
    /// </summary>
    public DateTimeOffset PlacedAt { get; private set; }

    /// <summary>
    ///     Places a new customer order in <see cref="OrderDraftState" /> with exact half-up VAT totals.
    /// </summary>
    /// <remarks>
    ///     Validates that <paramref name="subtotal" /> is strictly positive, calculates VAT and gross
    ///     totals via <see cref="OrderTotals.Calculate" />, and raises <see cref="OrderPlacedDomainEvent" />.
    /// </remarks>
    /// <param name="id">New unique identifier allocated for this order.</param>
    /// <param name="reference">Validated short order reference.</param>
    /// <param name="subtotal">Strictly positive net subtotal before VAT.</param>
    /// <param name="vatRatePercent">VAT percentage between 0 and 30 inclusive.</param>
    /// <param name="placedAt">UTC timestamp when the order is placed.</param>
    /// <returns>The newly placed <see cref="Order" /> aggregate.</returns>
    /// <exception cref="OrderAmountInvalidDomainException">
    ///     Thrown when <paramref name="subtotal" /> is zero or negative or <paramref name="vatRatePercent" /> is outside 0..30.
    /// </exception>
    /// <implements>use-case/ordering.place-order</implements>
    public static Order Place(
        OrderId id,
        OrderReference reference,
        Money subtotal,
        decimal vatRatePercent,
        DateTimeOffset placedAt)
    {
        var totals = OrderTotals.Calculate(subtotal, vatRatePercent);
        var order = new Order(id, reference, totals, placedAt);
        order.RaiseDomainEvent(new OrderPlacedDomainEvent
        {
            OrderId = order.Id,
            GrossTotal = order.Totals.GrossTotal,
            PlacedAt = order.PlacedAt,
        });
        return order;
    }

    /// <summary>
    ///     Confirms a drafted order for fulfillment and payment capture.
    /// </summary>
    /// <remarks>
    ///     Transitions <see cref="State" /> from <see cref="OrderDraftState" /> to
    ///     <see cref="OrderConfirmedState" /> and raises <see cref="OrderConfirmedDomainEvent" />.
    /// </remarks>
    /// <param name="confirmedAt">UTC timestamp when the order is confirmed.</param>
    /// <exception cref="OrderStateTransitionInvalidDomainException">
    ///     Thrown when the order is already confirmed or refunded.
    /// </exception>
    /// <implements>use-case/ordering.confirm-order</implements>
    public void Confirm(DateTimeOffset confirmedAt)
    {
        if (State is not OrderDraftState)
        {
            throw new OrderStateTransitionInvalidDomainException();
        }

        State = new OrderConfirmedState(confirmedAt);
        RaiseDomainEvent(new OrderConfirmedDomainEvent
        {
            OrderId = Id,
            ConfirmedAt = confirmedAt,
        });
    }

    /// <summary>
    ///     Records a partial or full refund against a confirmed order without exceeding its gross total.
    /// </summary>
    /// <remarks>
    ///     Enforces <see cref="OrderConfirmedState" /> and caps cumulative refunds at
    ///     <see cref="OrderTotals.GrossTotal" />. Moves to <see cref="OrderRefundedState" /> once
    ///     <see cref="OrderTotals.RefundedAmount" /> equals <see cref="OrderTotals.GrossTotal" />.
    /// </remarks>
    /// <param name="amount">Strictly positive gross amount to refund in the order currency.</param>
    /// <param name="refundedAt">UTC timestamp when the refund is recorded.</param>
    /// <exception cref="OrderStateTransitionInvalidDomainException">
    ///     Thrown when the order is still a draft or has already been fully refunded.
    /// </exception>
    /// <exception cref="OrderAmountInvalidDomainException">
    ///     Thrown when <paramref name="amount" /> is not positive or uses a different currency.
    /// </exception>
    /// <exception cref="OrderRefundExceedsTotalDomainException">
    ///     Thrown when cumulative refunds would exceed <see cref="OrderTotals.GrossTotal" />.
    /// </exception>
    /// <implements>use-case/ordering.refund-order</implements>
    public void Refund(Money amount, DateTimeOffset refundedAt)
    {
        if (State is not OrderConfirmedState confirmed)
        {
            throw new OrderStateTransitionInvalidDomainException();
        }

        Totals = Totals.WithRefund(amount);
        if (Totals.RefundedAmount == Totals.GrossTotal)
        {
            State = new OrderRefundedState(confirmed.ConfirmedAt, refundedAt);
        }

        RaiseDomainEvent(new OrderRefundedDomainEvent
        {
            OrderId = Id,
            RefundAmount = amount,
            RefundedAt = refundedAt,
        });
    }
}
