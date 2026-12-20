using System.Diagnostics;
using System.Net;
using System.Text;
using System.Net.Sockets;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Serve;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Cli.Tests.Verify.Full;
using LiteSpec.Cli.Tests.Verify.Probes;

namespace LiteSpec.Cli.Tests.Serve;

/// <summary>Proves the live verify-slice execution of the serve tools: sync drift on owned paths and targeted probes under a timeout.</summary>
/// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
public sealed class VerifySliceRunnerTests
{
    /// <summary>The borrow use case the slice tests read from the small fixture.</summary>
    internal const string BorrowId = "use-case/lending.borrow-copy";

    /// <summary>Opens a warm model over the prepared fixture.</summary>
    /// <param name="prepared">The prepared fixture folder.</param>
    /// <returns>The warm model; the caller disposes it.</returns>
    internal static ServeModel OpenState(TempFolder prepared) => new(ConsumerConfig.Load(prepared.Path));

    /// <summary>The borrow-copy record file of the prepared fixture.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The record file path.</returns>
    internal static string BorrowFile(string root) =>
        Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");

    /// <summary>Appends the use-case-messages sync target to the fixture project file.</summary>
    /// <param name="root">The prepared fixture root.</param>
    internal static void AppendUseCaseMessagesTarget(string root) =>
        File.AppendAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            "\nsync:\n- kind: use-case-messages\n  stack: dotnet\n  path: apps/api/src/Modules/Library.{Module}\n  namespace: Library.{Module}\n");

    /// <summary>Appends YAML text to the fixture project file.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="text">The YAML text to append.</param>
    internal static void AppendProjectYaml(string root, string text) =>
        File.AppendAllText(Path.Combine(root, ".litespec", "project.yaml"), text);

    /// <summary>Clears the convention-derived sync targets of the warm model, so live execution reports no sync drift and a probe case judges the probes alone.</summary>
    /// <param name="state">The warm model whose sync targets are cleared.</param>
    internal static void ClearSyncTargets(ServeModel state) =>
        ((List<SyncTarget>)state.Model.Config.Sync).Clear();

    /// <summary>Replaces the convention-derived sync targets of the warm model with the stated targets, so a case judges the stated targets alone.</summary>
    /// <param name="state">The warm model whose sync targets are replaced.</param>
    /// <param name="targets">The sync targets the warm model carries next.</param>
    internal static void ReplaceSyncTargets(ServeModel state, params SyncTarget[] targets)
    {
        var sync = (List<SyncTarget>)state.Model.Config.Sync;
        sync.Clear();
        sync.AddRange(targets);
    }

    /// <summary>The probe report file of the prepared fixture root.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The report file path.</returns>
    internal static string ReportPath(string root) =>
        Path.Combine(root, ".litespec", "verify", "report.json");

    /// <summary>Whether one fixture-relative path is an owned path of the borrow-copy slice.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="ownedFolders">The folders that hold the slice.</param>
    /// <param name="relativePath">The path under the root, written with forward slashes.</param>
    /// <param name="aggregateFolder">The aggregate folder segment, or null for a module-level use case.</param>
    /// <returns>True when the slice owns the path.</returns>
    internal static bool IsOwned(string root, IReadOnlyList<string> ownedFolders, string relativePath, string? aggregateFolder) =>
        ServeTools.IsOwnedPath(
            Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)),
            ownedFolders,
            BorrowId,
            "lending",
            aggregateFolder);

    /// <summary>Appends the verify base address to the fixture project file.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="baseUrl">The base address the probes run against.</param>
    internal static void AppendVerifyBaseUrl(string root, string baseUrl) =>
        File.AppendAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            $"\nverify:\n  baseUrl: {baseUrl}\n");

    /// <summary>Adds one anonymous probe scenario to the borrow-copy use case.</summary>
    /// <param name="root">The prepared fixture root.</param>
    internal static void AddAnonymousProbe(string root) =>
        File.AppendAllText(BorrowFile(root), $"""
            {Environment.NewLine}scenarios:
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
            """);

    /// <summary>Finds a free local port that no server answers.</summary>
    /// <returns>The free port number.</returns>
    internal static int FreePort()
    {
        using var socket = new TcpListener(IPAddress.Loopback, 0);
        socket.Start();
        var port = ((IPEndPoint)socket.LocalEndpoint).Port;
        return port;
    }

    /// <summary>Static-only mode adds no execution block and reports no error, even when owned files drift.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ExecuteFalseAddsNoExecutionBlock()
    {
        using var prepared = ModelFixture.Prepare("small");
        AppendUseCaseMessagesTarget(prepared.Path);
        using var state = OpenState(prepared);

        var (text, isError) = ServeTools.VerifySliceText(state, BorrowId, false);

        Assert.False(isError, text);
        Assert.DoesNotContain("Execution verification:", text, StringComparison.Ordinal);
    }

    /// <summary>Live execution reports sync drift on the owned files of the slice and no drift of another slice.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ExecuteTrueReportsSyncDriftOnOwnedFiles()
    {
        using var prepared = ModelFixture.Prepare("small");
        AppendUseCaseMessagesTarget(prepared.Path);

        // The clean fixture already carries the rendered result file, so it
        // reports no drift as it stands. Deleting it in this copy makes the
        // owned rendered file missing, which is the drift this case judges.
        var renderedResult = Path.Combine(prepared.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy", "Outputs", "BorrowCopyCommandResult.generated.cs");
        File.Delete(renderedResult);
        using var state = OpenState(prepared);

        var (text, isError) = ServeTools.VerifySliceText(state, BorrowId, true);

        Assert.True(isError, text);
        Assert.Contains("Execution verification:", text, StringComparison.Ordinal);
        Assert.Contains("BorrowCopyCommandResult.generated.cs", text, StringComparison.Ordinal);
        Assert.DoesNotContain("RegisterCopy", text, StringComparison.Ordinal);
        Assert.Contains("probes: skipped (verify.baseUrl is not configured)", text, StringComparison.Ordinal);
    }

    /// <summary>Live execution reports passing targeted probes and no drift when nothing on the owned paths drifts.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ExecuteTrueReportsPassingProbes()
    {
        using var prepared = ModelFixture.Prepare("small");
        AddAnonymousProbe(prepared.Path);

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent"}"""));
        AppendVerifyBaseUrl(prepared.Path, server.BaseUrl);
        FullVerifyCommandTests.RunSync(prepared.Path);
        using var state = OpenState(prepared);

        // Sync writes the derived files the child probe run checks, including
        // the telemetry wiring. Replacing the warm targets with one target
        // outside the owned paths then judges drift on that target alone, so
        // fixture hand-written files that suppress a generated companion do
        // not read as drift here. An empty target list would re-derive the
        // convention targets instead.
        ReplaceSyncTargets(state, new SyncTarget("use-case-messages", "svelte", "apps/web/src/lib/litespec", "", ""));

        var (text, isError) = ServeTools.VerifySliceText(state, BorrowId, true);

        Assert.False(isError, text);
        Assert.Contains("- sync drift: none on owned paths.", text, StringComparison.Ordinal);
        Assert.Contains($"- probes: passed (1 for {BorrowId}).", text, StringComparison.Ordinal);
        Assert.Contains("All 1 probes passed.", text, StringComparison.Ordinal);
    }

    /// <summary>Live execution reports an unreachable base address as a failed probe run without hanging.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ExecuteTrueReportsUnreachableBaseUrl()
    {
        using var prepared = ModelFixture.Prepare("small");
        AddAnonymousProbe(prepared.Path);
        AppendVerifyBaseUrl(prepared.Path, $"http://127.0.0.1:{FreePort()}");
        using var state = OpenState(prepared);
        ClearSyncTargets(state);

        var (text, isError) = ServeTools.VerifySliceText(state, BorrowId, true);

        Assert.True(isError);
        Assert.Contains("- probes: failed (exit 1).", text, StringComparison.Ordinal);
        Assert.Contains("[probe-unreachable]", text, StringComparison.Ordinal);
    }

    /// <summary>Live execution stops at the probe timeout, kills the probe run, and reports the timeout instead of the hung host answer.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ExecuteTrueStopsAtProbeTimeout()
    {
        using var prepared = ModelFixture.Prepare("small");
        AddAnonymousProbe(prepared.Path);

        using var server = TestProbeServer.Start((request, body) =>
        {
            Thread.Sleep(TimeSpan.FromMilliseconds(1200));
            return (200, """{"state":"lent"}""");
        });
        AppendVerifyBaseUrl(prepared.Path, server.BaseUrl);
        using var state = OpenState(prepared);
        ClearSyncTargets(state);
        var lines = new List<string>();
        var isError = false;
        var watch = Stopwatch.StartNew();

        ServeTools.AppendVerifySliceExecution(state, BorrowId, true, lines, ref isError, TimeSpan.FromMilliseconds(500));
        watch.Stop();

        Assert.True(isError);
        Assert.Contains(lines, line => line.StartsWith("- probes: timed out after", StringComparison.Ordinal));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(4), $"Execution returned after {watch.Elapsed} without the timeout guard.");
        Assert.False(File.Exists(ReportPath(prepared.Path)), "The killed probe run wrote its report after the timeout.");
    }

    /// <summary>The default probe timeout of one live execution is sixty seconds.</summary>
    /// <proves>litespec/core/agent#select-task-context</proves>
    [Fact]
    public void DefaultProbeTimeoutIsSixtySeconds()
    {
        Assert.Equal(60, ServeTools.ExecutionTimeoutSeconds);
        Assert.Equal(TimeSpan.FromSeconds(60), ServeTools.DefaultProbeTimeout());
        Assert.True(ServeTools.MaxProbeOutputCharacters > 0);
    }

    /// <summary>The verify slice wiring applies the sixty second default: a host slower than a short timeout still passes.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ExecuteTrueUsesDefaultTimeoutThroughVerifySliceText()
    {
        using var prepared = ModelFixture.Prepare("small");
        AddAnonymousProbe(prepared.Path);

        using var server = TestProbeServer.Start((request, body) =>
        {
            Thread.Sleep(TimeSpan.FromMilliseconds(1500));
            return (200, """{"state":"lent"}""");
        });
        AppendVerifyBaseUrl(prepared.Path, server.BaseUrl);
        FullVerifyCommandTests.RunSync(prepared.Path);
        using var state = OpenState(prepared);

        // Sync writes the derived files the child probe run checks, including
        // the telemetry wiring. Replacing the warm targets with one target
        // outside the owned paths then judges drift on that target alone, so
        // fixture hand-written files that suppress a generated companion do
        // not read as drift here. An empty target list would re-derive the
        // convention targets instead.
        ReplaceSyncTargets(state, new SyncTarget("use-case-messages", "svelte", "apps/web/src/lib/litespec", "", ""));
        var watch = Stopwatch.StartNew();

        var (text, isError) = ServeTools.VerifySliceText(state, BorrowId, true);
        watch.Stop();

        Assert.False(isError, text);
        Assert.Contains($"- probes: passed (1 for {BorrowId}).", text, StringComparison.Ordinal);
        Assert.True(
            watch.Elapsed >= TimeSpan.FromMilliseconds(1500),
            $"Execution returned after {watch.Elapsed} without waiting for the slow host, so the wiring applied a timeout shorter than the default.");
    }
}
