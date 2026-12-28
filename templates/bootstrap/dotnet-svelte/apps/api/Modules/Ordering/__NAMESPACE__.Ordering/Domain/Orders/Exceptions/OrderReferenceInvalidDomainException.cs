using __NAMESPACE__.Kernel.Domain;
using __NAMESPACE__.Ordering.Contracts;

namespace __NAMESPACE__.Ordering.Domain.Orders.Exceptions;

/// <summary>
///     Raised when an order reference is blank or exceeds 160 characters.
/// </summary>
/// <implements>rule/order.order-reference-invalid</implements>
internal sealed class OrderReferenceInvalidDomainException : DomainException
{
    /// <summary>
    ///     Initializes a new <see cref="OrderReferenceInvalidDomainException" />.
    /// </summary>
    public OrderReferenceInvalidDomainException()
        : base("The order reference must be between 1 and 160 characters.")
    {
    }

    /// <inheritdoc />
    public override string Code => OrderingRefusalCodes.OrderReferenceInvalid;
}
