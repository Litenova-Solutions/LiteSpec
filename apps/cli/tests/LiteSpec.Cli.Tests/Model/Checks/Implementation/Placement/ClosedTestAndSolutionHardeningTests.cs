using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Checks.Implementation.Placement;

/// <summary>Proves the hardened closed test folder and solution checks: every classified test project folder holds its project file, stray files leave test project roots and withheld folders, the solution file and the closed-folder projects on disk name each other exactly, projects outside the closed folders report anywhere in the consumer root, deployment folders hold only deployment projects, test project names under <c>apps/api/tests/</c> are closed names, and no project compiles files from outside its folder or removes its own C# files.</summary>
public sealed class ClosedTestAndSolutionHardeningTests
{
    /// <summary>A bare per-module UnitTests folder with no project file reports drift on the folder and does not satisfy the required unit project of its module; adding the project file clears both.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void BareUnitTestsFolderWithoutProjectFileFailsBothChecks()
    {
        using var temp = TestCli.Temp("closed-test-solution-hardening");
        var model = TestModel(temp.Path);
        var domain = FileAt(temp.Path, "apps", "api", "src", "Demo.Modules", "Billing", "Domain", "Bill.cs");
        var project = FolderAt(temp.Path, "apps", "api", "tests", "Demo.Billing.UnitTests");
        FileAt(temp.Path, "apps", "api", "tests", "Demo.Billing.UnitTests", "Loans", "BorrowCopy", "BorrowCopyScenarioTests.cs");

        var findings = RunClosedTest(model);

        Assert.Contains(findings, finding => finding.Code == "code-placement-drift"
            && finding.Path == project
            && finding.Message.Contains("is a test project with no project file", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Code == "code-placement-drift"
            && finding.Path == Path.GetDirectoryName(domain)
            && finding.Message.Contains("has a Domain folder but no 'Demo.Billing.UnitTests' test project", StringComparison.Ordinal));

        FileAt(temp.Path, "apps", "api", "tests", "Demo.Billing.UnitTests", "Demo.Billing.UnitTests.csproj");

        Assert.Empty(RunClosedTest(model));
    }

    /// <summary>A stray text file at a test project root reports drift on that file, while the project file and application settings at the root report nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void StrayFileAtTestProjectRootReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-solution-hardening");
        var model = TestModel(temp.Path);
        FileAt(temp.Path, "apps", "api", "tests", "Demo.Billing.UnitTests", "Demo.Billing.UnitTests.csproj");
        FileAt(temp.Path, "apps", "api", "tests", "Demo.Billing.UnitTests", "appsettings.json");
        FileAt(temp.Path, "apps", "api", "tests", "Demo.Billing.UnitTests", "Loans", "BorrowCopy", "BorrowCopyScenarioTests.cs");
        var stray = FileAt(temp.Path, "apps", "api", "tests", "Demo.Billing.UnitTests", "notes.txt");

        var finding = Assert.Single(RunClosedTest(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(stray, finding.Path);
    }

    /// <summary>Stray files at the withheld proof root, in a withheld module folder, and in a withheld tests module folder each report drift on that file.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void StrayFilesInWithheldFoldersReportDrift()
    {
        using var temp = TestCli.Temp("closed-test-solution-hardening");
        var model = TestModel(temp.Path);
        var rootStray = FileAt(temp.Path, ".litespec", "proof", "withheld", "stray.txt");
        FileAt(temp.Path, ".litespec", "proof", "withheld", "billing", "billing.yaml");
        var moduleStray = FileAt(temp.Path, ".litespec", "proof", "withheld", "billing", "notes.txt");
        FileAt(temp.Path, ".litespec", "proof", "withheld", "Demo.WithheldTests", "Demo.WithheldTests.csproj");
        var runnerStray = FileAt(temp.Path, ".litespec", "proof", "withheld", "Demo.WithheldTests", "Billing", "notes.txt");

        var findings = RunClosedTest(model);

        Assert.Equal(3, findings.Count);
        Assert.All(findings, finding => Assert.Equal("code-placement-drift", finding.Code));
        Assert.Contains(findings, finding => finding.Path == rootStray);
        Assert.Contains(findings, finding => finding.Path == moduleStray);
        Assert.Contains(findings, finding => finding.Path == runnerStray);
    }

    /// <summary>Fourteen generated files directly in an IntegrationTests Support folder report no folder-ungrouped finding: synced generated files do not count toward the grouping limit.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void GeneratedFilesInSupportReportNoUngroupedFinding()
    {
        using var temp = TestCli.Temp("closed-test-solution-hardening");
        var model = TestModel(temp.Path);
        FileAt(temp.Path, "apps", "api", "tests", "Demo.IntegrationTests", "Demo.IntegrationTests.csproj");
        var support = FolderAt(temp.Path, "apps", "api", "tests", "Demo.IntegrationTests", "Support");

        for (var part = 1; part <= 14; part++)
        {
            FileAt(temp.Path, "apps", "api", "tests", "Demo.IntegrationTests", "Support", $"Part{part}.generated.cs");
        }

        var findings = RunClosedTest(model);

        Assert.DoesNotContain(findings, finding => finding.Code == "folder-ungrouped");
        Assert.DoesNotContain(findings, finding => finding.Path == support);
    }

    /// <summary>Thirteen hand-written files directly in an IntegrationTests Support folder report folder-ungrouped holding 13 files, with generated files beside them not counted.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void HandWrittenFilesInSupportReportUngroupedWithGeneratedFilesBesideThem()
    {
        using var temp = TestCli.Temp("closed-test-solution-hardening");
        var model = TestModel(temp.Path);
        FileAt(temp.Path, "apps", "api", "tests", "Demo.IntegrationTests", "Demo.IntegrationTests.csproj");
        var support = FolderAt(temp.Path, "apps", "api", "tests", "Demo.IntegrationTests", "Support");

        for (var part = 1; part <= 13; part++)
        {
            FileAt(temp.Path, "apps", "api", "tests", "Demo.IntegrationTests", "Support", $"Part{part}.cs");
        }

        for (var part = 1; part <= 14; part++)
        {
            FileAt(temp.Path, "apps", "api", "tests", "Demo.IntegrationTests", "Support", $"Part{part}.generated.cs");
        }

        var findings = RunClosedTest(model);

        var finding = Assert.Single(findings, found => found.Code == "folder-ungrouped" && found.Path == support);
        Assert.Contains("holds 13 C# files directly", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A closed-folder project the solution file does not list reports solution-project-unrecorded on the project.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void UnlistedClosedProjectReportsSolutionProjectUnrecorded()
    {
        using var temp = TestCli.Temp("closed-test-solution-hardening");
        var model = TestModel(temp.Path);
        KernelProject(temp.Path);
        var billing = BillingProject(temp.Path);
        SolutionFile(temp.Path, "src/Demo.Kernel/Demo.Kernel.csproj");

        var findings = RunClosed(model);

        var unrecorded = Assert.Single(findings, finding => finding.Code == "solution-project-unrecorded");
        Assert.Equal(billing, unrecorded.Path);
        Assert.DoesNotContain(findings, finding => finding.Code == "solution-entry-missing");
    }

    /// <summary>A solution entry with no project on disk reports solution-entry-missing on the solution file.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void MissingSolutionEntryTargetReportsSolutionEntryMissing()
    {
        using var temp = TestCli.Temp("closed-test-solution-hardening");
        var model = TestModel(temp.Path);
        KernelProject(temp.Path);
        var solution = SolutionFile(temp.Path, "src/Demo.Kernel/Demo.Kernel.csproj", "src/Modules/Demo.Billing/Demo.Billing.csproj");

        var findings = RunClosed(model);

        var missing = Assert.Single(findings, finding => finding.Code == "solution-entry-missing");
        Assert.Equal(solution, missing.Path);
        Assert.DoesNotContain(findings, finding => finding.Code == "solution-project-unrecorded");
    }

    /// <summary>A solution file listing every closed-folder project, test projects included, reports no solution or placement finding.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void CompleteSolutionListingPasses()
    {
        using var temp = TestCli.Temp("closed-test-solution-hardening");
        var model = TestModel(temp.Path);
        KernelProject(temp.Path);
        BillingProject(temp.Path);
        FileAt(temp.Path, "apps", "api", "tests", "Demo.Billing.UnitTests", "Demo.Billing.UnitTests.csproj");
        SolutionFile(
            temp.Path,
            "src/Demo.Kernel/Demo.Kernel.csproj",
            "src/Modules/Demo.Billing/Demo.Billing.csproj",
            "tests/Demo.Billing.UnitTests/Demo.Billing.UnitTests.csproj");

        var findings = RunClosed(model);

        Assert.DoesNotContain(findings, finding => finding.Code.StartsWith("solution-", StringComparison.Ordinal));
        Assert.DoesNotContain(findings, finding => finding.Code == "code-placement-drift");
    }

    /// <summary>A deployment project at the consumer root outside the folder of a solution file in <c>apps/api/</c> reports no solution-project-unrecorded finding, and its closed-folder placement reports nothing on it.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void DeploymentProjectOutsideSolutionFolderReportsNoUnrecordedFinding()
    {
        using var temp = TestCli.Temp("closed-test-solution-hardening");
        var model = TestModel(temp.Path);
        KernelProject(temp.Path);
        var appHost = FileAt(temp.Path, "deploy", "Demo.AppHost", "Demo.AppHost.csproj");
        SolutionFile(temp.Path, "src/Demo.Kernel/Demo.Kernel.csproj");

        var findings = RunClosed(model);

        Assert.DoesNotContain(findings, finding => finding.Path == appHost);
        Assert.DoesNotContain(findings, finding => finding.Code.StartsWith("solution-", StringComparison.Ordinal));
    }

    /// <summary>A deployment project under the consumer root reports solution-project-unrecorded when a solution file at the root does not list it.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void DeploymentProjectUnderRootSolutionFolderReportsUnrecordedWhenUnlisted()
    {
        using var temp = TestCli.Temp("closed-test-solution-hardening");
        var model = TestModel(temp.Path);
        KernelProject(temp.Path);
        var appHost = FileAt(temp.Path, "deploy", "Demo.AppHost", "Demo.AppHost.csproj");
        TextAt(
            temp.Path,
            "<Solution>\n  <Project Path=\"apps/api/src/Demo.Kernel/Demo.Kernel.csproj\" />\n</Solution>\n",
            "Demo.slnx");

        var findings = RunClosed(model);

        var unrecorded = Assert.Single(findings, finding => finding.Code == "solution-project-unrecorded");
        Assert.Equal(appHost, unrecorded.Path);
    }

    /// <summary>A text solution file listing only one of two closed-folder projects reports the other as solution-project-unrecorded.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void TextSolutionFileParityReportsUnrecordedProject()
    {
        using var temp = TestCli.Temp("closed-test-solution-hardening");
        var model = TestModel(temp.Path);
        KernelProject(temp.Path);
        var billing = BillingProject(temp.Path);
        TextAt(
            temp.Path,
            "Microsoft Visual Studio Solution File, Format Version 12.00\n"
            + "Project(\"{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}\") = \"Demo.Kernel\", \"src\\Demo.Kernel\\Demo.Kernel.csproj\", \"{11111111-1111-1111-1111-111111111111}\"\n"
            + "EndProject\n",
            "apps", "api", "Demo.sln");

        var findings = RunClosed(model);

        var unrecorded = Assert.Single(findings, finding => finding.Code == "solution-project-unrecorded");
        Assert.Equal(billing, unrecorded.Path);
    }

    /// <summary>A solution declared in the project file but missing on disk reports solution-file-undeclared.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void MissingDeclaredSolutionReportsSolutionFileUndeclared()
    {
        using var temp = TestCli.Temp("closed-test-solution-hardening");
        var model = TestModel(temp.Path, solution: "apps/api/Demo.slnx");
        KernelProject(temp.Path);

        var findings = RunClosed(model);

        Assert.Contains(findings, finding => finding.Code == "solution-file-undeclared");
    }

    /// <summary>Two solution files in <c>apps/api/</c> report solution-file-undeclared.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void MultipleSolutionFilesReportSolutionFileUndeclared()
    {
        using var temp = TestCli.Temp("closed-test-solution-hardening");
        var model = TestModel(temp.Path);
        KernelProject(temp.Path);
        SolutionFile(temp.Path, "src/Demo.Kernel/Demo.Kernel.csproj");
        TextAt(temp.Path, "<Solution />\n", "apps", "api", "Other.slnx");

        var findings = RunClosed(model);

        Assert.Contains(findings, finding => finding.Code == "solution-file-undeclared");
    }

    /// <summary>With no solution file standing and none declared, closed-folder projects report no solution finding.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void NoSolutionFileReportsNoSolutionFinding()
    {
        using var temp = TestCli.Temp("closed-test-solution-hardening");
        var model = TestModel(temp.Path);
        KernelProject(temp.Path);
        BillingProject(temp.Path);

        var findings = RunClosed(model);

        Assert.DoesNotContain(findings, finding => finding.Code.StartsWith("solution-", StringComparison.Ordinal));
    }

    /// <summary>C# and F# projects outside every closed folder report drift on each project file.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ProjectsOutsideClosedFoldersReportDrift()
    {
        using var temp = TestCli.Temp("closed-test-solution-hardening");
        var model = TestModel(temp.Path);
        KernelProject(temp.Path);
        var probe = FileAt(temp.Path, "tools", "Probe", "Probe.csproj");
        var probeFs = FileAt(temp.Path, "tools", "ProbeFs", "ProbeFs.fsproj");

        var findings = RunClosed(model);

        Assert.Contains(findings, finding => finding.Code == "code-placement-drift" && finding.Path == probe);
        Assert.Contains(findings, finding => finding.Code == "code-placement-drift" && finding.Path == probeFs);
    }

    /// <summary>A project a workspace entry covers reports no drift for standing outside the closed folders.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void WorkspaceEntryCoversOutsideProject()
    {
        using var temp = TestCli.Temp("closed-test-solution-hardening");
        var model = TestModel(temp.Path, workspaceEntry: "{\"path\": \"tools/Probe\", \"reason\": \"Probe tools stand outside the solution folders.\", \"kind\": \"project\"}");
        KernelProject(temp.Path);
        var probe = FileAt(temp.Path, "tools", "Probe", "Probe.csproj");

        var findings = RunClosed(model);

        Assert.DoesNotContain(findings, finding => finding.Path == probe);
    }

    /// <summary>A test project under <c>apps/api/tests/</c> whose name is no closed test project name reports drift on the project.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void UnlistedTestProjectNameUnderTestsReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-solution-hardening");
        var model = TestModel(temp.Path);
        KernelProject(temp.Path);
        var random = FileAt(temp.Path, "apps", "api", "tests", "Demo.RandomTests", "Demo.RandomTests.csproj");

        var findings = RunClosed(model);

        Assert.Contains(findings, finding => finding.Code == "code-placement-drift"
            && finding.Path == random
            && finding.Message.Contains("sits outside the closed solution folders", StringComparison.Ordinal));
    }

    /// <summary>A SmokeTests project of the product under <c>apps/api/tests/</c>, listed in the solution file, reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void SmokeTestsProjectListedInSolutionPasses()
    {
        using var temp = TestCli.Temp("closed-test-solution-hardening");
        var model = TestModel(temp.Path);
        KernelProject(temp.Path);
        var smoke = FileAt(temp.Path, "apps", "api", "tests", "Demo.SmokeTests", "Demo.SmokeTests.csproj");
        SolutionFile(temp.Path, "src/Demo.Kernel/Demo.Kernel.csproj", "tests/Demo.SmokeTests/Demo.SmokeTests.csproj");

        var findings = RunClosed(model);

        Assert.DoesNotContain(findings, finding => finding.Path == smoke);
        Assert.DoesNotContain(findings, finding => finding.Code.StartsWith("solution-", StringComparison.Ordinal));
    }

    /// <summary>A project in <c>deploy/</c> that is neither the AppHost nor the ServiceDefaults project reports drift on the project.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void NonDeploymentProjectInDeployReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-solution-hardening");
        var model = TestModel(temp.Path);
        KernelProject(temp.Path);
        var worker = FileAt(temp.Path, "deploy", "Demo.Worker", "Demo.Worker.csproj");

        var findings = RunClosed(model);

        Assert.Contains(findings, finding => finding.Code == "code-placement-drift"
            && finding.Path == worker
            && finding.Message.Contains("'deploy/'", StringComparison.Ordinal));
    }

    /// <summary>A closed-folder project that compiles a file from outside its folder reports drift on the project.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void CompileIncludeOutsideFolderReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-solution-hardening");
        var model = TestModel(temp.Path);
        var kernel = TextAt(
            temp.Path,
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <ItemGroup>\n    <Compile Include=\"../Outside.cs\" />\n  </ItemGroup>\n</Project>\n",
            "apps", "api", "src", "Demo.Kernel", "Demo.Kernel.csproj");

        var findings = RunClosed(model);

        Assert.Contains(findings, finding => finding.Code == "code-placement-drift"
            && finding.Path == kernel
            && finding.Message.Contains("from outside its project folder", StringComparison.Ordinal));
    }

    /// <summary>A closed-folder project that removes a C# file of its folder from the compile reports drift on the project.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void CompileRemoveHidingCsFileReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-solution-hardening");
        var model = TestModel(temp.Path);
        var kernel = TextAt(
            temp.Path,
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <ItemGroup>\n    <Compile Remove=\"Domain/Hidden.cs\" />\n  </ItemGroup>\n</Project>\n",
            "apps", "api", "src", "Demo.Kernel", "Demo.Kernel.csproj");
        FileAt(temp.Path, "apps", "api", "src", "Demo.Kernel", "Domain", "Hidden.cs");

        var findings = RunClosed(model);

        Assert.Contains(findings, finding => finding.Code == "code-placement-drift"
            && finding.Path == kernel
            && finding.Message.Contains("removes compile item", StringComparison.Ordinal));
    }

