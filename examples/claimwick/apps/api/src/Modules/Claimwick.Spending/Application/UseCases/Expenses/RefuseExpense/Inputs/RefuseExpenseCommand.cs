using Claimwick.Spending.Contracts.Expenses;
using Claimwick.Spending.Application.UseCases.Expenses.RefuseExpense.Outputs;
using LiteBus.Commands.Abstractions;

namespace Claimwick.Spending.Application.UseCases.Expenses.RefuseExpense.Inputs;

internal sealed record RefuseExpenseCommand(ExpenseId ExpenseId, Guid ApproverId, string Reason, DateTimeOffset HandledAt) : ICommand<RefuseExpenseCommandResult>;
