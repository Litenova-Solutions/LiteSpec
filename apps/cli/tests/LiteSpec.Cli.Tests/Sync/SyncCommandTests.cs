using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> writes the pure data the records determine.</summary>
public sealed class SyncCommandTests
{
    /// <summary>Sync writes each .NET file with the sync header and the record values, as sealed generated files in their relocated homes outside any Generated folder.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncWritesConfiguredDotnetFiles()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendGenerate(temp.Path, """
            sync:
            - kind: refusal-codes
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: permissions
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        var moduleFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending");
        var refusals = Path.Combine(moduleFolder, "Application", "Refusals", "LendingRefusalCodes.generated.cs");
        var permissions = Path.Combine(moduleFolder, "Application", "Security", "LendingPermissions.generated.cs");

        if (File.Exists(refusals))
        {
            File.Delete(refusals);
        }

        if (File.Exists(permissions))
        {
            File.Delete(permissions);
        }

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.True(File.Exists(refusals), "refusal codes file");
        Assert.True(File.Exists(permissions), "permissions file");
        Assert.False(File.Exists(Path.Combine(moduleFolder, "LendingRefusalCodes.cs")), "no plain-name file at the module root");
        Assert.False(File.Exists(Path.Combine(moduleFolder, "Application", "Refusals", "RefusalCodes.generated.cs")), "no unprefixed generated file");
        Assert.False(File.Exists(Path.Combine(moduleFolder, "Generated", "LendingRefusalCodes.generated.cs")), "no legacy Generated-folder generated file");

        var refusalText = File.ReadAllText(refusals);
        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", refusalText);
        Assert.DoesNotContain("litespec generate", refusalText);
        Assert.Contains("public static class LendingRefusalCodes", refusalText);
        Assert.Contains("public const string CopyNotAvailable = \"lending.copy-not-available\";", refusalText);
        Assert.Contains("The copy is on loan or on hold for another reader.", refusalText);

