using System;
using Claimwick.Travel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Claimwick.Platform.Rulebooks;

/// <summary>Registers the travel rulebook in a host: the registry with its sets and the rules reading them.</summary>
/// <follows>litespec/core/rulebooks#read-each-rulebook-through-its-model</follows>
public static class TravelRulebookRegistration
{
    /// <summary>Adds the travel sets the configure step registers, refusing invalid sets, and serves lookups with warning logs.</summary>
    public static IServiceCollection AddTravel(this IServiceCollection services, Func<TravelRegistry, TravelRegistry> configure, TimeProvider timeProvider)
    {
        if (services is null)
        {
            throw new ArgumentNullException(nameof(services));
        }

        if (configure is null)
        {
            throw new ArgumentNullException(nameof(configure));
        }

        if (timeProvider is null)
        {
            throw new ArgumentNullException(nameof(timeProvider));
        }

        var (registry, validation) = TravelComposition.Build(configure, timeProvider);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, validation.Errors));
        }

        services.AddSingleton(registry);
        services.AddSingleton<ITravelRules>(provider => new LoggingTravelRules(
            new TravelRules(registry),
            provider.GetRequiredService<ILogger<LoggingTravelRules>>()));
        return services;
    }

    /// <summary>Writes one warning for each travel row nearing its end date.</summary>
    public static IHost LogTravelRulebookWarnings(this IHost host)
    {
        if (host is null)
        {
            throw new ArgumentNullException(nameof(host));
        }

        using var scope = host.Services.CreateScope();
        var provider = scope.ServiceProvider;
        var registry = provider.GetRequiredService<TravelRegistry>();
        var timeProvider = provider.GetRequiredService<TimeProvider>();
        var logger = provider.GetRequiredService<ILogger<TravelRegistry>>();
        var validation = registry.Validate(timeProvider);
        foreach (var warning in validation.Warnings)
        {
            logger.LogWarning("{TravelWarning}", warning);
        }

        return host;
    }
}
