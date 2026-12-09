using System;
using System.Collections.Generic;
using System.Linq;
using Claimwick.Travel.Mileage;
using Claimwick.Travel.PerDiem;

namespace Claimwick.Travel;

/// <summary>The registered travel sets, keyed by country and validated before the host serves them. Only hosts add sets.</summary>
/// <follows>litespec/core/rulebooks#check-shape-at-compile-time-and-dates-at-startup</follows>
public sealed class TravelRegistry
{
    /// <summary>The days before a row end that raise an expiring row warning.</summary>
    private const int ExpiringRowWarningDays = 90;

    private readonly Dictionary<string, ITravelSet> sets = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Creates the empty registry hosts fill with one set per country.</summary>
    public TravelRegistry()
    {
    }

    /// <summary>The registered sets.</summary>
    public IReadOnlyCollection<ITravelSet> Sets => sets.Values;

    /// <summary>Adds one set. Each country registers one set.</summary>
    public TravelRegistry Add(ITravelSet set)
    {
        if (set is null)
        {
            throw new ArgumentNullException(nameof(set));
        }

        if (sets.ContainsKey(set.Country))
        {
            throw new InvalidOperationException($"The travel set for country '{set.Country}' is already registered.");
        }

        sets.Add(set.Country, set);
        return this;
    }

    /// <summary>Adds the set of type TSet.</summary>
    public TravelRegistry Add<TSet>()
        where TSet : ITravelSet, new()
    {
        return Add(new TSet());
    }

    /// <summary>Reads the set of one country, refusing with a reason when none is registered.</summary>
    public ITravelSet For(string country)
    {
        if (country is null)
        {
            throw new ArgumentNullException(nameof(country));
        }

        if (sets.TryGetValue(country, out var set))
        {
            return set;
        }

        throw new TravelRuleMissingException($"No travel set is registered for country '{country}'.");
    }

    /// <summary>Validates every registered set at the given moment, returning the errors that stop serving and the warnings operators read.</summary>
    public TravelValidationResult Validate(TimeProvider timeProvider)
    {
        if (timeProvider is null)
        {
            throw new ArgumentNullException(nameof(timeProvider));
        }

        var errors = new List<string>();
        var warnings = new List<string>();
        if (sets.Count == 0)
        {
            errors.Add("No travel set is registered. Register one set per country with Add.");
            return new TravelValidationResult(errors, warnings);
        }

        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        foreach (var set in sets.Values)
        {
            ValidateSet(set, today, errors, warnings);
        }

        return new TravelValidationResult(errors, warnings);
    }

    /// <summary>Validates every registered set against the system clock, throwing the first error that stops serving.</summary>
    public void Validate()
    {
        var result = Validate(TimeProvider.System);
        if (!result.IsValid)
        {
            throw new InvalidOperationException(result.Errors[0]);
        }
    }

    private static void ValidateSet(ITravelSet set, DateOnly today, List<string> errors, List<string> warnings)
    {
        if (string.IsNullOrWhiteSpace(set.Version))
        {
            errors.Add($"The travel set for country '{set.Country}' carries no version.");
            return;
        }

        var yearStart = new DateOnly(today.Year, 1, 1);
        var yearEnd = new DateOnly(today.Year, 12, 31);

        ValidateSeries(
            set.Country,
            "per-diem rate",
            new[] { PerDiemRole.FullDay.Code, PerDiemRole.PartialDay.Code },
            set.PerDiemRates.Select(row => (Code: row.Role.Code, Key: row.Key.Value, Country: row.Country, From: row.ValidFrom, To: row.ValidTo)).ToList(),
            yearStart,
            yearEnd,
            today,
            errors,
            warnings);

        ValidateSeries(
            set.Country,
            "mileage rate",
            new[] { VehicleKind.Car.Code, VehicleKind.Motorcycle.Code, VehicleKind.Bicycle.Code },
            set.MileageRates.Select(row => (Code: row.Vehicle.Code, Key: row.Key.Value, Country: row.Country, From: row.ValidFrom, To: row.ValidTo)).ToList(),
            yearStart,
            yearEnd,
            today,
            errors,
            warnings);
    }

    private static void ValidateSeries(
        string country,
        string subject,
        IReadOnlyList<string> required,
        IReadOnlyList<(string Code, string Key, string Country, DateOnly From, DateOnly? To)> rows,
        DateOnly yearStart,
        DateOnly yearEnd,
        DateOnly today,
        List<string> errors,
        List<string> warnings)
    {
        foreach (var row in rows)
        {
            if (!string.Equals(row.Country, country, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"The {country} travel set holds row '{row.Key}' of country '{row.Country}'.");
            }

            if (row.To.HasValue && row.To.Value >= today && row.To.Value <= today.AddDays(ExpiringRowWarningDays))
            {
                warnings.Add($"The {country} travel set holds {subject} row '{row.Key}' ending on {row.To.Value:yyyy-MM-dd}.");
            }
        }

        foreach (var code in required)
        {
            var series = rows.Where(row => string.Equals(row.Code, code, StringComparison.Ordinal)).OrderBy(row => row.From).ToList();
            if (series.Count == 0)
            {
                errors.Add($"The {country} travel set states no {subject} row for '{code}'.");
                continue;
            }

            for (var index = 1; index < series.Count; index++)
            {
                var previous = series[index - 1];
                if (previous.To is null || series[index].From <= previous.To.Value)
                {
                    errors.Add($"The {country} travel set overlaps {subject} rows '{previous.Key}' and '{series[index].Key}' for '{code}'.");
                }
            }

            var neededFrom = yearStart;
            var covered = false;
            var reported = false;
            foreach (var row in series)
            {
                if (covered)
                {
                    break;
                }

                if (row.From > neededFrom)
                {
                    errors.Add($"The {country} travel set states no {subject} row for '{code}' covering {neededFrom:yyyy-MM-dd}.");
                    reported = true;
                    break;
                }

                if (row.To is null || row.To.Value == DateOnly.MaxValue || row.To.Value >= yearEnd)
                {
                    covered = true;
                }
                else if (row.To.Value >= neededFrom)
                {
                    neededFrom = row.To.Value.AddDays(1);
                }
            }

            if (!covered && !reported)
            {
                errors.Add($"The {country} travel set states no {subject} row for '{code}' covering {neededFrom:yyyy-MM-dd}.");
            }
        }
    }
}
