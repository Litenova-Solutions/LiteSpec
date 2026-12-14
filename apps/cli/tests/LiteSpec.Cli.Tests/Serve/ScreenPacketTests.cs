using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Serve;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Serve;

/// <summary>Proves the task packet prints the behavioral screen card: archetype, offers, leadsTo, and states.</summary>
public sealed class ScreenPacketTests : IClassFixture<ScreenPacketTests.ScreenPacketFixture>
{
    const string ScreenId = "screen/library-app.loans";
    const string CustomScreenId = "screen/library-app.reading-room";
    const string AuthScreenId = "screen/library-app.sign-in";

    /// <summary>The shared warm model over the screened small fixture.</summary>
    readonly ServeModel state;

    /// <summary>Initializes a new instance of the <see cref="ScreenPacketTests"/> class with the shared screened fixture.</summary>
    /// <param name="fixture">The screened small fixture, prepared once for the class.</param>
    public ScreenPacketTests(ScreenPacketFixture fixture) => state = fixture.State;

    /// <summary>The small fixture with its three screens, prepared once and read by every packet case.</summary>
    public sealed class ScreenPacketFixture : IDisposable
    {
        /// <summary>The prepared small fixture folder.</summary>
        readonly TempFolder prepared = ModelFixture.Prepare("small");

        /// <summary>Initializes a new instance of the <see cref="ScreenPacketFixture"/> class, writes the screens and opens the warm model.</summary>
        public ScreenPacketFixture()
        {
            WriteScreen(prepared.Path, "library-app.loans", ScreenYaml);
            WriteScreen(prepared.Path, "library-app.reading-room", CustomScreenYaml);
            WriteScreen(prepared.Path, "library-app.sign-in", AuthScreenYaml);
            State = new ServeModel(ConsumerConfig.Load(prepared.Path));
        }

        /// <summary>Gets the warm model over the screened fixture.</summary>
        internal ServeModel State { get; }

        /// <summary>Disposes the warm model and deletes the fixture.</summary>
        public void Dispose()
        {
            State.Dispose();
            prepared.Dispose();
        }
    }

