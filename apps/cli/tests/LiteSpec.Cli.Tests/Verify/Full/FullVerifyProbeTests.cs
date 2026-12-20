using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Cli.Tests.Verify.Probes;

namespace LiteSpec.Cli.Tests.Verify.Full;

/// <summary>Proves full verification probe and filmstrip stages: passing and failing probes, adversarial findings, and aggregated failures.</summary>
/// <proves>litespec/core/release#report-verification-exactly</proves>
public sealed class FullVerifyProbeTests
{
    /// <summary>The filmstrip stage passes when the configured command exits 0.</summary>
    [Fact]
    public void FilmstripPassesWhenCommandExitsZero()
    {
        using var temp = ModelFixture.Prepare("small");
        FullVerifyCommandTests.AddStrictVerifyBlock(temp.Path, $"  filmstrip: {FullVerifyCommandTests.YamlSingleQuote(FullVerifyCommandTests.NodeCommand("process.exit(0)"))}");
        var result = FullVerifyCommandTests.RunFull(temp.Path);

        Assert.Equal(1, result.Status);
        var filmstrip = FullVerifyCommandTests.StageOf(FullVerifyCommandTests.ReportOf(temp.Path), "filmstrip");
        Assert.Equal("pass", filmstrip["status"]!.GetValue<string>());
        Assert.Equal(0, filmstrip["blockingCount"]!.GetValue<int>());
    }

