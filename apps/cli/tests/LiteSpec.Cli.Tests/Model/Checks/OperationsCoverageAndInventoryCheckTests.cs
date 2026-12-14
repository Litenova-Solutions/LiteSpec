using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves operations coverage: quality requirements covered by alerts, check results, or waivers, drill check results, operations files, and the alert inventory.</summary>
public sealed class OperationsCoverageAndInventoryCheckTests
{
    /// <summary>A quality requirement named by an alert reports nothing, even with no passing run.</summary>
    /// <proves>litespec/ext/delivery#cover-every-quality-requirement-with-an-alert-or-a-check</proves>
    [Fact]
    public void QualityCoveredByAlertPasses()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckTests.WriteLatencyRequirement(temp.Path);
        OperationsCheckTests.WriteRecord(temp.Path, OperationsCheckTests.RunbookFile, OperationsCheckTests.RunbookJson);
        OperationsCheckTests.WriteRecord(temp.Path, OperationsCheckTests.DecisionFile, OperationsCheckTests.DecisionJson, OperationsCheckTests.DecisionExplanation);
        OperationsCheckTests.Write(temp.Path, OperationsCheckTests.AlertFile, OperationsCheckTests.AlertPassing);
        OperationsCheckTests.SetPaths(temp.Path, alerts: [OperationsCheckTests.AlertDir], checkResults: OperationsCheckTests.CheckResultsDir);

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.Equal(1, check.Status);
        Assert.Contains("requirement-measure-missing", check.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("quality-alert-missing", check.Output, StringComparison.Ordinal);
    }

