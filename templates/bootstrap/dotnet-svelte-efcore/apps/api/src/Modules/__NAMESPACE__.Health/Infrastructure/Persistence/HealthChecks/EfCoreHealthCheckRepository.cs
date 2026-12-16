using Microsoft.EntityFrameworkCore;
using __NAMESPACE__.Health.Domain.HealthChecks;
using __NAMESPACE__.Health.Domain.HealthChecks.Exceptions;
using __NAMESPACE__.Health.Domain.HealthChecks.Identifiers;
using __NAMESPACE__.Platform.Persistence;

namespace __NAMESPACE__.Health.Infrastructure.Persistence.HealthChecks;

/// <summary>
/// Loads and stages check-ins through the scoped EF Core context. Staging
/// only tracks the aggregate in the context; the platform commit post-handler
/// saves the context once per command.
/// </summary>
/// <implements>aggregate/health.health-check#repository</implements>
/// <follows>litespec/core/backend-persistence#stage-aggregate-writes-through-domain-repositories</follows>
internal sealed class EfCoreHealthCheckRepository : IHealthCheckRepository
{
    private readonly __NAMESPACE__DbContext _dbContext;

    /// <summary>Creates the repository over the scoped context.</summary>
    /// <param name="dbContext">The scoped context.</param>
    public EfCoreHealthCheckRepository(__NAMESPACE__DbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    /// <inheritdoc />
    public async Task<HealthCheck> GetByIdAsync(HealthCheckId id, CancellationToken cancellationToken)
    {
        var checkIn = await _dbContext.Set<HealthCheck>()
            .FindAsync([id], cancellationToken)
            .ConfigureAwait(false);
        return checkIn ?? throw new HealthCheckUnknownDomainException();
    }

    /// <inheritdoc />
    public void Store(HealthCheck checkIn)
    {
        ArgumentNullException.ThrowIfNull(checkIn);
        if (_dbContext.Entry(checkIn).State == EntityState.Detached)
        {
            _dbContext.Set<HealthCheck>().Add(checkIn);
        }
        else
        {
            _dbContext.Set<HealthCheck>().Update(checkIn);
        }
    }

    /// <inheritdoc />
    public void Remove(HealthCheck checkIn)
    {
        ArgumentNullException.ThrowIfNull(checkIn);
        _dbContext.Set<HealthCheck>().Remove(checkIn);
    }
}
