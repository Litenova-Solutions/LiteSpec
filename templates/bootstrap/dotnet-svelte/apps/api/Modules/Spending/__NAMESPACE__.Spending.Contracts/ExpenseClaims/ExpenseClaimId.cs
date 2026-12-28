using System.Diagnostics.CodeAnalysis;
using __NAMESPACE__.Kernel.Values;

namespace __NAMESPACE__.Spending.Contracts.ExpenseClaims;

/// <summary>
///     Strongly typed version 7 UUID identifying one employee expense claim.
/// </summary>
public readonly record struct ExpenseClaimId : ITypedId, IParsable<ExpenseClaimId>
{
    private ExpenseClaimId(Guid value)
    {
        Value = value;
    }

    /// <summary>
    ///     Underlying non-empty UUID.
    /// </summary>
    public Guid Value { get; }

    /// <summary>
    ///     Allocates a new time-ordered version 7 expense claim identifier.
    /// </summary>
    /// <returns>The newly generated <see cref="ExpenseClaimId" />.</returns>
    public static ExpenseClaimId New() => new(Guid.CreateVersion7());

    /// <summary>
    ///     Wraps an existing non-empty UUID as an <see cref="ExpenseClaimId" />.
    /// </summary>
    /// <param name="value">The non-empty UUID value.</param>
    /// <returns>The typed <see cref="ExpenseClaimId" />.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="value" /> is <see cref="Guid.Empty" />.</exception>
    public static ExpenseClaimId From(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("The expense claim identifier cannot be empty.", nameof(value));
        }

        return new ExpenseClaimId(value);
    }

    /// <inheritdoc />
    public static ExpenseClaimId Parse(string value, IFormatProvider? provider) => From(Guid.Parse(value));

    /// <inheritdoc />
    public static bool TryParse(
        [NotNullWhen(true)] string? value,
        IFormatProvider? provider,
        [MaybeNullWhen(false)] out ExpenseClaimId result)
    {
        if (Guid.TryParse(value, out var parsed) && parsed != Guid.Empty)
        {
            result = new ExpenseClaimId(parsed);
            return true;
        }

        result = default;
        return false;
    }

    /// <inheritdoc />
    public override string ToString() => Value.ToString();
}
