using Claimwick.Spending.Contracts.Expenses;
using Claimwick.Spending.Domain.Receipts.Values;
using LiteBus.Commands.Abstractions;

namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

internal sealed record SubmitExpenseCommand(ExpenseId ExpenseId, Guid EmployeeId, decimal Amount, string Currency, ReceiptId? ReceiptId) : ICommand<SubmitExpenseCommandResult>;
