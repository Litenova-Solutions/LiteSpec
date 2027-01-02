using LiteBus.Commands.Abstractions;
using __NAMESPACE__.Kernel.Values;
using __NAMESPACE__.Ordering.Contracts.Orders;
using __NAMESPACE__.Ordering.Domain.Orders;

namespace __NAMESPACE__.Ordering.Application.Orders.RefundOrder;

/// <summary>
///     Loads an <see cref="Order" />, records a capped partial or full refund, and stages it back to <see cref="IOrderRepository" />.
/// </summary>
/// <implements>use-case/ordering.refund-order</implements>
internal sealed class RefundOrderCommandHandler : ICommandHandler<RefundOrderCommand, RefundOrderCommandResult>
{
    private readonly IOrderRepository _orders;
    private readonly TimeProvider _clock;

    /// <summary>
    ///     Creates a new <see cref="RefundOrderCommandHandler" /> instance.
    /// </summary>
    /// <param name="orders">Order write repository.</param>
    /// <param name="clock">Time provider supplying deterministic UTC timestamps.</param>
    public RefundOrderCommandHandler(IOrderRepository orders, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(orders);
        ArgumentNullException.ThrowIfNull(clock);
        _orders = orders;
        _clock = clock;
    }

    /// <inheritdoc />
    public async Task<RefundOrderCommandResult> HandleAsync(
        RefundOrderCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var order = await _orders.GetByIdAsync(OrderId.From(command.OrderId), cancellationToken).ConfigureAwait(false);
        var refundedAt = _clock.GetUtcNow();
        order.Refund(Money.Create(command.Amount, order.Totals.GrossTotal.Currency), refundedAt);
        _orders.Store(order);

        return new RefundOrderCommandResult
        {
            OrderId = order.Id.Value,
            State = order.State.Code,
            RefundedAmount = order.Totals.RefundedAmount.Amount,
            RemainingRefundable = order.Totals.RemainingRefundable.Amount,
            RefundedAt = refundedAt,
        };
    }
}
