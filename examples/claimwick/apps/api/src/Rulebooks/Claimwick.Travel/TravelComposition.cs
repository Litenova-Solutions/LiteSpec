using System;

namespace Claimwick.Travel;

/// <summary>Builds the travel registry the host registers, without registering services or writing logs.</summary>
public static class TravelComposition
{
    /// <summary>Builds the registry the configure step registers and validates it at the given moment.</summary>
    public static (TravelRegistry Registry, TravelValidationResult Validation) Build(Func<TravelRegistry, TravelRegistry> configure, TimeProvider timeProvider)
    {
        if (configure is null)
        {
            throw new ArgumentNullException(nameof(configure));
        }

        if (timeProvider is null)
        {
            throw new ArgumentNullException(nameof(timeProvider));
        }

        var registry = new TravelRegistry();
        configure(registry);
        var validation = registry.Validate(timeProvider);
        return (registry, validation);
    }
}
