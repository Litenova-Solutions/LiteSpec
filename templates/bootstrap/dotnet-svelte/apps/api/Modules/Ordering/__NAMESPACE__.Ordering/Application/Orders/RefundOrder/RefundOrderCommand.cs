using LiteBus.Commands.Abstractions;

namespace __NAMESPACE__.Ordering.Application.Orders.RefundOrder;

/// <summary>
///     Command issuing a partial or full refund against a confirmed order.
/// </summary>
/// <implements>use-case/ordering.refund-order#inputs</implements>
internal sealed class RefundOrderCommand : ICommand<RefundOrderCommandResult>
{
    /// <summary>
    ///     Identifier of the confirmed order to refund.
    /// </summary>
    public required Guid OrderId { get; init; }

    /// <summary>
    ///     Strictly positive gross monetary amount to refund.
    /// </summary>
    public required decimal Amount { get; init; }
}
