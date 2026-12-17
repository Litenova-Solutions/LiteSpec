using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the bill-of-materials reader checks: configured paths, formats, and package ecosystems.</summary>
public sealed class DependencyCheckSbomTests
{
    /// <summary>Without paths.sbom the bill checks stay silent over a violating bill.</summary>
    /// <proves>litespec/ext/delivery#match-every-shipped-package-to-its-pin</proves>
    [Fact]
    public void WithoutSbomPathBillChecksSilent()
    {
        using var temp = ModelFixture.Prepare("small");
        DependencyCheckSupport.Write(temp.Path, ".litespec/proof/sbom/api.spdx.json", DependencyCheckSupport.SpdxDoc(
            ("UnknownLib", "9.9.9", "GPL-3.0-only", "pkg:nuget/UnknownLib@9.9.9"),
            ("Marten", "1.0.0", "AGPL-3.0-only", "pkg:nuget/Marten@1.0.0")));

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        DependencyCheckSupport.AssertNoDependencyFindings(check);
    }

    /// <summary>A configured bill of materials path that does not exist reports reader-missing naming the path.</summary>
    /// <proves>litespec/ext/delivery#match-every-shipped-package-to-its-pin</proves>
    [Fact]
    public void ConfiguredSbomMissingReportsReaderMissing()
    {
        using var temp = ModelFixture.Prepare("small");
        DependencyCheckSupport.ConfigureSbomPath(temp.Path, ".litespec/proof/sbom/missing.json");

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var finding = check.Output.Split('\n').Single(candidate => candidate.Contains("[reader-missing]"));

        Assert.Equal(1, check.Status);
        Assert.Contains("[S]", finding);
        Assert.Contains("missing.json", finding);
        DependencyCheckSupport.AssertNoDependencyFindings(check);
    }

    /// <summary>A configured bill of materials that is not JSON reports reader-missing naming the file.</summary>
    /// <proves>litespec/ext/delivery#match-every-shipped-package-to-its-pin</proves>
    [Fact]
    public void ConfiguredSbomUnparsableReportsReaderMissing()
    {
        using var temp = ModelFixture.Prepare("small");
        DependencyCheckSupport.ConfigureSbom(temp.Path);
        DependencyCheckSupport.Write(temp.Path, ".litespec/proof/sbom/broken.json", "not json");

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var finding = check.Output.Split('\n').Single(candidate => candidate.Contains("[reader-missing]"));

        Assert.Equal(1, check.Status);
        Assert.Contains("broken.json", finding);
        DependencyCheckSupport.AssertNoDependencyFindings(check);
    }

    /// <summary>A configured bill of materials that is neither SPDX nor CycloneDX reports reader-missing naming the file.</summary>
    /// <proves>litespec/ext/delivery#match-every-shipped-package-to-its-pin</proves>
    [Fact]
    public void ConfiguredSbomNeitherFormatReportsReaderMissing()
    {
        using var temp = ModelFixture.Prepare("small");
        DependencyCheckSupport.ConfigureSbom(temp.Path);
        DependencyCheckSupport.Write(temp.Path, ".litespec/proof/sbom/other.json", """{"name": "not a bill of materials"}""");

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var finding = check.Output.Split('\n').Single(candidate => candidate.Contains("[reader-missing]"));

        Assert.Equal(1, check.Status);
        Assert.Contains("other.json", finding);
        Assert.Contains("neither", finding);
        DependencyCheckSupport.AssertNoDependencyFindings(check);
    }

    /// <summary>A configured bill of materials that yields no packages reports reader-missing naming the file.</summary>
    /// <proves>litespec/ext/delivery#match-every-shipped-package-to-its-pin</proves>
    [Fact]
    public void ConfiguredSbomWithNoPackagesReportsReaderMissing()
    {
        using var temp = ModelFixture.Prepare("small");
        DependencyCheckSupport.ConfigureSbom(temp.Path);
        DependencyCheckSupport.Write(temp.Path, ".litespec/proof/sbom/empty.spdx.json", DependencyCheckSupport.SpdxDoc());

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var finding = check.Output.Split('\n').Single(candidate => candidate.Contains("[reader-missing]"));

        Assert.Equal(1, check.Status);
        Assert.Contains("empty.spdx.json", finding);
        Assert.Contains("yields no packages", finding);
        DependencyCheckSupport.AssertNoDependencyFindings(check);
    }

