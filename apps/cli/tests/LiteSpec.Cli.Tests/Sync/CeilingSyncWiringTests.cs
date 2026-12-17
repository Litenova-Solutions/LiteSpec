using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Tests for the seven high-automation ceiling sync targets, path validations, orphan deletion, and clock options.</summary>
public sealed class CeilingSyncWiringTests
{
    /// <summary>All seven ceiling sync kinds validate cleanly on their declared stacks and read new SyncTarget options.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "All seven ceiling sync kinds validate cleanly and load new SyncTarget options")]
    public void AllSevenCeilingSyncKindsValidateAndLoadOptions()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.ReplaceFrontends(temp.Path);
        SyncCommandTests.AppendGenerate(temp.Path, """
            sync:
            - kind: command-handlers
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              clockAbstraction: execution-context
            - kind: query-handlers
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              clockAbstraction: handled-clock
              pagingStyle: opaque-cursor
            - kind: external-systems
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              portStubPath: apps/api/tests/Library.Domain.Tests/Stubs/{Module}
            - kind: notifications
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              messengerInterface: IProductMessenger
            - kind: screen-data-slices
              stack: svelte
              path: apps/web/src/lib/screens/{screen}
            - kind: screen-forms
              stack: svelte
              path: apps/web/src/lib/screens/{screen}
              zodExportPattern: z{Pascal}Body
            - kind: screen-shells
              stack: svelte
              path: apps/web/src/lib/components/blocks
            """);

        var config = ConsumerConfig.Load(temp.Path);
        var plan = SyncPlan.Build(ModelBuilder.Build(config));

