using LiteBus.Queries.Abstractions;
using Microsoft.EntityFrameworkCore;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.ListCheckIns.Inputs;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.ListCheckIns.Outputs;
using __NAMESPACE__.Health.Domain.HealthChecks;
using __NAMESPACE__.Platform.Persistence;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.ListCheckIns;

/// <summary>
/// Lists the stored check-ins through the read context, newest first, bounded
/// to the latest hundred. Takes no repository and stages nothing. The order
/// applies after projection, by UTC ticks: SQLite cannot order a query by a
/// DateTimeOffset column, so the rows order in memory instead.
/// </summary>
/// <implements>use-case/health.list-check-ins</implements>
internal sealed class ListCheckInsQueryHandler : IQueryHandler<ListCheckInsQuery, ListCheckInsQueryResult>
{
    /// <summary>The most check-ins one list carries.</summary>
    private const int MaxCheckIns = 100;

    private readonly IReadDbContext _readContext;

    /// <summary>Creates the handler over the read context.</summary>
    /// <param name="readContext">The read context.</param>
    public ListCheckInsQueryHandler(IReadDbContext readContext)
    {
        _readContext = readContext ?? throw new ArgumentNullException(nameof(readContext));
    }

    /// <inheritdoc />
    public async Task<ListCheckInsQueryResult> HandleAsync(ListCheckInsQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var stored = await _readContext
            .Set<HealthCheck>()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var rows = stored
            .Select(checkIn => new ListCheckInsQueryResultCheckInRow(checkIn.Id, checkIn.RecordedAt, checkIn.Note, checkIn.State.Code))
            .OrderByDescending(row => row.RecordedAt.UtcTicks)
            .Take(MaxCheckIns)
            .ToList();
        return new ListCheckInsQueryResult(rows);
    }
}
