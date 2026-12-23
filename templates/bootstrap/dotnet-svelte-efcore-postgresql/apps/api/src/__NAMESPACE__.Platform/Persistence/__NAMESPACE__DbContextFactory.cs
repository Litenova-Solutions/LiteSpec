using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace __NAMESPACE__.Platform.Persistence;

/// <summary>
/// Creates the platform context at design time for EF Core tooling over the
/// local PostgreSQL instance. The next migration is added with this factory as
/// the startup project context source; module model configurations register
/// through dependency injection at runtime and through the host design-time
/// composition when a migration is scaffolded.
/// </summary>
/// <follows>litespec/packs/dotnet/persistence#store-each-aggregate-root-as-its-own-document</follows>
public sealed class __NAMESPACE__DbContextFactory : IDesignTimeDbContextFactory<__NAMESPACE__DbContext>
{
    /// <inheritdoc />
    public __NAMESPACE__DbContext CreateDbContext(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var options = new DbContextOptionsBuilder<__NAMESPACE__DbContext>()
            .UseNpgsql("Host=localhost;Port=5432;Database=__SCOPE__;Username=__SCOPE__;Password=__SCOPE__-dev")
            .Options;
        return new __NAMESPACE__DbContext(options);
    }
}
