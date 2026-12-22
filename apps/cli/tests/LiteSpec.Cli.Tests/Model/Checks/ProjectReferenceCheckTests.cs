using LiteSpec.Cli.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the project reference check: a module project reference to another module's Contracts project or module project needs a declared dependency, at tier G.</summary>
public sealed class ProjectReferenceCheckTests
{
    /// <summary>A module project referencing another module's Contracts project without dependsOn reports.</summary>
    /// <proves>litespec/core/model#declare-cross-module-references-in-depends-on</proves>
    [Fact]
    public void ContractsReferenceWithoutDependsOnReports()
    {
        var temp = TestCli.Temp("checks");
        WriteProject(temp.Path, "Library.Lending", "../Library.Finance.Contracts/Library.Finance.Contracts.csproj");
        WriteProject(temp.Path, "Library.Finance.Contracts", null);
        WriteModulesConfig(temp.Path, ["Library.Lending", "Library.Finance.Contracts"]);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Module(temp.Path, "lending", "[]"),
            Module(temp.Path, "finance", "[]"));

        var finding = Assert.Single(Findings(model));
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Module 'module/lending' references the Contracts project of 'module/finance' with no 'dependsOn' naming it.", finding.Message);
        Assert.Equal("module/lending", finding.Subject);
        Assert.Equal(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Library.Lending.csproj"), finding.Path);
        Assert.Equal(3, finding.Line);
    }

    /// <summary>A module project referencing another module's module project without dependsOn reports.</summary>
    /// <proves>litespec/core/model#declare-cross-module-references-in-depends-on</proves>
    [Fact]
    public void ModuleProjectReferenceWithoutDependsOnReports()
    {
        var temp = TestCli.Temp("checks");
        WriteProject(temp.Path, "Library.Lending", "../Library.Finance/Library.Finance.csproj");
        WriteProject(temp.Path, "Library.Finance", null);
        WriteModulesConfig(temp.Path, ["Library.Lending", "Library.Finance"]);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Module(temp.Path, "lending", "[]"),
            Module(temp.Path, "finance", "[]"));

        var finding = Assert.Single(Findings(model));
        Assert.Equal("Module 'module/lending' references the module project of 'module/finance' with no 'dependsOn' naming it.", finding.Message);
    }

    /// <summary>A project reference the module declares in dependsOn passes.</summary>
    /// <proves>litespec/core/model#declare-cross-module-references-in-depends-on</proves>
    [Fact]
    public void ReferenceWithDeclaredDependencyPasses()
    {
        var temp = TestCli.Temp("checks");
        WriteProject(temp.Path, "Library.Lending", "../Library.Finance.Contracts/Library.Finance.Contracts.csproj");
        WriteProject(temp.Path, "Library.Finance.Contracts", null);
        WriteModulesConfig(temp.Path, ["Library.Lending", "Library.Finance.Contracts"]);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Module(temp.Path, "lending", """["module/finance"]"""),
            Module(temp.Path, "finance", "[]"));

        Assert.Empty(Findings(model));
    }

    /// <summary>A module project referencing its own Contracts project passes.</summary>
    /// <proves>litespec/core/model#declare-cross-module-references-in-depends-on</proves>
    [Fact]
    public void ReferenceToOwnContractsPasses()
    {
        var temp = TestCli.Temp("checks");
        WriteProject(temp.Path, "Library.Lending", "../Library.Lending.Contracts/Library.Lending.Contracts.csproj");
        WriteProject(temp.Path, "Library.Lending.Contracts", null);
        WriteModulesConfig(temp.Path, ["Library.Lending", "Library.Lending.Contracts"]);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Module(temp.Path, "lending", "[]"));

        Assert.Empty(Findings(model));
    }

    /// <summary>A module record of the name, with the dependencies.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="name">The module name.</param>
    /// <param name="dependsOn">The dependsOn value as JSON.</param>
    /// <returns>The module record.</returns>
    static Record Module(string root, string name, string dependsOn) =>
        TestModel.Record(
            "module",
            $"module/{name}",
            Path.Combine(root, ".litespec", "behavior", "modules", name, "module.yaml"),
            "{\"dependsOn\": " + dependsOn + "}");

    /// <summary>Writes a module project folder with a project file referencing the target.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="project">The project folder name.</param>
    /// <param name="reference">The referenced project path relative to the project folder, or null for no reference.</param>
    static void WriteProject(string root, string project, string? reference)
    {
        var folder = Path.Combine(root, "apps", "api", "src", "Modules", project);
        Directory.CreateDirectory(folder);
        var item = reference is null
            ? ""
            : "  <ItemGroup>\n    <ProjectReference Include=\"" + reference + "\" />\n  </ItemGroup>\n";
        File.WriteAllText(
            Path.Combine(folder, project + ".csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n" + item + "</Project>\n");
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

    /// <summary>The module-reference findings of a model.</summary>
    /// <param name="model">The model under test.</param>
    /// <returns>The findings whose code is module-reference-undeclared.</returns>
    static List<Finding> Findings(ProjectModel model) =>
        Checker.Check(model).Findings.Where(found => found.Code == "module-reference-undeclared").ToList();
}
