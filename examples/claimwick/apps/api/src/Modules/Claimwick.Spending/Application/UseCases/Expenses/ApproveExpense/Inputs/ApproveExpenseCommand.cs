using Claimwick.Spending.Contracts.Expenses;
using Claimwick.Spending.Application.UseCases.Expenses.ApproveExpense.Outputs;
using LiteBus.Commands.Abstractions;

namespace Claimwick.Spending.Application.UseCases.Expenses.ApproveExpense.Inputs;

internal sealed record ApproveExpenseCommand(ExpenseId ExpenseId, Guid ApproverId, DateTimeOffset HandledAt) : ICommand<ApproveExpenseCommandResult>;
