using Claimwick.Kernel.Domain;

namespace Claimwick.Spending.Domain.Expenses.Exceptions;

/// <summary>The approver submitted the expense.</summary>
/// <implements>rule/expense.approver-is-not-submitter</implements>
internal sealed class ExpenseApproverIsSubmitterDomainException : DomainException
{
    /// <summary>Creates the rejection.</summary>
    public ExpenseApproverIsSubmitterDomainException()
        : base("The approver submitted the expense.")
    {
    }

    /// <summary>The stable failure code.</summary>
    public override string Code => SpendingRefusalCodes.OwnExpense;
}
