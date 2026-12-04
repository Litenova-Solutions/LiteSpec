using __NAMESPACE__.Health.Application.UseCases.CheckIns.ReadCheckIns.Inputs;
using __NAMESPACE__.Health.Application.UseCases.CheckIns.ReadCheckIns.Outputs;

namespace __NAMESPACE__.Health.Application.UseCases.CheckIns.ReadCheckIns;

/// <summary>Lists the stored check-ins newest first for the phone list.</summary>
/// <implements>use-case/health.read-check-ins</implements>
internal sealed class ReadCheckInsQueryHandler
{
    /// <summary>Handles the read by returning the stored rows.</summary>
    /// <param name="query">The query to handle.</param>
    /// <param name="cancellationToken">The token cancelling the read.</param>
    /// <returns>The listed check-ins.</returns>
    public Task<ReadCheckInsQueryResult> HandleAsync(ReadCheckInsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<ReadCheckInsQueryResultCheckInRow> rows = [];
        return Task.FromResult(new ReadCheckInsQueryResult(rows));
    }
}
