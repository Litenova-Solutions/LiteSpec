using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves sync writes each record-determined kind, refuses invalid targets, and writes module wiring.</summary>
public sealed class SyncKindAndWiringTests
{
    /// <summary>
    ///     The capabilities table holds permission ids only: a self() grant reads through to its
    ///     permission, and a signed-in grant names none.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncCapabilitiesHoldPermissionIdsOnly()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.ReplaceFrontends(temp.Path);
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
        var capabilityText = File.ReadAllText(Path.Combine(temp.Path, "packages", "api", "src", "litespec", "capabilities.generated.ts"));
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
        SetProductName(temp.Path);

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        var file = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Infrastructure", "Messaging", "LendingEventDecisions.generated.cs");
        Assert.True(File.Exists(file), "event decisions file");

        var text = File.ReadAllText(file);
        Assert.Contains("public static class LendingEventDecisions", text);
        Assert.Contains("public const string LoanLoanBorrowed = \"ignored\";", text);
        Assert.Contains("[\"domain-event/loan.loan-borrowed\"] = LoanLoanBorrowed,", text);
    }

    /// <summary>Sync writes one closed set file per set at the module values home with a top-level class per set.</summary>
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
        SetProductName(temp.Path);

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        var file = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Values", "LoanKindClosedSet.generated.cs");
        Assert.True(File.Exists(file), "closed sets file");

        var text = File.ReadAllText(file);
        Assert.Contains("public static class LoanKindClosedSet", text);
        Assert.DoesNotContain("LendingClosedSets", text);
        Assert.Contains("public const string Standard = \"standard\";", text);
        Assert.Contains("public const string ReferenceOnly = \"reference-only\";", text);
    }

    /// <summary>Convention-derived targets carry every module wiring kind and retire scope-lookups; a dotnet stack derives no browser harness kind.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DerivedTargetsCarryClosedKindSetForDotnetStack()
    {
        using var temp = ModelFixture.Prepare("small");
        var kinds = SyncPlan.DeriveTargets(ConsumerConfig.Load(temp.Path))
            .Where(target => target.Stack == "dotnet")
            .Select(target => target.Kind)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Contains("refusal-codes", kinds);
        Assert.Contains("permissions", kinds);
        Assert.Contains("event-decisions", kinds);
        Assert.Contains("closed-sets", kinds);
        Assert.Contains("module-wiring", kinds);
        Assert.Contains("outbox-wiring", kinds);
        Assert.Contains("telemetry-wiring", kinds);
        Assert.Contains("persistence-registry", kinds);
        Assert.Contains("aggregate-transitions", kinds);
        Assert.Contains("context-loaders", kinds);
        Assert.Contains("process-dispatch", kinds);
        Assert.Contains("cast", kinds);
        Assert.DoesNotContain("scope-lookups", kinds);
        Assert.DoesNotContain("browser-scenario-harness", kinds);
    }

    /// <summary>A legacy sync list in the project file no longer selects targets: sync derives the dotnet targets and writes no frontend files for a dotnet-only stack.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncIgnoresLegacySyncListAndDerivesDotnetTargets()
    {
        using var temp = ModelFixture.Prepare("small");
        SetProductName(temp.Path);
        SyncCommandTests.AppendGenerate(temp.Path, """
            sync:
            - kind: refusal-codes
              stack: svelte
              path: apps/web/src/generated
            """);

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.False(Directory.Exists(Path.Combine(temp.Path, "apps", "web")));
        Assert.True(
            File.Exists(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Refusals", "LendingRefusalCodes.generated.cs")),
            "derived refusal codes file");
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
        SetProductName(temp.Path);
        var handModule = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "LendingModule.cs");
        if (File.Exists(handModule))
        {
            File.Delete(handModule);
        }
        var staleWiringFile = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Startup", "LendingModuleWiring.generated.cs");

        if (File.Exists(staleWiringFile))
        {
            File.Delete(staleWiringFile);
        }

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        var file = staleWiringFile;
        var entryFile = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "LendingModule.generated.cs");
        Assert.True(File.Exists(file), "module wiring file");
        Assert.True(File.Exists(entryFile), "module entry file");
        Assert.Contains("public sealed partial class LendingModule : IModule", File.ReadAllText(entryFile));
        Assert.Contains("partial void ConfigureCustomAdapters(IServiceCollection services, IConfiguration configuration);", File.ReadAllText(entryFile));

        var text = File.ReadAllText(file);
        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", text);
        Assert.Contains("public static class LendingModuleWiring", text);
        Assert.DoesNotContain("public sealed record", text);
        var refusalText = File.ReadAllText(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Startup", "LendingRefusalWiring.generated.cs"));
        Assert.Contains("public static class LendingRefusalWiring", refusalText);
        Assert.Contains("[\"lending.copy-not-available\"] = LendingRefusalCodes.CopyNotAvailable,", refusalText);
        Assert.Contains("public static void AddLendingRefusalMap(System.Collections.Generic.IDictionary<string, string> registry)", refusalText);
        var contractsText = File.ReadAllText(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Startup", "LendingMessageContracts.generated.cs"));
        Assert.Contains("public static class LendingMessageContracts", contractsText);
        Assert.Contains("new LendingMessageContract(\"use-case/lending.borrow-copy\", \"command\"),", contractsText);
        Assert.Contains("public static IServiceCollection AddLendingMessageContracts(this IServiceCollection services)", contractsText);
        Assert.True(File.Exists(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Startup", "LendingMessageContract.generated.cs")), "message contract record file");
        Assert.True(File.Exists(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Startup", "LendingRefusalProblemEntry.generated.cs")), "refusal problem entry record file");
        Assert.True(File.Exists(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Infrastructure", "Messaging", "LendingOutboxHarvestEntry.generated.cs")), "outbox harvest entry record file");
        Assert.True(File.Exists(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Infrastructure", "Messaging", "LendingReactionFailurePolicyEntry.generated.cs")), "reaction failure policy entry record file");
        Assert.True(File.Exists(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Infrastructure", "Messaging", "LendingRecurringJobPolicyEntry.generated.cs")), "recurring job policy entry record file");
        Assert.True(File.Exists(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Infrastructure", "Messaging", "LendingRecurringJobWiring.generated.cs")), "recurring job wiring file");
        Assert.Contains("LendingModuleWiring.generated.cs", result.Stdout);
        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path, "--check").Status);
    }

    /// <summary>A complete non-partial hand-written module entry at the module root keeps its place: sync writes the module wiring, writes no generated module entry beside it, and removes a stale generated entry left from an earlier sync.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncSkipsGeneratedModuleEntryWhenCompleteHandWrittenModuleExists()
    {
        using var temp = ModelFixture.Prepare("small");
        SetProductName(temp.Path);

        var moduleFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending");
        File.WriteAllText(
            Path.Combine(moduleFolder, "LendingModule.cs"),
            """
            using Library.Platform.Modules;
            using Microsoft.Extensions.Configuration;
            using Microsoft.Extensions.DependencyInjection;

            namespace Library.Lending;

            /// <summary>The hand-written lending module entry.</summary>
            public sealed class LendingModule : IModule
            {
                /// <inheritdoc />
                public void AddServices(IServiceCollection services, IConfiguration configuration)
                {
                }
            }
            """);

        var entryFile = Path.Combine(moduleFolder, "Generated", "LendingModule.generated.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(entryFile)!);
        File.WriteAllText(entryFile, "// Written by litespec sync from the records. Edit the records, then run litespec sync.\n");

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.True(File.Exists(Path.Combine(moduleFolder, "Application", "Startup", "LendingModuleWiring.generated.cs")), "module wiring file");
        Assert.False(File.Exists(entryFile), "generated module entry must not stand beside a complete hand-written module entry");
        Assert.False(File.Exists(Path.Combine(moduleFolder, "LendingModule.generated.cs")), "no generated module entry at the module root beside a complete hand-written module entry");
        var check = TestCli.Run("sync", "--root", temp.Path, "--check");
        Assert.Contains("0 files would change.", check.Output, StringComparison.Ordinal);
    }

    /// <summary>Legacy generated files under the module Generated folder are deleted when sync writes their replacements at their homes outside that folder, and the new homes are kept.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncDeletesLegacyGeneratedFolderFilesAndWritesReplacementHomes()
    {
        using var temp = ModelFixture.Prepare("small");
        SetProductName(temp.Path);

        var moduleFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending");
        var legacyRegistry = Path.Combine(moduleFolder, "Generated", "PersistenceRegistry.generated.cs");
        var legacyOutbox = Path.Combine(moduleFolder, "Generated", "OutboxWiring.generated.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(legacyRegistry)!);
        File.WriteAllText(legacyRegistry, "// Written by litespec sync from the records. Edit the records, then run litespec sync.\n");
        File.WriteAllText(legacyOutbox, "// Written by litespec sync from the records. Edit the records, then run litespec sync.\n");

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.True(File.Exists(Path.Combine(moduleFolder, "Infrastructure", "Persistence", "LendingPersistenceRegistry.generated.cs")), "persistence registry file");
        Assert.True(File.Exists(Path.Combine(moduleFolder, "Infrastructure", "Messaging", "LendingOutboxWiring.generated.cs")), "outbox wiring file");
        Assert.False(File.Exists(legacyRegistry), "legacy persistence registry file deleted");
        Assert.False(File.Exists(legacyOutbox), "legacy outbox wiring file deleted");
        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path, "--check").Status);
    }

    /// <summary>Every convention-derived dotnet target names a namespace pattern, and derived module targets carry the closed persistence dialect.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DerivedDotnetTargetsNameNamespacesAndDialect()
    {
        using var temp = ModelFixture.Prepare("small");
        var targets = SyncPlan.DeriveTargets(ConsumerConfig.Load(temp.Path))
            .Where(target => target.Stack == "dotnet")
            .ToList();

        Assert.All(targets, target => Assert.False(string.IsNullOrWhiteSpace(target.Namespace), target.Kind));
        Assert.All(
            targets.Where(target => target.Kind is "persistence-registry" or "efcore-configurations" or "marten-configurations"),
            target => Assert.Contains(target.PersistenceDialect, new[] { "efcore", "marten" }));
    }

    /// <summary>Derived targets follow the declared stacks: a svelte stack derives the browser harness and cast kinds and no dotnet module kinds.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DerivedTargetsFollowDeclaredStacks()
    {
        using var temp = ModelFixture.Prepare("small");
        var projectPath = Path.Combine(temp.Path, ".litespec", "project.yaml");
        File.WriteAllText(
            projectPath,
            File.ReadAllText(projectPath).Replace("- dotnet", "- svelte", StringComparison.Ordinal));

        var kinds = SyncPlan.DeriveTargets(ConsumerConfig.Load(temp.Path))
            .Select(target => target.Kind)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Contains("browser-scenario-harness", kinds);
        Assert.Contains("cast", kinds);
        Assert.DoesNotContain("refusal-codes", kinds);
        Assert.DoesNotContain("module-wiring", kinds);
    }

    /// <summary>Names the fixture product Library so convention-derived module paths and namespaces match the fixture module folder.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    static void SetProductName(string root)
    {
        var projectPath = Path.Combine(root, ".litespec", "project.yaml");
        File.WriteAllText(
            projectPath,
            File.ReadAllText(projectPath).Replace("name: Fixture Library", "name: Library", StringComparison.Ordinal));
    }

    /// <summary>FieldUsingsOf resolves cross-module typed IDs honoring contracts placement, fragments, nullable types, and namespace patterns.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void FieldUsingsOfResolvesCrossModuleContractsPlacementAndNullableTypes()
    {
        var fields = new LiteSpec.Cli.Sync.DomainEventsRenderer.DomainEventField[]
        {
            new("ExpenseId", "ExpenseId?", "aggregate/spending.expense#line-item"),
            new("DueOn", "DateOnly?"),
            new("Amount", "Money?"),
        };

        var domainUsings = LiteSpec.Cli.Sync.SyncPlan.FieldUsingsOf(fields, "Claimwick.Billing", "domain", "Claimwick.{Module}");
        Assert.Contains("System", domainUsings);
        Assert.Contains("Claimwick.Kernel.Values", domainUsings);
        Assert.Contains("Claimwick.Spending.Domain.Expenses.Identifiers", domainUsings);

        var contractsUsings = LiteSpec.Cli.Sync.SyncPlan.FieldUsingsOf(fields, "Claimwick.Billing", "contracts", "Claimwick.Modules.{Module}.Contracts");
        Assert.Contains("Claimwick.Modules.Spending.Contracts.Expenses.Identifiers", contractsUsings);
        Assert.DoesNotContain("Claimwick.Spending.Domain.Expenses.Identifiers", contractsUsings);
    }
}
