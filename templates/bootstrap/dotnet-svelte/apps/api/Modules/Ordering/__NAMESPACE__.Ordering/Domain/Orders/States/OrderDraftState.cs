namespace __NAMESPACE__.Ordering.Domain.Orders.States;

/// <summary>
///     Initial state of a placed order awaiting payment confirmation.
/// </summary>
internal sealed record OrderDraftState : OrderState
{
    /// <inheritdoc />
    public override string Code => "draft";
}
