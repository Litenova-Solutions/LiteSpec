namespace __NAMESPACE__.Ordering.Contracts;

/// <summary>
///     Permission identifiers governing Ordering module commands and queries.
/// </summary>
/// <implements>module/ordering</implements>
public static class OrderingPermissions
{
    /// <summary>
    ///     Permission required to place a new customer order.
    /// </summary>
    public const string PlaceOrder = "ordering.place-order";

    /// <summary>
    ///     Permission required to confirm a placed draft order.
    /// </summary>
    public const string ConfirmOrder = "ordering.confirm-order";

    /// <summary>
    ///     Permission required to issue a partial or full refund against a confirmed order.
    /// </summary>
    public const string RefundOrder = "ordering.refund-order";

    /// <summary>
    ///     Permission required to list and inspect orders.
    /// </summary>
    public const string ReadOrder = "ordering.read-order";
}
