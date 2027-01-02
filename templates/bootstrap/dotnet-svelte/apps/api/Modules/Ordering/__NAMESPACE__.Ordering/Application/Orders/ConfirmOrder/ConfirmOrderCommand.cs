using LiteBus.Commands.Abstractions;

namespace __NAMESPACE__.Ordering.Application.Orders.ConfirmOrder;

/// <summary>
///     Command confirming a placed draft order for fulfillment.
/// </summary>
/// <implements>use-case/ordering.confirm-order#inputs</implements>
internal sealed class ConfirmOrderCommand : ICommand<ConfirmOrderCommandResult>
{
    /// <summary>
    ///     Identifier of the draft order to confirm.
    /// </summary>
    public required Guid OrderId { get; init; }
}
