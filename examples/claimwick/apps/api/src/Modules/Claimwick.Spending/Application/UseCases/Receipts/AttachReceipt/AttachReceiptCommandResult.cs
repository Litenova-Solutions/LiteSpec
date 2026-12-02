using Claimwick.Spending.Contracts.Expenses;
using Claimwick.Spending.Domain.Receipts.Values;

namespace Claimwick.Spending.Application.UseCases.Receipts.AttachReceipt;

internal sealed record AttachReceiptCommandResult(ExpenseId ExpenseId, ReceiptId ReceiptId);
