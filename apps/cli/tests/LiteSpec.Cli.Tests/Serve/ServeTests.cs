using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Serve;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Serve;

/// <summary>Proves the serve session answers MCP messages from the warm model.</summary>
public sealed class ServeTests
{
    /// <summary>The borrow use case the packet, impact and slice tests read from the small fixture.</summary>
    const string BorrowId = "use-case/lending.borrow-copy";

    /// <summary>Runs one serve session over the small fixture and returns the response lines.</summary>
    /// <param name="lines">The JSON-RPC request lines, one message per line.</param>
    /// <returns>The response lines in order.</returns>
    static IReadOnlyList<string> Serve(params string[] lines)
    {
        using var prepared = Model.ModelFixture.Prepare("small");
        var config = ConsumerConfig.Load(prepared.Path);
        using var input = new StringReader(string.Join("\n", lines));
        using var output = new StringWriter();
        var exit = ServeCommand.RunSession(input, output, config);
        Assert.Equal(0, exit);
        return output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>The result object of the single response, parsed as JSON.</summary>
    /// <param name="responses">The response lines.</param>
    /// <returns>The result object.</returns>
    static JsonObject ResultOf(IReadOnlyList<string> responses)
    {
        var response = Assert.Single(responses);
        return Assert.IsType<JsonObject>(JsonNode.Parse(response)!["result"]);
    }

    /// <summary>The text of a tools/call result.</summary>
    /// <param name="responses">The response lines.</param>
    /// <returns>The content text.</returns>
    static string CallText(IReadOnlyList<string> responses)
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
    static string CallTool(string name, string arguments) =>
        CallText(Serve(Request(1, "tools/call", $"{{\"name\":\"{name}\",\"arguments\":{arguments}}}")));

    /// <summary>One JSON-RPC request line.</summary>
    /// <param name="id">The request id.</param>
    /// <param name="method">The request method.</param>
    /// <param name="paramsJson">The params object, or null for none.</param>
    /// <returns>The request line.</returns>
    static string Request(int id, string method, string? paramsJson = null) =>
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

    /// <summary>Tools/list names the five tools.</summary>
    [Fact]
    public void ToolsListNamesFiveTools()
    {
        var result = ResultOf(Serve(Request(1, "tools/list")));
        var tools = Assert.IsType<JsonArray>(result["tools"]);

        Assert.Equal(
            ["litespec_task_packet", "litespec_check", "litespec_impact", "litespec_verify_slice", "litespec_plan_waves"],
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
        Assert.Equal([], RequiredOf(tools["litespec_plan_waves"]));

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

    /// <summary>The check answers the open findings from the warm model.</summary>
    [Fact]
    public void CheckAnswersOpenFindings()
    {
        var text = CallTool("litespec_check", "{}");

        Assert.Contains("open findings", text, StringComparison.Ordinal);
    }

    /// <summary>The impact answers the record links in both directions.</summary>
    [Fact]
    public void ImpactAnswersBothDirections()
    {
        var text = CallTool("litespec_impact", $"{{\"record_id\":\"{BorrowId}\"}}");

        Assert.Contains($"Impact for {BorrowId}", text, StringComparison.Ordinal);
        Assert.Contains("Outgoing links", text, StringComparison.Ordinal);
        Assert.Contains("Incoming links", text, StringComparison.Ordinal);
        Assert.Contains("Code", text, StringComparison.Ordinal);
        Assert.Contains("Tests", text, StringComparison.Ordinal);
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

    /// <summary>A reload that cannot read the rebuilt model surfaces in the tool result as an error instead of stale answers.</summary>
    [Fact]
    public void ReloadFailureSurfacesInToolCall()
    {
        using var prepared = Model.ModelFixture.Prepare("small");
        using var state = OpenState(prepared);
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
        using var state = OpenState(prepared);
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
        using var state = OpenState(prepared);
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

    /// <summary>A notification answers nothing.</summary>
    [Fact]
    public void InitializedNotificationAnswersNothing()
    {
        var responses = Serve(
            Request(1, "initialize", """{"protocolVersion":"2024-11-05","capabilities":{}}"""),
            """{"jsonrpc":"2.0","method":"notifications/initialized"}""",
            Request(2, "ping"));

        Assert.Equal(2, responses.Count);
    }

    /// <summary>Opens a warm model over the prepared fixture.</summary>
    /// <param name="prepared">The prepared fixture folder.</param>
    /// <returns>The warm model; the caller disposes it.</returns>
    static ServeModel OpenState(TempFolder prepared) => new(ConsumerConfig.Load(prepared.Path));

    /// <summary>Retitles the borrow use case record in the prepared fixture.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="title">The new record title.</param>
    static void RetitleBorrow(string root, string title)
    {
        var file = Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");
        var text = File.ReadAllText(file);
        Assert.Contains("title: Borrow copy", text, StringComparison.Ordinal);
        File.WriteAllText(file, text.Replace("title: Borrow copy", $"title: {title}", StringComparison.Ordinal));
    }

    /// <summary>The borrow use case title the warm model currently reads.</summary>
    /// <param name="state">The warm model.</param>
    /// <returns>The record title.</returns>
    static string BorrowTitle(ServeModel state) => state.Model.ById[BorrowId].Title;

    /// <summary>Every configured frontend root is a watched root, so a frontend edit marks the model dirty.</summary>
    [Fact]
    public void WatchedRootsIncludeEveryFrontendRoot()
    {
        using var prepared = Model.ModelFixture.Prepare("large");
        using var state = OpenState(prepared);
        var frontend = Assert.Single(state.Config.Frontends);
        var roots = state.WatchedRoots();

        Assert.Contains(Path.GetFullPath(frontend.RoutesRoot), roots);
        Assert.Contains(Path.GetFullPath(frontend.ModulesRoot), roots);
        Assert.Contains(Path.GetFullPath(frontend.FrameRoot), roots);
    }

    /// <summary>The parent of a frontend client generated folder is a watched root beside the folder itself.</summary>
    [Fact]
    public void WatchedRootsIncludeClientGeneratedFolderAndParent()
    {
        using var prepared = Model.ModelFixture.Prepare("large");
        var project = Path.Combine(prepared.Path, ".litespec", "project.yaml");
        var text = File.ReadAllText(project);
        Assert.Contains("platform: svelte", text, StringComparison.Ordinal);
        File.WriteAllText(project, text.Replace(
            "platform: svelte",
            "platform: svelte\n  client:\n    contract: apps/catalog/api/openapi.yaml\n    generated: apps/catalog/src/lib/client",
            StringComparison.Ordinal));
        Directory.CreateDirectory(Path.Combine(prepared.Path, "apps", "catalog", "src", "lib", "client"));

        using var state = OpenState(prepared);
        var frontend = Assert.Single(state.Config.Frontends);
        Assert.NotNull(frontend.Client);
        var roots = state.WatchedRoots();

        Assert.Contains(Path.GetFullPath(frontend.Client!.Generated), roots);
        Assert.Contains(Path.GetDirectoryName(Path.GetFullPath(frontend.Client.Generated))!, roots);
    }

    /// <summary>A project with no frontends watches no frontend root.</summary>
    [Fact]
    public void WatchedRootsIncludeNoFrontendRootWithoutFrontends()
    {
        using var prepared = Model.ModelFixture.Prepare("small");
        using var state = OpenState(prepared);
        var routes = Path.Combine("src", "routes");

        Assert.DoesNotContain(state.WatchedRoots(), root => root.Contains(routes, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>A file written under a frontend routes root rebuilds the warm model.</summary>
    [Fact]
    public void FrontendRouteEditRebuildsWarmModel()
    {
        using var prepared = Model.ModelFixture.Prepare("large");
        using var state = OpenState(prepared);
        var frontend = Assert.Single(state.Config.Frontends);
        var before = state.Model;
        File.WriteAllText(Path.Combine(frontend.RoutesRoot, "watch-probe.svelte"), "<p>probe</p>\n");

        var deadline = DateTime.UtcNow.AddSeconds(30);

        while (ReferenceEquals(before, state.Model) && DateTime.UtcNow < deadline)
        {
            state.EnsureFresh();

            if (ReferenceEquals(before, state.Model))
            {
                Thread.Sleep(50);
            }
        }

        Assert.NotSame(before, state.Model);
    }

    /// <summary>A call inside the settle window waits and rebuilds, so it never reads the pre-edit model.</summary>
    [Fact]
    public void ImmediatePostEditCallRebuildsAfterSettleWait()
    {
        using var prepared = Model.ModelFixture.Prepare("small");
        using var state = OpenState(prepared);
        Assert.Equal("Borrow copy", BorrowTitle(state));

        RetitleBorrow(prepared.Path, "Borrow copy promptly");
        state.MarkDirty();
        var watch = Stopwatch.StartNew();
        state.EnsureFresh();
        watch.Stop();

        Assert.Equal("Borrow copy promptly", BorrowTitle(state));
        Assert.True(watch.ElapsedMilliseconds >= 150, $"EnsureFresh returned after {watch.ElapsedMilliseconds} ms without waiting out the settle window.");
    }

    /// <summary>A change already past the settle window rebuilds on the next call.</summary>
    [Fact]
    public void SettledChangeRebuildsOnNextCall()
    {
        using var prepared = Model.ModelFixture.Prepare("small");
        using var state = OpenState(prepared);

        RetitleBorrow(prepared.Path, "Borrow copy after settle");
        state.MarkDirtyAt(DateTime.UtcNow.AddMinutes(-10));
        state.EnsureFresh();

        Assert.Equal("Borrow copy after settle", BorrowTitle(state));
        Assert.False(state.IsDirty);
    }

    /// <summary>A change timestamp in the future waits at most one settle window, never the full remaining time.</summary>
    [Fact]
    public void FutureChangeTimestampWaitIsCappedAtSettle()
    {
        using var prepared = Model.ModelFixture.Prepare("small");
        using var state = OpenState(prepared);

        RetitleBorrow(prepared.Path, "Borrow copy soon");
        state.MarkDirtyAt(DateTime.UtcNow.AddMinutes(5));
        var watch = Stopwatch.StartNew();
        state.EnsureFresh();
        watch.Stop();

        Assert.Equal("Borrow copy soon", BorrowTitle(state));
        Assert.True(watch.ElapsedMilliseconds < 15000, $"EnsureFresh waited {watch.ElapsedMilliseconds} ms for a future change timestamp.");
    }

    /// <summary>Task packets reuse the loaded judgment bundle until a rebuild drops it.</summary>
    [Fact]
    public void JudgmentBundleIsCachedUntilRebuild()
    {
        using var prepared = Model.ModelFixture.Prepare("small");
        using var state = OpenState(prepared);

        var (first, firstError) = ServeTools.TaskPacketText(state, BorrowId);
        Assert.False(firstError);
        Assert.Contains("Judgment provisions", first, StringComparison.Ordinal);
        var catalog = state.JudgmentCatalog;
        var manifest = state.JudgmentManifest;
        var conventions = state.JudgmentConventions;
        var waivers = state.JudgmentWaivers;
        Assert.NotNull(catalog);
        Assert.NotNull(manifest);

        var (second, secondError) = ServeTools.TaskPacketText(state, BorrowId);
        Assert.False(secondError);
        Assert.Same(catalog, state.JudgmentCatalog);
        Assert.Same(manifest, state.JudgmentManifest);
        Assert.Same(conventions, state.JudgmentConventions);
        Assert.Same(waivers, state.JudgmentWaivers);

        state.MarkDirtyAt(DateTime.UtcNow.AddMinutes(-10));
        state.EnsureFresh();
        Assert.Null(state.JudgmentCatalog);
        Assert.Null(state.JudgmentManifest);

        var (third, thirdError) = ServeTools.TaskPacketText(state, BorrowId);
        Assert.False(thirdError);
        Assert.NotNull(state.JudgmentCatalog);
        Assert.NotSame(catalog, state.JudgmentCatalog);
    }

    /// <summary>Capping leaves lines that fit unchanged, with no cut footer.</summary>
    [Fact]
    public void CapItemsLeavesFittingLinesUnchanged()
    {
        var lines = new List<string> { "one", "two" };
        var capped = ServeTools.CapItems(lines, 40000);

        var expected = new StringBuilder();

        foreach (var line in lines)
        {
            expected.AppendLine(line);
        }

        Assert.Equal(expected.ToString(), capped);
        Assert.DoesNotContain("[cut:", capped, StringComparison.Ordinal);
    }

    /// <summary>Lines that fill the cap exactly stay unchanged: the boundary is inclusive.</summary>
    [Fact]
    public void CapItemsLeavesExactCapUnchanged()
    {
        var lines = Enumerable.Range(0, 10).Select(index => $"line-{index:0000}").ToList();
        var full = new StringBuilder();

        foreach (var line in lines)
        {
            full.AppendLine(line);
        }

        var capped = ServeTools.CapItems(lines, full.Length);

        Assert.Equal(full.ToString(), capped);
    }

    /// <summary>One character over the cap cuts items and states the hidden count in the footer.</summary>
    [Fact]
    public void CapItemsOneOverCapStatesHiddenCount()
    {
        var lines = Enumerable.Range(0, 10).Select(index => $"line-{index:0000}").ToList();
        lines[^1] += "x";
        var full = new StringBuilder();

        foreach (var line in lines)
        {
            full.AppendLine(line);
        }

        var cap = full.Length - 1;
        var capped = ServeTools.CapItems(lines, cap);

        Assert.True(capped.Length <= cap);
        Assert.DoesNotContain("line-0009x", capped, StringComparison.Ordinal);
        var footer = Regex.Match(capped, @"\[cut: (\d+) of 10 items not shown\]$");
        Assert.True(footer.Success, capped);
        var hidden = int.Parse(footer.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        var kept = lines.Count(line => capped.Contains(line, StringComparison.Ordinal));
        Assert.Equal(lines.Count, kept + hidden);
    }

    /// <summary>A large output keeps the longest fitting head and names every hidden item in the footer.</summary>
    [Fact]
    public void CapItemsFooterNamesRemainingItemCount()
    {
        var lines = Enumerable.Range(0, 30).Select(index => $"line-{index:00}").ToList();
        var capped = ServeTools.CapItems(lines, 100);

        Assert.True(capped.Length <= 100);
        var footer = Regex.Match(capped, @"\[cut: (\d+) of 30 items not shown\]$");
        Assert.True(footer.Success, capped);
        var hidden = int.Parse(footer.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        var kept = lines.Count(line => capped.Contains(line, StringComparison.Ordinal));
        Assert.Equal(lines.Count, kept + hidden);
        Assert.True(hidden > 0);
    }

    /// <summary>The output cap is 40,000 characters and every capped tool stays inside it.</summary>
    [Fact]
    public void OutputCapBoundsCheckImpactAndVerifySlice()
    {
        Assert.Equal(40000, ServeTools.OutputCap);

        using var prepared = Model.ModelFixture.Prepare("small");
        using var state = OpenState(prepared);

        var (check, _) = ServeTools.CheckText(state, []);
        var (impact, _) = ServeTools.ImpactText(state, BorrowId);
        var (slice, _) = ServeTools.VerifySliceText(state, BorrowId);

        Assert.True(check.Length <= ServeTools.OutputCap);
        Assert.True(impact.Length <= ServeTools.OutputCap);
        Assert.True(slice.Length <= ServeTools.OutputCap);
    }
}
