using System.Linq;

namespace Claimwick.Kernel.Values;

/// <summary>One ISO 3166-1 alpha-2 country code, stored upper case.</summary>
public readonly record struct CountryCode
{
    private CountryCode(string value)
    {
        Value = value;
    }

    /// <summary>The two-letter code.</summary>
    public string Value { get; }

    /// <summary>Builds the code from text, refusing anything but two letters.</summary>
    public static CountryCode From(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length != 2 || !value.Trim().All(char.IsLetter))
        {
            throw new ArgumentException("A country code must hold two letters.", nameof(value));
        }

        return new CountryCode(value.Trim().ToUpperInvariant());
    }

    /// <inheritdoc />
    public override string ToString() => Value;
}
