using System;
using System.Threading;
using System.Threading.Tasks;
using __NAMESPACE__.Health.Domain.HealthChecks.Identifiers;

namespace __NAMESPACE__.Health.Domain.HealthChecks;

/// <summary>
/// Loads and stages check-ins through the product context. Loads restore the stored
/// aggregate for writing, staging prepares the pipeline commit, and reads beyond
/// the load project through the read context.
/// </summary>
internal interface IHealthCheckRepository
{
    /// <summary>Loads a check-in by its identifier, or throws when the check-in is unknown.</summary>
    /// <param name="id">The check-in identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The stored check-in.</returns>
    /// <exception cref="Exceptions.HealthCheckInUnknownDomainException">The check-in is unknown.</exception>
    Task<HealthCheck> GetByIdAsync(HealthCheckId id, CancellationToken cancellationToken);

    /// <summary>Loads a check-in by its identifier inside one tenant, or throws when the check-in is unknown there.</summary>
    /// <param name="tenantId">The identity of the tenant the check-in belongs to.</param>
    /// <param name="id">The check-in identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The stored check-in.</returns>
    /// <exception cref="Exceptions.HealthCheckInUnknownDomainException">The check-in is unknown inside the tenant.</exception>
    Task<HealthCheck> GetByIdAsync(Guid tenantId, HealthCheckId id, CancellationToken cancellationToken);

    /// <summary>Finds a check-in by its identifier, or null when no row carries it.</summary>
    /// <param name="id">The check-in identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The stored check-in, or null when no row carries the identity.</returns>
    Task<HealthCheck?> FindByIdAsync(HealthCheckId id, CancellationToken cancellationToken);

    /// <summary>Finds a check-in by its identifier inside one tenant, or null when no row carries it there.</summary>
    /// <param name="tenantId">The identity of the tenant the check-in belongs to.</param>
    /// <param name="id">The check-in identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The stored check-in, or null when no row carries the identity inside the tenant.</returns>
    Task<HealthCheck?> FindByIdAsync(Guid tenantId, HealthCheckId id, CancellationToken cancellationToken);

    /// <summary>Stages a check-in into the current commit.</summary>
    /// <param name="healthCheck">The check-in to stage.</param>
    void Store(HealthCheck healthCheck);

    /// <summary>Erases every check-in of one workspace from the hybrid store.</summary>
    /// <param name="workspaceId">The identity of the workspace to erase.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The number of check-ins removed.</returns>
    Task<int> EraseWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken);
}
