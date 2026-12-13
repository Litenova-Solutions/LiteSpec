using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Serve;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Serve;

/// <summary>Proves parallel tool calls run concurrently against one warm serve session, through the IPC socket and through the local fallback.</summary>
public sealed class ServeIpcConcurrencyTests
{
    /// <summary>The borrow use case the impact and packet calls read from the small fixture.</summary>
    const string BorrowId = "use-case/lending.borrow-copy";

    /// <summary>Sixteen parallel tool-call requests succeed against one warm server, mixing check, impact and packet calls.</summary>
    /// <proves>litespec/core/agent#select-task-context</proves>
    [Fact]
    public void SixteenParallelToolCallsSucceedAgainstOneWarmServer()
    {
        using var temp = ModelFixture.Prepare("small");
        var config = ConsumerConfig.Load(temp.Path);
        using var state = new ServeModel(config);
        using var server = ServeIpcServer.Start(state);

        // Stop the watchers, let any queued watcher event land, and settle the model
        // once more, then edit a record on disk: the warm snapshot still holds the
        // old title and answers from it, while a one-shot local fallback would build a
        // fresh model and answer with the edited title. The impact call below therefore
        // proves the warm server answered, not the fallback.
        state.Dispose();
        Thread.Sleep(600);
        state.EnsureFresh();
        var file = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");
        var text = File.ReadAllText(file);
        Assert.Contains("title: Borrow copy", text, StringComparison.Ordinal);
        File.WriteAllText(file, text.Replace("title: Borrow copy", "title: Borrow copy edited after the warm snapshot", StringComparison.Ordinal));

        var results = new ConcurrentBag<(string Tool, bool Answered, bool IsError, string Text)>();
        var watch = System.Diagnostics.Stopwatch.StartNew();

        Parallel.For(0, 16, index =>
        {
            var kind = index % 3;
            var (tool, args) = kind switch
            {
                0 => ("litespec_check", new JsonObject()),
                1 => ("litespec_impact", new JsonObject { ["record_id"] = BorrowId }),
                _ => ("litespec_task_packet", new JsonObject { ["target"] = BorrowId }),
            };
            var answered = ServeIpcServer.TryCallTool(temp.Path, tool, args, out var answer, out var isError);
            results.Add((tool, answered, isError, answer));
        });

        watch.Stop();

        Assert.Equal(16, results.Count);
        Assert.True(watch.ElapsedMilliseconds < 30000, $"16 parallel warm calls finished in {watch.ElapsedMilliseconds} ms without timeouts or serialization.");
        Assert.All(results, result =>
        {
            Assert.True(result.Answered, $"the warm server answered {result.Tool}, text: {result.Text}");
            Assert.False(result.IsError, $"the tool call succeeded, text: {result.Text}");
            Assert.True(
                result.Tool switch
                {
                    "litespec_check" => result.Text.Contains("open findings", StringComparison.Ordinal),
                    "litespec_impact" => result.Text.Contains($"Impact for {BorrowId}", StringComparison.Ordinal)
                        && result.Text.Contains("(use-case): Borrow copy", StringComparison.Ordinal)
                        && !result.Text.Contains("edited after the warm snapshot", StringComparison.Ordinal),
                    _ => result.Text.Contains($"Task packet for {BorrowId}", StringComparison.Ordinal),
                },
                $"the tool text names its warm answer, text: {result.Text}");
        });
    }

    /// <summary>With no server listening, a tool call falls back to a one-shot local model, and an unknown tool reports its error there.</summary>
    /// <proves>litespec/core/agent#select-task-context</proves>
    [Fact]
    public void ToolCallFallsBackToLocalModelWhenNoServerListens()
    {
        using var temp = ModelFixture.Prepare("small");

        var answered = ServeIpcServer.TryCallTool(temp.Path, "litespec_check", new JsonObject(), out var text, out var isError);

        Assert.True(answered, "the local fallback produced a result");
        Assert.False(isError);
        Assert.Contains("open findings", text, StringComparison.Ordinal);

        var unknownAnswered = ServeIpcServer.TryCallTool(temp.Path, "litespec_missing", new JsonObject(), out var unknownText, out var unknownIsError);

        Assert.True(unknownAnswered, "the local fallback produced the unknown-tool result");
        Assert.True(unknownIsError);
        Assert.Contains("Unknown tool 'litespec_missing'", unknownText, StringComparison.Ordinal);
    }

