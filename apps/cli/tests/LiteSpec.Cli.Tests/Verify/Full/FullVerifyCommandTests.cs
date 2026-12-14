using System.Net.Sockets;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Audit;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Cli.Tests.Verify.Probes;

namespace LiteSpec.Cli.Tests.Verify.Full;

/// <summary>Proves full verification runs every stage, continues past failures, and writes one report.</summary>
/// <proves>litespec/core/release#report-verification-exactly</proves>
[Collection("AuditBrowser")]
public sealed class FullVerifyCommandTests
{
    /// <summary>--help prints the usage text and exits 0, under both spellings of the command.</summary>
    [Fact]
    public void HelpPrintsUsage()
    {
        var dashed = TestCli.Run(["verify", "--full", "--help"]);
        Assert.Equal(0, dashed.Status);
        Assert.Contains("verify --full", dashed.Stdout, StringComparison.Ordinal);

        var named = TestCli.Run(["verify", "full", "--help"]);
        Assert.Equal(0, named.Status);
        Assert.Contains("verify --full", named.Stdout, StringComparison.Ordinal);
    }

    /// <summary>An unknown option is a usage error.</summary>
    [Fact]
    public void UnknownOptionIsAUsageError()
    {
        var result = TestCli.Run(["verify", "--full", "--bogus"]);
        Assert.Equal(2, result.Status);
    }

    /// <summary>A concurrency that is not a positive number is a usage error.</summary>
    [Fact]
    public void InvalidConcurrencyIsAUsageError()
    {
        using var temp = ModelFixture.Prepare("small");

        Assert.Equal(2, RunFull(temp.Path, "--concurrency", "abc").Status);
        Assert.Equal(2, RunFull(temp.Path, "--concurrency", "0").Status);
        Assert.Equal(2, RunFull(temp.Path, "--concurrency", "-1").Status);
    }

    /// <summary>A format other than json or text is a usage error.</summary>
    [Fact]
    public void UnknownFormatIsAUsageError()
    {
        using var temp = ModelFixture.Prepare("small");
        Assert.Equal(2, RunFull(temp.Path, "--format", "yaml").Status);
    }

