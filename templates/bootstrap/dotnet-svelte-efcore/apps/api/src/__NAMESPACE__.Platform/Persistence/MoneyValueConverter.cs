using System.Globalization;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using __NAMESPACE__.Kernel.Values;

namespace __NAMESPACE__.Platform.Persistence;

/// <summary>
/// Stores one <see cref="Money" /> value as its amount and currency joined in
/// one text column, such as <c>12.50 EUR</c>. Entity configurations apply this
/// converter to every <see cref="Money" /> property so the stored form matches
/// the wire form the platform JSON converter writes.
/// </summary>
/// <follows>litespec/packs/dotnet/persistence#store-each-aggregate-root-as-its-own-document</follows>
public sealed class MoneyValueConverter : ValueConverter<Money, string>
{
    /// <summary>Creates the converter between a money value and its stored text.</summary>
    public MoneyValueConverter()
        : base(
            money => Format(money),
            stored => Parse(stored))
    {
    }

    private static string Format(Money money) =>
        string.Create(CultureInfo.InvariantCulture, $"{money.Amount} {money.Currency}");

    private static Money Parse(string stored)
    {
        var separator = stored.LastIndexOf(' ');

        if (separator <= 0
            || !decimal.TryParse(stored[..separator], NumberStyles.Number, CultureInfo.InvariantCulture, out var amount)
            || !Money.TryCreate(amount, stored[(separator + 1)..], out var money))
        {
            throw new InvalidOperationException($"The stored money value '{stored}' is not an amount and a currency code.");
        }

        return money;
    }
}
