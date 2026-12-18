using System.Globalization;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Readers.Suppressions;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the analyzer suppression check against the lowering and suppression places and the waivers that cover them.</summary>
public sealed class AnalyzerSuppressionCheckTests
{
    /// <summary>An analyzer rule lowered in .editorconfig with no covering waiver reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void EditorConfigLoweringReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, ".editorconfig", "[*.cs]\ndotnet_diagnostic.LS1001.severity = none\n");

        var finding = Assert.Single(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));

        Assert.Equal("analyzer-lowering-unrecorded", finding.Code);
        Assert.Equal("S", finding.Tier);
        Assert.Contains("LS1001", finding.Message);
        Assert.Contains("litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns", finding.Message);
        Assert.Contains("no live waiver covering", finding.Message);
        Assert.Equal(Path.Combine(temp.Path, ".editorconfig"), finding.Path);
        Assert.Equal(2, finding.Line);
    }

    /// <summary>An analyzer rule kept at error in .editorconfig reports no analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void EditorConfigErrorSeverityPasses()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, ".editorconfig", "[*.cs]\ndotnet_diagnostic.LS1001.severity = error\n");

        Assert.Empty(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));
    }

    /// <summary>An analyzer rule lowered in a nested .editorconfig reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void NestedEditorConfigLoweringReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, "src/.editorconfig", "[*.cs]\ndotnet_diagnostic.LS1002.severity = warning\n");

        var finding = Assert.Single(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));

        Assert.Contains("LS1002", finding.Message);
        Assert.Contains("litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums", finding.Message);
    }

    /// <summary>An analyzer rule lowered in .globalconfig reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void GlobalConfigLoweringReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, ".globalconfig", "is_global = true\ndotnet_diagnostic.LS2004.severity = silent\n");

        var finding = Assert.Single(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));

        Assert.Contains("LS2004", finding.Message);
        Assert.Contains("litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories", finding.Message);
        Assert.Equal(2, finding.Line);
    }

    /// <summary>An analyzer rule named in a Directory.Build.props NoWarn reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void DirectoryBuildPropsNoWarnReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, "Directory.Build.props", "<Project>\n    <PropertyGroup>\n        <NoWarn>$(NoWarn);LS5003</NoWarn>\n    </PropertyGroup>\n</Project>\n");

        var finding = Assert.Single(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));

        Assert.Contains("LS5003", finding.Message);
        Assert.Contains("NoWarn", finding.Message);
        Assert.Contains("litespec/core/system#point-code-and-tests-up-to-records", finding.Message);
        Assert.Equal(3, finding.Line);
    }

    /// <summary>An analyzer rule named in a project file NoWarn reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void ProjectFileNoWarnReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, "src/Library.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n    <PropertyGroup>\n        <NoWarn>LS3001</NoWarn>\n    </PropertyGroup>\n</Project>\n");

        var finding = Assert.Single(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));

        Assert.Contains("LS3001", finding.Message);
        Assert.Contains("Library.csproj", finding.Message);
    }

    /// <summary>An analyzer rule named by a pragma warning disable reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void PragmaWarningDisableReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, "src/Widget.cs", "#pragma warning disable LS1002\n\nnamespace Fixture;\n");

        var finding = Assert.Single(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));

        Assert.Contains("LS1002", finding.Message);
        Assert.Contains("#pragma warning disable", finding.Message);
        Assert.Equal(1, finding.Line);
    }

    /// <summary>Two analyzer rules named by separate pragma warning disables report one finding each.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void PragmaWarningDisableWithTwoRulesReportsBoth()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, "src/Widget.cs", "#pragma warning disable LS1001\n#pragma warning disable LS1002\n");

        var findings = Lowerings(TestModel.Model(TestModel.Config(temp.Path)));

        Assert.Equal(2, findings.Count);
        Assert.Contains(findings, finding => finding.Message.Contains("LS1001", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Message.Contains("LS1002", StringComparison.Ordinal));
    }

    /// <summary>An analyzer rule named by a SuppressMessage reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void SuppressMessageReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, "src/Widget.cs", "using System.Diagnostics.CodeAnalysis;\n\nnamespace Fixture;\n\ninternal sealed class Widget\n{\n    [SuppressMessage(\"LiteSpec\", \"LS2012\")]\n    public string Describe() => \"Widget\";\n}\n");

        var finding = Assert.Single(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));

        Assert.Contains("LS2012", finding.Message);
        Assert.Contains("SuppressMessage", finding.Message);
        Assert.Contains("litespec/core/backend-application#enforce-target-authorization-in-the-pipeline", finding.Message);
        Assert.Equal(7, finding.Line);
    }

    /// <summary>Suppressions naming no LiteSpec analyzer rule report no analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void NonLiteSpecSuppressionsPass()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, ".editorconfig", "[*.cs]\ndotnet_diagnostic.CS1591.severity = none\n");
        Write(temp.Path, "Directory.Build.props", "<Project>\n    <PropertyGroup>\n        <NoWarn>CS1591</NoWarn>\n    </PropertyGroup>\n</Project>\n");
        Write(temp.Path, "src/Widget.cs", "#pragma warning disable CS1591\n\nusing System.Diagnostics.CodeAnalysis;\n\nnamespace Fixture;\n\ninternal sealed class Widget\n{\n    [SuppressMessage(\"Design\", \"CA1000\")]\n    public string Describe() => \"Widget\";\n}\n");

        Assert.Empty(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));
    }

    /// <summary>An analyzer rule lowered under a skipped build output folder reports no analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void SuppressionUnderBinPasses()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, "bin/.editorconfig", "[*.cs]\ndotnet_diagnostic.LS1001.severity = none\n");
        Write(temp.Path, "obj/Widget.cs", "#pragma warning disable LS1001\n");

        Assert.Empty(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));
    }

    /// <summary>A live waiver naming the exact lowered rule on the exact file reports no analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void LiveWaiverCoveringExactRuleAndPathPasses()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, ".editorconfig", "[*.cs]\ndotnet_diagnostic.LS1001.severity = none\n");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoweringWaiver(temp.Path, "LS1001", ".editorconfig"));

        Assert.Empty(Lowerings(model));
    }

    /// <summary>A live waiver naming this finding code on the exact file the lowering states reports no analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void LiveWaiverCoveringFindingCodePasses()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, ".editorconfig", "[*.cs]\ndotnet_diagnostic.LS1001.severity = none\n");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("waiver", "waiver/lower-analyzer-rule", Path.Combine(temp.Path, "lower-analyzer-rule.yaml"), $$"""{"kind": "gap", "waives": ["analyzer-lowering-unrecorded"], "paths": [".editorconfig"], "reason": "The lowering waits for its waiver record.", "closedBy": ["waiver/lower-analyzer-rule"], "exitWhen": "The gap closes.", "expiresOn": "{{LiveExpiry()}}"}"""));

        Assert.Empty(Lowerings(model));
    }

    /// <summary>An expired waiver naming the exact lowered rule on the exact file does not cover the lowering, which reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void ExpiredWaiverCoveringExactRuleReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, ".editorconfig", "[*.cs]\ndotnet_diagnostic.LS1001.severity = none\n");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoweringWaiver(temp.Path, "LS1001", ".editorconfig", "2000-01-01"));

        var finding = Assert.Single(Lowerings(model));

        Assert.Contains("LS1001", finding.Message);
    }

    /// <summary>A live waiver naming another rule on the same file does not cover the lowering, which reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void WaiverCoveringAnotherRuleReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, ".editorconfig", "[*.cs]\ndotnet_diagnostic.LS1001.severity = none\n");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoweringWaiver(temp.Path, "LS1002", ".editorconfig"));

        var finding = Assert.Single(Lowerings(model));

        Assert.Contains("LS1001", finding.Message);
    }

    /// <summary>Every suppression in the analyzer-lowering-unrecorded fixture reports, one per rule and place, including the fixture's LS5001 suppression, which fails closed because the carried release ships no LS5001 rule.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void FixtureSuppressionsReportEachRule()
    {
        using var temp = TestCli.Temp("checks");
        CopyFixture(temp.Path);

        var findings = Lowerings(TestModel.Model(TestModel.Config(temp.Path)));

        Assert.Equal(6, findings.Count);

        foreach (var rule in new[] { "LS1001", "LS2004", "LS3001", "LS1002", "LS2012", "LS5001" })
        {
            Assert.Contains(findings, finding => finding.Message.Contains(rule, StringComparison.Ordinal));
        }
    }

    /// <summary>Every diagnostic the analyzers and the generator report resolves to the provision its rule page states, so no rule stays unnamed.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void EveryDescriptorResolvesInRuleProvisions()
    {
        var descriptors = DescriptorIds(
            Path.Combine(RepositoryRoot.Root, "apps", "analyzers", "src", "LiteSpec.Analyzers", "Rules", "Descriptors.cs"));
        descriptors.UnionWith(DescriptorIds(
            Path.Combine(RepositoryRoot.Root, "apps", "analyzers", "src", "LiteSpec.Analyzers", "Generation", "GeneratorDiagnostics.cs")));

        var provisions = AnalyzerRuleProvisions.Read();

        Assert.NotEmpty(descriptors);

        foreach (var rule in descriptors.OrderBy(id => id, StringComparer.Ordinal))
        {
            Assert.True(provisions.ContainsKey(rule), $"The carried release names no provision for '{rule}'.");
        }
    }

    /// <summary>A lowered LiteSpec rule the carried release ships no page for still reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void UnknownLiteSpecLoweringReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, ".editorconfig", "[*.cs]\ndotnet_diagnostic.LS9999.severity = none\n");

        var finding = Assert.Single(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));

        Assert.Contains("LS9999", finding.Message);
        Assert.Contains("no live waiver covering the provision it enforces", finding.Message);
    }

    /// <summary>A lowered LiteBus rule this finding code watches reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void RequiredLiteBusLoweringReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, ".editorconfig", "[*.cs]\ndotnet_diagnostic.LB1029.severity = warning\n");

        var finding = Assert.Single(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));

        Assert.Contains("LB1029", finding.Message);
        Assert.Contains("no live waiver covering", finding.Message);
    }

    /// <summary>A lowered LB1032 LiteBus rule reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void RequiredLiteBus1032LoweringReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, ".editorconfig", "[*.cs]\ndotnet_diagnostic.LB1032.severity = warning\n");

        var finding = Assert.Single(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));

        Assert.Contains("LB1032", finding.Message);
        Assert.Contains("no live waiver covering", finding.Message);
    }

    /// <summary>A live waiver naming the exact lowered LiteBus rule on the exact file passes a lowered LiteBus rule, which names no provision of its own.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void WaivedLiteBusLoweringPasses()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, ".editorconfig", "[*.cs]\ndotnet_diagnostic.LB1029.severity = warning\n");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("waiver", "waiver/lower-analyzer-rule", Path.Combine(temp.Path, "lower-analyzer-rule.yaml"), $$"""{"kind": "gap", "waives": ["LB1029"], "paths": [".editorconfig"], "reason": "The LiteBus lowering is recorded as a waiver.", "closedBy": ["waiver/lower-analyzer-rule"], "exitWhen": "The LiteBus lowering is removed.", "expiresOn": "{{LiveExpiry()}}"}"""));

        Assert.Empty(Lowerings(model));
    }

    /// <summary>A lowered LiteBus rule outside the required set reports no analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void LiteBusRuleOutsideRequiredSetPasses()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, ".editorconfig", "[*.cs]\ndotnet_diagnostic.LB1005.severity = none\n");

        Assert.Empty(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));
    }

    /// <summary>A model check over a project lowering LS1001 with no waiver reports analyzer-lowering-unrecorded as a blocking S finding.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void ModelCheckReportsUnrecordedLowering()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(temp.Path, ".editorconfig", "[*.cs]\ndotnet_diagnostic.LS1001.severity = none\n");

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var finding = check.Output.Split('\n').First(candidate => candidate.Contains("[analyzer-lowering-unrecorded]"));

        Assert.Equal(1, check.Status);
        Assert.Contains("[S]", finding);
        Assert.Contains("LS1001", finding);
        Assert.Contains("litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns", finding);
    }

    /// <summary>Every raised LS2043, LS2074, LS1028, and LS2078 budget in .editorconfig reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void EditorConfigBudgetRaisesReport()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, ".editorconfig", "[*.cs]\nlitespec.LS2043.max_dependencies = 10\nlitespec.LS2074.max_statements = 50\nlitespec.LS1028.max_members = 30\nlitespec.LS2078.max_methods = 20\n");

        var findings = Lowerings(TestModel.Model(TestModel.Config(temp.Path)));

        Assert.Equal(4, findings.Count);

        foreach (var rule in new[] { "LS2043", "LS2074", "LS1028", "LS2078" })
        {
            var finding = Assert.Single(findings, candidate => candidate.Message.Contains(rule, StringComparison.Ordinal));
            Assert.Contains("budget", finding.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>A live waiver naming the exact raised budget rule on the exact config file reports no analyzer-lowering-unrecorded for the raise.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void BudgetRaiseCoveredByExactWaiverPasses()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, ".editorconfig", "[*.cs]\nlitespec.LS2043.max_dependencies = 10\n");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoweringWaiver(temp.Path, "LS2043", ".editorconfig"));

        Assert.Empty(Lowerings(model));
    }

    /// <summary>A live waiver naming another rule on the same config file does not cover the budget raise, which reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void BudgetRaiseCoveredForAnotherRuleReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, ".editorconfig", "[*.cs]\nlitespec.LS2043.max_dependencies = 10\n");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoweringWaiver(temp.Path, "LS2074", ".editorconfig"));

        var finding = Assert.Single(Lowerings(model));

        Assert.Contains("LS2043", finding.Message);
        Assert.Contains("budget", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Every LiteSpecImplementation, LiteSpecProof, and LiteSpecLayer property set in a project file reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void MsBuildOverridesReport()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, "src/Library.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n    <PropertyGroup>\n        <LiteSpecImplementation>Implementation</LiteSpecImplementation>\n        <LiteSpecProof>Proof</LiteSpecProof>\n        <LiteSpecLayer>Domain</LiteSpecLayer>\n    </PropertyGroup>\n</Project>\n");

        var findings = Lowerings(TestModel.Model(TestModel.Config(temp.Path)));

        Assert.Equal(3, findings.Count);

        foreach (var property in new[] { "LiteSpecImplementation", "LiteSpecProof", "LiteSpecLayer" })
        {
            Assert.Contains(findings, finding => finding.Message.Contains(property, StringComparison.Ordinal));
        }
    }

    /// <summary>A live waiver naming the exact MSBuild property on the exact project file reports no analyzer-lowering-unrecorded for the override.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void MsBuildOverrideCoveredByExactWaiverPasses()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, "src/Library.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n    <PropertyGroup>\n        <LiteSpecImplementation>Implementation</LiteSpecImplementation>\n    </PropertyGroup>\n</Project>\n");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoweringWaiver(temp.Path, "LiteSpecImplementation", "src/Library.csproj"));

        Assert.Empty(Lowerings(model));
    }

    static List<Finding> Lowerings(ProjectModel model) =>
        Checker.Check(model).Findings.Where(finding => finding.Code == "analyzer-lowering-unrecorded").ToList();

    static HashSet<string> DescriptorIds(string source)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);

        foreach (Match match in Regex.Matches(File.ReadAllText(source), "\"(LS\\d{4})\""))
        {
            ids.Add(match.Groups[1].Value);
        }

        return ids;
    }

    static Record LoweringWaiver(string root, string item, string path, string? expiresOn = null) =>
        TestModel.Record(
            "waiver",
            "waiver/lower-analyzer-rule",
            Path.Combine(root, "lower-analyzer-rule.yaml"),
            $$"""{"kind": "gap", "waives": ["{{item}}"], "paths": ["{{path}}"], "reason": "The lowering is recorded as a waiver.", "closedBy": ["waiver/lower-analyzer-rule"], "exitWhen": "The lowering is removed.", "expiresOn": "{{expiresOn ?? LiveExpiry()}}"}""");

    static string LiveExpiry() => DateTime.UtcNow.Date.AddDays(14).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static void CopyFixture(string root)
    {
        var fixture = TestCli.Fixture("analyzer-lowering-unrecorded");

        foreach (var file in Directory.GetFiles(fixture, "*", SearchOption.AllDirectories))
        {
            var destination = Path.Combine(root, Path.GetRelativePath(fixture, file));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file, destination, overwrite: true);
        }
    }

    static void Write(string root, string relative, string text)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
}
