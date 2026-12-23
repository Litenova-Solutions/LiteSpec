using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks;
using LiteSpec.Cli.Model.Checks.Behavior;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Tests declarative sweep generation (dispatch mode, custom readers, custom dispatchers) and system-command-derived-id checks.</summary>
public sealed class SweepPersistenceSyncTests
{
    /// <summary>A dispatch sweep with retention-cutoff generates port interface, Marten reader, and handler.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DispatchRetentionCutoffSweepGeneratesPortReaderAndHandler()
    {
        using var temp = ModelFixture.Prepare("small");
        var aggregate = TestModel.Record(
            "aggregate",
            "aggregate/lending.subscription",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "subscriptions", "subscription.yaml"),
            """{"title": "Subscription", "summary": "A subscription.", "states": [{"name": "active", "meaning": "Active."}], "transitions": []}""");
        var target = TestModel.Record(
            "use-case",
            "use-case/lending.erase-subscription-personal-data",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "subscriptions", "use-cases", "erase-subscription-personal-data", "erase-subscription-personal-data.yaml"),
            """{"title": "Erase Subscription Personal Data", "summary": "Erases personal data.", "kind": "command", "writes": ["aggregate/lending.subscription"], "inputs": [{"name": "subscriptionId", "type": "id", "identifies": "aggregate/lending.subscription", "required": true, "origin": "caller"}]}""");
        var sweep = TestModel.Record(
            "use-case",
            "use-case/lending.erase-expired-subscription-data",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "subscriptions", "use-cases", "erase-expired-subscription-data", "erase-expired-subscription-data.yaml"),
            """{"title": "Erase Expired Subscription Data", "summary": "Erases expired subscriptions.", "kind": "command", "writes": ["aggregate/lending.subscription"], "inputs": [{"name": "limit", "type": "integer", "required": true, "origin": "caller"}], "outputs": [{"name": "erased", "type": "integer"}, {"name": "limit", "type": "integer"}, {"name": "hasMoreWork", "type": "boolean"}], "sweep": {"mode": "dispatch", "aggregate": "aggregate/lending.subscription", "limitInput": "limit", "dispatches": "use-case/lending.erase-subscription-personal-data", "targetInput": "subscriptionId", "continueOnRefusal": true, "resultCountOutput": "erased", "hasMoreWorkOutput": "hasMoreWork", "selection": {"kind": "retention-cutoff", "timestampField": "startedAt", "window": "P7Y", "excludeErasedField": "personalDataErasedAt", "excludeHoldField": "retentionHoldActive", "orderBy": "startedAt"}}}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), aggregate, target, sweep);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "sweep-persistence"));

        Assert.Empty(plan.Errors);
        Assert.Equal(3, plan.Files.Count);
        Assert.Contains(plan.Files, f => f.AbsolutePath.EndsWith("ISubscriptionErasureSelectionReader.generated.cs", StringComparison.Ordinal));
        Assert.Contains(plan.Files, f => f.AbsolutePath.EndsWith("MartenSubscriptionErasureSelectionReader.generated.cs", StringComparison.Ordinal));
        var handler = Assert.Single(plan.Files, f => f.AbsolutePath.EndsWith("EraseExpiredSubscriptionDataCommandHandler.generated.cs", StringComparison.Ordinal));
        Assert.Contains("_handledClock.Now.AddYears(-7)", handler.Content, StringComparison.Ordinal);
        Assert.Contains("new EraseSubscriptionPersonalDataCommand(itemId)", handler.Content, StringComparison.Ordinal);
        Assert.Contains("due.Count >= command.Limit", handler.Content, StringComparison.Ordinal);
    }

    /// <summary>A dispatch sweep in a project whose platform declares no handled clock generates a handler over an injected <c>TimeProvider</c> with no clock using.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DispatchSweepWithoutHandledClockGeneratesTimeProviderHandler()
    {
        using var temp = ModelFixture.Prepare("small");
        var platformDir = Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform");
        Directory.CreateDirectory(platformDir);
        File.WriteAllText(Path.Combine(platformDir, "Library.Platform.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\" />\n");
        var aggregate = TestModel.Record(
            "aggregate",
            "aggregate/lending.subscription",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "subscriptions", "subscription.yaml"),
            """{"title": "Subscription", "summary": "A subscription.", "states": [{"name": "active", "meaning": "Active."}], "transitions": []}""");
        var target = TestModel.Record(
            "use-case",
            "use-case/lending.erase-subscription-personal-data",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "subscriptions", "use-cases", "erase-subscription-personal-data", "erase-subscription-personal-data.yaml"),
            """{"title": "Erase Subscription Personal Data", "summary": "Erases personal data.", "kind": "command", "writes": ["aggregate/lending.subscription"], "inputs": [{"name": "subscriptionId", "type": "id", "identifies": "aggregate/lending.subscription", "required": true, "origin": "caller"}], "outputs": [{"name": "erased", "type": "integer"}]}""");
        var sweep = TestModel.Record(
            "use-case",
            "use-case/lending.erase-expired-subscription-data",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "subscriptions", "use-cases", "erase-expired-subscription-data", "erase-expired-subscription-data.yaml"),
            """{"title": "Erase Expired Subscription Data", "summary": "Erases expired subscriptions.", "kind": "command", "writes": ["aggregate/lending.subscription"], "inputs": [{"name": "limit", "type": "integer", "required": true, "origin": "caller"}], "outputs": [{"name": "erased", "type": "integer"}, {"name": "limit", "type": "integer"}, {"name": "hasMoreWork", "type": "boolean"}], "sweep": {"mode": "dispatch", "aggregate": "aggregate/lending.subscription", "limitInput": "limit", "dispatches": "use-case/lending.erase-subscription-personal-data", "targetInput": "subscriptionId", "continueOnRefusal": true, "resultCountOutput": "erased", "hasMoreWorkOutput": "hasMoreWork", "selection": {"kind": "retention-cutoff", "timestampField": "startedAt", "window": "P7Y", "excludeErasedField": "personalDataErasedAt", "excludeHoldField": "retentionHoldActive", "orderBy": "startedAt"}}}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), aggregate, target, sweep);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "sweep-persistence"));

        Assert.Empty(plan.Errors);
        var handler = Assert.Single(plan.Files, f => f.AbsolutePath.EndsWith("EraseExpiredSubscriptionDataCommandHandler.generated.cs", StringComparison.Ordinal));
        Assert.Contains("private readonly TimeProvider _timeProvider;", handler.Content, StringComparison.Ordinal);
        Assert.Contains("TimeProvider timeProvider,", handler.Content, StringComparison.Ordinal);
        Assert.Contains("_timeProvider.GetUtcNow().AddYears(-7)", handler.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("IHandledClock", handler.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("Platform.Persistence.Clock", handler.Content, StringComparison.Ordinal);
    }

    /// <summary>A dispatch sweep with custom-reader generates port and handler without a Marten reader.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void CustomReaderSweepSkipsMartenReader()
    {
        using var temp = ModelFixture.Prepare("small");
        var target = TestModel.Record(
            "use-case",
            "use-case/lending.close-answer",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "answers", "use-cases", "close-answer", "close-answer.yaml"),
            """{"title": "Close Answer", "summary": "Closes an answer.", "kind": "command"}""");
        var sweep = TestModel.Record(
            "use-case",
            "use-case/lending.close-lapsed-answers",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "answers", "use-cases", "close-lapsed-answers", "close-lapsed-answers.yaml"),
            """{"title": "Close Lapsed Answers", "summary": "Closes lapsed answers.", "kind": "command", "inputs": [{"name": "limit", "type": "integer", "required": true, "origin": "caller"}], "outputs": [{"name": "closed", "type": "integer"}], "sweep": {"mode": "dispatch", "aggregate": "aggregate/lending.answer", "limitInput": "limit", "dispatches": "use-case/lending.close-answer", "resultCountOutput": "closed", "selection": {"kind": "custom-reader", "port": "ILapsedAnswerSelectionReader", "method": "ListLapsedAsync"}}}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), target, sweep);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "sweep-persistence"));

        Assert.Empty(plan.Errors);
        Assert.Equal(2, plan.Files.Count);
        Assert.Contains(plan.Files, f => f.AbsolutePath.EndsWith("ILapsedAnswerSelectionReader.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, f => f.AbsolutePath.Contains("MartenLapsedAnswerSelectionReader", StringComparison.Ordinal));
    }

    /// <summary>system-command-derived-id reports a non-HTTP system command whose identifying ID input uses origin: derived.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SystemCommandDerivedIdCheckFlagsDerivedIdentifyingInput()
    {
        using var temp = ModelFixture.Prepare("small");
        var command = TestModel.Record(
            "use-case",
            "use-case/lending.erase-loan-personal-data",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "erase-loan-personal-data", "erase-loan-personal-data.yaml"),
            """{"title": "Erase Loan Personal Data", "summary": "Erases loan.", "kind": "command", "access": {"grant": "system"}, "inputs": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "derived"}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), command);
        var findings = new List<Finding>();

        SweepChecks.RunSystemCommandDerivedId(model, findings);

        var finding = Assert.Single(findings);
        Assert.Equal("system-command-derived-id", finding.Code);
        Assert.Contains("origin: caller", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>An EF Core dispatch sweep (postgresql+efcore and sqlite+efcore) generates the EfCore selection reader over IReadDbContext and an EfCore service entry.</summary>
    /// <param name="provider">The database provider configured for the EF Core binding.</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory]
    [InlineData("postgresql")]
    [InlineData("sqlite")]
    public void EfCoreDispatchSweepGeneratesEfCoreReaderAndServiceEntry(string provider)
    {
        using var temp = ModelFixture.Prepare("small");
        SetPersistence(temp.Path, provider, "efcore");
        var model = SweepModel(temp.Path, IndexedAggregateJson, RetentionSelectionJson);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "sweep-persistence"));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, f => f.AbsolutePath.Contains("MartenSubscriptionErasureSelectionReader", StringComparison.Ordinal));
        var reader = Assert.Single(plan.Files, f => f.AbsolutePath.EndsWith("EfCoreSubscriptionErasureSelectionReader.generated.cs", StringComparison.Ordinal));
        Assert.Contains("internal sealed class EfCoreSubscriptionErasureSelectionReader : ISubscriptionErasureSelectionReader", reader.Content, StringComparison.Ordinal);
        Assert.Contains("private readonly IReadDbContext _readContext;", reader.Content, StringComparison.Ordinal);
        Assert.Contains("public EfCoreSubscriptionErasureSelectionReader(IReadDbContext readContext)", reader.Content, StringComparison.Ordinal);
        Assert.Contains("_readContext.Set<Subscription>().AsNoTracking()", reader.Content, StringComparison.Ordinal);
        Assert.Contains("candidate.StartedAt < cutoff", reader.Content, StringComparison.Ordinal);
        Assert.Contains("candidate.PersonalDataErasedAt == null", reader.Content, StringComparison.Ordinal);
        Assert.Contains("!candidate.RetentionHoldActive", reader.Content, StringComparison.Ordinal);
        Assert.Contains(".OrderBy(candidate => candidate.StartedAt)", reader.Content, StringComparison.Ordinal);
        Assert.Contains("if (limit <= 0)", reader.Content, StringComparison.Ordinal);

        var module = SweepPersistenceRenderer.TryParse(model.Records.Single(r => r.Id == "use-case/lending.erase-expired-subscription-data"), model)!.Module;
        var target = new SyncTarget("sweep-persistence", "dotnet", "apps/api/src/Product/Modules/Lending", "Product", "efcore");
        var entry = Assert.Single(SweepPersistenceRenderer.ServiceEntries(model, target, [module]));
        Assert.Equal("EfCoreSubscriptionErasureSelectionReader", entry.ImplementationName);
        Assert.Equal("ISubscriptionErasureSelectionReader", entry.InterfaceName);
    }

    /// <summary>An EF Core deadline sweep orders by the deadline field and selects with the inclusive cutoff comparison.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EfCoreDeadlineSweepUsesInclusiveCutoff()
    {
        using var temp = ModelFixture.Prepare("small");
        SetPersistence(temp.Path, "postgresql", "efcore");
        var model = SweepModel(temp.Path, IndexedAggregateJson, """{"kind": "deadline", "timestampField": "startedAt", "orderBy": "startedAt"}""");
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "sweep-persistence"));

        Assert.Empty(plan.Errors);
        var reader = Assert.Single(plan.Files, f => f.AbsolutePath.EndsWith("EfCoreSubscriptionErasureSelectionReader.generated.cs", StringComparison.Ordinal));
        Assert.Contains("candidate.StartedAt <= cutoff", reader.Content, StringComparison.Ordinal);
    }

    /// <summary>An EF Core sweep over a field no declared index maps records a sync error naming the field and aggregate and generates no reader.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EfCoreSweepOverUnindexedFieldRecordsSyncError()
    {
        using var temp = ModelFixture.Prepare("small");
        SetPersistence(temp.Path, "sqlite", "efcore");
        var model = SweepModel(temp.Path, PartiallyIndexedAggregateJson, RetentionSelectionJson);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "sweep-persistence"));

        var error = Assert.Single(plan.Errors);
        Assert.Contains("personalDataErasedAt", error, StringComparison.Ordinal);
        Assert.Contains("aggregate/lending.subscription", error, StringComparison.Ordinal);
        Assert.DoesNotContain(plan.Files, f => f.AbsolutePath.Contains("EfCoreSubscriptionErasureSelectionReader", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, f => f.AbsolutePath.Contains("MartenSubscriptionErasureSelectionReader", StringComparison.Ordinal));
    }

    /// <summary>A Marten dispatch sweep still generates the Marten reader over IQuerySession and a Marten service entry.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void MartenDispatchSweepStillGeneratesMartenReaderAndServiceEntry()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = SweepModel(temp.Path, IndexedAggregateJson, RetentionSelectionJson);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "sweep-persistence"));

        Assert.Empty(plan.Errors);
        var reader = Assert.Single(plan.Files, f => f.AbsolutePath.EndsWith("MartenSubscriptionErasureSelectionReader.generated.cs", StringComparison.Ordinal));
        Assert.Contains("private readonly IQuerySession _session;", reader.Content, StringComparison.Ordinal);
        Assert.Contains("_session.Query<Subscription>()", reader.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("IReadDbContext", reader.Content, StringComparison.Ordinal);

        var module = SweepPersistenceRenderer.TryParse(model.Records.Single(r => r.Id == "use-case/lending.erase-expired-subscription-data"), model)!.Module;
        var target = new SyncTarget("sweep-persistence", "dotnet", "apps/api/src/Product/Modules/Lending", "Product", "marten");
        var entry = Assert.Single(SweepPersistenceRenderer.ServiceEntries(model, target, [module]));
        Assert.Equal("MartenSubscriptionErasureSelectionReader", entry.ImplementationName);
    }

    private const string IndexedAggregateJson = """{"title": "Subscription", "summary": "A subscription.", "states": [{"name": "active", "meaning": "Active."}], "transitions": [], "indexes": [{"name": "subscription-sweep", "fields": ["startedAt", "personalDataErasedAt", "retentionHoldActive"]}]}""";

    private const string PartiallyIndexedAggregateJson = """{"title": "Subscription", "summary": "A subscription.", "states": [{"name": "active", "meaning": "Active."}], "transitions": [], "indexes": [{"name": "subscription-started", "fields": ["startedAt"]}]}""";

    private const string RetentionSelectionJson = """{"kind": "retention-cutoff", "timestampField": "startedAt", "window": "P7Y", "excludeErasedField": "personalDataErasedAt", "excludeHoldField": "retentionHoldActive", "orderBy": "startedAt"}""";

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

    /// <summary>Builds the subscription aggregate, its erase target command, and the dispatch sweep reading the given selection over the aggregate JSON.</summary>
    /// <param name="root">The fixture repository root path.</param>
    /// <param name="aggregateJson">The serialized aggregate record body.</param>
    /// <param name="selectionJson">The serialized sweep selection block.</param>
    /// <returns>The constructed project model.</returns>
    private static ProjectModel SweepModel(string root, string aggregateJson, string selectionJson)
    {
        var aggregate = TestModel.Record(
            "aggregate",
            "aggregate/lending.subscription",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "subscriptions", "subscription.yaml"),
            aggregateJson);
        var target = TestModel.Record(
            "use-case",
            "use-case/lending.erase-subscription-personal-data",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "subscriptions", "use-cases", "erase-subscription-personal-data", "erase-subscription-personal-data.yaml"),
            """{"title": "Erase Subscription Personal Data", "summary": "Erases personal data.", "kind": "command", "writes": ["aggregate/lending.subscription"], "inputs": [{"name": "subscriptionId", "type": "id", "identifies": "aggregate/lending.subscription", "required": true, "origin": "caller"}]}""");
        var sweep = TestModel.Record(
            "use-case",
            "use-case/lending.erase-expired-subscription-data",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "subscriptions", "use-cases", "erase-expired-subscription-data", "erase-expired-subscription-data.yaml"),
            "{\"title\": \"Erase Expired Subscription Data\", \"summary\": \"Erases expired subscriptions.\", \"kind\": \"command\", \"writes\": [\"aggregate/lending.subscription\"], \"inputs\": [{\"name\": \"limit\", \"type\": \"integer\", \"required\": true, \"origin\": \"caller\"}], \"outputs\": [{\"name\": \"erased\", \"type\": \"integer\"}, {\"name\": \"limit\", \"type\": \"integer\"}, {\"name\": \"hasMoreWork\", \"type\": \"boolean\"}], \"sweep\": {\"mode\": \"dispatch\", \"aggregate\": \"aggregate/lending.subscription\", \"limitInput\": \"limit\", \"dispatches\": \"use-case/lending.erase-subscription-personal-data\", \"targetInput\": \"subscriptionId\", \"continueOnRefusal\": true, \"resultCountOutput\": \"erased\", \"hasMoreWorkOutput\": \"hasMoreWork\", \"selection\": " + selectionJson + "}}");
        return TestModel.Model(TestModel.Config(root), aggregate, target, sweep);
    }
}
