namespace __NAMESPACE__.Spending.Contracts;

/// <summary>
///     Authorization permission identifiers governing Spending module operations.
/// </summary>
/// <implements>module/spending</implements>
public static class SpendingPermissions
{
    /// <summary>
    ///     Draft a new employee expense claim.
    /// </summary>
    public const string DraftClaims = "draft-expense-claim";

    /// <summary>
    ///     Submit a drafted expense claim for approval.
    /// </summary>
    public const string SubmitClaims = "submit-expense-claim";

    /// <summary>
    ///     Approve a submitted expense claim for reimbursement.
    /// </summary>
    public const string ApproveClaims = "approve-expense-claim";

    /// <summary>
    ///     List and inspect expense claims.
    /// </summary>
    public const string ReadClaims = "read-expense-claim";
}
