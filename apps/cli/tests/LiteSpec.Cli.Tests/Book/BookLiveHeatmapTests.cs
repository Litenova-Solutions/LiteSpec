using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Book;
using LiteSpec.Cli.Book.Details;
using LiteSpec.Cli.Book.Lexicon;
using LiteSpec.Cli.Book.Live;
using LiteSpec.Cli.Book.Outline;
using LiteSpec.Cli.Book.Output;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Links;
using LiteSpec.Cli.Serve;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Book;

/// <summary>
///     Proves schema-driven <see cref="BookEdges"/>, facet and proof-plane badges,
///     <see cref="BookTraceabilityHeatmap"/>, and unified <see cref="WarmSnapshotService"/>
///     SSE freshness deltas in <see cref="BookLive"/> and <see cref="BookLiveServer"/>.
/// </summary>
public sealed class BookLiveHeatmapTests
{
    /// <summary>Schema-driven OutEdges ignores record-id strings inside prose fields while keeping declared schema link edges.</summary>
    [Fact]
    public void OutEdgesIsSchemaDrivenAndIgnoresProseRecordIds()
    {
        var model = BookStores.WithIntentCoverage(new JsonObject
        {
            ["records"] = new JsonArray(
                new JsonObject
                {
                    ["type"] = "requirement",
                    ["id"] = "requirement/borrowing.max-wait",
                    ["title"] = "Max wait",
                    ["status"] = "approved",
                    ["effectiveStatus"] = "approved",
                    ["file"] = ".litespec/intent/requirements/max-wait.yaml",
                    ["line"] = 1,
                    ["fields"] = new JsonObject
                    {
                        ["statement"] = "Must complete before use-case/lending.return-copy runs.",
                    },
                    ["links"] = new JsonObject(),
                },
                new JsonObject
                {
                    ["type"] = "use-case",
                    ["id"] = "use-case/lending.borrow-copy",
                    ["title"] = "Borrow copy",
                    ["status"] = "approved",
                    ["effectiveStatus"] = "approved",
                    ["file"] = ".litespec/behavior/borrow-copy.yaml",
                    ["line"] = 1,
                    ["fields"] = new JsonObject
                    {
                        ["summary"] = "Mentions use-case/lending.return-copy in prose only.",
                        ["notes"] = "Also mentions requirement/borrowing.max-wait in notes.",
                        ["fulfills"] = new JsonArray("requirement/borrowing.max-wait"),
                    },
                    ["links"] = new JsonObject(),
                },
                new JsonObject
                {
                    ["type"] = "use-case",
                    ["id"] = "use-case/lending.return-copy",
                    ["title"] = "Return copy",
                    ["status"] = "approved",
                    ["effectiveStatus"] = "approved",
                    ["file"] = ".litespec/behavior/return-copy.yaml",
                    ["line"] = 1,
                    ["fields"] = new JsonObject(),
                    ["links"] = new JsonObject(),
                }),
            ["code"] = EmptyCode(),
            ["links"] = EmptyLinks(),
            ["status"] = new JsonObject(),
            ["requirementStatus"] = new JsonObject(),
            ["reachableStates"] = new JsonObject(),
            ["stale"] = new JsonArray(),
            ["tests"] = new JsonArray(),
            ["browserTests"] = new JsonArray(),
            ["screens"] = new JsonArray(),
            ["exercisedSteps"] = new JsonArray(),
            ["findings"] = new JsonArray(),
            ["covered"] = new JsonArray(),
            ["testRun"] = null,
        });

        var details = BookRecordDetails.Build(model, BookOutline.Build(model));
        var borrowOut = details["use-case/lending.borrow-copy"]["out"]!.AsArray().OfType<JsonObject>().ToList();
        var reqOut = details["requirement/borrowing.max-wait"]["out"]!.AsArray().OfType<JsonObject>().ToList();

        Assert.Single(borrowOut);
        Assert.Equal("requirement/borrowing.max-wait", borrowOut[0]["id"]!.GetValue<string>());
        Assert.Equal("use-case.fulfills", borrowOut[0]["key"]!.GetValue<string>());
        Assert.DoesNotContain(borrowOut, edge => edge["id"]!.GetValue<string>() == "use-case/lending.return-copy");
        Assert.Empty(reqOut);
    }

