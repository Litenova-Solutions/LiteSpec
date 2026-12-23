using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using __NAMESPACE__.Health.Application.Notifications.CheckInRecordedMail;
using __NAMESPACE__.Health.Infrastructure.CheckInSender;

namespace __NAMESPACE__.Health;

/// <summary>
/// Hand-written adapter wiring of the Health module: the notification
/// dispatcher registration and the check-in sender client the generated
/// module root calls through its custom adapter hook.
/// </summary>
/// <follows>litespec/packs/dotnet/architecture#plug-modules-into-the-platform-through-contributions</follows>
public partial class HealthModule
{
    /// <summary>Registers the notification dispatcher, the check-in sender HttpClient, and its bound options.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The host configuration.</param>
    partial void ConfigureCustomAdapters(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddScoped<CheckInRecordedMailNotificationDispatcher>();
        services.AddCheckInSenderHttpClient(configuration);
        var checkInSenderOptions = new CheckInSenderAdapterOptions { BaseAddress = "" };
        configuration.GetSection(CheckInSenderAdapterOptions.SectionName).Bind(checkInSenderOptions);
        services.AddSingleton(checkInSenderOptions);
    }
}
