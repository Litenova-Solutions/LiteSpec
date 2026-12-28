using LiteVerify.Abstractions.Attributes;
using LiteVerify.Abstractions.Determinism;
using __NAMESPACE__.Kernel.Values;
using __NAMESPACE__.Spending.Contracts;
using __NAMESPACE__.Spending.Contracts.ExpenseClaims;
using __NAMESPACE__.Spending.Domain.ExpenseClaims;
using __NAMESPACE__.Spending.Domain.ExpenseClaims.Exceptions;
using __NAMESPACE__.Spending.Domain.ExpenseClaims.Receipts;
using __NAMESPACE__.Spending.Domain.ExpenseClaims.States;

namespace __NAMESPACE__.Spending.Verification.Properties;

/// <summary>
///     PCG64 deterministic property proofs binding real <see cref="ExpenseClaim" /> and <see cref="Money" />
///     behavior directly to the Z3 theorems in <c>Theorems/ExpenseClaimTheorems.cs</c>.
/// </summary>
[Tag("spending")]
[Tag("property")]
public sealed class ExpenseClaimProperties
{
    private static readonly Money DefaultThreshold = Money.Create(25m, Currency.Euro);
    private static readonly DateTimeOffset FixedNow = new(2026, 6, 15, 9, 0, 0, TimeSpan.Zero);

    /// <summary>
    ///     Proves every generated positive amount obeys the EUR 25 receipt threshold against real domain code.
    /// </summary>
    /// <proves>rule/expense-claim.receipt-required-above-threshold</proves>
    [Property(Cases = 200)]
    public void ReceiptThreshold_RealAggregateMatchesTheorem(PropertyContext property)
    {
        var amountCents = property.Random.NextInt(1, 50_000);
        var amount = Money.Create(amountCents / 100m, Currency.Euro);
        var hasReceipt = property.Random.NextBool(0.5);
        var receipt = hasReceipt ? ExpenseClaimReceipt.Attached("rcpt-001") : ExpenseClaimReceipt.Absent();

        var claim = ExpenseClaim.Draft(
            ExpenseClaimId.New(),
            ExpenseClaimTitle.Create("Property check"),
            amount,
            receipt,
            FixedNow);

        if (amount > DefaultThreshold && !hasReceipt)
        {
            var ex = Expect.Throws<ExpenseClaimReceiptRequiredDomainException>(
                () => claim.Submit(DefaultThreshold, FixedNow.AddMinutes(1)));
            Expect.That(ex.Code).IsEqualTo(SpendingRefusalCodes.ClaimReceiptRequired);
            Expect.That(claim.State is ExpenseClaimDraftState).IsTrue();
        }
        else
        {
            claim.Submit(DefaultThreshold, FixedNow.AddMinutes(1));
            Expect.That(claim.State is ExpenseClaimSubmittedState).IsTrue();
        }
    }

    /// <summary>
    ///     Proves zero and negative monetary amounts are always refused with <see cref="SpendingRefusalCodes.ClaimAmountInvalid" />.
    /// </summary>
    /// <proves>rule/expense-claim.claim-amount-invalid</proves>
    [Property(Cases = 200)]
    public void NonPositiveAmount_AlwaysRefusesWithClaimAmountInvalid(PropertyContext property)
    {
        var cents = -property.Random.NextInt(0, 100_000);
        var amount = Money.Create(cents / 100m, Currency.Euro);

        var ex = Expect.Throws<ExpenseClaimAmountInvalidDomainException>(() =>
            ExpenseClaim.Draft(
                ExpenseClaimId.New(),
                ExpenseClaimTitle.Create("Invalid amount check"),
                amount,
                ExpenseClaimReceipt.Absent(),
                FixedNow));

        Expect.That(ex.Code).IsEqualTo(SpendingRefusalCodes.ClaimAmountInvalid);
    }
}
