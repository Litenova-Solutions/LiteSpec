using LiteBus.Commands.Abstractions;
using LiteBus.Extensions.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using __NAMESPACE__.Ordering.Application.Orders.RefundOrder;
using __NAMESPACE__.Ordering.Contracts.Orders;

namespace __NAMESPACE__.Ordering.WebApi.Orders.RefundOrder;

/// <summary>
///     HTTP endpoint issuing a capped partial or full refund against a confirmed order.
/// </summary>
/// <implements>use-case/ordering.refund-order</implements>
internal sealed class RefundOrderEndpoint : IOrderingEndpoint
{
    /// <inheritdoc />
    public void MapEndpoint(IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);

        routes.MapPost("/api/ordering/orders/{orderId:guid}/refund", HandleAsync)
            .WithName("RefundOrder")
            .WithTags("Ordering")
            .WithSummary("Issues a partial or full refund capped at the order gross total.")
            .Produces<RefundOrderResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }

    private static async Task<IResult> HandleAsync(
        Guid orderId,
        RefundOrderRequest request,
        ICommandMediator commands,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var command = new RefundOrderCommand
        {
            OrderId = OrderId.From(orderId),
            Amount = request.Amount,
        };

        var result = await commands.TrySendAsync(command, cancellationToken: cancellationToken).ConfigureAwait(false);
        return result.ToHttpResult(
            httpContext,
            static value => TypedResults.Ok(new RefundOrderResponse
            {
                OrderId = value!.OrderId.Value,
                State = value.State,
                RefundedAmount = value.RefundedAmount.Amount,
                RemainingRefundable = value.RemainingRefundable.Amount,
                RefundedAt = value.RefundedAt,
            }));
    }
}
