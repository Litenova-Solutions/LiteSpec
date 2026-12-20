using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the threshold and quality-coverage checks against alerts and check results.</summary>
public sealed class OperationsQualityCheckTests
{
    /// <summary>An alert carrying its measure's numbers reports no drift.</summary>
    /// <proves>litespec/ext/delivery#tie-alert-thresholds-to-requirement-measures</proves>
    [Fact]
    public void ThresholdCarryingMeasureNumbersPasses()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckSupport.WriteWatchedSetup(temp.Path, OperationsCheckSupport.AlertPassing);

        var check = TestCli.Run("check", "--root", temp.Path);

        Assert.True(check.Status == 0, check.Output);
        Assert.DoesNotContain("alert-threshold-drift", check.Output, StringComparison.Ordinal);
    }

    /// <summary>An alert carrying none of its measure's numbers reports blocking drift.</summary>
    /// <proves>litespec/ext/delivery#tie-alert-thresholds-to-requirement-measures</proves>
    [Fact]
    public void ThresholdMissingMeasureNumbersReports()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckSupport.WriteWatchedSetup(temp.Path, OperationsCheckSupport.AlertPassing.Replace("histogram_quantile(0.99, rate(list_loans_seconds_bucket[5m])) > 0.3", "up == 0"));

        var check = TestCli.Run("check", "--root", temp.Path);
        var drift = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[alert-threshold-drift]", StringComparison.Ordinal));

        Assert.Equal(1, check.Status);
        Assert.Contains("[G]", drift, StringComparison.Ordinal);
        Assert.Contains("listing-latency-high", drift, StringComparison.Ordinal);
        Assert.Contains("requirement/performance.list-loans-latency", drift, StringComparison.Ordinal);
    }

    /// <summary>A quality requirement named by an alert reports nothing, even with no passing run.</summary>
    /// <proves>litespec/ext/delivery#cover-every-quality-requirement-with-an-alert-or-a-check</proves>
    [Fact]
    public void QualityCoveredByAlertPasses()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckSupport.WriteLatencyRequirement(temp.Path);
        OperationsCheckSupport.WriteRecord(temp.Path, OperationsCheckSupport.RunbookFile, OperationsCheckSupport.RunbookJson);
        OperationsCheckSupport.WriteRecord(temp.Path, OperationsCheckSupport.DecisionFile, OperationsCheckSupport.DecisionJson, OperationsCheckSupport.DecisionExplanation);
        OperationsCheckSupport.Write(temp.Path, OperationsCheckSupport.AlertFile, OperationsCheckSupport.AlertPassing);
        OperationsCheckSupport.SetPaths(temp.Path, alerts: [OperationsCheckSupport.AlertDir], checkResults: OperationsCheckSupport.CheckResultsDir);

        var check = TestCli.Run("check", "--root", temp.Path);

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
        OperationsCheckSupport.WriteLatencyRequirement(temp.Path);
        OperationsCheckSupport.WriteRecord(temp.Path, OperationsCheckSupport.DecisionFile, OperationsCheckSupport.DecisionJson, OperationsCheckSupport.DecisionExplanation);
        OperationsCheckSupport.Write(temp.Path, OperationsCheckSupport.ResultFile, OperationsCheckSupport.ResultPassing);
        OperationsCheckSupport.Write(temp.Path, OperationsCheckSupport.CaddyFile, OperationsCheckSupport.CaddyPassing);
        OperationsCheckSupport.SetPaths(temp.Path, operations: [OperationsCheckSupport.CaddyFile], checkResults: OperationsCheckSupport.CheckResultsDir);

        var check = TestCli.Run("check", "--root", temp.Path);

        Assert.True(check.Status == 0, check.Output);
        Assert.DoesNotContain("quality-alert-missing", check.Output, StringComparison.Ordinal);
    }

    /// <summary>A quality requirement a live waiver covers reports as known.</summary>
    /// <proves>litespec/ext/delivery#cover-every-quality-requirement-with-an-alert-or-a-check</proves>
    [Fact]
    public void QualityCoveredByWaiverReportsCovered()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckSupport.SelectDelivery(temp.Path);
        OperationsCheckSupport.WriteLatencyRequirement(temp.Path);
        OperationsCheckSupport.WriteRecord(temp.Path, OperationsCheckSupport.DecisionFile, OperationsCheckSupport.DecisionJson, OperationsCheckSupport.DecisionExplanation);
        OperationsCheckSupport.WriteRecord(temp.Path, OperationsCheckSupport.WaiverFile, OperationsCheckSupport.WaiverJson.Replace("2027-06-01", OperationsCheckTests.ExpiresSoon, StringComparison.Ordinal), OperationsCheckSupport.WaiverExplanation);

        var check = TestCli.Run("check", "--root", temp.Path);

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
        OperationsCheckSupport.SelectDelivery(temp.Path);
        OperationsCheckSupport.WriteLatencyRequirement(temp.Path);
        OperationsCheckSupport.WriteRecord(temp.Path, OperationsCheckSupport.DecisionFile, OperationsCheckSupport.DecisionJson, OperationsCheckSupport.DecisionExplanation);

        var check = TestCli.Run("check", "--root", temp.Path);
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
        OperationsCheckSupport.WriteLatencyRequirement(temp.Path);
        OperationsCheckSupport.WriteRecord(temp.Path, OperationsCheckSupport.DecisionFile, OperationsCheckSupport.DecisionJson, OperationsCheckSupport.DecisionExplanation);
        OperationsCheckSupport.Write(temp.Path, OperationsCheckSupport.ResultFile, OperationsCheckSupport.ResultPassing);
        OperationsCheckSupport.Write(temp.Path, OperationsCheckSupport.CaddyFile, OperationsCheckSupport.CaddyPassing);
        OperationsCheckSupport.SetPaths(temp.Path, operations: [OperationsCheckSupport.CaddyFile], checkResults: OperationsCheckSupport.CheckResultsDir);

        var check = TestCli.Run("check", "--root", temp.Path);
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
        OperationsCheckSupport.WriteLatencyRequirement(temp.Path);
        OperationsCheckSupport.WriteRecord(temp.Path, OperationsCheckSupport.DecisionFile, OperationsCheckSupport.DecisionJson, OperationsCheckSupport.DecisionExplanation);
        OperationsCheckSupport.Write(temp.Path, OperationsCheckSupport.ResultFile, OperationsCheckSupport.ResultPassing.Replace("\"passed\": true", "\"passed\": false"));
        OperationsCheckSupport.SetPaths(temp.Path, checkResults: OperationsCheckSupport.CheckResultsDir);

        var check = TestCli.Run("check", "--root", temp.Path);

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
        OperationsCheckSupport.WriteRecord(temp.Path, OperationsCheckSupport.DecisionFile, OperationsCheckSupport.LonelyDecisionJson, OperationsCheckSupport.DecisionExplanation);
        OperationsCheckSupport.Write(temp.Path, OperationsCheckSupport.CaddyFile, OperationsCheckSupport.CaddyPassing);
        OperationsCheckSupport.SetPaths(temp.Path, operations: [OperationsCheckSupport.CaddyFile]);

        var check = TestCli.Run("check", "--root", temp.Path);

        Assert.True(check.Status == 0, check.Output);
        Assert.DoesNotContain("mark-missing", check.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("mark-unknown", check.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("decision-unimplemented", check.Output, StringComparison.Ordinal);
    }

}
