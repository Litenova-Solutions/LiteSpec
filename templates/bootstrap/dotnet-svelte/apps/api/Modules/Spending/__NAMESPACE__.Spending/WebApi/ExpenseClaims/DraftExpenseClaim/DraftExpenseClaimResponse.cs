namespace __NAMESPACE__.Spending.WebApi.ExpenseClaims.DraftExpenseClaim;

/// <summary>
///     Wire response payload returned after drafting an expense claim.
/// </summary>
public sealed class DraftExpenseClaimResponse
{
    /// <summary>
    ///     Allocated expense claim identifier.
    /// </summary>
    public required Guid ClaimId { get; init; }

    /// <summary>
    ///     Normalized claim title.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    ///     Current lifecycle state code.
    /// </summary>
    public required string State { get; init; }
}
