using __NAMESPACE__.Kernel.Domain;
using __NAMESPACE__.Kernel.Values;
using __NAMESPACE__.Ordering.Domain.Orders.Exceptions;

namespace __NAMESPACE__.Ordering.Domain.Orders;

/// <summary>
///     Exact monetary breakdown for an order carrying net subtotal, half-up VAT, captured gross total,
///     and cumulative refunded amount.
/// </summary>
internal sealed record OrderTotals : IValueObject
{
    private OrderTotals(
        Money subtotal,
        decimal vatRatePercent,
        Money vatAmount,
        Money grossTotal,
        Money refundedAmount)
    {
        Subtotal = subtotal;
        VatRatePercent = vatRatePercent;
        VatAmount = vatAmount;
        GrossTotal = grossTotal;
        RefundedAmount = refundedAmount;
    }

    /// <summary>
    ///     Net order subtotal before VAT.
    /// </summary>
    public Money Subtotal { get; }

    /// <summary>
    ///     VAT percentage applied when the order was placed (for example <c>21</c> for 21%).
    /// </summary>
    public decimal VatRatePercent { get; }

    /// <summary>
    ///     VAT amount rounded half away from zero to the currency scale.
    /// </summary>
    public Money VatAmount { get; }

    /// <summary>
    ///     Captured gross order total equal to <see cref="Subtotal" /> plus <see cref="VatAmount" />.
    /// </summary>
    public Money GrossTotal { get; }

    /// <summary>
    ///     Cumulative gross amount already refunded against this order.
    /// </summary>
    public Money RefundedAmount { get; }

    /// <summary>
    ///     Remaining gross amount still eligible for refund.
    /// </summary>
    public Money RemainingRefundable =>
        Money.Create(GrossTotal.Amount - RefundedAmount.Amount, GrossTotal.Currency);

    /// <summary>
    ///     Calculates exact half-up VAT and gross totals for a positive net subtotal.
    /// </summary>
    /// <param name="subtotal">Strictly positive net subtotal.</param>
    /// <param name="vatRatePercent">VAT percentage between 0 and 30 inclusive.</param>
    /// <returns>The calculated <see cref="OrderTotals" /> with zero refunded balance.</returns>
    /// <exception cref="OrderAmountInvalidDomainException">
    ///     Thrown when <paramref name="subtotal" /> is not positive or <paramref name="vatRatePercent" /> is outside 0..30.
    /// </exception>
    public static OrderTotals Calculate(Money subtotal, decimal vatRatePercent)
    {
        if (!subtotal.IsPositive() || vatRatePercent is < 0m or > 30m)
        {
            throw new OrderAmountInvalidDomainException();
        }

        var vatAmount = Money.Create(subtotal.Amount * (vatRatePercent / 100m), subtotal.Currency);
        var grossTotal = Money.Create(subtotal.Amount + vatAmount.Amount, subtotal.Currency);
        return new OrderTotals(subtotal, vatRatePercent, vatAmount, grossTotal, Money.Zero(subtotal.Currency));
    }

    /// <summary>
    ///     Returns an updated <see cref="OrderTotals" /> after applying a partial or full refund.
    /// </summary>
    /// <param name="refundAmount">Strictly positive gross refund amount in the order currency.</param>
    /// <returns>The updated <see cref="OrderTotals" /> carrying the incremented <see cref="RefundedAmount" />.</returns>
    /// <exception cref="OrderAmountInvalidDomainException">
    ///     Thrown when <paramref name="refundAmount" /> is not positive or uses a different currency.
    /// </exception>
    /// <exception cref="OrderRefundExceedsTotalDomainException">
    ///     Thrown when cumulative refunds would exceed <see cref="GrossTotal" />.
    /// </exception>
    public OrderTotals WithRefund(Money refundAmount)
    {
        if (!refundAmount.IsPositive() || refundAmount.Currency != GrossTotal.Currency)
        {
            throw new OrderAmountInvalidDomainException();
        }

        var nextRefunded = Money.Create(RefundedAmount.Amount + refundAmount.Amount, GrossTotal.Currency);
        if (nextRefunded > GrossTotal)
        {
            throw new OrderRefundExceedsTotalDomainException();
        }

        return new OrderTotals(Subtotal, VatRatePercent, VatAmount, GrossTotal, nextRefunded);
    }
}
