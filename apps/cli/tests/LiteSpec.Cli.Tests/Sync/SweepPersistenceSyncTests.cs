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
}
