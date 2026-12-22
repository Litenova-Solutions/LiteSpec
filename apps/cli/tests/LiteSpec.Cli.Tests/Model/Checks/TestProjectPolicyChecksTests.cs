using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves TestProjectPolicyChecks enforces dependency boundaries, banned packages, and scale-split warnings.</summary>
public sealed class TestProjectPolicyChecksTests
{
    /// <summary>Reports test-package-unauthorized when a test project references LightBDD or Moq.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void ProhibitedPackagesReport()
    {
        using var temp = TestCli.Temp("test-policy");
        Write(temp.Path, ".litespec/project.yaml", "schemaVersion: 2\nproject:\n  name: Claimwick\nstacks:\n  - dotnet\npaths:\n  testRoots:\n    - apps/api/tests\n");
        Write(temp.Path, "apps/api/tests/Claimwick.AcceptanceTests/Claimwick.AcceptanceTests.csproj",
            """<Project Sdk="Microsoft.NET.Sdk"><ItemGroup><PackageReference Include="LightBDD.XUnit3" /><PackageReference Include="Moq" /></ItemGroup></Project>""");

        var findings = Run(temp.Path);

        Assert.Contains(findings, f => f.Code == "test-package-unauthorized" && f.Message.Contains("LightBDD.XUnit3", StringComparison.Ordinal));
        Assert.Contains(findings, f => f.Code == "test-package-unauthorized" && f.Message.Contains("Moq", StringComparison.Ordinal));
    }

    /// <summary>Reports test-project-dependency-drift for cross-plane project references and allows legal ones.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void DependencyBoundariesReportIllegalReferencesOnly()
    {
        using var temp = TestCli.Temp("test-policy");
        Write(temp.Path, ".litespec/project.yaml", "schemaVersion: 2\nproject:\n  name: Claimwick\nstacks:\n  - dotnet\npaths:\n  testRoots:\n    - apps/api/tests\n");
        Write(temp.Path, "apps/api/tests/Claimwick.Spending.UnitTests/Claimwick.Spending.UnitTests.csproj",
            """<Project Sdk="Microsoft.NET.Sdk"><ItemGroup><ProjectReference Include="..\..\src\Modules\Claimwick.Spending\Claimwick.Spending.csproj" /><ProjectReference Include="..\..\src\Hosts\Claimwick.WebApi\Claimwick.WebApi.csproj" /></ItemGroup></Project>""");
        Write(temp.Path, "apps/api/tests/Claimwick.Spending.AcceptanceTests/Claimwick.Spending.AcceptanceTests.csproj",
            """<Project Sdk="Microsoft.NET.Sdk"><ItemGroup><ProjectReference Include="..\Claimwick.AcceptanceTests.TestKit\Claimwick.AcceptanceTests.TestKit.csproj" /><ProjectReference Include="..\..\src\Modules\Claimwick.Spending.Contracts\Claimwick.Spending.Contracts.csproj" /><ProjectReference Include="..\..\src\Modules\Claimwick.Spending\Claimwick.Spending.csproj" /></ItemGroup></Project>""");
        Write(temp.Path, "apps/api/tests/Claimwick.AcceptanceTests.TestKit/Claimwick.AcceptanceTests.TestKit.csproj",
            """<Project Sdk="Microsoft.NET.Sdk"><ItemGroup><ProjectReference Include="..\..\src\Hosts\Claimwick.WebApi\Claimwick.WebApi.csproj" /></ItemGroup></Project>""");

        var findings = Run(temp.Path);

        Assert.Contains(findings, f => f.Code == "test-project-dependency-drift" && f.Message.Contains("Claimwick.WebApi", StringComparison.Ordinal));
        Assert.Contains(findings, f => f.Code == "test-project-dependency-drift" && f.Message.Contains("Claimwick.Spending.AcceptanceTests", StringComparison.Ordinal) && f.Message.Contains("Claimwick.Spending", StringComparison.Ordinal));
        Assert.DoesNotContain(findings, f => f.Code == "test-project-dependency-drift" && f.Message.Contains("TestKit", StringComparison.Ordinal) && f.Message.Contains("WebApi", StringComparison.Ordinal));
    }

    private static List<Finding> Run(string root)
    {
        var model = TestModel.Model(TestModel.Config(root));
        var findings = new List<Finding>();
        TestProjectPolicyChecks.Run(model, findings);
        return findings;
    }

    private static void Write(string root, string relative, string content)
    {
        var full = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content);
    }
}
