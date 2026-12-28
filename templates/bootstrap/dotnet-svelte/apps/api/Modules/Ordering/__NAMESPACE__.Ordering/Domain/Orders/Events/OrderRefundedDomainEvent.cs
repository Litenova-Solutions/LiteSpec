using __NAMESPACE__.Kernel.Domain;
using __NAMESPACE__.Kernel.Values;
using __NAMESPACE__.Ordering.Contracts.Orders;

namespace __NAMESPACE__.Ordering.Domain.Orders.Events;

/// <summary>
///     Raised when a partial or full refund is recorded against a confirmed order.
/// </summary>
/// <implements>domain-event/order.refunded</implements>
internal sealed class OrderRefundedDomainEvent : IDomainEvent
{
    /// <summary>
    ///     Identifier of the refunded order.
    /// </summary>
    public required OrderId OrderId { get; init; }

    /// <summary>
    ///     Gross monetary amount refunded in this operation.
    /// </summary>
    public required Money RefundAmount { get; init; }

    /// <summary>
    ///     UTC timestamp when the refund was recorded.
    /// </summary>
    public required DateTimeOffset RefundedAt { get; init; }
}
