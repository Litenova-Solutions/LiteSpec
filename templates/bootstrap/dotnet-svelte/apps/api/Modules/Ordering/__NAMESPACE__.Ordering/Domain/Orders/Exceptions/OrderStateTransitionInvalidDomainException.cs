using __NAMESPACE__.Kernel.Domain;
using __NAMESPACE__.Ordering.Contracts;

namespace __NAMESPACE__.Ordering.Domain.Orders.Exceptions;

/// <summary>
///     Raised when an order operation is attempted in an incompatible lifecycle state.
/// </summary>
/// <implements>rule/order.order-state-transition-invalid</implements>
internal sealed class OrderStateTransitionInvalidDomainException : DomainException
{
    /// <summary>
    ///     Initializes a new <see cref="OrderStateTransitionInvalidDomainException" />.
    /// </summary>
    public OrderStateTransitionInvalidDomainException()
        : base("The requested order transition is not allowed in the current state.")
    {
    }

    /// <inheritdoc />
    public override string Code => OrderingRefusalCodes.OrderStateTransitionInvalid;
}
