namespace __NAMESPACE__.Ordering.WebApi.Orders.PlaceOrder;

/// <summary>
///     HTTP request payload for placing a new customer order.
/// </summary>
public sealed class PlaceOrderRequest
{
    /// <summary>
    ///     Short customer or catalog reference identifying the order.
    /// </summary>
    public required string Reference { get; init; }

    /// <summary>
    ///     Strictly positive net subtotal before VAT.
    /// </summary>
    public required decimal Subtotal { get; init; }

    /// <summary>
    ///     ISO 4217 currency code (defaults to EUR).
    /// </summary>
    public string CurrencyCode { get; init; } = "EUR";
}
