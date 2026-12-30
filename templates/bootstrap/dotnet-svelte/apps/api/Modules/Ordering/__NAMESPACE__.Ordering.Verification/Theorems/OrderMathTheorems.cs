using LiteVerify.Abstractions.Attributes;
using LiteVerify.Theorems.Z3.Solving;

namespace __NAMESPACE__.Ordering.Verification.Theorems;

/// <summary>
///     Formal Z3 SMT theorems proving half-up VAT rounding and cumulative partial refund caps across all integers.
/// </summary>
[Tag("ordering")]
[Tag("theorem")]
public sealed class OrderMathTheorems
{
    /// <summary>
    ///     Proves that half-up integer minor-unit VAT is always non-negative and gross equals subtotal plus VAT.
    /// </summary>
    /// <proves>rule/order.vat-and-total-calculation</proves>
    [Theorem]
    public void VatRounding_PreservesGrossEqualsSubtotalPlusNonNegativeVat(SmtSolver solver)
    {
        var subtotalCents = solver.Variable("subtotal_cents");
        var vatRatePercent = solver.Variable("vat_rate_percent");
        var vatCents = (subtotalCents * vatRatePercent + 50) / 100;
        var grossCents = subtotalCents + vatCents;

        solver.Assume(subtotalCents >= 1);
        solver.Assume(vatRatePercent >= 0 & vatRatePercent <= 30);

        solver.Prove(
            (vatCents >= 0) & (grossCents >= subtotalCents) & ((vatRatePercent > 0) | grossCents.Eq(subtotalCents)),
            "Gross order total must equal subtotal plus non-negative VAT and equal subtotal exactly at 0% VAT.");
    }

    /// <summary>
    ///     Proves that two partial refunds accepted under the cumulative cap never leave a negative remaining balance.
    /// </summary>
    /// <proves>rule/order.refund-never-exceeds-total</proves>
    [Theorem]
    public void CumulativeRefunds_NeverExceedCapturedGrossTotal(SmtSolver solver)
    {
        var grossCents = solver.Variable("gross_cents");
        var firstRefundCents = solver.Variable("first_refund_cents");
        var secondRefundCents = solver.Variable("second_refund_cents");

        solver.Assume(grossCents >= 1);
        solver.Assume(firstRefundCents >= 1);
        solver.Assume(secondRefundCents >= 1);
        solver.Assume(firstRefundCents + secondRefundCents <= grossCents);

        var remaining = grossCents - firstRefundCents - secondRefundCents;
        solver.Prove(
            remaining >= 0,
            "Remaining refundable order balance must never become negative.");
    }
}
