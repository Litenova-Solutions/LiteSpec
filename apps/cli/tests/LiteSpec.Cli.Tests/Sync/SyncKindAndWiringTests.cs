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
        SyncCommandTests.AppendGenerate(temp.Path, """
            sync:
            - kind: refusal-codes
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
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
        SyncCommandTests.AppendGenerate(temp.Path, """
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
        SyncCommandTests.AppendGenerate(temp.Path, """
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

        SyncCommandTests.AppendGenerate(temp.Path, """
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
        SyncCommandTests.AppendGenerate(temp.Path, """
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
        SyncCommandTests.AppendGenerate(temp.Path, """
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
        SyncCommandTests.AppendGenerate(temp.Path, """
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

    /// <summary>Every v7.0.0 dotnet sync kind validates with a namespace and rejects missing namespaces.</summary>
    /// <param name="kind">The sync target kind under test.</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory]
    [InlineData("validators")]
    [InlineData("parsers")]
    [InlineData("settings-accessors")]
    [InlineData("aggregate-transition-guards")]
    [InlineData("mcp-tools")]
    [InlineData("scope-lookups")]
    [InlineData("read-model-projectors")]
    [InlineData("cross-module-readers")]
    [InlineData("outbox-wiring")]
    [InlineData("reaction-dispatch")]
    [InlineData("recurring-jobs")]
    [InlineData("telemetry-wiring")]
    [InlineData("scenario-tests")]
    public void NewDotnetSyncKindsValidateAndRejectMissingNamespace(string kind)
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.AppendGenerate(temp.Path, $$"""
            sync:
            - kind: {{kind}}
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        var written = TestCli.Run("sync", "--root", temp.Path);
        Assert.Equal(0, written.Status);
        Assert.DoesNotContain("is unknown", written.Stderr, StringComparison.Ordinal);

        var valid = TestCli.Run("sync", "--root", temp.Path, "--check");
        Assert.Equal(0, valid.Status);
        Assert.DoesNotContain("is unknown", valid.Stderr, StringComparison.Ordinal);

        using var bad = ModelFixture.Prepare("small");
        SyncCommandTests.AppendGenerate(bad.Path, $$"""
            sync:
            - kind: {{kind}}
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
            """);

        var invalid = TestCli.Run("sync", "--root", bad.Path, "--check");
        Assert.Equal(1, invalid.Status);
        Assert.Contains("names no namespace", invalid.Stderr, StringComparison.Ordinal);
    }

    /// <summary>The browser-scenario-harness kind accepts svelte without a namespace and rejects dotnet.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void BrowserScenarioHarnessValidatesStack()
    {
        using var validTemp = ModelFixture.Prepare("small");
        SyncCommandTests.AppendGenerate(validTemp.Path, """
            sync:
            - kind: browser-scenario-harness
              stack: svelte
              path: apps/web/tests/generated
            """);

        var valid = TestCli.Run("sync", "--root", validTemp.Path);
        Assert.Equal(0, valid.Status);
        Assert.Equal(0, TestCli.Run("sync", "--root", validTemp.Path, "--check").Status);

        using var badTemp = ModelFixture.Prepare("small");
        SyncCommandTests.AppendGenerate(badTemp.Path, """
            sync:
            - kind: browser-scenario-harness
              stack: dotnet
              path: apps/api/tests/Generated
              namespace: Library.Tests
            """);

        var invalid = TestCli.Run("sync", "--root", badTemp.Path, "--check");
        Assert.Equal(1, invalid.Status);
        Assert.Contains("does not support stack 'dotnet'", invalid.Stderr, StringComparison.Ordinal);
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
