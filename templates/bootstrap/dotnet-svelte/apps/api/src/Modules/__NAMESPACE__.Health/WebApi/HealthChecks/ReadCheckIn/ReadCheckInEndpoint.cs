using LiteBus.Queries.Abstractions;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.ReadCheckIn.Outputs;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.ReadCheckIn.Inputs;
using __NAMESPACE__.Health.WebApi.HealthChecks.ReadCheckIn.Responses;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.ReadCheckIn;
using __NAMESPACE__.Health.Domain.HealthChecks.Exceptions;
using __NAMESPACE__.Health.Domain.HealthChecks.Identifiers;
using __NAMESPACE__.Platform.Http;

namespace __NAMESPACE__.Health.WebApi.HealthChecks.ReadCheckIn;

/// <summary>
/// The read-check-in endpoint: reads one check-in by its identifier and answers
/// 200 with it. An unknown check-in throws its refusal, and the global
/// exception translator answers 404 with its refusal code.
/// </summary>
/// <implements>use-case/health.read-check-in</implements>
internal sealed class ReadCheckInEndpoint : IEndpoint
{
    /// <inheritdoc />
    public void Map(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        var group = endpoints.MapGroup("/api/health").WithTags("Health");
        group.MapGet("/check-ins/{checkInId}", GetAsync)
            .WithName("ReadCheckIn")
            .WithSummary("Read a check-in")
            .Produces<ReadCheckInResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    /// <summary>Reads the named check-in.</summary>
    /// <param name="checkInId">The check-in identifier.</param>
    /// <param name="queries">The query mediator.</param>
    /// <param name="cancellationToken">The request cancellation token.</param>
    /// <returns>200 with the stored check-in.</returns>
    /// <exception cref="HealthCheckUnknownDomainException">The check-in is unknown.</exception>
    private async Task<Ok<ReadCheckInResponse>> GetAsync(
        HealthCheckId checkInId,
        IQueryMediator queries,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(queries);
        var result = await queries.QueryAsync(new ReadCheckInQuery(checkInId), cancellationToken).ConfigureAwait(false);
        if (result is null)
        {
            throw new HealthCheckUnknownDomainException();
        }

        return TypedResults.Ok(new ReadCheckInResponse(result.CheckInId, result.RecordedAt, result.Note, result.State));
    }
}
