using __NAMESPACE__.Kernel.Values;
using __NAMESPACE__.Ordering.Contracts.Orders;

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
    public required OrderId OrderId { get; init; }

    /// <summary>
    ///     Order reference text.
    /// </summary>
    public required string Reference { get; init; }

    /// <summary>
    ///     Net subtotal before VAT.
    /// </summary>
    public required Money Subtotal { get; init; }

    /// <summary>
    ///     Calculated VAT amount.
    /// </summary>
    public required Money VatAmount { get; init; }

    /// <summary>
    ///     Captured gross total including VAT.
    /// </summary>
    public required Money GrossTotal { get; init; }

    /// <summary>
    ///     Cumulative gross amount refunded so far.
    /// </summary>
    public required Money RefundedAmount { get; init; }

    /// <summary>
    ///     Current lifecycle state code.
    /// </summary>
    public required string State { get; init; }

    /// <summary>
    ///     UTC timestamp when the order was placed.
    /// </summary>
    public required DateTimeOffset PlacedAt { get; init; }
}
