using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Cli.Verify.Full;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Verify.Full;

/// <summary>Proves full verification stage reporting: clean runs, skipped stages, sync drift, and model-check failure continuation.</summary>
/// <proves>litespec/core/release#report-verification-exactly</proves>
public sealed class FullVerifyStageTests
{
    /// <summary>A strict run with the required verify fields configured writes all eight stages in order and reports each stage outcome.</summary>
    [Fact]
    public void ConfiguredRunWritesAllStagesInOrder()
    {
        using var temp = ModelFixture.Prepare("small");
        FullVerifyCommandTests.AddStrictVerifyBlock(temp.Path);
        var result = FullVerifyCommandTests.RunFull(temp.Path, "--concurrency", "2");

        Assert.Equal(1, result.Status);
        var report = FullVerifyCommandTests.ReportOf(temp.Path);

        var stages = report["stages"]!.AsArray().Select(stage => stage!.AsObject()).ToList();
        Assert.Equal(
            ["backend-tests", "model-check", "sync-check", "persistence-compat", "scenario-probes", "adversarial-probes", "ui-audit", "filmstrip"],
            stages.Select(stage => stage["name"]!.GetValue<string>()).ToArray());

        foreach (var stage in stages)
        {
            Assert.True(stage["durationMs"]!.GetValue<long>() >= 0, stage["name"]!.GetValue<string>());
            Assert.False(string.IsNullOrWhiteSpace(stage["detail"]!.GetValue<string>()), stage["name"]!.GetValue<string>());
        }

        var backendTests = FullVerifyCommandTests.StageOf(report, "backend-tests");
        Assert.Equal("pass", backendTests["status"]!.GetValue<string>());
        Assert.Equal(0, backendTests["blockingCount"]!.GetValue<int>());

        var persistenceCompat = FullVerifyCommandTests.StageOf(report, "persistence-compat");
        Assert.Equal("pass", persistenceCompat["status"]!.GetValue<string>());
        Assert.Equal(0, persistenceCompat["blockingCount"]!.GetValue<int>());

        Assert.Equal("fail", FullVerifyCommandTests.StageOf(report, "scenario-probes")["status"]!.GetValue<string>());
        Assert.Contains("Factory mode requires scenario probes", FullVerifyCommandTests.StageOf(report, "scenario-probes")["detail"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("skipped", FullVerifyCommandTests.StageOf(report, "adversarial-probes")["status"]!.GetValue<string>());
        Assert.Equal("skipped", FullVerifyCommandTests.StageOf(report, "ui-audit")["status"]!.GetValue<string>());
        Assert.Contains("No browser routes", FullVerifyCommandTests.StageOf(report, "ui-audit")["detail"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("skipped", FullVerifyCommandTests.StageOf(report, "filmstrip")["status"]!.GetValue<string>());
        Assert.Contains("No verify.filmstrip command", FullVerifyCommandTests.StageOf(report, "filmstrip")["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>The sync-check stage fails on sync drift while every later stage still runs.</summary>
    [Fact]
    public void SyncCheckFailsOnSyncDrift()
    {
        using var temp = ModelFixture.Prepare("small");
        FullVerifyCommandTests.AddSyncTarget(temp.Path);

        // The clean fixture already carries every rendered file up to date,
        // so the appended target alone reports no drift. Deleting the
        // rendered refusal codes file in this copy is the drift the
        // sync-check stage must fail on.
        File.Delete(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Refusals", "LendingRefusalCodes.generated.cs"));
        var result = FullVerifyCommandTests.RunFull(temp.Path);

        Assert.Equal(1, result.Status);
        var report = FullVerifyCommandTests.ReportOf(temp.Path);
        Assert.Equal("fail", report["status"]!.GetValue<string>());
        Assert.Equal(8, report["stages"]!.AsArray().Count);

        var syncCheck = FullVerifyCommandTests.StageOf(report, "sync-check");
        Assert.Equal("fail", syncCheck["status"]!.GetValue<string>());
        Assert.True(syncCheck["blockingCount"]!.GetValue<int>() >= 1);
        Assert.Contains("sync drift findings", syncCheck["detail"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("skipped", FullVerifyCommandTests.StageOf(report, "filmstrip")["status"]!.GetValue<string>());
    }

    /// <summary>Every stage skip flag is refused as an unknown option with exit 2, and no report is written.</summary>
    [Fact]
    public void SkipFlagsAreUsageErrors()
    {
        using var temp = ModelFixture.Prepare("small");

        foreach (var skip in new[] { "--skip-ui", "--skip-filmstrip", "--skip-tests", "--skip-persistence", "--skip-withheld" })
        {
            var result = FullVerifyCommandTests.RunFull(temp.Path, skip);

            Assert.Equal(2, result.Status);
            Assert.Contains($"Unknown option '{skip}'.", result.Stdout + result.Stderr, StringComparison.Ordinal);
        }

        Assert.False(File.Exists(FullVerifyCommandTests.ReportPath(temp.Path)));
    }

    /// <summary>With a UI address configured the UI audit stage skips because the project declares no browser routes.</summary>
    [Fact]
    public void UiAuditSkipsWhenNoBrowserRoutesExist()
    {
        using var temp = ModelFixture.Prepare("small");
        FullVerifyCommandTests.AddStrictVerifyBlock(temp.Path);
        var result = FullVerifyCommandTests.RunFull(temp.Path);

        Assert.Equal(1, result.Status);
        var uiAudit = FullVerifyCommandTests.StageOf(FullVerifyCommandTests.ReportOf(temp.Path), "ui-audit");
        Assert.Equal("skipped", uiAudit["status"]!.GetValue<string>());
        Assert.Contains("No browser routes", uiAudit["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>--adversarial beside --full or full is accepted by the full verification command, because the full run already includes the adversarial stage. The command dispatch routes a standalone --adversarial to the adversarial lane, so this case runs the full command directly.</summary>
    [Fact]
    public void FullWithAdversarialIsAccepted()
    {
        using var temp = ModelFixture.Prepare("small");
        FullVerifyCommandTests.AddStrictVerifyBlock(temp.Path);

        var dashed = RunFullDirect("--full", "--root", temp.Path, "--adversarial");

        Assert.Equal(1, dashed);
        Assert.Equal("skipped", FullVerifyCommandTests.StageOf(FullVerifyCommandTests.ReportOf(temp.Path), "adversarial-probes")["status"]!.GetValue<string>());

        var named = RunFullDirect("full", "--adversarial", "--root", temp.Path);

        Assert.Equal(1, named);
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
        Assert.Equal(8, report["stages"]!.AsArray().Count);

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
        FullVerifyCommandTests.AddStrictVerifyBlock(temp.Path);
        var result = FullVerifyCommandTests.RunFull(temp.Path, "--format", "json");

        Assert.Equal(1, result.Status);
        var printed = JsonNode.Parse(result.Stdout)!.AsObject();
        Assert.Equal(8, printed["stages"]!.AsArray().Count);
        Assert.Equal(8, FullVerifyCommandTests.ReportOf(temp.Path)["stages"]!.AsArray().Count);
        Assert.Equal("pass", FullVerifyCommandTests.StageOf(printed, "backend-tests")["status"]!.GetValue<string>());
        Assert.Equal("pass", FullVerifyCommandTests.StageOf(printed, "persistence-compat")["status"]!.GetValue<string>());
    }

    /// <summary>Runs the full verification command directly, without the command dispatch, under one captured run.</summary>
    /// <param name="args">The command arguments after <c>verify</c>.</param>
    /// <returns>The exit code.</returns>
    static int RunFullDirect(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var variables = new Dictionary<string, string>
        {
            ["LITESPEC_HOME"] = TestCli.Repository,
            ["CI"] = "",
        };
        using var homeScope = LiteSpecHome.UseOverride(TestCli.Repository);

        return CliHost.Run(
            new CliRun(TextWriter.Synchronized(output), TextWriter.Synchronized(error), TestCli.Repository, variables),
            () => FullVerifyCommand.Run(args));
    }
}
