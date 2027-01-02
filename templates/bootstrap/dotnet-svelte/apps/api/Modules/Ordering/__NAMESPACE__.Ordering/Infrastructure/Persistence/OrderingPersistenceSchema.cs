namespace __NAMESPACE__.Ordering.Infrastructure.Persistence;

/// <summary>
///     Shared physical schema, table, column, and index names for the Ordering module persistence maps.
/// </summary>
internal static class OrderingPersistenceSchema
{
    /// <summary>Schema name owning Ordering tables.</summary>
    public const string SchemaName = "ordering";

    /// <summary>Orders document table name.</summary>
    public const string OrdersTable = "orders";

    /// <summary>Physical column names on the Orders table.</summary>
    internal static class Columns
    {
        /// <summary>Indexed lifecycle state code column.</summary>
        public const string StateCode = "state_code";

        /// <summary>Indexed order placement timestamp column.</summary>
        public const string PlacedAt = "placed_at";
    }

    /// <summary>Physical index names on the Orders table.</summary>
    internal static class Indexes
    {
        /// <summary>Composite index over state code ascending and placed timestamp descending.</summary>
        public const string OrdersStatePlaced = "ix_orders_state_placed";
    }
}
