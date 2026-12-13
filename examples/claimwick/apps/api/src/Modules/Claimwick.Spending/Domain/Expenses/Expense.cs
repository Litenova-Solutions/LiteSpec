using Claimwick.Kernel.Domain;
using Claimwick.Kernel.Values;
using Claimwick.Spending.Contracts.Expenses;
using Claimwick.Spending.Domain.Receipts.Values;
using Claimwick.Spending.Domain.Expenses.Exceptions;
using Claimwick.Spending.Domain.Expenses.States;
using Claimwick.Spending.Domain.Receipts.Events;
using Claimwick.Spending.Domain.Receipts.Exceptions;

namespace Claimwick.Spending.Domain.Expenses;

/// <summary>One work expense an employee submitted for approval and reimbursement.</summary>
/// <implements>aggregate/spending.expense</implements>
internal sealed partial class Expense : AggregateRoot<ExpenseId>
{
    private Expense(ExpenseId id, Guid employeeId, string description, Money total, ReceiptId? receiptId, DateTimeOffset submittedAt)
    {
        Id = id;
        EmployeeId = employeeId;
        Description = description;
        Total = total;
        ReceiptId = receiptId;
        SubmittedAt = submittedAt;
        State = new ExpenseSubmittedState();
    }

    /// <summary>The employee who submitted the expense.</summary>
    public Guid EmployeeId { get; }

    /// <summary>The employee's words for what the expense was for.</summary>
    public string Description { get; }

    /// <summary>The exact amount with its currency.</summary>
    public Money Total { get; }

    /// <summary>The moment the employee submitted the expense.</summary>
    public DateTimeOffset SubmittedAt { get; }

    /// <summary>The attached receipt, when one is attached.</summary>
    public ReceiptId? ReceiptId { get; private set; }

    /// <summary>The current lifecycle state.</summary>
    public ExpenseState State { get; private set; }

    /// <summary>Refuses an export with no approved expense.</summary>
    public static void RequireApprovedForExport(int approvedCount)
    {
        if (approvedCount == 0)
        {
            throw new ExpenseNothingApprovedDomainException();
        }
    }
}
