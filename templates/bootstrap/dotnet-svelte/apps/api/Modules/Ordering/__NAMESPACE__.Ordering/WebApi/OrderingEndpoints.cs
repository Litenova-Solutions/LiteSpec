using Microsoft.AspNetCore.Routing;
using __NAMESPACE__.Ordering.WebApi.Orders.ConfirmOrder;
using __NAMESPACE__.Ordering.WebApi.Orders.ListOrders;
using __NAMESPACE__.Ordering.WebApi.Orders.PlaceOrder;
using __NAMESPACE__.Ordering.WebApi.Orders.RefundOrder;

namespace __NAMESPACE__.Ordering.WebApi;

/// <summary>
///     Explicit, reflection-free registration for all Ordering HTTP endpoints.
/// </summary>
/// <implements>module/ordering</implements>
internal static class OrderingEndpoints
{
    private static readonly IOrderingEndpoint[] All =
    [
        new PlaceOrderEndpoint(),
        new ConfirmOrderEndpoint(),
        new RefundOrderEndpoint(),
        new ListOrdersEndpoint(),
    ];

    /// <summary>
    ///     Maps all Ordering vertical-slice HTTP endpoints onto <paramref name="routes" />.
    /// </summary>
    /// <param name="routes">The ASP.NET Core endpoint route builder.</param>
    /// <returns>The route builder for chaining.</returns>
    public static IEndpointRouteBuilder MapOrderingEndpoints(this IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);

        for (var i = 0; i < All.Length; i++)
        {
            All[i].MapEndpoint(routes);
        }

        return routes;
    }
}
