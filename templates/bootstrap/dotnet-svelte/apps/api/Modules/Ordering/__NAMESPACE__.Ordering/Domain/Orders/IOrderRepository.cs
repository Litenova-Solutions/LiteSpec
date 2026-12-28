using __NAMESPACE__.Ordering.Contracts.Orders;
using __NAMESPACE__.Ordering.Domain.Orders.Exceptions;

namespace __NAMESPACE__.Ordering.Domain.Orders;

/// <summary>
///     Write-side persistence port for <see cref="Order" /> aggregates.
/// </summary>
internal interface IOrderRepository
{
    /// <summary>
    ///     Loads an order by identifier or throws when absent.
    /// </summary>
    /// <param name="id">The order identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The matching <see cref="Order" /> aggregate.</returns>
    /// <exception cref="OrderNotFoundDomainException">Thrown when no order exists for <paramref name="id" />.</exception>
    Task<Order> GetByIdAsync(OrderId id, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Stages <paramref name="order" /> for persistence inside the active unit of work.
    /// </summary>
    /// <param name="order">The order aggregate to insert or update.</param>
    void Store(Order order);
}
