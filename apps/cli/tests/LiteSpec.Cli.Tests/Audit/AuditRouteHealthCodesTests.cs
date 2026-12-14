using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Audit;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Audit;

/// <summary>
///     Proves each route-health code in a real browser. The failing fixture page reports the code
///     and the passing fixture page does not. The expected values come from the 8.2 table of the
///     UI composition plan: the 12 px text floor, the 24 px and 44 px phone target minimums, the
///     spacing roles, and one command zone.
/// </summary>
/// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
public sealed class AuditRouteHealthCodesTests : IClassFixture<AuditRouteHealthCodesTests.RouteHealthBrowserFixture>
{
    /// <summary>The page head: the spacing base the roles resolve from, and a phone viewport.</summary>
    const string Head = "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><title>Fixture</title><style>:root{--spacing:4px;--spacing-tight:calc(var(--spacing)*2);--spacing-group:calc(var(--spacing)*3);--spacing-section:calc(var(--spacing)*6);--spacing-page:calc(var(--spacing)*4);--primary:rgb(20,40,200)}</style></head><body><main><h1>Fixture</h1>";

    /// <summary>The page tail.</summary>
    const string Tail = "</main></body></html>";

    /// <summary>The fixture body pair for each code: the body that reports it, and the body that does not.</summary>
    static readonly IReadOnlyDictionary<string, (string Fail, string Pass, string[] Offers)> Fixtures =
        new Dictionary<string, (string Fail, string Pass, string[] Offers)>(StringComparer.Ordinal)
        {
            ["text-too-small"] = (
                "<p style=\"font-size:11px\">Due soon</p>",
                "<p style=\"font-size:12px\">Due soon</p>",
                []),
            ["target-too-small"] = (
                "<button style=\"box-sizing:border-box;width:40px;height:40px;padding:0\">Save</button>",
                "<button style=\"box-sizing:border-box;width:44px;height:44px;padding:0\">Save</button>",
                []),
            ["frame-left-edge-drift"] = (
                "<div data-region=\"content\" style=\"margin-left:8px\"><p>Body</p></div>",
                "<div data-region=\"content\"><p>Body</p></div>",
                []),
            ["command-missing"] = (
                "<div data-region=\"content\"><button data-command=\"use-case/spending.approve-expense\">Approve</button></div>",
                "<div data-region=\"content\"><button data-command=\"use-case/spending.submit-expense\">Submit</button></div>",
                ["use-case/spending.submit-expense"]),
            ["spacing-off-scale"] = (
                "<div data-region=\"stack\" style=\"display:flex;gap:5px\"><span>A</span><span>B</span></div>",
                "<div data-region=\"stack\" style=\"display:flex;gap:12px\"><span>A</span><span>B</span></div>",
                []),
            ["chrome-doubled"] = (
                "<section data-region=\"section\" style=\"border:1px solid #888;background:#fff\"><div data-region=\"card\" style=\"border:1px solid #888;background:#fff\"><p>A</p></div></section>",
                "<section data-region=\"section\" style=\"border:1px solid #888;background:#fff\"><div data-region=\"content\"><p>A</p></div></section>",
                []),
            ["fact-repeated"] = (
                "<div data-region=\"header\"><p>Total 1,250.00</p></div><div data-region=\"facts\"><p>Total 1,250.00</p></div>",
                "<div data-region=\"header\"><p>Expense</p></div><div data-region=\"facts\"><p>Total 1,250.00</p></div>",
                []),
            ["primary-action-count"] = (
                "<div data-region=\"header\"><button data-slot=\"button\" style=\"background:var(--primary)\">Save</button><button data-slot=\"button\" style=\"background:var(--primary)\">Send</button></div>",
                "<div data-region=\"header\"><button data-slot=\"button\" style=\"background:var(--primary)\">Save</button><button data-slot=\"button\" style=\"background:transparent\">Cancel</button></div>",
                []),
            ["command-zone"] = (
                "<div data-region=\"header\"><button data-command=\"use-case/spending.approve-expense\">Approve</button></div><div data-region=\"facts\"><button data-command=\"use-case/spending.refuse-expense\">Refuse</button></div>",
                "<div data-region=\"header\"><button data-command=\"use-case/spending.approve-expense\">Approve</button><button data-command=\"use-case/spending.refuse-expense\">Refuse</button></div>",
                []),
            ["card-row-height"] = (
                "<div data-region=\"grid\" style=\"display:grid;grid-template-columns:1fr 1fr;align-items:start\"><div data-slot=\"card\" style=\"height:80px\">A</div><div data-slot=\"card\" style=\"height:120px\">B</div></div>",
                "<div data-region=\"grid\" style=\"display:grid;grid-template-columns:1fr 1fr;align-items:start\"><div data-slot=\"card\" style=\"height:100px\">A</div><div data-slot=\"card\" style=\"height:100px\">B</div></div>",
                []),
        };

