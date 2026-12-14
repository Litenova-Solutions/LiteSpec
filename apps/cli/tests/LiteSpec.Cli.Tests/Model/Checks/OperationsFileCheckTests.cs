using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the operations file marks, decision followers, and the alert inventory.</summary>
public sealed class OperationsFileCheckTests
{
    /// <summary>An operations file with no follows mark reports.</summary>
    /// <proves>litespec/ext/delivery#link-each-operations-file-to-its-decision</proves>
    [Fact]
    public void OperationsFileWithoutMarkReports()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckSupport.WriteRecord(temp.Path, OperationsCheckSupport.DecisionFile, OperationsCheckSupport.LonelyDecisionJson, OperationsCheckSupport.DecisionExplanation);
        OperationsCheckSupport.Write(temp.Path, OperationsCheckSupport.CaddyFile, OperationsCheckSupport.CaddyMissing);
        OperationsCheckSupport.SetPaths(temp.Path, operations: [OperationsCheckSupport.CaddyFile]);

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
        OperationsCheckSupport.WriteRecord(temp.Path, OperationsCheckSupport.DecisionFile, OperationsCheckSupport.LonelyDecisionJson, OperationsCheckSupport.DecisionExplanation);
        OperationsCheckSupport.Write(temp.Path, OperationsCheckSupport.CaddyFile, OperationsCheckSupport.CaddyPassing.Replace("decision/0002-loan-index", "decision/0099-no-such-thing"));
        OperationsCheckSupport.SetPaths(temp.Path, operations: [OperationsCheckSupport.CaddyFile]);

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
        OperationsCheckSupport.WriteRecord(temp.Path, OperationsCheckSupport.DecisionFile, OperationsCheckSupport.LonelyDecisionJson, OperationsCheckSupport.DecisionExplanation);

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
        OperationsCheckSupport.WriteWatchedSetup(temp.Path, OperationsCheckSupport.AlertPassing);
        OperationsCheckSupport.Write(temp.Path, OperationsCheckSupport.LimitsFile, OperationsCheckSupport.LimitsPage);

        var render = TestCli.Run("model", "render", "--root", temp.Path);
        var limits = File.ReadAllText(Path.Combine(temp.Path, OperationsCheckSupport.LimitsFile.Replace('/', Path.DirectorySeparatorChar)));

        Assert.True(render.Status == 0, render.Output);
        Assert.Contains("| Requirement | Alert | Runbook | Severity | File |", limits, StringComparison.Ordinal);
        Assert.Contains("requirement/performance.list-loans-latency", limits, StringComparison.Ordinal);
        Assert.Contains("listing-latency-high", limits, StringComparison.Ordinal);
        Assert.Contains("runbook/slow-listings", limits, StringComparison.Ordinal);
        Assert.Contains("page", limits, StringComparison.Ordinal);
        Assert.Contains("deploy/alerts/lending.yaml", limits, StringComparison.Ordinal);
    }

    // The latency requirement, the decision it names in basedOn, and the list-loans use case that
    // fulfills it, so the requirement reaches Behavior as every Intent record must.
}
