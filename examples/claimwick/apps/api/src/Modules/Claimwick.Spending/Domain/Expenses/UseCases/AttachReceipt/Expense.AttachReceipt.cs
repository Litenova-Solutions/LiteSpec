using Claimwick.Kernel.Domain;
using Claimwick.Kernel.Values;
using Claimwick.Spending.Contracts.Expenses;
using Claimwick.Spending.Domain.Receipts.Values;
using Claimwick.Spending.Domain.Expenses.Exceptions;
using Claimwick.Spending.Domain.Expenses.States;
using Claimwick.Spending.Domain.Receipts.Events;
using Claimwick.Spending.Domain.Receipts.Exceptions;

namespace Claimwick.Spending.Domain.Expenses;

internal sealed partial class Expense
{
    /// <summary>Links one receipt to a submitted expense.</summary>
    /// <implements>use-case/spending.attach-receipt</implements>
    public void AttachReceipt(ReceiptId receiptId)
    {
        if (State is not ExpenseSubmittedState)
        {
            throw new ReceiptExpenseDecidedDomainException();
        }

        ReceiptId = receiptId;
        RaiseDomainEvent(new ReceiptAttachedDomainEvent(receiptId, Id));
    }
}
