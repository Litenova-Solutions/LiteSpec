using __NAMESPACE__.Kernel.Domain;

namespace __NAMESPACE__.Kernel.Values;

/// <summary>
///     Exact monetary amount denominated in a single <see cref="Currency" />.
/// </summary>
public readonly record struct Money : IValueObject, IComparable<Money>
{
    private Money(decimal amount, Currency currency)
    {
        Amount = amount;
        Currency = currency;
    }

    /// <summary>
    ///     Amount rounded to the currency's decimal scale.
    /// </summary>
    public decimal Amount { get; }

    /// <summary>
    ///     Currency the amount is denominated in.
    /// </summary>
    public Currency Currency { get; }

    /// <summary>
    ///     Creates a monetary amount rounded half away from zero to the currency scale.
    /// </summary>
    /// <param name="amount">The unrounded decimal amount.</param>
    /// <param name="currency">The currency.</param>
    /// <returns>The rounded <see cref="Money" /> value.</returns>
    public static Money Create(decimal amount, Currency currency) =>
        new(decimal.Round(amount, currency.DecimalPlaces, MidpointRounding.AwayFromZero), currency);

    /// <summary>
    ///     Creates a zero monetary amount in <paramref name="currency" />.
    /// </summary>
    /// <param name="currency">The currency.</param>
    /// <returns>Zero in <paramref name="currency" />.</returns>
    public static Money Zero(Currency currency) => new(0m, currency);

    /// <summary>
    ///     Reports whether the amount is strictly positive.
    /// </summary>
    /// <returns><see langword="true" /> when <see cref="Amount" /> is greater than zero.</returns>
    public bool IsPositive() => Amount > 0m;

    /// <inheritdoc />
    public int CompareTo(Money other)
    {
        if (Currency != other.Currency)
        {
            throw new ArgumentException(
                $"Cannot compare '{Currency.Code}' with '{other.Currency.Code}'.",
                nameof(other));
        }

        return Amount.CompareTo(other.Amount);
    }

    /// <summary>
    ///     Reports whether <paramref name="left" /> exceeds <paramref name="right" /> in the same currency.
    /// </summary>
    public static bool operator >(Money left, Money right) => left.CompareTo(right) > 0;

    /// <summary>
    ///     Reports whether <paramref name="left" /> is less than <paramref name="right" /> in the same currency.
    /// </summary>
    public static bool operator <(Money left, Money right) => left.CompareTo(right) < 0;

    /// <summary>
    ///     Reports whether <paramref name="left" /> is greater than or equal to <paramref name="right" /> in the same currency.
    /// </summary>
    public static bool operator >=(Money left, Money right) => left.CompareTo(right) >= 0;

    /// <summary>
    ///     Reports whether <paramref name="left" /> is less than or equal to <paramref name="right" /> in the same currency.
    /// </summary>
    public static bool operator <=(Money left, Money right) => left.CompareTo(right) <= 0;

    /// <inheritdoc />
    public override string ToString() => $"{Currency.Code} {Amount:F2}";
}
