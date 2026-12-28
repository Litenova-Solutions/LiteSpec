using __NAMESPACE__.Kernel.Domain;
using __NAMESPACE__.Spending.Contracts;

namespace __NAMESPACE__.Spending.Domain.ExpenseClaims.Exceptions;

/// <summary>
///     Raised when submitting an expense claim above the configured receipt threshold without a receipt.
/// </summary>
/// <implements>rule/expense-claim.receipt-required-above-threshold</implements>
internal sealed class ExpenseClaimReceiptRequiredDomainException : DomainException
{
    /// <summary>
    ///     Initializes a new <see cref="ExpenseClaimReceiptRequiredDomainException" />.
    /// </summary>
    public ExpenseClaimReceiptRequiredDomainException()
        : base("Attach a receipt reference before submitting claims above the receipt threshold.")
    {
    }

    /// <inheritdoc />
    public override string Code => SpendingRefusalCodes.ClaimReceiptRequired;
}
