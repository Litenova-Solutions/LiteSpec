using __NAMESPACE__.Kernel.Domain;
using __NAMESPACE__.Kernel.Values;
using __NAMESPACE__.Spending.Contracts.ExpenseClaims;

namespace __NAMESPACE__.Spending.Domain.ExpenseClaims.Events;

/// <summary>
///     Domain event raised when an <see cref="ExpenseClaim" /> is drafted.
/// </summary>
/// <implements>domain-event/expense-claim.drafted</implements>
internal sealed class ExpenseClaimDraftedDomainEvent : IDomainEvent
{
    /// <summary>
    ///     Identifier of the drafted expense claim.
    /// </summary>
    public required ExpenseClaimId ClaimId { get; init; }

    /// <summary>
    ///     Reimbursement amount recorded on the drafted claim.
    /// </summary>
    public required Money Amount { get; init; }

    /// <summary>
    ///     UTC timestamp when the claim was drafted.
    /// </summary>
    public required DateTimeOffset DraftedAt { get; init; }
}
