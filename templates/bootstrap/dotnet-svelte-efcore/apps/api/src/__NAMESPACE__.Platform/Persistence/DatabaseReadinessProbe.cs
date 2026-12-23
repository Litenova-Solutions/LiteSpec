using Microsoft.EntityFrameworkCore;

namespace __NAMESPACE__.Platform.Persistence;

/// <summary>Checks database reachability for the host readiness endpoint from the sanctioned Platform persistence layer.</summary>
/// <follows>litespec/packs/dotnet/architecture#keep-technical-capabilities-in-the-platform</follows>
public static class DatabaseReadinessProbe
{
    /// <summary>Executes a lightweight connectivity probe against the scoped platform database context.</summary>
    /// <param name="context">The scoped platform database context.</param>
    /// <param name="cancellationToken">The request cancellation token.</param>
    /// <returns>True when the database answers; otherwise false.</returns>
    public static async Task<bool> IsReadyAsync(
        __NAMESPACE__DbContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        try
        {
            await context.Database.ExecuteSqlRawAsync("select 1", cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
