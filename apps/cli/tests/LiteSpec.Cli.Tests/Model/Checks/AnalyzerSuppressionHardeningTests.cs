using LiteSpec.Cli.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the analyzer suppression check closes build-suppression escape hatches: bare pragmas, NoWarn in targets and package files, and MSBuild overrides in shared build files.</summary>
public sealed class AnalyzerSuppressionHardeningTests
{
    /// <summary>A bare pragma warning disable with no rule IDs reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void BarePragmaWarningDisableReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, "src/Widget.cs", "#pragma warning disable\n\nnamespace Fixture;\n");

        var finding = Assert.Single(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));

        Assert.Equal("analyzer-lowering-unrecorded", finding.Code);
        Assert.Contains("LS*", finding.Message, StringComparison.Ordinal);
        Assert.Contains("#pragma warning disable", finding.Message, StringComparison.Ordinal);
        Assert.Equal(1, finding.Line);
    }

    /// <summary>A bare pragma warning disable whose only text after disable is a line comment reports analyzer-lowering-unrecorded, and the commented rule names nothing.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void BarePragmaWithLineCommentReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, "src/Widget.cs", "#pragma warning disable // LS1001 is handled elsewhere\n");

        var finding = Assert.Single(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));

        Assert.Equal("analyzer-lowering-unrecorded", finding.Code);
        Assert.Contains("LS*", finding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("LS1001", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A bare pragma warning disable with only a block comment after disable reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void BarePragmaWithBlockCommentReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, "src/Widget.cs", "#pragma warning disable /* reason */\n");

        var finding = Assert.Single(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));

        Assert.Equal("analyzer-lowering-unrecorded", finding.Code);
        Assert.Contains("LS*", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A pragma warning disable naming only a non-LiteSpec rule reports no analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void PragmaDisableNamingOnlyNonLiteSpecRulePasses()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, "src/Widget.cs", "#pragma warning disable CS1591 // reason\n");

        Assert.Empty(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));
    }

    /// <summary>A lowered rule under a build folder nested inside a Domain folder reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void PragmaUnderLayerBuildFolderReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, "src/Library/Domain/build/Widget.cs", "#pragma warning disable LS1001\n");

        var finding = Assert.Single(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));

        Assert.Contains("LS1001", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>RunAnalyzers set to false in Directory.Build.props reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void RunAnalyzersFalseInDirectoryBuildPropsReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, "Directory.Build.props", "<Project>\n    <PropertyGroup>\n        <RunAnalyzers>false</RunAnalyzers>\n    </PropertyGroup>\n</Project>\n");

        var finding = Assert.Single(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));

        Assert.Equal("analyzer-lowering-unrecorded", finding.Code);
        Assert.Contains("RunAnalyzers", finding.Message, StringComparison.Ordinal);
        Assert.Contains("Directory.Build.props", finding.Message, StringComparison.Ordinal);
        Assert.Equal(3, finding.Line);
    }

    /// <summary>RunAnalyzers set to false in a project file reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void RunAnalyzersFalseInProjectFileReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, "src/Library.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n    <PropertyGroup>\n        <RunAnalyzers>false</RunAnalyzers>\n    </PropertyGroup>\n</Project>\n");

        var finding = Assert.Single(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));

        Assert.Equal("analyzer-lowering-unrecorded", finding.Code);
        Assert.Contains("RunAnalyzers", finding.Message, StringComparison.Ordinal);
        Assert.Contains("Library.csproj", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>RunAnalyzersDuringBuild set to false in Directory.Build.targets reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void RunAnalyzersDuringBuildFalseInDirectoryBuildTargetsReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, "Directory.Build.targets", "<Project>\n    <PropertyGroup>\n        <RunAnalyzersDuringBuild>false</RunAnalyzersDuringBuild>\n    </PropertyGroup>\n</Project>\n");

        var finding = Assert.Single(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));

        Assert.Equal("analyzer-lowering-unrecorded", finding.Code);
        Assert.Contains("RunAnalyzersDuringBuild", finding.Message, StringComparison.Ordinal);
        Assert.Contains("Directory.Build.targets", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>RunAnalyzers set to true in Directory.Build.props reports no analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void RunAnalyzersTruePasses()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, "Directory.Build.props", "<Project>\n    <PropertyGroup>\n        <RunAnalyzers>true</RunAnalyzers>\n    </PropertyGroup>\n</Project>\n");

        Assert.Empty(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));
    }

    /// <summary>An analyzer rule named in a Directory.Build.targets NoWarn reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void NoWarnInDirectoryBuildTargetsReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, "Directory.Build.targets", "<Project>\n    <PropertyGroup>\n        <NoWarn>LS1001</NoWarn>\n    </PropertyGroup>\n</Project>\n");

        var finding = Assert.Single(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));

        Assert.Equal("analyzer-lowering-unrecorded", finding.Code);
        Assert.Contains("LS1001", finding.Message, StringComparison.Ordinal);
        Assert.Contains("NoWarn", finding.Message, StringComparison.Ordinal);
        Assert.Equal(3, finding.Line);
    }

    /// <summary>An analyzer rule named in a Directory.Packages.props NoWarn reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void NoWarnInDirectoryPackagesPropsReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, "Directory.Packages.props", "<Project>\n    <PropertyGroup>\n        <NoWarn>LS1001</NoWarn>\n    </PropertyGroup>\n</Project>\n");

        var finding = Assert.Single(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));

        Assert.Equal("analyzer-lowering-unrecorded", finding.Code);
        Assert.Contains("LS1001", finding.Message, StringComparison.Ordinal);
        Assert.Contains("NoWarn", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A LiteSpecImplementation override in Directory.Build.props reports analyzer-lowering-unrecorded.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void LiteSpecImplementationInDirectoryBuildPropsReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, "Directory.Build.props", "<Project>\n    <PropertyGroup>\n        <LiteSpecImplementation>own</LiteSpecImplementation>\n    </PropertyGroup>\n</Project>\n");

        var finding = Assert.Single(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));

        Assert.Equal("analyzer-lowering-unrecorded", finding.Code);
        Assert.Contains("LiteSpecImplementation", finding.Message, StringComparison.Ordinal);
        Assert.Contains("own", finding.Message, StringComparison.Ordinal);
        Assert.Contains("Directory.Build.props", finding.Message, StringComparison.Ordinal);
        Assert.Equal(3, finding.Line);
    }

    /// <summary>A Compile Remove entry in a project file reports analyzer-lowering-unrecorded: the detection folded into this check from the deleted escape-hatch check.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void CompileRemoveInProjectFileReports()
    {
        using var temp = TestCli.Temp("checks");
        Write(temp.Path, "src/Library.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n    <ItemGroup>\n        <Compile Remove=\"Old.cs\" />\n    </ItemGroup>\n</Project>\n");

        var finding = Assert.Single(Lowerings(TestModel.Model(TestModel.Config(temp.Path))));

        Assert.Equal("analyzer-lowering-unrecorded", finding.Code);
        Assert.Contains("Compile Remove", finding.Message, StringComparison.Ordinal);
        Assert.Contains("Old.cs", finding.Message, StringComparison.Ordinal);
        Assert.Contains("Library.csproj", finding.Message, StringComparison.Ordinal);
        Assert.Equal(3, finding.Line);
    }

    static List<Finding> Lowerings(ProjectModel model) =>
        Checker.Check(model).Findings.Where(finding => finding.Code == "analyzer-lowering-unrecorded").ToList();

    static void Write(string root, string relative, string text)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
}

