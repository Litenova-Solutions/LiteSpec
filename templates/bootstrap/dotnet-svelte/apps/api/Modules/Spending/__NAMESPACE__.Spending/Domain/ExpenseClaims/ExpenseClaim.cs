using __NAMESPACE__.Kernel.Domain;
using __NAMESPACE__.Kernel.Values;
using __NAMESPACE__.Spending.Contracts.ExpenseClaims;
using __NAMESPACE__.Spending.Domain.ExpenseClaims.Events;
using __NAMESPACE__.Spending.Domain.ExpenseClaims.Exceptions;
using __NAMESPACE__.Spending.Domain.ExpenseClaims.Receipts;
using __NAMESPACE__.Spending.Domain.ExpenseClaims.States;

namespace __NAMESPACE__.Spending.Domain.ExpenseClaims;

/// <summary>
///     Employee reimbursement request tracking title, monetary amount, receipt attachment,
///     and strictly monotonic draft, submitted, and approved lifecycle states.
/// </summary>
/// <remarks>
///     <para>
///         Lifecycle transitions move strictly forward: <see cref="ExpenseClaimDraftState" /> to
///         <see cref="ExpenseClaimSubmittedState" /> via <see cref="Submit" />, and
///         <see cref="ExpenseClaimSubmittedState" /> to <see cref="ExpenseClaimApprovedState" /> via
///         <see cref="Approve" />.
///     </para>
///     <para>
///         Submitting a claim whose <see cref="Amount" /> strictly exceeds the configured receipt
///         threshold requires <see cref="Receipt" /> to be <see cref="ExpenseClaimReceiptAttached" />.
///     </para>
/// </remarks>
/// <implements>aggregate/spending.expense-claim</implements>
internal sealed class ExpenseClaim : AggregateRoot<ExpenseClaimId>
{
    private ExpenseClaim(
        ExpenseClaimId id,
        ExpenseClaimTitle title,
        Money amount,
        ExpenseClaimReceipt receipt,
        DateTimeOffset draftedAt)
        : base(id)
    {
        Title = title;
        Amount = amount;
        Receipt = receipt;
        State = new ExpenseClaimDraftState();
        DraftedAt = draftedAt;
    }

    /// <summary>
    ///     Short validated description of the business expense.
    /// </summary>
    public ExpenseClaimTitle Title { get; private set; }

    /// <summary>
    ///     Strictly positive reimbursement amount in its denominated currency.
    /// </summary>
    public Money Amount { get; private set; }

    /// <summary>
    ///     Closed polymorphic receipt attachment (<see cref="ExpenseClaimReceiptAbsent" /> or
    ///     <see cref="ExpenseClaimReceiptAttached" />).
    /// </summary>
    public ExpenseClaimReceipt Receipt { get; private set; }

    /// <summary>
    ///     Current lifecycle state carrying submission and approval timestamps once reached.
    /// </summary>
    public ExpenseClaimState State { get; private set; }

    /// <summary>
    ///     UTC timestamp when the claim was drafted.
    /// </summary>
    public DateTimeOffset DraftedAt { get; private set; }

    /// <summary>
    ///     Drafts a new employee expense claim in <see cref="ExpenseClaimDraftState" />.
    /// </summary>
    /// <remarks>
    ///     Validates that <paramref name="amount" /> is strictly positive and raises
    ///     <see cref="ExpenseClaimDraftedDomainEvent" />.
    /// </remarks>
    /// <param name="id">New unique identifier allocated for this claim.</param>
    /// <param name="title">Validated short expense description.</param>
    /// <param name="amount">Strictly positive monetary amount.</param>
    /// <param name="receipt">Receipt attachment state at draft time.</param>
    /// <param name="draftedAt">UTC timestamp when the claim is drafted.</param>
    /// <returns>The newly drafted <see cref="ExpenseClaim" /> aggregate.</returns>
    /// <exception cref="ExpenseClaimAmountInvalidDomainException">
    ///     Thrown when <paramref name="amount" /> is zero or negative.
    /// </exception>
    /// <implements>use-case/spending.draft-expense-claim</implements>
    public static ExpenseClaim Draft(
        ExpenseClaimId id,
        ExpenseClaimTitle title,
        Money amount,
        ExpenseClaimReceipt receipt,
        DateTimeOffset draftedAt)
    {
        ArgumentNullException.ThrowIfNull(receipt);

        if (!amount.IsPositive())
        {
            throw new ExpenseClaimAmountInvalidDomainException();
        }

        var claim = new ExpenseClaim(id, title, amount, receipt, draftedAt);
        claim.RaiseDomainEvent(new ExpenseClaimDraftedDomainEvent
        {
            ClaimId = claim.Id,
            Amount = claim.Amount,
            DraftedAt = claim.DraftedAt,
        });
        return claim;
    }

    /// <summary>
    ///     Submits a drafted expense claim for manager approval after enforcing the receipt threshold.
    /// </summary>
    /// <remarks>
    ///     Transitions <see cref="State" /> from <see cref="ExpenseClaimDraftState" /> to
    ///     <see cref="ExpenseClaimSubmittedState" /> and raises <see cref="ExpenseClaimSubmittedDomainEvent" />.
    /// </remarks>
    /// <param name="receiptThreshold">Configured amount above which a receipt reference is required.</param>
    /// <param name="submittedAt">UTC timestamp when the claim is submitted.</param>
    /// <exception cref="ExpenseClaimStateTransitionInvalidDomainException">
    ///     Thrown when the claim is already submitted or approved.
    /// </exception>
    /// <exception cref="ExpenseClaimReceiptRequiredDomainException">
    ///     Thrown when <see cref="Amount" /> exceeds <paramref name="receiptThreshold" /> and no receipt is attached.
    /// </exception>
    /// <implements>use-case/spending.submit-expense-claim</implements>
    public void Submit(Money receiptThreshold, DateTimeOffset submittedAt)
    {
        if (State is not ExpenseClaimDraftState)
        {
            throw new ExpenseClaimStateTransitionInvalidDomainException();
        }

        if (Amount > receiptThreshold && Receipt is ExpenseClaimReceiptAbsent)
        {
            throw new ExpenseClaimReceiptRequiredDomainException();
        }

        State = new ExpenseClaimSubmittedState(submittedAt);
        RaiseDomainEvent(new ExpenseClaimSubmittedDomainEvent
        {
            ClaimId = Id,
            SubmittedAt = submittedAt,
        });
    }

    /// <summary>
    ///     Approves a submitted expense claim for reimbursement.
    /// </summary>
    /// <remarks>
    ///     Transitions <see cref="State" /> from <see cref="ExpenseClaimSubmittedState" /> to
    ///     <see cref="ExpenseClaimApprovedState" /> and raises <see cref="ExpenseClaimApprovedDomainEvent" />.
    /// </remarks>
    /// <param name="approvedAt">UTC timestamp when the claim is approved.</param>
    /// <exception cref="ExpenseClaimStateTransitionInvalidDomainException">
    ///     Thrown when the claim is still a draft or has already been approved.
    /// </exception>
    /// <implements>use-case/spending.approve-expense-claim</implements>
    public void Approve(DateTimeOffset approvedAt)
    {
        if (State is not ExpenseClaimSubmittedState submitted)
        {
            throw new ExpenseClaimStateTransitionInvalidDomainException();
        }

        State = new ExpenseClaimApprovedState(submitted.SubmittedAt, approvedAt);
        RaiseDomainEvent(new ExpenseClaimApprovedDomainEvent
        {
            ClaimId = Id,
            ApprovedAt = approvedAt,
        });
    }
}
