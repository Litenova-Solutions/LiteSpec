using LiteBus.Queries.Abstractions;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.ListCheckIns.Outputs;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.ListCheckIns.Inputs;

/// <summary>
/// Lists the stored check-ins, newest first, bounded to the latest hundred.
/// </summary>
/// <implements>use-case/health.list-check-ins#inputs</implements>
internal sealed record ListCheckInsQuery : IQuery<ListCheckInsQueryResult>;