    /// <summary>admission-invalid runs even when the project names no bill of materials.</summary>
    /// <proves>litespec/workspace/dependencies#approve-new-packages-explicitly</proves>
    [Fact]
    public void AdmissionIncompleteWithoutSbomReports()
    {
        using var temp = ModelFixture.Prepare("small");
        DependencyCheckSupport.WriteDecision(temp.Path, DependencyCheckSupport.IncompleteAdmits);
        DependencyCheckSupport.WriteFollower(temp.Path);

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var finding = check.Output.Split('\n').Single(candidate => candidate.Contains("[admission-invalid]"));

        Assert.Equal(1, check.Status);
        Assert.Contains("onFailure", finding);
    }

    /// <summary>A CycloneDX direct package with no pin and no admission reports dependency-undeclared.</summary>
    /// <proves>litespec/workspace/dependencies#approve-new-packages-explicitly</proves>
    [Fact]
    public void CycloneDxUnadmittedReports()
    {
        using var temp = ModelFixture.Prepare("small");
        DependencyCheckSupport.ConfigureSbom(temp.Path);
        DependencyCheckSupport.Write(temp.Path, ".litespec/proof/sbom/api.cdx.json", DependencyCheckSupport.CycloneDxDoc(("UnknownCdx", "1.0.0", "MIT", false, "pkg:nuget/UnknownCdx@1.0.0")));

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var finding = check.Output.Split('\n').Single(candidate => candidate.Contains("[dependency-undeclared]"));

        Assert.Equal(1, check.Status);
        Assert.Contains("nuget:UnknownCdx", finding);
        Assert.Contains("1.0.0", finding);
        Assert.Contains("MIT", finding);
    }

    /// <summary>A CycloneDX pinned package at its pin with an accepted license reports nothing.</summary>
    /// <proves>litespec/ext/delivery#match-every-shipped-package-to-its-pin</proves>
    [Fact]
    public void CycloneDxPinnedPasses()
    {
        using var temp = ModelFixture.Prepare("small");
        DependencyCheckSupport.ConfigureSbom(temp.Path);
        DependencyCheckSupport.Write(temp.Path, ".litespec/proof/sbom/api.cdx.json", DependencyCheckSupport.CycloneDxDoc(("Marten", "9.50.1", "MIT", false, "pkg:nuget/Marten@9.50.1")));

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        DependencyCheckSupport.AssertNoDependencyFindings(check);
    }

    /// <summary>A NuGet pin matches whatever case the bill spells the name in.</summary>
    /// <proves>litespec/ext/delivery#match-every-shipped-package-to-its-pin</proves>
    [Fact]
    public void NuGetPinMatchIgnoresCase()
    {
        using var temp = ModelFixture.Prepare("small");
        DependencyCheckSupport.ConfigureSbom(temp.Path);
        DependencyCheckSupport.Write(temp.Path, ".litespec/proof/sbom/api.spdx.json", DependencyCheckSupport.SpdxDoc(("marten", "9.50.1", "MIT", "pkg:nuget/marten@9.50.1")));

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        DependencyCheckSupport.AssertNoDependencyFindings(check);
    }

    /// <summary>An npm name in another case than its pin reports dependency-undeclared.</summary>
    /// <proves>litespec/workspace/dependencies#approve-new-packages-explicitly</proves>
    [Fact]
    public void NpmPinMatchRespectsCaseReports()
    {
        using var temp = ModelFixture.Prepare("small");
        DependencyCheckSupport.ConfigureSbom(temp.Path);
        DependencyCheckSupport.Write(temp.Path, ".litespec/proof/sbom/api.spdx.json", DependencyCheckSupport.SpdxDoc(("React", "19.3.0", "MIT", "pkg:npm/React@19.3.0")));

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var finding = check.Output.Split('\n').Single(candidate => candidate.Contains("[dependency-undeclared]"));

        Assert.Equal(1, check.Status);
        Assert.Contains("npm:React", finding);
    }

    /// <summary>A Svelte package at its pin with an accepted license reports nothing.</summary>
    /// <proves>litespec/ext/delivery#match-every-shipped-package-to-its-pin</proves>
    [Fact]
    public void NpmPinnedPackagePasses()
    {
        using var temp = ModelFixture.Prepare("small");
        DependencyCheckSupport.ConfigureSbom(temp.Path);
        DependencyCheckSupport.Write(temp.Path, ".litespec/proof/sbom/api.spdx.json", DependencyCheckSupport.SpdxDoc(("svelte", "5.0.0", "MIT", "pkg:npm/svelte@5.0.0")));

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        DependencyCheckSupport.AssertNoDependencyFindings(check);
    }

}
