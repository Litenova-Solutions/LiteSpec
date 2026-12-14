using System.Diagnostics;
using System.Net;
using System.Text;
using System.Net.Sockets;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Serve;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Cli.Tests.Verify.Probes;

namespace LiteSpec.Cli.Tests.Serve;

/// <summary>Proves the live verify-slice execution of the serve tools: sync drift on owned paths and targeted probes under a timeout.</summary>
/// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
public sealed class VerifySliceRunnerTests
{
    /// <summary>The borrow use case the slice tests read from the small fixture.</summary>
    const string BorrowId = "use-case/lending.borrow-copy";

    /// <summary>Opens a warm model over the prepared fixture.</summary>
    /// <param name="prepared">The prepared fixture folder.</param>
    /// <returns>The warm model; the caller disposes it.</returns>
    static ServeModel OpenState(TempFolder prepared) => new(ConsumerConfig.Load(prepared.Path));

    /// <summary>The borrow-copy record file of the prepared fixture.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The record file path.</returns>
    static string BorrowFile(string root) =>
        Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");

    /// <summary>Appends the use-case-messages sync target to the fixture project file.</summary>
    /// <param name="root">The prepared fixture root.</param>
    static void AppendUseCaseMessagesTarget(string root) =>
        File.AppendAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            "\nsync:\n- kind: use-case-messages\n  stack: dotnet\n  path: apps/api/src/Modules/Library.{Module}\n  namespace: Library.{Module}\n");

    /// <summary>Appends YAML text to the fixture project file.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="text">The YAML text to append.</param>
    static void AppendProjectYaml(string root, string text) =>
        File.AppendAllText(Path.Combine(root, ".litespec", "project.yaml"), text);

    /// <summary>The probe report file of the prepared fixture root.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The report file path.</returns>
    static string ReportPath(string root) =>
        Path.Combine(root, ".litespec", "verify", "report.json");

    /// <summary>Whether one fixture-relative path is an owned path of the borrow-copy slice.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="ownedFolders">The folders that hold the slice.</param>
    /// <param name="relativePath">The path under the root, written with forward slashes.</param>
    /// <param name="aggregateFolder">The aggregate folder segment, or null for a module-level use case.</param>
    /// <returns>True when the slice owns the path.</returns>
    static bool IsOwned(string root, IReadOnlyList<string> ownedFolders, string relativePath, string? aggregateFolder) =>
        ServeTools.IsOwnedPath(
            Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)),
            ownedFolders,
            BorrowId,
            "lending",
            aggregateFolder);

    /// <summary>Appends the verify base address to the fixture project file.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="baseUrl">The base address the probes run against.</param>
    static void AppendVerifyBaseUrl(string root, string baseUrl) =>
        File.AppendAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            $"\nverify:\n  baseUrl: {baseUrl}\n");

    /// <summary>Adds one anonymous probe scenario to the borrow-copy use case.</summary>
    /// <param name="root">The prepared fixture root.</param>
    static void AddAnonymousProbe(string root) =>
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
    static int FreePort()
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

        Assert.False(isError);
        Assert.DoesNotContain("Execution verification:", text, StringComparison.Ordinal);
    }

    /// <summary>Live execution reports sync drift on the owned files of the slice and no drift of another slice.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ExecuteTrueReportsSyncDriftOnOwnedFiles()
    {
        using var prepared = ModelFixture.Prepare("small");
        AppendUseCaseMessagesTarget(prepared.Path);
        using var state = OpenState(prepared);

        var (text, isError) = ServeTools.VerifySliceText(state, BorrowId, true);

        Assert.True(isError);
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
        using var state = OpenState(prepared);

        var (text, isError) = ServeTools.VerifySliceText(state, BorrowId, true);

        Assert.False(isError);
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
            Thread.Sleep(TimeSpan.FromSeconds(5));
            return (200, """{"state":"lent"}""");
        });
        AppendVerifyBaseUrl(prepared.Path, server.BaseUrl);
        using var state = OpenState(prepared);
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
            Thread.Sleep(TimeSpan.FromSeconds(3));
            return (200, """{"state":"lent"}""");
        });
        AppendVerifyBaseUrl(prepared.Path, server.BaseUrl);
        using var state = OpenState(prepared);
        var watch = Stopwatch.StartNew();

        var (text, isError) = ServeTools.VerifySliceText(state, BorrowId, true);
        watch.Stop();

        Assert.False(isError);
        Assert.Contains($"- probes: passed (1 for {BorrowId}).", text, StringComparison.Ordinal);
        Assert.True(
            watch.Elapsed >= TimeSpan.FromSeconds(3),
            $"Execution returned after {watch.Elapsed} without waiting for the slow host, so the wiring applied a timeout shorter than the default.");
    }

    /// <summary>A probe timeout kills the values command of the probe run instead of letting it finish and write its marker file.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ExecuteTrueTimeoutStopsTheValuesFromCommand()
    {
        using var prepared = ModelFixture.Prepare("small");
        AddAnonymousProbe(prepared.Path);

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent"}"""));
        var script = "node -e \"setTimeout(()=>{require('fs').writeFileSync('values-from-marker.txt','done')},8000)\"";
        var quoted = script.Replace("'", "''", StringComparison.Ordinal);
        AppendProjectYaml(prepared.Path, $"\nverify:\n  baseUrl: {server.BaseUrl}\n  valuesFrom: '{quoted}'\n");
        using var state = OpenState(prepared);
        var lines = new List<string>();
        var isError = false;

        ServeTools.AppendVerifySliceExecution(state, BorrowId, true, lines, ref isError, TimeSpan.FromSeconds(2));
        Thread.Sleep(TimeSpan.FromMilliseconds(2500));

        Assert.True(isError);
        Assert.Contains(lines, line => line.StartsWith("- probes: timed out after 2 seconds.", StringComparison.Ordinal));
        Assert.False(
            File.Exists(Path.Combine(prepared.Path, "values-from-marker.txt")),
            "The values command wrote its marker file after the timeout.");
    }

    /// <summary>A probe collection error fails the execution instead of reading as skipped probes.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ExecuteTrueReportsProbeCollectionErrorAsFailed()
    {
        using var prepared = ModelFixture.Prepare("small");
        AppendVerifyBaseUrl(prepared.Path, "http://127.0.0.1:1");
        using var state = OpenState(prepared);
        var otherId = state.Model.Records.First(candidate => !candidate.Id.StartsWith("use-case/", StringComparison.Ordinal)).Id;
        var lines = new List<string>();
        var isError = false;

        ServeTools.AppendVerifySliceExecution(state, otherId, true, lines, ref isError, TimeSpan.FromSeconds(5));

        Assert.True(isError);
        Assert.Contains(lines, line => line.StartsWith("- probes: failed (Unknown use case", StringComparison.Ordinal));
    }

    /// <summary>An invalid sync target of another stack neither reports as drift nor fails the slice.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ExecuteTrueIgnoresInvalidSyncTargetOutsideOwnedPaths()
    {
        using var prepared = ModelFixture.Prepare("small");
        AppendProjectYaml(
            prepared.Path,
            "\nsync:\n- kind: use-case-messages\n  stack: svelte\n  path: apps/web/src/lib/litespec\n");
        using var state = OpenState(prepared);

        var (text, isError) = ServeTools.VerifySliceText(state, BorrowId, true);

        Assert.False(isError);
        Assert.Contains("- sync drift: none on owned paths.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("does not support stack", text, StringComparison.Ordinal);
    }

    /// <summary>An invalid sync target whose folder holds the slice reports as drift and fails the slice.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ExecuteTrueReportsInvalidSyncTargetOnOwnedPaths()
    {
        using var prepared = ModelFixture.Prepare("small");
        AppendProjectYaml(
            prepared.Path,
            "\nsync:\n- kind: use-case-messages\n  stack: dotnet\n  path: apps/api/src/Modules/Library.{Module}\n");
        using var state = OpenState(prepared);

        var (text, isError) = ServeTools.VerifySliceText(state, BorrowId, true);

        Assert.True(isError);
        Assert.Contains("- sync drift: Sync target 'use-case-messages' for stack 'dotnet' names no namespace.", text, StringComparison.Ordinal);
    }

    /// <summary>Owned paths need the module and aggregate of the slice: a same-named folder of another module or aggregate is not owned.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OwnedPathUsesModuleAndAggregateContext()
    {
        using var prepared = ModelFixture.Prepare("small");
        var ownedFolders = new List<string>
        {
            Path.GetDirectoryName(BorrowFile(prepared.Path))!,
            Path.Combine(prepared.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy"),
        };

        Assert.True(IsOwned(prepared.Path, ownedFolders, ".litespec/behavior/modules/lending/aggregates/loans/use-cases/borrow-copy/borrow-copy.yaml", "Loans"));
        Assert.True(IsOwned(prepared.Path, ownedFolders, "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs", "Loans"));
        Assert.True(IsOwned(prepared.Path, ownedFolders, "apps/api/src/Modules/Library.Lending/Application/Loans/BorrowCopy/Outputs/BorrowCopyCommandResult.generated.cs", "Loans"));
        Assert.True(IsOwned(prepared.Path, ownedFolders, "apps/web/src/Library.Lending/Application/BorrowCopy/Hooks.ts", null));
        Assert.True(IsOwned(prepared.Path, ownedFolders, "apps/api/src/Modules/Library.Lending/Module/BorrowCopy/BorrowCopyHandler.cs", null));
        Assert.False(IsOwned(prepared.Path, ownedFolders, "apps/api/src/Modules/Library.Other/Module/BorrowCopy/BorrowCopyHandler.cs", null));
        Assert.False(IsOwned(prepared.Path, ownedFolders, "apps/api/src/Modules/Library.Other/Application/Loans/BorrowCopy/Outputs/BorrowCopyCommandResult.generated.cs", "Loans"));
        Assert.False(IsOwned(prepared.Path, ownedFolders, "apps/api/src/Modules/Library.Lending/Application/Copies/BorrowCopy/Outputs/BorrowCopyCommandResult.generated.cs", "Loans"));
        Assert.False(IsOwned(prepared.Path, ownedFolders, "docs/BorrowCopy/notes.txt", "Loans"));
        Assert.False(IsOwned(prepared.Path, ownedFolders, "apps/web/src/Library.Lending/Application/BorrowCopy/Hooks.ts", "Loans"));
    }

    /// <summary>Bounded capture keeps at most the stated characters and reports the cut, at and past the cap.</summary>
    /// <returns>The completed test.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public async Task BoundedCaptureStopsAtTheCharacterCap()
    {
        var exact = await ServeTools.ReadBoundedAsync(new MemoryStream(Encoding.UTF8.GetBytes("12345")), 5);
        var over = await ServeTools.ReadBoundedAsync(new MemoryStream(Encoding.UTF8.GetBytes("1234567890")), 5);
        var empty = await ServeTools.ReadBoundedAsync(new MemoryStream(), 5);

        Assert.Equal("12345", exact.Text);
        Assert.False(exact.Truncated);
        Assert.Equal("12345", over.Text);
        Assert.True(over.Truncated);
        Assert.Equal("", empty.Text);
        Assert.False(empty.Truncated);
    }

    /// <summary>The probe process command resolves to a program and prefix arguments that exist.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ProbeProcessCommandResolvesAnExistingProgram()
    {
        var (fileName, prefix) = ServeTools.ProbeProcessCommand();

        Assert.False(string.IsNullOrWhiteSpace(fileName));
        Assert.All(prefix, argument => Assert.True(File.Exists(argument), $"Prefix argument '{argument}' does not exist."));
    }
}
