// The session tests and the reload tests share one file; xUnit runs each class as its own collection.
#pragma warning disable SA1402

using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Serve;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Serve;

/// <summary>Proves the serve session answers MCP messages from the warm model.</summary>
public sealed class ServeTests : IClassFixture<ServeTests.ServeFixture>
{
    /// <summary>The borrow use case the packet, impact and slice tests read from the small fixture.</summary>
    internal const string BorrowId = "use-case/lending.borrow-copy";

    /// <summary>The shared warm model over the small fixture.</summary>
    readonly ServeModel state;

    /// <summary>Initializes a new instance of the <see cref="ServeTests"/> class with the shared small fixture.</summary>
    /// <param name="fixture">The small fixture, prepared once for the class.</param>
    public ServeTests(ServeFixture fixture) => state = fixture.State;

    /// <summary>The small fixture with its warm model, prepared once and read by every session case.</summary>
    public sealed class ServeFixture : IDisposable
    {
        /// <summary>The prepared small fixture folder.</summary>
        readonly TempFolder prepared = Model.ModelFixture.Prepare("small");

        /// <summary>Initializes a new instance of the <see cref="ServeFixture"/> class and opens the warm model.</summary>
        public ServeFixture() => State = new ServeModel(ConsumerConfig.Load(prepared.Path));

        /// <summary>Gets the warm model over the small fixture.</summary>
        internal ServeModel State { get; }

        /// <summary>Disposes the warm model and deletes the fixture.</summary>
        public void Dispose()
        {
            State.Dispose();
            prepared.Dispose();
        }
    }

