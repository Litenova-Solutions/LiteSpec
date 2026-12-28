namespace __NAMESPACE__.Spending.WebApi.ExpenseClaims.ApproveExpenseClaim;

/// <summary>
///     Wire response payload returned after approving an expense claim.
/// </summary>
public sealed class ApproveExpenseClaimResponse
{
    /// <summary>
    ///     Approved expense claim identifier.
    /// </summary>
    public required Guid ClaimId { get; init; }

    /// <summary>
    ///     Updated lifecycle state code.
    /// </summary>
    public required string State { get; init; }

    /// <summary>
    ///     UTC timestamp when the claim was approved.
    /// </summary>
    public required DateTimeOffset ApprovedAt { get; init; }
}
