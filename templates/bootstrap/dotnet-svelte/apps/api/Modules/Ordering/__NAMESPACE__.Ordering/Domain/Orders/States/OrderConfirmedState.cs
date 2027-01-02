namespace __NAMESPACE__.Ordering.Domain.Orders.States;

/// <summary>
///     Confirmed order state eligible for partial or full refunds up to its gross total.
/// </summary>
internal sealed record OrderConfirmedState : OrderState
{
    /// <summary>
    ///     Creates a confirmed order lifecycle state.
    /// </summary>
    /// <param name="confirmedAt">Timestamp when the order was confirmed.</param>
    public OrderConfirmedState(DateTimeOffset confirmedAt)
    {
        ConfirmedAt = confirmedAt;
    }

    /// <summary>
    ///     Timestamp when the order was confirmed.
    /// </summary>
    public DateTimeOffset ConfirmedAt { get; }

    /// <inheritdoc />
    public override string Code => "confirmed";
}
