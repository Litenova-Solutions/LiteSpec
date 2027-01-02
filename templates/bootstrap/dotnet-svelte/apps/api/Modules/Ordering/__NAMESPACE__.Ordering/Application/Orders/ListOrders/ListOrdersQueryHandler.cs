using LiteBus.Queries.Abstractions;
using LitePersist.Abstractions.Sessions;
using __NAMESPACE__.Ordering.Domain.Orders;

namespace __NAMESPACE__.Ordering.Application.Orders.ListOrders;

/// <summary>
///     Streams orders directly through the LitePersist read session ordered newest first.
/// </summary>
/// <implements>use-case/ordering.list-orders</implements>
internal sealed class ListOrdersQueryHandler : IStreamQueryHandler<ListOrdersQuery, ListOrdersQueryResult>
{
    private readonly IReadSession _readSession;

    /// <summary>
    ///     Creates a new <see cref="ListOrdersQueryHandler" /> instance.
    /// </summary>
    /// <param name="readSession">LitePersist read session.</param>
    public ListOrdersQueryHandler(IReadSession readSession)
    {
        ArgumentNullException.ThrowIfNull(readSession);
        _readSession = readSession;
    }

    /// <inheritdoc />
    public IAsyncEnumerable<ListOrdersQueryResult> StreamAsync(
        ListOrdersQuery query,
        CancellationToken cancellationToken = default) =>
        _readSession.Query<Order>()
            .OrderByDescending(static o => o.PlacedAt)
            .StreamAsync(cancellationToken)
            .Select(static o => new ListOrdersQueryResult
            {
                OrderId = o.Id.Value,
                Reference = o.Reference.Value,
                Subtotal = o.Totals.Subtotal.Amount,
                VatAmount = o.Totals.VatAmount.Amount,
                GrossTotal = o.Totals.GrossTotal.Amount,
                RefundedAmount = o.Totals.RefundedAmount.Amount,
                Currency = o.Totals.GrossTotal.Currency.Code,
                State = o.State.Code,
                PlacedAt = o.PlacedAt,
            });
}
