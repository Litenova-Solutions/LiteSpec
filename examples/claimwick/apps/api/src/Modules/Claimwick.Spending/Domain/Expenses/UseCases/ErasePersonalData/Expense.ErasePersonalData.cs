using Claimwick.Spending.Domain.Expenses.Events;
using Claimwick.Spending.Domain.Expenses.States;

namespace Claimwick.Spending.Domain.Expenses;

/// <summary>One work expense an employee submitted for approval and reimbursement.</summary>
internal sealed partial class Expense
{
    /// <summary>Erases the personal data of a decided expense past its retention.</summary>
    /// <implements>use-case/spending.erase-personal-data</implements>
    public void Erase()
    {
        ReceiptId = null;
        State = new ExpenseErasedState();
        RaiseDomainEvent(new ExpensePersonalDataErasedDomainEvent(Id));
    }
}
