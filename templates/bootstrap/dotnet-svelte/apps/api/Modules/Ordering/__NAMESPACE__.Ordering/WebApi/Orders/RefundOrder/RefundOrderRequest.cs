namespace __NAMESPACE__.Ordering.WebApi.Orders.RefundOrder;

/// <summary>
///     HTTP request payload issuing a partial or full refund against a confirmed order.
/// </summary>
public sealed class RefundOrderRequest
{
    /// <summary>
    ///     Strictly positive gross monetary amount to refund.
    /// </summary>
    public required decimal Amount { get; init; }
}
