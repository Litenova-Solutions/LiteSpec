using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Serve;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Serve;

/// <summary>Proves the task packet prints the screen record, its page type definition and the regions it fills.</summary>
public sealed class ScreenPacketTests
{
    /// <summary>A screen on the small fixture's loans query, written into the prepared copy.</summary>
    const string ScreenId = "screen/library-app.loans";

    /// <summary>A custom page type screen on the same fixture, written into the prepared copy.</summary>
    const string CustomScreenId = "screen/library-app.reading-room";

    /// <summary>Runs one serve session over the small fixture with a screen record added and returns the response lines.</summary>
    /// <param name="lines">The JSON-RPC request lines, one message per line.</param>
    /// <returns>The response lines in order.</returns>
    static IReadOnlyList<string> Serve(params string[] lines)
    {
        using var prepared = ModelFixture.Prepare("small");
        WriteScreen(prepared.Path, "library-app.loans", ScreenYaml);
        WriteScreen(prepared.Path, "library-app.reading-room", CustomScreenYaml);
        var config = ConsumerConfig.Load(prepared.Path);
        using var input = new StringReader(string.Join("\n", lines));
        using var output = new StringWriter();
        var exit = ServeCommand.RunSession(input, output, config);
        Assert.Equal(0, exit);
        return output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>Writes one screen record into the prepared fixture copy.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="name">The screen file name without its extension.</param>
    /// <param name="yaml">The screen record text.</param>
    static void WriteScreen(string root, string name, string yaml)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "entry-points", "library-app", "screens", name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, name + ".yaml"), yaml);
    }

    /// <summary>Calls the task packet tool and returns the content text and whether the tool reported an error.</summary>
    /// <param name="responses">The response lines.</param>
    /// <returns>The content text and the error flag.</returns>
    static (string Text, bool IsError) CallPacket(IReadOnlyList<string> responses)
    {
        var response = Assert.Single(responses);
        var result = Assert.IsType<JsonObject>(JsonNode.Parse(response)!["result"]);
        var content = Assert.IsType<JsonArray>(result["content"]);
        var first = Assert.IsType<JsonObject>(Assert.Single(content));
        return (first["text"]!.GetValue<string>(), result["isError"] is JsonValue flag && flag.GetValue<bool>());
    }

    /// <summary>One JSON-RPC request line.</summary>
    /// <param name="id">The request id.</param>
    /// <param name="method">The request method.</param>
    /// <param name="paramsJson">The params object, or null for none.</param>
    /// <returns>The request line.</returns>
    static string Request(int id, string method, string? paramsJson = null) =>
        paramsJson is null
            ? $"{{\"jsonrpc\":\"2.0\",\"id\":{id},\"method\":\"{method}\"}}"
            : $"{{\"jsonrpc\":\"2.0\",\"id\":{id},\"method\":\"{method}\",\"params\":{paramsJson}}}";

    /// <summary>The task packet for a screen prints the record, its page type definition and the regions it fills, inside the cap.</summary>
    [Fact]
    public void TaskPacketForScreenPrintsRecordPageTypeAndFilledRegions()
    {
        var (text, isError) = CallPacket(Serve(Request(1, "tools/call", $"{{\"name\":\"litespec_task_packet\",\"arguments\":{{\"target\":\"{ScreenId}\"}}}}")));

        Assert.False(isError);
        Assert.Contains($"Screen: {ScreenId} - Loans", text, StringComparison.Ordinal);
        Assert.Contains("Page type ListPage", text, StringComparison.Ordinal);
        Assert.Contains("Which items are there", text, StringComparison.Ordinal);
        Assert.Contains("query (listQuery, required): use-case/lending.list-loans", text, StringComparison.Ordinal);
        Assert.Contains("columns (outputFields", text, StringComparison.Ordinal);
        Assert.Contains("copy", text, StringComparison.Ordinal);
        Assert.Contains("No loans are on record.", text, StringComparison.Ordinal);
        Assert.Contains("Judgment provisions", text, StringComparison.Ordinal);
        Assert.True(text.Length <= ServeTools.PacketCap);
    }

    /// <summary>The task packet for a route address resolves to the screen serving it.</summary>
    [Fact]
    public void TaskPacketForRouteAddressResolvesToScreen()
    {
        var (text, isError) = CallPacket(Serve(Request(1, "tools/call", """{"name":"litespec_task_packet","arguments":{"target":"/loans"}}""")));

        Assert.False(isError);
        Assert.Contains($"Screen: {ScreenId}", text, StringComparison.Ordinal);
        Assert.Contains("Page type ListPage", text, StringComparison.Ordinal);
    }

    /// <summary>The task packet for a screen id with no record reports that nothing names it.</summary>
    [Fact]
    public void TaskPacketForUnknownScreenReportsNoRecord()
    {
        var (text, isError) = CallPacket(Serve(Request(1, "tools/call", """{"name":"litespec_task_packet","arguments":{"target":"screen/library-app.ghost"}}""")));

        Assert.True(isError, text);
        Assert.Contains("No record", text, StringComparison.Ordinal);
    }

    /// <summary>The task packet for a custom page type screen prints its local regions and its reason.</summary>
    [Fact]
    public void TaskPacketForCustomScreenPrintsLocalRegionsAndReason()
    {
        var (text, isError) = CallPacket(Serve(Request(1, "tools/call", $"{{\"name\":\"litespec_task_packet\",\"arguments\":{{\"target\":\"{CustomScreenId}\"}}}}")));

        Assert.False(isError);
        Assert.Contains($"Screen: {CustomScreenId}", text, StringComparison.Ordinal);
        Assert.Contains("Page type custom (width wide):", text, StringComparison.Ordinal);
        Assert.Contains("no standard page type puts a drawing first", text, StringComparison.Ordinal);
        Assert.Contains("seatMap (drawing, component SeatMap):", text, StringComparison.Ordinal);
        Assert.Contains("basket (outputFields, from use-case/lending.list-loans):", text, StringComparison.Ordinal);
    }

    /// <summary>A ListPage screen on the loans query.</summary>
    const string ScreenYaml = """
        type: screen
        id: screen/library-app.loans
        title: Loans
        route: /loans
        job: The librarian scans the loans for one copy, opens it, or starts a new loan.
        offers:
        - use-case/lending.list-loans
        pageType: ListPage
        slots:
          query: use-case/lending.list-loans
          filters:
          - readerId
          columns:
          - field: copy
          - field: reader
          - field: dueDate
            as: date
          empty: No loans are on record.
        states:
        - name: Loading
          shows: The rows show as placeholders while the list loads.
        """;

    /// <summary>A custom page type screen with a local layout.</summary>
    const string CustomScreenYaml = """
        type: screen
        id: screen/library-app.reading-room
        title: Reading Room
        route: /reading-room
        job: The reader chooses a seat on the map and confirms the booking.
        offers:
        - use-case/lending.list-loans
        pageType: custom
        why: Choosing a seat needs the seat map beside the booking summary, and no standard page type puts a drawing first.
        custom:
          width: wide
          regions:
          - name: seatMap
            holds: drawing
            component: SeatMap
          - name: basket
            holds: outputFields
            from: use-case/lending.list-loans
            fields: [copy, reader]
        slots:
          seatMap: The seat map drawing.
          basket:
          - field: copy
          - field: reader
        states:
        - name: Loading
          shows: The seat map shows as placeholders while the seats load.
        """;
}
