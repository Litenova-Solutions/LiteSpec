namespace __NAMESPACE__.Ordering.WebApi.Orders.RefundOrder;

/// <summary>
///     HTTP response payload returned after applying a partial or full refund to an order.
/// </summary>
public sealed class RefundOrderResponse
{
    /// <summary>
    ///     Refunded order identifier.
    /// </summary>
    public required Guid OrderId { get; init; }

    /// <summary>
    ///     Current lifecycle state code.
    /// </summary>
    public required string State { get; init; }

    /// <summary>
    ///     Cumulative gross amount refunded after this operation.
    /// </summary>
    public required decimal RefundedAmount { get; init; }

    /// <summary>
    ///     Remaining gross amount eligible for future refunds.
    /// </summary>
    public required decimal RemainingRefundable { get; init; }

    /// <summary>
    ///     UTC timestamp when the refund was recorded.
    /// </summary>
    public required DateTimeOffset RefundedAt { get; init; }
}
