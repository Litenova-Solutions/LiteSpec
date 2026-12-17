using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the dependency license acceptance and admission completeness checks.</summary>
public sealed class DependencyCheckLicenseTests
{
    /// <summary>A direct package under a rejected license reports dependency-license-unknown.</summary>
    /// <proves>litespec/ext/delivery#accept-every-shipped-package-license-explicitly</proves>
    [Fact]
    public void LicenseNotAcceptedReports()
    {
        using var temp = ModelFixture.Prepare("small");
        DependencyCheckSupport.ConfigureSbom(temp.Path);
        DependencyCheckSupport.Write(temp.Path, ".litespec/proof/sbom/api.spdx.json", DependencyCheckSupport.SpdxDoc(("Marten", "9.50.1", "AGPL-3.0-only", "pkg:nuget/Marten@9.50.1")));

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var finding = check.Output.Split('\n').Single(candidate => candidate.Contains("[dependency-license-unknown]"));

        Assert.Equal(1, check.Status);
        Assert.Contains("[S]", finding);
        Assert.Contains("nuget:Marten", finding);
        Assert.Contains("9.50.1", finding);
        Assert.Contains("AGPL-3.0-only", finding);
        Assert.DoesNotContain("dependency-undeclared", check.Output);
        Assert.DoesNotContain("dependency-version-drift", check.Output);
    }

    /// <summary>An expression with every identifier accepted reports no license finding.</summary>
    /// <proves>litespec/ext/delivery#accept-every-shipped-package-license-explicitly</proves>
    [Fact]
    public void ExpressionWithAllLicensesAcceptedPasses()
    {
        using var temp = ModelFixture.Prepare("small");
        DependencyCheckSupport.ConfigureSbom(temp.Path);
        DependencyCheckSupport.Write(temp.Path, ".litespec/proof/sbom/api.spdx.json", DependencyCheckSupport.SpdxDoc(("Marten", "9.50.1", "MIT OR Apache-2.0", "pkg:nuget/Marten@9.50.1")));

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        DependencyCheckSupport.AssertNoDependencyFindings(check);
    }

    /// <summary>An expression with one identifier rejected reports dependency-license-unknown.</summary>
    /// <proves>litespec/ext/delivery#accept-every-shipped-package-license-explicitly</proves>
    [Fact]
    public void ExpressionWithOneLicenseRejectedReports()
    {
        using var temp = ModelFixture.Prepare("small");
        DependencyCheckSupport.ConfigureSbom(temp.Path);
        DependencyCheckSupport.Write(temp.Path, ".litespec/proof/sbom/api.spdx.json", DependencyCheckSupport.SpdxDoc(("Marten", "9.50.1", "MIT OR GPL-3.0-only", "pkg:nuget/Marten@9.50.1")));

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var finding = check.Output.Split('\n').Single(candidate => candidate.Contains("[dependency-license-unknown]"));

        Assert.Equal(1, check.Status);
        Assert.Contains("MIT OR GPL-3.0-only", finding);
    }

    /// <summary>A license the admitting decision names reports no license finding.</summary>
    /// <proves>litespec/ext/delivery#accept-every-shipped-package-license-explicitly</proves>
    [Fact]
    public void LicenseNamedOnAdmissionPasses()
    {
        using var temp = ModelFixture.Prepare("small");
        DependencyCheckSupport.ConfigureSbom(temp.Path);
        DependencyCheckSupport.Write(temp.Path, ".litespec/proof/sbom/api.spdx.json", DependencyCheckSupport.SpdxDoc(("UnknownLib", "2.0.0", "GPL-3.0-only", "pkg:nuget/UnknownLib@2.0.0")));
        DependencyCheckSupport.WriteDecision(temp.Path, DependencyCheckSupport.GplAdmits);
        DependencyCheckSupport.WriteFollower(temp.Path);

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        DependencyCheckSupport.AssertNoDependencyFindings(check);
    }

    /// <summary>An admits entry missing a fact reports admission-invalid.</summary>
    /// <proves>litespec/workspace/dependencies#approve-new-packages-explicitly</proves>
    [Fact]
    public void AdmissionMissingFactReports()
    {
        using var temp = ModelFixture.Prepare("small");
        DependencyCheckSupport.ConfigureSbom(temp.Path);
        DependencyCheckSupport.Write(temp.Path, ".litespec/proof/sbom/api.spdx.json", DependencyCheckSupport.SpdxDoc(("Marten", "9.50.1", "MIT", "pkg:nuget/Marten@9.50.1")));
        DependencyCheckSupport.WriteDecision(temp.Path, DependencyCheckSupport.IncompleteAdmits);
        DependencyCheckSupport.WriteFollower(temp.Path);

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var finding = check.Output.Split('\n').Single(candidate => candidate.Contains("[admission-invalid]"));

        Assert.Equal(1, check.Status);
        Assert.Contains("[G]", finding);
        Assert.Contains("decision/0099-admit-extra-package", finding);
        Assert.Contains("nuget:UnknownLib", finding);
        Assert.Contains("onFailure", finding);
        Assert.DoesNotContain("dependency-undeclared", check.Output);
        Assert.DoesNotContain("dependency-version-drift", check.Output);
        Assert.DoesNotContain("dependency-license-unknown", check.Output);
    }

    /// <summary>An admits entry naming every fact reports no admission-invalid.</summary>
    /// <proves>litespec/workspace/dependencies#approve-new-packages-explicitly</proves>
    [Fact]
    public void CompleteAdmissionPasses()
    {
        using var temp = ModelFixture.Prepare("small");
        DependencyCheckSupport.ConfigureSbom(temp.Path);
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec", "proof", "sbom"));
        DependencyCheckSupport.WriteDecision(temp.Path, DependencyCheckSupport.CompleteAdmits);
        DependencyCheckSupport.WriteFollower(temp.Path);

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        DependencyCheckSupport.AssertNoDependencyFindings(check);
    }

}
