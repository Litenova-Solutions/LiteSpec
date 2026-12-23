using AwesomeAssertions;
using AwesomeAssertions.Execution;
using __NAMESPACE__.Health;
using __NAMESPACE__.Platform.Modules;
using System;
using System.Linq;
using Xunit;

namespace __NAMESPACE__.ArchitectureTests;

/// <summary>
/// Architecture rules of the Health module assembly: the module root carries
/// the platform module contract, and no type name carries a name the
/// production banned-name rule refuses.
/// </summary>
public sealed class HealthModuleParityTests
{
    /// <summary>The Health module root implements the platform module contract.</summary>
    /// <proves>litespec/packs/dotnet/architecture#plug-modules-into-the-platform-through-contributions</proves>
    [Fact]
    public void Health_module_implements_the_module_contract()
    {
        using var scope = new AssertionScope();
        // Arrange
        var moduleType = typeof(HealthModule);

        // Act
        var implementsModule = typeof(IModule).IsAssignableFrom(moduleType);

        // Assert
        implementsModule.Should().BeTrue();
    }

    /// <summary>No Health type carries a banned vague name or a factory suffix.</summary>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact]
    public void Health_types_carry_no_banned_names()
    {
        using var scope = new AssertionScope();
        // Arrange
        var banned = new[] { "Helper", "Helpers", "Manager", "Util", "Utils", "Utility", "Common", "Shared", "Misc", "Coordinator", "Engine", "Facade", "Wrapper" };

        // Act
        var offenders = typeof(HealthModule).Assembly.GetTypes()
            .Where(type => type.Name.Length > 0 && type.Name[0] != '<')
            .Where(type => banned.Any(name => type.Name.Contains(name, StringComparison.OrdinalIgnoreCase))
                || type.Name.EndsWith("Factory", StringComparison.Ordinal))
            .Select(type => type.FullName)
            .ToList();

        // Assert
        offenders.Should().BeEmpty();
    }
}
