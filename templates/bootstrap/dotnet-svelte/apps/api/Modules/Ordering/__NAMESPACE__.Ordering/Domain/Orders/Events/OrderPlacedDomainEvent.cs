using __NAMESPACE__.Kernel.Domain;
using __NAMESPACE__.Kernel.Values;
using __NAMESPACE__.Ordering.Contracts.Orders;

namespace __NAMESPACE__.Ordering.Domain.Orders.Events;

/// <summary>
///     Raised when a new customer order is placed in <c>draft</c> state with calculated VAT totals.
/// </summary>
/// <implements>domain-event/order.placed</implements>
internal sealed class OrderPlacedDomainEvent : IDomainEvent
{
    /// <summary>
    ///     Identifier of the placed order.
    /// </summary>
    public required OrderId OrderId { get; init; }

    /// <summary>
    ///     Calculated gross total including VAT.
    /// </summary>
    public required Money GrossTotal { get; init; }

    /// <summary>
    ///     UTC timestamp when the order was placed.
    /// </summary>
    public required DateTimeOffset PlacedAt { get; init; }
}
