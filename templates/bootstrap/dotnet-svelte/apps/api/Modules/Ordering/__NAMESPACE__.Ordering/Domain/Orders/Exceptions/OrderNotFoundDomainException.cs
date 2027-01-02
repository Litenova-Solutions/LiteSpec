using __NAMESPACE__.Kernel.Domain;
using __NAMESPACE__.Ordering.Contracts;

namespace __NAMESPACE__.Ordering.Domain.Orders.Exceptions;

/// <summary>
///     Raised when no order exists for the requested identifier.
/// </summary>
/// <implements>rule/order.order-not-found</implements>
internal sealed class OrderNotFoundDomainException : DomainException
{
    /// <summary>
    ///     Initializes a new <see cref="OrderNotFoundDomainException" />.
    /// </summary>
    public OrderNotFoundDomainException()
        : base("The requested order was not found.")
    {
    }

    /// <inheritdoc />
    public override string Code => OrderingRefusalCodes.OrderNotFound;
}
