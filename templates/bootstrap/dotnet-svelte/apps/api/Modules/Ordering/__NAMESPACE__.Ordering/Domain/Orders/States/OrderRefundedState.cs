namespace __NAMESPACE__.Ordering.Domain.Orders.States;

/// <summary>
///     Terminal fully refunded order state reached once cumulative refunds equal the captured gross total.
/// </summary>
/// <param name="ConfirmedAt">UTC timestamp when the order was confirmed.</param>
/// <param name="RefundedAt">UTC timestamp when the final refund settled the full gross total.</param>
internal sealed record OrderRefundedState(DateTimeOffset ConfirmedAt, DateTimeOffset RefundedAt) : OrderState
{
    /// <inheritdoc />
    public override string Code => "refunded";
}
