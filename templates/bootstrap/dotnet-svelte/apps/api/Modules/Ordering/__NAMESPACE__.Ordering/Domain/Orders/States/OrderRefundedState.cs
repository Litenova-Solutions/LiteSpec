namespace __NAMESPACE__.Ordering.Domain.Orders.States;

/// <summary>
///     Terminal fully refunded order state reached once cumulative refunds equal the captured gross total.
/// </summary>
internal sealed record OrderRefundedState : OrderState
{
    /// <summary>
    ///     Creates a refunded order lifecycle state.
    /// </summary>
    /// <param name="confirmedAt">Timestamp when the order was confirmed.</param>
    /// <param name="refundedAt">Timestamp when the final refund settled the full gross total.</param>
    public OrderRefundedState(DateTimeOffset confirmedAt, DateTimeOffset refundedAt)
    {
        ConfirmedAt = confirmedAt;
        RefundedAt = refundedAt;
    }

    /// <summary>
    ///     Timestamp when the order was confirmed.
    /// </summary>
    public DateTimeOffset ConfirmedAt { get; }

    /// <summary>
    ///     Timestamp when the final refund settled the full gross total.
    /// </summary>
    public DateTimeOffset RefundedAt { get; }

    /// <inheritdoc />
    public override string Code => "refunded";
}
