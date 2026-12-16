using __NAMESPACE__.Health.Domain.HealthChecks.Identifiers;

namespace __NAMESPACE__.Health.WebApi.HealthChecks.RecordCheckIn.Responses;

/// <summary>
/// The recorded check-in: its identifier with its state.
/// </summary>
/// <param name="CheckInId">The recorded check-in.</param>
/// <param name="State">The state code the record call left the check-in in.</param>
/// <implements>use-case/health.record-check-in#response</implements>
internal sealed record RecordCheckInResponse(HealthCheckId CheckInId, string State);
