using LitePersist.Abstractions.Documents;
using __NAMESPACE__.Ordering.Domain.Orders;

namespace __NAMESPACE__.Ordering.Infrastructure.Persistence.Orders;

/// <summary>
///     LitePersist document mapping for <see cref="Order" /> with indexed columns for
///     compile-time LINQ queries and automatic domain event collection.
/// </summary>
internal sealed partial class OrderDocumentMap : IDocumentMap<Order>
{
    /// <inheritdoc />
    public void Configure(DocumentBuilder<Order> order)
    {
        order.ToTable("orders", schema: "ordering")
            .Global()
            .Id(static o => o.Id.Value)
            .Column("state_code", static o => o.State.Code, out var stateCode)
            .Column("placed_at", static o => o.PlacedAt, out var placedAt)
            .Index("ix_orders_state_placed", stateCode.Asc(), placedAt.Desc())
            .DomainEvents(static o => o.DomainEvents, static o => o.ClearDomainEvents());
    }
}
