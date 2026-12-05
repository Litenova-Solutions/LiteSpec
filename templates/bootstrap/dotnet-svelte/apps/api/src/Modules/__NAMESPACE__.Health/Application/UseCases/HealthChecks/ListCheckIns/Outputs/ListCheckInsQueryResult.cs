namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.ListCheckIns.Outputs;

/// <summary>
/// The listed check-ins, newest first.
/// </summary>
/// <param name="CheckIns">The check-in rows.</param>
internal sealed record ListCheckInsQueryResult(IReadOnlyList<ListCheckInsQueryResultCheckInRow> CheckIns);
