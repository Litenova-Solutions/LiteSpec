using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Tests for the seven high-automation ceiling sync targets, path validations, orphan deletion, and clock options.</summary>
public sealed class CeilingSyncWiringTests
{
    /// <summary>All ceiling sync kinds are derived automatically from the project configuration with zero dialect knobs.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "All ceiling sync kinds are derived automatically with zero dialect knobs")]
    public void AllSevenCeilingSyncKindsValidateAndLoadOptions()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.ReplaceFrontends(temp.Path);
        AddSvelteStack(temp.Path);

        var config = ConsumerConfig.Load(temp.Path);
        var plan = SyncPlan.Build(ModelBuilder.Build(config));

        Assert.DoesNotContain(plan.Errors, err => err.Contains("is unknown", StringComparison.Ordinal)
            || err.Contains("does not support stack", StringComparison.Ordinal)
            || err.Contains("{screen}", StringComparison.Ordinal)
            || err.Contains("src/", StringComparison.Ordinal)
            || err.Contains("names no namespace", StringComparison.Ordinal));
        Assert.Contains(config.Sync, t => t.Kind == "command-handlers" && t.Stack == "dotnet");
        Assert.Contains(config.Sync, t => t.Kind == "query-handlers" && t.Stack == "dotnet");
        Assert.Contains(config.Sync, t => t.Kind == "external-systems" && t.Stack == "dotnet");
        Assert.Contains(config.Sync, t => t.Kind == "notifications" && t.Stack == "dotnet");
        Assert.Contains(config.Sync, t => t.Kind == "context-loaders" && t.Stack == "dotnet");
        Assert.Contains(config.Sync, t => t.Kind == "screen-data-slices" && t.Stack == "svelte");
        Assert.Contains(config.Sync, t => t.Kind == "screen-forms" && t.Stack == "svelte");
        Assert.Contains(config.Sync, t => t.Kind == "screen-shells" && t.Stack == "svelte");
    }

    /// <summary>Missing {screen} placeholders on screen-data-slices/screen-forms and screen-shells outside src/ produce clear sync errors.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Invalid ceiling target paths produce clear validation errors")]
    public void InvalidCeilingTargetPathsAndStacksReportErrors()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.ReplaceFrontends(temp.Path);
        var config = ConsumerConfig.Load(temp.Path);

        Assert.False(SyncPlan.ValidateCeilingTarget(config, new SyncTarget("screen-data-slices", "svelte", "apps/web/src/lib/screens", "", ""), out var sliceErr));
        Assert.Contains("{screen}", sliceErr);
        Assert.False(SyncPlan.ValidateCeilingTarget(config, new SyncTarget("screen-forms", "svelte", "apps/web/src/lib/forms", "", ""), out var formErr));
        Assert.Contains("{screen}", formErr);
        Assert.False(SyncPlan.ValidateCeilingTarget(config, new SyncTarget("screen-shells", "svelte", "packages/ui/components", "", ""), out var shellErr));
        Assert.Contains("src/", shellErr);
    }

    /// <summary>Orphaned generated frontend slice files and screen shells are scheduled for deletion while hand-authored files stay untouched.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Orphan generated frontend slices and shells are deleted while hand-authored files stay")]
    public void OrphanGeneratedFrontendSlicesAndShellsAreDeleted()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.ReplaceFrontends(temp.Path);
        AddSvelteStack(temp.Path);

        var sliceDir = Path.Combine(temp.Path, "apps", "web", "src", "lib", "screens", "loan-list");
        var shellDir = Path.Combine(temp.Path, "apps", "web", "src", "lib", "screens", "{screen}");
        Directory.CreateDirectory(sliceDir);
        Directory.CreateDirectory(shellDir);

        var orphanQueries = Path.Combine(sliceDir, "queries.generated.ts");
        var orphanForms = Path.Combine(sliceDir, "forms.generated.svelte.ts");
        var handSlice = Path.Combine(sliceDir, "custom-helpers.ts");
        var orphanShell = Path.Combine(shellDir, "ListScreenShell.generated.svelte");
        var handShell = Path.Combine(shellDir, "CustomHeader.svelte");

        File.WriteAllText(orphanQueries, "// stale");
        File.WriteAllText(orphanForms, "// stale");
        File.WriteAllText(handSlice, "// hand authored");
        File.WriteAllText(orphanShell, "<!-- stale -->");
        File.WriteAllText(handShell, "<!-- hand authored -->");

        var plan = SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)));

        Assert.Contains(plan.Deletions, del => del.AbsolutePath == Path.GetFullPath(orphanQueries));
        Assert.Contains(plan.Deletions, del => del.AbsolutePath == Path.GetFullPath(orphanForms));
        Assert.Contains(plan.Deletions, del => del.AbsolutePath == Path.GetFullPath(orphanShell));
        Assert.DoesNotContain(plan.Deletions, del => del.AbsolutePath == Path.GetFullPath(handSlice));
        Assert.DoesNotContain(plan.Deletions, del => del.AbsolutePath == Path.GetFullPath(handShell));
    }

    /// <summary>ClockAbstractionOf always resolves TimeProvider, whatever legacy clock name the caller passes.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "ClockAbstractionOf always resolves TimeProvider")]
    public void ClockAbstractionOfResolvesAllThreeClocks()
    {
        Assert.Equal(("TimeProvider", "_timeProvider", "_timeProvider.GetUtcNow()"), SyncPlan.ClockAbstractionOf(null));
        Assert.Equal(("TimeProvider", "_timeProvider", "_timeProvider.GetUtcNow()"), SyncPlan.ClockAbstractionOf("time-provider"));
        Assert.Equal(("TimeProvider", "_timeProvider", "_timeProvider.GetUtcNow()"), SyncPlan.ClockAbstractionOf("execution-context"));
        Assert.Equal(("TimeProvider", "_timeProvider", "_timeProvider.GetUtcNow()"), SyncPlan.ClockAbstractionOf("handled-clock"));
    }

    /// <summary>Factory ownership SyncTarget options, new sync kinds, and SyncBuildOptions filters parse and apply cleanly.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Factory ownership SyncTarget options, new kinds, and SyncBuildOptions parse cleanly")]
    public void FactoryOwnershipSyncOptionsAndNewKindsParseCleanly()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.ReplaceFrontends(temp.Path);
        AddSvelteStack(temp.Path);
        SyncCommandTests.AppendGenerate(temp.Path, """
            sync:
            - kind: command-handlers
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              notFoundException: UnknownRecordDomainException
            - kind: use-case-messages
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              actingAccountInterface: IActingAccount
              actingAccountClaimInput: actingAccountId
            - kind: marten-repositories
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              baseClass: Library.Platform.Persistence.Marten.MartenDocumentRepository
              collectorInterface: Library.Platform.Persistence.IChangedAggregateCollector
              classPrefix: ""
              emitBaseTypes: false
              loadRequiredStyle: factory-with-id
              emitStoreAll: true
            - kind: webapi-transport
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              requestSuffix: RequestModel
              responseSuffix: ResponseModel
              sessionIdConversion: from-method
              nullableSession: true
              returnStyle: ok-only
            - kind: screen-shells
              stack: svelte
              path: apps/web/src/lib/components/blocks
              floorplanImport: "@library/ui/floorplans"
            - kind: withheld-tests
              stack: dotnet
              path: .litespec/proof/withheld/Library.Withheld.Tests/Generated
              namespace: Library.Withheld.Tests.Generated
            - kind: stored-contracts
              stack: dotnet
              path: apps/api/tools/Library.StoredContractHarness/Generated
              namespace: Library.StoredContractHarness.Generated
            """);

        var config = ConsumerConfig.Load(temp.Path);
        var model = ModelBuilder.Build(config);
        var audit = new List<SyncPlan.SyncAuditEntry>();
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "command-handlers", AuditSink: audit));

        Assert.DoesNotContain(plan.Errors, err => err.Contains("is unknown", StringComparison.Ordinal));
        Assert.Contains(config.Sync, t => t.Kind == "command-handlers");
        Assert.Contains(config.Sync, t => t.Kind == "use-case-messages");
        Assert.Contains(config.Sync, t => t.Kind == "marten-repositories");
        Assert.Contains(config.Sync, t => t.Kind == "webapi-transport");
        Assert.Contains(config.Sync, t => t.Kind == "screen-shells");
        Assert.Contains(config.Sync, t => t.Kind == "withheld-tests");
        Assert.Contains(config.Sync, t => t.Kind == "stored-contracts");
    }

    /// <summary>Adds the svelte stack to the fixture project declaration so target derivation yields the frontend sync kinds.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    private static void AddSvelteStack(string root)
    {
        var projectFile = Path.Combine(root, ".litespec", "project.yaml");
        File.WriteAllText(
            projectFile,
            File.ReadAllText(projectFile).Replace("stacks:\n- dotnet", "stacks:\n- dotnet\n- svelte", StringComparison.Ordinal));
    }
}
