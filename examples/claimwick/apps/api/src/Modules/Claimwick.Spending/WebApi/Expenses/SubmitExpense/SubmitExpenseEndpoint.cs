using Claimwick.Platform.Http;
using Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;
using Claimwick.Spending.WebApi.Expenses.SubmitExpense.Responses;
using Claimwick.Spending.WebApi.Expenses.SubmitExpense.Requests;
using Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense;
using Claimwick.Spending.Contracts.Expenses;
using Claimwick.Spending.Domain.Receipts.Values;
using LiteBus.Commands.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense;

/// <implements>use-case/spending.submit-expense</implements>
internal sealed class SubmitExpenseEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/expenses", HandleAsync)
            .WithName("SubmitExpense")
            .WithSummary("Submit a work expense.")
            .Produces<SubmitExpenseResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }

    private static async Task<Results<Created<SubmitExpenseResponse>, ProblemHttpResult>> HandleAsync(
        SubmitExpenseRequest request,
        VerifiedSession session,
        ICommandMediator mediator,
        CancellationToken cancellationToken)
    {
        // The submitter is the signed-in employee, read from the verified session, never from the request body.
        var employeeId = session.EmployeeId;
        var result = await mediator.SendAsync(
            new SubmitExpenseCommand(ExpenseId.From(Guid.CreateVersion7()), employeeId, request.Description, request.Amount, request.Currency, ToReceiptId(request.ReceiptId), DateTimeOffset.UtcNow),
            cancellationToken);

        return TypedResults.Created(
            $"/api/expenses/{result.ExpenseId}",
            new SubmitExpenseResponse(result.ExpenseId.Value));
    }

    private static ReceiptId? ToReceiptId(Guid? receiptId) =>
        receiptId.HasValue ? ReceiptId.From(receiptId.Value) : null;
}
