using Claimwick.Platform.Http;
using Claimwick.Spending.Contracts.Expenses;
using Claimwick.Spending.Contracts.Expenses.ReadExpense.Inputs;
using Claimwick.Spending.WebApi.Expenses.ReadExpense.Responses;
using LiteBus.Queries.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

/// <implements>use-case/spending.read-expense</implements>
internal sealed class ReadExpenseEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/expenses/{expenseId}", HandleAsync)
            .WithName("ReadExpense")
            .WithSummary("Read one expense with its state, amount, submission time and approval.")
            .Produces<ReadExpenseResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<Results<Ok<ReadExpenseResponse>, NotFound>> HandleAsync(
        ExpenseId expenseId,
        IQueryMediator mediator,
        CancellationToken cancellationToken)
    {
        var expense = await mediator.QueryAsync(new ReadExpenseQuery(expenseId), cancellationToken);
        if (expense is null)
        {
            return TypedResults.NotFound();
        }

        var approval = expense.Approval is null
            ? null
            : new ReadExpenseResponseApproval(expense.Approval.ApprovedAt, expense.Approval.ApprovedBy);
        return TypedResults.Ok(new ReadExpenseResponse(
            expense.ExpenseId.Value,
            expense.Description,
            expense.State,
            expense.Amount,
            expense.SubmittedAt,
            approval));
    }
}
