using System;
using System.Diagnostics.CodeAnalysis;

namespace __NAMESPACE__.Kernel.Values;

/// <summary>The identifier of the health-visitor actor that notification audiences name.</summary>
/// <follows>decision/0002-health-visitor-identifier</follows>
public readonly record struct HealthVisitorId : ITypedId, IParsable<HealthVisitorId>
{
    private HealthVisitorId(Guid value)
    {
        Value = value;
    }

    /// <summary>The identifier value.</summary>
    public Guid Value { get; }

    /// <summary>Creates a health-visitor identifier from its GUID value, turning away the empty value.</summary>
    /// <param name="value">The GUID value.</param>
    /// <exception cref="ArgumentException">The value is empty.</exception>
    public static HealthVisitorId From(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("The health-visitor identifier is empty.", nameof(value));
        }

        return new HealthVisitorId(value);
    }

    /// <summary>Parses a health-visitor identifier from its text, for route and query binding.</summary>
    /// <param name="value">The identifier text.</param>
    /// <param name="provider">The format provider.</param>
    public static HealthVisitorId Parse(string value, IFormatProvider? provider) =>
        From(Guid.Parse(value));

    /// <summary>Tries to parse a health-visitor identifier from its text, for route and query binding.</summary>
    /// <param name="value">The identifier text.</param>
    /// <param name="provider">The format provider.</param>
    /// <param name="result">The identifier when the text is a non-empty GUID.</param>
    /// <returns>True when the parse succeeds and the value is not empty.</returns>
    public static bool TryParse([NotNullWhen(true)] string? value, IFormatProvider? provider, [MaybeNullWhen(false)] out HealthVisitorId result)
    {
        if (Guid.TryParse(value, out var parsed) && parsed != Guid.Empty)
        {
            result = new HealthVisitorId(parsed);
            return true;
        }

        result = default;
        return false;
    }

    /// <inheritdoc />
    public override string ToString() => Value.ToString();
}
