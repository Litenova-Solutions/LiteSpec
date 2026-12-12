using Claimwick.Platform.Http;
using Claimwick.Spending.Application.UseCases.Expenses.ListExpenses.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.ListExpenses.Inputs;
using Claimwick.Spending.Application.UseCases.Expenses.ListExpenses;
using Claimwick.Spending.WebApi.Expenses.ListExpenses.Responses;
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
            .Produces<ListExpensesResponse>(StatusCodes.Status200OK);
    }

    private static async Task<Ok<ListExpensesResponse>> HandleAsync(
        VerifiedSession session,
        string? state,
        IQueryMediator mediator,
        CancellationToken cancellationToken)
    {
        // The reader is the signed-in employee, read from the verified session, never from the query string.
        var employeeId = session.EmployeeId;
        var result = await mediator.QueryAsync(new ListExpensesQuery(employeeId, state), cancellationToken);

        return TypedResults.Ok(new ListExpensesResponse(
            result.Expenses
                .Select(expense => new ListExpensesResponseItem(
                    expense.ExpenseId.Value,
                    expense.Description,
                    expense.Amount,
                    expense.State,
                    expense.SubmittedAt,
                    expense.HasReceipt))
                .ToList()));
    }
}