    readonly RouteHealthBrowserFixture fixture;

    /// <summary>Initializes a new instance of the <see cref="AuditRouteHealthCodesTests"/> class.</summary>
    /// <param name="fixture">The shared fixture holding the single browser run over every fixture route.</param>
    public AuditRouteHealthCodesTests(RouteHealthBrowserFixture fixture) => this.fixture = fixture;

    /// <summary>The fixture page reports its code at the failing body and not at the passing body, in a real browser.</summary>
    /// <param name="code">The route-health code the fixture pair proves.</param>
    [Theory(DisplayName = "route-health fixture pair proves the code in a real browser")]
    [InlineData("text-too-small")]
    [InlineData("target-too-small")]
    [InlineData("frame-left-edge-drift")]
    [InlineData("command-missing")]
    [InlineData("spacing-off-scale")]
    [InlineData("chrome-doubled")]
    [InlineData("fact-repeated")]
    [InlineData("primary-action-count")]
    [InlineData("command-zone")]
    [InlineData("card-row-height")]
    public void FixturePairProvesTheCodeInABrowser(string code)
    {
        var run = fixture.Run;

        Assert.True(run is not null, "No browser is available for the route-health fixtures.");
        Assert.Contains(run!.Raw, finding => finding.Route == $"/fail-{code}" && finding.Code == code);
        Assert.DoesNotContain(run.Raw, finding => finding.Route == $"/pass-{code}" && finding.Code == code);
    }

    /// <summary>The options of the shared fixture run: one phone width, the authenticated pass and no axe sensor.</summary>
    /// <param name="baseUrl">The fixture server address.</param>
    /// <param name="outDir">The report folder.</param>
    /// <param name="concurrency">How many pages the browser run audits at once.</param>
    /// <returns>The audit options.</returns>
    static AuditOptions StateOptions(string baseUrl, string outDir, int concurrency) =>
        new(
            baseUrl,
            null,
            [390],
            ["light"],
            null,
            outDir,
            "blocking",
            null,
            null,
            ["authenticated"],
            null,
            null,
            new JsonObject { ["levels"] = new JsonObject { ["axeCore"] = "off" } },
            Concurrency: concurrency);

    /// <summary>A declared state the page does not draw is reported, and a page that draws it is not.</summary>
    [Fact(DisplayName = "state-missing reports a declared state the page does not draw")]
    public void StateMissingReportsAnUndrawnState()
    {
        var run = fixture.Run;

        Assert.True(run is not null, "No browser is available for the route-health fixtures.");
        Assert.Contains(run!.Raw, finding => finding.Route == "/state-fail" && finding.Code == "state-missing");
        Assert.DoesNotContain(run.Raw, finding => finding.Route == "/state-pass" && finding.Code == "state-missing");
    }

    /// <summary>A page that marks no state is reported as not evaluated, never as passed and never as failed.</summary>
    [Fact(DisplayName = "state-missing notes a page that marks no state")]
    public void StateMissingNotesAPageWithoutMarkers()
    {
        var run = fixture.Run;

        Assert.True(run is not null, "No browser is available for the route-health fixtures.");
        Assert.DoesNotContain(run!.Raw, finding => finding.Route == "/state-plain" && finding.Code == "state-missing");
        Assert.Contains(run.Notes ?? [], note => note.Contains("fixture/state-plain", StringComparison.Ordinal) && note.Contains("data-state", StringComparison.Ordinal));
    }

    /// <summary>A page that offers commands and marks none is reported as not evaluated for them.</summary>
    [Fact(DisplayName = "command-missing notes a page that marks no command")]
    public void CommandMissingNotesAPageWithoutMarkers()
    {
        var run = fixture.Run;

        Assert.True(run is not null, "No browser is available for the route-health fixtures.");
        Assert.DoesNotContain(run!.Raw, finding => finding.Route == "/command-plain" && finding.Code == "command-missing");
        Assert.Contains(run.Notes ?? [], note => note.Contains("data-command", StringComparison.Ordinal));
    }

