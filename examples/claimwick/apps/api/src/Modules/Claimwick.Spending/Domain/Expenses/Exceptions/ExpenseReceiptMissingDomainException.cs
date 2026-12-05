using Claimwick.Kernel.Domain;

namespace Claimwick.Spending.Domain.Expenses.Exceptions;

/// <summary>An expense above the receipt threshold carries no receipt.</summary>
/// <implements>rule/expense.receipt-required-above-threshold</implements>
internal sealed class ExpenseReceiptMissingDomainException : DomainException
{
    /// <summary>Creates the rejection.</summary>
    public ExpenseReceiptMissingDomainException()
        : base("An expense above the receipt threshold carries no receipt.")
    {
    }

    /// <summary>The stable failure code.</summary>
    public override string Code => SpendingRefusalCodes.ReceiptMissing;
}
