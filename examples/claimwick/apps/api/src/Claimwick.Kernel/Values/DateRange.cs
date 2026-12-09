using System;

namespace Claimwick.Kernel.Values;

/// <summary>One inclusive date range with an optional end, left out while the range stands.</summary>
public sealed record DateRange
{
    private DateRange(DateOnly start, DateOnly? end)
    {
        Start = start;
        End = end;
    }

    /// <summary>The first date the range covers.</summary>
    public DateOnly Start { get; }

    /// <summary>The last date the range covers, left out while the range stands.</summary>
    public DateOnly? End { get; }

    /// <summary>Builds one range, refusing an end that does not come after the start.</summary>
    public static DateRange Create(DateOnly start, DateOnly? end)
    {
        if (end.HasValue && end.Value <= start)
        {
            throw new ArgumentException("A date range must end after it starts.", nameof(end));
        }

        return new DateRange(start, end);
    }

    /// <summary>States whether the range covers one date.</summary>
    public bool Contains(DateOnly date) => Start <= date && (End is null || date <= End.Value);
}
