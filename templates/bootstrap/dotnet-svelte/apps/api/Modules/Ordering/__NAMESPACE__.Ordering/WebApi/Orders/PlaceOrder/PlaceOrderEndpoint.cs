using LiteBus.Commands.Abstractions;
using LiteBus.Extensions.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using __NAMESPACE__.Ordering.Application.Orders.PlaceOrder;

namespace __NAMESPACE__.Ordering.WebApi.Orders.PlaceOrder;

/// <summary>
///     HTTP endpoint placing a new customer order with VAT calculation.
/// </summary>
/// <implements>use-case/ordering.place-order</implements>
internal sealed class PlaceOrderEndpoint : IOrderingEndpoint
{
    /// <inheritdoc />
    public void MapEndpoint(IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);

        routes.MapPost("/api/ordering/orders", HandleAsync)
            .WithName("PlaceOrder")
            .WithTags("Ordering")
            .WithSummary("Places a new customer order and calculates VAT totals.")
            .Produces<PlaceOrderResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }

    private static async Task<IResult> HandleAsync(
        PlaceOrderRequest request,
        ICommandMediator commands,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var command = new PlaceOrderCommand
        {
            Reference = request.Reference,
            Subtotal = request.Subtotal,
            CurrencyCode = request.CurrencyCode,
        };

        var result = await commands.TrySendAsync(command, cancellationToken: cancellationToken).ConfigureAwait(false);
        return result.ToHttpResult(
            httpContext,
            static value => TypedResults.Created(
                $"/api/ordering/orders/{value!.OrderId.Value:D}",
                new PlaceOrderResponse
                {
                    OrderId = value.OrderId.Value,
                    Reference = value.Reference,
                    VatAmount = value.VatAmount.Amount,
                    GrossTotal = value.GrossTotal.Amount,
                    State = value.State,
                }));
    }
}
