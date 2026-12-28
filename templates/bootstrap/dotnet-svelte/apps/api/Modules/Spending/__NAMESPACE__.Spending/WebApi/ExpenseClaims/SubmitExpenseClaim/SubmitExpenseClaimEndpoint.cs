using LiteBus.Commands.Abstractions;
using LiteBus.Extensions.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using __NAMESPACE__.Spending.Application.ExpenseClaims.SubmitExpenseClaim;
using __NAMESPACE__.Spending.Contracts.ExpenseClaims;

namespace __NAMESPACE__.Spending.WebApi.ExpenseClaims.SubmitExpenseClaim;

/// <summary>
///     HTTP endpoint submitting a drafted expense claim for manager approval.
/// </summary>
/// <implements>use-case/spending.submit-expense-claim</implements>
internal sealed class SubmitExpenseClaimEndpoint : ISpendingEndpoint
{
    /// <inheritdoc />
    public void MapEndpoint(IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);

        routes.MapPost("/api/spending/claims/{claimId:guid}/submit", HandleAsync)
            .WithName("SubmitExpenseClaim")
            .WithTags("Spending")
            .WithSummary("Submits a drafted expense claim after checking the receipt threshold.")
            .Produces<SubmitExpenseClaimResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }

    private static async Task<IResult> HandleAsync(
        Guid claimId,
        ICommandMediator commands,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var command = new SubmitExpenseClaimCommand
        {
            ClaimId = ExpenseClaimId.From(claimId),
        };

        var result = await commands.TrySendAsync(command, cancellationToken: cancellationToken).ConfigureAwait(false);
        return result.ToHttpResult(
            httpContext,
            static value => TypedResults.Ok(
                new SubmitExpenseClaimResponse
                {
                    ClaimId = value!.ClaimId.Value,
                    State = value.State,
                    SubmittedAt = value.SubmittedAt,
                }));
    }
}
