using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Verify.Full;

/// <summary>Proves the configured backend-tests, persistence-compat and withheld-proofs stages of full verification.</summary>
/// <proves>litespec/core/release#report-verification-exactly</proves>
public sealed class FullVerifyStagesTests
{
    /// <summary>A project that configures no required verify field fails the backend-tests, persistence-compat, and ui-audit stages.</summary>
    [Fact]
    public void UnconfiguredProjectFailsStrictStages()
    {
        using var temp = ModelFixture.Prepare("small");
        var result = FullVerifyCommandTests.RunFull(temp.Path);

        Assert.Equal(1, result.Status);
        var report = FullVerifyCommandTests.ReportOf(temp.Path);
        Assert.Equal(
            ["backend-tests", "model-check", "sync-check", "persistence-compat", "scenario-probes", "adversarial-probes", "ui-audit", "filmstrip"],
            StageNames(report));

        var backendTests = FullVerifyCommandTests.StageOf(report, "backend-tests");
        Assert.Equal("fail", backendTests["status"]!.GetValue<string>());
        Assert.Contains("verify.tests", backendTests["detail"]!.GetValue<string>(), StringComparison.Ordinal);

        var persistenceCompat = FullVerifyCommandTests.StageOf(report, "persistence-compat");
        Assert.Equal("fail", persistenceCompat["status"]!.GetValue<string>());
        Assert.Contains("verify.persistence", persistenceCompat["detail"]!.GetValue<string>(), StringComparison.Ordinal);

        var uiAudit = FullVerifyCommandTests.StageOf(report, "ui-audit");
        Assert.Equal("fail", uiAudit["status"]!.GetValue<string>());
        Assert.Contains("verify.uiBaseUrl", uiAudit["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>Configured tests, persistence and withheld stages run in order and pass.</summary>
    [Fact]
    public void ConfiguredStagesPassInOrder()
    {
        using var temp = ModelFixture.Prepare("small");
        AddStageBlock(temp.Path, "process.exit(0)", "process.exit(0)", passing: true);
        var result = FullVerifyCommandTests.RunFull(temp.Path);

        Assert.Equal(1, result.Status);
        var report = FullVerifyCommandTests.ReportOf(temp.Path);
        Assert.Equal(
            ["backend-tests", "model-check", "sync-check", "persistence-compat", "withheld-proofs", "scenario-probes", "adversarial-probes", "ui-audit", "filmstrip"],
            StageNames(report));
        Assert.Equal("pass", FullVerifyCommandTests.StageOf(report, "backend-tests")["status"]!.GetValue<string>());
        Assert.Equal("pass", FullVerifyCommandTests.StageOf(report, "persistence-compat")["status"]!.GetValue<string>());
        Assert.Equal("pass", FullVerifyCommandTests.StageOf(report, "withheld-proofs")["status"]!.GetValue<string>());
    }

    /// <summary>The backend-tests stage runs before the model-check stage.</summary>
    [Fact]
    public void BackendTestsRunBeforeModelCheck()
    {
        using var temp = ModelFixture.Prepare("small");
        AddStageBlock(temp.Path, "process.exit(0)", "process.exit(0)", passing: true);
        var result = FullVerifyCommandTests.RunFull(temp.Path);

        Assert.Equal(1, result.Status);
        var names = StageNames(FullVerifyCommandTests.ReportOf(temp.Path));
        Assert.True(Array.IndexOf(names, "backend-tests") < Array.IndexOf(names, "model-check"));
    }

    /// <summary>A failing backend-tests command fails its stage while the model check still runs.</summary>
    [Fact]
    public void FailingBackendTestsFailStageAndContinue()
    {
        using var temp = ModelFixture.Prepare("small");
        AddStageBlock(temp.Path, "process.exit(1)", "process.exit(0)", passing: true);
        var result = FullVerifyCommandTests.RunFull(temp.Path);

        Assert.Equal(1, result.Status);
        var report = FullVerifyCommandTests.ReportOf(temp.Path);
        var backend = FullVerifyCommandTests.StageOf(report, "backend-tests");
        Assert.Equal("fail", backend["status"]!.GetValue<string>());
        Assert.Contains("exited with 1", backend["detail"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Contains(StageNames(report), name => name == "model-check");
        Assert.Contains(StageNames(report), name => name == "sync-check");
    }

    /// <summary>A failing withheld command fails the withheld-proofs stage.</summary>
    [Fact]
    public void FailingWithheldCommandFailsStage()
    {
        using var temp = ModelFixture.Prepare("small");
        AddStageBlock(temp.Path, "process.exit(0)", "process.exit(3)", passing: true);
        var result = FullVerifyCommandTests.RunFull(temp.Path);

        Assert.Equal(1, result.Status);
        var withheld = FullVerifyCommandTests.StageOf(FullVerifyCommandTests.ReportOf(temp.Path), "withheld-proofs");
        Assert.Equal("fail", withheld["status"]!.GetValue<string>());
        Assert.Contains("exited with 3", withheld["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>A persistence harness reporting a failed snapshot fails the persistence-compat stage.</summary>
    [Fact]
    public void FailingPersistenceHarnessFailsStage()
    {
        using var temp = ModelFixture.Prepare("small");
        AddStageBlock(temp.Path, "process.exit(0)", "process.exit(0)", passing: false);
        var result = FullVerifyCommandTests.RunFull(temp.Path);

        Assert.Equal(1, result.Status);
        var persistence = FullVerifyCommandTests.StageOf(FullVerifyCommandTests.ReportOf(temp.Path), "persistence-compat");
        Assert.Equal("fail", persistence["status"]!.GetValue<string>());
        Assert.Contains("exited with 1", persistence["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>Every stage skip flag is refused as an unknown option with exit 2.</summary>
    [Fact]
    public void SkipFlagsAreUsageErrors()
    {
        using var temp = ModelFixture.Prepare("small");
        AddStageBlock(temp.Path, "process.exit(1)", "process.exit(1)", passing: false);

        foreach (var skip in new[] { "--skip-tests", "--skip-persistence", "--skip-withheld", "--skip-ui", "--skip-filmstrip" })
        {
            var result = FullVerifyCommandTests.RunFull(temp.Path, skip);

            Assert.Equal(2, result.Status);
            Assert.Contains($"Unknown option '{skip}'.", result.Stdout + result.Stderr, StringComparison.Ordinal);
        }
    }

    /// <summary>The stage names of one report, in report order.</summary>
    /// <param name="report">The report object.</param>
    /// <returns>The stage names.</returns>
    private static string[] StageNames(JsonObject report) =>
        [.. report["stages"]!.AsArray().Select(stage => stage!.AsObject()["name"]!.GetValue<string>())];

    /// <summary>Adds the verify block naming the tests command, the withheld command and the persistence harness.</summary>
    /// <param name="root">The fixture root.</param>
    /// <param name="testsScript">The JavaScript the tests command runs.</param>
    /// <param name="withheldScript">The JavaScript the withheld command runs.</param>
    /// <param name="passing">Whether the persistence harness reports every snapshot ok.</param>
    private static void AddStageBlock(string root, string testsScript, string withheldScript, bool passing)
    {
        var harness = passing
            ? "console.log(JSON.stringify({ file: 'snap.json', status: 'ok', message: '' }));"
            : "console.log(JSON.stringify({ file: 'snap.json', status: 'failed', message: 'shape changed' }));";
        File.WriteAllText(Path.Combine(root, "harness.js"), harness + "\n");
        var snapshots = Path.Combine(root, ".litespec", "proof", "persistence-snapshots", "v1");
        Directory.CreateDirectory(snapshots);
        File.WriteAllText(Path.Combine(snapshots, "snap.json"), "{}\n");
        FullVerifyCommandTests.AddVerifyBlock(
            root,
            $"  tests: {FullVerifyCommandTests.YamlSingleQuote(FullVerifyCommandTests.NodeCommand(testsScript))}",
            $"  withheld: {FullVerifyCommandTests.YamlSingleQuote(FullVerifyCommandTests.NodeCommand(withheldScript))}",
            "  uiBaseUrl: http://127.0.0.1:9",
            "  persistence:",
            $"    command: {FullVerifyCommandTests.YamlSingleQuote("node harness.js")}");
    }
}
