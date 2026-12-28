namespace __NAMESPACE__.Spending.Domain.ExpenseClaims.Receipts;

/// <summary>
///     Indicates that no receipt reference is attached to the expense claim.
/// </summary>
internal sealed record ExpenseClaimReceiptAbsent : ExpenseClaimReceipt
{
    private ExpenseClaimReceiptAbsent()
    {
    }

    /// <inheritdoc />
    public override string Code => AbsentCode;

    /// <summary>
    ///     Creates an <see cref="ExpenseClaimReceiptAbsent" /> value.
    /// </summary>
    /// <returns>An absent receipt value.</returns>
    public static ExpenseClaimReceiptAbsent Create() => new();
}
