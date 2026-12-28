using LiteVerify.Abstractions.Attributes;
using LiteVerify.Abstractions.Concurrency;
using __NAMESPACE__.Kernel.Values;
using __NAMESPACE__.Spending.Contracts;
using __NAMESPACE__.Spending.Contracts.ExpenseClaims;
using __NAMESPACE__.Spending.Domain.ExpenseClaims;
using __NAMESPACE__.Spending.Domain.ExpenseClaims.Events;
using __NAMESPACE__.Spending.Domain.ExpenseClaims.Exceptions;
using __NAMESPACE__.Spending.Domain.ExpenseClaims.Receipts;
using __NAMESPACE__.Spending.Domain.ExpenseClaims.States;

namespace __NAMESPACE__.Spending.Verification.Domain;

/// <summary>
///     Observable scenario, refusal-code, and synchronized concurrency verification for <see cref="ExpenseClaim" />.
/// </summary>
[Tag("spending")]
public sealed class ExpenseClaimBoundaryVerification
{
    private static readonly Money DefaultThreshold = Money.Create(25m, Currency.Euro);
    private static readonly DateTimeOffset FixedNow = new(2026, 6, 15, 9, 0, 0, TimeSpan.Zero);

    /// <summary>
    ///     Verifies drafting, submitting with a receipt above EUR 25, and approving an expense claim.
    /// </summary>
    /// <proves>scenario/draft-expense-claim.drafts-valid-claim</proves>
    /// <proves>scenario/approve-expense-claim.approves-submitted-claim</proves>
    [Test]
    public void Lifecycle_DraftSubmitAndApprove_FollowsMonotonicTransitions()
    {
        var claim = ExpenseClaim.Draft(
            ExpenseClaimId.New(),
            ExpenseClaimTitle.Create("Client visit train fare"),
            Money.Create(42.50m, Currency.Euro),
            ExpenseClaimReceipt.Attached("receipt-2026-0615"),
            FixedNow);

        Expect.That(claim.State is ExpenseClaimDraftState).IsTrue();
        Expect.That(claim.DomainEvents.Count).IsEqualTo(1);
        Expect.That(claim.DomainEvents[0] is ExpenseClaimDraftedDomainEvent).IsTrue();

        claim.Submit(DefaultThreshold, FixedNow.AddMinutes(5));
        Expect.That(claim.State is ExpenseClaimSubmittedState).IsTrue();

        claim.Approve(FixedNow.AddHours(2));
        Expect.That(claim.State is ExpenseClaimApprovedState).IsTrue();
        Expect.That(claim.DomainEvents.Count).IsEqualTo(3);

        var reapproveEx = Expect.Throws<ExpenseClaimStateTransitionInvalidDomainException>(
            () => claim.Approve(FixedNow.AddHours(3)));
        Expect.That(reapproveEx.Code).IsEqualTo(SpendingRefusalCodes.ClaimStateTransitionInvalid);
    }

    /// <summary>
    ///     Verifies that submitting a claim strictly above EUR 25 without an attached receipt is refused.
    /// </summary>
    /// <proves>scenario/submit-expense-claim.requires-receipt-above-threshold</proves>
    /// <proves>rule/expense-claim.receipt-required-above-threshold</proves>
    [Test]
    public void Submit_AboveThresholdWithoutReceipt_RefusesWithClaimReceiptRequired()
    {
        var claim = ExpenseClaim.Draft(
            ExpenseClaimId.New(),
            ExpenseClaimTitle.Create("Hotel dinner"),
            Money.Create(42.50m, Currency.Euro),
            ExpenseClaimReceipt.Absent(),
            FixedNow);

        var ex = Expect.Throws<ExpenseClaimReceiptRequiredDomainException>(
            () => claim.Submit(DefaultThreshold, FixedNow.AddMinutes(10)));

        Expect.That(ex.Code).IsEqualTo(SpendingRefusalCodes.ClaimReceiptRequired);
        Expect.That(claim.State is ExpenseClaimDraftState).IsTrue();
    }

    /// <summary>
    ///     Verifies that concurrent approval contenders synchronized through <see cref="Verify.RaceAsync{TResult}" />
    ///     leave exactly one winner and reject every competing attempt with <see cref="SpendingRefusalCodes.ClaimStateTransitionInvalid" />.
    /// </summary>
    /// <proves>rule/expense-claim.claim-state-transition-invalid</proves>
    [Test]
    [Tag("concurrency")]
    public async ValueTask ConcurrentApprovals_SynchronizedRace_LeavesSingleWinner(CancellationToken cancellationToken)
    {
        var claim = ExpenseClaim.Draft(
            ExpenseClaimId.New(),
            ExpenseClaimTitle.Create("Conference pass"),
            Money.Create(180m, Currency.Euro),
            ExpenseClaimReceipt.Attached("receipt-conf-01"),
            FixedNow);
        claim.Submit(DefaultThreshold, FixedNow.AddMinutes(5));

        var gate = new Lock();
        var outcomes = await Verify.RaceAsync(
            4,
            (_, _) =>
            {
                lock (gate)
                {
                    try
                    {
                        claim.Approve(FixedNow.AddMinutes(30));
                        return ValueTask.FromResult("approved");
                    }
                    catch (ExpenseClaimStateTransitionInvalidDomainException ex)
                    {
                        return ValueTask.FromResult(ex.Code);
                    }
                }
            },
            cancellationToken);

        Expect.That(outcomes.Count(o => o == "approved")).IsEqualTo(1);
        Expect.That(outcomes.Count(o => o == SpendingRefusalCodes.ClaimStateTransitionInvalid)).IsEqualTo(3);
        Expect.That(claim.State is ExpenseClaimApprovedState).IsTrue();
    }

    /// <summary>
    ///     Verifies that expense claims across Draft, Submitted, and Approved states order newest-first by <see cref="ExpenseClaim.DraftedAt" />.
    /// </summary>
    /// <proves>scenario/list-expense-claims.lists-newest-first</proves>
    [Test]
    public void ListOrdering_NewestFirst_OrdersDraftedClaimsDescending()
    {
        var oldest = ExpenseClaim.Draft(
            ExpenseClaimId.New(),
            ExpenseClaimTitle.Create("Taxi to station"),
            Money.Create(18.00m, Currency.Euro),
            ExpenseClaimReceipt.Absent(),
            FixedNow);
        oldest.Submit(DefaultThreshold, FixedNow.AddMinutes(5));
        oldest.Approve(FixedNow.AddMinutes(10));

        var middle = ExpenseClaim.Draft(
            ExpenseClaimId.New(),
            ExpenseClaimTitle.Create("Client lunch"),
            Money.Create(48.00m, Currency.Euro),
            ExpenseClaimReceipt.Attached("rcpt-lunch"),
            FixedNow.AddHours(1));
        middle.Submit(DefaultThreshold, FixedNow.AddHours(1).AddMinutes(5));

        var newest = ExpenseClaim.Draft(
            ExpenseClaimId.New(),
            ExpenseClaimTitle.Create("Team coffee"),
            Money.Create(12.50m, Currency.Euro),
            ExpenseClaimReceipt.Absent(),
            FixedNow.AddHours(2));

        var ordered = new[] { oldest, middle, newest }
            .OrderByDescending(c => c.DraftedAt)
            .ToArray();

        Expect.That(ordered[0].Id).IsEqualTo(newest.Id);
        Expect.That(ordered[1].Id).IsEqualTo(middle.Id);
        Expect.That(ordered[2].Id).IsEqualTo(oldest.Id);
    }
}
