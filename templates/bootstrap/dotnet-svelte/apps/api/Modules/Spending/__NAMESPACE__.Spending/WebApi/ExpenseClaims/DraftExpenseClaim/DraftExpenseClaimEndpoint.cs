using LiteBus.Commands.Abstractions;
using LiteBus.Extensions.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using __NAMESPACE__.Spending.Application.ExpenseClaims.DraftExpenseClaim;

namespace __NAMESPACE__.Spending.WebApi.ExpenseClaims.DraftExpenseClaim;

/// <summary>
///     HTTP endpoint drafting a new employee expense claim.
/// </summary>
/// <implements>use-case/spending.draft-expense-claim</implements>
internal sealed class DraftExpenseClaimEndpoint : ISpendingEndpoint
{
    /// <inheritdoc />
    public void MapEndpoint(IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);

        routes.MapPost("/api/spending/claims", HandleAsync)
            .WithName("DraftExpenseClaim")
            .WithTags("Spending")
            .WithSummary("Drafts a new employee expense claim.")
            .Produces<DraftExpenseClaimResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }

    private static async Task<IResult> HandleAsync(
        DraftExpenseClaimRequest request,
        ICommandMediator commands,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var command = new DraftExpenseClaimCommand
        {
            Title = request.Title,
            Amount = request.Amount,
            CurrencyCode = request.CurrencyCode,
            ReceiptReference = request.ReceiptReference,
        };

        var result = await commands.TrySendAsync(command, cancellationToken: cancellationToken).ConfigureAwait(false);
        return result.ToHttpResult(
            httpContext,
            static value => TypedResults.Created(
                $"/api/spending/claims/{value!.ClaimId.Value:D}",
                new DraftExpenseClaimResponse
                {
                    ClaimId = value.ClaimId.Value,
                    Title = value.Title,
                    State = value.State,
                }));
    }
}
