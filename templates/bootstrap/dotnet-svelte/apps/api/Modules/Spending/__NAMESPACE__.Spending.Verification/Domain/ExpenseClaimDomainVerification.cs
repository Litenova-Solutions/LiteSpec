using LiteVerify.Abstractions.Attributes;
using LiteVerify.Abstractions.Determinism;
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
///     LiteVerify deterministic lifecycle and PCG64 property suite for <see cref="ExpenseClaim" />.
/// </summary>
[Tag("spending")]
public sealed class ExpenseClaimDomainVerification
{
    private static readonly Money DefaultThreshold = Money.Create(25m, Currency.Euro);
    private static readonly DateTimeOffset Now = new(2026, 6, 15, 9, 0, 0, TimeSpan.Zero);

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
            Now);

        Expect.That(claim.State is ExpenseClaimDraftState).IsTrue();
        Expect.That(claim.DomainEvents.Count).IsEqualTo(1);
        Expect.That(claim.DomainEvents[0] is ExpenseClaimDraftedDomainEvent).IsTrue();

        claim.Submit(DefaultThreshold, Now.AddMinutes(5));
        Expect.That(claim.State is ExpenseClaimSubmittedState).IsTrue();

        claim.Approve(Now.AddHours(2));
        Expect.That(claim.State is ExpenseClaimApprovedState).IsTrue();
        Expect.That(claim.DomainEvents.Count).IsEqualTo(3);

        var reapproveRejected = false;
        try
        {
            claim.Approve(Now.AddHours(3));
        }
        catch (ExpenseClaimStateTransitionInvalidDomainException ex) when (ex.Code == SpendingRefusalCodes.ClaimStateTransitionInvalid)
        {
            reapproveRejected = true;
        }

        Expect.That(reapproveRejected).IsTrue();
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
            Now);

        string? caughtCode = null;
        try
        {
            claim.Submit(DefaultThreshold, Now.AddMinutes(10));
        }
        catch (ExpenseClaimReceiptRequiredDomainException ex)
        {
            caughtCode = ex.Code;
        }

        Expect.That(caughtCode).IsEqualTo(SpendingRefusalCodes.ClaimReceiptRequired);
        Expect.That(claim.State is ExpenseClaimDraftState).IsTrue();
    }

    /// <summary>
    ///     Property proving every positive amount obeys the receipt threshold across 200 deterministic cases.
    /// </summary>
    /// <proves>rule/expense-claim.receipt-required-above-threshold</proves>
    [Property(Cases = 200)]
    public void ReceiptThreshold_MatchesAmountComparisonAcrossAllPositiveAmounts(PropertyContext ctx)
    {
        var amountCents = ctx.Random.NextInt(1, 50_000);
        var amount = Money.Create(amountCents / 100m, Currency.Euro);
        var hasReceipt = ctx.Random.NextInt(0, 2) == 1;
        var receipt = hasReceipt ? ExpenseClaimReceipt.Attached("rcpt-001") : ExpenseClaimReceipt.Absent();

        var claim = ExpenseClaim.Draft(
            ExpenseClaimId.New(),
            ExpenseClaimTitle.Create("Property check"),
            amount,
            receipt,
            Now);

        if (amount > DefaultThreshold && !hasReceipt)
        {
            string? caughtCode = null;
            try
            {
                claim.Submit(DefaultThreshold, Now.AddMinutes(1));
            }
            catch (ExpenseClaimReceiptRequiredDomainException ex)
            {
                caughtCode = ex.Code;
            }

            Expect.That(caughtCode).IsEqualTo(SpendingRefusalCodes.ClaimReceiptRequired);
        }
        else
        {
            claim.Submit(DefaultThreshold, Now.AddMinutes(1));
            Expect.That(claim.State is ExpenseClaimSubmittedState).IsTrue();
        }
    }
}
