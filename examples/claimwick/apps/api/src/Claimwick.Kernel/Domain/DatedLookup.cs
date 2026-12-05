using System;
using System.Collections.Generic;

namespace Claimwick.Kernel.Domain;

/// <summary>One immutable lookup of dated rows that answers which rows stand on one date.</summary>
/// <typeparam name="T">The row type.</typeparam>
public sealed class DatedLookup<T>
{
    private readonly IReadOnlyList<T> rows;
    private readonly Func<T, DateOnly> validFrom;
    private readonly Func<T, DateOnly?> validTo;

    /// <summary>Creates the lookup over the given rows with their validity readers.</summary>
    public DatedLookup(IReadOnlyList<T> rows, Func<T, DateOnly> validFrom, Func<T, DateOnly?> validTo)
    {
        this.rows = rows ?? throw new ArgumentNullException(nameof(rows));
        this.validFrom = validFrom ?? throw new ArgumentNullException(nameof(validFrom));
        this.validTo = validTo ?? throw new ArgumentNullException(nameof(validTo));
    }

    /// <summary>Reads the rows in force on one date, in their stored order.</summary>
    public IReadOnlyList<T> InForceOn(DateOnly date)
    {
        var matching = new List<T>();
        foreach (var row in rows)
        {
            var end = validTo(row);
            if (validFrom(row) <= date && (end is null || date <= end.Value))
            {
                matching.Add(row);
            }
        }

        return matching;
    }
}
