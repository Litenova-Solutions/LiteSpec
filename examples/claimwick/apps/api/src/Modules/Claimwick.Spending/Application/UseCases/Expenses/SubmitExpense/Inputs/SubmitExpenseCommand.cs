using Claimwick.Spending.Contracts.Expenses;
using Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Outputs;
using Claimwick.Spending.Domain.Receipts.Values;
using LiteBus.Commands.Abstractions;

namespace Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;

internal sealed record SubmitExpenseCommand(ExpenseId ExpenseId, Guid EmployeeId, string Description, decimal Amount, string Currency, ReceiptId? ReceiptId, DateTimeOffset SubmittedAt) : ICommand<SubmitExpenseCommandResult>;
