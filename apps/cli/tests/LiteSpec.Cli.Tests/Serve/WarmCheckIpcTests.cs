using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Serve;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Serve;

/// <summary>Proves <c>litespec check</c> answers from a live serve session over the warm IPC endpoint, and runs cold with no noise when none listens.</summary>
public sealed class WarmCheckIpcTests
{
    /// <summary>Runs <c>litespec check</c> for the root with any extra options, capturing the exit code and both streams.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <param name="extra">The extra check options, appended after the root.</param>
    /// <returns>The exit code and the two output streams of the run.</returns>
    static CliResult RunCheck(string root, params string[] extra) =>
        TestCli.Run(["check", "--root", root, .. extra]);

    /// <summary>Writes one record file that does not parse under the fixture product folder.</summary>
    /// <param name="root">The consumer root folder.</param>
    static void BreakFixture(string root)
    {
        var broken = Path.Combine(root, ".litespec", "product", "broken.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(broken)!);
        File.WriteAllText(broken, "type: product\nid: [unclosed\n");
    }

    /// <summary>Stops the warm watchers, lets any queued watcher event land, and settles the published snapshot once more.</summary>
    /// <param name="state">The warm model whose watchers stop.</param>
    static void StopWatchersAndSettle(ServeModel state)
    {
        state.Dispose();
        Thread.Sleep(600);
        state.EnsureFresh();
    }

    /// <summary>With a serve session listening, <c>ModelCommand.Run(["check", ...])</c> answers from the warm snapshot with the identical output and exit code as the cold check.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact]
    public void WarmCheckMatchesColdAndAnswersFromSnapshot()
    {
        using var temp = ModelFixture.Prepare("small");
        var config = ConsumerConfig.Load(temp.Path);
        using var state = new ServeModel(config);
        using var server = ServeIpcServer.Start(state);

        var warm = RunCheck(temp.Path);

        server.Dispose();
        var cold = RunCheck(temp.Path);

        Assert.Equal(cold.Status, warm.Status);
        Assert.Equal(cold.Stdout, warm.Stdout);
        Assert.Equal(cold.Stderr, warm.Stderr);

        // The watchers are stopped and the snapshot settled, so a record broken on
        // disk after that point is invisible to the warm session: answering with the
        // pre-edit text proves the IPC endpoint answered, not a silent cold rebuild.
        StopWatchersAndSettle(state);
        using var restarted = ServeIpcServer.Start(state);
        BreakFixture(temp.Path);

        var staleWarm = RunCheck(temp.Path);

        Assert.Equal(warm.Status, staleWarm.Status);
        Assert.Equal(warm.Stdout, staleWarm.Stdout);
        Assert.DoesNotContain("broken.yaml", staleWarm.Stdout, StringComparison.Ordinal);

        restarted.Dispose();
        var coldAfter = RunCheck(temp.Path);

        Assert.Contains("broken.yaml", coldAfter.Stdout, StringComparison.Ordinal);
        Assert.NotEqual(staleWarm.Stdout, coldAfter.Stdout);
    }

    /// <summary>A direct warm check request in JSON answers ok with the identical payload and exit code as the cold JSON check.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact]
    public void WarmCheckJsonMatchesColdJson()
    {
        using var temp = ModelFixture.Prepare("small");
        var config = ConsumerConfig.Load(temp.Path);
        using var state = new ServeModel(config);
        using var server = ServeIpcServer.Start(state);

        var answered = ServeIpcServer.TryWarmCheck(
            temp.Path,
            new JsonObject { ["release"] = false, ["format"] = "json" },
            out var exitCode,
            out var output);

        Assert.True(answered, "the warm server answered the check request");
        Assert.Contains("\"findings\"", output, StringComparison.Ordinal);

        server.Dispose();
        var cold = RunCheck(temp.Path, "--format", "json");

        Assert.Equal(cold.Status, exitCode);
        Assert.Equal(cold.Stdout.Trim(), output.Trim());
    }

    /// <summary>A module-scoped warm check keeps only that module's findings, identical to the cold module check.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact]
    public void WarmCheckModuleMatchesColdModule()
    {
        using var temp = ModelFixture.Prepare("small");
        var config = ConsumerConfig.Load(temp.Path);
        using var state = new ServeModel(config);
        using var server = ServeIpcServer.Start(state);

        var warm = RunCheck(temp.Path, "--module", "lending");

        server.Dispose();
        var cold = RunCheck(temp.Path, "--module", "lending");

        Assert.Equal(cold.Status, warm.Status);
        Assert.Equal(cold.Stdout, warm.Stdout);
        Assert.Equal(cold.Stderr, warm.Stderr);
    }

    /// <summary>With <c>--verbose</c>, the check bypasses the warm endpoint, rebuilds locally, and prints its timings.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact]
    public void VerboseCheckBypassesWarmDaemon()
    {
        using var temp = ModelFixture.Prepare("small");
        var config = ConsumerConfig.Load(temp.Path);
        using var state = new ServeModel(config);
        using var server = ServeIpcServer.Start(state);

        // The record is broken after the watchers stop, so only a local rebuild can
        // see it: the verbose output naming it proves the warm snapshot was bypassed.
        StopWatchersAndSettle(state);
        BreakFixture(temp.Path);

        var verbose = RunCheck(temp.Path, "--verbose");

        Assert.Contains("Timings:", verbose.Stdout, StringComparison.Ordinal);
        Assert.Contains("broken.yaml", verbose.Stdout, StringComparison.Ordinal);
        Assert.Equal("", verbose.Stderr);
    }

    /// <summary>With no serve session listening, the check falls back to the cold path with the full output and no error noise.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact]
    public void CheckFallsBackToColdWhenNoDaemonListens()
    {
        using var temp = ModelFixture.Prepare("small");

        var result = RunCheck(temp.Path);

        Assert.Equal("", result.Stderr);
        Assert.Contains("Backend reader:", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("findings,", result.Stdout, StringComparison.Ordinal);
        Assert.True(result.Status is 0 or 1 or 3, $"the cold check exit code is a check outcome, was {result.Status}");
    }
}
