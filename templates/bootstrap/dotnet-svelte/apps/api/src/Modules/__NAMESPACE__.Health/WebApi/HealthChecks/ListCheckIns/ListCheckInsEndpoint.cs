using LiteBus.Queries.Abstractions;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.ListCheckIns.Outputs;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.ListCheckIns.Inputs;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.ListCheckIns;
using __NAMESPACE__.Health.WebApi.HealthChecks.ListCheckIns.Responses;
using __NAMESPACE__.Platform.Http;

namespace __NAMESPACE__.Health.WebApi.HealthChecks.ListCheckIns;

/// <summary>
/// The list-check-ins endpoint: lists the stored check-ins, newest first,
/// and answers 200 with them.
/// </summary>
/// <implements>use-case/health.list-check-ins</implements>
internal sealed class ListCheckInsEndpoint : IEndpoint
{
    /// <inheritdoc />
    public void Map(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        var group = endpoints.MapGroup("/api/health").WithTags("Health");
        group.MapGet("/check-ins", GetAsync)
            .WithName("ListCheckIns")
            .WithSummary("List check-ins")
            .Produces<ListCheckInsResponse>(StatusCodes.Status200OK);
    }

    /// <summary>Lists the stored check-ins.</summary>
    /// <param name="queries">The query mediator.</param>
    /// <param name="cancellationToken">The request cancellation token.</param>
    /// <returns>200 with the listed check-ins.</returns>
    private async Task<Ok<ListCheckInsResponse>> GetAsync(
        IQueryMediator queries,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(queries);
        var result = await queries.QueryAsync(new ListCheckInsQuery(), cancellationToken).ConfigureAwait(false);
        return TypedResults.Ok(new ListCheckInsResponse(
            result.CheckIns.Select(row => new ListCheckInsResponseCheckInRow(row.CheckInId, row.RecordedAt, row.Note, row.State)).ToList()));
    }
}
