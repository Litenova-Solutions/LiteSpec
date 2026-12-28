using __NAMESPACE__.Kernel.Domain;
using __NAMESPACE__.Spending.Contracts;

namespace __NAMESPACE__.Spending.Domain.ExpenseClaims.Exceptions;

/// <summary>
///     Raised when an expense claim title is blank or exceeds 160 characters.
/// </summary>
/// <implements>rule/expense-claim.claim-title-invalid</implements>
internal sealed class ExpenseClaimTitleInvalidDomainException : DomainException
{
    /// <summary>
    ///     Initializes a new <see cref="ExpenseClaimTitleInvalidDomainException" />.
    /// </summary>
    public ExpenseClaimTitleInvalidDomainException()
        : base("The expense claim title must be between 1 and 160 characters.")
    {
    }

    /// <inheritdoc />
    public override string Code => SpendingRefusalCodes.ClaimTitleInvalid;
}
