using Claimwick.Spending.Domain.Expenses.Events;
using Claimwick.Spending.Domain.Expenses.Exceptions;
using Claimwick.Spending.Domain.Expenses.States;

namespace Claimwick.Spending.Domain.Expenses;

/// <summary>One work expense an employee submitted for approval and reimbursement.</summary>
internal sealed partial class Expense
{
    /// <summary>Refuses a submitted expense with a reason.</summary>
    /// <implements>use-case/spending.refuse-expense</implements>
    public void Refuse(Guid approverId, string reason, DateTimeOffset decidedAt)
    {
        if (State is not ExpenseSubmittedState)
        {
            throw new ExpenseNotSubmittedDomainException();
        }

        State = new ExpenseRefusedState(approverId, decidedAt, reason);
        RaiseDomainEvent(new ExpenseRefusedDomainEvent(Id, approverId, decidedAt));
    }
}
