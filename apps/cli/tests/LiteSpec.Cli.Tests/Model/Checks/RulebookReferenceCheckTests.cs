using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the rulebook reference checks: a module project references no variant set, a variant set references only its model and the Kernel, and a rulebook model references only the Kernel with no Microsoft.Extensions package.</summary>
public sealed class RulebookReferenceCheckTests
{
    /// <summary>A module project referencing a variant set reports rulebook-reference-invalid.</summary>
    /// <proves>litespec/packs/dotnet/architecture#reference-rulebook-models-from-modules-and-sets-from-hosts</proves>
    [Fact]
    public void ModuleReferencingVariantSetReports()
    {
        using var temp = TestCli.Temp("rulebooks");
        var model = RulebookModel(temp.Path);
        WriteProject(temp.Path, ModuleProject, ProjectWithReferences(SetProjectFile));

        var finding = Assert.Single(Run(model));
        Assert.Equal("rulebook-reference-invalid", finding.Code);
        Assert.Contains("references the variant set 'Library.Travel.Germany'", finding.Message);
        Assert.Contains("through its model", finding.Message);
        Assert.Equal(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Library.Lending.csproj"), finding.Path);
        Assert.Equal(1, finding.Line);
        Assert.Null(finding.Subject);
    }

    /// <summary>A module project referencing a rulebook model reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#reference-rulebook-models-from-modules-and-sets-from-hosts</proves>
    [Fact]
    public void ModuleReferencingRulebookModelPasses()
    {
        using var temp = TestCli.Temp("rulebooks");
        var model = RulebookModel(temp.Path);
        WriteProject(temp.Path, ModuleProject, ProjectWithReferences(ModelProjectFile));

        Assert.Empty(Run(model));
    }

    /// <summary>A variant set referencing the Platform reports rulebook-reference-invalid.</summary>
    /// <proves>litespec/packs/dotnet/architecture#reference-rulebook-models-from-modules-and-sets-from-hosts</proves>
    [Fact]
    public void VariantSetReferencingPlatformReports()
    {
        using var temp = TestCli.Temp("rulebooks");
        var model = RulebookModel(temp.Path);
        WriteProject(temp.Path, SetProject, ProjectWithReferences(ModelProjectFile, KernelProjectFile, PlatformProjectFile));

        var finding = Assert.Single(Run(model));
        Assert.Equal("rulebook-reference-invalid", finding.Code);
        Assert.Contains("Variant set 'Library.Travel.Germany' references 'Library.Platform'", finding.Message);
        Assert.Contains("only its model and the Kernel", finding.Message);
    }

    /// <summary>A variant set referencing its model and the Kernel reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#reference-rulebook-models-from-modules-and-sets-from-hosts</proves>
    [Fact]
    public void VariantSetReferencingModelAndKernelPasses()
    {
        using var temp = TestCli.Temp("rulebooks");
        var model = RulebookModel(temp.Path);
        WriteProject(temp.Path, SetProject, ProjectWithReferences(ModelProjectFile, KernelProjectFile));

        Assert.Empty(Run(model));
    }

    /// <summary>A rulebook model referencing a module project reports rulebook-reference-invalid: a model references only the Kernel.</summary>
    /// <proves>litespec/packs/dotnet/architecture#reference-rulebook-models-from-modules-and-sets-from-hosts</proves>
    [Fact]
    public void RulebookModelReferencingModuleReports()
    {
        using var temp = TestCli.Temp("rulebooks");
        var model = RulebookModel(temp.Path);
        WriteProject(temp.Path, ModelProject, ProjectWithReferences(KernelProjectFile, ModuleProjectFile));

        var finding = Assert.Single(Run(model));
        Assert.Equal("rulebook-reference-invalid", finding.Code);
        Assert.Contains("Rulebook model 'Library.Travel' references 'Library.Lending'", finding.Message);
        Assert.Contains("references only the Kernel", finding.Message);
    }

    /// <summary>A rulebook model referencing the Platform reports rulebook-reference-invalid.</summary>
    /// <proves>litespec/packs/dotnet/architecture#reference-rulebook-models-from-modules-and-sets-from-hosts</proves>
    [Fact]
    public void RulebookModelReferencingPlatformReports()
    {
        using var temp = TestCli.Temp("rulebooks");
        var model = RulebookModel(temp.Path);
        WriteProject(temp.Path, ModelProject, ProjectWithReferences(KernelProjectFile, PlatformProjectFile));

        var finding = Assert.Single(Run(model));
        Assert.Equal("rulebook-reference-invalid", finding.Code);
        Assert.Contains("Rulebook model 'Library.Travel' references 'Library.Platform'", finding.Message);
        Assert.Contains("references only the Kernel", finding.Message);
    }

    /// <summary>A rulebook model referencing the Kernel reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#reference-rulebook-models-from-modules-and-sets-from-hosts</proves>
    [Fact]
    public void RulebookModelReferencingKernelPasses()
    {
        using var temp = TestCli.Temp("rulebooks");
        var model = RulebookModel(temp.Path);
        WriteProject(temp.Path, ModelProject, ProjectWithReferences(KernelProjectFile));

        Assert.Empty(Run(model));
    }

    /// <summary>A rulebook model referencing a Microsoft.Extensions package reports rulebook-reference-invalid: a model references only the base class library and the Kernel.</summary>
    /// <proves>litespec/packs/dotnet/architecture#reference-rulebook-models-from-modules-and-sets-from-hosts</proves>
    [Fact]
    public void RulebookModelReferencingExtensionsPackageReports()
    {
        using var temp = TestCli.Temp("rulebooks");
        var model = RulebookModel(temp.Path);
        WriteProject(temp.Path, ModelProject, ProjectWithPackages("Microsoft.Extensions.Logging"));

        var finding = Assert.Single(Run(model));
        Assert.Equal("rulebook-reference-invalid", finding.Code);
        Assert.Contains("Rulebook model 'Library.Travel' references package 'Microsoft.Extensions.Logging'", finding.Message);
        Assert.Contains("only the base class library and the Kernel", finding.Message);
        Assert.Equal(Path.Combine(temp.Path, "apps", "api", "src", "Rulebooks", "Library.Travel", "Library.Travel.csproj"), finding.Path);
        Assert.Equal(1, finding.Line);
        Assert.Null(finding.Subject);
    }

    /// <summary>A rulebook model referencing packages outside Microsoft.Extensions reports nothing: only a dotted Microsoft.Extensions prefix counts.</summary>
    /// <proves>litespec/packs/dotnet/architecture#reference-rulebook-models-from-modules-and-sets-from-hosts</proves>
    [Fact]
    public void RulebookModelReferencingOtherPackagesPasses()
    {
        using var temp = TestCli.Temp("rulebooks");
        var model = RulebookModel(temp.Path);
        WriteProject(temp.Path, ModelProject, ProjectWithPackages("System.Text.Json", "Microsoft.ExtensionsFoo"));

        Assert.Empty(Run(model));
    }

    /// <summary>A sibling Contracts project referencing the Platform reports nothing: only a three-segment set counts.</summary>
    /// <proves>litespec/packs/dotnet/architecture#reference-rulebook-models-from-modules-and-sets-from-hosts</proves>
    [Fact]
    public void RulebookContractsProjectIsNoSet()
    {
        using var temp = TestCli.Temp("rulebooks");
        var model = RulebookModel(temp.Path);
        WriteProject(temp.Path, ContractsProject, ProjectWithReferences(ModelProjectFile, KernelProjectFile, PlatformProjectFile));

        Assert.Empty(Run(model));
    }

    /// <summary>A four-segment project referencing the Platform reports nothing: a set is exactly three segments.</summary>
    /// <proves>litespec/packs/dotnet/architecture#reference-rulebook-models-from-modules-and-sets-from-hosts</proves>
    [Fact]
    public void RulebookFourSegmentProjectIsNoSet()
    {
        using var temp = TestCli.Temp("rulebooks");
        var model = RulebookModel(temp.Path);
        WriteProject(temp.Path, NestedSetProject, ProjectWithReferences(ModelProjectFile, KernelProjectFile, PlatformProjectFile));

        Assert.Empty(Run(model));
    }

    /// <summary>A workspace with no Rulebooks folder reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#reference-rulebook-models-from-modules-and-sets-from-hosts</proves>
    [Fact]
    public void WorkspaceWithoutRulebookPasses()
    {
        using var temp = TestCli.Temp("rulebooks");
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec/project.yaml"),
            "{\"stacks\": [\"dotnet\"], \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Modules/*\", \"kernel\": \"apps/api/src/Library.Kernel\"}}}");
        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "api", "src", "Library.Kernel"));
        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending"));
        var model = new ProjectModel { Config = ConsumerConfig.Load(temp.Path) };

        Assert.Empty(Run(model));
    }

    /// <summary>Runs the dependency check and keeps its rulebooks findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The rulebooks reference findings.</returns>
    static List<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        DependencyChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "rulebook-reference-invalid").ToList();
    }

    /// <summary>A model with the Kernel, the Platform, one module, one rulebook model and one set, each holding an empty project file.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The project model holding the configuration.</returns>
    static ProjectModel RulebookModel(string root)
    {
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"stacks\": [\"dotnet\"], \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Modules/*\", \"kernel\": \"apps/api/src/Library.Kernel\"}}}");

        foreach (var project in new[] { KernelProject, PlatformProject, ModuleProject, ModelProject, SetProject })
        {
            WriteProject(root, project, "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");
        }

        return new ProjectModel { Config = ConsumerConfig.Load(root) };
    }

    /// <summary>Writes the project file of one fixture project.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="project">The project folder segments under apps/api/src.</param>
    /// <param name="text">The project file text.</param>
    static void WriteProject(string root, string[] project, string text)
    {
        var parts = new List<string> { root, "apps", "api", "src" };
        parts.AddRange(project);
        var folder = Path.Combine([.. parts]);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, project[^1] + ".csproj"), text);
    }

    /// <summary>A project file referencing the named project files, resolved from the referencing folder.</summary>
    /// <param name="references">The referenced project files, as paths under apps/api/src.</param>
    /// <returns>The project file text.</returns>
    static string ProjectWithReferences(params string[][] references) =>
        "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <ItemGroup>\n"
        + string.Concat(references.Select(reference =>
            $"    <ProjectReference Include=\"{string.Join("/", reference[..^1])}/{reference[^1]}.csproj\" />\n"))
        + "  </ItemGroup>\n</Project>";

    /// <summary>A project file referencing the named packages.</summary>
    /// <param name="packages">The referenced package identifiers.</param>
    /// <returns>The project file text.</returns>
    static string ProjectWithPackages(params string[] packages) =>
        "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <ItemGroup>\n"
        + string.Concat(packages.Select(package =>
            $"    <PackageReference Include=\"{package}\" Version=\"9.0.0\" />\n"))
        + "  </ItemGroup>\n</Project>";

    static readonly string[] KernelProject = ["Library.Kernel"];
    static readonly string[] PlatformProject = ["Library.Platform"];
    static readonly string[] ModuleProject = ["Modules", "Library.Lending"];
    static readonly string[] ModelProject = ["Rulebooks", "Library.Travel"];
    static readonly string[] SetProject = ["Rulebooks", "Library.Travel.Germany"];
    static readonly string[] ContractsProject = ["Rulebooks", "Library.Travel.Contracts"];
    static readonly string[] NestedSetProject = ["Rulebooks", "Library.Travel.Germany.Extra"];

    static readonly string[] KernelProjectFile = ["..", "..", "Library.Kernel", "Library.Kernel"];
    static readonly string[] PlatformProjectFile = ["..", "..", "Library.Platform", "Library.Platform"];
    static readonly string[] ModuleProjectFile = ["..", "..", "Modules", "Library.Lending", "Library.Lending"];
    static readonly string[] ModelProjectFile = ["..", "..", "Rulebooks", "Library.Travel", "Library.Travel"];
    static readonly string[] SetProjectFile = ["..", "..", "Rulebooks", "Library.Travel.Germany", "Library.Travel.Germany"];
}
