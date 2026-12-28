using __NAMESPACE__.Kernel.Domain;
using __NAMESPACE__.Spending.Contracts.ExpenseClaims;

namespace __NAMESPACE__.Spending.Domain.ExpenseClaims.Events;

/// <summary>
///     Domain event raised when a drafted <see cref="ExpenseClaim" /> passes receipt checks
///     and is submitted for manager approval.
/// </summary>
/// <implements>domain-event/expense-claim.submitted</implements>
internal sealed class ExpenseClaimSubmittedDomainEvent : IDomainEvent
{
    /// <summary>
    ///     Identifier of the submitted expense claim.
    /// </summary>
    public required ExpenseClaimId ClaimId { get; init; }

    /// <summary>
    ///     UTC timestamp when the claim was submitted.
    /// </summary>
    public required DateTimeOffset SubmittedAt { get; init; }
}
