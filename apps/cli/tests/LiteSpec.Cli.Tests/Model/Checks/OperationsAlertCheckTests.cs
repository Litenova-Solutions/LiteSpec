using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the alert checks: requirement and runbook labels on alert rules.</summary>
public sealed class OperationsAlertCheckTests
{
    /// <summary>An alert naming its requirement and runbook reports nothing.</summary>
    /// <proves>litespec/ext/delivery#name-the-requirement-and-runbook-on-every-alert</proves>
    [Fact]
    public void AlertWithRequirementAndRunbookPasses()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckSupport.WriteWatchedSetup(temp.Path, OperationsCheckSupport.AlertPassing);

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.True(check.Status == 0, check.Output);
        Assert.DoesNotContain("alert-link-missing", check.Output, StringComparison.Ordinal);
    }

    /// <summary>A Grafana rule named by title reads like a Prometheus rule named by alert.</summary>
    /// <proves>litespec/ext/delivery#name-the-requirement-and-runbook-on-every-alert</proves>
    [Fact]
    public void TitleNamedRulePasses()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckSupport.WriteWatchedSetup(temp.Path, OperationsCheckSupport.AlertGrafana);

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.True(check.Status == 0, check.Output);
        Assert.DoesNotContain("alert-link-missing", check.Output, StringComparison.Ordinal);
    }

    /// <summary>An alert without a requirement label reports the rule.</summary>
    /// <proves>litespec/ext/delivery#name-the-requirement-and-runbook-on-every-alert</proves>
    [Fact]
    public void AlertWithoutRequirementLabelReports()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckSupport.WriteWatchedSetup(temp.Path, OperationsCheckSupport.AlertPassing.Replace("requirement: requirement/performance.list-loans-latency", "requirement:"));

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var unlinked = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[alert-link-missing]", StringComparison.Ordinal));

        Assert.Equal(1, check.Status);
        Assert.Contains("[S]", unlinked, StringComparison.Ordinal);
        Assert.Contains("listing-latency-high", unlinked, StringComparison.Ordinal);
        Assert.Contains("carries no requirement label", unlinked, StringComparison.Ordinal);
    }

    /// <summary>An alert naming a missing requirement reports the id.</summary>
    /// <proves>litespec/ext/delivery#name-the-requirement-and-runbook-on-every-alert</proves>
    [Fact]
    public void AlertNamingNoRequirementReports()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckSupport.WriteWatchedSetup(temp.Path, OperationsCheckSupport.AlertPassing.Replace("requirement/performance.list-loans-latency", "requirement/performance.no-such-thing"));

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var unlinked = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[alert-link-missing]", StringComparison.Ordinal));

        Assert.Equal(1, check.Status);
        Assert.Contains("[S]", unlinked, StringComparison.Ordinal);
        Assert.Contains("requirement/performance.no-such-thing", unlinked, StringComparison.Ordinal);
        Assert.Contains("matches no record", unlinked, StringComparison.Ordinal);
    }

    /// <summary>An alert naming a functional requirement reports the kind.</summary>
    /// <proves>litespec/ext/delivery#name-the-requirement-and-runbook-on-every-alert</proves>
    [Fact]
    public void AlertNamingAFunctionalRequirementReports()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckSupport.WriteWatchedSetup(temp.Path, OperationsCheckSupport.AlertPassing.Replace("requirement/performance.list-loans-latency", "requirement/borrowing.max-active-loans"));

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var unlinked = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[alert-link-missing]", StringComparison.Ordinal));

        Assert.Equal(1, check.Status);
        Assert.Contains("not a quality requirement", unlinked, StringComparison.Ordinal);
    }

    /// <summary>An alert without a runbook label reports the rule.</summary>
    /// <proves>litespec/ext/delivery#name-the-requirement-and-runbook-on-every-alert</proves>
    [Fact]
    public void AlertWithoutRunbookLabelReports()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckSupport.WriteWatchedSetup(temp.Path, OperationsCheckSupport.AlertPassing.Replace("runbook: runbook/slow-listings", "runbook:"));

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var unlinked = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[alert-link-missing]", StringComparison.Ordinal));

        Assert.Equal(1, check.Status);
        Assert.Contains("[S]", unlinked, StringComparison.Ordinal);
        Assert.Contains("listing-latency-high", unlinked, StringComparison.Ordinal);
        Assert.Contains("carries no runbook label", unlinked, StringComparison.Ordinal);
    }

    /// <summary>An alert naming a missing runbook reports the id.</summary>
    /// <proves>litespec/ext/delivery#name-the-requirement-and-runbook-on-every-alert</proves>
    [Fact]
    public void AlertNamingNoRunbookReports()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckSupport.WriteWatchedSetup(temp.Path, OperationsCheckSupport.AlertPassing.Replace("runbook/slow-listings", "runbook/no-such-runbook"));

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var unlinked = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[alert-link-missing]", StringComparison.Ordinal));

        Assert.Equal(1, check.Status);
        Assert.Contains("runbook/no-such-runbook", unlinked, StringComparison.Ordinal);
        Assert.Contains("matches no record", unlinked, StringComparison.Ordinal);
    }

    /// <summary>An alert naming a record that is no runbook reports the type.</summary>
    /// <proves>litespec/ext/delivery#name-the-requirement-and-runbook-on-every-alert</proves>
    [Fact]
    public void AlertNamingANonRunbookReports()
    {
        using var temp = ModelFixture.Prepare("small");
        OperationsCheckSupport.WriteWatchedSetup(temp.Path, OperationsCheckSupport.AlertPassing.Replace("runbook: runbook/slow-listings", "runbook: requirement/borrowing.max-active-loans"));

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var unlinked = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[alert-link-missing]", StringComparison.Ordinal));

        Assert.Equal(1, check.Status);
        Assert.Contains("not a runbook", unlinked, StringComparison.Ordinal);
    }

}
