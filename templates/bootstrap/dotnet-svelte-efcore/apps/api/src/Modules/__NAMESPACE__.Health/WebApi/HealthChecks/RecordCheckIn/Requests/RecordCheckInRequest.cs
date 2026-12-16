namespace __NAMESPACE__.Health.WebApi.HealthChecks.RecordCheckIn.Requests;

/// <summary>
/// The posted check-in: the note recorded with it, if any.
/// </summary>
/// <implements>use-case/health.record-check-in#request</implements>
/// <param name="Note">The note recorded with the check-in, if any.</param>
internal sealed record RecordCheckInRequest(string? Note);