    /// <summary>Record details carry facetBadges, proofPlanes, and enriched edge metadata from implements and proves marks.</summary>
    [Fact]
    public void RecordDetailsCarryFacetAndProofPlaneBadges()
    {
        var model = BookStores.WithIntentCoverage(new JsonObject
        {
            ["records"] = new JsonArray(
                new JsonObject
                {
                    ["type"] = "use-case",
                    ["id"] = "use-case/lending.borrow-copy",
                    ["title"] = "Borrow copy",
                    ["status"] = "approved",
                    ["effectiveStatus"] = "approved",
                    ["file"] = ".litespec/behavior/borrow-copy.yaml",
                    ["line"] = 1,
                    ["fields"] = new JsonObject
                    {
                        ["via"] = new JsonArray("entry-point/library-app"),
                    },
                    ["links"] = new JsonObject(),
                },
                new JsonObject
                {
                    ["type"] = "scenario",
                    ["id"] = "scenario/borrow-copy.succeeds",
                    ["title"] = "Succeeds",
                    ["status"] = "approved",
                    ["effectiveStatus"] = "approved",
                    ["file"] = ".litespec/behavior/borrow-copy.yaml",
                    ["line"] = 10,
                    ["fields"] = new JsonObject
                    {
                        ["given"] = "Available copy",
                        ["when"] = "Member borrows",
                        ["then"] = "Loan active",
                    },
                    ["links"] = new JsonObject(),
                }),
            ["code"] = EmptyCode(),
            ["links"] = new JsonObject
            {
                ["implements"] = new JsonArray(
                    new JsonObject
                    {
                        ["path"] = "apps/web/src/lib/modules/lending/borrow.ts",
                        ["to"] = "use-case/lending.borrow-copy",
                        ["kind"] = "frontend-part",
                        ["facet"] = "mutation",
                    },
                    new JsonObject
                    {
                        ["path"] = "apps/web/src/lib/modules/lending/borrowForm.ts",
                        ["to"] = "use-case/lending.borrow-copy",
                        ["kind"] = "frontend-part",
                        ["facet"] = "form",
                    }),
                ["calls"] = new JsonArray(),
                ["proves"] = new JsonArray(
                    new JsonObject
                    {
                        ["scenario"] = "Library.Tests.BorrowHttpTests.Succeeds",
                        ["claim"] = "scenario/borrow-copy.succeeds",
                        ["confirmed"] = true,
                        ["passing"] = true,
                        ["indirect"] = false,
                        ["plane"] = "http",
                    },
                    new JsonObject
                    {
                        ["scenario"] = "Library.Tests.BorrowDomainTests.Succeeds",
                        ["claim"] = "scenario/borrow-copy.succeeds",
                        ["confirmed"] = true,
                        ["passing"] = true,
                        ["indirect"] = false,
                        ["plane"] = "domain",
                    }),
                ["follows"] = new JsonArray(),
            },
            ["status"] = new JsonObject(),
            ["requirementStatus"] = new JsonObject(),
            ["reachableStates"] = new JsonObject(),
            ["stale"] = new JsonArray(),
            ["tests"] = new JsonArray(),
            ["browserTests"] = new JsonArray(),
            ["screens"] = new JsonArray(),
            ["exercisedSteps"] = new JsonArray(),
            ["findings"] = new JsonArray(),
            ["covered"] = new JsonArray(),
            ["testRun"] = new JsonObject { ["passed"] = 2, ["failed"] = 0, ["total"] = 2 },
        });

        var details = BookRecordDetails.Build(model, BookOutline.Build(model));
        var uc = details["use-case/lending.borrow-copy"];
        var scenario = details["scenario/borrow-copy.succeeds"];

        var facets = uc["facetBadges"]!.AsArray().Select(n => n!.GetValue<string>()).ToList();
        Assert.Equal(["form", "mutation"], facets);

        var planes = scenario["proofPlanes"]!.AsArray().Select(n => n!.GetValue<string>()).ToList();
        Assert.Equal(["domain", "http"], planes);
        Assert.Equal("http", scenario["proof"]!["plane"]!.GetValue<string>());

        var inEdges = scenario["in"]!.AsArray().OfType<JsonObject>().ToList();
        Assert.Contains(inEdges, e => e["key"]!.GetValue<string>() == "proves" && e["plane"]?.GetValue<string>() == "http");

        var ucInEdges = uc["in"]!.AsArray().OfType<JsonObject>().ToList();
        Assert.Contains(ucInEdges, e => e["key"]!.GetValue<string>() == "implements" && e["facet"]?.GetValue<string>() == "mutation");
    }

