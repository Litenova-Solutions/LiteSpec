namespace __NAMESPACE__.Ordering.Domain.Orders.States;

/// <summary>
///     Confirmed order state eligible for partial or full refunds up to its gross total.
/// </summary>
/// <param name="ConfirmedAt">UTC timestamp when the order was confirmed.</param>
internal sealed record OrderConfirmedState(DateTimeOffset ConfirmedAt) : OrderState
{
    /// <inheritdoc />
    public override string Code => "confirmed";
}
