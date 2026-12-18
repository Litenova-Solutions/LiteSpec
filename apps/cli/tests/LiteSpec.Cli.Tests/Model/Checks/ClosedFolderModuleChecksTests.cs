using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves <see cref="ClosedFolderChecks"/> honors <c>structure.extensions</c> under module roots while still reporting undeclared folders.</summary>
public sealed class ClosedFolderModuleChecksTests
{
    /// <summary>A <c>structure.extensions</c> entry under <c>src/Modules/</c> is refused, so its folder and an undeclared sibling folder both raise <c>code-placement-drift</c>.</summary>
    /// <proves>litespec/core/agent#extend-closed-sets-only-by-justified-declaration</proves>
    [Fact]
    public void StructureExtensionUnderModulesRootStillReportsDriftWhileUndeclaredFolderStillReports()
    {
        using var temp = TestCli.Temp("closed-folder-module-extension");
        WriteProject(
            temp.Path,
            modulesPattern: "apps/api/src/Modules/*",
            extensionPath: "apps/api/src/Modules/Library.Rulebooks");

        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending"));
        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Rulebooks", "Lending"));
        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Archive"));

        var model = TestModel.Model(TestModel.Config(temp.Path), LendingModuleRecord(temp.Path));
        var findings = Run(model);

        Assert.Equal(2, findings.Count);
        Assert.All(findings, finding => Assert.Equal("code-placement-drift", finding.Code));
        Assert.Contains(findings, finding => finding.Message == "Folder 'apps/api/src/Modules/Library.Rulebooks' names no declared module.");
        Assert.Contains(findings, finding => finding.Message == "Folder 'apps/api/src/Modules/Library.Archive' names no declared module.");
    }

    /// <summary>A child folder inside a single modules project covered by <c>structure.extensions</c> produces zero <c>code-placement-drift</c> findings, while an undeclared sibling folder still raises <c>code-placement-drift</c>.</summary>
    /// <proves>litespec/core/agent#extend-closed-sets-only-by-justified-declaration</proves>
    [Fact]
    public void StructureExtensionUnderSingleModulesProjectReportsNoDriftWhileUndeclaredFolderStillReports()
    {
        using var temp = TestCli.Temp("closed-folder-single-module-extension");
        WriteProject(
            temp.Path,
            modulesPattern: "apps/api/src/Library.Modules",
            extensionPath: "apps/api/src/Library.Modules/Rulebooks");

        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "api", "src", "Library.Modules", "Lending"));
        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "api", "src", "Library.Modules", "Rulebooks", "Lending"));
        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "api", "src", "Library.Modules", "Archive"));

        var model = TestModel.Model(TestModel.Config(temp.Path), LendingModuleRecord(temp.Path));
        var findings = Run(model);

        Assert.DoesNotContain(findings, finding => finding.Path.Contains("Rulebooks", StringComparison.Ordinal));
        var finding = Assert.Single(findings);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal("Folder 'apps/api/src/Library.Modules/Archive' names no declared module.", finding.Message);
    }

    /// <summary>Runs the closed folder check and returns <c>code-placement-drift</c> findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The code placement findings.</returns>
    static List<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        ClosedFolderChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "code-placement-drift").ToList();
    }

    /// <summary>Writes the minimal project configuration with one declared module extension.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="modulesPattern">The <c>stackConfig.dotnet.modules</c> declaration.</param>
    /// <param name="extensionPath">The <c>structure.extensions</c> folder path.</param>
    static void WriteProject(string root, string modulesPattern, string extensionPath)
    {
        var folder = Path.Combine(root, ".litespec");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "project.yaml"),
            $"""
            schemaVersion: 1
            project:
              name: Fixture Library
            size: small
            shape: server
            stacks:
            - dotnet
            layers:
              intent: litespec
              behavior: litespec
              implementation: litespec
              proof: litespec
            reviewedLiteSpecVersion: 7.0.0
            paths:
              docs: .litespec
              behaviorDocs: .litespec/behavior
              glossary: .litespec/glossary.yaml
            stackConfig:
              dotnet:
                modules: {modulesPattern}
            frontends: []
            selectedExtensions: []
            structure:
              extensions:
              - path: {extensionPath}
                reason: Holds rulebook calculation projects beside the module projects.
                files:
                - "*Rulebook.cs"
                subfolders: concept

            """);
    }

    /// <summary>The declared lending module record.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The module record.</returns>
    static Record LendingModuleRecord(string root) =>
        TestModel.Record(
            "module",
            "module/lending",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "module.yaml"),
            """{"title": "Lending"}""");
}