    /// <summary>BookTraceabilityHeatmap builds all ten columns and BookShards emits data/heatmap.js and heatmap.html.</summary>
    [Fact]
    public void HeatmapBuildsTenColumnsAndShardsUnderCap()
    {
        using var prepared = ModelFixture.Prepare("small");
        using var temp = TestCli.Temp("book-heatmap");
        var result = TestCli.Run("book", "--root", prepared.Path, "--out", temp.Path);
        Assert.Equal(0, result.Status);

        var heatmapPath = Path.Combine(temp.Path, "data", "heatmap.js");
        Assert.True(File.Exists(heatmapPath), "data/heatmap.js was not written.");
        Assert.True(File.Exists(Path.Combine(temp.Path, "heatmap.html")), "heatmap.html was not written.");
        Assert.True(new FileInfo(heatmapPath).Length <= BookShards.PackCapBytes);

        var text = File.ReadAllText(heatmapPath);
        var prefix = "BookData.put(\"heatmap\", ";
        Assert.StartsWith(prefix, text, StringComparison.Ordinal);
        var heatmap = JsonNode.Parse(text[prefix.Length..^3])!.AsObject();
        var columns = heatmap["columns"]!.AsArray().Select(n => n!.GetValue<string>()).ToList();
        Assert.Equal(
            ["Spec", "Domain", "Persistence", "HTTP", "OpenAPI", "UI Hook", "Refusal", "Permission", "Proof Plane", "Freshness"],
            columns);

        var rows = heatmap["rows"]!.AsArray().OfType<JsonObject>().ToList();
        Assert.NotEmpty(rows);
        var borrowRow = Assert.Single(rows, r => r["id"]!.GetValue<string>() == "use-case/lending.borrow-copy");
        Assert.NotNull(borrowRow["cells"]!["HTTP"]);
        Assert.NotNull(borrowRow["cells"]!["Freshness"]);

        var html = File.ReadAllText(Path.Combine(temp.Path, "heatmap.html"));
        foreach (var col in columns)
        {
            Assert.Contains($"<th>{col}</th>", html, StringComparison.Ordinal);
        }

        Assert.Contains("new EventSource('events')", html, StringComparison.Ordinal);
    }

