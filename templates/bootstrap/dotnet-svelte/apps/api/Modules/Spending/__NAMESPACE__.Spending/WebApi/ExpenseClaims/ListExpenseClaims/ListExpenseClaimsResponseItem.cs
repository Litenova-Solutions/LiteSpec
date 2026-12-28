namespace __NAMESPACE__.Spending.WebApi.ExpenseClaims.ListExpenseClaims;

/// <summary>
///     Single expense claim item returned by the list claims endpoint.
/// </summary>
public sealed class ListExpenseClaimsResponseItem
{
    /// <summary>
    ///     Expense claim identifier.
    /// </summary>
    public required Guid ClaimId { get; init; }

    /// <summary>
    ///     Claim title.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    ///     Monetary claim amount.
    /// </summary>
    public required decimal Amount { get; init; }

    /// <summary>
    ///     ISO 4217 currency code.
    /// </summary>
    public required string Currency { get; init; }

    /// <summary>
    ///     Attached receipt reference, or empty string when absent.
    /// </summary>
    public required string ReceiptReference { get; init; }

    /// <summary>
    ///     Lifecycle state code.
    /// </summary>
    public required string State { get; init; }

    /// <summary>
    ///     UTC timestamp when the claim was drafted.
    /// </summary>
    public required DateTimeOffset DraftedAt { get; init; }
}
