using Microsoft.EntityFrameworkCore.Metadata.Builders;
using __NAMESPACE__.Health.Domain.HealthChecks;
using __NAMESPACE__.Kernel.Values;
using __NAMESPACE__.Platform.Persistence;

namespace __NAMESPACE__.Health.Infrastructure.Persistence.HealthChecks;

/// <summary>
/// The hand-written details of the check-in mapping the generated
/// configuration does not derive from the records: the optional
/// <see cref="Money" /> amount persists through the platform money converter.
/// The generated part carries the key, the typed identifier, the lifecycle
/// state, and the version token.
/// </summary>
/// <follows>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</follows>
/// <follows>litespec/core/backend-persistence#version-every-stored-aggregate</follows>
internal sealed partial class HealthCheckConfiguration
{
    /// <summary>Applies the amount converter.</summary>
    /// <param name="builder">The entity builder of the check-in aggregate.</param>
    internal static void ConfigureDetails(EntityTypeBuilder<HealthCheck> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Property(checkIn => checkIn.Amount)
            .HasConversion(new MoneyValueConverter());
    }
}
