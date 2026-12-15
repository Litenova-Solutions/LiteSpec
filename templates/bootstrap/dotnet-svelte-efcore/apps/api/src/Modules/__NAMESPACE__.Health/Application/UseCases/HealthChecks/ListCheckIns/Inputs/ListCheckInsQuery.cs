using LiteBus.Queries.Abstractions;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.ListCheckIns.Outputs;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.ListCheckIns.Inputs;

/// <summary>
/// Lists the stored check-ins, newest first, bounded to the latest hundred.
/// </summary>
internal sealed record ListCheckInsQuery : IQuery<ListCheckInsQueryResult>;
