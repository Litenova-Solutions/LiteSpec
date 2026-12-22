using LiteSpec.Maintain.Tests.Support;
using LiteSpec.Maintain.Validate;
using LiteSpec.Maintain.Validate.Repository;

namespace LiteSpec.Maintain.Tests.Validate;

/// <summary>Bootstrap package version cases: template pins against the manifest pins.</summary>
public sealed partial class StandardsValidatorTests
{
    /// <summary>A resolved version satisfies a manifest pin only inside the pin.</summary>
    /// <param name="pin">The manifest pin.</param>
    /// <param name="version">The resolved package version.</param>
    /// <param name="expected">Whether the version satisfies the pin.</param>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Theory]
    [InlineData("8.2+", "8.2.0", true)]
    [InlineData("8.2+", "8.3.5", true)]
    [InlineData("8.2+", "8.0.0", false)]
    [InlineData("8.2+", "8.1.9", false)]
    [InlineData("8.2+", "9.0.0", false)]
    [InlineData("8.2+", "8.2.0-beta", false)]
    [InlineData("8.x", "8.0.0", true)]
    [InlineData("8.x", "9.0.0", false)]
    [InlineData("8.2.x", "8.2.0", true)]
    [InlineData("8.2.x", "8.3.0", false)]
    [InlineData("7.0.0", "7.0.0", true)]
    [InlineData("7.0.0", "7.0.1", false)]
    public void ResolvedVersionSatisfiesManifestPin(string pin, string version, bool expected) =>
        Assert.Equal(expected, ManifestValidator.SatisfiesPin(pin, version));

    /// <summary>Writes a complete bootstrap surface, a manifest with one floor pin, and one template package version.</summary>
    /// <param name="root">The fixture root.</param>
    /// <param name="version">The template package version.</param>
    private static void WriteBootstrapPackageSurface(string root, string version)
    {
        WriteBootstrapSurface(root, complete: true);
        StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"packages\":{\"nuget\":{\"LiteBus.Commands\":\"8.2+\"}}}");
        StandardsFixture.Write(
            root,
            "templates/bootstrap/dotnet-svelte/apps/api/Directory.Packages.props",
            "<Project>\n  <ItemGroup>\n    <PackageVersion Include=\"LiteBus.Commands\" Version=\"" + version + "\" />\n  </ItemGroup>\n</Project>\n");
    }

    /// <summary>Bootstrap template package version inside the manifest pin.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "bootstrap package version inside the manifest pin")]
    public void BootstrapPackageVersionInsideManifestPin()
    {
        var codes = LayerCodes(root => WriteBootstrapPackageSurface(root, "8.2.0"));
        Assert.DoesNotContain(MaintainerDiagnostics.Codes.BootstrapContractDrift, codes);
    }

    /// <summary>Bootstrap template package version behind the manifest pin floor.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "bootstrap package version behind the manifest pin")]
    public void BootstrapPackageVersionBehindManifestPin()
    {
        var codes = LayerCodes(root => WriteBootstrapPackageSurface(root, "8.0.0"));
        Assert.Contains(MaintainerDiagnostics.Codes.BootstrapContractDrift, codes);
    }

    /// <summary>Bootstrap template package version past the manifest pin major.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "bootstrap package version past the manifest pin major")]
    public void BootstrapPackageVersionPastManifestPinMajor()
    {
        var codes = LayerCodes(root => WriteBootstrapPackageSurface(root, "9.0.0"));
        Assert.Contains(MaintainerDiagnostics.Codes.BootstrapContractDrift, codes);
    }
}
