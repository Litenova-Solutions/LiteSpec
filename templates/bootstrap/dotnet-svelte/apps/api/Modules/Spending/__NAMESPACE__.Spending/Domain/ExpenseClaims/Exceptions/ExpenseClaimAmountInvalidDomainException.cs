using __NAMESPACE__.Kernel.Domain;
using __NAMESPACE__.Spending.Contracts;

namespace __NAMESPACE__.Spending.Domain.ExpenseClaims.Exceptions;

/// <summary>
///     Raised when an expense claim monetary amount is zero or negative.
/// </summary>
/// <implements>rule/expense-claim.claim-amount-invalid</implements>
internal sealed class ExpenseClaimAmountInvalidDomainException : DomainException
{
    /// <summary>
    ///     Initializes a new <see cref="ExpenseClaimAmountInvalidDomainException" />.
    /// </summary>
    public ExpenseClaimAmountInvalidDomainException()
        : base("The expense claim amount must be strictly greater than zero.")
    {
    }

    /// <inheritdoc />
    public override string Code => SpendingRefusalCodes.ClaimAmountInvalid;
}
