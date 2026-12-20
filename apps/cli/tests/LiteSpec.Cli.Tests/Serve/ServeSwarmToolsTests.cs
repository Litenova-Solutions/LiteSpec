using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Serve;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Serve;

/// <summary>Proves the serve session reports the wave partitioning inside the impact tool and enriches the task packet with upstream intent, owned files and synced files.</summary>
/// <proves>litespec/core/agent#select-task-context</proves>
public sealed class ServeSwarmToolsTests : IClassFixture<ServeSwarmToolsTests.SwarmFixture>
{
    /// <summary>The shared warm models over the plain small and large fixtures.</summary>
    readonly ServeModel smallState;

    /// <summary>The shared warm model over the plain large fixture.</summary>
    readonly ServeModel largeState;

    /// <summary>Initializes a new instance of the <see cref="ServeSwarmToolsTests"/> class with the shared plain fixtures.</summary>
    /// <param name="fixture">The small and large fixtures, prepared once for the class.</param>
    public ServeSwarmToolsTests(SwarmFixture fixture)
    {
        smallState = fixture.SmallState;
        largeState = fixture.LargeState;
    }

    /// <summary>The plain small and large fixtures with their warm models, prepared once and read by every plain case.</summary>
    public sealed class SwarmFixture : IDisposable
    {
        /// <summary>The prepared small fixture folder.</summary>
        readonly TempFolder small = Model.ModelFixture.Prepare("small");

        /// <summary>The prepared large fixture folder.</summary>
        readonly TempFolder large = Model.ModelFixture.Prepare("large");

        /// <summary>Initializes a new instance of the <see cref="SwarmFixture"/> class and opens both warm models.</summary>
        public SwarmFixture()
        {
            SmallState = new ServeModel(ConsumerConfig.Load(small.Path));
            LargeState = new ServeModel(ConsumerConfig.Load(large.Path));
        }

        /// <summary>Gets the warm model over the small fixture.</summary>
        internal ServeModel SmallState { get; }

        /// <summary>Gets the warm model over the large fixture.</summary>
        internal ServeModel LargeState { get; }

        /// <summary>Disposes both warm models and deletes both fixtures.</summary>
        public void Dispose()
        {
            SmallState.Dispose();
            LargeState.Dispose();
            small.Dispose();
            large.Dispose();
        }
    }
    /// <summary>The borrow use case the packet tests read from the small fixture.</summary>
    const string BorrowId = "use-case/lending.borrow-copy";

    /// <summary>The requirement whose basedOn decision the upstream intent tests read.</summary>
    const string RequirementId = "requirement/borrowing.max-active-loans";

    /// <summary>Opens a warm model over the prepared fixture.</summary>
    /// <param name="prepared">The prepared fixture folder.</param>
    /// <returns>The warm model; the caller disposes it.</returns>
    static ServeModel OpenState(TempFolder prepared) => new(ConsumerConfig.Load(prepared.Path));

