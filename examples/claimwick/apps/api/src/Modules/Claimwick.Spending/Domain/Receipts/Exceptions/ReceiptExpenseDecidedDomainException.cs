using Claimwick.Kernel.Domain;

namespace Claimwick.Spending.Domain.Receipts.Exceptions;

/// <summary>The expense is already decided.</summary>
/// <implements>rule/receipt.attaches-before-decision</implements>
internal sealed class ReceiptExpenseDecidedDomainException : DomainException
{
    /// <summary>Creates the rejection.</summary>
    public ReceiptExpenseDecidedDomainException()
        : base("The expense is already decided.")
    {
    }

    /// <summary>The stable failure code.</summary>
    public override string Code => SpendingRefusalCodes.ExpenseDecided;
}
