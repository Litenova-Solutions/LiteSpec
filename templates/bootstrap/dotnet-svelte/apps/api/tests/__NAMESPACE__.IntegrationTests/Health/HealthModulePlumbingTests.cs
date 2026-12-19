using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Linq;
using __NAMESPACE__.Health;

namespace __NAMESPACE__.IntegrationTests.Health;

/// <summary>
/// Integration plumbing of the Health module: adding the module services to a
/// service collection registers its notification dispatcher, its sender port
/// adapter, and its generated catalog entries.
/// </summary>
public sealed class HealthModulePlumbingTests
{
    /// <summary>Adding the Health module services registers the notification dispatcher and the check-in sender port.</summary>
    [Fact]
    public void Module_services_register_the_dispatcher_and_sender_port()
    {
        using var scope = new AssertionScope();

        // Arrange
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();
        var module = new HealthModule();

        // Act
        module.AddServices(services, configuration);

        // Assert
        services.Select(service => service.ServiceType.FullName).Should().Contain("__NAMESPACE__.Health.Application.Notifications.CheckInRecordedMail.CheckInRecordedMailNotificationDispatcher");
        services.Select(service => service.ServiceType.FullName).Should().Contain("__NAMESPACE__.Health.Ports.CheckInSender.ICheckInSender");
    }
}
