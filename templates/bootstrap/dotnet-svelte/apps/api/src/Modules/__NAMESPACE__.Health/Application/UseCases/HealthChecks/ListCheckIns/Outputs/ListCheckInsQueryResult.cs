namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.ListCheckIns.Outputs;

/// <summary>
/// The listed check-ins, newest first.
/// </summary>
/// <param name="CheckIns">The check-in rows.</param>
/// <implements>use-case/health.list-check-ins#outputs</implements>
internal sealed record ListCheckInsQueryResult(IReadOnlyList<ListCheckInsQueryResultCheckInRow> CheckIns);
