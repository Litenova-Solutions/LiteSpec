using __NAMESPACE__.Kernel.Domain;
using __NAMESPACE__.Ordering.Contracts.Orders;

namespace __NAMESPACE__.Ordering.Domain.Orders.Events;

/// <summary>
///     Raised when a drafted order is confirmed for fulfillment.
/// </summary>
/// <implements>domain-event/order.confirmed</implements>
internal sealed class OrderConfirmedDomainEvent : IDomainEvent
{
    /// <summary>
    ///     Identifier of the confirmed order.
    /// </summary>
    public required OrderId OrderId { get; init; }

    /// <summary>
    ///     UTC timestamp when the order was confirmed.
    /// </summary>
    public required DateTimeOffset ConfirmedAt { get; init; }
}
