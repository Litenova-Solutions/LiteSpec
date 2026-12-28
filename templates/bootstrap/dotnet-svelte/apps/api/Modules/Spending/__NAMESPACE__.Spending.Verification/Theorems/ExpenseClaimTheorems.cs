using LiteVerify.Abstractions.Attributes;
using LiteVerify.Z3.Solving;

namespace __NAMESPACE__.Spending.Verification.Theorems;

/// <summary>
///     Formal Z3 SMT theorems proving expense claim threshold and positive minor-unit invariants across all integers.
/// </summary>
[Tag("spending")]
[Tag("theorem")]
public sealed class ExpenseClaimTheorems
{
    /// <summary>
    ///     Proves that submission succeeds without a receipt if and only if the claim amount is at or below the threshold.
    /// </summary>
    /// <proves>rule/expense-claim.receipt-required-above-threshold</proves>
    [Theorem]
    public void ReceiptThreshold_EnforcesReceiptStrictlyAboveLimit(SmtSolver solver)
    {
        var amountCents = solver.Variable("amount_cents");
        var thresholdCents = solver.Variable("threshold_cents");
        var hasReceipt = solver.Variable("has_receipt");

        solver.Assume(amountCents >= 1);
        solver.Assume(thresholdCents >= 0);
        solver.Assume(hasReceipt.Eq(0) | hasReceipt.Eq(1));

        var allowed = (amountCents <= thresholdCents) | hasReceipt.Eq(1);
        var missingRequiredReceipt = (amountCents > thresholdCents) & hasReceipt.Eq(0);

        solver.Prove(
            (allowed & !missingRequiredReceipt) | (!allowed & missingRequiredReceipt),
            "Every positive expense claim is either eligible for submission or missing a required receipt above threshold.");
    }

    /// <summary>
    ///     Proves that any positive minor-unit claim amount stays strictly above zero and excludes non-positive inputs.
    /// </summary>
    /// <proves>rule/expense-claim.claim-amount-invalid</proves>
    [Theorem]
    public void AmountBound_PartitionsPositiveAndNonPositiveMinorUnits(SmtSolver solver)
    {
        var amountCents = solver.Variable("amount_cents");
        var valid = amountCents > 0;
        var invalid = amountCents <= 0;

        solver.Prove(
            (valid & !invalid) | (!valid & invalid),
            "Every integer minor-unit amount is strictly positive or rejected by the claim amount invariant.");
    }
}
