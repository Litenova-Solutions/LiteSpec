using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>
///     Proves the structured-selection and defaults widenings: a job declaring a structured
///     <c>selection</c> and/or literal <c>defaults</c> renders a complete fan-out worker that
///     selects due identities with tracking disabled and a bounded take, builds its target
///     command from each identity and the defaults, and dispatches through
///     <c>ICommandMediator</c> with no hollow stub; a sweep declaring a <c>where</c>
///     predicate selects through that predicate and dispatches with its defaults; and tenant-scoped
///     aggregates render a scope-owner lookup and a module organizer-data eraser.
/// </summary>
/// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
public sealed class RecurringJobsAndPlumbingWideningsTests
{
    /// <summary>A fan-out-worker job with a structured deadline selection and defaults renders its schedule plus a runnable fan-out worker selecting with <c>AsNoTracking()</c> and <c>Take(batchSize)</c> and dispatching the defaults-built command.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void FanOutWorkerJobWithStructuredSelectionAndDefaultsRendersRunnableWorker()
    {
        using var temp = ModelFixture.Prepare("small");
        SetPersistence(temp.Path, "postgresql", "efcore");
        var model = JobSelectionModel(temp.Path);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "recurring-jobs"));

        Assert.Empty(plan.Errors);
        Assert.Contains(plan.Files, file => file.AbsolutePath.EndsWith("ExpireStaleSubscriptionsSchedule.generated.cs", StringComparison.Ordinal));

        var worker = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ExpireStaleSubscriptionsFanOutWorker.generated.cs", StringComparison.Ordinal));
        Assert.Contains("internal sealed class ExpireStaleSubscriptionsFanOutWorker", worker.Content, StringComparison.Ordinal);
        Assert.Contains("ICommandMediator _commands", worker.Content, StringComparison.Ordinal);
        Assert.Contains("_readContext.Set<Subscription>().AsNoTracking()", worker.Content, StringComparison.Ordinal);
        Assert.Contains("candidate.ExpiresAt <= cutoff", worker.Content, StringComparison.Ordinal);
        Assert.Contains(".OrderBy(candidate => candidate.ExpiresAt)", worker.Content, StringComparison.Ordinal);
        Assert.Contains("var batchSize = 100;", worker.Content, StringComparison.Ordinal);
        Assert.Contains(".Take(batchSize)", worker.Content, StringComparison.Ordinal);
        Assert.Contains("new ExpireSubscriptionCommand(itemId, \"expired\")", worker.Content, StringComparison.Ordinal);
        Assert.Contains("_commands.SendAsync(new ExpireSubscriptionCommand(itemId, \"expired\"), settings, cancellationToken)", worker.Content, StringComparison.Ordinal);
        Assert.Contains("ExecutionIdentity.System", worker.Content, StringComparison.Ordinal);
        Assert.Contains("return processed;", worker.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("NotImplementedException", worker.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("// TODO", worker.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("command = null", worker.Content, StringComparison.Ordinal);
    }

    /// <summary>A job selection declaring a <c>where</c> predicate selects through its translation over the candidate, with <c>now</c> bound from the handled clock.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void JobWhereSelectionTranslatesToCandidatePredicateInWorker()
    {
        using var temp = ModelFixture.Prepare("small");
        SetPersistence(temp.Path, "postgresql", "efcore");
        var model = JobWhereModel(temp.Path);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "recurring-jobs"));

        Assert.Empty(plan.Errors);

        var worker = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ExpireStaleSubscriptionsFanOutWorker.generated.cs", StringComparison.Ordinal));
        Assert.Contains("candidate.State == \"Pending\" && candidate.ExpiresAt <= now", worker.Content, StringComparison.Ordinal);
        Assert.Contains("var now = _handledClock.Now;", worker.Content, StringComparison.Ordinal);
        Assert.Contains("IHandledClock _handledClock", worker.Content, StringComparison.Ordinal);
        Assert.Contains("_readContext.Set<Subscription>().AsNoTracking()", worker.Content, StringComparison.Ordinal);
        Assert.Contains("new ExpireSubscriptionCommand(itemId, \"expired\")", worker.Content, StringComparison.Ordinal);
    }

    /// <summary>A fan-out job selection declaring a <c>where</c> predicate in a project whose platform declares no handled clock binds <c>now</c> from an injected <c>TimeProvider</c>.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void JobWhereSelectionWithoutHandledClockBindsNowFromTimeProvider()
    {
        using var temp = ModelFixture.Prepare("small");
        var platformDir = Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform");
        Directory.CreateDirectory(platformDir);
        File.WriteAllText(Path.Combine(platformDir, "Library.Platform.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\" />\n");
        SetPersistence(temp.Path, "postgresql", "efcore");
        var model = JobWhereModel(temp.Path);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "recurring-jobs"));

        Assert.Empty(plan.Errors);

        var worker = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ExpireStaleSubscriptionsFanOutWorker.generated.cs", StringComparison.Ordinal));
        Assert.Contains("candidate.State == \"Pending\" && candidate.ExpiresAt <= now", worker.Content, StringComparison.Ordinal);
        Assert.Contains("var now = _timeProvider.GetUtcNow();", worker.Content, StringComparison.Ordinal);
        Assert.Contains("TimeProvider _timeProvider", worker.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("IHandledClock", worker.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("Platform.Persistence.Clock", worker.Content, StringComparison.Ordinal);
    }

    /// <summary>The <c>where</c> translation escapes single-quoted text, prefixes fields, and refuses characters outside the closed predicate alphabet.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void WhereTranslationPrefixesFieldsQuotesTextAndRefusesUnsupportedCharacters()
    {
        var translated = RecurringJobsRenderer.TranslateWherePredicate(
            "State == 'Pending' && ExpiresAt <= now && !RetentionHoldActive",
            "candidate",
            "now");

        Assert.Equal("candidate.State == \"Pending\" && candidate.ExpiresAt <= now && !candidate.RetentionHoldActive", translated);

        var refused = RecurringJobsRenderer.TranslateWherePredicate(
            "State == 'Pending'; DropEverything()",
            "candidate",
            "now",
            out var error);

        Assert.Null(refused);
        Assert.Contains("unsupported character", error, StringComparison.Ordinal);
    }

    /// <summary>A scheduled job whose command requires an input the job declares in <c>defaults</c> constructs that command directly in its registration and renders a defaults-only fan-out worker with no stub.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ScheduledJobDefaultsBindRequiredCommandInputInRegistrationAndWorker()
    {
        using var temp = ModelFixture.Prepare("small");
        var command = TestModel.Record(
            "use-case",
            "use-case/lending.notify-subscription-owner",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "subscriptions", "use-cases", "notify-subscription-owner", "notify-subscription-owner.yaml"),
            """{"title": "Notify Subscription Owner", "summary": "Notifies the owner.", "kind": "command", "inputs": [{"name": "reason", "type": "text", "required": true, "origin": "caller"}]}""");
        var job = TestModel.Record(
            "job",
            "job/lending.notify-subscription-owners",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "jobs", "notify-subscription-owners", "notify-subscription-owners.yaml"),
            """{"title": "Notify Subscription Owners", "kind": "scheduled", "schedule": {"every": "PT15M"}, "defaults": {"reason": "renewal-due"}, "effects": [{"runs": "use-case/lending.notify-subscription-owner"}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), command, job);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "recurring-jobs"));

        Assert.Empty(plan.Errors);

        var registration = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("NotifySubscriptionOwnersRecurringRegistration.generated.cs", StringComparison.Ordinal));
        Assert.Contains("return new NotifySubscriptionOwnerCommand(\"renewal-due\");", registration.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("command = null", registration.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("?? throw new InvalidOperationException", registration.Content, StringComparison.Ordinal);

        var worker = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("NotifySubscriptionOwnersFanOutWorker.generated.cs", StringComparison.Ordinal));
        Assert.Contains("await _commands.SendAsync(new NotifySubscriptionOwnerCommand(\"renewal-due\"), settings, cancellationToken)", worker.Content, StringComparison.Ordinal);
        Assert.Contains("return 1;", worker.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("IReadDbContext", worker.Content, StringComparison.Ordinal);
    }

    /// <summary>A job declaring a plain-string selection keeps its legacy registration shape and renders no fan-out worker.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PlainStringSelectionKeepsLegacyRegistrationWithoutWorker()
    {
        using var temp = ModelFixture.Prepare("small");
        var command = TestModel.Record(
            "use-case",
            "use-case/lending.send-due-reminders",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "reminders", "use-cases", "send-due-reminders", "send-due-reminders.yaml"),
            """{"title": "Send Due Reminders", "summary": "Sends reminders.", "kind": "command", "inputs": []}""");
        var job = TestModel.Record(
            "job",
            "job/lending.send-due-reminders",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "jobs", "send-due-reminders", "send-due-reminders.yaml"),
            """{"title": "Send Due Reminders", "kind": "scheduled", "schedule": {"every": "PT5M"}, "selection": "nightly-expired-reminders", "effects": [{"runs": "use-case/lending.send-due-reminders"}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), command, job);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "recurring-jobs"));

        Assert.Empty(plan.Errors);
        Assert.Contains(plan.Files, file => file.AbsolutePath.EndsWith("SendDueRemindersRecurringRegistration.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.Contains("FanOutWorker", StringComparison.Ordinal));
    }

    /// <summary>An EF Core dispatch sweep declaring a <c>where</c> selection and <c>defaults</c> selects through the translated predicate with tracking disabled and dispatches its target command built from the identity and the defaults.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SweepWhereAndDefaultsSelectWithTrackingDisabledAndDispatchDefaultsBuiltCommand()
    {
        using var temp = ModelFixture.Prepare("small");
        SetPersistence(temp.Path, "postgresql", "efcore");
        var aggregate = TestModel.Record(
            "aggregate",
            "aggregate/lending.subscription",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "subscriptions", "subscription.yaml"),
            """{"title": "Subscription", "summary": "A subscription.", "states": [{"name": "active", "meaning": "Active."}], "transitions": []}""");
        var target = TestModel.Record(
            "use-case",
            "use-case/lending.erase-subscription-personal-data",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "subscriptions", "use-cases", "erase-subscription-personal-data", "erase-subscription-personal-data.yaml"),
            """{"title": "Erase Subscription Personal Data", "summary": "Erases personal data.", "kind": "command", "writes": ["aggregate/lending.subscription"], "inputs": [{"name": "subscriptionId", "type": "id", "identifies": "aggregate/lending.subscription", "required": true, "origin": "caller"}, {"name": "reason", "type": "text", "required": true, "origin": "caller"}]}""");
        var sweep = TestModel.Record(
            "use-case",
            "use-case/lending.erase-expired-subscription-data",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "subscriptions", "use-cases", "erase-expired-subscription-data", "erase-expired-subscription-data.yaml"),
            """{"title": "Erase Expired Subscription Data", "summary": "Erases expired subscriptions.", "kind": "command", "writes": ["aggregate/lending.subscription"], "inputs": [{"name": "limit", "type": "integer", "required": true, "origin": "caller"}], "outputs": [{"name": "erased", "type": "integer"}], "sweep": {"mode": "dispatch", "aggregate": "aggregate/lending.subscription", "limitInput": "limit", "dispatches": "use-case/lending.erase-subscription-personal-data", "targetInput": "subscriptionId", "continueOnRefusal": true, "resultCountOutput": "erased", "defaults": {"reason": "expired"}, "selection": {"kind": "deadline", "where": "ExpiresAt <= now && PersonalDataErasedAt == null"}}}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), aggregate, target, sweep);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "sweep-persistence"));

        Assert.Empty(plan.Errors);

        var reader = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("EfCoreSubscriptionErasureSelectionReader.generated.cs", StringComparison.Ordinal));
        Assert.Contains("_readContext.Set<Subscription>().AsNoTracking()", reader.Content, StringComparison.Ordinal);
        Assert.Contains("candidate.ExpiresAt <= cutoff && candidate.PersonalDataErasedAt == null", reader.Content, StringComparison.Ordinal);
        Assert.Contains(".Take(limit)", reader.Content, StringComparison.Ordinal);

        var handler = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("EraseExpiredSubscriptionDataCommandHandler.generated.cs", StringComparison.Ordinal));
        Assert.Contains("new EraseSubscriptionPersonalDataCommand(itemId, \"expired\")", handler.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("NotImplementedException", handler.Content, StringComparison.Ordinal);
    }

    /// <summary>A tenant-scoped aggregate under EF Core renders its scope-owner lookup over the read context with tracking disabled and its module eraser invoking <c>EraseWorkspaceAsync</c> per aggregate.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EfCoreTenantScopedAggregateRendersScopeOwnerWithAsNoTrackingAndEraserWithEraseWorkspace()
    {
        using var temp = ModelFixture.Prepare("small");
        SetPersistence(temp.Path, "postgresql", "efcore");
        var model = TenantScopedModel(temp.Path);
        var target = new SyncTarget("efcore-repositories", "dotnet", "apps/api/src/Modules/Library.{Module}", "Library.{Module}", "efcore");

        var files = ScopeOwnerAndEraserRenderer.Render(model, target);

        var owner = Assert.Single(files, file => file.AbsolutePath.EndsWith("EfCoreSubscriptionScopeOwner.generated.cs", StringComparison.Ordinal));
        Assert.Contains("internal sealed class EfCoreSubscriptionScopeOwner", owner.Content, StringComparison.Ordinal);
        Assert.Contains("private readonly IReadDbContext _readContext;", owner.Content, StringComparison.Ordinal);
        Assert.Contains("_readContext.Set<Subscription>().AsNoTracking()", owner.Content, StringComparison.Ordinal);
        Assert.Contains(".Where(candidate => candidate.Id == id)", owner.Content, StringComparison.Ordinal);
        Assert.Contains(".Select(candidate => (Guid?)candidate.TenantId)", owner.Content, StringComparison.Ordinal);
        Assert.Contains("Task<Guid?> FindOwnerIdAsync(SubscriptionId id", owner.Content, StringComparison.Ordinal);
        Assert.Contains("Task<Guid?> FindOrganizerIdAsync(Guid recordId", owner.Content, StringComparison.Ordinal);
        Assert.Contains("SubscriptionId.From(recordId)", owner.Content, StringComparison.Ordinal);
        Assert.Contains("/// <implements>aggregate/lending.subscription</implements>", owner.Content, StringComparison.Ordinal);

        var eraser = Assert.Single(files, file => file.AbsolutePath.EndsWith("EfCoreLendingOrganizerDataEraser.generated.cs", StringComparison.Ordinal));
        Assert.Contains("internal sealed class EfCoreLendingOrganizerDataEraser", eraser.Content, StringComparison.Ordinal);
        Assert.Contains("_dbContext.EraseWorkspaceAsync<Subscription>(organizerId, cancellationToken)", eraser.Content, StringComparison.Ordinal);
        Assert.Contains("public string Kind => \"lending\";", eraser.Content, StringComparison.Ordinal);
        Assert.Contains("Task<int> EraseAsync(Guid organizerId", eraser.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("NotImplementedException", eraser.Content, StringComparison.Ordinal);
    }

    /// <summary>A tenant-scoped aggregate under Marten renders its scope-owner lookup over the query session and an eraser staging deletes on the session.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void MartenTenantScopedAggregateRendersSessionScopeOwnerAndEraser()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = TenantScopedModel(temp.Path);
        var target = new SyncTarget("marten-repositories", "dotnet", "apps/api/src/Modules/Library.{Module}", "Library.{Module}", "marten");

        var files = ScopeOwnerAndEraserRenderer.Render(model, target);

        var owner = Assert.Single(files, file => file.AbsolutePath.EndsWith("MartenSubscriptionScopeOwner.generated.cs", StringComparison.Ordinal));
        Assert.Contains("private readonly IQuerySession _session;", owner.Content, StringComparison.Ordinal);
        Assert.Contains("_session.Query<Subscription>()", owner.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("AsNoTracking", owner.Content, StringComparison.Ordinal);

        var eraser = Assert.Single(files, file => file.AbsolutePath.EndsWith("MartenLendingOrganizerDataEraser.generated.cs", StringComparison.Ordinal));
        Assert.Contains("internal sealed class MartenLendingOrganizerDataEraser", eraser.Content, StringComparison.Ordinal);
        Assert.Contains("candidate.TenantId == organizerId", eraser.Content, StringComparison.Ordinal);
        Assert.Contains("_session.Delete(item);", eraser.Content, StringComparison.Ordinal);
    }

    /// <summary>An aggregate with no tenant property renders no scope owner and no eraser.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void NonTenantScopedAggregateRendersNoScopeOwnerOrEraser()
    {
        using var temp = ModelFixture.Prepare("small");
        SetPersistence(temp.Path, "postgresql", "efcore");
        var aggregate = TestModel.Record(
            "aggregate",
            "aggregate/lending.subscription",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "subscriptions", "subscription.yaml"),
            """{"title": "Subscription", "summary": "A subscription.", "states": [{"name": "active", "meaning": "Active."}], "transitions": [], "fields": [{"name": "label", "type": "text"}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), aggregate);
        var target = new SyncTarget("efcore-repositories", "dotnet", "apps/api/src/Modules/Library.{Module}", "Library.{Module}", "efcore");

        var files = ScopeOwnerAndEraserRenderer.Render(model, target);

        Assert.Empty(files);
    }

    /// <summary>Scope owner generation prefers the owning module's Contracts ID over an alphabetically earlier foreign module declaring a namesake ID.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ScopeOwnerPrefersOwningModuleIdOverForeignNamesake()
    {
        using var temp = ModelFixture.Prepare("small");
        SetPersistence(temp.Path, "postgresql", "efcore");

        var foreignIdDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Alpha.Contracts", "Reviews", "Identifiers");
        var owningContractsDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending.Contracts");
        var owningIdDir = Path.Combine(owningContractsDir, "Subscriptions");
        Directory.CreateDirectory(foreignIdDir);
        Directory.CreateDirectory(owningIdDir);
        File.WriteAllText(Path.Combine(owningContractsDir, "Library.Lending.Contracts.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\" />\n");
        File.WriteAllText(Path.Combine(foreignIdDir, "SubscriptionId.cs"), "namespace Library.Alpha.Contracts.Reviews.Identifiers;\npublic readonly record struct SubscriptionId;\n");
        File.WriteAllText(Path.Combine(owningIdDir, "SubscriptionId.generated.cs"), "namespace Library.Lending.Contracts;\npublic readonly record struct SubscriptionId;\n");

        var model = TenantScopedModel(temp.Path);
        var target = new SyncTarget("efcore-repositories", "dotnet", "apps/api/src/Modules/Library.{Module}", "Library.{Module}", "efcore");

        var files = ScopeOwnerAndEraserRenderer.Render(model, target);

        var owner = Assert.Single(files, file => file.AbsolutePath.EndsWith("EfCoreSubscriptionScopeOwner.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Library.Lending.Contracts;", owner.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("Library.Alpha.Contracts.Reviews.Identifiers", owner.Content, StringComparison.Ordinal);
    }

    /// <summary>Adapter-to-port matching never binds an adapter to another module's private Ports folder, preferring shared or Contracts ports instead.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void MatchAdapterPortIgnoresForeignModulePrivatePorts()
    {
        var adapter = new LiteSpec.Cli.Model.Code.MarkedElement(
            LiteSpec.Model.CodeKind.Adapter,
            "ViesVatRegistryAdapter",
            null,
            "apps/api/src/Modules/Library.Billing/Infrastructure/VatRegistry/ViesVatRegistryAdapter.cs",
            1,
            [new LiteSpec.Cli.Model.Code.CodeMark("external-system/vat-registry", LiteSpec.Model.MarkStyle.Xml, LiteSpec.Model.MarkVerb.Implements, "apps/api/src/Modules/Library.Billing/Infrastructure/VatRegistry/ViesVatRegistryAdapter.cs", 1)],
            InTests: false);

        var foreignPrivatePort = new LiteSpec.Cli.Model.Code.MarkedElement(
            LiteSpec.Model.CodeKind.Port,
            "IVatRegistry",
            null,
            "apps/api/src/Modules/Library.Organizations/Ports/VatRegistry/IVatRegistry.generated.cs",
            1,
            [new LiteSpec.Cli.Model.Code.CodeMark("external-system/vat-registry", LiteSpec.Model.MarkStyle.Xml, LiteSpec.Model.MarkVerb.Implements, "apps/api/src/Modules/Library.Organizations/Ports/VatRegistry/IVatRegistry.generated.cs", 1)],
            InTests: false);

        var sharedPort = new LiteSpec.Cli.Model.Code.MarkedElement(
            LiteSpec.Model.CodeKind.Port,
            "IVatRegistry",
            null,
            "apps/api/src/Library.Capabilities/Vat/IVatRegistry.cs",
            1,
            [],
            InTests: false);

        var baseTypes = new HashSet<string>(StringComparer.Ordinal) { "IVatRegistry" };

        var matchedWithOnlyForeign = SyncPlan.MatchAdapterPort(adapter, [foreignPrivatePort], baseTypes);
        Assert.Null(matchedWithOnlyForeign);

        var matchedWithShared = SyncPlan.MatchAdapterPort(adapter, [foreignPrivatePort, sharedPort], baseTypes);
        Assert.NotNull(matchedWithShared);
        Assert.Equal(sharedPort.File, matchedWithShared.File);
    }

    /// <summary>Builds the fan-out job model: a subscription aggregate, its expire command taking the subscription identity and a reason, and a fan-out job selecting due subscriptions by deadline with the reason defaulted.</summary>
    /// <param name="root">The fixture repository root path.</param>
    /// <returns>The constructed project model.</returns>
    private static LiteSpec.Cli.Model.ProjectModel JobSelectionModel(string root)
    {
        var aggregate = TestModel.Record(
            "aggregate",
            "aggregate/lending.subscription",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "subscriptions", "subscription.yaml"),
            """{"title": "Subscription", "summary": "A subscription.", "states": [{"name": "active", "meaning": "Active."}], "transitions": [], "indexes": [{"name": "subscription-expiry", "fields": ["expiresAt"]}]}""");
        var command = TestModel.Record(
            "use-case",
            "use-case/lending.expire-subscription",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "subscriptions", "use-cases", "expire-subscription", "expire-subscription.yaml"),
            """{"title": "Expire Subscription", "summary": "Expires one subscription.", "kind": "command", "writes": ["aggregate/lending.subscription"], "inputs": [{"name": "subscriptionId", "type": "id", "identifies": "aggregate/lending.subscription", "required": true, "origin": "caller"}, {"name": "reason", "type": "text", "required": true, "origin": "caller"}]}""");
        var job = TestModel.Record(
            "job",
            "job/lending.expire-stale-subscriptions",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "jobs", "expire-stale-subscriptions", "expire-stale-subscriptions.yaml"),
            """{"title": "Expire Stale Subscriptions", "kind": "fan-out-worker", "batchSize": 100, "schedule": {"every": "PT15M"}, "selection": {"kind": "deadline", "aggregate": "aggregate/lending.subscription", "timestampField": "expiresAt", "orderBy": "expiresAt"}, "defaults": {"reason": "expired"}, "effects": [{"runs": "use-case/lending.expire-subscription"}]}""");
        return TestModel.Model(TestModel.Config(root), aggregate, command, job);
    }

    /// <summary>Builds the <c>where</c> job model: the subscription aggregate and expire command of the deadline model with a fan-out job selecting by a declared <c>where</c> predicate.</summary>
    /// <param name="root">The fixture repository root path.</param>
    /// <returns>The constructed project model.</returns>
    private static LiteSpec.Cli.Model.ProjectModel JobWhereModel(string root)
    {
        var aggregate = TestModel.Record(
            "aggregate",
            "aggregate/lending.subscription",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "subscriptions", "subscription.yaml"),
            """{"title": "Subscription", "summary": "A subscription.", "states": [{"name": "active", "meaning": "Active."}], "transitions": []}""");
        var command = TestModel.Record(
            "use-case",
            "use-case/lending.expire-subscription",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "subscriptions", "use-cases", "expire-subscription", "expire-subscription.yaml"),
            """{"title": "Expire Subscription", "summary": "Expires one subscription.", "kind": "command", "writes": ["aggregate/lending.subscription"], "inputs": [{"name": "subscriptionId", "type": "id", "identifies": "aggregate/lending.subscription", "required": true, "origin": "caller"}, {"name": "reason", "type": "text", "required": true, "origin": "caller"}]}""");
        var job = TestModel.Record(
            "job",
            "job/lending.expire-stale-subscriptions",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "jobs", "expire-stale-subscriptions", "expire-stale-subscriptions.yaml"),
            """{"title": "Expire Stale Subscriptions", "kind": "fan-out-worker", "batchSize": 25, "schedule": {"every": "PT15M"}, "selection": {"aggregate": "aggregate/lending.subscription", "where": "State == 'Pending' && ExpiresAt <= now"}, "defaults": {"reason": "expired"}, "effects": [{"runs": "use-case/lending.expire-subscription"}]}""");
        return TestModel.Model(TestModel.Config(root), aggregate, command, job);
    }

    /// <summary>Builds the tenant-scoped model: one subscription aggregate declaring a tenant identity covered by a tenant-scoped index.</summary>
    /// <param name="root">The fixture repository root path.</param>
    /// <returns>The constructed project model.</returns>
    private static LiteSpec.Cli.Model.ProjectModel TenantScopedModel(string root)
    {
        var aggregate = TestModel.Record(
            "aggregate",
            "aggregate/lending.subscription",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "subscriptions", "subscription.yaml"),
            """{"title": "Subscription", "summary": "A subscription.", "states": [{"name": "active", "meaning": "Active."}], "transitions": [], "fields": [{"name": "tenantId", "type": "id"}], "indexes": [{"name": "subscription-tenant", "fields": ["tenantId"], "tenantScoped": true}]}""");
        return TestModel.Model(TestModel.Config(root), aggregate);
    }

    /// <summary>Sets the prepared project persistence binding through stackConfig.dotnet.persistence in its project.yaml.</summary>
    /// <param name="root">The fixture repository root path.</param>
    /// <param name="provider">The database provider name.</param>
    /// <param name="orm">The ORM name.</param>
    private static void SetPersistence(string root, string provider, string orm)
    {
        var path = Path.Combine(root, ".litespec", "project.yaml");
        var text = File.ReadAllText(path);
        var anchorText = "  dotnet:\n";
        var index = text.IndexOf(anchorText, StringComparison.Ordinal);
        Assert.True(index >= 0, "project.yaml must declare stackConfig dotnet");
        text = text[..(index + anchorText.Length)]
            + $"    persistence:\n      provider: {provider}\n      orm: {orm}\n"
            + text[(index + anchorText.Length)..];
        File.WriteAllText(path, text);
    }

    /// <summary>Module wiring automatically registers every generated notification dispatcher as a scoped service in AddGeneratedServices.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ModuleWiringRegistersGeneratedNotificationDispatchers()
    {
        using var temp = ModelFixture.Prepare("small");
        var messengerFolder = Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform", "Messaging");
        Directory.CreateDirectory(messengerFolder);
        File.WriteAllText(
            Path.Combine(messengerFolder, "IMessenger.cs"),
            "using System.Collections.Generic;\nusing System.Threading;\nusing System.Threading.Tasks;\n\nnamespace Library.Platform.Messaging;\n\npublic sealed record NotificationEnvelope(string TemplateKey, IReadOnlyList<string> Channels, string? ConsentRule, string Locale, string DeduplicationKey, IReadOnlyList<string> Audience, IReadOnlyDictionary<string, string> Parameters);\n\npublic interface IMessenger { Task SendAsync(NotificationEnvelope envelope, CancellationToken cancellationToken = default); }\n");

        var mailFolder = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "external-systems", "mail");
        Directory.CreateDirectory(mailFolder);
        File.WriteAllText(
            Path.Combine(mailFolder, "mail.yaml"),
            """
            type: external-system
            id: external-system/mail
            summary: Sends the mail.
            vendor: Fixture mail
            represents: actor/reader
            """);

        var notificationFolder = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "notifications", "due-reminder");
        Directory.CreateDirectory(notificationFolder);
        File.WriteAllText(
            Path.Combine(notificationFolder, "due-reminder.yaml"),
            """
            type: notification
            id: notification/lending.due-reminder
            title: Due Reminder
            summary: Reminds a borrower when a loan is due.
            template: due-reminder-borrower
            audience:
              - actor/reader
            channels:
              - email
            via: external-system/mail
            frequency: once
            deduplicationKey: due-reminder:{loanId}
            parameters:
              - loanId
            typedParameters:
              - name: loanId
                type: text
                required: true
            locale: en
            """);

        var config = ConsumerRoot.Open(temp.Path, json: false, out _)!;
        var model = LiteSpec.Cli.Model.ModelBuilder.Build(config);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "module-wiring"));

        Assert.Empty(plan.Errors);
        var wiring = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LendingModuleWiring.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Library.Lending.Application.Notifications.DueReminder;", wiring.Content, StringComparison.Ordinal);
        Assert.Contains("services.AddScoped<DueReminderNotificationDispatcher, DueReminderNotificationDispatcher>();", wiring.Content, StringComparison.Ordinal);
    }
}
