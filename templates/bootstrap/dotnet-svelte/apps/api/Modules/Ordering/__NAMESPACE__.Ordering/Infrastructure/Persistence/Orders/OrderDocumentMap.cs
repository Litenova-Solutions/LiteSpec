using LitePersist.Abstractions.Documents;
using __NAMESPACE__.Ordering.Domain.Orders;
using __NAMESPACE__.Ordering.Infrastructure.Persistence;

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
        order.ToTable(OrderingPersistenceSchema.OrdersTable, schema: OrderingPersistenceSchema.SchemaName)
            .Global()
            .Id(static o => o.Id.Value)
            .Column(OrderingPersistenceSchema.Columns.StateCode, static o => o.State.Code, out var stateCode)
            .Column(OrderingPersistenceSchema.Columns.PlacedAt, static o => o.PlacedAt, out var placedAt)
            .Index(OrderingPersistenceSchema.Indexes.OrdersStatePlaced, stateCode.Asc(), placedAt.Desc())
            .DomainEvents(static o => o.DomainEvents, static o => o.ClearDomainEvents());
    }
}
