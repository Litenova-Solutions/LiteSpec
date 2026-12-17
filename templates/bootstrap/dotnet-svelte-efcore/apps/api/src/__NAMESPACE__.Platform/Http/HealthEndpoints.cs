using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using __NAMESPACE__.Platform.Persistence;

namespace __NAMESPACE__.Platform.Http;

/// <summary>
/// The liveness and readiness endpoints. Liveness answers the process state;
/// readiness answers the database state and carries the bound stand-in adapters,
/// empty when the product binds none.
/// </summary>
/// <follows>litespec/packs/dotnet/architecture#keep-technical-capabilities-in-the-platform</follows>
public static class HealthEndpoints
{
    /// <summary>Maps liveness and readiness.</summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    public static void MapHealth(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGet("/health/live", () => Results.Ok(new { status = "live" }))
            .WithName("health-live")
            .WithSummary("Liveness")
            .ExcludeFromDescription()
            .AllowAnonymous();
        endpoints.MapGet("/health/ready", ReadyAsync)
            .WithName("health-ready")
            .WithSummary("Readiness")
            .ExcludeFromDescription()
            .AllowAnonymous();
    }

    /// <summary>Answers 200 when the database answers, else 503.</summary>
    /// <param name="context">The scoped platform context.</param>
    /// <param name="cancellationToken">The request cancellation token.</param>
    /// <returns>The readiness answer.</returns>
    private static async Task<IResult> ReadyAsync(
        __NAMESPACE__DbContext context,
        CancellationToken cancellationToken)
    {
        try
        {
            await context.Database.ExecuteSqlRawAsync("select 1", cancellationToken).ConfigureAwait(false);
            return Results.Json(new { status = "ready", stubAdapters = Array.Empty<string>() });
        }
        catch (Exception)
        {
            return Results.Json(
                new { status = "not-ready", stubAdapters = Array.Empty<string>() },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }
}
