using System.Runtime.CompilerServices;
using LiteBus.Queries.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using __NAMESPACE__.Spending.Application.ExpenseClaims.ListExpenseClaims;

namespace __NAMESPACE__.Spending.WebApi.ExpenseClaims.ListExpenseClaims;

/// <summary>
///     HTTP endpoint streaming all expense claims ordered newest first.
/// </summary>
/// <implements>use-case/spending.list-expense-claims</implements>
internal sealed class ListExpenseClaimsEndpoint : ISpendingEndpoint
{
    /// <inheritdoc />
    public void MapEndpoint(IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);

        routes.MapGet("/api/spending/claims", HandleAsync)
            .WithName("ListExpenseClaims")
            .WithTags("Spending")
            .WithSummary("Streams all expense claims ordered newest first.")
            .Produces<IAsyncEnumerable<ListExpenseClaimsResponseItem>>(StatusCodes.Status200OK);
    }

    private static async IAsyncEnumerable<ListExpenseClaimsResponseItem> HandleAsync(
        IQueryMediator queries,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var item in queries.StreamAsync(new ListExpenseClaimsQuery(), cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            yield return new ListExpenseClaimsResponseItem
            {
                ClaimId = item.ClaimId.Value,
                Title = item.Title,
                Amount = item.Amount.Amount,
                Currency = item.Amount.Currency.Code,
                ReceiptReference = item.ReceiptReference,
                State = item.State,
                DraftedAt = item.DraftedAt,
            };
        }
    }
}
