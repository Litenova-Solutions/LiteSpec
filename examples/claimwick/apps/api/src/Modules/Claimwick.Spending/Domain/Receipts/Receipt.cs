using Claimwick.Kernel.Domain;
using Claimwick.Spending.Contracts.Expenses;
using Claimwick.Spending.Domain.Receipts.Values;
using Claimwick.Spending.Domain.Receipts.States;

namespace Claimwick.Spending.Domain.Receipts;

/// <summary>Proof of payment attached to an expense.</summary>
/// <implements>aggregate/spending.receipt</implements>
internal sealed class Receipt : AggregateRoot<ReceiptId>
{
    private Receipt(ReceiptId id, ExpenseId expenseId, DateTimeOffset attachedAt)
    {
        Id = id;
        State = new ReceiptAttachedState(expenseId, attachedAt);
    }

    /// <summary>The current lifecycle state.</summary>
    public ReceiptState State { get; private set; }

    /// <summary>Attaches one receipt to an expense.</summary>
    /// <implements>use-case/spending.attach-receipt</implements>
    public static Receipt Attach(ReceiptId id, ExpenseId expenseId, DateTimeOffset attachedAt) =>
        new(id, expenseId, attachedAt);
}
