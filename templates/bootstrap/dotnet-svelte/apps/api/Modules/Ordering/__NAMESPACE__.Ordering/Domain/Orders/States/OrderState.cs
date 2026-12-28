using __NAMESPACE__.Kernel.Domain;

namespace __NAMESPACE__.Ordering.Domain.Orders.States;

/// <summary>
///     Closed polymorphic lifecycle state union for <see cref="Order" />.
/// </summary>
internal abstract record OrderState : IDomainState
{
    /// <inheritdoc />
    public abstract string Code { get; }
}