    /// <summary>Runs one serve session over the small fixture and returns the response lines.</summary>
    /// <param name="lines">The JSON-RPC request lines, one message per line.</param>
    /// <returns>The response lines in order.</returns>
    IReadOnlyList<string> Serve(params string[] lines)
    {
        using var input = new StringReader(string.Join("\n", lines));
        using var output = new StringWriter();
        var exit = ServeCommand.RunSession(input, output, state);
        Assert.Equal(0, exit);
        return output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>The result object of the single response, parsed as JSON.</summary>
    /// <param name="responses">The response lines.</param>
    /// <returns>The result object.</returns>
    internal static JsonObject ResultOf(IReadOnlyList<string> responses)
    {
        var response = Assert.Single(responses);
        return Assert.IsType<JsonObject>(JsonNode.Parse(response)!["result"]);
    }

    /// <summary>The text of a tools/call result.</summary>
    /// <param name="responses">The response lines.</param>
    /// <returns>The content text.</returns>
    internal static string CallText(IReadOnlyList<string> responses)
    {
        var result = ResultOf(responses);
        var content = Assert.IsType<JsonArray>(result["content"]);
        var first = Assert.IsType<JsonObject>(Assert.Single(content));
        Assert.False(first.ContainsKey("isError"));
        return first["text"]!.GetValue<string>();
    }

    /// <summary>Calls one tool against the small fixture and returns the content text.</summary>
    /// <param name="name">The tool name.</param>
    /// <param name="arguments">The tool arguments object.</param>
    /// <returns>The content text.</returns>
    string CallTool(string name, string arguments) =>
        CallText(Serve(Request(1, "tools/call", $"{{\"name\":\"{name}\",\"arguments\":{arguments}}}")));

    /// <summary>One JSON-RPC request line.</summary>
    /// <param name="id">The request id.</param>
    /// <param name="method">The request method.</param>
    /// <param name="paramsJson">The params object, or null for none.</param>
    /// <returns>The request line.</returns>
    internal static string Request(int id, string method, string? paramsJson = null) =>
        paramsJson is null
            ? $"{{\"jsonrpc\":\"2.0\",\"id\":{id},\"method\":\"{method}\"}}"
            : $"{{\"jsonrpc\":\"2.0\",\"id\":{id},\"method\":\"{method}\",\"params\":{paramsJson}}}";

    /// <summary>Initialize answers the protocol version and the server name.</summary>
    [Fact]
    public void InitializeAnswers()
    {
        var result = ResultOf(Serve(Request(1, "initialize", """{"protocolVersion":"2024-11-05","capabilities":{}}""")));

        Assert.Equal("2024-11-05", result["protocolVersion"]!.GetValue<string>());
        Assert.Equal("litespec-serve", result["serverInfo"]!["name"]!.GetValue<string>());
    }

    /// <summary>Tools/list names the four MCP tools.</summary>
    [Fact]
    public void ToolsListNamesFourTools()
    {
        var result = ResultOf(Serve(Request(1, "tools/list")));
        var tools = Assert.IsType<JsonArray>(result["tools"]);

        Assert.Equal(
            [
                "litespec_task_packet",
                "litespec_check",
                "litespec_impact",
                "litespec_verify_slice",
            ],
            tools.Select(tool => tool!["name"]!.GetValue<string>()));
    }

    /// <summary>Every tool states its input schema with its required argument.</summary>
    [Fact]
    public void ToolsListStatesInputSchemas()
    {
        var result = ResultOf(Serve(Request(1, "tools/list")));
        var tools = Assert.IsType<JsonArray>(result["tools"])
            .Select(tool => Assert.IsType<JsonObject>(tool!))
            .ToDictionary(tool => tool["name"]!.GetValue<string>());

        Assert.Equal(["target"], RequiredOf(tools["litespec_task_packet"]));
        Assert.Equal([], RequiredOf(tools["litespec_check"]));
        Assert.Equal(["record_id"], RequiredOf(tools["litespec_impact"]));
        Assert.Equal(["use_case_id"], RequiredOf(tools["litespec_verify_slice"]));
        var taskProps = Assert.IsType<JsonObject>(tools["litespec_task_packet"]["inputSchema"]!["properties"]);
        Assert.True(taskProps.ContainsKey("depth"));
        Assert.True(taskProps.ContainsKey("facet"));
        Assert.True(taskProps.ContainsKey("plane"));
        Assert.True(taskProps.ContainsKey("format"));

        var checkProps = Assert.IsType<JsonObject>(tools["litespec_check"]["inputSchema"]!["properties"]);
        Assert.True(checkProps.ContainsKey("strict"));

        var impactProps = Assert.IsType<JsonObject>(tools["litespec_impact"]["inputSchema"]!["properties"]);
        Assert.True(impactProps.ContainsKey("diff"));
        Assert.True(impactProps.ContainsKey("format"));

        static IReadOnlyList<string> RequiredOf(JsonObject tool) =>
            Assert.IsType<JsonArray>(tool["inputSchema"]!["required"]!).Select(node => node!.GetValue<string>()).ToList();
    }

    /// <summary>The task packet carries the record, its judgment provisions and its neighbours inside the cap.</summary>
    [Fact]
    public void TaskPacketCarriesRecordProvisionsAndNeighbours()
    {
        var text = CallTool("litespec_task_packet", $"{{\"target\":\"{BorrowId}\"}}");

        Assert.Contains(BorrowId, text, StringComparison.Ordinal);
        Assert.Contains("Judgment provisions", text, StringComparison.Ordinal);
        Assert.Contains("Neighbours", text, StringComparison.Ordinal);
        Assert.True(text.Length <= ServeTools.PacketCap);
    }

    /// <summary>Capping states the cut instead of silently trimming.</summary>
    [Fact]
    public void PacketCapStatesTheCut()
    {
        var capped = ServeTools.Cap(new string('x', ServeTools.PacketCap + 1));

        // The brief caps the packet at PacketCap characters with the cut stated, so the note fits inside the cap.
        Assert.True(capped.Length <= ServeTools.PacketCap);
        Assert.Matches($@"\[cut: showing \d+ of {ServeTools.PacketCap + 1} characters\]$", capped);
        Assert.StartsWith(new string('x', ServeTools.PacketCap - 100), capped, StringComparison.Ordinal);
    }

    /// <summary>The check answers the open findings, the design smells, and the screen gaps from the warm model.</summary>
    [Fact]
    public void CheckAnswersOpenFindings()
    {
        var text = CallTool("litespec_check", "{}");

        Assert.Contains("open findings", text, StringComparison.Ordinal);
        Assert.Contains("Design smells", text, StringComparison.Ordinal);
        Assert.Contains("Screen gaps", text, StringComparison.Ordinal);
    }

    /// <summary>The impact answers the record links in both directions with the wave partitioning.</summary>
    [Fact]
    public void ImpactAnswersBothDirections()
    {
        var text = CallTool("litespec_impact", $"{{\"record_id\":\"{BorrowId}\"}}");

        Assert.Contains($"Impact for {BorrowId}", text, StringComparison.Ordinal);
        Assert.Contains("Outgoing links", text, StringComparison.Ordinal);
        Assert.Contains("Incoming links", text, StringComparison.Ordinal);
        Assert.Contains("Code", text, StringComparison.Ordinal);
        Assert.Contains("Tests", text, StringComparison.Ordinal);
        Assert.Contains("Wave partitioning:", text, StringComparison.Ordinal);
        Assert.Contains("aggregate/lending.loan (wave ", text, StringComparison.Ordinal);
    }

    /// <summary>The verify slice answers the findings, scenarios with proof, code and tests.</summary>
    [Fact]
    public void VerifySliceAnswersFindingsScenariosCodeAndTests()
    {
        var text = CallTool("litespec_verify_slice", $"{{\"use_case_id\":\"{BorrowId}\"}}");

        Assert.Contains($"Verify slice for {BorrowId}", text, StringComparison.Ordinal);
        Assert.Contains("Findings", text, StringComparison.Ordinal);
        Assert.Contains("Scenarios", text, StringComparison.Ordinal);
        Assert.Contains("Code files", text, StringComparison.Ordinal);
        Assert.Contains("Test files", text, StringComparison.Ordinal);
    }

    /// <summary>An unknown tool returns a JSON-RPC error.</summary>
    [Fact]
    public void UnknownToolReturnsJsonRpcError()
    {
        var response = Assert.Single(Serve(Request(1, "tools/call", """{"name":"litespec_missing","arguments":{}}""")));
        var error = Assert.IsType<JsonObject>(JsonNode.Parse(response)!["error"]);

        Assert.Equal(-32601, error["code"]!.GetValue<int>());
        Assert.Contains("Unknown tool", error["message"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>The four retired tool names return a JSON-RPC unknown tool error.</summary>
    [Fact]
    public void RemovedToolsReturnUnknownToolError()
    {
        foreach (var name in new[] { "litespec_plan_waves", "litespec_trace", "litespec_screen_gaps", "litespec_design_review" })
        {
            var requestJson = """{"name":"litespec_missing","arguments":{}}""".Replace("litespec_missing", name, StringComparison.Ordinal);
            var response = Assert.Single(Serve(Request(1, "tools/call", requestJson)));
            var error = Assert.IsType<JsonObject>(JsonNode.Parse(response)!["error"]);

            Assert.Equal(-32601, error["code"]!.GetValue<int>());
            Assert.Contains($"Unknown tool '{name}'", error["message"]!.GetValue<string>(), StringComparison.Ordinal);
        }
    }

    /// <summary>A tools/call with a missing or empty tool name returns JSON-RPC error -32602.</summary>
    [Fact]
    public void MissingToolNameReturnsInvalidParams()
    {
        foreach (var paramsJson in new[] { """{"arguments":{}}""", """{"name":"","arguments":{}}""" })
        {
            var response = Assert.Single(Serve(Request(1, "tools/call", paramsJson)));
            var error = Assert.IsType<JsonObject>(JsonNode.Parse(response)!["error"]);

            Assert.Equal(-32602, error["code"]!.GetValue<int>());
        }
    }

    /// <summary>Bare serve prints its usage error to standard error, not standard output, and exits 2.</summary>
    [Fact]
    public void BareServeWritesUsageErrorToStderr()
    {
        var result = TestCli.Run("serve");

        Assert.Equal(2, result.Status);
        Assert.Contains("litespec serve", result.Stderr, StringComparison.Ordinal);
        Assert.DoesNotContain("Usage:", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Build and dependency artifact folders are ignored paths; ordinary source folders are not.</summary>
    [Fact]
    public void BuildArtifactFoldersAreIgnoredPaths()
    {
        Assert.True(ServeModel.IsIgnoredArtifactPath("/repo/apps/api/bin/Debug/app.dll"));
        Assert.True(ServeModel.IsIgnoredArtifactPath("/repo/apps/api/obj/project.assets.json"));
        Assert.True(ServeModel.IsIgnoredArtifactPath("/repo/apps/web/node_modules/react/index.js"));
        Assert.True(ServeModel.IsIgnoredArtifactPath("/repo/apps/web/.svelte-kit/output/index.html"));
        Assert.True(ServeModel.IsIgnoredArtifactPath("/repo/apps/web/.vite/deps/chunk.js"));
        Assert.True(ServeModel.IsIgnoredArtifactPath("/repo/.git/config"));
        Assert.False(ServeModel.IsIgnoredArtifactPath("/repo/apps/api/src/Modules/Library.Lending/Application/Loans/BorrowCopy/BorrowCopyHandler.cs"));
        Assert.False(ServeModel.IsIgnoredArtifactPath("/repo/binary/notes.txt"));
        Assert.False(ServeModel.IsIgnoredArtifactPath(null));
    }

    /// <summary>Opens a warm model over the prepared fixture.</summary>
    /// <param name="prepared">The prepared fixture folder.</param>
    /// <returns>The warm model; the caller disposes it.</returns>
    internal static ServeModel OpenState(TempFolder prepared) => new(ConsumerConfig.Load(prepared.Path));

    /// <summary>Retitles the borrow use case record in the prepared fixture.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="title">The new record title.</param>
    internal static void RetitleBorrow(string root, string title)
    {
        var file = Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");
        var text = File.ReadAllText(file);
        Assert.Contains("title: Borrow copy", text, StringComparison.Ordinal);
        File.WriteAllText(file, text.Replace("title: Borrow copy", $"title: {title}", StringComparison.Ordinal));
    }

    /// <summary>The borrow use case title the warm model currently reads.</summary>
    /// <param name="state">The warm model.</param>
    /// <returns>The record title.</returns>
    internal static string BorrowTitle(ServeModel state) => state.Model.ById[BorrowId].Title;
}

/// <summary>Proves a rebuild reloads the consumer configuration and watched roots, and a failed reload surfaces in the tool result.</summary>
public sealed class ServeReloadTests
{
    /// <summary>A reload that cannot read the rebuilt model surfaces in the tool result as an error instead of stale answers.</summary>
    [Fact]
    public void ReloadFailureSurfacesInToolCall()
    {
        using var prepared = Model.ModelFixture.Prepare("small");
        using var state = ServeTests.OpenState(prepared);
        File.WriteAllText(Path.Combine(prepared.Path, ".litespec", "project.yaml"), "stacks: [unclosed\n");
        state.MarkDirtyAt(DateTime.UtcNow.AddMinutes(-10));
        state.EnsureFresh();

        Assert.True(state.ReloadError.Length > 0);
        var result = ServeTools.Call(state, ServeTools.CheckName, new JsonObject());
        var toolResult = Assert.IsType<JsonObject>(result);
        Assert.True(toolResult["isError"]!.GetValue<bool>());
        var content = Assert.IsType<JsonArray>(toolResult["content"]);
        var text = Assert.IsType<JsonObject>(Assert.Single(content))["text"]!.GetValue<string>();
        Assert.Contains("Reload failed:", text, StringComparison.Ordinal);
    }

    /// <summary>A rebuild reloads the consumer configuration, so a project edit takes effect without a restart.</summary>
    [Fact]
    public void RebuildReloadsConsumerConfig()
    {
        using var prepared = Model.ModelFixture.Prepare("small");
        using var state = ServeTests.OpenState(prepared);
        Assert.Null(state.Config.Verify.BaseUrl);
        File.AppendAllText(Path.Combine(prepared.Path, ".litespec", "project.yaml"), "\nverify:\n  baseUrl: http://127.0.0.1:9\n");
        state.MarkDirtyAt(DateTime.UtcNow.AddMinutes(-10));

        state.EnsureFresh();

        Assert.Equal("http://127.0.0.1:9", state.Config.Verify.BaseUrl);
    }

    /// <summary>A rebuild refreshes the watched roots, so a test root the reloaded configuration adds is watched.</summary>
    [Fact]
    public void RebuildRefreshesWatchedRoots()
    {
        using var prepared = Model.ModelFixture.Prepare("small");
        using var state = ServeTests.OpenState(prepared);
        var project = Path.Combine(prepared.Path, ".litespec", "project.yaml");
        var text = File.ReadAllText(project);
        Assert.Contains("- apps/api/tests", text, StringComparison.Ordinal);
        File.WriteAllText(project, text.Replace("- apps/api/tests", "- apps/api/tests\n  - apps/api/tests-second", StringComparison.Ordinal));
        var added = Path.Combine(prepared.Path, "apps", "api", "tests-second");
        Directory.CreateDirectory(added);
        state.MarkDirtyAt(DateTime.UtcNow.AddMinutes(-10));

        state.EnsureFresh();

        Assert.Contains(Path.GetFullPath(added), state.WatchedRoots());
    }
}
