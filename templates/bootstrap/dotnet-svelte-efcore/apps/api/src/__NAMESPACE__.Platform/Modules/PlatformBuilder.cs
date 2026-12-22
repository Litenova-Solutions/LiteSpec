using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace __NAMESPACE__.Platform.Modules;

/// <summary>
/// The platform services one host builds its modules on: the service collection,
/// the configuration, the host choices, and the product connection string.
/// </summary>
/// <follows>litespec/packs/dotnet/architecture#plug-modules-into-the-platform-through-contributions</follows>
public sealed class PlatformBuilder
{
    /// <summary>Creates the builder over the platform services of one host.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The host configuration.</param>
    /// <param name="hostOptions">The host choices.</param>
    /// <param name="connectionString">The product connection string.</param>
    public PlatformBuilder(
        IServiceCollection services,
        IConfiguration configuration,
        BackendHostOptions hostOptions,
        string connectionString)
    {
        Services = services ?? throw new ArgumentNullException(nameof(services));
        Configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        HostOptions = hostOptions ?? throw new ArgumentNullException(nameof(hostOptions));
        ConnectionString = connectionString ?? throw new ArgumentNullException(nameof(connectionString));
    }

    /// <summary>The service collection.</summary>
    public IServiceCollection Services { get; }

    /// <summary>The host configuration.</summary>
    public IConfiguration Configuration { get; }

    /// <summary>The host choices.</summary>
    public BackendHostOptions HostOptions { get; }

    /// <summary>The product connection string.</summary>
    public string ConnectionString { get; }
}
