using Claimwick.Kernel.Domain;

namespace Claimwick.Spending.Domain.Expenses.Exceptions;

/// <summary>The tax office audits the year.</summary>
/// <implements>rule/expense.erased-after-retention</implements>
internal sealed class ExpenseTaxAuditHoldDomainException : DomainException
{
    /// <summary>Creates the rejection.</summary>
    public ExpenseTaxAuditHoldDomainException()
        : base("The tax office audits the year.")
    {
    }

    /// <summary>The stable failure code.</summary>
    public override string Code => SpendingRefusalCodes.TaxAuditHold;
}
