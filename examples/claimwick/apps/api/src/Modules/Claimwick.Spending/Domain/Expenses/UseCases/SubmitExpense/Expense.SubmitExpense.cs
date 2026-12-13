using Claimwick.Spending.Contracts.Expenses;
using Claimwick.Spending.Domain.Expenses.Events;
using Claimwick.Spending.Domain.Expenses.Exceptions;
using Claimwick.Spending.Domain.Expenses.States;

namespace Claimwick.Spending.Domain.Expenses;

/// <summary>One work expense an employee submitted for approval and reimbursement.</summary>
internal sealed partial class Expense
{
    /// <summary>Submits one expense, refusing one above the receipt threshold that carries no receipt.</summary>
    /// <implements>use-case/spending.submit-expense</implements>
    public static Expense Submit(ExpenseId id, SubmitExpenseInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.ReceiptId is null && input.Total.Amount > input.ReceiptThreshold.Amount)
        {
            throw new ExpenseReceiptMissingDomainException();
        }

        var expense = new Expense(id, input.EmployeeId, input.Description, input.Total, input.ReceiptId, input.SubmittedAt);
        expense.RaiseDomainEvent(new ExpenseSubmittedDomainEvent(id, input.Total.Amount, input.Total.Currency, input.EmployeeId));
        return expense;
    }
}