    /// <summary>A warm tool call that reports an error answers ok at the IPC layer with the error flag set.</summary>
    /// <proves>litespec/core/agent#select-task-context</proves>
    [Fact]
    public void WarmToolCallReportsToolErrors()
    {
        using var temp = ModelFixture.Prepare("small");
        var config = ConsumerConfig.Load(temp.Path);
        using var state = new ServeModel(config);
        using var server = ServeIpcServer.Start(state);

        var impactAnswered = ServeIpcServer.TryCallTool(
            temp.Path,
            "litespec_impact",
            new JsonObject { ["record_id"] = "use-case/lending.missing-copy" },
            out var impactText,
            out var impactIsError);
        Assert.True(impactAnswered, "the warm server answered the impact call");
        Assert.True(impactIsError);
        Assert.Contains("No record with id 'use-case/lending.missing-copy'", impactText, StringComparison.Ordinal);

        var packetAnswered = ServeIpcServer.TryCallTool(
            temp.Path,
            "litespec_task_packet",
            new JsonObject(),
            out var packetText,
            out var packetIsError);
        Assert.True(packetAnswered, "the warm server answered the packet call");
        Assert.True(packetIsError);
        Assert.Contains("No target", packetText, StringComparison.Ordinal);

        var unknownAnswered = ServeIpcServer.TryCallTool(temp.Path, "litespec_missing", new JsonObject(), out var unknownText, out var unknownIsError);
        Assert.True(unknownAnswered, "the local fallback produced the unknown-tool result after the warm refusal");
        Assert.True(unknownIsError);
        Assert.Contains("Unknown tool 'litespec_missing'", unknownText, StringComparison.Ordinal);
    }

    /// <summary>The serve call command falls back with a verbose note on standard error only, and prints the tool text on standard output.</summary>
    /// <proves>litespec/core/agent#select-task-context</proves>
    [Fact]
    public void ServeCallCommandFallsBackAndPrintsVerboseNoteOnlyWhenVerbose()
    {
        using var temp = ModelFixture.Prepare("small");

        var (verboseExit, verboseStdout, verboseStderr) = RunCall(temp.Path, ["serve", "call", "litespec_check", "--root", temp.Path, "--verbose"]);
        Assert.Equal(0, verboseExit);
        Assert.Contains("open findings", verboseStdout, StringComparison.Ordinal);
        Assert.Contains("one-shot local model", verboseStderr, StringComparison.Ordinal);

        var (quietExit, quietStdout, quietStderr) = RunCall(temp.Path, ["serve", "call", "litespec_check", "--root", temp.Path]);
        Assert.Equal(0, quietExit);
        Assert.Contains("open findings", quietStdout, StringComparison.Ordinal);
        Assert.Equal("", quietStderr);
    }

    /// <summary>The serve call command refuses a missing tool name and an unreadable consumer with exit code 2.</summary>
    /// <proves>litespec/core/agent#select-task-context</proves>
    [Fact]
    public void ServeCallCommandRefusesUsageAndUnreadableConsumer()
    {
        using var temp = ModelFixture.Prepare("small");

        var (missingExit, _, missingStderr) = RunCall(temp.Path, ["serve", "call", "--root", temp.Path]);
        Assert.Equal(2, missingExit);
        Assert.Contains("Missing tool name", missingStderr, StringComparison.Ordinal);

        // Outside the prepared consumer: a missing folder inside it resolves upward to
        // the prepared root, so the unreadable root sits beside it under the temp folder.
        var missing = Path.Combine(Path.GetTempPath(), "litespec-missing-consumer-" + Path.GetFileName(temp.Path));
        var (unreadableExit, _, unreadableStderr) = RunCall(temp.Path, ["serve", "call", "litespec_check", "--root", missing]);
        Assert.Equal(2, unreadableExit);
        Assert.Contains("does not exist", unreadableStderr, StringComparison.Ordinal);
    }

