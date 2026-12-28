using __NAMESPACE__.Kernel.Values;
using __NAMESPACE__.Ordering.Contracts.Orders;

namespace __NAMESPACE__.Ordering.Application.Orders.RefundOrder;

/// <summary>
///     Result returned after recording a partial or full refund against an order.
/// </summary>
/// <implements>use-case/ordering.refund-order#outputs</implements>
internal sealed class RefundOrderCommandResult
{
    /// <summary>
    ///     Refunded order identifier.
    /// </summary>
    public required OrderId OrderId { get; init; }

    /// <summary>
    ///     Current lifecycle state code (<c>confirmed</c> for partial refund, <c>refunded</c> once fully refunded).
    /// </summary>
    public required string State { get; init; }

    /// <summary>
    ///     Cumulative gross amount refunded after this operation.
    /// </summary>
    public required Money RefundedAmount { get; init; }

    /// <summary>
    ///     Remaining gross amount still refundable after this operation.
    /// </summary>
    public required Money RemainingRefundable { get; init; }

    /// <summary>
    ///     UTC timestamp when the refund was recorded.
    /// </summary>
    public required DateTimeOffset RefundedAt { get; init; }
}
