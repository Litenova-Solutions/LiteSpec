using System.Linq;

namespace Claimwick.Kernel.Values;

/// <summary>One ISO 4217 currency code, stored upper case.</summary>
public readonly record struct CurrencyCode
{
    private CurrencyCode(string value)
    {
        Value = value;
    }

    /// <summary>The three-letter code.</summary>
    public string Value { get; }

    /// <summary>Builds the code from text, refusing anything but three letters.</summary>
    public static CurrencyCode From(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length != 3 || !value.Trim().All(char.IsLetter))
        {
            throw new ArgumentException("A currency code must hold three letters.", nameof(value));
        }

        return new CurrencyCode(value.Trim().ToUpperInvariant());
    }

    /// <inheritdoc />
    public override string ToString() => Value;
}
