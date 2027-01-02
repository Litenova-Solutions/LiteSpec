namespace __NAMESPACE__.Ordering.WebApi.Orders.PlaceOrder;

/// <summary>
///     HTTP response payload returned after placing a new customer order.
/// </summary>
public sealed class PlaceOrderResponse
{
    /// <summary>
    ///     Identifier of the newly placed order.
    /// </summary>
    public required Guid OrderId { get; init; }

    /// <summary>
    ///     Normalized order reference.
    /// </summary>
    public required string Reference { get; init; }

    /// <summary>
    ///     Calculated VAT amount.
    /// </summary>
    public required decimal VatAmount { get; init; }

    /// <summary>
    ///     Calculated gross total including VAT.
    /// </summary>
    public required decimal GrossTotal { get; init; }

    /// <summary>
    ///     Initial lifecycle state code.
    /// </summary>
    public required string State { get; init; }
}
