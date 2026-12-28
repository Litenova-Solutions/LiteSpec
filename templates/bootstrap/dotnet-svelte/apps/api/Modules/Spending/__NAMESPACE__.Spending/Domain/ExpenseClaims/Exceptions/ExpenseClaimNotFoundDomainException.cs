using __NAMESPACE__.Kernel.Domain;
using __NAMESPACE__.Spending.Contracts;

namespace __NAMESPACE__.Spending.Domain.ExpenseClaims.Exceptions;

/// <summary>
///     Raised when the requested <see cref="ExpenseClaim" /> does not exist.
/// </summary>
/// <implements>rule/expense-claim.claim-not-found</implements>
internal sealed class ExpenseClaimNotFoundDomainException : DomainException
{
    /// <summary>
    ///     Initializes a new <see cref="ExpenseClaimNotFoundDomainException" />.
    /// </summary>
    public ExpenseClaimNotFoundDomainException()
        : base("The requested expense claim does not exist.")
    {
    }

    /// <inheritdoc />
    public override string Code => SpendingRefusalCodes.ClaimNotFound;
}
