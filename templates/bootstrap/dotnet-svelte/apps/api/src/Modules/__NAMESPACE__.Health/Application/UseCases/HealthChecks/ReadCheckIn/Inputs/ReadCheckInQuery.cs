using LiteBus.Queries.Abstractions;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.ReadCheckIn.Outputs;
using __NAMESPACE__.Health.Domain.HealthChecks.Identifiers;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.ReadCheckIn.Inputs;

/// <summary>
/// Reads one check-in by its identifier.
/// </summary>
/// <param name="CheckInId">The check-in identifier.</param>
/// <implements>use-case/health.read-check-in#inputs</implements>
internal sealed record ReadCheckInQuery(HealthCheckId CheckInId) : IQuery<ReadCheckInQueryResult?>;
