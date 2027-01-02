using LiteBus.Commands.Abstractions;
using Microsoft.Extensions.Options;
using __NAMESPACE__.Kernel.Values;
using __NAMESPACE__.Ordering.Contracts.Orders;
using __NAMESPACE__.Ordering.Domain.Orders;
using __NAMESPACE__.Ordering.Options;

namespace __NAMESPACE__.Ordering.Application.Orders.PlaceOrder;

/// <summary>
///     Places a new <see cref="Order" /> aggregate with configured VAT rate and stages it in <see cref="IOrderRepository" />.
/// </summary>
/// <implements>use-case/ordering.place-order</implements>
internal sealed class PlaceOrderCommandHandler : ICommandHandler<PlaceOrderCommand, PlaceOrderCommandResult>
{
    private readonly IOrderRepository _orders;
    private readonly IOptions<OrderingOptions> _options;
    private readonly TimeProvider _clock;

    /// <summary>
    ///     Creates a new <see cref="PlaceOrderCommandHandler" /> instance.
    /// </summary>
    /// <param name="orders">Order write repository.</param>
    /// <param name="options">Startup-validated Ordering VAT options.</param>
    /// <param name="clock">Time provider supplying deterministic UTC timestamps.</param>
    public PlaceOrderCommandHandler(
        IOrderRepository orders,
        IOptions<OrderingOptions> options,
        TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(orders);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(clock);
        _orders = orders;
        _options = options;
        _clock = clock;
    }

    /// <inheritdoc />
    public Task<PlaceOrderCommandResult> HandleAsync(
        PlaceOrderCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var order = Order.Place(
            OrderId.New(),
            OrderReference.Create(command.Reference),
            Money.Create(command.Subtotal, Currency.FromCode(command.CurrencyCode)),
            _options.Value.DefaultVatRatePercent,
            _clock.GetUtcNow());

        _orders.Store(order);

        return Task.FromResult(new PlaceOrderCommandResult
        {
            OrderId = order.Id.Value,
            Reference = order.Reference.Value,
            VatAmount = order.Totals.VatAmount.Amount,
            GrossTotal = order.Totals.GrossTotal.Amount,
            CurrencyCode = order.Totals.GrossTotal.Currency.Code,
            State = order.State.Code,
        });
    }
}
