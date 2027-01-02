using __NAMESPACE__.Kernel.Domain;

namespace __NAMESPACE__.Kernel.Values;

/// <summary>
///     Closed ISO 4217 currency value object with decimal scale metadata.
/// </summary>
public readonly record struct Currency : IValueObject
{
    private Currency(string code, int decimalPlaces)
    {
        Code = code;
        DecimalPlaces = decimalPlaces;
    }

    /// <summary>
    ///     ISO 4217 three-letter currency code.
    /// </summary>
    public string Code { get; }

    /// <summary>
    ///     Number of minor-unit decimal places for rounding.
    /// </summary>
    public int DecimalPlaces { get; }

    /// <summary>
    ///     Euro currency (<c>EUR</c>).
    /// </summary>
    public static Currency Euro => new("EUR", 2);

    /// <summary>
    ///     United States dollar currency (<c>USD</c>).
    /// </summary>
    public static Currency UsDollar => new("USD", 2);

    /// <summary>
    ///     Resolves a supported currency from its ISO 4217 code.
    /// </summary>
    /// <param name="code">The three-letter currency code.</param>
    /// <returns>The validated <see cref="Currency" />.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="code" /> is unsupported.</exception>
    public static Currency FromCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("Currency code is required.", nameof(code));
        }

        return code.Trim().ToUpperInvariant() switch
        {
            "EUR" => Euro,
            "USD" => UsDollar,
            _ => throw new ArgumentException($"Currency '{code}' is not supported.", nameof(code)),
        };
    }

    /// <inheritdoc />
    public override string ToString() => Code;
}
