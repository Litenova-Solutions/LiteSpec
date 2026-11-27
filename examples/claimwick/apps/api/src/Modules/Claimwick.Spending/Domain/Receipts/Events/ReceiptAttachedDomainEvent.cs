using Claimwick.Kernel.Domain;
using Claimwick.Spending.Contracts.Expenses;
using Claimwick.Spending.Domain.Receipts.Values;

namespace Claimwick.Spending.Domain.Receipts.Events;

/// <summary>A receipt was attached.</summary>
/// <implements>domain-event/receipt.attached</implements>
internal sealed record ReceiptAttachedDomainEvent(ReceiptId ReceiptId, ExpenseId ExpenseId) : IDomainEvent;
