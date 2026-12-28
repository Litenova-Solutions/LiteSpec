namespace __NAMESPACE__.Spending.Domain.ExpenseClaims.Receipts;

/// <summary>
///     Carries a validated receipt reference attached to the expense claim.
/// </summary>
internal sealed record ExpenseClaimReceiptAttached : ExpenseClaimReceipt
{
    private ExpenseClaimReceiptAttached(string reference)
    {
        Reference = reference;
    }

    /// <inheritdoc />
    public override string Code => AttachedCode;

    /// <summary>
    ///     Normalized receipt reference identifier or storage key.
    /// </summary>
    public string Reference { get; }

    /// <summary>
    ///     Creates a validated <see cref="ExpenseClaimReceiptAttached" /> value.
    /// </summary>
    /// <param name="reference">Non-blank receipt reference string.</param>
    /// <returns>An attached receipt value.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="reference" /> is blank.</exception>
    public static ExpenseClaimReceiptAttached Create(string reference)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            throw new ArgumentException("Receipt reference cannot be blank.", nameof(reference));
        }

        return new ExpenseClaimReceiptAttached(reference.Trim());
    }
}