    /// <summary>Runs the closed test folder check and keeps its findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The closed test folder findings.</returns>
    static List<Finding> RunClosedTest(ProjectModel model)
    {
        var findings = new List<Finding>();
        ClosedTestFolderChecks.Run(model, findings);

        return findings;
    }

    /// <summary>Runs the closed folder check and keeps its findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The closed folder findings.</returns>
    static List<Finding> RunClosed(ProjectModel model)
    {
        var findings = new List<Finding>();
        ClosedFolderChecks.Run(model, findings);

        return findings;
    }

    /// <summary>A model with the Demo product roots and the billing module, optionally declaring a solution file or one workspace entry.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="solution">The declared <c>stackConfig.dotnet.solution</c> path, or null.</param>
    /// <param name="workspaceEntry">One workspace entry as raw JSON, or null.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel TestModel(string root, string? solution = null, string? workspaceEntry = null)
    {
        var solutionField = solution is null ? "" : $"\"solution\": \"{solution}\", ";
        var workspaceField = workspaceEntry is null ? "" : $"\"workspace\": {{\"entries\": [{workspaceEntry}]}}, ";
        File.WriteAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            "{\"owners\": [\"demo-team\"], \"marks\": \"xml\", \"paths\": {\"testRoots\": [\"apps/api/tests\"]}, "
            + workspaceField
            + "\"stackConfig\": {\"dotnet\": {"
            + solutionField
            + "\"modules\": \"apps/api/src/Demo.Modules\", \"kernel\": \"apps/api/src/Demo.Kernel\", \"platform\": \"apps/api/src/Demo.Platform\", \"webapi\": \"apps/api/src/Demo.WebApi\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };
        model.Records.Add(Placed("module/billing", "billing", ".litespec/behavior/modules/billing", root));

        return model;
    }

