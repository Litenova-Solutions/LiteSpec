namespace __NAMESPACE__.Ordering.Application.Orders.ListOrders;

/// <summary>
///     One projected customer order item streamed by <see cref="ListOrdersQuery" />.
/// </summary>
/// <implements>use-case/ordering.list-orders#outputs</implements>
internal sealed class ListOrdersQueryResult
{
    /// <summary>
    ///     Order identifier.
    /// </summary>
    public required Guid OrderId { get; init; }

    /// <summary>
    ///     Order reference text.
    /// </summary>
    public required string Reference { get; init; }

    /// <summary>
    ///     Net subtotal before VAT.
    /// </summary>
    public required decimal Subtotal { get; init; }

    /// <summary>
    ///     Calculated VAT amount.
    /// </summary>
    public required decimal VatAmount { get; init; }

    /// <summary>
    ///     Captured gross total including VAT.
    /// </summary>
    public required decimal GrossTotal { get; init; }

    /// <summary>
    ///     Cumulative gross amount refunded so far.
    /// </summary>
    public required decimal RefundedAmount { get; init; }

    /// <summary>
    ///     ISO 4217 currency code.
    /// </summary>
    public required string Currency { get; init; }

    /// <summary>
    ///     Current lifecycle state code.
    /// </summary>
    public required string State { get; init; }

    /// <summary>
    ///     UTC timestamp when the order was placed.
    /// </summary>
    public required DateTimeOffset PlacedAt { get; init; }
}