    /// <summary>WarmSnapshotService shares one model between ServeModel and BookLive and publishes per-record SSE freshness deltas.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task SharedWarmSnapshotUnifiesServeModelAndBookLiveSseDeltas()
    {
        using var prepared = ModelFixture.Prepare("small");
        var config = ConsumerConfig.Load(prepared.Path);
        var lexicon = BookLexicon.Load(TestCli.Repository);
        var first = BookBuild.Run(config, lexicon, BookBuild.LiveLinks);

        using var sharedService = new WarmSnapshotService(config, settleMs: 10, includeTestResults: false, deferInitialBuild: false);
        using var serveModel = new ServeModel(sharedService, ownsService: false);
        using var live = new BookLive(sharedService, lexicon, BookBuild.LiveLinks);
        live.Start(first, config);

        // ServeModel and BookLive share the exact same WarmSnapshotService instance.
        Assert.Same(sharedService, serveModel.Service);
        Assert.Same(sharedService, live.SnapshotService);

        var events = live.Subscribe();

        // Edit a record on disk and trigger rebuild through BookLive -> WarmSnapshotService.
        var borrowFile = Path.Combine(prepared.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");
        File.WriteAllText(borrowFile, File.ReadAllText(borrowFile).Replace("title: Borrow copy", "title: Borrow copy live", StringComparison.Ordinal));

        live.Rebuild();

        // Both ServeModel and BookLive immediately reflect the updated model from the single shared rebuild.
        Assert.Equal("Borrow copy live", serveModel.Model.ById["use-case/lending.borrow-copy"].Title);
        Assert.Contains(
            live.CurrentHeatmapJson()["rows"]!.AsArray().OfType<JsonObject>(),
            row => row["id"]!.GetValue<string>() == "use-case/lending.borrow-copy"
                && row["title"]!.GetValue<string>() == "Borrow copy live");

        // Verify SSE event sequence: building -> freshness (per-record delta) -> built.
        var received = new List<BookLiveEvent>();
        while (events.Reader.TryRead(out var evt))
        {
            received.Add(evt);
        }

        Assert.Contains(received, e => e.Name == "building");
        var freshnessEvent = Assert.Single(received, e => e.Name == "freshness");
        var deltaJson = Assert.IsType<JsonObject>(JsonNode.Parse(freshnessEvent.Data));
        var changes = Assert.IsType<JsonArray>(deltaJson["changes"]).OfType<JsonObject>().ToList();
        Assert.Contains(changes, c => c["id"]!.GetValue<string>() == "use-case/lending.borrow-copy" && c["change"]!.GetValue<string>() == "updated");
        Assert.Contains(received, e => e.Name == "built");

        // Also test BookLiveServer HTTP endpoints: /heatmap and /heatmap.json.
        var port = FreePort();
        using var cts = new CancellationTokenSource();
        using var consoleOut = new StringWriter();
        var serverTask = BookLiveServer.ServeAsync(port, live, consoleOut, cts.Token);

        try
        {
            using var client = new HttpClient();
            var jsonResponse = await client.GetStringAsync($"http://localhost:{port}/heatmap.json", TestContext.Current.CancellationToken);
            var liveHeatmap = Assert.IsType<JsonObject>(JsonNode.Parse(jsonResponse));
            Assert.Equal(10, Assert.IsType<JsonArray>(liveHeatmap["columns"]).Count);

            var htmlResponse = await client.GetStringAsync($"http://localhost:{port}/heatmap", TestContext.Current.CancellationToken);
            Assert.Contains("Live Traceability Heatmap", htmlResponse, StringComparison.Ordinal);
            Assert.Contains("Borrow copy", htmlResponse, StringComparison.Ordinal);

            // Also verify the /events SSE HTTP stream delivers building, freshness, and built events live.
            using var sseRequest = new HttpRequestMessage(HttpMethod.Get, $"http://localhost:{port}/events");
            using var sseResponse = await client.SendAsync(sseRequest, HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);
            sseResponse.EnsureSuccessStatusCode();
            Assert.Equal("text/event-stream", sseResponse.Content.Headers.ContentType?.MediaType);

            await using var sseStream = await sseResponse.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken);
            using var reader = new StreamReader(sseStream);

            File.WriteAllText(borrowFile, File.ReadAllText(borrowFile).Replace("title: Borrow copy live", "title: Borrow copy sse", StringComparison.Ordinal));
            live.Rebuild();

            var seenEvents = new List<string>();
            var freshnessPayload = "";
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(10));

            while (!seenEvents.Contains("built"))
            {
                var line = await reader.ReadLineAsync(timeoutCts.Token);

                if (line is null)
                {
                    break;
                }

                if (line.StartsWith("event: ", StringComparison.Ordinal))
                {
                    var name = line["event: ".Length..];
                    seenEvents.Add(name);
                    var dataLine = await reader.ReadLineAsync(timeoutCts.Token);

                    if (name == "freshness" && dataLine is not null && dataLine.StartsWith("data: ", StringComparison.Ordinal))
                    {
                        freshnessPayload = dataLine["data: ".Length..];
                    }
                }
            }

            Assert.Contains("building", seenEvents);
            Assert.Contains("freshness", seenEvents);
            Assert.Contains("built", seenEvents);
            Assert.Contains("use-case/lending.borrow-copy", freshnessPayload, StringComparison.Ordinal);
        }
        finally
        {
            await cts.CancelAsync();
            await serverTask;
        }
    }

    /// <summary>BuildFromDetails preserves Spec, OpenAPI, Refusal, and Permission states, and BookLive cleans stale overflow shards on rebuild.</summary>
    [Fact]
    public void BuildFromDetailsPreservesDimensionCellsAndSiteCleanupRemovesStaleShards()
    {
        var details = new Dictionary<string, JsonObject>(StringComparer.Ordinal)
        {
            ["use-case/lending.borrow-copy"] = new JsonObject
            {
                ["type"] = "use-case",
                ["title"] = "Borrow copy",
                ["module"] = "lending",
                ["status"] = "approved",
                ["facetBadges"] = new JsonArray("refusal-handler"),
                ["proofPlanes"] = new JsonArray("domain", "http"),
                ["impl"] = new JsonArray(
                    new JsonObject { ["kind"] = "handler" },
                    new JsonObject { ["kind"] = "endpoint" },
                    new JsonObject { ["kind"] = "pipeline-definition" }),
                ["fields"] = new JsonObject
                {
                    ["via"] = new JsonArray("entry-point/library-app"),
                    ["http"] = new JsonObject { ["method"] = "POST", ["route"] = "/api/lending/borrow-copy" },
                    ["access"] = new JsonObject { ["grant"] = "permission/borrow-copy" },
                    ["results"] = new JsonArray(new JsonObject { ["outcome"] = "refusal", ["refusal"] = "refusal/lending.copy-not-available" }),
                },
                ["findings"] = new JsonArray(),
                ["proof"] = new JsonObject { ["state"] = "passing", ["status"] = "fresh" },
            },
            ["rule/loan.has-one-borrower"] = new JsonObject
            {
                ["type"] = "rule",
                ["title"] = "Has one borrower",
                ["module"] = "lending",
                ["status"] = "draft",
                ["impl"] = new JsonArray(),
                ["fields"] = new JsonObject { ["refusal"] = "refusal/lending.copy-not-available" },
                ["findings"] = new JsonArray(),
            },
            ["screen/library.borrow"] = new JsonObject
            {
                ["type"] = "screen",
                ["title"] = "Borrow",
                ["module"] = "lending",
                ["facetBadges"] = new JsonArray("permission-gate"),
                ["impl"] = new JsonArray(new JsonObject { ["kind"] = "route" }),
                ["fields"] = new JsonObject { ["permissions"] = new JsonArray("permission/borrow-copy") },
                ["findings"] = new JsonArray(),
            },
        };

        var heatmap = BookTraceabilityHeatmap.BuildFromDetails(details);
        var rows = heatmap["rows"]!.AsArray().OfType<JsonObject>().ToDictionary(r => r["id"]!.GetValue<string>(), StringComparer.Ordinal);

        var ucCells = rows["use-case/lending.borrow-copy"]["cells"]!.AsObject();
        Assert.Equal("ok", ucCells["Spec"]!["state"]!.GetValue<string>());
        Assert.Equal("ok", ucCells["OpenAPI"]!["state"]!.GetValue<string>());
        Assert.Equal("POST /api/lending/borrow-copy", ucCells["OpenAPI"]!["label"]!.GetValue<string>());
        Assert.Equal("ok", ucCells["Refusal"]!["state"]!.GetValue<string>());
        Assert.Equal("ok", ucCells["Permission"]!["state"]!.GetValue<string>());

        var ruleCells = rows["rule/loan.has-one-borrower"]["cells"]!.AsObject();
        Assert.Equal("partial", ruleCells["Spec"]!["state"]!.GetValue<string>());
        Assert.Equal("missing", ruleCells["Refusal"]!["state"]!.GetValue<string>());

        var screenCells = rows["screen/library.borrow"]["cells"]!.AsObject();
        Assert.Equal("ok", screenCells["Permission"]!["state"]!.GetValue<string>());

        // BookSite.Without cleans stale data/heatmap-*.js shards cleanly.
        var site = new BookSite(
        [
            BookFile.Of("data/heatmap.js", "BookData.put(\"heatmap\", {});"u8.ToArray()),
            BookFile.Of("data/heatmap-001.js", "BookData.put(\"heatmap-001\", []);"u8.ToArray()),
            BookFile.Of("data/records-000.js", "BookData.put(\"records-000\", {});"u8.ToArray()),
        ]);
        var cleaned = site.Without(f => f.Path == "data/heatmap.js" || f.Path.StartsWith("data/heatmap-", StringComparison.Ordinal))
            .WithReplacedOrAdded([BookFile.Of("data/heatmap.js", "BookData.put(\"heatmap\", {});"u8.ToArray())]);
        Assert.True(cleaned.TryGet("data/heatmap.js", out _));
        Assert.False(cleaned.TryGet("data/heatmap-001.js", out _));
        Assert.True(cleaned.TryGet("data/records-000.js", out _));
    }

    static JsonObject EmptyCode() => new()
    {
        ["handlers"] = new JsonArray(),
        ["endpoints"] = new JsonArray(),
        ["aggregateMethods"] = new JsonArray(),
        ["automations"] = new JsonArray(),
        ["reactions"] = new JsonArray(),
        ["jobs"] = new JsonArray(),
    };

    static JsonObject EmptyLinks() => new()
    {
        ["implements"] = new JsonArray(),
        ["calls"] = new JsonArray(),
        ["proves"] = new JsonArray(),
        ["follows"] = new JsonArray(),
    };

    /// <summary>Finds an available ephemeral TCP port on loopback.</summary>
    /// <returns>An available port number.</returns>
    static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
