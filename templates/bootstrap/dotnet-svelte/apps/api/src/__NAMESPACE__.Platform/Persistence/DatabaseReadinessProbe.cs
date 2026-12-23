using Npgsql;

namespace __NAMESPACE__.Platform.Persistence;

/// <summary>Checks database reachability for the host readiness endpoint from the sanctioned Platform persistence layer.</summary>
/// <follows>litespec/packs/dotnet/architecture#keep-technical-capabilities-in-the-platform</follows>
public static class DatabaseReadinessProbe
{
    /// <summary>Executes a lightweight connectivity probe against the shared data source.</summary>
    /// <param name="dataSource">The shared PostgreSQL data source.</param>
    /// <param name="cancellationToken">The request cancellation token.</param>
    /// <returns>True when the database answers; otherwise false.</returns>
    public static async Task<bool> IsReadyAsync(
        NpgsqlDataSource dataSource,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dataSource);

        try
        {
            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
            await using var command = new NpgsqlCommand("select 1", connection);
            await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
