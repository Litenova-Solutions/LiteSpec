using __NAMESPACE__.Health.Domain.HealthChecks;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.ReadCheckIn;

/// <summary>The read-only context Read Check-in loads before its handler runs.</summary>
internal sealed record ReadCheckInContext(HealthCheck HealthCheck);
