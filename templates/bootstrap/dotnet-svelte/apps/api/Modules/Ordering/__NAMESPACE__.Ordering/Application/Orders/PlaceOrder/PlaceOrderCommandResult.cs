using __NAMESPACE__.Kernel.Values;
using __NAMESPACE__.Ordering.Contracts.Orders;

namespace __NAMESPACE__.Ordering.Application.Orders.PlaceOrder;

/// <summary>
///     Result returned after placing a new customer order.
/// </summary>
/// <implements>use-case/ordering.place-order#outputs</implements>
internal sealed class PlaceOrderCommandResult
{
    /// <summary>
    ///     Identifier of the newly placed order.
    /// </summary>
    public required OrderId OrderId { get; init; }

    /// <summary>
    ///     Normalized order reference.
    /// </summary>
    public required string Reference { get; init; }

    /// <summary>
    ///     Calculated VAT amount.
    /// </summary>
    public required Money VatAmount { get; init; }

    /// <summary>
    ///     Calculated gross total including VAT.
    /// </summary>
    public required Money GrossTotal { get; init; }

    /// <summary>
    ///     Initial lifecycle state code (<c>draft</c>).
    /// </summary>
    public required string State { get; init; }
}
