namespace __NAMESPACE__.Health.WebApi.HealthChecks.ListCheckIns.Responses;

/// <summary>
/// The listed check-ins, newest first.
/// </summary>
/// <param name="CheckIns">The check-in rows.</param>
internal sealed record ListCheckInsResponse(IReadOnlyList<ListCheckInsResponseCheckInRow> CheckIns);
