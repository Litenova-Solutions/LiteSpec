using Claimwick.Kernel.Domain;

namespace Claimwick.Spending.Domain.Expenses.Exceptions;

/// <summary>The expense is already reimbursed.</summary>
/// <implements>rule/expense.reimbursed-once</implements>
internal sealed class ExpenseAlreadyReimbursedDomainException : DomainException
{
    /// <summary>Creates the rejection.</summary>
    public ExpenseAlreadyReimbursedDomainException()
        : base("The expense is already reimbursed.")
    {
    }

    /// <summary>The stable failure code.</summary>
    public override string Code => SpendingRefusalCodes.AlreadyReimbursed;
}
