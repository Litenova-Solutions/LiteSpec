using __NAMESPACE__.Kernel.Domain;
using __NAMESPACE__.Spending.Domain.ExpenseClaims.Exceptions;

namespace __NAMESPACE__.Spending.Domain.ExpenseClaims;

/// <summary>
///     Validated, trimmed description of an <see cref="ExpenseClaim" /> (1 to 160 characters).
/// </summary>
internal readonly record struct ExpenseClaimTitle : IValueObject
{
    /// <summary>
    ///     Maximum allowed character length for an expense claim title.
    /// </summary>
    public const int MaxLength = 160;

    private ExpenseClaimTitle(string value)
    {
        Value = value;
    }

    /// <summary>
    ///     Normalized non-blank claim title text.
    /// </summary>
    public string Value { get; }

    /// <summary>
    ///     Creates a validated <see cref="ExpenseClaimTitle" /> from raw caller input.
    /// </summary>
    /// <param name="value">Raw expense title text.</param>
    /// <returns>The normalized <see cref="ExpenseClaimTitle" />.</returns>
    /// <exception cref="ExpenseClaimTitleInvalidDomainException">
    ///     Thrown when <paramref name="value" /> is blank or exceeds <see cref="MaxLength" /> characters.
    /// </exception>
    public static ExpenseClaimTitle Create(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ExpenseClaimTitleInvalidDomainException();
        }

        var trimmed = value.Trim();
        if (trimmed.Length > MaxLength)
        {
            throw new ExpenseClaimTitleInvalidDomainException();
        }

        return new ExpenseClaimTitle(trimmed);
    }

    /// <inheritdoc />
    public override string ToString() => Value;
}
