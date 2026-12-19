using __NAMESPACE__.Health.Domain.HealthChecks.Identifiers;

namespace __NAMESPACE__.Health.Domain.HealthChecks;

/// <summary>
/// Loads and stages check-ins. Load and stage only, no queries beyond the load
/// the record use case needs; reads project through the read session.
/// </summary>
/// <implements>aggregate/health.health-check#repository</implements>
internal interface IHealthCheckRepository
{
    /// <summary>Loads a check-in by its identifier, or throws when the check-in is unknown.</summary>
    /// <param name="id">The check-in identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The stored check-in.</returns>
    /// <exception cref="Exceptions.HealthCheckUnknownDomainException">The check-in is unknown.</exception>
    Task<HealthCheck> GetByIdAsync(HealthCheckId id, CancellationToken cancellationToken);

    /// <summary>Stages a check-in into the current commit.</summary>
    /// <param name="checkIn">The check-in.</param>
    void Store(HealthCheck checkIn);

    /// <summary>Stages a check-in removal into the current commit.</summary>
    /// <param name="checkIn">The check-in.</param>
    void Remove(HealthCheck checkIn);
}