    /// <summary>A quality requirement matched by a check result reports nothing.</summary>
    /// <proves>litespec/ext/delivery#cover-every-quality-requirement-with-an-alert-or-a-check</proves>
    [Fact]
    public void QualityCoveredByCheckResultPasses()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckTests.WriteLatencyRequirement(temp.Path);
        OperationsCheckTests.WriteRecord(temp.Path, OperationsCheckTests.DecisionFile, OperationsCheckTests.DecisionJson, OperationsCheckTests.DecisionExplanation);
        OperationsCheckTests.Write(temp.Path, OperationsCheckTests.ResultFile, OperationsCheckTests.ResultPassing);
        OperationsCheckTests.Write(temp.Path, OperationsCheckTests.CaddyFile, OperationsCheckTests.CaddyPassing);
        OperationsCheckTests.SetPaths(temp.Path, operations: [OperationsCheckTests.CaddyFile], checkResults: OperationsCheckTests.CheckResultsDir);

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.True(check.Status == 0, check.Output);
        Assert.DoesNotContain("quality-alert-missing", check.Output, StringComparison.Ordinal);
    }

    /// <summary>A quality requirement a live waiver covers reports as known.</summary>
    /// <proves>litespec/ext/delivery#cover-every-quality-requirement-with-an-alert-or-a-check</proves>
    [Fact]
    public void QualityCoveredByWaiverReportsCovered()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckTests.SelectDelivery(temp.Path);
        OperationsCheckTests.WriteLatencyRequirement(temp.Path);
        OperationsCheckTests.WriteRecord(temp.Path, OperationsCheckTests.DecisionFile, OperationsCheckTests.DecisionJson, OperationsCheckTests.DecisionExplanation);
        OperationsCheckTests.WriteRecord(temp.Path, OperationsCheckTests.WaiverFile, OperationsCheckTests.WaiverJson, OperationsCheckTests.WaiverExplanation);

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.Equal(1, check.Status);
        Assert.Contains("requirement-measure-missing", check.Output, StringComparison.Ordinal);
        Assert.Contains("[covered G] [quality-alert-missing]", check.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("[G] [quality-alert-missing]", check.Output, StringComparison.Ordinal);
    }

    /// <summary>A quality requirement with no alert or check reports.</summary>
    /// <proves>litespec/ext/delivery#cover-every-quality-requirement-with-an-alert-or-a-check</proves>
    [Fact]
    public void QualityWithNoAlertOrCheckReports()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckTests.SelectDelivery(temp.Path);
        OperationsCheckTests.WriteLatencyRequirement(temp.Path);
        OperationsCheckTests.WriteRecord(temp.Path, OperationsCheckTests.DecisionFile, OperationsCheckTests.DecisionJson, OperationsCheckTests.DecisionExplanation);

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var unalerted = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[quality-alert-missing]", StringComparison.Ordinal));

        Assert.Equal(1, check.Status);
        Assert.Contains("[G]", unalerted, StringComparison.Ordinal);
        Assert.Contains("requirement/performance.list-loans-latency", unalerted, StringComparison.Ordinal);
    }

    /// <summary>A passing check result counts toward its requirement's measure.</summary>
    /// <proves>litespec/ext/delivery#record-each-drill-run-as-a-check-result</proves>
    [Fact]
    public void PassingCheckResultCountsTowardMeasure()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckTests.WriteLatencyRequirement(temp.Path);
        OperationsCheckTests.WriteRecord(temp.Path, OperationsCheckTests.DecisionFile, OperationsCheckTests.DecisionJson, OperationsCheckTests.DecisionExplanation);
        OperationsCheckTests.Write(temp.Path, OperationsCheckTests.ResultFile, OperationsCheckTests.ResultPassing);
        OperationsCheckTests.Write(temp.Path, OperationsCheckTests.CaddyFile, OperationsCheckTests.CaddyPassing);
        OperationsCheckTests.SetPaths(temp.Path, operations: [OperationsCheckTests.CaddyFile], checkResults: OperationsCheckTests.CheckResultsDir);

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var unmeasured = check.Output.Split('\n').Where(candidate =>
            candidate.Contains("[requirement-measure-missing]", StringComparison.Ordinal));

        Assert.True(check.Status == 0, check.Output);
        Assert.All(unmeasured, line =>
            Assert.DoesNotContain("requirement/performance.list-loans-latency", line, StringComparison.Ordinal));
    }

    /// <summary>A failing check result leaves its requirement unmeasured but watched.</summary>
    /// <proves>litespec/ext/delivery#record-each-drill-run-as-a-check-result</proves>
    [Fact]
    public void FailingCheckResultCountsNothing()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckTests.WriteLatencyRequirement(temp.Path);
        OperationsCheckTests.WriteRecord(temp.Path, OperationsCheckTests.DecisionFile, OperationsCheckTests.DecisionJson, OperationsCheckTests.DecisionExplanation);
        OperationsCheckTests.Write(temp.Path, OperationsCheckTests.ResultFile, OperationsCheckTests.ResultPassing.Replace("\"passed\": true", "\"passed\": false"));
        OperationsCheckTests.SetPaths(temp.Path, checkResults: OperationsCheckTests.CheckResultsDir);

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.Equal(1, check.Status);
        Assert.Contains("requirement-measure-missing", check.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("quality-alert-missing", check.Output, StringComparison.Ordinal);
    }

    /// <summary>An operations file pointing at its decision reports nothing and follows it.</summary>
    /// <proves>litespec/ext/delivery#link-each-operations-file-to-its-decision</proves>
    [Fact]
    public void OperationsFileWithFollowsPasses()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckTests.WriteRecord(temp.Path, OperationsCheckTests.DecisionFile, OperationsCheckTests.LonelyDecisionJson, OperationsCheckTests.DecisionExplanation);
        OperationsCheckTests.Write(temp.Path, OperationsCheckTests.CaddyFile, OperationsCheckTests.CaddyPassing);
        OperationsCheckTests.SetPaths(temp.Path, operations: [OperationsCheckTests.CaddyFile]);

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.True(check.Status == 0, check.Output);
        Assert.DoesNotContain("mark-missing", check.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("mark-unknown", check.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("decision-unimplemented", check.Output, StringComparison.Ordinal);
    }

    /// <summary>An operations file with no follows mark reports.</summary>
    /// <proves>litespec/ext/delivery#link-each-operations-file-to-its-decision</proves>
    [Fact]
    public void OperationsFileWithoutMarkReports()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckTests.WriteRecord(temp.Path, OperationsCheckTests.DecisionFile, OperationsCheckTests.LonelyDecisionJson, OperationsCheckTests.DecisionExplanation);
        OperationsCheckTests.Write(temp.Path, OperationsCheckTests.CaddyFile, OperationsCheckTests.CaddyMissing);
        OperationsCheckTests.SetPaths(temp.Path, operations: [OperationsCheckTests.CaddyFile]);

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var missing = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[mark-missing]", StringComparison.Ordinal));

        Assert.Equal(1, check.Status);
        Assert.Contains("[S]", missing, StringComparison.Ordinal);
        Assert.Contains("Caddyfile", missing, StringComparison.Ordinal);
        Assert.Contains("carries no follows mark", missing, StringComparison.Ordinal);
    }

    /// <summary>An operations mark naming no decision reports.</summary>
    /// <proves>litespec/ext/delivery#link-each-operations-file-to-its-decision</proves>
    [Fact]
    public void OperationsMarkNamingNothingReports()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckTests.WriteRecord(temp.Path, OperationsCheckTests.DecisionFile, OperationsCheckTests.LonelyDecisionJson, OperationsCheckTests.DecisionExplanation);
        OperationsCheckTests.Write(temp.Path, OperationsCheckTests.CaddyFile, OperationsCheckTests.CaddyPassing.Replace("decision/0002-loan-index", "decision/0099-no-such-thing"));
        OperationsCheckTests.SetPaths(temp.Path, operations: [OperationsCheckTests.CaddyFile]);

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var unresolved = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[mark-unknown]", StringComparison.Ordinal));

        Assert.Equal(1, check.Status);
        Assert.Contains("[S]", unresolved, StringComparison.Ordinal);
        Assert.Contains("decision/0099-no-such-thing", unresolved, StringComparison.Ordinal);
        Assert.Contains("matches no decision or waiver", unresolved, StringComparison.Ordinal);
    }

    /// <summary>A technical decision with no follower anywhere is still unfollowed.</summary>
    /// <proves>litespec/ext/delivery#link-each-operations-file-to-its-decision</proves>
    [Fact]
    public void DecisionWithNoFollowerReportsUnfollowed()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckTests.WriteRecord(temp.Path, OperationsCheckTests.DecisionFile, OperationsCheckTests.LonelyDecisionJson, OperationsCheckTests.DecisionExplanation);

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.Equal(1, check.Status);
        Assert.Contains("decision-unimplemented", check.Output, StringComparison.Ordinal);
    }

    /// <summary>Render writes the alert inventory from the alert files.</summary>
    /// <proves>litespec/core/model#render-generated-regions-from-the-model</proves>
    [Fact]
    public void AlertInventoryRendersRules()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckTests.WriteWatchedSetup(temp.Path, OperationsCheckTests.AlertPassing);
        OperationsCheckTests.Write(temp.Path, OperationsCheckTests.LimitsFile, OperationsCheckTests.LimitsPage);

        var render = TestCli.Run("model", "render", "--root", temp.Path);
        var limits = File.ReadAllText(Path.Combine(temp.Path, OperationsCheckTests.LimitsFile.Replace('/', Path.DirectorySeparatorChar)));

        Assert.True(render.Status == 0, render.Output);
        Assert.Contains("| Requirement | Alert | Runbook | Severity | File |", limits, StringComparison.Ordinal);
        Assert.Contains("requirement/performance.list-loans-latency", limits, StringComparison.Ordinal);
        Assert.Contains("listing-latency-high", limits, StringComparison.Ordinal);
        Assert.Contains("runbook/slow-listings", limits, StringComparison.Ordinal);
        Assert.Contains("page", limits, StringComparison.Ordinal);
        Assert.Contains("deploy/alerts/lending.yaml", limits, StringComparison.Ordinal);
    }
}