    /// <summary>Runs one serve session over the small fixture and returns the response lines.</summary>
    /// <param name="lines">The JSON-RPC request lines, one message per line.</param>
    /// <returns>The response lines in order.</returns>
    IReadOnlyList<string> Serve(params string[] lines)
    {
        using var input = new StringReader(string.Join("\n", lines));
        using var output = new StringWriter();
        var exit = ServeCommand.RunSession(input, output, smallState);
        Assert.Equal(0, exit);
        return output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>One JSON-RPC request line.</summary>
    /// <param name="id">The request id.</param>
    /// <param name="method">The method name.</param>
    /// <param name="paramsJson">The params object, or null for none.</param>
    /// <returns>The request line.</returns>
    static string Request(int id, string method, string? paramsJson = null) =>
        paramsJson is null
            ? $"{{\"jsonrpc\":\"2.0\",\"id\":{id},\"method\":\"{method}\"}}"
            : $"{{\"jsonrpc\":\"2.0\",\"id\":{id},\"method\":\"{method}\",\"params\":{paramsJson}}}";

    /// <summary>The text of a single tools/call response.</summary>
    /// <param name="responses">The response lines.</param>
    /// <returns>The content text.</returns>
    static string CallText(IReadOnlyList<string> responses)
    {
        var response = Assert.Single(responses);
        var result = Assert.IsType<JsonObject>(JsonNode.Parse(response)!["result"]);
        var content = Assert.IsType<JsonArray>(result["content"]);
        var first = Assert.IsType<JsonObject>(Assert.Single(content));
        return first["text"]!.GetValue<string>();
    }

    /// <summary>The string entries of one JSON array property.</summary>
    /// <param name="value">The JSON node to read.</param>
    /// <returns>The string entries in order.</returns>
    static List<string> StringsOf(JsonNode? value) =>
        Assert.IsType<JsonArray>(value).Select(entry => entry!.GetValue<string>()).ToList();

    /// <summary>Appends a field larger than the packet cap to the borrow record of the prepared fixture.</summary>
    /// <param name="prepared">The prepared fixture folder to edit before its model opens.</param>
    static void MakeBorrowRecordOverCap(TempFolder prepared) =>
        File.AppendAllText(
            Path.Combine(prepared.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml"),
            "\nnotes: " + new string('x', 50000) + "\n");

    /// <summary>Impact JSON reports each slice with its wave, depends, owns globs and the frozen shared paths under waves.</summary>
    [Fact]
    public void ImpactJsonReportsWaveDependsOwnsAndFrozen()
    {
        var state = smallState;

        var (text, isError) = ServeTools.ImpactText(state, BorrowId, "json", null);

        Assert.False(isError);
        var impact = Assert.IsType<JsonObject>(JsonNode.Parse(text));
        Assert.Equal(BorrowId, impact["recordId"]!.GetValue<string>());
        var report = Assert.IsType<JsonObject>(impact["waves"]);
        var slices = Assert.IsType<JsonArray>(report["slices"]).OfType<JsonObject>().ToList();
        Assert.Equal(3, slices.Count);

        var loan = Assert.Single(slices, slice => slice["id"]!.GetValue<string>() == "aggregate/lending.loan");
        var copy = Assert.Single(slices, slice => slice["id"]!.GetValue<string>() == "aggregate/lending.copy");
        var hold = Assert.Single(slices, slice => slice["id"]!.GetValue<string>() == "aggregate/lending.hold");

        var loanWave = loan["wave"]!.GetValue<int>();
        var copyWave = copy["wave"]!.GetValue<int>();
        Assert.Equal(1, loanWave);
        Assert.Equal(2, copyWave);
        Assert.Equal(3, hold["wave"]!.GetValue<int>());
        Assert.True(loanWave < copyWave, $"loans wave {loanWave} prints before copies wave {copyWave}");

        Assert.Contains("aggregate/lending.copy", StringsOf(loan["depends"]));
        Assert.Contains("aggregate/lending.loan", StringsOf(copy["depends"]));

        var owns = StringsOf(loan["owns"]);
        Assert.Contains(".litespec/behavior/modules/lending/aggregates/loans/**", owns);
        Assert.Contains("apps/api/src/Modules/Library.Lending/Domain/Loans/**", owns);
        Assert.Contains("apps/api/src/Modules/Library.Lending/Infrastructure/Persistence/Loans/**", owns);
        Assert.Equal(owns, StringsOf(loan["paths"]));

        var allOwns = slices.SelectMany(slice => StringsOf(slice["owns"])).ToList();
        Assert.Equal(allOwns.Count, allOwns.Distinct(StringComparer.Ordinal).Count());

        var waves = Assert.IsType<JsonArray>(report["waves"]);
        Assert.True(loanWave <= waves.Count);
        Assert.Contains("aggregate/lending.loan", StringsOf(waves[loanWave - 1]));

        Assert.Contains(StringsOf(report["frozen"]), path => path.Contains("Library.Kernel", StringComparison.Ordinal));
    }

    /// <summary>Impact text reports each slice with its wave, depends and owns globs in the wave partitioning, then the frozen paths.</summary>
    [Fact]
    public void ImpactTextReportsWavePartitioning()
    {
        var state = smallState;

        var (text, isError) = ServeTools.ImpactText(state, BorrowId);

        Assert.False(isError);
        Assert.Contains("Wave partitioning:", text, StringComparison.Ordinal);
        Assert.Contains("aggregate/lending.loan (wave ", text, StringComparison.Ordinal);
        Assert.Contains("depends aggregate/lending.copy", text, StringComparison.Ordinal);
        Assert.Contains("aggregate/lending.copy (wave 2): depends aggregate/lending.loan", text, StringComparison.Ordinal);
        Assert.Contains("- wave 1:", text, StringComparison.Ordinal);
        Assert.Contains("apps/api/src/Modules/Library.Lending/Domain/Loans/**", text, StringComparison.Ordinal);
        Assert.Contains("Frozen:", text, StringComparison.Ordinal);
        Assert.Contains("Library.Kernel", text, StringComparison.Ordinal);
        Assert.True(text.Length <= ServeTools.OutputCap);
    }

    /// <summary>An empty impact format defaults to text, and the format name ignores case.</summary>
    [Fact]
    public void ImpactEmptyFormatDefaultsToTextAndFormatIgnoresCase()
    {
        var state = smallState;

        var (emptyText, emptyError) = ServeTools.ImpactText(state, BorrowId, "", null);
        var (upperText, upperError) = ServeTools.ImpactText(state, BorrowId, "JSON", null);

        Assert.False(emptyError);
        Assert.False(upperError);
        Assert.Contains($"Impact for {BorrowId}", emptyText, StringComparison.Ordinal);
        var upper = Assert.IsType<JsonObject>(JsonNode.Parse(upperText));
        Assert.IsType<JsonObject>(upper["waves"]);
    }

    /// <summary>An unknown impact format is an error naming the supported formats.</summary>
    [Fact]
    public void ImpactUnknownFormatIsError()
    {
        var state = smallState;

        var (text, isError) = ServeTools.ImpactText(state, BorrowId, "yaml", null);

        Assert.True(isError);
        Assert.Contains("json", text, StringComparison.Ordinal);
        Assert.Contains("text", text, StringComparison.Ordinal);
    }

    /// <summary>Tools/list names the four core tools.</summary>
    [Fact]
    public void ToolsListNamesFourCoreTools()
    {
        var responses = Serve(Request(1, "tools/list"));
        var response = Assert.Single(responses);
        var result = Assert.IsType<JsonObject>(JsonNode.Parse(response)!["result"]);
        var tools = Assert.IsType<JsonArray>(result["tools"]);

        Assert.Equal(
            ["litespec_task_packet", "litespec_check", "litespec_impact", "litespec_verify_slice"],
            tools.Select(tool => tool!["name"]!.GetValue<string>()));
    }

    /// <summary>An impact call with no format argument answers the text impact with its wave partitioning.</summary>
    [Fact]
    public void ImpactCallDefaultsToTextWithWavePartitioning()
    {
        var text = CallText(Serve(Request(1, "tools/call", """{"name":"litespec_impact","arguments":{"record_id":"use-case/lending.borrow-copy"}}""")));

        Assert.Contains("Impact for use-case/lending.borrow-copy", text, StringComparison.Ordinal);
        Assert.Contains("Wave partitioning:", text, StringComparison.Ordinal);
        Assert.Contains("aggregate/lending.loan (wave ", text, StringComparison.Ordinal);
    }

    /// <summary>The text packet lists the direct upstream intent a requirement links through basedOn.</summary>
    [Fact]
    public void TaskPacketTextListsUpstreamIntentForRequirement()
    {
        var state = smallState;

        var (text, isError) = ServeTools.TaskPacketText(state, RequirementId);

        Assert.False(isError);
        Assert.Contains("Upstream intent and decisions (1):", text, StringComparison.Ordinal);
        Assert.Contains("- basedOn: decision/0001-loan-period (decision): Loan period", text, StringComparison.Ordinal);
    }

    /// <summary>The text packet lists the owned implementation files of the borrow use case and states no tests when no proves link names it.</summary>
    [Fact]
    public void TaskPacketTextListsOwnedImplementationAndTestsForBorrow()
    {
        var state = smallState;

        var (text, isError) = ServeTools.TaskPacketText(state, BorrowId);

        Assert.False(isError);
        Assert.Contains("Owned implementation and tests (14 implementation, 0 tests, 8 synced):", text, StringComparison.Ordinal);
        Assert.Contains("- synced: ", text, StringComparison.Ordinal);
        Assert.Contains("- synced: apps/api/src/Modules/Library.Lending/Application/Startup/LendingMessageContracts.generated.cs", text, StringComparison.Ordinal);
        Assert.Contains("- synced: apps/api/src/Modules/Library.Lending/WebApi/Loans/BorrowCopy/BorrowCopyPermissions.generated.cs", text, StringComparison.Ordinal);
        Assert.Contains("- synced: apps/api/src/Modules/Library.Lending/WebApi/Loans/BorrowCopy/BorrowCopyRefusalCodes.generated.cs", text, StringComparison.Ordinal);
        Assert.Contains("- implementation: apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs", text, StringComparison.Ordinal);
        Assert.Contains("- implementation: apps/api/src/Modules/Library.Lending/WebApi/Loans/BorrowCopy/BorrowCopyEndpoint.generated.cs", text, StringComparison.Ordinal);
        Assert.Contains("- implementation: apps/api/src/Modules/Library.Lending/Domain/Loans/Loan.cs", text, StringComparison.Ordinal);
    }

    /// <summary>The text packet lists the owned test file a proves link names for the borrow use case in the large fixture.</summary>
    [Fact]
    public void TaskPacketTextListsOwnedTestFileInLargeFixture()
    {
        var state = largeState;

        var (text, isError) = ServeTools.TaskPacketText(state, BorrowId);

        Assert.False(isError);
        Assert.Contains("- test: apps/api/tests/Library.AcceptanceTests/Lending/Loans/BorrowCopy/BorrowCopyScenarioTests.cs", text, StringComparison.Ordinal);
        Assert.DoesNotContain("- test: scenario/", text, StringComparison.Ordinal);
    }

    /// <summary>The text packet lists the requirement the borrow use case fulfills as its upstream intent.</summary>
    [Fact]
    public void TaskPacketTextListsUpstreamRequirementForBorrow()
    {
        var state = smallState;

        var (text, isError) = ServeTools.TaskPacketText(state, BorrowId);

        Assert.False(isError);
        Assert.Contains("Upstream intent and decisions (1):", text, StringComparison.Ordinal);
        Assert.Contains("- fulfills: requirement/borrowing.max-active-loans (requirement): Max active loans", text, StringComparison.Ordinal);
    }

    /// <summary>The JSON packet carries the target, its records, upstream intent, owned files and raw record fields last.</summary>
    [Fact]
    public void TaskPacketJsonReturnsStructuredPacket()
    {
        var state = smallState;

        var (text, isError) = ServeTools.TaskPacketText(state, BorrowId, "json");

        Assert.False(isError);
        Assert.True(text.Length <= ServeTools.PacketCap);
        var packet = Assert.IsType<JsonObject>(JsonNode.Parse(text));
        Assert.Equal(BorrowId, packet["target"]!.GetValue<string>());

        var records = Assert.IsType<JsonArray>(packet["records"]).OfType<JsonObject>().ToList();
        var record = Assert.Single(records);
        Assert.Equal(BorrowId, record["id"]!.GetValue<string>());
        Assert.Equal("Borrow copy", record["title"]!.GetValue<string>());

        var upstream = Assert.IsType<JsonArray>(packet["upstreamIntent"]).OfType<JsonObject>().ToList();
        var upstreamEntry = Assert.Single(upstream);
        Assert.Equal("fulfills", upstreamEntry["field"]!.GetValue<string>());
        Assert.Equal(RequirementId, upstreamEntry["id"]!.GetValue<string>());
        Assert.Equal("Max active loans", upstreamEntry["title"]!.GetValue<string>());

        var owned = Assert.IsType<JsonObject>(packet["ownedImplementationAndTests"]);
        Assert.Contains(
            StringsOf(owned["implementation"]),
            path => path.EndsWith("BorrowCopyCommandHandler.cs", StringComparison.Ordinal));
        Assert.Empty(StringsOf(owned["tests"]));
        Assert.NotEmpty(StringsOf(owned["synced"]));
        Assert.Contains(StringsOf(owned["synced"]), path => path.Contains("BorrowCopy", StringComparison.Ordinal));

        var recordFields = Assert.IsType<JsonArray>(packet["recordFields"]).OfType<JsonObject>().ToList();
        Assert.Equal(BorrowId, Assert.Single(recordFields)["id"]!.GetValue<string>());
    }

    /// <summary>The JSON packet lists the upstream decision a requirement links through basedOn.</summary>
    [Fact]
    public void TaskPacketJsonListsUpstreamIntentForRequirement()
    {
        var state = smallState;

        var (text, isError) = ServeTools.TaskPacketText(state, RequirementId, "json");

        Assert.False(isError);
        var packet = Assert.IsType<JsonObject>(JsonNode.Parse(text));
        var upstream = Assert.IsType<JsonArray>(packet["upstreamIntent"]).OfType<JsonObject>().ToList();
        var entry = Assert.Single(upstream);
        Assert.Equal("basedOn", entry["field"]!.GetValue<string>());
        Assert.Equal("decision/0001-loan-period", entry["id"]!.GetValue<string>());
        Assert.Equal("Loan period", entry["title"]!.GetValue<string>());
    }

    /// <summary>The default text packet keeps the sections existing text callers read, inside the packet cap.</summary>
    [Fact]
    public void TaskPacketTextStaysBackwardCompatible()
    {
        var state = smallState;

        var (text, isError) = ServeTools.TaskPacketText(state, BorrowId, "text");

        Assert.False(isError);
        Assert.StartsWith($"Task packet for {BorrowId}", text, StringComparison.Ordinal);
        Assert.Contains("Judgment provisions", text, StringComparison.Ordinal);
        Assert.Contains("Neighbours", text, StringComparison.Ordinal);
        Assert.Contains("Record fields:", text, StringComparison.Ordinal);
        Assert.Contains("Upstream intent and decisions", text, StringComparison.Ordinal);
        Assert.Contains("Owned implementation and tests", text, StringComparison.Ordinal);
        Assert.True(text.Length <= ServeTools.PacketCap);
    }

    /// <summary>An unknown packet format is an error naming the supported formats.</summary>
    [Fact]
    public void TaskPacketUnknownFormatIsError()
    {
        var state = smallState;

        var (text, isError) = ServeTools.TaskPacketText(state, BorrowId, "jsn");

        Assert.True(isError);
        Assert.Contains("Unknown format 'jsn'", text, StringComparison.Ordinal);
        Assert.Contains("text", text, StringComparison.Ordinal);
        Assert.Contains("json", text, StringComparison.Ordinal);
    }

    /// <summary>The packet lists the synced generated files of a target with a matching sync target declared.</summary>
    [Fact]
    public void TaskPacketListsSyncedGeneratedFilesWhenSyncTargetMatches()
    {
        using var prepared = Model.ModelFixture.Prepare("small");
        var handWrittenCommand = Path.Combine(prepared.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy", "Inputs", "BorrowCopyCommand.cs");
        if (File.Exists(handWrittenCommand))
        {
            File.Delete(handWrittenCommand);
        }

        // The clean fixture already carries the rendered command and result
        // files, which the packet then lists as implementation files that are
        // on disk. Deleting them in this copy leaves the packet to list them
        // as the synced files the declared target renders.
        foreach (var rendered in new[]
        {
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/Inputs/BorrowCopyCommand.generated.cs",
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/Outputs/BorrowCopyCommandResult.generated.cs",
        })
        {
            var renderedPath = Path.Combine(prepared.Path, rendered.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(renderedPath))
            {
                File.Delete(renderedPath);
            }
        }

        File.AppendAllText(
            Path.Combine(prepared.Path, ".litespec", "project.yaml"),
            "\nsync:\n- kind: use-case-messages\n  stack: dotnet\n  path: apps/api/src/Modules/Library.{Module}\n  namespace: Library.{Module}\n");

        using var state = OpenState(prepared);
        var (text, isError) = ServeTools.TaskPacketText(state, BorrowId);

        Assert.False(isError);
        Assert.Contains("- synced: apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/Inputs/BorrowCopyCommand.generated.cs", text, StringComparison.Ordinal);
        Assert.Contains("- synced: apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/Outputs/BorrowCopyCommandResult.generated.cs", text, StringComparison.Ordinal);
        Assert.Contains("- implementation: apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs", text, StringComparison.Ordinal);
    }

    /// <summary>An unknown task packet target stays an error in both formats.</summary>
    [Fact]
    public void TaskPacketUnknownTargetIsErrorInBothFormats()
    {
        var state = smallState;

        var (textText, textError) = ServeTools.TaskPacketText(state, "use-case/lending.missing-copy", "text");
        var (jsonText, jsonError) = ServeTools.TaskPacketText(state, "use-case/lending.missing-copy", "json");

        Assert.True(textError);
        Assert.True(jsonError);
        Assert.Contains("No record or implements link names target", textText, StringComparison.Ordinal);
        Assert.Contains("No record or implements link names target", jsonText, StringComparison.Ordinal);
    }

    /// <summary>An over-cap JSON packet stays valid JSON inside the cap, trimming the raw record fields before the priority sections.</summary>
    [Fact]
    public void TaskPacketJsonOverCapDropsRecordFieldsBeforePrioritySections()
    {
        using var prepared = Model.ModelFixture.Prepare("small");
        MakeBorrowRecordOverCap(prepared);
        using var state = OpenState(prepared);

        var (text, isError) = ServeTools.TaskPacketText(state, BorrowId, "json");

        Assert.False(isError);
        Assert.True(text.Length <= ServeTools.PacketCap);
        Assert.DoesNotContain(new string('x', 100), text, StringComparison.Ordinal);

        var packet = Assert.IsType<JsonObject>(JsonNode.Parse(text));
        Assert.True(packet["truncated"]!.GetValue<bool>());
        Assert.IsType<JsonArray>(packet["judgmentProvisions"]);
        Assert.Empty(Assert.IsType<JsonArray>(packet["recordFields"]));

        var upstream = Assert.IsType<JsonArray>(packet["upstreamIntent"]).OfType<JsonObject>().ToList();
        var entry = Assert.Single(upstream);
        Assert.Equal("fulfills", entry["field"]!.GetValue<string>());
        Assert.Equal(RequirementId, entry["id"]!.GetValue<string>());

        var owned = Assert.IsType<JsonObject>(packet["ownedImplementationAndTests"]);
        Assert.Contains(
            StringsOf(owned["implementation"]),
            path => path.EndsWith("BorrowCopyCommandHandler.cs", StringComparison.Ordinal));
        Assert.Contains(
            StringsOf(packet["ownedFiles"]),
            path => path.EndsWith("BorrowCopyCommandHandler.cs", StringComparison.Ordinal));
    }

    /// <summary>An over-cap text packet stays inside the cap and keeps the priority sections before the raw record fields.</summary>
    [Fact]
    public void TaskPacketTextOverCapKeepsPrioritySectionsBeforeRecordFields()
    {
        using var prepared = Model.ModelFixture.Prepare("small");
        MakeBorrowRecordOverCap(prepared);
        using var state = OpenState(prepared);

        var (text, isError) = ServeTools.TaskPacketText(state, BorrowId, "text");

        Assert.False(isError);
        Assert.True(text.Length <= ServeTools.PacketCap);
        Assert.Contains("[cut:", text, StringComparison.Ordinal);
        Assert.Contains("Judgment provisions", text, StringComparison.Ordinal);
        Assert.Contains("Upstream intent and decisions (1):", text, StringComparison.Ordinal);
        Assert.Contains("- fulfills: requirement/borrowing.max-active-loans", text, StringComparison.Ordinal);
        Assert.Contains("- implementation: apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs", text, StringComparison.Ordinal);
    }

    /// <summary>A slice member that references a module depends on every slice in that module, module slice included, in the impact waves.</summary>
    [Fact]
    public void ImpactJsonModuleReferenceExpandsToEverySliceInModule()
    {
        using var prepared = Model.ModelFixture.Prepare("large");
        File.AppendAllText(
            Path.Combine(prepared.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml"),
            "\ndependsOn:\n- module/lending\n");
        using var state = OpenState(prepared);

        var (text, isError) = ServeTools.ImpactText(state, BorrowId, "json", null);

        Assert.False(isError);
        var report = Assert.IsType<JsonObject>(Assert.IsType<JsonObject>(JsonNode.Parse(text))["waves"]);
        var slices = Assert.IsType<JsonArray>(report["slices"]).OfType<JsonObject>().ToList();
        var loan = Assert.Single(slices, slice => slice["id"]!.GetValue<string>() == "aggregate/lending.loan");
        var depends = StringsOf(loan["depends"]);
        Assert.Contains("module/lending", depends);
        Assert.Contains("aggregate/lending.hold", depends);
        Assert.Contains("aggregate/lending.copy", depends);
        Assert.DoesNotContain("aggregate/lending.loan", depends);
    }
}
