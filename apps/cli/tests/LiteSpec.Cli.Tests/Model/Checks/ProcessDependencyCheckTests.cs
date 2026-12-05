using LiteSpec.Cli.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the module dependency leaf rules: no module depends on a process or composition module, a process module depends on every participant, and a process or composition module holds no Contracts project, at tier G.</summary>
public sealed class ProcessDependencyCheckTests
{
    /// <summary>A dependsOn edge into a process module reports.</summary>
    /// <proves>litespec/core/backend-architecture#keep-process-modules-as-leaves</proves>
    [Fact]
    public void DependsOnNamingProcessModuleReports()
    {
        var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Module(temp.Path, "spending", "[]"),
            Module(temp.Path, "closure", """["module/spending"]""", "process"),
            Module(temp.Path, "finance", """["module/closure"]"""));

        var finding = Assert.Single(Findings(model));
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Module 'module/finance' depends on 'module/closure', which is a process module; a process module stays a leaf and holds no dependents.", finding.Message);
        Assert.Equal("module/finance", finding.Subject);
    }

    /// <summary>A dependsOn edge into a composition module reports.</summary>
    /// <proves>litespec/core/backend-architecture#keep-composition-modules-as-leaves</proves>
    [Fact]
    public void DependsOnNamingCompositionModuleReports()
    {
        var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Module(temp.Path, "spending", "[]"),
            Module(temp.Path, "export", """["module/spending"]""", "composition"),
            Module(temp.Path, "finance", """["module/export"]"""));

        var finding = Assert.Single(Findings(model));
        Assert.Contains("which is a composition module", finding.Message, StringComparison.Ordinal);
        Assert.Equal("module/finance", finding.Subject);
    }

    /// <summary>A process module missing a participant in dependsOn reports.</summary>
    /// <proves>litespec/core/backend-architecture#keep-process-modules-as-leaves</proves>
    [Fact]
    public void ProcessModuleMissingParticipantReports()
    {
        var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Module(temp.Path, "spending", "[]"),
            Module(temp.Path, "reporting", "[]"),
            Module(temp.Path, "closure", """["module/spending"]""", "process"),
            Process(temp.Path, """["module/spending", "module/reporting"]"""));

        var finding = Assert.Single(Findings(model));
        Assert.Equal("Module 'module/closure' is a process module whose 'dependsOn' lacks participant 'module/reporting' named by 'process/closure.account-closure'.", finding.Message);
        Assert.Equal("module/closure", finding.Subject);
    }

    /// <summary>A process module depending on every participant passes.</summary>
    /// <proves>litespec/core/backend-architecture#keep-process-modules-as-leaves</proves>
    [Fact]
    public void ProcessModuleWithAllParticipantsPasses()
    {
        var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Module(temp.Path, "spending", "[]"),
            Module(temp.Path, "reporting", "[]"),
            Module(temp.Path, "closure", """["module/spending", "module/reporting"]""", "process"),
            Process(temp.Path, """["module/spending", "module/reporting"]"""));

        Assert.Empty(Findings(model));
    }

    /// <summary>A process module owning a Contracts project reports.</summary>
    /// <proves>litespec/core/backend-architecture#keep-process-modules-as-leaves</proves>
    [Fact]
    public void ProcessModuleWithContractsProjectReports()
    {
        var temp = TestCli.Temp("checks");
        WriteContractsProject(temp.Path, "Library.Closure.Contracts");
        WriteModulesConfig(temp.Path, ["Library.Closure.Contracts"]);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Module(temp.Path, "closure", "[]", "process"));

        var finding = Assert.Single(Findings(model));
        Assert.Equal("Module 'module/closure' is a process module and owns a Contracts project; a process module holds no Contracts.", finding.Message);
        Assert.Equal("module/closure", finding.Subject);
    }

    /// <summary>A domain module owning a Contracts project passes.</summary>
    /// <proves>litespec/core/backend-architecture#keep-process-modules-as-leaves</proves>
    [Fact]
    public void DomainModuleWithContractsProjectPasses()
    {
        var temp = TestCli.Temp("checks");
        WriteContractsProject(temp.Path, "Library.Lending.Contracts");
        WriteModulesConfig(temp.Path, ["Library.Lending.Contracts"]);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Module(temp.Path, "lending", "[]"));

        Assert.Empty(Findings(model));
    }

    /// <summary>A module record of the name, with the dependencies and kind.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="name">The module name.</param>
    /// <param name="dependsOn">The dependsOn value as JSON.</param>
    /// <param name="kind">The module kind, or null for no kind.</param>
    /// <returns>The module record.</returns>
    static Record Module(string root, string name, string dependsOn, string? kind = null) =>
        TestModel.Record(
            "module",
            $"module/{name}",
            Path.Combine(root, ".litespec", "behavior", "modules", name, "module.yaml"),
            "{\"dependsOn\": " + dependsOn + (kind is null ? "" : ", \"kind\": \"" + kind + "\"") + "}");

    /// <summary>The account-closure process record with the participants.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="participants">The participants value as JSON.</param>
    /// <returns>The process record.</returns>
    static Record Process(string root, string participants) =>
        TestModel.Record(
            "process",
            "process/closure.account-closure",
            Path.Combine(root, ".litespec", "behavior", "modules", "closure", "processes", "account-closure", "account-closure.yaml"),
            "{\"participants\": " + participants + "}");

    /// <summary>Writes an empty Contracts project folder.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="project">The Contracts project folder name.</param>
    static void WriteContractsProject(string root, string project)
    {
        var folder = Path.Combine(root, "apps", "api", "src", "Modules", project);
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, project + ".csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n</Project>\n");
    }

    /// <summary>Writes the project file declaring the module folders as the module roots.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="projects">The module project folder names.</param>
    static void WriteModulesConfig(string root, string[] projects)
    {
        var modules = string.Join(", ", projects.Select(project => "\"apps/api/src/Modules/" + project + "\""));
        Directory.CreateDirectory(Path.Combine(root, ".litespec"));
        File.WriteAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            "{\"stacks\": [\"dotnet\"], \"stackConfig\": {\"dotnet\": {\"modules\": [" + modules + "]}}}");
    }

    /// <summary>The module-dependency findings of a model.</summary>
    /// <param name="model">The model under test.</param>
    /// <returns>The findings whose code is module-dependency-invalid.</returns>
    static List<Finding> Findings(ProjectModel model) =>
        Checker.Check(model).Findings.Where(found => found.Code == "module-dependency-invalid").ToList();
}
