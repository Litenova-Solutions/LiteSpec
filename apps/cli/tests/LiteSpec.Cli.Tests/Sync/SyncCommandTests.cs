using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> writes the pure data the records determine.</summary>
public sealed class SyncCommandTests
{
    /// <summary>Sync writes each configured .NET file with the sync header and the record values, under plain names.</summary>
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

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        var refusals = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "LendingRefusalCodes.cs");
        var permissions = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "LendingPermissions.cs");
        Assert.True(File.Exists(refusals), "refusal codes file");
        Assert.True(File.Exists(permissions), "permissions file");
        Assert.False(File.Exists(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "LendingRefusalCodes.generated.cs")), "no generated suffix file");

        var refusalText = File.ReadAllText(refusals);
        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", refusalText);
        Assert.DoesNotContain("litespec generate", refusalText);
        Assert.Contains("public static class LendingRefusalCodes", refusalText);
        Assert.Contains("public const string CopyNotAvailable = \"lending.copy-not-available\";", refusalText);
        Assert.Contains("The copy is on loan or on hold for another reader.", refusalText);

        var permissionText = File.ReadAllText(permissions);
        Assert.Contains("public static class LendingPermissions", permissionText);
        Assert.Contains("public const string BorrowCopy = \"permission/borrow-copy\";", permissionText);
        Assert.Contains("LendingRefusalCodes.cs", result.Stdout);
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
        var folder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending");
        Directory.CreateDirectory(folder);
        var old = Path.Combine(folder, "LendingRefusalCodes.generated.cs");
        File.WriteAllText(old, "// stale generated file\n");

        var drifted = TestCli.Run("sync", "--root", temp.Path, "--check");
        Assert.Equal(1, drifted.Status);
        Assert.Contains("LendingRefusalCodes.generated.cs", drifted.Stdout);
        Assert.Contains("LendingRefusalCodes.cs", drifted.Stdout);
        Assert.True(File.Exists(old));

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var current = Path.Combine(folder, "LendingRefusalCodes.cs");
        Assert.True(File.Exists(current), "synced file");
        Assert.False(File.Exists(old), "replaced file is deleted");
        Assert.Contains("public const string CopyNotAvailable", File.ReadAllText(current));
        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path, "--check").Status);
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

        var file = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "LendingRefusalCodes.cs");
        File.Delete(file);

        var drifted = TestCli.Run("sync", "--root", temp.Path, "--check");
        Assert.Equal(1, drifted.Status);
        Assert.Contains("LendingRefusalCodes.cs", drifted.Stdout);
        Assert.Contains("1 files would change.", drifted.Stdout);
        Assert.False(File.Exists(file));

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);
        Assert.True(File.Exists(file));
        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path, "--check").Status);
    }

    /// <summary>Sync writes nothing for a module with no entries, and exits 0 with no files.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncWritesNothingWhenNoEntriesExist()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendGenerate(temp.Path, """
            sync:
            - kind: closed-sets
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("0 files rewritten.", result.Stdout);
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

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(2, result.Status);
        Assert.Contains("broken.yaml", result.Output, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "LendingRefusalCodes.cs")));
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
        var capabilities = Path.Combine(folder, "capabilities.ts");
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

        var text = File.ReadAllText(ScreenContractsFile(temp.Path));
        Assert.Contains("    archetype: \"auth\",\n    template: \"AuthPage\",\n", text, StringComparison.Ordinal);
        Assert.Contains("    archetype: \"\",\n    template: \"PageFrame\",\n", text, StringComparison.Ordinal);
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

        var text = File.ReadAllText(ScreenContractsFile(temp.Path));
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

        var text = File.ReadAllText(ScreenContractsFile(temp.Path));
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

        var text = File.ReadAllText(ScreenContractsFile(temp.Path));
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

        var text = File.ReadAllText(ScreenContractsFile(temp.Path));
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

        var file = ScreenContractsFile(temp.Path);
        File.WriteAllText(file, File.ReadAllText(file).Replace("template: \"AuthPage\"", "template: \"DetailPage\"", StringComparison.Ordinal));

        var drifted = TestCli.Run("sync", "--root", temp.Path, "--check");
        Assert.Equal(1, drifted.Status);
        Assert.Contains("screen-contracts.generated.ts", drifted.Stdout);

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);
        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path, "--check").Status);
    }

    /// <summary>The generated screen contract file of the web frontend the fixture declares.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <returns>The absolute path of the file.</returns>
    static string ScreenContractsFile(string root) =>
        Path.Combine(root, "apps", "web", "src", "lib", "app", "screen-contracts.generated.ts");

    /// <summary>Makes the fixture entry point a browser entry point, so the web frontend serves its screens and writes their contract.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    static void MakeBrowserEntryPoint(string root)
    {
        var file = Path.Combine(root, ".litespec", "behavior", "entry-points", "library-app", "entry-point.yaml");
        File.WriteAllText(file, File.ReadAllText(file).Replace("  kind: api", "  kind: browser", StringComparison.Ordinal));
    }

    /// <summary>Writes a sign-in screen with the auth archetype and no offered use case.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    static void WriteAuthScreen(string root)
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

    /// <summary>
    ///     The capabilities table holds permission ids only: a self() grant reads through to its
    ///     permission, and a signed-in grant names none.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncCapabilitiesHoldPermissionIdsOnly()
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
        var useCases = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates");
        ReplaceGrant(Path.Combine(useCases, "holds", "use-cases", "cancel-hold", "cancel-hold.yaml"), "permission/place-hold", "self(permission/place-hold)");
        ReplaceGrant(Path.Combine(useCases, "copies", "use-cases", "register-copy", "register-copy.yaml"), "permission/manage-copies", "signed-in");
        var folder = Path.Combine(temp.Path, ".litespec", "behavior", "entry-points", "library-app", "screens", "hold-list");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "hold-list.yaml"),
            """
            type: screen
            id: screen/library-app.hold-list
            title: Hold List
            summary: A reader sees their holds and cancels one.
            route: /holds
            offers:
            - use-case/lending.cancel-hold
            - use-case/lending.register-copy
            """);

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        var capabilityText = File.ReadAllText(Path.Combine(temp.Path, "packages", "api", "src", "litespec", "capabilities.ts"));
        Assert.Contains("\"/holds\": [\"permission/place-hold\"],", capabilityText);
        Assert.DoesNotContain("self(", capabilityText);
        Assert.DoesNotContain("signed-in", capabilityText);

        static void ReplaceGrant(string file, string from, string to)
        {
            var text = File.ReadAllText(file);
            Assert.Contains($"grant: {from}", text);
            File.WriteAllText(file, text.Replace($"grant: {from}", $"grant: {to}", StringComparison.Ordinal));
        }
    }

    /// <summary>Sync writes one event decision file per module with the decisions the records state.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncWritesEventDecisions()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendGenerate(temp.Path, """
            sync:
            - kind: event-decisions
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        var file = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "LendingEventDecisions.cs");
        Assert.True(File.Exists(file), "event decisions file");

        var text = File.ReadAllText(file);
        Assert.Contains("public static class LendingEventDecisions", text);
        Assert.Contains("public const string LoanLoanBorrowed = \"ignored\";", text);
        Assert.Contains("[\"domain-event/loan.loan-borrowed\"] = LoanLoanBorrowed,", text);
    }

    /// <summary>Sync writes one closed set file per home with a nested class per set.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncWritesClosedSets()
    {
        using var temp = ModelFixture.Prepare("small");
        var folder = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "rule-tables", "loan-kind");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "loan-kind.yaml"),
            """
            type: rule-table
            id: rule-table/lending.loan-kind
            title: Loan Kind
            summary: The kinds of loan the library lends.
            choices:
            - standard
            - reference-only
            rows:
            - value: standard
              key: standard-2026
              effectiveFrom: 2026-01-01
              source: decision/0001-loan-period
            """);
        AppendGenerate(temp.Path, """
            sync:
            - kind: closed-sets
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        var file = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "LendingClosedSets.cs");
        Assert.True(File.Exists(file), "closed sets file");

        var text = File.ReadAllText(file);
        Assert.Contains("public static class LendingClosedSets", text);
        Assert.Contains("public static class LoanKind", text);
        Assert.Contains("public const string Standard = \"standard\";", text);
        Assert.Contains("public const string ReferenceOnly = \"reference-only\";", text);
    }

    /// <summary>Sync writes nothing and exits 1 naming each invalid target.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncFailsOnAnInvalidTarget()
    {
        using var temp = ModelFixture.Prepare("small");
        var modules = Path.Combine(temp.Path, "apps", "api", "src", "Modules");

        if (Directory.Exists(modules))
        {
            Directory.Delete(modules, recursive: true);
        }

        AppendGenerate(temp.Path, """
            sync:
            - kind: unknown-kind
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(1, result.Status);
        Assert.Contains("Sync target kind 'unknown-kind' is unknown", result.Stderr, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(temp.Path, "apps", "api", "src", "Modules")));
    }

    /// <summary>Sync skips a svelte target: the frontend clients own the TypeScript tables now.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncSkipsSvelteTargets()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendGenerate(temp.Path, """
            sync:
            - kind: refusal-codes
              stack: svelte
              path: apps/web/src/generated
            """);

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("0 files rewritten.", result.Stdout);
        Assert.False(Directory.Exists(Path.Combine(temp.Path, "apps", "web")));
    }

    /// <summary>Sync --help prints the usage text, and an unknown option is a usage error.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncHelpAndUsageErrors()
    {
        using var temp = ModelFixture.Prepare("small");

        var help = TestCli.Run("sync", "--help");
        Assert.Equal(0, help.Status);
        Assert.Contains("litespec sync", help.Stdout, StringComparison.Ordinal);

        var unknown = TestCli.Run("sync", "--root", temp.Path, "--bogus");
        Assert.Equal(2, unknown.Status);
    }

    /// <summary>Sync writes one module wiring file per module with its refusal map and its message contracts.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncWritesModuleWiring()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendGenerate(temp.Path, """
            sync:
            - kind: module-wiring
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        var file = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "LendingModuleWiring.cs");
        Assert.True(File.Exists(file), "module wiring file");

        var text = File.ReadAllText(file);
        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", text);
        Assert.Contains("public static class LendingModuleWiring", text);
        Assert.Contains("[\"lending.copy-not-available\"] = LendingRefusalCodes.CopyNotAvailable,", text);
        Assert.Contains("new MessageContract(\"use-case/lending.borrow-copy\", \"command\"),", text);
        Assert.Contains("public static IServiceCollection AddLendingMessageContracts(this IServiceCollection services)", text);
        Assert.Contains("public static void AddLendingRefusalMap(System.Collections.Generic.IDictionary<string, string> registry)", text);
        Assert.Contains("LendingModuleWiring.cs", result.Stdout);
        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path, "--check").Status);
    }

    /// <summary>Sync writes every valid target and reports drift for it when another target is invalid, and still exits 1.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncWritesValidTargetsWhenAnotherTargetIsInvalid()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendGenerate(temp.Path, """
            sync:
            - kind: refusal-codes
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: unknown-kind
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        var file = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "LendingRefusalCodes.cs");

        var check = TestCli.Run("sync", "--root", temp.Path, "--check");
        Assert.Equal(1, check.Status);
        Assert.Contains("Sync target kind 'unknown-kind' is unknown", check.Stderr, StringComparison.Ordinal);
        Assert.Contains("LendingRefusalCodes.cs", check.Stdout);
        Assert.False(File.Exists(file), "check mode writes nothing");

        var result = TestCli.Run("sync", "--root", temp.Path);
        Assert.Equal(1, result.Status);
        Assert.Contains("Sync target kind 'unknown-kind' is unknown", result.Stderr, StringComparison.Ordinal);
        Assert.Contains("LendingRefusalCodes.cs", result.Stdout);
        Assert.True(File.Exists(file), "the valid target file is written");
        Assert.Contains("public static class LendingRefusalCodes", File.ReadAllText(file));
    }

    /// <summary>A list whose rows list a text code as unique names that code as its identity, and renders every caller input beside its filters.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ListContractUsesTheUniqueFieldOfAnyTypeAsItsIdentityAndListsEveryCallerInput()
    {
        using var temp = ModelFixture.Prepare("small");
        ReplaceFrontends(temp.Path);
        MakeBrowserEntryPoint(temp.Path);
        WriteQueryRecord(temp.Path, "list-loans-by-code", """
            type: use-case
            id: use-case/lending.list-loans-by-code
            title: List Loans By Code
            kind: query
            access:
              grant: permission/read-loans
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: codePrefix
              meaning: The loan code prefix to match.
              type: text
              required: false
              origin: caller
              classification: internal
            - name: state
              meaning: The loan state to list.
              type: choice
              choices:
              - Active
              - Returned
              required: false
              origin: caller
              classification: internal
            outputs:
              include:
                rows:
                  fields:
                  - name: rows
                    type: list
                    items:
                      fields:
                      - name: code
                        type: text
                        required: true
                        meaning: The loan code.
                      - name: loan
                        type: id
                        identifies: aggregate/lending.loan
                        required: true
                        meaning: The loan identity.
                      - name: dueDate
                        type: date
                        required: true
                        meaning: The day the loan is due.
                      unique:
                      - code
                    meaning: "One row per loan: its code and due date."
                  classification: internal
                  reads:
                  - aggregate/lending.loan
                  freshness:
                    mode: immediate
            paging:
              mode: pages
              order: Due date, earliest first.
              cursor: The due date and code of the last row.
              defaultLimit: 25
              maxLimit: 100
            audit:
              exemptBecause: Read-only query whose output contains no sensitive personal data export.
            steps:
            - statement: The reader lists loans by code.
            results:
            - id: result/list-loans-by-code.listed
              title: Listed
              outcome: success
              meaning: The loans are listed.
            """);
        WriteScreenRecord(temp.Path, "loan-code-list", "/loans/by-code", "list", ["use-case/lending.list-loans-by-code"]);

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var text = File.ReadAllText(ScreenContractsFile(temp.Path));
        Assert.Contains("      identity: \"code\",\n", text);
        Assert.Contains("{ name: \"codePrefix\", kind: \"text\", required: false },", text);
        Assert.Contains("{ name: \"state\", kind: \"choice\", required: false, choices: [\"Active\", \"Returned\"] },", text);
        Assert.Contains("{ name: \"state\", choices: [\"Active\", \"Returned\"] as const },", text);
    }

    /// <summary>A detail route with two parameters reads the first matching query in record order, by the aggregate its parameter names.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DetailContractReadsInRecordOrderByTheAggregateItsParameterNames()
    {
        using var temp = ModelFixture.Prepare("small");
        ReplaceFrontends(temp.Path);
        MakeBrowserEntryPoint(temp.Path);
        WriteQueryRecord(temp.Path, "list-loan-copies", """
            type: use-case
            id: use-case/lending.list-loan-copies
            title: List Loan Copies
            kind: query
            access:
              grant: permission/read-loans
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: loanId
              meaning: The loan whose copies are listed.
              type: id
              identifies: aggregate/lending.loan
              required: true
              origin: caller
              classification: internal
            outputs:
              include:
                copies:
                  fields:
                  - name: copies
                    type: list
                    items:
                      fields:
                      - name: copy
                        type: id
                        identifies: aggregate/lending.copy
                        required: true
                        meaning: The copy on loan.
                      - name: shelf
                        type: text
                        required: true
                        meaning: The shelf holding the copy.
                    meaning: "One row per copy on loan."
                  classification: internal
                  reads:
                  - aggregate/lending.loan
                  freshness:
                    mode: immediate
            audit:
              exemptBecause: Read-only query whose output contains no sensitive personal data export.
            steps:
            - statement: The reader lists the copies on a loan.
            results:
            - id: result/list-loan-copies.listed
              title: Listed
              outcome: success
              meaning: The copies are listed.
            """);
        WriteQueryRecord(temp.Path, "read-loan", """
            type: use-case
            id: use-case/lending.read-loan
            title: Read loan
            kind: query
            access:
              grant: permission/read-loans
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: loan
              meaning: The loan to read.
              type: id
              identifies: aggregate/lending.loan
              required: true
              origin: caller
              classification: internal
            outputs:
              include:
                loan:
                  fields:
                  - name: dueDate
                    type: date
                    required: true
                    meaning: The day the loan is due.
                  - name: state
                    type: choice
                    choices:
                    - Active
                    - Returned
                    required: true
                    meaning: The loan state.
                  classification: internal
                  reads:
                  - aggregate/lending.loan
                  freshness:
                    mode: immediate
            audit:
              exemptBecause: Read-only query whose output contains no sensitive personal data export.
            steps:
            - statement: The reader opens one loan.
            results:
            - id: result/read-loan.read
              title: Read
              outcome: success
              meaning: The loan is read.
            """);
        WriteQueryRecord(temp.Path, "read-copy", """
            type: use-case
            id: use-case/lending.read-copy
            title: Read copy
            kind: query
            access:
              grant: permission/read-loans
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: copyId
              meaning: The copy to read.
              type: id
              identifies: aggregate/lending.copy
              required: true
              origin: caller
              classification: internal
            outputs:
              include:
                copy:
                  fields:
                  - name: shelf
                    type: text
                    required: true
                    meaning: The shelf holding the copy.
                  classification: internal
                  reads:
                  - aggregate/lending.copy
                  freshness:
                    mode: immediate
            audit:
              exemptBecause: Read-only query whose output contains no sensitive personal data export.
            steps:
            - statement: The reader opens one copy.
            results:
            - id: result/read-copy.read
              title: Read
              outcome: success
              meaning: The copy is read.
            """);
        WriteScreenRecord(
            temp.Path,
            "loan-copy-record",
            "/loans/{loanId}/copies/{copyId}",
            "detail",
            ["use-case/lending.list-loan-copies", "use-case/lending.read-loan", "use-case/lending.read-copy"]);

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var text = File.ReadAllText(ScreenContractsFile(temp.Path));
        Assert.Contains("      read: \"use-case/lending.read-loan\",\n      identity: \"loanId\",\n", text);
        Assert.Contains("{ name: \"dueDate\", kind: \"date\" },", text);
        Assert.Contains("{ name: \"state\", kind: \"status\" },", text);
        Assert.DoesNotContain("read: \"use-case/lending.list-loan-copies\"", text);
        Assert.DoesNotContain("read: \"use-case/lending.read-copy\"", text);
    }

    /// <summary>A detail read skips a query whose output holds a file and a query with no scalar fact, and reads the next qualifying query.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DetailContractSkipsQueriesWithAFileOrWithoutAScalarFact()
    {
        using var temp = ModelFixture.Prepare("small");
        ReplaceFrontends(temp.Path);
        MakeBrowserEntryPoint(temp.Path);
        WriteQueryRecord(temp.Path, "read-loan-receipt", """
            type: use-case
            id: use-case/lending.read-loan-receipt
            title: Read Loan Receipt
            kind: query
            access:
              grant: permission/read-loans
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: loanId
              meaning: The loan whose receipt is read.
              type: id
              identifies: aggregate/lending.loan
              required: true
              origin: caller
              classification: internal
            outputs:
              include:
                receipt:
                  fields:
                  - name: receipt
                    type: file
                    contentTypes:
                    - application/pdf
                    maxSize: 5 MB
                    required: true
                    meaning: The scanned receipt.
                  - name: dueDate
                    type: date
                    required: true
                    meaning: The day the loan is due.
                  classification: internal
                  reads:
                  - aggregate/lending.loan
                  freshness:
                    mode: immediate
            audit:
              exemptBecause: Read-only query whose output contains no sensitive personal data export.
            steps:
            - statement: The reader opens the receipt of one loan.
            results:
            - id: result/read-loan-receipt.read
              title: Read
              outcome: success
              meaning: The receipt is read.
            """);
        WriteQueryRecord(temp.Path, "read-loan-history", """
            type: use-case
            id: use-case/lending.read-loan-history
            title: Read Loan History
            kind: query
            access:
              grant: permission/read-loans
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: loanId
              meaning: The loan whose history is read.
              type: id
              identifies: aggregate/lending.loan
              required: true
              origin: caller
              classification: internal
            outputs:
              include:
                history:
                  fields:
                  - name: history
                    type: object
                    fields:
                    - name: note
                      type: text
                      required: true
                      meaning: The latest note.
                    required: true
                    meaning: The loan history.
                  classification: internal
                  reads:
                  - aggregate/lending.loan
                  freshness:
                    mode: immediate
            audit:
              exemptBecause: Read-only query whose output contains no sensitive personal data export.
            steps:
            - statement: The reader opens the history of one loan.
            results:
            - id: result/read-loan-history.read
              title: Read
              outcome: success
              meaning: The history is read.
            """);
        WriteQueryRecord(temp.Path, "read-loan", """
            type: use-case
            id: use-case/lending.read-loan
            title: Read loan
            kind: query
            access:
              grant: permission/read-loans
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: loanId
              meaning: The loan to read.
              type: id
              identifies: aggregate/lending.loan
              required: true
              origin: caller
              classification: internal
            outputs:
              include:
                loan:
                  fields:
                  - name: dueDate
                    type: date
                    required: true
                    meaning: The day the loan is due.
                  classification: internal
                  reads:
                  - aggregate/lending.loan
                  freshness:
                    mode: immediate
            audit:
              exemptBecause: Read-only query whose output contains no sensitive personal data export.
            steps:
            - statement: The reader opens one loan.
            results:
            - id: result/read-loan.read
              title: Read
              outcome: success
              meaning: The loan is read.
            """);
        WriteScreenRecord(
            temp.Path,
            "loan-record",
            "/loans/{loanId}",
            "detail",
            ["use-case/lending.read-loan-receipt", "use-case/lending.read-loan-history", "use-case/lending.read-loan"]);

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var text = File.ReadAllText(ScreenContractsFile(temp.Path));
        Assert.Contains("      read: \"use-case/lending.read-loan\",\n      identity: \"loanId\",\n", text);
        Assert.DoesNotContain("read: \"use-case/lending.read-loan-receipt\"", text);
        Assert.DoesNotContain("read: \"use-case/lending.read-loan-history\"", text);
    }

    /// <summary>An unpaged list query with a caller scope identifier is a report, and every qualifying report renders in record order.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReportContractIncludesUnpagedListQueriesInRecordOrder()
    {
        using var temp = ModelFixture.Prepare("small");
        ReplaceFrontends(temp.Path);
        MakeBrowserEntryPoint(temp.Path);
        WriteQueryRecord(temp.Path, "reader-loan-report", """
            type: use-case
            id: use-case/lending.reader-loan-report
            title: Reader Loan Report
            kind: query
            access:
              grant: permission/read-loans
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: readerId
              meaning: The reader whose loans are reported.
              type: id
              identifies: actor/reader
              required: true
              origin: caller
              classification: internal
            outputs:
              include:
                rows:
                  fields:
                  - name: rows
                    type: list
                    items:
                      fields:
                      - name: loan
                        type: id
                        identifies: aggregate/lending.loan
                        required: true
                        meaning: The loan identity.
                      - name: dueDate
                        type: date
                        required: true
                        meaning: The day the loan is due.
                    meaning: "One row per loan for the reader."
                  classification: internal
                  reads:
                  - aggregate/lending.loan
                  freshness:
                    mode: immediate
            audit:
              exemptBecause: Read-only query whose output contains no sensitive personal data export.
            steps:
            - statement: The reader reports their loans.
            results:
            - id: result/reader-loan-report.reported
              title: Reported
              outcome: success
              meaning: The loans are reported.
            """);
        WriteQueryRecord(temp.Path, "loans-for-reader", """
            type: use-case
            id: use-case/lending.loans-for-reader
            title: Loans For Reader
            kind: query
            access:
              grant: permission/read-loans
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: readerId
              meaning: The reader whose loans are listed.
              type: id
              identifies: actor/reader
              required: true
              origin: caller
              classification: internal
            outputs:
              include:
                rows:
                  fields:
                  - name: rows
                    type: list
                    items:
                      fields:
                      - name: loan
                        type: id
                        identifies: aggregate/lending.loan
                        required: true
                        meaning: The loan identity.
                      - name: daysOverdue
                        type: integer
                        required: true
                        meaning: The days the loan is overdue.
                    meaning: "One row per loan for the reader."
                  classification: internal
                  reads:
                  - aggregate/lending.loan
                  freshness:
                    mode: immediate
            audit:
              exemptBecause: Read-only query whose output contains no sensitive personal data export.
            steps:
            - statement: The reader lists their loans.
            results:
            - id: result/loans-for-reader.listed
              title: Listed
              outcome: success
              meaning: The loans are listed.
            """);
        WriteScreenRecord(
            temp.Path,
            "loan-report",
            "/reports/loans",
            "report",
            ["use-case/lending.reader-loan-report", "use-case/lending.loans-for-reader"]);

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var text = File.ReadAllText(ScreenContractsFile(temp.Path));
        var reportsAt = text.IndexOf("    reports: [", StringComparison.Ordinal);

        Assert.Contains("    report: {\n      query: \"use-case/lending.reader-loan-report\",\n", text);
        Assert.Contains("{ name: \"readerId\", kind: \"id\", required: true, identifies: \"actor/reader\" },", text);
        Assert.Contains("{ name: \"daysOverdue\", kind: \"quantity\" },", text);
        Assert.True(reportsAt >= 0, "The reports array renders.");
        Assert.True(
            text.IndexOf("use-case/lending.reader-loan-report", reportsAt, StringComparison.Ordinal)
                < text.IndexOf("use-case/lending.loans-for-reader", reportsAt, StringComparison.Ordinal),
            "The reports render in record order.");
    }

    /// <summary>A form screen renders every offered command in record order beside its first command as the form.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void FormContractListsEveryCommandInRecordOrderBesideTheFirst()
    {
        using var temp = ModelFixture.Prepare("small");
        ReplaceFrontends(temp.Path);
        MakeBrowserEntryPoint(temp.Path);
        WriteScreenRecord(
            temp.Path,
            "loan-actions",
            "/loans/{loanId}/actions",
            "form",
            ["use-case/lending.return-copy", "use-case/lending.extend-loan"]);

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var text = File.ReadAllText(ScreenContractsFile(temp.Path));
        var formsAt = text.IndexOf("    forms: [", StringComparison.Ordinal);

        Assert.Contains("    form: {\n      command: \"use-case/lending.return-copy\",\n", text);
        Assert.True(formsAt >= 0, "The forms array renders.");
        Assert.True(
            text.IndexOf("use-case/lending.return-copy", formsAt, StringComparison.Ordinal)
                < text.IndexOf("use-case/lending.extend-loan", formsAt, StringComparison.Ordinal),
            "The forms render in record order.");
    }

    /// <summary>A workbench that offers no read renders its decisions and declared modes with no read facts.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void WorkbenchContractRendersDecisionsAndModesWithoutARead()
    {
        using var temp = ModelFixture.Prepare("small");
        ReplaceFrontends(temp.Path);
        MakeBrowserEntryPoint(temp.Path);
        WriteScreenRecord(
            temp.Path,
            "loan-review",
            "/loans/{loanId}/review",
            "workbench",
            ["use-case/lending.extend-loan", "use-case/lending.return-copy"],
            """
            modes:
            - name: extend
              label: Extend
              offers:
              - use-case/lending.extend-loan
            - name: return
              label: Return
              offers:
              - use-case/lending.return-copy
            """);

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var text = File.ReadAllText(ScreenContractsFile(temp.Path));
        Assert.Contains("    workbench: {", text);
        Assert.Contains("command: \"use-case/lending.extend-loan\",", text);
        Assert.Contains("command: \"use-case/lending.return-copy\",", text);
        Assert.Contains("{ name: \"extend\", label: \"Extend\", offers: [\"use-case/lending.extend-loan\"] as const },", text);
        Assert.Contains("{ name: \"return\", label: \"Return\", offers: [\"use-case/lending.return-copy\"] as const },", text);
        Assert.DoesNotContain("read: \"use-case", text);
    }

    /// <summary>Appends a generate block to the fixture project file.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="yaml">The generate block YAML.</param>
    static void AppendGenerate(string root, string yaml) =>
        File.AppendAllText(Path.Combine(root, ".litespec", "project.yaml"), "\n" + yaml + "\n");

    /// <summary>Replaces the fixture frontends line with the web frontend the client tables need.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    static void ReplaceFrontends(string root)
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
    static void WriteFormScreen(string root, string route, string useCase)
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
    static void WriteCompareLoans(string root)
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

    /// <summary>A detail query carrying scalar facts alongside a paged child list matches a suffix-named route parameter.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncDetailEmitsContractForQueriesWithChildListsAndSuffixMatchedParameters()
    {
        using var temp = ModelFixture.Prepare("small");
        ReplaceFrontends(temp.Path);
        MakeBrowserEntryPoint(temp.Path);
        WriteQueryRecord(
            temp.Path,
            "read-loan-ledger",
            """
            type: use-case
            id: use-case/lending.read-loan-ledger
            title: Read loan ledger
            summary: A reader sees one loan's header facts and its paged activity rows.
            kind: query
            access:
              grant: permission/borrow-copy
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: loan
              meaning: The loan code to read.
              type: text
              required: true
              origin: caller
              classification: internal
            outputs:
              include:
                ledger:
                  fields:
                  - name: balance
                    meaning: Current fine balance.
                    type: money
                  - name: events
                    meaning: Activity rows for this loan.
                    type: list
                    items:
                      fields:
                      - name: note
                        meaning: Event note.
                        type: text
                  classification: internal
                  reads:
                  - aggregate/lending.loan
                  freshness:
                    mode: immediate
            paging:
              mode: pages
              order: Recorded day, oldest first.
              cursor: The date and identity of the last row.
            """);
        WriteScreenRecord(
            temp.Path,
            "loan-ledger",
            "/loans/{loanCode}",
            "detail",
            ["use-case/lending.read-loan-ledger"]);

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        var contracts = File.ReadAllText(ScreenContractsFile(temp.Path));
        Assert.Contains("\"screen/library-app.loan-ledger\"", contracts);
        Assert.Contains("read: \"use-case/lending.read-loan-ledger\"", contracts);
        Assert.Contains("identity: \"loanCode\"", contracts);
        Assert.Contains("{ name: \"balance\", kind: \"money\" }", contracts);
    }

    /// <summary>Writes a screen offering the list-loans use case, so the capabilities table has one route.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    static void WriteScreen(string root)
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
    static void WriteQueryRecord(string root, string name, string yaml)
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
    static void WriteScreenRecord(string root, string name, string route, string archetype, string[] offers, string? extra = null)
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
