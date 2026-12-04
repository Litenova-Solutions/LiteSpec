using Claimwick.Spending.Domain.Expenses.Events;
using Claimwick.Spending.Domain.Expenses.Exceptions;
using Claimwick.Spending.Domain.Expenses.States;

namespace Claimwick.Spending.Domain.Expenses;

/// <summary>One work expense an employee submitted for approval and reimbursement.</summary>
internal sealed partial class Expense
{
    /// <summary>Approves a submitted expense from another employee.</summary>
    /// <implements>use-case/spending.approve-expense</implements>
    public void Approve(Guid approverId, DateTimeOffset decidedAt)
    {
        if (approverId == EmployeeId)
        {
            throw new ExpenseApproverIsSubmitterDomainException();
        }

        if (State is not ExpenseSubmittedState)
        {
            throw new ExpenseNotSubmittedDomainException();
        }

        State = new ExpenseApprovedState(approverId, decidedAt);
        RaiseDomainEvent(new ExpenseApprovedDomainEvent(Id, approverId, decidedAt));
    }
}
