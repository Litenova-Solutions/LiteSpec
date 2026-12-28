using __NAMESPACE__.Kernel.Domain;
using __NAMESPACE__.Ordering.Contracts;

namespace __NAMESPACE__.Ordering.Domain.Orders.Exceptions;

/// <summary>
///     Raised when an order subtotal, VAT rate, or refund amount is invalid.
/// </summary>
/// <implements>rule/order.order-amount-invalid</implements>
internal sealed class OrderAmountInvalidDomainException : DomainException
{
    /// <summary>
    ///     Initializes a new <see cref="OrderAmountInvalidDomainException" />.
    /// </summary>
    public OrderAmountInvalidDomainException()
        : base("The order monetary amount must be strictly greater than zero.")
    {
    }

    /// <inheritdoc />
    public override string Code => OrderingRefusalCodes.OrderAmountInvalid;
}
