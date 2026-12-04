using Claimwick.Spending.Contracts.Expenses;

namespace Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Outputs;

internal sealed record SubmitExpenseCommandResult(ExpenseId ExpenseId);