        Assert.DoesNotContain(plan.Errors, err => err.Contains("is unknown", StringComparison.Ordinal)
            || err.Contains("does not support stack", StringComparison.Ordinal)
            || err.Contains("{screen}", StringComparison.Ordinal)
            || err.Contains("src/", StringComparison.Ordinal)
            || err.Contains("names no namespace", StringComparison.Ordinal));
        Assert.Equal("execution-context", config.Sync.Single(t => t.Kind == "command-handlers").ClockAbstraction);
        Assert.Equal("handled-clock", config.Sync.Single(t => t.Kind == "query-handlers").ClockAbstraction);
        Assert.Equal("opaque-cursor", config.Sync.Single(t => t.Kind == "query-handlers").PagingStyle);
        Assert.Equal("apps/api/tests/Library.Domain.Tests/Stubs/{Module}", config.Sync.Single(t => t.Kind == "external-systems").PortStubPath);
        Assert.Equal("IProductMessenger", config.Sync.Single(t => t.Kind == "notifications").MessengerInterface);
        Assert.Equal("z{Pascal}Body", config.Sync.Single(t => t.Kind == "screen-forms").ZodExportPattern);
    }

    /// <summary>Missing {screen} placeholders on screen-data-slices/screen-forms and screen-shells outside src/ produce clear sync errors.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Invalid ceiling target paths and stacks produce clear sync errors")]
    public void InvalidCeilingTargetPathsAndStacksReportErrors()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.ReplaceFrontends(temp.Path);
        SyncCommandTests.AppendGenerate(temp.Path, """
            sync:
            - kind: screen-data-slices
              stack: svelte
              path: apps/web/src/lib/screens
            - kind: screen-forms
              stack: svelte
              path: apps/web/src/lib/forms
            - kind: screen-shells
              stack: svelte
              path: packages/ui/components
            - kind: command-handlers
              stack: svelte
              path: apps/web/src/lib/handlers
            """);

        var plan = SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)));

        Assert.Contains(plan.Errors, err => err.Contains("screen-data-slices", StringComparison.Ordinal) && err.Contains("{screen}", StringComparison.Ordinal));
        Assert.Contains(plan.Errors, err => err.Contains("screen-forms", StringComparison.Ordinal) && err.Contains("{screen}", StringComparison.Ordinal));
        Assert.Contains(plan.Errors, err => err.Contains("screen-shells", StringComparison.Ordinal) && err.Contains("src/", StringComparison.Ordinal));
    }

    /// <summary>Orphaned generated frontend slice files and screen shells are scheduled for deletion while hand-authored files stay untouched.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Orphan generated frontend slices and shells are deleted while hand-authored files stay")]
    public void OrphanGeneratedFrontendSlicesAndShellsAreDeleted()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.ReplaceFrontends(temp.Path);
        SyncCommandTests.AppendGenerate(temp.Path, """
            sync:
            - kind: screen-data-slices
              stack: svelte
              path: apps/web/src/lib/screens/{screen}
            - kind: screen-forms
              stack: svelte
              path: apps/web/src/lib/screens/{screen}
            - kind: screen-shells
              stack: svelte
              path: apps/web/src/lib/components/blocks
            """);

        var sliceDir = Path.Combine(temp.Path, "apps", "web", "src", "lib", "screens", "loan-list");
        var blocksDir = Path.Combine(temp.Path, "apps", "web", "src", "lib", "components", "blocks");
        Directory.CreateDirectory(sliceDir);
        Directory.CreateDirectory(blocksDir);

        var orphanQueries = Path.Combine(sliceDir, "queries.generated.ts");
        var orphanForms = Path.Combine(sliceDir, "forms.generated.svelte.ts");
        var handSlice = Path.Combine(sliceDir, "custom-helpers.ts");
        var orphanShell = Path.Combine(blocksDir, "ListScreenShell.generated.svelte");
        var handShell = Path.Combine(blocksDir, "CustomHeader.svelte");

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

    /// <summary>ClockAbstractionOf maps time-provider, execution-context, and handled-clock to their exact expressions.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "ClockAbstractionOf resolves all three clock expressions")]
    public void ClockAbstractionOfResolvesAllThreeClocks()
    {
        Assert.Equal(("TimeProvider", "_timeProvider", "_timeProvider.GetUtcNow()"), SyncPlan.ClockAbstractionOf(null));
        Assert.Equal(("TimeProvider", "_timeProvider", "_timeProvider.GetUtcNow()"), SyncPlan.ClockAbstractionOf("time-provider"));
        Assert.Equal(("IExecutionContext", "_executionContext", "_executionContext.HandledAt"), SyncPlan.ClockAbstractionOf("execution-context"));
        Assert.Equal(("IHandledClock", "_handledClock", "_handledClock.Now"), SyncPlan.ClockAbstractionOf("handled-clock"));
    }

    /// <summary>Factory ownership SyncTarget options, new sync kinds, and SyncBuildOptions filters parse and apply cleanly.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Factory ownership SyncTarget options, new kinds, and SyncBuildOptions parse cleanly")]
    public void FactoryOwnershipSyncOptionsAndNewKindsParseCleanly()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.ReplaceFrontends(temp.Path);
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
        Assert.Equal("UnknownRecordDomainException", config.Sync.Single(t => t.Kind == "command-handlers").NotFoundException);
        Assert.Equal("IActingAccount", config.Sync.Single(t => t.Kind == "use-case-messages").ActingAccountInterface);
        Assert.Equal("actingAccountId", config.Sync.Single(t => t.Kind == "use-case-messages").ActingAccountClaimInput);
        var marten = config.Sync.Single(t => t.Kind == "marten-repositories");
        Assert.Equal("", marten.ClassPrefix);
        Assert.False(marten.EmitBaseTypes);
        Assert.Equal("factory-with-id", marten.LoadRequiredStyle);
        Assert.True(marten.EmitStoreAll);
        var webapi = config.Sync.Single(t => t.Kind == "webapi-transport");
        Assert.Equal("RequestModel", webapi.RequestSuffix);
        Assert.Equal("ResponseModel", webapi.ResponseSuffix);
        Assert.Equal("from-method", webapi.SessionIdConversion);
        Assert.True(webapi.NullableSession);
        Assert.Equal("ok-only", webapi.ReturnStyle);
        Assert.Equal("@library/ui/floorplans", config.Sync.Single(t => t.Kind == "screen-shells").FloorplanImport);
        Assert.Contains(config.Sync, t => t.Kind == "withheld-tests");
        Assert.Contains(config.Sync, t => t.Kind == "stored-contracts");
    }
}
