using System.Runtime.CompilerServices;
using LiteBus.Queries.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using __NAMESPACE__.Ordering.Application.Orders.ListOrders;

namespace __NAMESPACE__.Ordering.WebApi.Orders.ListOrders;

/// <summary>
///     HTTP endpoint streaming customer orders ordered newest first.
/// </summary>
/// <implements>use-case/ordering.list-orders</implements>
internal sealed class ListOrdersEndpoint : IOrderingEndpoint
{
    /// <inheritdoc />
    public void MapEndpoint(IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);

        routes.MapGet("/api/ordering/orders", HandleAsync)
            .WithName("ListOrders")
            .WithTags("Ordering")
            .WithSummary("Streams all customer orders ordered newest first.")
            .Produces<IAsyncEnumerable<ListOrdersResponseItem>>(StatusCodes.Status200OK);
    }

    private static async IAsyncEnumerable<ListOrdersResponseItem> HandleAsync(
        IQueryMediator queries,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var item in queries.StreamAsync(new ListOrdersQuery(), cancellationToken).ConfigureAwait(false))
        {
            yield return new ListOrdersResponseItem
            {
                OrderId = item.OrderId,
                Reference = item.Reference,
                Subtotal = item.Subtotal,
                VatAmount = item.VatAmount,
                GrossTotal = item.GrossTotal,
                RefundedAmount = item.RefundedAmount,
                Currency = item.Currency,
                State = item.State,
                PlacedAt = item.PlacedAt,
            };
        }
    }
}