    /// <summary>One module record with its folder.</summary>
    /// <param name="id">The record identifier.</param>
    /// <param name="module">The module name.</param>
    /// <param name="folder">The folder the record file sits in, relative to the consumer root.</param>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The record.</returns>
    static Record Placed(string id, string module, string folder, string root)
    {
        using var document = JsonDocument.Parse("{}");

        return new Record
        {
            Type = "module",
            Id = id,
            Folder = folder,
            Module = module,
            Title = id,
            File = Path.Combine(root, ".litespec", "record.md"),
            Line = 1,
            Raw = document.RootElement.Clone(),
        };
    }

    /// <summary>The Kernel project file of the fixture, written on disk.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The full path to the project file.</returns>
    static string KernelProject(string root) =>
        TextAt(root, "<Project Sdk=\"Microsoft.NET.Sdk\" />\n", "apps", "api", "src", "Demo.Kernel", "Demo.Kernel.csproj");

    /// <summary>The Billing module project file of the fixture, written on disk.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The full path to the project file.</returns>
    static string BillingProject(string root) =>
        TextAt(root, "<Project Sdk=\"Microsoft.NET.Sdk\" />\n", "apps", "api", "src", "Modules", "Demo.Billing", "Demo.Billing.csproj");

    /// <summary>A solution file in <c>apps/api/</c> listing the given project paths, written on disk.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="entries">The project paths listing, relative to <c>apps/api/</c>.</param>
    /// <returns>The full path to the solution file.</returns>
    static string SolutionFile(string root, params string[] entries)
    {
        var projects = string.Concat(entries.Select(entry => $"  <Project Path=\"{entry}\" />\n"));

        return TextAt(root, "<Solution>\n" + projects + "</Solution>\n", "apps", "api", "Demo.slnx");
    }

