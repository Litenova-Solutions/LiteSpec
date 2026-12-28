using __NAMESPACE__.Kernel.Domain;
using __NAMESPACE__.Spending.Contracts.ExpenseClaims;

namespace __NAMESPACE__.Spending.Domain.ExpenseClaims.Events;

/// <summary>
///     Domain event raised when a submitted <see cref="ExpenseClaim" /> is approved.
/// </summary>
/// <implements>domain-event/expense-claim.approved</implements>
internal sealed class ExpenseClaimApprovedDomainEvent : IDomainEvent
{
    /// <summary>
    ///     Identifier of the approved expense claim.
    /// </summary>
    public required ExpenseClaimId ClaimId { get; init; }

    /// <summary>
    ///     UTC timestamp when the claim was approved.
    /// </summary>
    public required DateTimeOffset ApprovedAt { get; init; }
}