    /// <summary>--help beside an invalid format is a usage error, not a help exit.</summary>
    [Fact]
    public void HelpWithInvalidFormatIsAUsageError()
    {
        var result = TestCli.Run(["verify", "--full", "--help", "--format", "yaml"]);

        Assert.Equal(2, result.Status);
        Assert.Contains("Unknown format 'yaml'", result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>--help beside a valid format still prints the usage text and exits 0.</summary>
    [Fact]
    public void HelpWithValidFormatPrintsUsage()
    {
        var result = TestCli.Run(["verify", "--full", "--help", "--format", "json"]);

        Assert.Equal(0, result.Status);
        Assert.Contains("verify --full", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Under --format json a usage error prints one JSON error object on standard output, with no text usage.</summary>
    [Fact]
    public void UsageErrorUnderJsonFormatIsAJsonErrorObject()
    {
        using var temp = ModelFixture.Prepare("small");

        var unknown = RunFull(temp.Path, "--format", "json", "--bogus");
        Assert.Equal(2, unknown.Status);
        var unknownError = JsonNode.Parse(unknown.Stdout)!.AsObject();
        Assert.Contains("--bogus", unknownError["error"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.DoesNotContain("Usage:", unknown.Stdout, StringComparison.Ordinal);

        var address = RunFull(temp.Path, "--format", "json", "--base-url", "not-a-url");
        Assert.Equal(2, address.Status);
        var addressError = JsonNode.Parse(address.Stdout)!.AsObject();
        Assert.Contains("Base address 'not-a-url'", addressError["error"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.False(File.Exists(ReportPath(temp.Path)));
    }

    /// <summary>A base address that is no HTTP address is a usage error and writes no report.</summary>
    [Fact]
    public void InvalidBaseAddressIsAUsageError()
    {
        using var temp = ModelFixture.Prepare("small");
        var result = RunFull(temp.Path, "--base-url", "not-a-url");

        Assert.Equal(2, result.Status);
        Assert.False(File.Exists(ReportPath(temp.Path)));
    }

    /// <summary>A root with no project file is a usage error.</summary>
    [Fact]
    public void MissingProjectIsAUsageError()
    {
        using var temp = TestCli.Temp("full-cases");
        Assert.Equal(2, RunFull(temp.Path).Status);
    }

    /// <summary>A clean project runs all six stages in order, skips the unconfigured ones, and writes the report schema.</summary>
    [Fact]
    public void CleanRunWritesAllSixStagesInOrder()
    {
        using var temp = ModelFixture.Prepare("small");
        var result = RunFull(temp.Path, "--concurrency", "2");

        Assert.Equal(0, result.Status);
        var report = ReportOf(temp.Path);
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

        var modelCheck = StageOf(report, "model-check");
        Assert.Equal("pass", modelCheck["status"]!.GetValue<string>());
        Assert.Equal(0, modelCheck["blockingCount"]!.GetValue<int>());
        Assert.Equal("0 open blocking findings", modelCheck["detail"]!.GetValue<string>());

        var syncCheck = StageOf(report, "sync-check");
        Assert.Equal("pass", syncCheck["status"]!.GetValue<string>());
        Assert.Equal(0, syncCheck["blockingCount"]!.GetValue<int>());
        Assert.Equal("0 sync drift findings", syncCheck["detail"]!.GetValue<string>());

        Assert.Equal("skipped", StageOf(report, "scenario-probes")["status"]!.GetValue<string>());
        Assert.Contains("No scenario probes", StageOf(report, "scenario-probes")["detail"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("skipped", StageOf(report, "adversarial-probes")["status"]!.GetValue<string>());
        Assert.Equal("skipped", StageOf(report, "ui-audit")["status"]!.GetValue<string>());
        Assert.Contains("No UI address", StageOf(report, "ui-audit")["detail"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("skipped", StageOf(report, "filmstrip")["status"]!.GetValue<string>());
        Assert.Contains("No verify.filmstrip command", StageOf(report, "filmstrip")["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>The sync-check stage fails on sync drift while every later stage still runs.</summary>
    [Fact]
    public void SyncCheckFailsOnSyncDrift()
    {
        using var temp = ModelFixture.Prepare("small");
        AddSyncTarget(temp.Path);
        var result = RunFull(temp.Path);

        Assert.Equal(1, result.Status);
        var report = ReportOf(temp.Path);
        Assert.Equal("fail", report["status"]!.GetValue<string>());
        Assert.Equal(6, report["stages"]!.AsArray().Count);

        var syncCheck = StageOf(report, "sync-check");
        Assert.Equal("fail", syncCheck["status"]!.GetValue<string>());
        Assert.True(syncCheck["blockingCount"]!.GetValue<int>() >= 1);
        Assert.Contains("sync drift findings", syncCheck["detail"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("skipped", StageOf(report, "filmstrip")["status"]!.GetValue<string>());
    }

    /// <summary>--skip-ui and --skip-filmstrip skip their stages even when both are configured.</summary>
    [Fact]
    public void SkipFlagsSkipConfiguredStages()
    {
        using var temp = ModelFixture.Prepare("small");
        AddVerifyBlock(temp.Path, "  uiBaseUrl: http://127.0.0.1:9", $"  filmstrip: {YamlSingleQuote(NodeCommand("process.exit(0)"))}");
        var result = RunFull(temp.Path, "--skip-ui", "--skip-filmstrip");

        Assert.Equal(0, result.Status);
        var report = ReportOf(temp.Path);
        Assert.Equal("skipped", StageOf(report, "ui-audit")["status"]!.GetValue<string>());
        Assert.Contains("--skip-ui", StageOf(report, "ui-audit")["detail"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("skipped", StageOf(report, "filmstrip")["status"]!.GetValue<string>());
        Assert.Contains("--skip-filmstrip", StageOf(report, "filmstrip")["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>Without --skip-ui the UI audit stage skips because the project declares no browser routes.</summary>
    [Fact]
    public void UiAuditSkipsWhenNoBrowserRoutesExist()
    {
        using var temp = ModelFixture.Prepare("small");
        AddVerifyBlock(temp.Path, "  uiBaseUrl: http://127.0.0.1:9");
        var result = RunFull(temp.Path);

        Assert.Equal(0, result.Status);
        var uiAudit = StageOf(ReportOf(temp.Path), "ui-audit");
        Assert.Equal("skipped", uiAudit["status"]!.GetValue<string>());
        Assert.Contains("No browser routes", uiAudit["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }
    /// <summary>With browser routes and a UI address the UI audit stage runs the audit and passes on a clean audit.</summary>
    [Fact]
    public void UiAuditPassesWhenRoutesExistAndAuditIsClean()
    {
        using var temp = ModelFixture.Prepare("large");
        AuditOptions? captured = null;
        AuditBrowser.Runner = (options, _, _, _) =>
        {
            captured = options;
            return Task.FromResult<AuditBrowser.Run?>(new AuditBrowser.Run([], ["loans--light--390.png"]));
        };

        try
        {
            var result = RunFullInProcess(temp.Path, "--ui-url", "http://127.0.0.1:9", "--concurrency", "2");

            Assert.Equal(0, result.Status);
            var uiAudit = StageOf(ReportOf(temp.Path), "ui-audit");
            Assert.Equal("pass", uiAudit["status"]!.GetValue<string>());
            Assert.Equal(0, uiAudit["blockingCount"]!.GetValue<int>());
            Assert.Contains("UI audit passed across", uiAudit["detail"]!.GetValue<string>(), StringComparison.Ordinal);
            Assert.Contains("routes", uiAudit["detail"]!.GetValue<string>(), StringComparison.Ordinal);
            Assert.NotNull(captured);
            Assert.Equal(2, captured!.Concurrency);
            Assert.Equal("http://127.0.0.1:9", captured.BaseUrl);
        }
        finally
        {
            AuditBrowser.Runner = null;
        }
    }

    /// <summary>With browser routes and a UI address the UI audit stage fails when the audit reports findings.</summary>
    [Fact]
    public void UiAuditFailsWhenRoutesExistAndAuditReportsFindings()
    {
        using var temp = ModelFixture.Prepare("large");
        AuditBrowser.Runner = (_, _, _, _) => Task.FromResult<AuditBrowser.Run?>(new AuditBrowser.Run(
            [new AuditRawFinding("raw-text-leak", "main", "The page shows raw text 'undefined'.", "/loans", "light", 390)],
            ["loans--light--390.png"]));

        try
        {
            var result = RunFullInProcess(temp.Path, "--ui-url", "http://127.0.0.1:9", "--concurrency", "2");

            Assert.Equal(1, result.Status);
            var report = ReportOf(temp.Path);
            Assert.Equal("fail", report["status"]!.GetValue<string>());
            var uiAudit = StageOf(report, "ui-audit");
            Assert.Equal("fail", uiAudit["status"]!.GetValue<string>());
            Assert.Equal(1, uiAudit["blockingCount"]!.GetValue<int>());
            Assert.Contains("UI audit exited with 1", uiAudit["detail"]!.GetValue<string>(), StringComparison.Ordinal);
            Assert.Equal("skipped", StageOf(report, "filmstrip")["status"]!.GetValue<string>());
        }
        finally
        {
            AuditBrowser.Runner = null;
        }
    }

    /// <summary>--adversarial beside --full or full is accepted, because the full run already includes the adversarial stage.</summary>
    [Fact]
    public void FullWithAdversarialSucceeds()
    {
        using var temp = ModelFixture.Prepare("small");

        var dashed = RunFull(temp.Path, "--adversarial");

        Assert.Equal(0, dashed.Status);
        Assert.Equal("pass", ReportOf(temp.Path)["status"]!.GetValue<string>());

        var named = TestCli.Run(["verify", "full", "--adversarial", "--root", temp.Path]);

        Assert.Equal(0, named.Status);
        Assert.Equal("pass", ReportOf(temp.Path)["status"]!.GetValue<string>());
        Assert.Equal("skipped", StageOf(ReportOf(temp.Path), "adversarial-probes")["status"]!.GetValue<string>());
    }

    /// <summary>The verify.ui block forwards states, storage state, widths, schemes, and routes to the UI audit.</summary>
    [Fact]
    public void VerifyUiForwardsToTheUiAudit()
    {
        using var temp = ModelFixture.Prepare("large");
        File.WriteAllText(Path.Combine(temp.Path, "storage-state.json"), "{}");
        File.WriteAllText(Path.Combine(temp.Path, "routes.yaml"), "- path: /loans\n- path: /sign-in\n");
        AddVerifyBlock(
            temp.Path,
            "  ui:",
            "    states:",
            "    - anonymous",
            "    - authenticated",
            "    storageState: storage-state.json",
            "    widths:",
            "    - 390",
            "    - 768",
            "    schemes:",
            "    - light",
            "    routes: routes.yaml");
        AuditOptions? captured = null;
        AuditBrowser.Runner = (options, _, _, _) =>
        {
            captured = options;
            return Task.FromResult<AuditBrowser.Run?>(new AuditBrowser.Run([], ["loans--light--390.png"]));
        };

        try
        {
            var result = RunFullInProcess(temp.Path, "--ui-url", "http://127.0.0.1:9", "--concurrency", "2");

            var uiAudit = StageOf(ReportOf(temp.Path), "ui-audit");
            Assert.Equal("pass", uiAudit["status"]!.GetValue<string>());
            Assert.Equal(0, result.Status);
            Assert.NotNull(captured);
            Assert.Equal(["anonymous", "authenticated"], captured!.States);
            Assert.Equal([390, 768], captured.Widths);
            Assert.Equal(["light"], captured.Schemes);
            Assert.Equal(Path.Combine(temp.Path, "storage-state.json"), captured.StorageState);
            Assert.Equal(Path.Combine(temp.Path, "routes.yaml"), captured.RoutesFile);
        }
        finally
        {
            AuditBrowser.Runner = null;
        }
    }

    /// <summary>A parameterized route no cast entry resolves prints a warning instead of vanishing from the UI audit stage.</summary>
    [Fact]
    public void UnresolvedParameterizedRoutePrintsAWarning()
    {
        using var temp = ModelFixture.Prepare("large");
        var folder = Path.Combine(temp.Path, ".litespec", "behavior", "entry-points", "library-app", "screens", "library-app.mystery");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "library-app.mystery.yaml"),
            """
            type: screen
            id: screen/library-app.mystery
            title: Mystery
            summary: A reader opens a mystery loan.
            route: /loans/{nonexistentRef}
            offers:
            - use-case/lending.read-loan
            serves:
            - step/borrow-and-return.review-loans
            job: The reader checks one loan.
            archetype: detail
            states:
            - name: loading
              shows: The loan facts show as placeholders while the loan loads.
            """);
        AuditBrowser.Runner = (_, _, _, _) =>
            Task.FromResult<AuditBrowser.Run?>(new AuditBrowser.Run([], ["loans--light--390.png"]));

        try
        {
            var result = RunFullInProcess(temp.Path, "--ui-url", "http://127.0.0.1:9");

            Assert.Contains("was not audited", result.Stderr, StringComparison.Ordinal);
            var uiAudit = StageOf(ReportOf(temp.Path), "ui-audit");
            Assert.Contains("not audited", uiAudit["detail"]!.GetValue<string>(), StringComparison.Ordinal);
        }
        finally
        {
            AuditBrowser.Runner = null;
        }
    }

    /// <summary>The filmstrip stage passes when the configured command exits 0.</summary>
    [Fact]
    public void FilmstripPassesWhenCommandExitsZero()
    {
        using var temp = ModelFixture.Prepare("small");
        AddVerifyBlock(temp.Path, $"  filmstrip: {YamlSingleQuote(NodeCommand("process.exit(0)"))}");
        var result = RunFull(temp.Path);

        Assert.Equal(0, result.Status);
        var filmstrip = StageOf(ReportOf(temp.Path), "filmstrip");
        Assert.Equal("pass", filmstrip["status"]!.GetValue<string>());
        Assert.Equal(0, filmstrip["blockingCount"]!.GetValue<int>());
    }

    /// <summary>The filmstrip stage fails with the command exit code and its first error line when the command exits non-zero.</summary>
    [Fact]
    public void FilmstripFailsWhenCommandExitsNonZero()
    {
        using var temp = ModelFixture.Prepare("small");
        AddVerifyBlock(temp.Path, $"  filmstrip: {YamlSingleQuote(NodeCommand("process.stderr.write('filmstrip failed'); process.exit(3)"))}");
        var result = RunFull(temp.Path);

        Assert.Equal(1, result.Status);
        var report = ReportOf(temp.Path);
        Assert.Equal("fail", report["status"]!.GetValue<string>());
        var filmstrip = StageOf(report, "filmstrip");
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
        AddAnonymousProbe(temp.Path);

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent","loanId":"l1"}"""));

        // A primer probe run records the passing proof the model check reads, so the
        // full run below starts from a verified use case.
        Assert.Equal(0, TestCli.Run(["verify", "--root", temp.Path, "--base-url", server.BaseUrl]).Status);
        var result = RunFull(temp.Path, "--base-url", server.BaseUrl);

        Assert.Equal(0, result.Status);
        var report = ReportOf(temp.Path);
        Assert.Equal("pass", report["status"]!.GetValue<string>());
        var probes = StageOf(report, "scenario-probes");
        Assert.Equal("pass", probes["status"]!.GetValue<string>());
        Assert.Equal(0, probes["blockingCount"]!.GetValue<int>());

        var adversarial = StageOf(report, "adversarial-probes");
        Assert.Equal("pass", adversarial["status"]!.GetValue<string>());
        Assert.Equal(0, adversarial["blockingCount"]!.GetValue<int>());
        Assert.Contains("held against the adversarial matrices", adversarial["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>The adversarial probes stage fails when a swapped-type replay is accepted, while the scenario probe itself passes.</summary>
    [Fact]
    public void AdversarialProbesFailWhenSwappedInputIsAccepted()
    {
        using var temp = ModelFixture.Prepare("small");
        AddPostProbe(temp.Path);

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent"}"""));

        // A primer probe run records the passing proof the model check reads, so the
        // full run below starts from a verified use case.
        Assert.Equal(0, TestCli.Run(["verify", "--root", temp.Path, "--base-url", server.BaseUrl]).Status);
        var result = RunFull(temp.Path, "--base-url", server.BaseUrl);

        Assert.Equal(1, result.Status);
        var report = ReportOf(temp.Path);
        Assert.Equal("fail", report["status"]!.GetValue<string>());

        var probes = StageOf(report, "scenario-probes");
        Assert.Equal("pass", probes["status"]!.GetValue<string>());
        Assert.Equal(0, probes["blockingCount"]!.GetValue<int>());

        var adversarial = StageOf(report, "adversarial-probes");
        Assert.Equal("fail", adversarial["status"]!.GetValue<string>());
        Assert.True(adversarial["blockingCount"]!.GetValue<int>() >= 1);
        Assert.Contains("adversarial findings", adversarial["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>Failures aggregate across stages: a failing probe and a failing filmstrip command both report, and later stages still run.</summary>
    [Fact]
    public void FailuresAggregateAcrossStages()
    {
        using var temp = ModelFixture.Prepare("small");
        AddAnonymousProbe(temp.Path);
        AddVerifyBlock(temp.Path, $"  filmstrip: {YamlSingleQuote(NodeCommand("process.exit(3)"))}");

        using var server = TestProbeServer.Start((request, body) => (500, """{"error":"boom"}"""));
        var result = RunFull(temp.Path, "--base-url", server.BaseUrl);

        Assert.Equal(1, result.Status);
        var report = ReportOf(temp.Path);
        Assert.Equal("fail", report["status"]!.GetValue<string>());
        Assert.Equal(6, report["stages"]!.AsArray().Count);

        var probes = StageOf(report, "scenario-probes");
        Assert.Equal("fail", probes["status"]!.GetValue<string>());
        Assert.True(probes["blockingCount"]!.GetValue<int>() >= 1);

        var filmstrip = StageOf(report, "filmstrip");
        Assert.Equal("fail", filmstrip["status"]!.GetValue<string>());
        Assert.Contains("exited with 3", filmstrip["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>Scenario probes fail when no host answers the base address.</summary>
    [Fact]
    public void ScenarioProbesFailWhenHostIsUnreachable()
    {
        using var temp = ModelFixture.Prepare("small");
        AddAnonymousProbe(temp.Path);

        var result = RunFull(temp.Path, "--base-url", $"http://127.0.0.1:{FreePort()}");

        Assert.Equal(1, result.Status);
        var probes = StageOf(ReportOf(temp.Path), "scenario-probes");
        Assert.Equal("fail", probes["status"]!.GetValue<string>());
        Assert.True(probes["blockingCount"]!.GetValue<int>() >= 1);
        Assert.Contains("probe findings", probes["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>A blocking model finding fails the model-check stage while every later stage still runs.</summary>
    [Fact]
    public void ModelCheckFailureStillRunsLaterStages()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteBrokenLink(temp.Path);
        var result = RunFull(temp.Path);

        Assert.Equal(1, result.Status);
        var report = ReportOf(temp.Path);
        Assert.Equal(6, report["stages"]!.AsArray().Count);

        var modelCheck = StageOf(report, "model-check");
        Assert.Equal("fail", modelCheck["status"]!.GetValue<string>());
        Assert.True(modelCheck["blockingCount"]!.GetValue<int>() >= 1);
        Assert.Contains("open blocking findings", modelCheck["detail"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("skipped", StageOf(report, "filmstrip")["status"]!.GetValue<string>());
    }

    /// <summary>--format json prints the report as one JSON object on standard output.</summary>
    [Fact]
    public void FormatJsonPrintsTheReport()
    {
        using var temp = ModelFixture.Prepare("small");
        var result = RunFull(temp.Path, "--format", "json");

        Assert.Equal(0, result.Status);
        var printed = JsonNode.Parse(result.Stdout)!.AsObject();
        Assert.Equal("pass", printed["status"]!.GetValue<string>());
        Assert.Equal(6, printed["stages"]!.AsArray().Count);
        Assert.Equal(6, ReportOf(temp.Path)["stages"]!.AsArray().Count);
    }

    /// <summary>--format json with probes prints one JSON report: the probe lines stay off standard output.</summary>
    [Fact]
    public void FormatJsonWithProbesPrintsOneJsonReport()
    {
        using var temp = ModelFixture.Prepare("small");
        AddAnonymousProbe(temp.Path);

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent","loanId":"l1"}"""));

        // A primer probe run records the passing proof the model check reads, so the
        // full run below starts from a verified use case.
        Assert.Equal(0, TestCli.Run(["verify", "--root", temp.Path, "--base-url", server.BaseUrl]).Status);
        var result = RunFull(temp.Path, "--base-url", server.BaseUrl, "--format", "json");

        Assert.Equal(0, result.Status);
        var printed = JsonNode.Parse(result.Stdout)!.AsObject();
        Assert.Equal("pass", printed["status"]!.GetValue<string>());
        Assert.Equal(6, printed["stages"]!.AsArray().Count);
        Assert.Equal("pass", StageOf(printed, "scenario-probes")["status"]!.GetValue<string>());
        Assert.Equal("pass", StageOf(printed, "adversarial-probes")["status"]!.GetValue<string>());
    }

    /// <summary>--format json with a failing probe still prints one JSON report and exits 1.</summary>
    [Fact]
    public void FormatJsonWithFailingProbePrintsOneJsonReport()
    {
        using var temp = ModelFixture.Prepare("small");
        AddAnonymousProbe(temp.Path);

        using var server = TestProbeServer.Start((request, body) => (500, """{"error":"boom"}"""));
        var result = RunFull(temp.Path, "--base-url", server.BaseUrl, "--format", "json");

        Assert.Equal(1, result.Status);
        var printed = JsonNode.Parse(result.Stdout)!.AsObject();
        Assert.Equal("fail", printed["status"]!.GetValue<string>());
        Assert.Equal("fail", StageOf(printed, "scenario-probes")["status"]!.GetValue<string>());
    }
    /// <summary>Runs the full verification command and captures its output without the command dispatch.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="extra">The extra arguments after --root.</param>
    /// <returns>The exit code and the two output streams.</returns>
    static CliResult RunFull(string root, params string[] extra)
    {
        var args = new List<string> { "verify", "--full", "--root", root };
        args.AddRange(extra);
        return TestCli.Run(args);
    }

    /// <summary>Runs the full verification command inside this process, so a canned audit browser runner applies.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="extra">The extra arguments after --root.</param>
    /// <returns>The exit code and the two output streams.</returns>
    static CliResult RunFullInProcess(string root, params string[] extra)
    {
        var args = new List<string> { "verify", "--full", "--root", root };
        args.AddRange(extra);
        return TestCli.RunInProcess([.. args]);
    }

    /// <summary>Adds one refusal-codes sync target whose rendered file is missing, so the sync check reports drift.</summary>
    /// <param name="root">The fixture root.</param>
    static void AddSyncTarget(string root)
    {
        var project = Path.Combine(root, ".litespec", "project.yaml");
        File.AppendAllText(project, Environment.NewLine + "sync:\n- kind: refusal-codes\n  stack: dotnet\n  path: apps/gen\n  namespace: Library.{Module}\n");
    }

    /// <summary>Reads the full verification report of one consumer.</summary>
    /// <param name="root">The fixture root.</param>
    /// <returns>The report object.</returns>
    static JsonObject ReportOf(string root) =>
        JsonNode.Parse(File.ReadAllText(ReportPath(root)))!.AsObject();

    /// <summary>The full verification report path of one consumer.</summary>
    /// <param name="root">The fixture root.</param>
    /// <returns>The absolute report path.</returns>
    static string ReportPath(string root) => Path.Combine(root, ".litespec", "verify", "full-report.json");

    /// <summary>The stage entry with the given name.</summary>
    /// <param name="report">The report object.</param>
    /// <param name="name">The stage name.</param>
    /// <returns>The stage object.</returns>
    static JsonObject StageOf(JsonObject report, string name) =>
        report["stages"]!.AsArray().Select(stage => stage!.AsObject())
            .First(stage => stage["name"]!.GetValue<string>() == name);

    /// <summary>Adds one anonymous probe scenario to the borrow-copy use case.</summary>
    /// <param name="root">The fixture root.</param>
    static void AddAnonymousProbe(string root)
    {
        var page = Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");
        var scenario = $"""
            scenarios:
            - id: scenario/borrow-copy.borrowing-succeeds
              title: Added Probe
              given: A reader holds a copy.
              when: The reader borrows the copy.
              then: The copy is lent.
              result: result/borrow-copy.borrowed
              probe:
                request:
                  method: GET
                  path: /api/loans
                expect:
                  status: 200
                  fields:
                  - path: /state
                    equals: lent
            """;
        File.AppendAllText(page, scenario + "\n");
    }

    /// <summary>Adds one anonymous POST probe with an object body to the borrow-copy use case.</summary>
    /// <param name="root">The fixture root.</param>
    static void AddPostProbe(string root)
    {
        var page = Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");
        var scenario = $"""
            scenarios:
            - id: scenario/borrow-copy.borrowing-post-succeeds
              title: Added Post Probe
              given: A reader holds a copy.
              when: The reader borrows the copy.
              then: The copy is lent.
              result: result/borrow-copy.borrowed
              probe:
                request:
                  method: POST
                  path: /api/loans
                  body:
                    amount: 42.5
                expect:
                  status: 200
            """;
        File.AppendAllText(page, scenario + "\n");
    }

    /// <summary>Adds the verify block holding the given lines to the project file.</summary>
    /// <param name="root">The fixture root.</param>
    /// <param name="lines">The verify block lines, indented under verify.</param>
    static void AddVerifyBlock(string root, params string[] lines)
    {
        var project = Path.Combine(root, ".litespec", "project.yaml");
        var block = string.Join(Environment.NewLine, lines);
        File.AppendAllText(project, $"{Environment.NewLine}verify:{Environment.NewLine}{block}{Environment.NewLine}");
    }

    /// <summary>Writes a standalone document naming a file that exists nowhere, so the link check reports link-unknown.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    static void WriteBrokenLink(string root)
    {
        var path = Path.Combine(root, ".litespec", "shelf-plan-note.md");
        File.WriteAllText(path, "# Shelf Plan Note\n\nThe [shelf plan](shelves/plan.md) places every copy.\n");
    }

    /// <summary>A node command line that runs the script, quoted for both the Windows shell and sh.</summary>
    /// <param name="script">The JavaScript to run.</param>
    /// <returns>The command line.</returns>
    static string NodeCommand(string script) => $"node -e \"{script}\"";

    /// <summary>Quotes one line as a YAML single-quoted scalar.</summary>
    /// <param name="value">The scalar text.</param>
    /// <returns>The quoted scalar.</returns>
    static string YamlSingleQuote(string value) => $"'{value.Replace("'", "''", StringComparison.Ordinal)}'";

    /// <summary>Finds a free local port for the unreachable case.</summary>
    /// <returns>The free port number.</returns>
    static int FreePort()
    {
        using var socket = new TcpListener(System.Net.IPAddress.Loopback, 0);
        socket.Start();
        var port = ((System.Net.IPEndPoint)socket.LocalEndpoint).Port;
        socket.Stop();
        return port;
    }
}