    IReadOnlyList<string> Serve(params string[] lines)
    {
        using var input = new StringReader(string.Join("\n", lines));
        using var output = new StringWriter();
        var exit = ServeCommand.RunSession(input, output, state);
        Assert.Equal(0, exit);
        return output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    static void WriteScreen(string root, string name, string yaml)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "entry-points", "library-app", "screens", name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, name + ".yaml"), yaml);
    }

    static (string Text, bool IsError) CallPacket(IReadOnlyList<string> responses)
    {
        var response = Assert.Single(responses);
        var result = Assert.IsType<JsonObject>(JsonNode.Parse(response)!["result"]);
        var content = Assert.IsType<JsonArray>(result["content"]);
        var first = Assert.IsType<JsonObject>(Assert.Single(content));
        return (first["text"]!.GetValue<string>(), result["isError"] is JsonValue flag && flag.GetValue<bool>());
    }

    static string Request(int id, string method, string? paramsJson = null) =>
        paramsJson is null
            ? $"{{\"jsonrpc\":\"2.0\",\"id\":{id},\"method\":\"{method}\"}}"
            : $"{{\"jsonrpc\":\"2.0\",\"id\":{id},\"method\":\"{method}\",\"params\":{paramsJson}}}";

    /// <summary>The task packet for a screen prints the record, its archetype, offered use cases, and states, inside the cap.</summary>
    [Fact]
    public void TaskPacketForScreenPrintsRecordArchetypeAndOffers()
    {
        var (text, isError) = CallPacket(Serve(Request(1, "tools/call", $"{{\"name\":\"litespec_task_packet\",\"arguments\":{{\"target\":\"{ScreenId}\"}}}}")));

        Assert.False(isError);
        Assert.Contains($"Screen: {ScreenId} - Loans", text, StringComparison.Ordinal);
        Assert.Contains("archetype: list", text, StringComparison.Ordinal);
        Assert.Contains("offers: use-case/lending.list-loans", text, StringComparison.Ordinal);
        Assert.Contains("states: loading", text, StringComparison.Ordinal);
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
        Assert.Contains("archetype: list", text, StringComparison.Ordinal);
    }

    /// <summary>The task packet for a screen id with no record reports that nothing names it.</summary>
    [Fact]
    public void TaskPacketForUnknownScreenReportsNoRecord()
    {
        var (text, isError) = CallPacket(Serve(Request(1, "tools/call", """{"name":"litespec_task_packet","arguments":{"target":"screen/library-app.ghost"}}""")));

        Assert.True(isError, text);
        Assert.Contains("No record", text, StringComparison.Ordinal);
    }

    /// <summary>The task packet for a custom archetype screen prints its archetype, job, and offers.</summary>
    [Fact]
    public void TaskPacketForCustomScreenPrintsArchetypeAndJob()
    {
        var (text, isError) = CallPacket(Serve(Request(1, "tools/call", $"{{\"name\":\"litespec_task_packet\",\"arguments\":{{\"target\":\"{CustomScreenId}\"}}}}")));

        Assert.False(isError);
        Assert.Contains($"Screen: {CustomScreenId}", text, StringComparison.Ordinal);
        Assert.Contains("archetype: custom", text, StringComparison.Ordinal);
        Assert.Contains("offers: use-case/lending.list-loans", text, StringComparison.Ordinal);
    }

    /// <summary>The task packet for a list screen lists the UI Registry items whose usage contract serves the list archetype, with their regions.</summary>
    [Fact]
    public void TaskPacketForListScreenListsItemsServingList()
    {
        var (text, isError) = CallPacket(Serve(Request(1, "tools/call", $"{{\"name\":\"litespec_task_packet\",\"arguments\":{{\"target\":\"{ScreenId}\"}}}}")));

        Assert.False(isError);
        Assert.Contains("Page template: ListPage (litespec-list-page).", text, StringComparison.Ordinal);
        Assert.Contains("UI Registry items for archetype list (", text, StringComparison.Ordinal);
        Assert.Contains("- litespec-data-table: regions results.", text, StringComparison.Ordinal);
    }

    /// <summary>The task packet for an auth screen does not list an item that serves only the list, workbench and report archetypes.</summary>
    [Fact]
    public void TaskPacketForAuthScreenOmitsItemsThatDoNotServeAuth()
    {
        var (text, isError) = CallPacket(Serve(Request(1, "tools/call", $"{{\"name\":\"litespec_task_packet\",\"arguments\":{{\"target\":\"{AuthScreenId}\"}}}}")));

        Assert.False(isError);
        Assert.Contains("Page template: AuthPage (litespec-auth-page).", text, StringComparison.Ordinal);
        Assert.Contains("UI Registry items for archetype auth (", text, StringComparison.Ordinal);
        Assert.Contains("- litespec-auth-page: regions form, recovery.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("litespec-data-table", text, StringComparison.Ordinal);
    }

    /// <summary>The task packet for a custom screen lists the items that serve every archetype, such as the page frame.</summary>
    [Fact]
    public void TaskPacketForCustomScreenListsItemsServingEveryArchetype()
    {
        var (text, isError) = CallPacket(Serve(Request(1, "tools/call", $"{{\"name\":\"litespec_task_packet\",\"arguments\":{{\"target\":\"{CustomScreenId}\"}}}}")));

        Assert.False(isError);
        Assert.Contains("Page template: PageFrame (litespec-page-frame).", text, StringComparison.Ordinal);
        Assert.Contains("UI Registry items for archetype custom (", text, StringComparison.Ordinal);
        Assert.Contains("- litespec-page-frame: regions any.", text, StringComparison.Ordinal);
    }

    const string AuthScreenYaml = """
        type: screen
        id: screen/library-app.sign-in
        title: Sign In
        route: /sign-in
        archetype: auth
        job: The librarian signs in with a name and a password.
        offers:
        - use-case/lending.list-loans
        states:
        - name: loading
          shows: The form shows as placeholders while the session loads.
        """;

    const string ScreenYaml = """
        type: screen
        id: screen/library-app.loans
        title: Loans
        route: /loans
        archetype: list
        job: The librarian scans the loans for one copy, opens it, or starts a new loan.
        offers:
        - use-case/lending.list-loans
        states:
        - name: loading
          shows: The rows show as placeholders while the list loads.
        """;

    const string CustomScreenYaml = """
        type: screen
        id: screen/library-app.reading-room
        title: Reading Room
        route: /reading-room
        archetype: custom
        job: The reader chooses a seat on the map and confirms the booking.
        offers:
        - use-case/lending.list-loans
        states:
        - name: loading
          shows: The seat map shows as placeholders while the seats load.
        """;
}