        var permissionText = File.ReadAllText(permissions);
        Assert.Contains("public static class LendingPermissions", permissionText);
        Assert.Contains("public const string BorrowCopy = \"permission/borrow-copy\";", permissionText);
        Assert.Contains("Application/Refusals/LendingRefusalCodes.generated.cs", result.Stdout);
    }

    /// <summary>Sync deletes the matching old generated file on its first run and names it in the output.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncDeletesReplacedGeneratedFiles()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendGenerate(temp.Path, """
            sync:
            - kind: refusal-codes
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        var moduleFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending");
        var folder = Path.Combine(moduleFolder, "Generated");
        Directory.CreateDirectory(folder);
        var old = Path.Combine(folder, "LendingRefusalCodes.generated.cs");
        File.WriteAllText(old, "// stale generated file\n");
        var legacyUnprefixed = Path.Combine(moduleFolder, "Application", "Refusals", "RefusalCodes.generated.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(legacyUnprefixed)!);
        File.WriteAllText(legacyUnprefixed, "// stale generated file\n");
        var current = Path.Combine(moduleFolder, "Application", "Refusals", "LendingRefusalCodes.generated.cs");

        if (File.Exists(current))
        {
            File.Delete(current);
        }

        var drifted = TestCli.Run("sync", "--root", temp.Path, "--check");
        Assert.Equal(1, drifted.Status);
        Assert.Contains("Generated/LendingRefusalCodes.generated.cs", drifted.Stdout);
        Assert.Contains("Application/Refusals/LendingRefusalCodes.generated.cs", drifted.Stdout);
        Assert.True(File.Exists(old));

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);
        Assert.True(File.Exists(current), "synced file");
        Assert.False(File.Exists(old), "replaced file is deleted");
        Assert.False(File.Exists(legacyUnprefixed), "unprefixed replaced file is deleted");
        Assert.Contains("public const string CopyNotAvailable", File.ReadAllText(current));
        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path, "--check").Status);
    }

    /// <summary>Sync writes no file into a phantom test folder that no project file anchors when a real test project file exists beside it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncSkipsPhantomTestFolderWhenProjectFilesExist()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendGenerate(temp.Path, """
            sync:
            - kind: refusal-codes
              stack: dotnet
              path: apps/api/tests/Library.Billing.UnitTests/Calculations
              namespace: Library.Billing.UnitTests.Calculations
            """);
        var phantomFolder = Path.Combine(temp.Path, "apps", "api", "tests", "Library.Billing.UnitTests");
        Assert.False(Directory.Exists(phantomFolder), "precondition: no phantom test folder stands on disk");

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.False(Directory.Exists(phantomFolder), "no phantom test folder is invented");
    }

    /// <summary>Sync writes no file into a phantom module folder that no project file anchors when a real module project file exists beside it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncSkipsPhantomModuleFolderWhenProjectFilesExist()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendGenerate(temp.Path, """
            sync:
            - kind: refusal-codes
              stack: dotnet
              path: apps/api/src/Modules/Library.Billing
              namespace: Library.Billing.{Module}
            """);
        var moduleFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending");
        File.WriteAllText(Path.Combine(moduleFolder, "Library.Lending.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\" />\n");
        var phantomFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Billing");
        Assert.False(Directory.Exists(phantomFolder), "precondition: no phantom module folder stands on disk");

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.False(Directory.Exists(phantomFolder), "no phantom module folder is invented");
    }

    /// <summary>Sync deletes an orphan generated file in a retired subfolder the current plan no longer writes into, and prunes the empty folder afterward.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncDeletesOrphanGeneratedFilesInRetiredFoldersAndPrunesThem()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendGenerate(temp.Path, """
            sync:
            - kind: refusal-codes
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        var moduleFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending");
        var retiredFolder = Path.Combine(moduleFolder, "Retired");
        var orphanFolder = Path.Combine(retiredFolder, "OldGenerated");
        Directory.CreateDirectory(orphanFolder);
        var orphan = Path.Combine(orphanFolder, "Orphan.generated.cs");
        File.WriteAllText(orphan, "// Written by litespec sync from the records. Edit the records, then run litespec sync.\n// stale generated file\n");
        var syncedRefusals = Path.Combine(moduleFolder, "Application", "Refusals", "LendingRefusalCodes.generated.cs");

        if (File.Exists(syncedRefusals))
        {
            File.Delete(syncedRefusals);
        }

        var drifted = TestCli.Run("sync", "--root", temp.Path, "--check");
        Assert.Equal(1, drifted.Status);
        Assert.Contains("Orphan.generated.cs", drifted.Stdout);
        Assert.True(File.Exists(orphan), "check mode deletes nothing");
        Assert.True(Directory.Exists(orphanFolder), "check mode prunes nothing");

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        Assert.False(File.Exists(orphan), "the orphan generated file is deleted");
        Assert.False(Directory.Exists(orphanFolder), "the empty retired subfolder is pruned");
        Assert.False(Directory.Exists(retiredFolder), "the empty retired folder is pruned");
        Assert.True(Directory.Exists(moduleFolder), "the module folder itself is kept");
        Assert.True(File.Exists(syncedRefusals), "the synced file is written");
        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path, "--check").Status);
    }

    /// <summary>Sync resolves the withheld tests target to the existing withheld project folder on disk instead of inventing a second folder beside it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncResolvesWithheldTestsToTheExistingWithheldProjectFolder()
    {
        using var temp = ModelFixture.Prepare("small");
        var withheldRoot = Path.Combine(temp.Path, ".litespec", "proof", "withheld");
        var withheldProject = Path.Combine(withheldRoot, "Library.Withheld.Tests");
        Directory.CreateDirectory(withheldProject);
        File.WriteAllText(Path.Combine(withheldProject, "Library.Withheld.Tests.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\" />\n");
        File.WriteAllText(
            Path.Combine(withheldRoot, "late-fee-cases.yaml"),
            "cases:\n- cites: rule/loan.late-fee-totals\n  days: 3\n  fee: 1.5\n");

        var config = ConsumerConfig.Load(temp.Path);
        var model = ModelBuilder.Build(config);

        var withheldTarget = Assert.Single(SyncPlan.DeriveTargets(model), target => target.Kind == "withheld-tests");
        Assert.Equal(".litespec/proof/withheld/Library.Withheld.Tests", withheldTarget.Path);

        var plan = SyncPlan.Build(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "withheld-tests", SkipDeletions: true));

        Assert.Empty(plan.Errors);
        var files = plan.Files
            .Where(file => file.AbsolutePath.Contains("withheld", StringComparison.OrdinalIgnoreCase))
            .ToList();
        Assert.NotEmpty(files);
        Assert.All(files, file => Assert.Contains("Library.Withheld.Tests", file.AbsolutePath));
        Assert.All(files, file => Assert.Contains("namespace Library.Withheld.Tests;", file.Content));
        Assert.DoesNotContain(
            plan.Files,
            file => file.AbsolutePath.Contains("Library.WithheldTests" + Path.DirectorySeparatorChar, StringComparison.Ordinal));
    }

    /// <summary>Sync schedules every generated file in legacy withheld tests folders beside the resolved project, at the consumer root, and under the test area for deletion, while keeping hand-written files and every file of the resolved project.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanSweepsLegacyWithheldTestsFoldersOutsideTheResolvedProject()
    {
        using var temp = ModelFixture.Prepare("small");
        var withheldRoot = Path.Combine(temp.Path, ".litespec", "proof", "withheld");
        var resolvedProject = Path.Combine(withheldRoot, "Library.Withheld.Tests");
        Directory.CreateDirectory(resolvedProject);
        File.WriteAllText(Path.Combine(resolvedProject, "Library.Withheld.Tests.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\" />\n");
        File.WriteAllText(
            Path.Combine(withheldRoot, "late-fee-cases.yaml"),
            "cases:\n- cites: rule/loan.late-fee-totals\n  days: 3\n  fee: 1.5\n");

        var legacySiblingFile = Path.Combine(withheldRoot, "Library.WithheldTests", "Platform", "OldWithheldRows.generated.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(legacySiblingFile)!);
        File.WriteAllText(legacySiblingFile, "// Written by litespec sync from the records. Edit the records, then run litespec sync.\n");
        var handWrittenFile = Path.Combine(withheldRoot, "Library.WithheldTests", "Platform", "HandWritten.cs");
        File.WriteAllText(handWrittenFile, "public sealed class HandWritten\n{\n}\n");

        var legacyAtRootFile = Path.Combine(temp.Path, "Library.WithheldTests", "Platform", "RootOldWithheldRows.generated.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(legacyAtRootFile)!);
        File.WriteAllText(legacyAtRootFile, "// Written by litespec sync from the records. Edit the records, then run litespec sync.\n");

        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var plan = SyncPlan.Build(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "withheld-tests"));

        Assert.Contains(
            plan.Deletions,
            deletion => deletion.AbsolutePath == Path.GetFullPath(legacySiblingFile));
        Assert.Contains(
            plan.Deletions,
            deletion => deletion.AbsolutePath == Path.GetFullPath(legacyAtRootFile));
        Assert.DoesNotContain(
            plan.Deletions,
            deletion => deletion.AbsolutePath == Path.GetFullPath(handWrittenFile));
        Assert.DoesNotContain(
            plan.Deletions,
            deletion => deletion.AbsolutePath.StartsWith(Path.GetFullPath(resolvedProject), StringComparison.Ordinal));
        Assert.All(
            plan.Files.Where(file => file.AbsolutePath.Contains("withheld", StringComparison.OrdinalIgnoreCase)),
            file => Assert.Contains("Library.Withheld.Tests", file.AbsolutePath, StringComparison.Ordinal));
    }

    /// <summary>Sync --check exits 1 listing the drifted file, and a resync clears it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncCheckReportsDriftAndResyncClearsIt()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendGenerate(temp.Path, """
            sync:
            - kind: refusal-codes
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var file = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Refusals", "LendingRefusalCodes.generated.cs");
        File.Delete(file);

        var drifted = TestCli.Run("sync", "--root", temp.Path, "--check");
        Assert.Equal(1, drifted.Status);
        Assert.Contains("Application/Refusals/LendingRefusalCodes.generated.cs", drifted.Stdout);
        Assert.Contains("1 files would change.", drifted.Stdout);
        Assert.False(File.Exists(file));

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);
        Assert.True(File.Exists(file));
        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path, "--check").Status);
    }

    /// <summary>The sync plan renders no closed-sets file for a project with no closed-set entries.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncWritesNothingWhenNoEntriesExist()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        var plan = SyncPlan.Build(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "closed-sets", SkipDeletions: true));

        Assert.Empty(plan.Errors);
        Assert.Empty(plan.Files);
        Assert.Empty(plan.Deletions);
    }

    /// <summary>Sync deletes every legacy generated file in a module or Contracts Generated folder and prunes the emptied folders, while the relocated files stand in their new homes.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncDeletesLegacyGeneratedFolderFilesAndPrunesTheEmptyFolders()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendGenerate(temp.Path, """
            sync:
            - kind: refusal-codes
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: permissions
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        var moduleFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending");
        var generatedFolder = Path.Combine(moduleFolder, "Generated");
        Directory.CreateDirectory(generatedFolder);
        var legacyRefusals = Path.Combine(generatedFolder, "LendingRefusalCodes.generated.cs");
        var legacyPermissions = Path.Combine(generatedFolder, "LendingPermissions.generated.cs");
        File.WriteAllText(legacyRefusals, "// stale generated file\n");
        File.WriteAllText(legacyPermissions, "// stale generated file\n");
        var contractsGenerated = Path.Combine(moduleFolder + ".Contracts", "Generated");
        Directory.CreateDirectory(contractsGenerated);
        var legacyTypedIds = Path.Combine(contractsGenerated, "TypedIds.generated.cs");
        File.WriteAllText(legacyTypedIds, "// stale generated file\n");

        var drifted = TestCli.Run("sync", "--root", temp.Path, "--check");
        Assert.Equal(1, drifted.Status);
        Assert.Contains("Generated/LendingRefusalCodes.generated.cs", drifted.Stdout);
        Assert.Contains("Generated/TypedIds.generated.cs", drifted.Stdout);
        Assert.True(File.Exists(legacyRefusals), "check mode deletes nothing");
        Assert.True(Directory.Exists(generatedFolder), "check mode prunes nothing");

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        Assert.False(File.Exists(legacyRefusals), "the legacy refusal codes file is deleted");
        Assert.False(File.Exists(legacyPermissions), "the legacy permissions file is deleted");
        Assert.False(File.Exists(legacyTypedIds), "the legacy grouped typed identifiers file is deleted");
        Assert.False(Directory.Exists(generatedFolder), "the empty module Generated folder is pruned");
        Assert.False(Directory.Exists(contractsGenerated), "the empty Contracts Generated folder is pruned");
        Assert.True(File.Exists(Path.Combine(moduleFolder, "Application", "Refusals", "LendingRefusalCodes.generated.cs")), "refusal codes stand in their new home");
        Assert.True(File.Exists(Path.Combine(moduleFolder, "Application", "Security", "LendingPermissions.generated.cs")), "permissions stand in their new home");
        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path, "--check").Status);
    }

    /// <summary>The sync plan schedules every legacy Generated folder file and the legacy projector file for deletion even under a kind filter, and never schedules a produced file in its new home.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanSchedulesLegacyGeneratedAndProjectorDeletionsUnderAKindFilter()
    {
        using var temp = ModelFixture.Prepare("small");
        var moduleFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending");
        var legacyRefusals = Path.Combine(moduleFolder, "Generated", "LendingRefusalCodes.generated.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(legacyRefusals)!);
        File.WriteAllText(legacyRefusals, "// stale generated file\n");
        var legacyProjector = Path.Combine(moduleFolder, "ReadModels", "ReimbursedLoans", "ReimbursedLoanProjector.generated.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(legacyProjector)!);
        File.WriteAllText(legacyProjector, "// stale generated file\n");
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-models"));

        Assert.Empty(plan.Errors);
        Assert.Contains(plan.Deletions, deletion => deletion.AbsolutePath == Path.GetFullPath(legacyRefusals));
        Assert.Contains(plan.Deletions, deletion => deletion.AbsolutePath == Path.GetFullPath(legacyProjector));
        Assert.All(plan.Deletions, deletion =>
            Assert.DoesNotContain(plan.Files, file => file.AbsolutePath == deletion.AbsolutePath));
    }

    /// <summary>Sync writes nothing and names each invalid file when a record file does not parse.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncRefusesWhenARecordFileDoesNotParse()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendGenerate(temp.Path, """
            sync:
            - kind: refusal-codes
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "broken.yaml"),
            "type: rule\nid: rule/lending.broken\nmeaning: The statuses, each with the day it applies from: registered or exempt\n");

        var refusals = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Refusals", "LendingRefusalCodes.generated.cs");

        if (File.Exists(refusals))
        {
            File.Delete(refusals);
        }

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(2, result.Status);
        Assert.Contains("broken.yaml", result.Output, StringComparison.Ordinal);
        Assert.False(File.Exists(refusals));
    }

    /// <summary>Sync writes the TypeScript tables beside the client of each frontend that names one.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncWritesFrontendClientFiles()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendGenerate(temp.Path, """
            sync:
            - kind: refusal-codes
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        ReplaceFrontends(temp.Path);
        WriteScreen(temp.Path);

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        var folder = Path.Combine(temp.Path, "packages", "api", "src", "litespec");
        var refusals = Path.Combine(folder, "refusals.ts");
        var permissions = Path.Combine(folder, "permissions.ts");
        var capabilities = Path.Combine(folder, "capabilities.generated.ts");
        Assert.True(File.Exists(refusals), "refusals file");
        Assert.True(File.Exists(permissions), "permissions file");
        Assert.True(File.Exists(capabilities), "capabilities file");

        var refusalText = File.ReadAllText(refusals);
        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", refusalText);
        Assert.Contains("\"lending.copy-not-available\",", refusalText);
        Assert.Contains("export type RefusalCode = (typeof refusals)[number];", refusalText);

        var permissionText = File.ReadAllText(permissions);
        Assert.Contains("LendingBorrowCopy: \"permission/borrow-copy\",", permissionText);
        Assert.Contains("export type PermissionId = (typeof permissions)[keyof typeof permissions];", permissionText);

        var capabilityText = File.ReadAllText(capabilities);
        Assert.Contains("import type { PermissionId } from \"./permissions\";", capabilityText);
        Assert.Contains("\"/loans\": [\"permission/read-loans\"],", capabilityText);
    }

    /// <summary>Sync writes the default page template of each screen's archetype beside it, and a screen with no archetype gets the page frame.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncWritesTheDefaultTemplateOfEachScreen()
    {
        using var temp = ModelFixture.Prepare("small");
        ReplaceFrontends(temp.Path);
        MakeBrowserEntryPoint(temp.Path);
        WriteScreen(temp.Path);
        WriteAuthScreen(temp.Path);

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var barrel = File.ReadAllText(ScreenContractsFile(temp.Path));
        Assert.Contains("\"screen/library-app.sign-in\": libraryAppSignInContract,", barrel);
        var signIn = File.ReadAllText(ScreenModuleFile(temp.Path, "sign-in"));
        Assert.Contains("  archetype: \"auth\",\n  template: \"AuthPage\",\n", signIn, StringComparison.Ordinal);
        var loanList = File.ReadAllText(ScreenModuleFile(temp.Path, "loan-list"));
        Assert.Contains("  archetype: \"\",\n  template: \"PageFrame\",\n", loanList, StringComparison.Ordinal);
    }

    /// <summary>An id field the route names by its aggregate's parameter is route-bound, and the other field the caller sets is not.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RouteBindsTheIdFieldOfTheAggregateItsParameterNames()
    {
        using var temp = ModelFixture.Prepare("small");
        ReplaceFrontends(temp.Path);
        MakeBrowserEntryPoint(temp.Path);
        WriteFormScreen(temp.Path, "/loans/{loanId}/extend", "use-case/lending.extend-loan");

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var text = File.ReadAllText(ScreenModuleFile(temp.Path, "form-screen"));
        Assert.Contains("{ name: \"loanId\", kind: \"id\", required: true, identifies: \"aggregate/lending.loan\", fromRoute: \"loanId\" },", text);
        Assert.Contains("{ name: \"days\", kind: \"integer\", required: true },", text);
    }

    /// <summary>A route with no parameter named after the aggregate binds no field.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RouteWithNoParameterForTheAggregateBindsNoField()
    {
        using var temp = ModelFixture.Prepare("small");
        ReplaceFrontends(temp.Path);
        MakeBrowserEntryPoint(temp.Path);
        WriteFormScreen(temp.Path, "/loans/extend", "use-case/lending.extend-loan");

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var text = File.ReadAllText(ScreenModuleFile(temp.Path, "form-screen"));
        Assert.Contains("{ name: \"loanId\", kind: \"id\", required: true, identifies: \"aggregate/lending.loan\" },", text);
        Assert.DoesNotContain("fromRoute", text);
    }

    /// <summary>A route parameter that names one aggregate does not bind an id field that identifies another.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RouteBindsNoIdFieldOfAnotherAggregate()
    {
        using var temp = ModelFixture.Prepare("small");
        ReplaceFrontends(temp.Path);
        MakeBrowserEntryPoint(temp.Path);
        WriteFormScreen(temp.Path, "/loans/{loanId}/borrow", "use-case/lending.borrow-copy");

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var text = File.ReadAllText(ScreenModuleFile(temp.Path, "form-screen"));
        Assert.Contains("{ name: \"copyId\", kind: \"id\", required: true, identifies: \"aggregate/lending.copy\" },", text);
        Assert.DoesNotContain("fromRoute", text);
    }

    /// <summary>A command with two id fields that identify one aggregate binds neither, since the route cannot tell which one it names.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RouteBindsNeitherOfTwoIdFieldsOfOneAggregate()
    {
        using var temp = ModelFixture.Prepare("small");
        ReplaceFrontends(temp.Path);
        MakeBrowserEntryPoint(temp.Path);
        WriteCompareLoans(temp.Path);
        WriteFormScreen(temp.Path, "/loans/{loanId}/compare", "use-case/lending.compare-loans");

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var text = File.ReadAllText(ScreenModuleFile(temp.Path, "form-screen"));
        Assert.Contains("{ name: \"loanId\", kind: \"id\", required: true, identifies: \"aggregate/lending.loan\" },", text);
        Assert.Contains("{ name: \"otherLoanId\", kind: \"id\", required: true, identifies: \"aggregate/lending.loan\" },", text);
        Assert.DoesNotContain("fromRoute", text);
    }

    /// <summary>Sync --check exits 1 naming the contract file when a template line names another template than the UI Registry maps, and a resync clears it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncCheckReportsAStaleTemplateLine()
    {
        using var temp = ModelFixture.Prepare("small");
        ReplaceFrontends(temp.Path);
        MakeBrowserEntryPoint(temp.Path);
        WriteAuthScreen(temp.Path);
        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var file = ScreenModuleFile(temp.Path, "sign-in");
        var text = File.ReadAllText(file);
        Assert.Contains("  template: \"AuthPage\",", text, StringComparison.Ordinal);
        File.WriteAllText(file, text.Replace("template: \"AuthPage\"", "template: \"DetailPage\"", StringComparison.Ordinal));

        var drifted = TestCli.Run("sync", "--root", temp.Path, "--check");
        Assert.Equal(1, drifted.Status);
        Assert.Contains("library-app-sign-in.generated.ts", drifted.Stdout);

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);
        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path, "--check").Status);
    }

    /// <summary>The generated screen contract file of the web frontend the fixture declares.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <returns>The absolute path of the file.</returns>
    internal static string ScreenContractsFile(string root) =>
        Path.Combine(root, "apps", "web", "src", "lib", "app", "screen-contracts.generated.ts");

    /// <summary>The generated per-screen contract module file of one screen of the web frontend the fixture declares, holding that screen's contract object.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="screen">The screen name after the library-app prefix, such as sign-in.</param>
    /// <returns>The absolute path of the file.</returns>
    internal static string ScreenModuleFile(string root, string screen) =>
        Path.Combine(root, "apps", "web", "src", "lib", "app", "screen-contracts", $"library-app-{screen}.generated.ts");

    /// <summary>Makes the fixture entry point a browser entry point, so the web frontend serves its screens and writes their contract.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    internal static void MakeBrowserEntryPoint(string root)
    {
        var file = Path.Combine(root, ".litespec", "behavior", "entry-points", "library-app", "entry-point.yaml");
        File.WriteAllText(file, File.ReadAllText(file).Replace("  kind: api", "  kind: browser", StringComparison.Ordinal));
    }

    /// <summary>Writes a sign-in screen with the auth archetype and no offered use case.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    internal static void WriteAuthScreen(string root)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "entry-points", "library-app", "screens", "sign-in");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "sign-in.yaml"),
            """
            type: screen
            id: screen/library-app.sign-in
            title: Sign In
            summary: A reader signs in to the library.
            route: /sign-in
            archetype: auth
            """);
    }

    /// <summary>Appends a generate block to the fixture project file.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="yaml">The generate block YAML.</param>
    internal static void AppendGenerate(string root, string yaml) =>
        File.AppendAllText(Path.Combine(root, ".litespec", "project.yaml"), "\n" + yaml + "\n");

    /// <summary>Replaces the fixture frontends line with the web frontend the client tables need.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    internal static void ReplaceFrontends(string root)
    {
        var project = Path.Combine(root, ".litespec", "project.yaml");
        File.WriteAllText(
            project,
            File.ReadAllText(project).Replace(
                "frontends: []",
                """
                frontends:
                - name: web
                  path: apps/web
                  platform: svelte
                  client:
                    contract: packages/api/openapi.json
                    generated: packages/api/src/generated
                """,
                StringComparison.Ordinal));
    }

    /// <summary>Writes a form screen at a route that offers one use case.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="route">The screen route.</param>
    /// <param name="useCase">The use case the screen offers.</param>
    internal static void WriteFormScreen(string root, string route, string useCase)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "entry-points", "library-app", "screens", "form-screen");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "form-screen.yaml"),
            $"""
            type: screen
            id: screen/library-app.form-screen
            title: Form Screen
            summary: A reader submits one form.
            route: {route}
            archetype: form
            offers:
            - {useCase}
            """);
    }

    /// <summary>Writes a command that takes two loan identifiers, so the route cannot tell which one it names.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    internal static void WriteCompareLoans(string root)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "compare-loans");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "compare-loans.yaml"),
            """
            type: use-case
            id: use-case/lending.compare-loans
            title: Compare loans
            summary: A reader compares two of their loans.
            kind: command
            access:
              grant: permission/borrow-copy
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: loanId
              meaning: The loan the reader compares.
              type: id
              identifies: aggregate/lending.loan
              required: true
              origin: caller
              classification: internal
            - name: otherLoanId
              meaning: The loan the reader compares it with.
              type: id
              identifies: aggregate/lending.loan
              required: true
              origin: caller
              classification: internal
            idempotency:
              mode: none
              reason: Each call only reads the two loans.
            audit:
              exemptBecause: Comparing loans changes nothing.
            """);
    }

    /// <summary>Writes a screen offering the list-loans use case, so the capabilities table has one route.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    internal static void WriteScreen(string root)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "entry-points", "library-app", "screens", "loan-list");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "loan-list.yaml"),
            """
            type: screen
            id: screen/library-app.loan-list
            title: Loan List
            summary: A reader sees their loans with the latest state of each.
            route: /loans
            offers:
            - use-case/lending.list-loans
            """);
    }

    /// <summary>Writes one loan query record into the prepared fixture copy.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="name">The query name after the prefix, such as read-loan.</param>
    /// <param name="yaml">The query record YAML.</param>
    internal static void WriteQueryRecord(string root, string name, string yaml)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, $"{name}.yaml"), yaml);
    }

    /// <summary>Writes one screen record at a route that offers use cases in the given order.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="name">The screen name after the prefix, such as loan-review.</param>
    /// <param name="route">The screen route.</param>
    /// <param name="archetype">The screen archetype.</param>
    /// <param name="offers">The offered use-case identifiers, in record order.</param>
    /// <param name="extra">Extra record YAML after the offers, such as declared modes.</param>
    internal static void WriteScreenRecord(string root, string name, string route, string archetype, string[] offers, string? extra = null)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "entry-points", "library-app", "screens", name);
        Directory.CreateDirectory(folder);
        var yaml = "type: screen\n"
            + $"id: screen/library-app.{name}\n"
            + "title: Test Screen\n"
            + "summary: A reader uses the test screen.\n"
            + $"route: {route}\n"
            + $"archetype: {archetype}\n"
            + "offers:\n"
            + string.Concat(offers.Select(offer => $"- {offer}\n"))
            + (extra is null ? "" : extra.EndsWith('\n') ? extra : extra + "\n");
        File.WriteAllText(Path.Combine(folder, $"{name}.yaml"), yaml);
    }
}
