using LiteBus.Messaging.Abstractions;
using System;
using System.Threading;
using System.Threading.Tasks;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.ReadCheckIn.Inputs;
using __NAMESPACE__.Health.Domain.HealthChecks;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.ReadCheckIn;

/// <summary>Loads the read-only ReadCheckInContext of Read Check-in at PreStage.ContextLoad, after holds and parsing.</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal sealed class ReadCheckInContextLoader : IMessageContextLoader<ReadCheckInQuery, ReadCheckInContext>
{
    /// <summary>The HealthCheck store the loader reads the context aggregate from.</summary>
    private readonly IHealthCheckRepository _healthCheckRepository;

    /// <summary>Initializes a new instance of the <see cref="ReadCheckInContextLoader"/> class.</summary>
    /// <param name="healthCheckRepository">The HealthCheck store the loader reads the context aggregate from.</param>
    public ReadCheckInContextLoader(IHealthCheckRepository healthCheckRepository)
    {
        _healthCheckRepository = healthCheckRepository;
    }

    /// <inheritdoc />
    public async Task<ReadCheckInContext> LoadAsync(ReadCheckInQuery message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var healthCheck = await _healthCheckRepository.GetByIdAsync(message.CheckInId, cancellationToken).ConfigureAwait(false);

        return new ReadCheckInContext(healthCheck);
    }
}
