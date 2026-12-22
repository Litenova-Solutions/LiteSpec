using __NAMESPACE__.Health.Domain.HealthChecks;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.ReadCheckIn;

/// <summary>The read-only context Read Check-in loads before its handler runs.</summary>
/// <implements>use-case/health.read-check-in#context</implements>
internal sealed class ReadCheckInContext
{
    /// <summary>Creates a new <see cref="ReadCheckInContext"/>.</summary>
    /// <param name="healthCheck">The health-check the ReadCheckInQuery identifies.</param>
    public ReadCheckInContext(HealthCheck healthCheck)
    {
        HealthCheck = healthCheck;
    }

    /// <summary>The health-check the ReadCheckInQuery identifies.</summary>
    public HealthCheck HealthCheck { get; init; }
}
