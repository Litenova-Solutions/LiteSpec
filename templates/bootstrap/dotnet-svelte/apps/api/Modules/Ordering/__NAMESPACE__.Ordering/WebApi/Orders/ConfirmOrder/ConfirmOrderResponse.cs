namespace __NAMESPACE__.Ordering.WebApi.Orders.ConfirmOrder;

/// <summary>
///     HTTP response payload returned after confirming a draft order.
/// </summary>
public sealed class ConfirmOrderResponse
{
    /// <summary>
    ///     Confirmed order identifier.
    /// </summary>
    public required Guid OrderId { get; init; }

    /// <summary>
    ///     Updated lifecycle state code.
    /// </summary>
    public required string State { get; init; }

    /// <summary>
    ///     UTC timestamp when the order was confirmed.
    /// </summary>
    public required DateTimeOffset ConfirmedAt { get; init; }
}
