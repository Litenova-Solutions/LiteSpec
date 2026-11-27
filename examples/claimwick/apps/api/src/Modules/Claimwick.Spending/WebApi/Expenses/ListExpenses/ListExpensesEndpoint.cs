using System.Security.Claims;
using Claimwick.Platform.Http;
using Claimwick.Spending.Application.Expenses.ListExpenses;
using Claimwick.Spending.WebApi.Expenses.ListExpenses.Models;
using LiteBus.Queries.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Claimwick.Spending.WebApi.Expenses.ListExpenses;

/// <implements>use-case/spending.list-expenses</implements>
internal sealed class ListExpensesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/expenses", HandleAsync)
            .WithName("ListExpenses")
            .WithSummary("List the signed-in employee's expenses, newest first.")
            .Produces<ListExpensesResponseModel>(StatusCodes.Status200OK);
    }

    private static async Task<Ok<ListExpensesResponseModel>> HandleAsync(
        ClaimsPrincipal user,
        IQueryMediator mediator,
        CancellationToken cancellationToken)
    {
        // The reader is the signed-in employee, read from verified claims, never from the query string.
        var employeeId = Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var result = await mediator.QueryAsync(new ListExpensesQuery(employeeId), cancellationToken);

        return TypedResults.Ok(new ListExpensesResponseModel(
            result.Expenses
                .Select(expense => new ExpenseResponseItemModel(
                    expense.ExpenseId.Value,
                    expense.Amount,
                    expense.Currency,
                    expense.State,
                    expense.SubmittedAt))
                .ToList()));
    }
}
