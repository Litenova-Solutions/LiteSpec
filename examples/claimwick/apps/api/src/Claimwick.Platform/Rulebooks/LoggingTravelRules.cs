using System;
using Claimwick.Travel;
using Claimwick.Travel.Mileage;
using Claimwick.Travel.PerDiem;
using Microsoft.Extensions.Logging;

namespace Claimwick.Platform.Rulebooks;

/// <summary>One travel lookup that logs each missing rule as a warning before refusing with its reason.</summary>
/// <follows>litespec/core/rulebooks#read-each-rulebook-through-its-model</follows>
internal sealed class LoggingTravelRules : ITravelRules
{
    private readonly ITravelRules inner;
    private readonly ILogger<LoggingTravelRules> logger;

    /// <summary>Creates the decorator over the model rules with its warning log.</summary>
    public LoggingTravelRules(ITravelRules inner, ILogger<LoggingTravelRules> logger)
    {
        this.inner = inner ?? throw new ArgumentNullException(nameof(inner));
        this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>Reads the per-diem rate in force for one role on one date, logging a warning when no row is stated.</summary>
    public PerDiemResult PerDiemFor(string country, PerDiemRole role, DateOnly date)
    {
        try
        {
            return inner.PerDiemFor(country, role, date);
        }
        catch (TravelRuleMissingException exception)
        {
            logger.LogWarning(exception, "No per-diem rate is stated for role '{Role}' in country '{Country}' on {Date}.", role?.Code, country, date.ToString("yyyy-MM-dd"));
            throw;
        }
    }

    /// <summary>Reads the mileage rate in force for one vehicle kind on one date, logging a warning when no row is stated.</summary>
    public MileageResult MileageFor(string country, VehicleKind vehicle, DateOnly date)
    {
        try
        {
            return inner.MileageFor(country, vehicle, date);
        }
        catch (TravelRuleMissingException exception)
        {
            logger.LogWarning(exception, "No mileage rate is stated for vehicle '{Vehicle}' in country '{Country}' on {Date}.", vehicle?.Code, country, date.ToString("yyyy-MM-dd"));
            throw;
        }
    }

    /// <summary>Reads the version of one country set, which operational records keep with the values they read.</summary>
    public string SetVersion(string country) => inner.SetVersion(country);
}
