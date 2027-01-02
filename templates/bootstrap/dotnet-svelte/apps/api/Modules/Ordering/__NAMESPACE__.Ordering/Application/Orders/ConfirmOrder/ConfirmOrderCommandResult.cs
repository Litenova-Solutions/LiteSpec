namespace __NAMESPACE__.Ordering.Application.Orders.ConfirmOrder;

/// <summary>
///     Result returned after confirming an order.
/// </summary>
/// <implements>use-case/ordering.confirm-order#outputs</implements>
internal sealed class ConfirmOrderCommandResult
{
    /// <summary>
    ///     Confirmed order identifier.
    /// </summary>
    public required Guid OrderId { get; init; }

    /// <summary>
    ///     Updated lifecycle state code (<c>confirmed</c>).
    /// </summary>
    public required string State { get; init; }

    /// <summary>
    ///     UTC timestamp when the order was confirmed.
    /// </summary>
    public required DateTimeOffset ConfirmedAt { get; init; }
}
