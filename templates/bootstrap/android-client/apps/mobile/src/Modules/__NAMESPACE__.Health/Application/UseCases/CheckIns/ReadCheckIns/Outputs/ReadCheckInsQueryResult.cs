namespace __NAMESPACE__.Health.Application.UseCases.CheckIns.ReadCheckIns.Outputs;

/// <summary>The listed check-ins, newest first.</summary>
/// <param name="CheckIns">The check-in rows.</param>
public sealed record ReadCheckInsQueryResult(IReadOnlyList<ReadCheckInsQueryResultCheckInRow> CheckIns);
