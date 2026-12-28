using __NAMESPACE__.Kernel.Values;

namespace __NAMESPACE__.Spending.Options;

/// <summary>
///     Compose-time policy options governing receipt enforcement in the Spending module.
/// </summary>
/// <remarks>
///     Bound from the <see cref="SectionName" /> configuration section and validated on host startup
///     via <c>ValidateOnStart</c>.
/// </remarks>
/// <implements>module/spending</implements>
public sealed class SpendingOptions
{
    /// <summary>
    ///     Configuration section key (<c>Spending</c>).
    /// </summary>
    public const string SectionName = "Spending";

    /// <summary>
    ///     EUR amount above which an expense claim requires an attached receipt reference before submission.
    /// </summary>
    public decimal ReceiptRequiredAboveEur { get; set; } = 25m;

    /// <summary>
    ///     Returns the receipt threshold as an exact <see cref="Money" /> value in EUR.
    /// </summary>
    /// <returns>The configured receipt threshold in EUR.</returns>
    internal Money ToReceiptThreshold() => Money.Create(ReceiptRequiredAboveEur, Currency.Euro);

    /// <summary>
    ///     Reports whether the configured threshold is non-negative.
    /// </summary>
    /// <returns><see langword="true" /> when <see cref="ReceiptRequiredAboveEur" /> is zero or positive.</returns>
    internal bool IsValid() => ReceiptRequiredAboveEur >= 0m;
}
