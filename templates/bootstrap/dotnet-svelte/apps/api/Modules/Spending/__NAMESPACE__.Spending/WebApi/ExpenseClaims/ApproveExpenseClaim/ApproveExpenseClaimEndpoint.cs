using LiteBus.Commands.Abstractions;
using LiteBus.Extensions.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using __NAMESPACE__.Spending.Application.ExpenseClaims.ApproveExpenseClaim;
using __NAMESPACE__.Spending.Contracts.ExpenseClaims;

namespace __NAMESPACE__.Spending.WebApi.ExpenseClaims.ApproveExpenseClaim;

/// <summary>
///     HTTP endpoint approving a submitted expense claim for reimbursement.
/// </summary>
/// <implements>use-case/spending.approve-expense-claim</implements>
internal sealed class ApproveExpenseClaimEndpoint : ISpendingEndpoint
{
    /// <inheritdoc />
    public void MapEndpoint(IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);

        routes.MapPost("/api/spending/claims/{claimId:guid}/approve", HandleAsync)
            .WithName("ApproveExpenseClaim")
            .WithTags("Spending")
            .WithSummary("Approves a submitted expense claim.")
            .Produces<ApproveExpenseClaimResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> HandleAsync(
        Guid claimId,
        ICommandMediator commands,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var command = new ApproveExpenseClaimCommand
        {
            ClaimId = ExpenseClaimId.From(claimId),
        };

        var result = await commands.TrySendAsync(command, cancellationToken: cancellationToken).ConfigureAwait(false);
        return result.ToHttpResult(
            httpContext,
            static value => TypedResults.Ok(
                new ApproveExpenseClaimResponse
                {
                    ClaimId = value!.ClaimId.Value,
                    State = value.State,
                    ApprovedAt = value.ApprovedAt,
                }));
    }
}
