using __NAMESPACE__.Kernel.Domain;

namespace __NAMESPACE__.Spending.Domain.ExpenseClaims.Receipts;

/// <summary>
///     Closed polymorphic union representing whether an <see cref="ExpenseClaim" /> carries
///     an attached receipt reference.
/// </summary>
internal abstract record ExpenseClaimReceipt : IValueObject
{
    /// <summary>
    ///     Stable discriminator code for an absent receipt.
    /// </summary>
    public const string AbsentCode = "absent";

    /// <summary>
    ///     Stable discriminator code for an attached receipt reference.
    /// </summary>
    public const string AttachedCode = "attached";

    /// <summary>
    ///     Initializes a concrete receipt case.
    /// </summary>
    private protected ExpenseClaimReceipt()
    {
    }

    /// <summary>
    ///     Discriminator code for persistence indexing and contract projection.
    /// </summary>
    public abstract string Code { get; }

    /// <summary>
    ///     Creates a receipt value representing no attached receipt.
    /// </summary>
    /// <returns>An <see cref="ExpenseClaimReceiptAbsent" /> value.</returns>
    public static ExpenseClaimReceipt Absent() => ExpenseClaimReceiptAbsent.Create();

    /// <summary>
    ///     Creates a receipt value carrying a validated non-blank receipt reference.
    /// </summary>
    /// <param name="reference">The non-blank receipt reference string.</param>
    /// <returns>An <see cref="ExpenseClaimReceiptAttached" /> value.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="reference" /> is blank.</exception>
    public static ExpenseClaimReceipt Attached(string reference) =>
        ExpenseClaimReceiptAttached.Create(reference);

    /// <summary>
    ///     Creates either <see cref="ExpenseClaimReceiptAbsent" /> or <see cref="ExpenseClaimReceiptAttached" />
    ///     from an optional boundary input string.
    /// </summary>
    /// <param name="reference">Optional receipt reference text.</param>
    /// <returns>The closed <see cref="ExpenseClaimReceipt" /> union case.</returns>
    public static ExpenseClaimReceipt FromInput(string? reference) =>
        string.IsNullOrWhiteSpace(reference) ? Absent() : Attached(reference);
}
