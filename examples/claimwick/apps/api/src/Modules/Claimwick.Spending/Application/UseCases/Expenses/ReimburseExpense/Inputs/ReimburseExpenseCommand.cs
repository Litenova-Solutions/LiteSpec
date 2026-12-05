using Claimwick.Spending.Contracts.Expenses;
using Claimwick.Spending.Application.UseCases.Expenses.ReimburseExpense.Outputs;
using LiteBus.Commands.Abstractions;

namespace Claimwick.Spending.Application.UseCases.Expenses.ReimburseExpense.Inputs;

internal sealed record ReimburseExpenseCommand(ExpenseId ExpenseId, DateTimeOffset HandledAt) : ICommand<ReimburseExpenseCommandResult>;
