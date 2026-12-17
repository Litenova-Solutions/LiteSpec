using LiteBus.Queries.Abstractions;
using Microsoft.EntityFrameworkCore;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.ReadCheckIn.Inputs;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.ReadCheckIn.Outputs;
using __NAMESPACE__.Health.Domain.HealthChecks;
using __NAMESPACE__.Health.Domain.HealthChecks.Exceptions;
using __NAMESPACE__.Platform.Persistence;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.ReadCheckIn;

/// <summary>
/// Reads one check-in through the read context, projecting its stored form.
/// Takes no repository and stages nothing.
/// </summary>
/// <implements>use-case/health.read-check-in</implements>
internal sealed class ReadCheckInQueryHandler : IQueryHandler<ReadCheckInQuery, ReadCheckInQueryResult>
{
    private readonly IReadDbContext _readContext;

    /// <summary>Creates the handler over the read context.</summary>
    /// <param name="readContext">The read context.</param>
    public ReadCheckInQueryHandler(IReadDbContext readContext)
    {
        _readContext = readContext ?? throw new ArgumentNullException(nameof(readContext));
    }

    /// <inheritdoc />
    public async Task<ReadCheckInQueryResult> HandleAsync(ReadCheckInQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var checkIn = await _readContext
            .Set<HealthCheck>()
            .FirstOrDefaultAsync(candidate => candidate.Id == query.CheckInId, cancellationToken)
            .ConfigureAwait(false);
        if (checkIn is null)
        {
            throw new HealthCheckUnknownDomainException();
        }

        return new ReadCheckInQueryResult(checkIn.Id, checkIn.RecordedAt, checkIn.Note, checkIn.State.Code);
    }
}
