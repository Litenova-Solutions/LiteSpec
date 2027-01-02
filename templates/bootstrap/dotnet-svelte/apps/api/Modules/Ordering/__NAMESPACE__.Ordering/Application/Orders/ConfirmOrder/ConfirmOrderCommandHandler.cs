using LiteBus.Commands.Abstractions;
using __NAMESPACE__.Ordering.Contracts.Orders;
using __NAMESPACE__.Ordering.Domain.Orders;

namespace __NAMESPACE__.Ordering.Application.Orders.ConfirmOrder;

/// <summary>
///     Loads an <see cref="Order" />, transitions it to confirmed state, and stages it back to <see cref="IOrderRepository" />.
/// </summary>
/// <implements>use-case/ordering.confirm-order</implements>
internal sealed class ConfirmOrderCommandHandler : ICommandHandler<ConfirmOrderCommand, ConfirmOrderCommandResult>
{
    private readonly IOrderRepository _orders;
    private readonly TimeProvider _clock;

    /// <summary>
    ///     Creates a new <see cref="ConfirmOrderCommandHandler" /> instance.
    /// </summary>
    /// <param name="orders">Order write repository.</param>
    /// <param name="clock">Time provider supplying deterministic UTC timestamps.</param>
    public ConfirmOrderCommandHandler(IOrderRepository orders, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(orders);
        ArgumentNullException.ThrowIfNull(clock);
        _orders = orders;
        _clock = clock;
    }

    /// <inheritdoc />
    public async Task<ConfirmOrderCommandResult> HandleAsync(
        ConfirmOrderCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var order = await _orders.GetByIdAsync(OrderId.From(command.OrderId), cancellationToken).ConfigureAwait(false);
        var confirmedAt = _clock.GetUtcNow();
        order.Confirm(confirmedAt);
        _orders.Store(order);

        return new ConfirmOrderCommandResult
        {
            OrderId = order.Id.Value,
            State = order.State.Code,
            ConfirmedAt = confirmedAt,
        };
    }
}
