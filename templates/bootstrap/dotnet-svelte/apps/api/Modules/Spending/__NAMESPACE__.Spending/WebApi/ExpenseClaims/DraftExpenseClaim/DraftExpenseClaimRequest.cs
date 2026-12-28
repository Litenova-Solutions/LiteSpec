namespace __NAMESPACE__.Spending.WebApi.ExpenseClaims.DraftExpenseClaim;

/// <summary>
///     Wire request payload for drafting a new expense claim.
/// </summary>
public sealed class DraftExpenseClaimRequest
{
    /// <summary>
    ///     Short business description of the expense.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    ///     Positive monetary reimbursement amount.
    /// </summary>
    public required decimal Amount { get; init; }

    /// <summary>
    ///     ISO 4217 currency code (defaults to EUR).
    /// </summary>
    public string CurrencyCode { get; init; } = "EUR";

    /// <summary>
    ///     Optional receipt reference attached at draft time.
    /// </summary>
    public string? ReceiptReference { get; init; }
}
