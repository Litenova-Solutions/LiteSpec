using LiteBus.Commands;
using LiteBus.Extensions.AspNetCore;
using LiteBus.Messaging.Abstractions;
using LiteBus.Outbox.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn.Inputs;
using __NAMESPACE__.Health.Domain.HealthChecks;
using __NAMESPACE__.Health.Domain.HealthChecks.Events;
using __NAMESPACE__.Health.Infrastructure.Persistence.HealthChecks;
using __NAMESPACE__.Platform.Modules;

namespace __NAMESPACE__.Health;

/// <summary>
/// The Health module: one sample aggregate with one command and two queries,
/// its EF Core configuration, its endpoints, its refusal codes and its outbox
/// decisions. Endpoints are discovered from this assembly in deterministic
/// type-name order, so the module declares no per-endpoint registration.
/// </summary>
/// <follows>litespec/packs/dotnet/architecture#plug-modules-into-the-platform-through-contributions</follows>
public sealed class HealthModule : IModule
{
    /// <inheritdoc />
    public void AddServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<IHealthCheckRepository, EfCoreHealthCheckRepository>();
        services.AddSingleton<Action<ModelBuilder>>(
            _ => new HealthCheckConfiguration().Configure);
        services.AddSingleton<Action<ModelBuilder>>(
            _ => modelBuilder => HealthCheckConfiguration.ConfigureDetails(modelBuilder.Entity<HealthCheck>()));
    }

    /// <inheritdoc />
    public void ContributeCommands(CommandModuleBuilder commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        commands.Contracts.Register<RecordCheckInCommand>("health.record-check-in", 1);
    }

    /// <inheritdoc />
    public void ContributeRefusals(IRefusalWriter refusals)
    {
        ArgumentNullException.ThrowIfNull(refusals);
        refusals.Map(HealthRefusalCodes.CheckInUnknown, RefusalKind.NotFound, "The check-in is unknown.", retryable: false, owner: "health");
    }

    /// <inheritdoc />
    public void ContributeRefusalProblems(IRefusalProblemCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        catalog.Replace(HealthRefusalCodes.CheckInUnknown, StatusCodes.Status404NotFound, "The check-in is unknown.", "health");
    }

    /// <inheritdoc />
    public void ContributeOutbox(OutboxModuleBuilder outbox)
    {
        ArgumentNullException.ThrowIfNull(outbox);
        outbox.HarvestDomainEvents<HealthCheck>(
            check => check.StagedDomainEvents.Select(domainEvent => (object)domainEvent),
            check => check.DrainDomainEvents());
        outbox.IgnoreDomainEvent<HealthCheckCheckInRecordedDomainEvent>();
    }
}
