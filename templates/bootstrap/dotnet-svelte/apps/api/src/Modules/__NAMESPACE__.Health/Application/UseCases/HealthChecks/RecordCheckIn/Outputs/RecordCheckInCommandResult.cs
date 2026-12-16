using __NAMESPACE__.Health.Domain.HealthChecks.Identifiers;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn.Outputs;

/// <summary>
/// The recorded check-in: its identifier with the state the record call left it in.
/// </summary>
/// <param name="CheckInId">The recorded check-in.</param>
/// <param name="State">The state code the record call left the check-in in.</param>
/// <implements>use-case/health.record-check-in#outputs</implements>
internal sealed record RecordCheckInCommandResult(HealthCheckId CheckInId, string State);