    /// <summary>Reads the embedded audit script text.</summary>
    /// <returns>The script text.</returns>
    static string ReadScript()
    {
        using var stream = typeof(AuditCommand).Assembly.GetManifestResourceStream("LiteSpec.Audit.audit.js");
        Assert.NotNull(stream);
        using var reader = new StreamReader(stream!, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    /// <summary>One shared browser run over every route-health fixture page, started once for the whole class.</summary>
    public sealed class RouteHealthBrowserFixture : IAsyncLifetime
    {
        FixtureServer? server;
        TempFolder? temp;

        /// <summary>Gets the one browser run over every fixture route, or null when no browser is available.</summary>
        internal AuditBrowser.Run? Run { get; private set; }

        /// <summary>Starts the shared server and runs the browser once over every fixture route.</summary>
        /// <returns>A task that completes when the single browser run has finished.</returns>
        public async ValueTask InitializeAsync()
        {
            var pages = new Dictionary<string, string>(StringComparer.Ordinal);
            var routes = new List<AuditRoute>();

            foreach (var (code, pair) in Fixtures)
            {
                pages[$"/fail-{code}"] = Head + pair.Fail + Tail;
                pages[$"/pass-{code}"] = Head + pair.Pass + Tail;
                routes.Add(new AuditRoute($"/fail-{code}", $"fixture/fail-{code}", pair.Offers));
                routes.Add(new AuditRoute($"/pass-{code}", $"fixture/pass-{code}", pair.Offers));
            }

            pages["/state-fail"] = Head + "<div data-state=\"ready\"><p>Body</p></div>" + Tail;
            pages["/state-pass"] = Head + "<div data-state=\"ready\"><p>Body</p></div>" + Tail;
            pages["/state-pass?litespec-state=empty"] = Head + "<div data-state=\"empty\"><p>Nothing here</p></div>" + Tail;
            pages["/state-plain"] = Head + "<p>Body</p>" + Tail;
            pages["/command-plain"] = Head + "<div data-region=\"content\"><p>Body</p></div>" + Tail;
            routes.Add(new AuditRoute("/state-fail", "fixture/state-fail", null, ["empty"]));
            routes.Add(new AuditRoute("/state-pass", "fixture/state-pass", null, ["empty"]));
            routes.Add(new AuditRoute("/state-plain", "fixture/state-plain", null, ["empty"]));
            routes.Add(new AuditRoute("/command-plain", "fixture/command-plain", ["use-case/spending.submit-expense"]));

            // The authenticated pass keeps command-missing from reading the page as anonymous. The axe
            // sensor is off so the run needs no consumer node_modules.
            temp = TestCli.Temp("route-health-shared");
            var outDir = Path.Combine(temp.Path, "out");
            Directory.CreateDirectory(outDir);
            server = FixtureServer.Start(pages);

            try
            {
                var options = StateOptions(server.BaseUrl, outDir, Math.Min(4, Environment.ProcessorCount));
                Run = await AuditBrowser.RunAsync(options, routes, ReadScript(), outDir).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is InvalidOperationException or TimeoutException or TaskCanceledException or OperationCanceledException or HttpRequestException or WebSocketException or IOException or UnauthorizedAccessException)
            {
                server?.Dispose();
                temp?.Dispose();
                server = null;
                temp = null;
                throw;
            }
        }

        /// <summary>Stops the shared server and deletes the shared temporary folder.</summary>
        /// <returns>A task that completes when the fixture has been disposed.</returns>
        public ValueTask DisposeAsync()
        {
            server?.Dispose();
            temp?.Dispose();
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>A loopback HTTP server that serves the fixture pages from memory.</summary>
    sealed class FixtureServer : IDisposable
    {
        readonly HttpListener listener;
        readonly IReadOnlyDictionary<string, string> pages;

        FixtureServer(HttpListener listener, IReadOnlyDictionary<string, string> pages, string baseUrl)
        {
            this.listener = listener;
            this.pages = pages;
            BaseUrl = baseUrl;
        }

        /// <summary>Gets the base address the fixture pages are served from.</summary>
        public string BaseUrl { get; }

        /// <summary>Starts the server on a free loopback port.</summary>
        /// <param name="pages">The page bodies by path.</param>
        /// <returns>The running server.</returns>
        public static FixtureServer Start(IReadOnlyDictionary<string, string> pages)
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();

            var listener = new HttpListener();
            listener.Prefixes.Add($"http://localhost:{port}/");
            listener.Start();
            var server = new FixtureServer(listener, pages, $"http://localhost:{port}");
            _ = Task.Run(server.Serve);
            return server;
        }

        /// <summary>Answers requests until the listener closes.</summary>
        /// <returns>A task that completes when the listener stops.</returns>
        async Task Serve()
        {
            while (listener.IsListening)
            {
                HttpListenerContext context;

                try
                {
                    context = await listener.GetContextAsync().ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException or InvalidOperationException)
                {
                    return;
                }

                var path = context.Request.Url?.AbsolutePath ?? "/";
                var withQuery = path + (context.Request.Url?.Query ?? string.Empty);
                var found = pages.TryGetValue(withQuery, out var html) || pages.TryGetValue(path, out html);
                var body = Encoding.UTF8.GetBytes(found ? html! : "Not found");
                context.Response.StatusCode = found ? 200 : 404;
                context.Response.ContentType = "text/html; charset=utf-8";
                context.Response.ContentLength64 = body.Length;
                await context.Response.OutputStream.WriteAsync(body).ConfigureAwait(false);
                context.Response.Close();
            }
        }

        /// <summary>Stops the listener.</summary>
        public void Dispose() => listener.Close();
    }
}
