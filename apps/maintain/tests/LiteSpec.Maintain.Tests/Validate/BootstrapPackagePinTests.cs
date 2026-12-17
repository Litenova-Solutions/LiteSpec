using LiteSpec.Maintain.Validate;
using LiteSpec.Maintain.Validate.Repository;

namespace LiteSpec.Maintain.Tests.Validate;

/// <summary>Manifest pin satisfaction for bootstrap template packages.</summary>
public sealed class BootstrapPackagePinTests
{
    [Theory]
    [InlineData("8.2+", "8.2.0", true)]
    [InlineData("8.2+", "8.2.5", true)]
    [InlineData("8.2+", "8.3.0", true)]
    [InlineData("8.2+", "8.0.0", false)]
    [InlineData("8.2+", "8.1.0", false)]
    [InlineData("8.2+", "9.0.0", false)]
    public void ManifestSatisfiesPin(string pin, string version, bool expected)
    {
        Assert.Equal(expected, ManifestValidator.SatisfiesPin(pin, version));
    }

    [Theory]
    [InlineData("8.2+", "8.2.0", true)]
    [InlineData("8.2+", "8.0.0", false)]
    [InlineData("8.2+", "9.0.0", false)]
    public void BootstrapContractSatisfiesPin(string pin, string version, bool expected)
    {
        Assert.Equal(expected, BootstrapContractValidator.SatisfiesPin(pin, version));
    }
}