    /// <summary>The serve call command reads its tool arguments from a JSON object given with --args, and refuses invalid JSON and non-object values with exit code 2.</summary>
    /// <proves>litespec/core/agent#select-task-context</proves>
    [Fact]
    public void ServeCallCommandReadsArgsObjectAndRefusesInvalidArgs()
    {
        using var temp = ModelFixture.Prepare("small");

        var (validExit, validStdout, _) = RunCall(
            temp.Path,
            ["serve", "call", "litespec_impact", "--root", temp.Path, "--args", "{\"record_id\":\"use-case/lending.borrow-copy\"}"]);
        Assert.Equal(0, validExit);
        Assert.Contains($"Impact for {BorrowId}", validStdout, StringComparison.Ordinal);

        var (nullExit, nullStdout, _) = RunCall(temp.Path, ["serve", "call", "litespec_check", "--root", temp.Path, "--args", "null"]);
        Assert.Equal(0, nullExit);
        Assert.Contains("open findings", nullStdout, StringComparison.Ordinal);

        var (invalidExit, _, invalidStderr) = RunCall(temp.Path, ["serve", "call", "litespec_check", "--root", temp.Path, "--args", "{not-json"]);
        Assert.Equal(2, invalidExit);
        Assert.Contains("--args is not JSON", invalidStderr, StringComparison.Ordinal);

        var (arrayExit, _, arrayStderr) = RunCall(temp.Path, ["serve", "call", "litespec_check", "--root", temp.Path, "--args", "[1, 2]"]);
        Assert.Equal(2, arrayExit);
        Assert.Contains("--args must be a JSON object", arrayStderr, StringComparison.Ordinal);

        var (textExit, _, textStderr) = RunCall(temp.Path, ["serve", "call", "litespec_check", "--root", temp.Path, "--args", "\"text\""]);
        Assert.Equal(2, textExit);
        Assert.Contains("--args must be a JSON object", textStderr, StringComparison.Ordinal);
    }

    /// <summary>Sixteen concurrent fresh checks after one edit publish one snapshot that every caller then reads.</summary>
    /// <proves>litespec/core/agent#select-task-context</proves>
    [Fact]
    public void ConcurrentEnsureFreshPublishesOneSnapshot()
    {
        using var temp = ModelFixture.Prepare("small");
        var config = ConsumerConfig.Load(temp.Path);
        using var state = new ServeModel(config);
        var file = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");
        var text = File.ReadAllText(file);
        Assert.Contains("title: Borrow copy", text, StringComparison.Ordinal);
        File.WriteAllText(file, text.Replace("title: Borrow copy", "title: Borrow copy concurrently", StringComparison.Ordinal));
        state.MarkDirtyAt(DateTime.UtcNow.AddMinutes(-10));
        var titles = new ConcurrentBag<string>();
        var snapshots = new ConcurrentBag<ServeModel.Snapshot>();

        Parallel.For(0, 16, _ =>
        {
            state.EnsureFresh();
            titles.Add(state.Model.ById[BorrowId].Title);
            snapshots.Add(state.CurrentSnapshot);
        });

        Assert.All(titles, title => Assert.Equal("Borrow copy concurrently", title));
        Assert.All(snapshots, snapshot => Assert.Same(state.CurrentSnapshot, snapshot));
        Assert.False(state.IsDirty);
    }

    /// <summary>Runs one serve call through the CLI dispatch with captured writers, so exit code and both streams read together.</summary>
    /// <param name="root">The consumer root used as the working directory.</param>
    /// <param name="args">The command arguments.</param>
    /// <returns>The exit code and the two output streams of the run.</returns>
    static (int Exit, string Stdout, string Stderr) RunCall(string root, string[] args)
    {
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();
        var variables = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["LITESPEC_HOME"] = RepositoryRoot.Root,
            ["CI"] = "",
        };
        var exit = CliHost.Run(new CliRun(TextWriter.Synchronized(stdout), TextWriter.Synchronized(stderr), root, variables), args);
        stdout.Flush();
        stderr.Flush();
        return (exit, stdout.ToString(), stderr.ToString());
    }
}
