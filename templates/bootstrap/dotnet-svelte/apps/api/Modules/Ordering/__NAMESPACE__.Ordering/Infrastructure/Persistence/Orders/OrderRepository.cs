using LitePersist.Abstractions.Sessions;
using __NAMESPACE__.Ordering.Contracts.Orders;
using __NAMESPACE__.Ordering.Domain.Orders;
using __NAMESPACE__.Ordering.Domain.Orders.Exceptions;

namespace __NAMESPACE__.Ordering.Infrastructure.Persistence.Orders;

/// <summary>
///     LitePersist write-side repository for <see cref="Order" /> aggregates.
/// </summary>
internal sealed class OrderRepository : IOrderRepository
{
    private readonly IWriteSession _session;

    /// <summary>
    ///     Creates a repository over the active LitePersist write session.
    /// </summary>
    /// <param name="session">The active write session.</param>
    public OrderRepository(IWriteSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
    }

    /// <inheritdoc />
    public async Task<Order> GetByIdAsync(OrderId id, CancellationToken cancellationToken = default) =>
        await _session.FindAsync<Order>(id.Value, cancellationToken).ConfigureAwait(false)
        ?? throw new OrderNotFoundDomainException();

    /// <inheritdoc />
    public void Store(Order order) => _session.Store(order);
}
