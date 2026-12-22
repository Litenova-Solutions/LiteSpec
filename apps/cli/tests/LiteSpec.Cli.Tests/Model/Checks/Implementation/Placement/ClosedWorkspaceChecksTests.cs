using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks.Implementation.Placement;

/// <summary>Proves that the closed workspace walk reports undeclared root, <c>.litespec/</c>, and <c>packages/</c> entries, admits declared workspace entries and roots, reports unused structure extensions, defaults the test roots, and skips folders by position.</summary>
public sealed class ClosedWorkspaceChecksTests
{
    /// <summary>A stray root folder and file report workspace-entry-undeclared, and built-in root entries report nothing.</summary>
    [Fact]
    public void StrayRootEntriesReportAndBuiltInEntriesPass()
    {
        using var temp = TestCli.Temp("workspace");
        var model = Model(temp.Path, DefaultProject());
        WriteFile(temp.Path, "scratch/notes.txt", "notes\n");
        WriteFile(temp.Path, "dump.json", "{}\n");
        WriteFile(temp.Path, "README.md", "# Demo\n");
        WriteFile(temp.Path, ".prettierrc.json", "{}\n");
        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "api"));

        var findings = Run(model);

        Assert.Contains(findings, finding => finding.Code == "workspace-entry-undeclared"
            && finding.Path.EndsWith(Path.Combine("scratch"), StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Code == "workspace-entry-undeclared"
            && finding.Path.EndsWith("dump.json", StringComparison.Ordinal));
        Assert.DoesNotContain(findings, finding => finding.Path.EndsWith("README.md", StringComparison.Ordinal));
        Assert.DoesNotContain(findings, finding => finding.Path.EndsWith(".prettierrc.json", StringComparison.Ordinal));
    }

    /// <summary>A root node_modules folder reports nothing, and an undeclared root folder still reports workspace-entry-undeclared.</summary>
    [Fact]
    public void RootNodeModulesIsAdmittedAndStrayFolderReports()
    {
        using var temp = TestCli.Temp("workspace");
        var model = Model(temp.Path, DefaultProject());
        WriteFile(temp.Path, "node_modules/demo/index.js", "export {};\n");
        WriteFile(temp.Path, "scratch/notes.txt", "notes\n");

        var findings = Run(model);

        Assert.DoesNotContain(findings, finding => finding.Code == "workspace-entry-undeclared"
            && finding.Path.EndsWith(Path.Combine("node_modules"), StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Code == "workspace-entry-undeclared"
            && finding.Path.EndsWith(Path.Combine("scratch"), StringComparison.Ordinal));
    }

    /// <summary>Workspace entries declared in the project file admit their root folder and file.</summary>
    [Fact]
    public void DeclaredWorkspaceEntriesAdmitRootEntries()
    {
        using var temp = TestCli.Temp("workspace");
        var project = DefaultProject(
            ",\"workspace\":{\"entries\":[{\"path\":\"scratch\",\"reason\":\"Local scratch space for manual probes.\",\"kind\":\"folder\"},{\"path\":\"notes.md\",\"reason\":\"Local working notes.\",\"kind\":\"file\"}]}");
        var model = Model(temp.Path, project);
        WriteFile(temp.Path, "scratch/notes.txt", "notes\n");
        WriteFile(temp.Path, "notes.md", "notes\n");

        Assert.Equal(2, model.Config.WorkspaceEntries.Count);
        Assert.DoesNotContain(Run(model), finding => finding.Code == "workspace-entry-undeclared");
    }

    /// <summary>Wildcard, vague bucket, bare wildcard file, and reasonless workspace entries are configuration problems and admit nothing.</summary>
    [Fact]
    public void InvalidWorkspaceEntriesAreProblemsAndAdmitNothing()
    {
        using var temp = TestCli.Temp("workspace");
        var project = DefaultProject(
            ",\"workspace\":{\"entries\":[{\"path\":\"scr*tch\",\"reason\":\"Wildcard path.\",\"kind\":\"folder\"},{\"path\":\"apps/api/src/Utils\",\"reason\":\"Vague bucket.\",\"kind\":\"folder\"},{\"path\":\"tools\",\"reason\":\"Bare wildcard files.\",\"kind\":\"folder\",\"files\":[\"*.cs\"]},{\"path\":\"other\",\"kind\":\"file\"}]}");
        var model = Model(temp.Path, project);
        WriteFile(temp.Path, "scratch/notes.txt", "notes\n");

        Assert.Contains(model.Config.Problems, finding => finding.Code == "code-placement-drift");
        Assert.Contains(model.Config.Problems, finding => finding.Code == "name-reason-missing");
        Assert.Empty(model.Config.WorkspaceEntries);
        Assert.Contains(Run(model), finding => finding.Code == "workspace-entry-undeclared");
    }

    /// <summary>A stray child under .litespec/ reports workspace-entry-undeclared, and a record layer folder reports nothing.</summary>
    [Fact]
    public void StrayLiteSpecChildReports()
    {
        using var temp = TestCli.Temp("workspace");
        var model = Model(temp.Path, DefaultProject());
        WriteFile(temp.Path, ".litespec/scratchpad/notes.txt", "notes\n");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec", "intent"));

        var findings = Run(model);

        Assert.Contains(findings, finding => finding.Code == "workspace-entry-undeclared"
            && finding.Path.Contains(".litespec/scratchpad", StringComparison.Ordinal));
        Assert.DoesNotContain(findings, finding => finding.Path.EndsWith("intent", StringComparison.Ordinal));
    }

    /// <summary>An undeclared package folder holding package.json under packages/ reports, and a package folder without package.json reports nothing.</summary>
    [Fact]
    public void UndeclaredPackageFolderReports()
    {
        using var temp = TestCli.Temp("workspace");
        var model = Model(temp.Path, DefaultProject());
        WriteFile(temp.Path, "packages/rogue/package.json", "{}\n");
        WriteFile(temp.Path, "packages/plain/readme.txt", "readme\n");

        var findings = Run(model);

        Assert.Contains(findings, finding => finding.Code == "workspace-entry-undeclared"
            && finding.Path.Contains("packages/rogue", StringComparison.Ordinal));
        Assert.DoesNotContain(findings, finding => finding.Path.Contains("packages/plain", StringComparison.Ordinal));
    }

    /// <summary>A package folder declared in workspace.entries reports nothing.</summary>
    [Fact]
    public void DeclaredPackageFolderPasses()
    {
        using var temp = TestCli.Temp("workspace");
        var project = DefaultProject(
            ",\"workspace\":{\"entries\":[{\"path\":\"packages/api\",\"reason\":\"The generated API client package.\",\"kind\":\"folder\"}]}");
        var model = Model(temp.Path, project);
        WriteFile(temp.Path, "packages/api/package.json", "{}\n");

        Assert.DoesNotContain(Run(model), finding => finding.Path.Contains("packages/api", StringComparison.Ordinal));
    }

    /// <summary>A structure extension whose folder does not exist reports extension-unused, and creating the folder clears it.</summary>
    [Fact]
    public void UnusedExtensionReportsUntilFolderExists()
    {
        using var temp = TestCli.Temp("workspace");
        var model = Model(temp.Path, DefaultProject());
        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "api"));

        Assert.Contains(Run(model), finding => finding.Code == "extension-unused");

        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "api", "src", "Demo.Modules", "Demo.Upgrades"));

        Assert.DoesNotContain(Run(model), finding => finding.Code == "extension-unused");
    }

    /// <summary>A structure extension reports nothing when the project holds no apps/ directory.</summary>
    [Fact]
    public void UnusedExtensionPassesWithoutAppsDirectory()
    {
        using var temp = TestCli.Temp("workspace");
        var model = Model(temp.Path, DefaultProject());

        Assert.DoesNotContain(Run(model), finding => finding.Code == "extension-unused");
    }

    /// <summary>The declared solution file at the root is admitted, and another solution file at the root reports.</summary>
    [Fact]
    public void DeclaredSolutionIsAdmittedAtRoot()
    {
        using var temp = TestCli.Temp("workspace");
        var model = Model(temp.Path, DefaultProject(solution: true));
        WriteFile(temp.Path, "Demo.slnx", "<Solution />\n");
        WriteFile(temp.Path, "Other.slnx", "<Solution />\n");

        Assert.EndsWith("Demo.slnx", model.Config.DotnetSolution);
        var findings = Run(model);

        Assert.DoesNotContain(findings, finding => finding.Path.EndsWith("Demo.slnx", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Code == "workspace-entry-undeclared"
            && finding.Path.EndsWith("Other.slnx", StringComparison.Ordinal));
    }

    /// <summary>An omitted testRoots defaults to apps/api/tests when that folder exists and dotnet is selected, and a declared testRoots stands alone.</summary>
    [Fact]
    public void TestRootsDefaultToAppsApiTestsWhenPresent()
    {
        using var temp = TestCli.Temp("workspace");
        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "api", "tests"));
        var model = Model(temp.Path, DefaultProject());

        Assert.Contains(model.Config.TestRoots, path => path.EndsWith(Path.Combine("apps", "api", "tests"), StringComparison.Ordinal));
    }

    /// <summary>A declared testRoots replaces the apps/api/tests default instead of adding to it.</summary>
    [Fact]
    public void DeclaredTestRootsReplaceTheDefault()
    {
        using var temp = TestCli.Temp("workspace");
        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "api", "tests"));
        var model = Model(temp.Path, DefaultProject(testRoots: true));

        Assert.DoesNotContain(model.Config.TestRoots, path => path.EndsWith(Path.Combine("apps", "api", "tests"), StringComparison.Ordinal));
        Assert.Contains(model.Config.TestRoots, path => path.EndsWith(Path.Combine("custom", "tests"), StringComparison.Ordinal));
    }

    /// <summary>Position-scoped skipping skips .git and .agents only at the root, skips build output and package folders outside module layers, and never skips folders nested inside a module Domain folder.</summary>
    [Fact]
    public void SkippedAtUsesFolderPositions()
    {
        using var temp = TestCli.Temp("workspace");
        var root = temp.Path;

        Assert.True(SourceTree.IsSkippedAt(root, At(root, ".git", "objects", "pack")));
        Assert.True(SourceTree.IsSkippedAt(root, At(root, ".agents", "rules", "local.md")));
        Assert.False(SourceTree.IsSkippedAt(root, At(root, "apps", "web", ".git", "objects")));
        Assert.True(SourceTree.IsSkippedAt(root, At(root, "apps", "web", "build", "bundle.js")));
        Assert.True(SourceTree.IsSkippedAt(root, At(root, "apps", "web", "node_modules", "pkg", "index.js")));
        Assert.True(SourceTree.IsSkippedAt(root, At(root, "apps", "api", "src", "Demo.WebApi", "bin", "Demo.WebApi.dll")));
        Assert.False(SourceTree.IsSkippedAt(root, At(root, "apps", "api", "src", "Modules", "Demo.Spending", "Domain", "build", "Output.cs")));
        Assert.False(SourceTree.IsSkippedAt(root, At(root, "apps", "api", "src", "Modules", "Demo.Spending", "Domain", "bin", "notes.txt")));
        Assert.False(SourceTree.IsSkippedAt(root, At(root, "apps", "api", "src", "Modules", "Demo.Spending", "Domain", ".agents", "rules.md")));
        Assert.False(SourceTree.IsSkippedAt(root, At(root, "apps", "web", "src", "routes", "+page.svelte")));
    }

    /// <summary>A walk includes an authored build folder inside a module Domain folder and leaves out a frontend build folder.</summary>
    [Fact]
    public void WalkIncludesDomainBuildAndSkipsFrontendBuild()
    {
        using var temp = TestCli.Temp("workspace");
        WriteFile(temp.Path, "apps/api/src/Modules/Demo.Spending/Domain/build/Output.cs", "class Output;\n");
        WriteFile(temp.Path, "apps/web/build/bundle.js", "bundle\n");

        var files = SourceTree.Files(temp.Path);

        Assert.Contains(files, file => file.EndsWith(Path.Combine("Domain", "build", "Output.cs"), StringComparison.Ordinal));
        Assert.DoesNotContain(files, file => file.EndsWith(Path.Combine("web", "build", "bundle.js"), StringComparison.Ordinal));
    }

    /// <summary>Legitimate LiteSpec, bootstrap, and tool root entries and the .litespec/ explanation siblings report nothing.</summary>
    [Fact]
    public void BuiltInRootAndLiteSpecEntriesPass()
    {
        using var temp = TestCli.Temp("workspace");
        var model = Model(temp.Path, DefaultProject());
        WriteFile(temp.Path, ".claude/settings.json", "{}\n");
        WriteFile(temp.Path, ".config/dotnet-tools.json", "{}\n");
        WriteFile(temp.Path, ".githooks/pre-commit", "#!/bin/sh\n");
        WriteFile(temp.Path, ".vscode/settings.json", "{}\n");
        WriteFile(temp.Path, ".litespec-baseline.json", "{}\n");
        WriteFile(temp.Path, "baseline.json", "{}\n");
        WriteFile(temp.Path, "Dockerfile", "FROM scratch\n");
        WriteFile(temp.Path, "compose.yaml", "services: {}\n");
        WriteFile(temp.Path, "docker-compose.yml", "services: {}\n");
        WriteFile(temp.Path, "Makefile", "all:\n");
        WriteFile(temp.Path, "LICENSE.txt", "License\n");
        WriteFile(temp.Path, ".litespec/product.md", "# Product\n");
        WriteFile(temp.Path, ".litespec/cast.md", "# Cast\n");
        WriteFile(temp.Path, ".litespec/glossary.md", "# Glossary\n");
        WriteFile(temp.Path, ".litespec/baseline.json", "{}\n");

        var findings = Run(model);

        Assert.DoesNotContain(findings, finding => finding.Code == "workspace-entry-undeclared");
    }

    /// <summary>Root entries a declared paths root or verify.ui storage state names report nothing.</summary>
    [Fact]
    public void DeclaredPathsAdmitRootEntries()
    {
        using var temp = TestCli.Temp("workspace");
        var project = DefaultProject(
            ",\"paths\":{\"operations\":[\"ops/runbooks\"],\"alerts\":[\"monitoring/alerts\"],\"sbom\":[\"sbom.json\"],\"seeds\":[\"seeds/demo\"],\"testRoots\":[\"custom/tests\"],\"checkResults\":\"checks\",\"testResults\":\"results\"},\"verify\":{\"ui\":{\"storageState\":\"auth/state.json\"}}");
        var model = Model(temp.Path, project);
        WriteFile(temp.Path, "ops/runbooks/limits.md", "# Limits\n");
        WriteFile(temp.Path, "monitoring/alerts/latency.yaml", "alert\n");
        WriteFile(temp.Path, "sbom.json", "{}\n");
        WriteFile(temp.Path, "seeds/demo/seed.json", "{}\n");
        WriteFile(temp.Path, "custom/tests/DemoTests.cs", "class DemoTests;\n");
        WriteFile(temp.Path, "checks/run.json", "{}\n");
        WriteFile(temp.Path, "results/run.trx", "trx\n");
        WriteFile(temp.Path, "auth/state.json", "{}\n");

        var findings = Run(model);

        Assert.DoesNotContain(findings, finding => finding.Code == "workspace-entry-undeclared");
    }

    /// <summary>Runs the closed workspace check and returns every finding it raises.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>Every finding the check raised.</returns>
    static List<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        ClosedWorkspaceChecks.Run(model, findings);

        return findings;
    }

    /// <summary>A model loaded from one project file text written under the fixture root.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="projectJson">The project file text.</param>
    /// <returns>The project model holding the loaded configuration.</returns>
    static ProjectModel Model(string root, string projectJson)
    {
        File.WriteAllText(Path.Combine(root, ".litespec", "project.yaml"), projectJson);

        return new ProjectModel { Config = ConsumerConfig.Load(root) };
    }

    /// <summary>The default project file text: dotnet selected, the demo module roots, one structure extension, and any extra block.</summary>
    /// <param name="extra">Extra top-level JSON fields, starting with a comma, or empty.</param>
    /// <param name="solution">Whether the project declares Demo.slnx as its solution.</param>
    /// <param name="testRoots">Whether the project declares custom test roots.</param>
    /// <returns>The project file text.</returns>
    static string DefaultProject(string extra = "", bool solution = false, bool testRoots = false)
    {
        var paths = testRoots ? "\"paths\":{\"testRoots\":[\"custom/tests\"]}," : "";
        var solutionText = solution ? ",\"solution\":\"Demo.slnx\"" : "";

        return "{"
            + "\"owners\":[\"demo-team\"],\"marks\":\"xml\",\"stacks\":[\"dotnet\"],"
            + paths
            + "\"structure\":{\"extensions\":[{\"path\":\"apps/api/src/Demo.Modules/Demo.Upgrades\",\"reason\":\"Schema upgraders for stored snapshots.\",\"files\":[\"*Upgrade.cs\"]}]},"
            + "\"stackConfig\":{\"dotnet\":{\"modules\":\"apps/api/src/Demo.Modules\",\"kernel\":\"apps/api/src/Demo.Kernel\",\"platform\":\"apps/api/src/Demo.Platform\""
            + solutionText
            + "}}"
            + extra
            + "}";
    }

    /// <summary>Writes one file with the text as given, creating its folder.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="relative">The forward-slash path under the root.</param>
    /// <param name="text">The file contents.</param>
    static void WriteFile(string root, string relative, string text)
    {
        var file = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }

    /// <summary>One full path under the root, for position tests that need no file on disk.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the root.</param>
    /// <returns>The full path.</returns>
    static string At(string root, params string[] segments) =>
        Path.Combine([root, .. segments]);
}

