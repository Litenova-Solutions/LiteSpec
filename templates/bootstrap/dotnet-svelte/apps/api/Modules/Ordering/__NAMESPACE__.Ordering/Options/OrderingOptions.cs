namespace __NAMESPACE__.Ordering.Options;

/// <summary>
///     Compose-time tax and checkout options governing the Ordering module.
/// </summary>
/// <remarks>
///     Bound from the <see cref="SectionName" /> configuration section and validated on host startup
///     via <c>ValidateOnStart</c>.
/// </remarks>
/// <implements>module/ordering</implements>
public sealed class OrderingOptions
{
    /// <summary>
    ///     Configuration section key (<c>Ordering</c>).
    /// </summary>
    public const string SectionName = "Ordering";

    /// <summary>
    ///     Default VAT percentage applied to placed orders (defaults to 21%).
    /// </summary>
    public decimal DefaultVatRatePercent { get; set; } = 21m;

    /// <summary>
    ///     Reports whether the configured VAT percentage lies within the valid 0..30 range.
    /// </summary>
    /// <returns><see langword="true" /> when <see cref="DefaultVatRatePercent" /> is between 0 and 30 inclusive.</returns>
    internal bool IsValid() => DefaultVatRatePercent is >= 0m and <= 30m;
}
