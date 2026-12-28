using LiteBus.Commands.Abstractions;
using LiteBus.Extensions.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using __NAMESPACE__.Ordering.Application.Orders.ConfirmOrder;
using __NAMESPACE__.Ordering.Contracts.Orders;

namespace __NAMESPACE__.Ordering.WebApi.Orders.ConfirmOrder;

/// <summary>
///     HTTP endpoint confirming a drafted customer order.
/// </summary>
/// <implements>use-case/ordering.confirm-order</implements>
internal sealed class ConfirmOrderEndpoint : IOrderingEndpoint
{
    /// <inheritdoc />
    public void MapEndpoint(IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);

        routes.MapPost("/api/ordering/orders/{orderId:guid}/confirm", HandleAsync)
            .WithName("ConfirmOrder")
            .WithTags("Ordering")
            .WithSummary("Confirms a drafted customer order for fulfillment.")
            .Produces<ConfirmOrderResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> HandleAsync(
        Guid orderId,
        ICommandMediator commands,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var command = new ConfirmOrderCommand { OrderId = OrderId.From(orderId) };
        var result = await commands.TrySendAsync(command, cancellationToken: cancellationToken).ConfigureAwait(false);
        return result.ToHttpResult(
            httpContext,
            static value => TypedResults.Ok(new ConfirmOrderResponse
            {
                OrderId = value!.OrderId.Value,
                State = value.State,
                ConfirmedAt = value.ConfirmedAt,
            }));
    }
}
