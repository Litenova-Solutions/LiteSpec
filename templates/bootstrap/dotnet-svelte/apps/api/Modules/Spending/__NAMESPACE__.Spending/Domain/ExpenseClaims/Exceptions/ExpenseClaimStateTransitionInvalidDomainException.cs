using __NAMESPACE__.Kernel.Domain;
using __NAMESPACE__.Spending.Contracts;

namespace __NAMESPACE__.Spending.Domain.ExpenseClaims.Exceptions;

/// <summary>
///     Raised when an <see cref="ExpenseClaim" /> lifecycle transition is invalid for its current state.
/// </summary>
/// <implements>rule/expense-claim.claim-state-transition-invalid</implements>
internal sealed class ExpenseClaimStateTransitionInvalidDomainException : DomainException
{
    /// <summary>
    ///     Initializes a new <see cref="ExpenseClaimStateTransitionInvalidDomainException" />.
    /// </summary>
    public ExpenseClaimStateTransitionInvalidDomainException()
        : base("Only drafted claims can be submitted and only submitted claims can be approved.")
    {
    }

    /// <inheritdoc />
    public override string Code => SpendingRefusalCodes.ClaimStateTransitionInvalid;
}
