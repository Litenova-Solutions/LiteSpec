using Claimwick.Spending.Domain.Expenses.Events;
using Claimwick.Spending.Domain.Expenses.Exceptions;
using Claimwick.Spending.Domain.Expenses.States;

namespace Claimwick.Spending.Domain.Expenses;

/// <summary>One work expense an employee submitted for approval and reimbursement.</summary>
internal sealed partial class Expense
{
    /// <summary>Reimburses an approved expense once.</summary>
    /// <implements>use-case/spending.reimburse-expense</implements>
    public void Reimburse(DateTimeOffset reimbursedAt)
    {
        if (State is ExpenseReimbursedState)
        {
            throw new ExpenseAlreadyReimbursedDomainException();
        }

        if (State is not ExpenseApprovedState)
        {
            throw new ExpenseNotApprovedDomainException();
        }

        State = new ExpenseReimbursedState(reimbursedAt);
        RaiseDomainEvent(new ExpenseReimbursedDomainEvent(Id, EmployeeId, Total.Amount, Total.Currency, reimbursedAt));
    }
}
