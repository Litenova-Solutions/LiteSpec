using LiteBus.Queries.Abstractions;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.ListCheckIns;

/// <summary>
/// Lists the stored check-ins, newest first, bounded to the latest hundred.
/// </summary>
internal sealed record ListCheckInsQuery : IQuery<ListCheckInsQueryResult>;
