using LiteVerify.Abstractions.Attributes;
using LiteVerify.Abstractions.Determinism;
using __NAMESPACE__.Kernel.Values;
using __NAMESPACE__.Ordering.Contracts;
using __NAMESPACE__.Ordering.Contracts.Orders;
using __NAMESPACE__.Ordering.Domain.Orders;
using __NAMESPACE__.Ordering.Domain.Orders.Exceptions;
using __NAMESPACE__.Ordering.Domain.Orders.States;

namespace __NAMESPACE__.Ordering.Verification.Properties;

/// <summary>
///     PCG64 deterministic property proofs binding real <see cref="Order" />, <see cref="OrderTotals" />,
///     and <see cref="Money" /> behavior directly to the Z3 theorems in <c>Theorems/OrderMathTheorems.cs</c>.
/// </summary>
[Tag("ordering")]
[Tag("property")]
public sealed class OrderMathProperties
{
    private static readonly DateTimeOffset FixedNow = new(2026, 6, 15, 9, 0, 0, TimeSpan.Zero);
    private static readonly decimal[] StandardVatRates = [0m, 9m, 21m];

    /// <summary>
    ///     Proves every generated positive subtotal and VAT rate produces exact half-up VAT and gross identity.
    /// </summary>
    /// <proves>rule/order.vat-and-total-calculation</proves>
    [Property(Cases = 200)]
    public void VatCalculation_RealAggregateMatchesTheorem(PropertyContext property)
    {
        var subtotalCents = property.Random.NextInt(1, 500_000);
        var vatRate = StandardVatRates[property.Random.NextInt(0, StandardVatRates.Length)];
        var subtotal = Money.Create(subtotalCents / 100m, Currency.Euro);

        var order = Order.Place(
            OrderId.New(),
            OrderReference.Create("Property VAT check"),
            subtotal,
            vatRate,
            FixedNow);

        var expectedVatCents = ((long)subtotalCents * (long)vatRate + 50L) / 100L;
        Expect.That(order.Totals.VatAmount.Amount).IsEqualTo(expectedVatCents / 100m);
        Expect.That(order.Totals.GrossTotal.Amount).IsEqualTo(order.Totals.Subtotal.Amount + order.Totals.VatAmount.Amount);
        Expect.That(order.Totals.RemainingRefundable).IsEqualTo(order.Totals.GrossTotal);
    }

    /// <summary>
    ///     Proves cumulative partial refunds against real <see cref="Order" /> aggregates never exceed gross total.
    /// </summary>
    /// <proves>rule/order.refund-never-exceeds-total</proves>
    [Property(Cases = 200)]
    public void PartialRefunds_RealAggregateEnforcesCumulativeCap(PropertyContext property)
    {
        var subtotalCents = property.Random.NextInt(100, 100_000);
        var order = Order.Place(
            OrderId.New(),
            OrderReference.Create("Property refund cap check"),
            Money.Create(subtotalCents / 100m, Currency.Euro),
            21m,
            FixedNow);
        order.Confirm(FixedNow.AddMinutes(5));

        var grossCents = (int)(order.Totals.GrossTotal.Amount * 100m);
        var firstCents = property.Random.NextInt(1, grossCents);
        var firstRefund = Money.Create(firstCents / 100m, Currency.Euro);

        order.Refund(firstRefund, FixedNow.AddMinutes(10));
        Expect.That(order.State is OrderConfirmedState).IsTrue();
        Expect.That(order.Totals.RefundedAmount).IsEqualTo(firstRefund);

        var overflow = Money.Create((grossCents - firstCents + 1) / 100m, Currency.Euro);
        var ex = Expect.Throws<OrderRefundExceedsTotalDomainException>(
            () => order.Refund(overflow, FixedNow.AddMinutes(15)));
        Expect.That(ex.Code).IsEqualTo(OrderingRefusalCodes.OrderRefundExceedsTotal);

        var remaining = order.Totals.RemainingRefundable;
        order.Refund(remaining, FixedNow.AddMinutes(20));
        Expect.That(order.State is OrderRefundedState).IsTrue();
        Expect.That(order.Totals.RefundedAmount).IsEqualTo(order.Totals.GrossTotal);
    }

    /// <summary>
    ///     Proves zero and negative subtotals are always refused with <see cref="OrderingRefusalCodes.OrderAmountInvalid" />.
    /// </summary>
    /// <proves>rule/order.order-amount-invalid</proves>
    [Property(Cases = 200)]
    public void NonPositiveSubtotal_AlwaysRefusesWithOrderAmountInvalid(PropertyContext property)
    {
        var cents = -property.Random.NextInt(0, 100_000);
        var subtotal = Money.Create(cents / 100m, Currency.Euro);

        var ex = Expect.Throws<OrderAmountInvalidDomainException>(() =>
            Order.Place(
                OrderId.New(),
                OrderReference.Create("Invalid subtotal check"),
                subtotal,
                21m,
                FixedNow));

        Expect.That(ex.Code).IsEqualTo(OrderingRefusalCodes.OrderAmountInvalid);
    }
}
