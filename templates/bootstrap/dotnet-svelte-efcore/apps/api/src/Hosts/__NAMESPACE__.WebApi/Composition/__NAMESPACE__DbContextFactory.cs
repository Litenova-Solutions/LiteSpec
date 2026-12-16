using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using __NAMESPACE__.Health.Infrastructure.Persistence.HealthChecks;
using __NAMESPACE__.Platform.Persistence;

namespace __NAMESPACE__.WebApi.Composition;

/// <summary>
/// Creates the platform context at design time for EF Core tooling, applying
/// the Health module configuration the tooling cannot resolve from the
/// platform assembly alone. The next migration is added with this factory as
/// the startup project context source.
/// </summary>
/// <follows>litespec/packs/dotnet/persistence#store-each-aggregate-root-as-its-own-document</follows>
public sealed class __NAMESPACE__DbContextFactory : IDesignTimeDbContextFactory<__NAMESPACE__DbContext>
{
    /// <inheritdoc />
    public __NAMESPACE__DbContext CreateDbContext(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var options = new DbContextOptionsBuilder<__NAMESPACE__DbContext>()
            .UseSqlite("Data Source=__SCOPE__.db")
            .Options;
        return new __NAMESPACE__DbContext(
            options,
            [
                builder => builder.ApplyConfiguration(new HealthCheckConfiguration()),
            ]);
    }
}
