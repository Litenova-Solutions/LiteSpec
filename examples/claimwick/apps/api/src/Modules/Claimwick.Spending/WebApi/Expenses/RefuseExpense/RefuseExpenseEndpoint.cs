using Claimwick.Platform.Http;
using Claimwick.Spending.Application.UseCases.Expenses.RefuseExpense.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.RefuseExpense.Inputs;
using Claimwick.Spending.Application.UseCases.Expenses.RefuseExpense;
using Claimwick.Spending.Contracts.Expenses;
using LiteBus.Commands.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Claimwick.Spending.WebApi.Expenses.RefuseExpense;

/// <implements>use-case/spending.refuse-expense</implements>
internal sealed class RefuseExpenseEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/expenses/{expenseId}:refuse", HandleAsync)
            .WithName("RefuseExpense")
            .WithSummary("Refuse a submitted expense with a reason.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }

    private static async Task<NoContent> HandleAsync(
        ExpenseId expenseId,
        string reason,
        VerifiedSession session,
        ICommandMediator mediator,
        CancellationToken cancellationToken)
    {
        // The approver is the signed-in manager, read from the verified session, never from the request body.
        var approverId = session.EmployeeId;
        await mediator.SendAsync(new RefuseExpenseCommand(expenseId, approverId, reason, DateTimeOffset.UtcNow), cancellationToken);

        return TypedResults.NoContent();
    }
}