    /// <summary>One file under the fixture root, written on disk with minimal contents for its kind.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the fixture root.</param>
    /// <returns>The full path to the file.</returns>
    static string FileAt(string root, params string[] segments)
    {
        var file = Under(root, segments);
        var text = file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
            ? "namespace Fixture;\n\npublic sealed class Fixture\n{\n}\n"
            : file.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".fsproj", StringComparison.OrdinalIgnoreCase)
                ? "<Project Sdk=\"Microsoft.NET.Sdk\" />\n"
                : "id: fixture\n";

        return TextAt(root, text, segments);
    }

    /// <summary>One text file under the fixture root with the given contents.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="content">The file contents.</param>
    /// <param name="segments">The path segments under the fixture root.</param>
    /// <returns>The full path to the file.</returns>
    static string TextAt(string root, string content, params string[] segments)
    {
        var file = Under(root, segments);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);

        return file;
    }

    /// <summary>One folder under the fixture root, created on disk.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the fixture root.</param>
    /// <returns>The full path to the folder.</returns>
    static string FolderAt(string root, params string[] segments)
    {
        var folder = Under(root, segments);
        Directory.CreateDirectory(folder);

        return folder;
    }

    /// <summary>The full path under the fixture root the segments name.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the fixture root.</param>
    /// <returns>The full path.</returns>
    static string Under(string root, params string[] segments)
    {
        var parts = new List<string> { root };
        parts.AddRange(segments);

        return Path.Combine([.. parts]);
    }
}
