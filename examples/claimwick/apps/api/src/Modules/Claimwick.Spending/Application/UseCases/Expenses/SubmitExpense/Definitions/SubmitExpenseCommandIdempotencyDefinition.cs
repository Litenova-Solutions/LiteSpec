using LiteBus.Messaging.Abstractions;
using Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;

namespace Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Definitions;

/// <summary>Keys the submit-expense command by its request identity, returning the first result on a repeat.</summary>
internal sealed class SubmitExpenseCommandIdempotencyDefinition : IIdempotencyDefinition<SubmitExpenseCommand>
{
    public IdempotencyDeclaration Idempotency { get; } = IdempotencyDeclaration.Idempotent(
        static message => ((SubmitExpenseCommand)message).ExpenseId.ToString(),
        scope: "account",
        replayResult: true);
}
