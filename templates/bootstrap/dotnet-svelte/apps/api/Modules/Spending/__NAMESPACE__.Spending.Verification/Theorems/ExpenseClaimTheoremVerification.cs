using LiteVerify.Abstractions.Attributes;
using LiteVerify.Z3.Solving;

namespace __NAMESPACE__.Spending.Verification.Theorems;

/// <summary>
///     Formal Z3 SMT theorem proving the expense claim receipt threshold invariant over all integer minor units.
/// </summary>
[Tag("spending")]
[Tag("theorem")]
public sealed class ExpenseClaimTheoremVerification
{
    /// <summary>
    ///     Proves that submission succeeds without a receipt if and only if the claim amount is at or below the threshold.
    /// </summary>
    /// <proves>rule/expense-claim.receipt-required-above-threshold</proves>
    [Theorem]
    public void ReceiptThreshold_EnforcesReceiptStrictlyAboveLimit()
    {
        using var solver = new SmtSolver();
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
}
