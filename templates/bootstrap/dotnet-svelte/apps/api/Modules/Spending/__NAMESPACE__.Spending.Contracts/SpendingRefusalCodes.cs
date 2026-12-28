namespace __NAMESPACE__.Spending.Contracts;

/// <summary>
///     Stable domain refusal codes returned by the Spending module across LiteBus and HTTP ProblemDetails.
/// </summary>
/// <implements>module/spending</implements>
public static class SpendingRefusalCodes
{
    /// <summary>
    ///     The requested expense claim was not found.
    /// </summary>
    public const string ClaimNotFound = "spending.claim-not-found";

    /// <summary>
    ///     The expense claim title is blank or exceeds 160 characters.
    /// </summary>
    public const string ClaimTitleInvalid = "spending.claim-title-invalid";

    /// <summary>
    ///     The expense claim amount must be strictly greater than zero.
    /// </summary>
    public const string ClaimAmountInvalid = "spending.claim-amount-invalid";

    /// <summary>
    ///     An expense claim above the configured receipt threshold requires an attached receipt reference.
    /// </summary>
    public const string ClaimReceiptRequired = "spending.claim-receipt-required";

    /// <summary>
    ///     The requested expense claim lifecycle transition is not permitted in its current state.
    /// </summary>
    public const string ClaimStateTransitionInvalid = "spending.claim-state-transition-invalid";
}
