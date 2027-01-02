namespace __NAMESPACE__.Ordering.Contracts;

/// <summary>
///     Stable domain refusal codes returned by the Ordering module across LiteBus and HTTP ProblemDetails.
/// </summary>
/// <implements>module/ordering</implements>
public static class OrderingRefusalCodes
{
    /// <summary>
    ///     The requested order was not found.
    /// </summary>
    public const string OrderNotFound = "ordering.order-not-found";

    /// <summary>
    ///     The order reference is blank or exceeds 160 characters.
    /// </summary>
    public const string OrderReferenceInvalid = "ordering.order-reference-invalid";

    /// <summary>
    ///     The order subtotal or refund amount must be strictly greater than zero.
    /// </summary>
    public const string OrderAmountInvalid = "ordering.order-amount-invalid";

    /// <summary>
    ///     The requested refund would exceed the order's remaining refundable gross balance.
    /// </summary>
    public const string OrderRefundExceedsTotal = "ordering.order-refund-exceeds-total";

    /// <summary>
    ///     The requested order lifecycle transition is not permitted in its current state.
    /// </summary>
    public const string OrderStateTransitionInvalid = "ordering.order-state-transition-invalid";
}
