using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Tests;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the use-case-unverified check against hand-built models.</summary>
public sealed class UseCaseUnverifiedCheckTests
{
    /// <summary>Use Case With Unproved Scenarios Reports.</summary>
    /// <proves>litespec/core/model#report-unverified-use-cases</proves>
    [Fact]
    public void UseCaseWithUnprovedScenariosReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow-copy.yaml"), """{"kind": "command"}"""),
            TestModel.Record("scenario", "scenario/borrow-copy.borrowing-an-available-copy-succeeds", Path.Combine(temp.Path, "borrow-copy.yaml"), """{"given": "An available copy.", "when": "The reader borrows the copy.", "then": "The loan is active.", "result": "result/borrow-copy.borrowed"}"""));
        model.Completion["use-case/lending.borrow-copy"] = new Completion("coded", "known", [], new Dictionary<string, CompletionCount>(), [], 0, 0, 0);
        model.TestRun = new TestRun();

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "use-case-unverified");
        Assert.Equal("S", finding.Tier);
        Assert.Equal("Use case 'use-case/lending.borrow-copy' has scenarios with no passing proof: scenario/borrow-copy.borrowing-an-available-copy-succeeds.", finding.Message);
        Assert.Equal("use-case/lending.borrow-copy", finding.Subject);
    }

    /// <summary>Verified Use Case Passes.</summary>
    /// <proves>litespec/core/model#report-unverified-use-cases</proves>
    [Fact]
    public void VerifiedUseCasePasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow-copy.yaml"), """{"kind": "command"}"""),
            TestModel.Record("scenario", "scenario/borrow-copy.borrowing-an-available-copy-succeeds", Path.Combine(temp.Path, "borrow-copy.yaml"), """{"given": "An available copy.", "when": "The reader borrows the copy.", "then": "The loan is active.", "result": "result/borrow-copy.borrowed"}"""));
        model.Completion["use-case/lending.borrow-copy"] = new Completion("verified", "known", [], new Dictionary<string, CompletionCount>(), [], 0, 0, 0);

        Assert.DoesNotContain("use-case-unverified", TestModel.Codes(model));
    }

    /// <summary>Use Case Without Scenarios Passes.</summary>
    /// <proves>litespec/core/model#report-unverified-use-cases</proves>
    [Fact]
    public void UseCaseWithoutScenariosPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow-copy.yaml"), """{"kind": "command"}"""));
        model.Completion["use-case/lending.borrow-copy"] = new Completion("coded", "known", [], new Dictionary<string, CompletionCount>(), [], 0, 0, 0);

        Assert.DoesNotContain("use-case-unverified", TestModel.Codes(model));
    }

    /// <summary>Missing Test Results Report One Summary Finding Instead Of One Per Use Case.</summary>
    /// <proves>litespec/core/model#report-unverified-use-cases</proves>
    [Fact]
    public void MissingTestResultsReportOneSummaryFinding()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow-copy.yaml"), """{"kind": "command"}"""),
            TestModel.Record("scenario", "scenario/borrow-copy.borrowing-an-available-copy-succeeds", Path.Combine(temp.Path, "borrow-copy.yaml"), """{"given": "An available copy.", "when": "The reader borrows the copy.", "then": "The loan is active.", "result": "result/borrow-copy.borrowed"}"""),
            TestModel.Record("use-case", "use-case/lending.return-copy", Path.Combine(temp.Path, "return-copy.yaml"), """{"kind": "command"}"""),
            TestModel.Record("scenario", "scenario/return-copy.returning-a-borrowed-copy-succeeds", Path.Combine(temp.Path, "return-copy.yaml"), """{"given": "A borrowed copy.", "when": "The reader returns the copy.", "then": "The copy is available.", "result": "result/return-copy.returned"}"""));
        model.Completion["use-case/lending.borrow-copy"] = new Completion("coded", "known", [], new Dictionary<string, CompletionCount>(), [], 0, 0, 0);
        model.Completion["use-case/lending.return-copy"] = new Completion("coded", "known", [], new Dictionary<string, CompletionCount>(), [], 0, 0, 0);

        var findings = Checker.Check(model).Findings;

        Assert.Single(findings, found => found.Code == "test-results-missing");
        Assert.DoesNotContain(findings, found => found.Code == "use-case-unverified");
    }

    /// <summary>An Empty Test Run Still Reports Each Unverified Use Case.</summary>
    /// <proves>litespec/core/model#report-unverified-use-cases</proves>
    [Fact]
    public void EmptyTestRunStillReportsEachUnverifiedUseCase()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow-copy.yaml"), """{"kind": "command"}"""),
            TestModel.Record("scenario", "scenario/borrow-copy.borrowing-an-available-copy-succeeds", Path.Combine(temp.Path, "borrow-copy.yaml"), """{"given": "An available copy.", "when": "The reader borrows the copy.", "then": "The loan is active.", "result": "result/borrow-copy.borrowed"}"""),
            TestModel.Record("use-case", "use-case/lending.return-copy", Path.Combine(temp.Path, "return-copy.yaml"), """{"kind": "command"}"""),
            TestModel.Record("scenario", "scenario/return-copy.returning-a-borrowed-copy-succeeds", Path.Combine(temp.Path, "return-copy.yaml"), """{"given": "A borrowed copy.", "when": "The reader returns the copy.", "then": "The copy is available.", "result": "result/return-copy.returned"}"""));
        model.Completion["use-case/lending.borrow-copy"] = new Completion("coded", "known", [], new Dictionary<string, CompletionCount>(), [], 0, 0, 0);
        model.Completion["use-case/lending.return-copy"] = new Completion("coded", "known", [], new Dictionary<string, CompletionCount>(), [], 0, 0, 0);
        model.TestRun = new TestRun();

        var findings = Checker.Check(model).Findings;

        Assert.Equal(2, findings.Count(found => found.Code == "use-case-unverified"));
        Assert.DoesNotContain(findings, found => found.Code == "test-results-missing");
    }

    /// <summary>Use Case Without Status Passes.</summary>
    /// <proves>litespec/core/model#report-unverified-use-cases</proves>
    [Fact]
    public void UseCaseWithoutStatusPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow-copy.yaml"), """{"kind": "command"}"""),
            TestModel.Record("scenario", "scenario/borrow-copy.borrowing-an-available-copy-succeeds", Path.Combine(temp.Path, "borrow-copy.yaml"), """{"given": "An available copy.", "when": "The reader borrows the copy.", "then": "The loan is active.", "result": "result/borrow-copy.borrowed"}"""));

        Assert.DoesNotContain("use-case-unverified", TestModel.Codes(model));
    }
}
