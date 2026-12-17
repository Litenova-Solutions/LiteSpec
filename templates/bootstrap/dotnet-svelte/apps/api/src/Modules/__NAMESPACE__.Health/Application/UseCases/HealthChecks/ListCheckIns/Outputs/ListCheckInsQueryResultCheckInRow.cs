using __NAMESPACE__.Health.Domain.HealthChecks.Identifiers;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.ListCheckIns.Outputs;

/// <summary>
/// One listed check-in: its identifier, the moment it was recorded, its note and its state.
/// </summary>
/// <param name="CheckInId">The check-in identifier.</param>
/// <param name="RecordedAt">The moment it was recorded.</param>
/// <param name="Note">The note recorded with the check-in, if any.</param>
/// <param name="State">The state code the check-in is in.</param>
/// <implements>use-case/health.list-check-ins#outputs</implements>
internal sealed record ListCheckInsQueryResultCheckInRow(HealthCheckId CheckInId, DateTimeOffset RecordedAt, string? Note, string State);
