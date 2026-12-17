using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Verify.Full;

/// <summary>Proves full verification stage reporting: clean runs, skipped stages, sync drift, and model-check failure continuation.</summary>
/// <proves>litespec/core/release#report-verification-exactly</proves>
public sealed class FullVerifyStageTests
{
    /// <summary>A clean project runs all six stages in order, skips the unconfigured ones, and writes the report schema.</summary>
    [Fact]
    public void CleanRunWritesAllSixStagesInOrder()
    {
        using var temp = ModelFixture.Prepare("small");
        var result = FullVerifyCommandTests.RunFull(temp.Path, "--concurrency", "2");

        Assert.Equal(0, result.Status);
        var report = FullVerifyCommandTests.ReportOf(temp.Path);
        Assert.Equal("pass", report["status"]!.GetValue<string>());

        var stages = report["stages"]!.AsArray().Select(stage => stage!.AsObject()).ToList();
        Assert.Equal(
            ["model-check", "sync-check", "scenario-probes", "adversarial-probes", "ui-audit", "filmstrip"],
            stages.Select(stage => stage["name"]!.GetValue<string>()).ToArray());

        foreach (var stage in stages)
        {
            Assert.True(stage["durationMs"]!.GetValue<long>() >= 0, stage["name"]!.GetValue<string>());
            Assert.False(string.IsNullOrWhiteSpace(stage["detail"]!.GetValue<string>()), stage["name"]!.GetValue<string>());
        }

        var modelCheck = FullVerifyCommandTests.StageOf(report, "model-check");
        Assert.Equal("pass", modelCheck["status"]!.GetValue<string>());
        Assert.Equal(0, modelCheck["blockingCount"]!.GetValue<int>());
        Assert.Equal("0 open blocking findings", modelCheck["detail"]!.GetValue<string>());

        var syncCheck = FullVerifyCommandTests.StageOf(report, "sync-check");
        Assert.Equal("pass", syncCheck["status"]!.GetValue<string>());
        Assert.Equal(0, syncCheck["blockingCount"]!.GetValue<int>());
        Assert.Equal("0 sync drift findings", syncCheck["detail"]!.GetValue<string>());

        Assert.Equal("skipped", FullVerifyCommandTests.StageOf(report, "scenario-probes")["status"]!.GetValue<string>());
        Assert.Contains("No scenario probes", FullVerifyCommandTests.StageOf(report, "scenario-probes")["detail"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("skipped", FullVerifyCommandTests.StageOf(report, "adversarial-probes")["status"]!.GetValue<string>());
        Assert.Equal("skipped", FullVerifyCommandTests.StageOf(report, "ui-audit")["status"]!.GetValue<string>());
        Assert.Contains("No UI address", FullVerifyCommandTests.StageOf(report, "ui-audit")["detail"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("skipped", FullVerifyCommandTests.StageOf(report, "filmstrip")["status"]!.GetValue<string>());
        Assert.Contains("No verify.filmstrip command", FullVerifyCommandTests.StageOf(report, "filmstrip")["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>The sync-check stage fails on sync drift while every later stage still runs.</summary>
    [Fact]
    public void SyncCheckFailsOnSyncDrift()
    {
        using var temp = ModelFixture.Prepare("small");
        FullVerifyCommandTests.AddSyncTarget(temp.Path);
        var result = FullVerifyCommandTests.RunFull(temp.Path);

        Assert.Equal(1, result.Status);
        var report = FullVerifyCommandTests.ReportOf(temp.Path);
        Assert.Equal("fail", report["status"]!.GetValue<string>());
        Assert.Equal(6, report["stages"]!.AsArray().Count);

        var syncCheck = FullVerifyCommandTests.StageOf(report, "sync-check");
        Assert.Equal("fail", syncCheck["status"]!.GetValue<string>());
        Assert.True(syncCheck["blockingCount"]!.GetValue<int>() >= 1);
        Assert.Contains("sync drift findings", syncCheck["detail"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("skipped", FullVerifyCommandTests.StageOf(report, "filmstrip")["status"]!.GetValue<string>());
    }

    /// <summary>--skip-ui and --skip-filmstrip skip their stages even when both are configured.</summary>
    [Fact]
    public void SkipFlagsSkipConfiguredStages()
    {
        using var temp = ModelFixture.Prepare("small");
        FullVerifyCommandTests.AddVerifyBlock(temp.Path, "  uiBaseUrl: http://127.0.0.1:9", $"  filmstrip: {FullVerifyCommandTests.YamlSingleQuote(FullVerifyCommandTests.NodeCommand("process.exit(0)"))}");
        var result = FullVerifyCommandTests.RunFull(temp.Path, "--skip-ui", "--skip-filmstrip");

        Assert.Equal(0, result.Status);
        var report = FullVerifyCommandTests.ReportOf(temp.Path);
        Assert.Equal("skipped", FullVerifyCommandTests.StageOf(report, "ui-audit")["status"]!.GetValue<string>());
        Assert.Contains("--skip-ui", FullVerifyCommandTests.StageOf(report, "ui-audit")["detail"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("skipped", FullVerifyCommandTests.StageOf(report, "filmstrip")["status"]!.GetValue<string>());
        Assert.Contains("--skip-filmstrip", FullVerifyCommandTests.StageOf(report, "filmstrip")["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>Without --skip-ui the UI audit stage skips because the project declares no browser routes.</summary>
    [Fact]
    public void UiAuditSkipsWhenNoBrowserRoutesExist()
    {
        using var temp = ModelFixture.Prepare("small");
        FullVerifyCommandTests.AddVerifyBlock(temp.Path, "  uiBaseUrl: http://127.0.0.1:9");
        var result = FullVerifyCommandTests.RunFull(temp.Path);

        Assert.Equal(0, result.Status);
        var uiAudit = FullVerifyCommandTests.StageOf(FullVerifyCommandTests.ReportOf(temp.Path), "ui-audit");
        Assert.Equal("skipped", uiAudit["status"]!.GetValue<string>());
        Assert.Contains("No browser routes", uiAudit["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>--adversarial beside --full or full is accepted, because the full run already includes the adversarial stage.</summary>
    [Fact]
    public void FullWithAdversarialSucceeds()
    {
        using var temp = ModelFixture.Prepare("small");

        var dashed = FullVerifyCommandTests.RunFull(temp.Path, "--adversarial");

        Assert.Equal(0, dashed.Status);
        Assert.Equal("pass", FullVerifyCommandTests.ReportOf(temp.Path)["status"]!.GetValue<string>());

        var named = TestCli.Run(["verify", "full", "--adversarial", "--root", temp.Path]);

        Assert.Equal(0, named.Status);
        Assert.Equal("pass", FullVerifyCommandTests.ReportOf(temp.Path)["status"]!.GetValue<string>());
        Assert.Equal("skipped", FullVerifyCommandTests.StageOf(FullVerifyCommandTests.ReportOf(temp.Path), "adversarial-probes")["status"]!.GetValue<string>());
    }

    /// <summary>A blocking model finding fails the model-check stage while every later stage still runs.</summary>
    [Fact]
    public void ModelCheckFailureStillRunsLaterStages()
    {
        using var temp = ModelFixture.Prepare("small");
        FullVerifyCommandTests.WriteBrokenLink(temp.Path);
        var result = FullVerifyCommandTests.RunFull(temp.Path);

        Assert.Equal(1, result.Status);
        var report = FullVerifyCommandTests.ReportOf(temp.Path);
        Assert.Equal(6, report["stages"]!.AsArray().Count);

        var modelCheck = FullVerifyCommandTests.StageOf(report, "model-check");
        Assert.Equal("fail", modelCheck["status"]!.GetValue<string>());
        Assert.True(modelCheck["blockingCount"]!.GetValue<int>() >= 1);
        Assert.Contains("open blocking findings", modelCheck["detail"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("skipped", FullVerifyCommandTests.StageOf(report, "filmstrip")["status"]!.GetValue<string>());
    }

    /// <summary>--format json prints the report as one JSON object on standard output.</summary>
    [Fact]
    public void FormatJsonPrintsTheReport()
    {
        using var temp = ModelFixture.Prepare("small");
        var result = FullVerifyCommandTests.RunFull(temp.Path, "--format", "json");

        Assert.Equal(0, result.Status);
        var printed = JsonNode.Parse(result.Stdout)!.AsObject();
        Assert.Equal("pass", printed["status"]!.GetValue<string>());
        Assert.Equal(6, printed["stages"]!.AsArray().Count);
        Assert.Equal(6, FullVerifyCommandTests.ReportOf(temp.Path)["stages"]!.AsArray().Count);
    }
}
