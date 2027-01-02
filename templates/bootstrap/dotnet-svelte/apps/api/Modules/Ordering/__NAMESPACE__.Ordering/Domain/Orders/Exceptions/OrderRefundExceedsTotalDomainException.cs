using __NAMESPACE__.Kernel.Domain;
using __NAMESPACE__.Ordering.Contracts;

namespace __NAMESPACE__.Ordering.Domain.Orders.Exceptions;

/// <summary>
///     Raised when a requested refund would push cumulative refunds above the order's gross total.
/// </summary>
/// <implements>rule/order.refund-never-exceeds-total</implements>
internal sealed class OrderRefundExceedsTotalDomainException : DomainException
{
    /// <summary>
    ///     Initializes a new <see cref="OrderRefundExceedsTotalDomainException" />.
    /// </summary>
    public OrderRefundExceedsTotalDomainException()
        : base("Cumulative refunds cannot exceed the order's captured gross total.")
    {
    }

    /// <inheritdoc />
    public override string Code => OrderingRefusalCodes.OrderRefundExceedsTotal;
}