    /// <summary>The filmstrip stage fails with the command exit code and its first error line when the command exits non-zero.</summary>
    [Fact]
    public void FilmstripFailsWhenCommandExitsNonZero()
    {
        using var temp = ModelFixture.Prepare("small");
        FullVerifyCommandTests.AddVerifyBlock(temp.Path, $"  filmstrip: {FullVerifyCommandTests.YamlSingleQuote(FullVerifyCommandTests.NodeCommand("process.stderr.write('filmstrip failed'); process.exit(3)"))}");
        var result = FullVerifyCommandTests.RunFull(temp.Path);

        Assert.Equal(1, result.Status);
        var report = FullVerifyCommandTests.ReportOf(temp.Path);
        Assert.Equal("fail", report["status"]!.GetValue<string>());
        var filmstrip = FullVerifyCommandTests.StageOf(report, "filmstrip");
        Assert.Equal("fail", filmstrip["status"]!.GetValue<string>());
        Assert.Equal(1, filmstrip["blockingCount"]!.GetValue<int>());
        Assert.Contains("exited with 3", filmstrip["detail"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Contains("filmstrip failed", filmstrip["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>The scenario probes stage passes when the host answers the expected status and fields, and the adversarial stage passes with it.</summary>
    [Fact]
    public void ScenarioProbesPassWhenHostAnswersTheProbe()
    {
        using var temp = ModelFixture.Prepare("small");
        FullVerifyCommandTests.AddAnonymousProbe(temp.Path);
        FullVerifyCommandTests.AddStrictVerifyBlock(temp.Path);

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent","loanId":"l1"}"""));

        FullVerifyCommandTests.RunSync(temp.Path);

        // A primer probe run records the passing proof the model check reads, so the
        // full run below starts from a verified use case.
        Assert.Equal(0, TestCli.Run(["verify", "--probes", "--root", temp.Path, "--base-url", server.BaseUrl]).Status);
        var result = FullVerifyCommandTests.RunFull(temp.Path, "--base-url", server.BaseUrl);

        Assert.Equal(1, result.Status);
        var report = FullVerifyCommandTests.ReportOf(temp.Path);
        var probes = FullVerifyCommandTests.StageOf(report, "scenario-probes");
        Assert.Equal("pass", probes["status"]!.GetValue<string>());
        Assert.Equal(0, probes["blockingCount"]!.GetValue<int>());

        var adversarial = FullVerifyCommandTests.StageOf(report, "adversarial-probes");
        Assert.Equal("pass", adversarial["status"]!.GetValue<string>());
        Assert.Equal(0, adversarial["blockingCount"]!.GetValue<int>());
        Assert.Contains("held against the adversarial matrices", adversarial["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>The adversarial probes stage fails when a swapped-type replay is accepted, while the scenario probe itself passes.</summary>
    [Fact]
    public void AdversarialProbesFailWhenSwappedInputIsAccepted()
    {
        using var temp = ModelFixture.Prepare("small");
        FullVerifyCommandTests.AddPostProbe(temp.Path);
        FullVerifyCommandTests.AddStrictVerifyBlock(temp.Path);

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent"}"""));

        FullVerifyCommandTests.RunSync(temp.Path);

        // A primer probe run records the passing proof the model check reads, so the
        // full run below starts from a verified use case.
        Assert.Equal(0, TestCli.Run(["verify", "--probes", "--root", temp.Path, "--base-url", server.BaseUrl]).Status);
        var result = FullVerifyCommandTests.RunFull(temp.Path, "--base-url", server.BaseUrl);

        Assert.Equal(1, result.Status);
        var report = FullVerifyCommandTests.ReportOf(temp.Path);
        Assert.Equal("fail", report["status"]!.GetValue<string>());

        var probes = FullVerifyCommandTests.StageOf(report, "scenario-probes");
        Assert.Equal("pass", probes["status"]!.GetValue<string>());
        Assert.Equal(0, probes["blockingCount"]!.GetValue<int>());

        var adversarial = FullVerifyCommandTests.StageOf(report, "adversarial-probes");
        Assert.Equal("fail", adversarial["status"]!.GetValue<string>());
        Assert.True(adversarial["blockingCount"]!.GetValue<int>() >= 1);
        Assert.Contains("adversarial findings", adversarial["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>Failures aggregate across stages: a failing probe and a failing filmstrip command both report, and later stages still run.</summary>
    [Fact]
    public void FailuresAggregateAcrossStages()
    {
        using var temp = ModelFixture.Prepare("small");
        FullVerifyCommandTests.AddAnonymousProbe(temp.Path);
        FullVerifyCommandTests.AddVerifyBlock(temp.Path, $"  filmstrip: {FullVerifyCommandTests.YamlSingleQuote(FullVerifyCommandTests.NodeCommand("process.exit(3)"))}");

        using var server = TestProbeServer.Start((request, body) => (500, """{"error":"boom"}"""));
        var result = FullVerifyCommandTests.RunFull(temp.Path, "--base-url", server.BaseUrl);

        Assert.Equal(1, result.Status);
        var report = FullVerifyCommandTests.ReportOf(temp.Path);
        Assert.Equal("fail", report["status"]!.GetValue<string>());
        Assert.Equal(8, report["stages"]!.AsArray().Count);

        var probes = FullVerifyCommandTests.StageOf(report, "scenario-probes");
        Assert.Equal("fail", probes["status"]!.GetValue<string>());
        Assert.True(probes["blockingCount"]!.GetValue<int>() >= 1);

        var filmstrip = FullVerifyCommandTests.StageOf(report, "filmstrip");
        Assert.Equal("fail", filmstrip["status"]!.GetValue<string>());
        Assert.Contains("exited with 3", filmstrip["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>Scenario probes fail when no host answers the base address.</summary>
    [Fact]
    public void ScenarioProbesFailWhenHostIsUnreachable()
    {
        using var temp = ModelFixture.Prepare("small");
        FullVerifyCommandTests.AddAnonymousProbe(temp.Path);

        var result = FullVerifyCommandTests.RunFull(temp.Path, "--base-url", $"http://127.0.0.1:{FullVerifyCommandTests.FreePort()}");

        Assert.Equal(1, result.Status);
        var probes = FullVerifyCommandTests.StageOf(FullVerifyCommandTests.ReportOf(temp.Path), "scenario-probes");
        Assert.Equal("fail", probes["status"]!.GetValue<string>());
        Assert.True(probes["blockingCount"]!.GetValue<int>() >= 1);
        Assert.Contains("probe findings", probes["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>--format json with probes prints one JSON report: the probe lines stay off standard output.</summary>
    [Fact]
    public void FormatJsonWithProbesPrintsOneJsonReport()
    {
        using var temp = ModelFixture.Prepare("small");
        FullVerifyCommandTests.AddAnonymousProbe(temp.Path);
        FullVerifyCommandTests.AddStrictVerifyBlock(temp.Path);

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent","loanId":"l1"}"""));

        FullVerifyCommandTests.RunSync(temp.Path);

        // A primer probe run records the passing proof the model check reads, so the
        // full run below starts from a verified use case.
        Assert.Equal(0, TestCli.Run(["verify", "--probes", "--root", temp.Path, "--base-url", server.BaseUrl]).Status);
        var result = FullVerifyCommandTests.RunFull(temp.Path, "--base-url", server.BaseUrl, "--format", "json");

        Assert.Equal(1, result.Status);
        var printed = JsonNode.Parse(result.Stdout)!.AsObject();
        Assert.Equal(8, printed["stages"]!.AsArray().Count);
        Assert.Equal("pass", FullVerifyCommandTests.StageOf(printed, "scenario-probes")["status"]!.GetValue<string>());
        Assert.Equal("pass", FullVerifyCommandTests.StageOf(printed, "adversarial-probes")["status"]!.GetValue<string>());
    }

    /// <summary>--format json with a failing probe still prints one JSON report and exits 1.</summary>
    [Fact]
    public void FormatJsonWithFailingProbePrintsOneJsonReport()
    {
        using var temp = ModelFixture.Prepare("small");
        FullVerifyCommandTests.AddAnonymousProbe(temp.Path);

        using var server = TestProbeServer.Start((request, body) => (500, """{"error":"boom"}"""));
        var result = FullVerifyCommandTests.RunFull(temp.Path, "--base-url", server.BaseUrl, "--format", "json");

        Assert.Equal(1, result.Status);
        var printed = JsonNode.Parse(result.Stdout)!.AsObject();
        Assert.Equal("fail", printed["status"]!.GetValue<string>());
        Assert.Equal("fail", FullVerifyCommandTests.StageOf(printed, "scenario-probes")["status"]!.GetValue<string>());
    }
}
