using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves EscapeHatchChecks flags unbacked LS* suppressions and module Compile Remove entries.</summary>
public sealed class EscapeHatchChecksTests
{
    /// <summary>Reports escape-hatch-editorconfig when .editorconfig suppresses an LS rule without a departure.</summary>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact]
    public void EditorConfigSuppressionWithoutDepartureReports()
    {
        using var temp = TestCli.Temp("escape");
        Write(temp.Path, ".editorconfig", "[*.cs]\ndotnet_diagnostic.LS2080.severity = none\n");

        var findings = Run(temp.Path);

        var finding = Assert.Single(findings);
        Assert.Equal("escape-hatch-editorconfig", finding.Code);
        Assert.Contains("LS2080", finding.Message);
    }

    /// <summary>Reports escape-hatch-compile-remove and escape-hatch-pragma inside module roots without a departure.</summary>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact]
    public void ModuleCompileRemoveAndPragmaWithoutDepartureReport()
    {
        using var temp = TestCli.Temp("escape");
        Write(temp.Path, ".litespec/project.yaml", "schemaVersion: 2\nproject:\n  name: Claimwick\nstacks:\n  - dotnet\nstackConfig:\n  dotnet:\n    modules: src/Modules/*\n");
        Write(temp.Path, "src/Modules/Claimwick.Spending/Claimwick.Spending.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup><Compile Remove=\"Old.cs\" /></ItemGroup></Project>\n");
        Write(temp.Path, "src/Modules/Claimwick.Spending/Domain/Expense.cs", "#pragma warning disable LS2080\npublic sealed class Expense {}\n");

        var findings = Run(temp.Path);

        Assert.Contains(findings, f => f.Code == "escape-hatch-compile-remove");
        Assert.Contains(findings, f => f.Code == "escape-hatch-pragma" && f.Message.Contains("LS2080", StringComparison.Ordinal));
    }

    /// <summary>Accepts suppressions when a matching waiver record names the code.</summary>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact]
    public void MatchingDepartureSuppressesFindings()
    {
        using var temp = TestCli.Temp("escape");
        Write(temp.Path, ".litespec/project.yaml", "schemaVersion: 2\nproject:\n  name: Claimwick\nstacks:\n  - dotnet\nstackConfig:\n  dotnet:\n    modules: src/Modules/*\n");
        Write(temp.Path, ".editorconfig", "[*.cs]\ndotnet_diagnostic.LS2080.severity = none\n");
        Write(temp.Path, "src/Modules/Claimwick.Spending/Claimwick.Spending.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup><Compile Remove=\"Old.cs\" /></ItemGroup></Project>\n");
        Write(temp.Path, "src/Modules/Claimwick.Spending/Domain/Expense.cs", "#pragma warning disable LS2080\npublic sealed class Expense {}\n");

        var departure = TestModel.Record(
            "waiver",
            "waiver/legacy-ls2080",
            Path.Combine(temp.Path, ".litespec/governance/waivers/legacy-ls2080.yaml"),
            """{"summary":"Allows LS2080 and compile-remove while migrating legacy module."}""");

        var findings = Run(temp.Path, departure);

        Assert.Empty(findings);
    }

    private static List<Finding> Run(string root, params LiteSpec.Cli.Model.Records.Record[] records)
    {
        var model = TestModel.Model(TestModel.Config(root), records);
        var findings = new List<Finding>();
        EscapeHatchChecks.Run(model, findings);
        return findings;
    }

    private static void Write(string root, string relative, string content)
    {
        var full = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content);
    }
}
