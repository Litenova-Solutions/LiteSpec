using LiteBus.Commands.Abstractions;

namespace __NAMESPACE__.Ordering.Application.Orders.PlaceOrder;

/// <summary>
///     Command placing a new customer order with net subtotal and currency.
/// </summary>
/// <implements>use-case/ordering.place-order#inputs</implements>
internal sealed class PlaceOrderCommand : ICommand<PlaceOrderCommandResult>
{
    /// <summary>
    ///     Short customer or catalog reference identifying the order.
    /// </summary>
    public required string Reference { get; init; }

    /// <summary>
    ///     Strictly positive net subtotal excluding VAT.
    /// </summary>
    public required decimal Subtotal { get; init; }

    /// <summary>
    ///     ISO 4217 currency code (defaults to EUR).
    /// </summary>
    public string CurrencyCode { get; init; } = "EUR";
}
