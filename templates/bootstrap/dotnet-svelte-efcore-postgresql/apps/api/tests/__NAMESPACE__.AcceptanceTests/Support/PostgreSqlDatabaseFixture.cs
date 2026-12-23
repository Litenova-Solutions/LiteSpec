using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using __NAMESPACE__.Platform.Persistence;

namespace __NAMESPACE__.AcceptanceTests.Support;

/// <summary>Starts one PostgreSQL 18 container for an acceptance host and applies the EF Core migrations to it, so browser and HTTP scenarios run against the migrated product schema.</summary>
public sealed class PostgreSqlDatabaseFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18")
        .WithDatabase("__SCOPE__")
        .WithUsername("__SCOPE__")
        .WithPassword("__SCOPE__-dev")
        .Build();

    /// <summary>The connection string of the container database.</summary>
    public string ConnectionString => _container.GetConnectionString();

    /// <inheritdoc />
    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();
        var options = new DbContextOptionsBuilder<__NAMESPACE__DbContext>()
            .UseNpgsql(ConnectionString)
            .Options;
        await using var context = new __NAMESPACE__DbContext(options);
        await context.Database.MigrateAsync();
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
