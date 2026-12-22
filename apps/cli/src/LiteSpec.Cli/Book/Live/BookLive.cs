using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using LiteSpec.Cli.Book;
using LiteSpec.Cli.Book.Details;
using LiteSpec.Cli.Book.Lexicon;
using LiteSpec.Cli.Book.Output;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Serve;
using LiteSpec.CommandLine;

namespace LiteSpec.Cli.Book.Live;

/// <summary>
///     The live book: the last good build in memory, rebuilt through the shared
///     <see cref="WarmSnapshotService"/> when watched files settle, and streaming
///     per-record freshness deltas alongside build notifications over SSE. A failed
///     build keeps the last good book and reports its error; nothing is written to disk.
/// </summary>
/// <follows>litespec/core/model#organize-the-book-by-the-record-layers</follows>
sealed class BookLive : IDisposable
{
    /// <summary>The quiet time after the last edit before a rebuild starts, in milliseconds.</summary>
    const int SettleMs = 500;

    /// <summary>The UTF-8 encoding without a byte order mark.</summary>
    static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

    /// <summary>The consumer root the book follows.</summary>
    readonly string root;

    /// <summary>The book lexicon read from the carried release, which does not change while the book serves.</summary>
    readonly BookLexicon lexicon;

    /// <summary>The source link template, or null for no source links.</summary>
    readonly string? linksTemplate;

    /// <summary>Guards the current build, heatmap, subscribers, service reference, and last status.</summary>
    readonly object gate = new();

    /// <summary>The open pages' channels, each receiving every notification.</summary>
    readonly List<Channel<BookLiveEvent>> subscribers = [];

    /// <summary>The shared warm snapshot service, either injected or created on <see cref="Start"/>.</summary>
    WarmSnapshotService? snapshotService;

    /// <summary>Whether this instance owns and disposes <see cref="snapshotService"/>.</summary>
    readonly bool ownsService;

    /// <summary>The last status a new page must hear about: building or failed, or null after a good build.</summary>
    BookLiveEvent? status;

    /// <summary>The last good build, which the server answers from.</summary>
    BookSiteBuild? current;

    /// <summary>The latest Live Traceability Heatmap JSON object.</summary>
    JsonObject? currentHeatmap;

    /// <summary>Whether the book was disposed.</summary>
    bool disposed;

    /// <summary>Initializes a new instance of the <see cref="BookLive" /> class over one consumer.</summary>
    /// <param name="root">The absolute consumer root.</param>
    /// <param name="lexicon">The book lexicon read from the carried release.</param>
    /// <param name="linksTemplate">The source link template, or null for no source links.</param>
    public BookLive(string root, BookLexicon lexicon, string? linksTemplate)
    {
        this.root = root;
        this.lexicon = lexicon;
        this.linksTemplate = linksTemplate;
        ownsService = true;
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="BookLive" /> class sharing an existing
    ///     <see cref="WarmSnapshotService"/> with <see cref="ServeModel"/>.
    /// </summary>
    /// <param name="sharedService">The shared warm snapshot service.</param>
    /// <param name="lexicon">The book lexicon read from the carried release.</param>
    /// <param name="linksTemplate">The source link template, or null for no source links.</param>
    internal BookLive(WarmSnapshotService sharedService, BookLexicon lexicon, string? linksTemplate)
    {
        root = sharedService.Config.Root;
        this.lexicon = lexicon;
        this.linksTemplate = linksTemplate;
        snapshotService = sharedService;
        ownsService = false;
    }

    /// <summary>Gets the last good build; the server answers every request from it.</summary>
    public BookSiteBuild Current
    {
        get
        {
            lock (gate)
            {
                return current ?? throw new InvalidOperationException("The live book has no build yet.");
            }
        }
    }

    /// <summary>Gets the shared warm snapshot service once started.</summary>
    internal WarmSnapshotService? SnapshotService
    {
        get
        {
            lock (gate)
            {
                return snapshotService;
            }
        }
    }

    /// <summary>Sets the first build, seeds initial freshness state, and starts watching through <see cref="WarmSnapshotService"/>.</summary>
    /// <param name="first">The first good build.</param>
    /// <param name="config">The configuration the build used.</param>
    public void Start(BookSiteBuild first, ConsumerConfig config)
    {
        var initialBuild = first;
        var initialHeatmap = ExtractHeatmap(first.Site);
        var seededIds = ExtractManifestRecordIds(first.Site);

        lock (gate)
        {
            if (snapshotService is null && !disposed)
            {
                snapshotService = new WarmSnapshotService(
                    config,
                    SettleMs,
                    includeTestResults: config.ReadsCode,
                    deferInitialBuild: true);
            }

            if (snapshotService?.TryGetSnapshot() is { } warmSnapshot)
            {
                initialHeatmap = BookTraceabilityHeatmap.BuildFromModel(warmSnapshot.Model, warmSnapshot.Findings, first.GeneratedOn);
                var heatmapFiles = new List<BookFile>();
                BookShards.AddHeatmap(heatmapFiles, initialHeatmap);
                var updatedSite = WithoutHeatmapFiles(first.Site).WithReplacedOrAdded(heatmapFiles);
                var shardCount = updatedSite.Files.Count(file => file.Path.StartsWith("data/", StringComparison.Ordinal));
                initialBuild = new BookSiteBuild(updatedSite, first.Records, shardCount, first.Unplaced, first.GeneratedOn);
            }

            current = initialBuild;
            currentHeatmap = initialHeatmap;
            status = null;

            if (snapshotService is not null && seededIds.Count > 0 && snapshotService.TryGetSnapshot() is null)
            {
                snapshotService.SeedInitialRecordIds(seededIds);
            }
        }
    }

    /// <summary>
    ///     Runs the rebuild loop until the token is cancelled: waits on the shared
    ///     <see cref="WarmSnapshotService"/> for a settled change, then rebuilds the book
    ///     and publishes freshness deltas and build status over SSE.
    /// </summary>
    /// <param name="token">The token that stops the loop.</param>
    /// <returns>A task that completes when the token is cancelled.</returns>
    public async Task RunAsync(CancellationToken token)
    {
        WarmSnapshotService? service;

        lock (gate)
        {
            service = snapshotService;
        }

        if (service is null)
        {
            return;
        }

        try
        {
            while (true)
            {
                await service.WaitForSettledChangeAsync(token);
                Rebuild();
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // The server is stopping: the loop ends with it.
        }
        catch (ChannelClosedException)
        {
            // The shared snapshot service was disposed: no more changes can arrive, so the loop ends.
        }
    }

    /// <summary>Gets the current Live Traceability Heatmap JSON payload.</summary>
    /// <returns>The heatmap JSON object.</returns>
    internal JsonObject CurrentHeatmapJson()
    {
        lock (gate)
        {
            if (currentHeatmap is not null)
            {
                return currentHeatmap;
            }

            if (current is not null && ExtractHeatmap(current.Site) is { } extracted)
            {
                currentHeatmap = extracted;
                return extracted;
            }

            return new JsonObject
            {
                ["columns"] = CliJson.Strings(BookTraceabilityHeatmap.Columns),
                ["generatedOn"] = current?.GeneratedOn ?? "",
                ["summary"] = new JsonObject { ["total"] = 0, ["fresh"] = 0, ["stale"] = 0, ["unrun"] = 0 },
                ["rows"] = new JsonArray(),
            };
        }
    }

    /// <summary>Gets the current Live Traceability Heatmap rendered as HTML with live SSE updates.</summary>
    /// <returns>The rendered HTML document.</returns>
    internal string CurrentHeatmapHtml() => BookTraceabilityHeatmap.RenderHtml(CurrentHeatmapJson(), liveSse: true);

    /// <summary>Marks the shared snapshot service dirty so the rebuild loop picks up a pending change.</summary>
    internal void MarkDirty()
    {
        WarmSnapshotService? service;

        lock (gate)
        {
            service = snapshotService;
        }

        service?.MarkDirty();
    }

    /// <summary>
    ///     Subscribes a page to the notifications. A page that connects during a build or after a
    ///     failed one hears that status at once, so it never shows a stale state.
    /// </summary>
    /// <returns>The channel the page reads its notifications from.</returns>
    public Channel<BookLiveEvent> Subscribe()
    {
        var channel = Channel.CreateUnbounded<BookLiveEvent>(new UnboundedChannelOptions { SingleReader = true });
        lock (gate)
        {
            if (status is not null)
            {
                channel.Writer.TryWrite(status);
            }

            subscribers.Add(channel);
        }

        return channel;
    }

    /// <summary>Removes a page's channel when the page disconnects.</summary>
    /// <param name="channel">The channel the page subscribed with.</param>
    public void Unsubscribe(Channel<BookLiveEvent> channel)
    {
        lock (gate)
        {
            subscribers.Remove(channel);
        }

        channel.Writer.TryComplete();
    }

    /// <summary>Stops the shared watchers when owned and closes every page's channel.</summary>
    public void Dispose()
    {
        WarmSnapshotService? toDispose = null;

        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;

            if (ownsService)
            {
                toDispose = snapshotService;
            }

            foreach (var channel in subscribers)
            {
                channel.Writer.TryComplete();
            }

            subscribers.Clear();
        }

        toDispose?.Dispose();
    }

    /// <summary>Rebuilds the book from the shared warm snapshot and publishes freshness deltas and outcome.</summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "A rebuild that fails for any reason keeps the last good book and tells the page the error, so the live book never stops serving.")]
    internal void Rebuild()
    {
        WarmSnapshotService? service;

        lock (gate)
        {
            service = snapshotService;
        }

        if (service is null)
        {
            return;
        }

        Publish(new BookLiveEvent("building", ""));
        try
        {
            var (snapshot, delta) = service.RebuildAndCaptureDelta();
            var (build, heatmap) = BuildFromSnapshot(snapshot);
            lock (gate)
            {
                current = build;
                currentHeatmap = heatmap;
            }

            Publish(new BookLiveEvent("freshness", delta.ToJson().ToJsonString()));
            Publish(new BookLiveEvent("built", build.GeneratedOn));
        }
        catch (Exception exception)
        {
            Publish(new BookLiveEvent("failed", OneLine(exception.Message)));
        }
    }

    /// <summary>Builds the book site and full model-backed traceability heatmap from a warm <see cref="ServeModel.Snapshot"/>.</summary>
    /// <param name="snapshot">The shared warm snapshot.</param>
    /// <returns>The built site and its traceability heatmap.</returns>
    (BookSiteBuild Build, JsonObject Heatmap) BuildFromSnapshot(ServeModel.Snapshot snapshot)
    {
        var config = snapshot.Config;
        var model = snapshot.Model;

        model.FindingsJson = new JsonArray([.. snapshot.Findings.Select(finding => (JsonNode?)ModelCommand.AsJson(config, finding, ModelCommand.Decide(model, config, finding, release: false)))]);
        model.CoveredJson = new JsonArray([.. snapshot.Covered.Select(finding => (JsonNode?)ModelCommand.AsCoveredJson(config, finding))]);

        if (JsonNode.Parse(model.ToJson()) is not JsonObject store || store["records"] is not JsonArray)
        {
            throw new BookBuildException("The built model holds no records array.", 1);
        }

        store["intentCoverage"] = BookIntentCoverage.ToJson(IntentCoverage.Compute(model));
        BookDecisionDetail.AddDecisionConcerns(store, config);

        var generatedOn = snapshot.GeneratedOn.Length > 0
            ? snapshot.GeneratedOn
            : DateTimeOffset.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

        var built = BookSiteBuilder.Build(
            store,
            config.Root,
            lexicon,
            BookBuild.FillLinks(linksTemplate, config.Root, CommitOf(config.Root)),
            config.Layers,
            generatedOn);

        var heatmap = BookTraceabilityHeatmap.BuildFromModel(model, snapshot.Findings, generatedOn);
        var heatmapFiles = new List<BookFile>();
        BookShards.AddHeatmap(heatmapFiles, heatmap);
        var updatedSite = WithoutHeatmapFiles(built.Site).WithReplacedOrAdded(heatmapFiles);
        var shardCount = updatedSite.Files.Count(file => file.Path.StartsWith("data/", StringComparison.Ordinal));
        var enriched = new BookSiteBuild(updatedSite, built.Records, shardCount, built.Unplaced, built.GeneratedOn);
        return (enriched, heatmap);
    }

    /// <summary>Removes all generated heatmap shards and static <c>heatmap.html</c> from a site before replacing them.</summary>
    /// <param name="site">The site to clean.</param>
    /// <returns>The filtered site without prior heatmap artifacts.</returns>
    static BookSite WithoutHeatmapFiles(BookSite site) =>
        site.Without(file =>
            file.Path == "data/heatmap.js"
            || (file.Path.StartsWith("data/heatmap-", StringComparison.Ordinal) && file.Path.EndsWith(".js", StringComparison.Ordinal))
            || file.Path == "heatmap.html");

    /// <summary>Sends one notification to every page and remembers it as the status a new page hears.</summary>
    /// <param name="evt">The notification.</param>
    void Publish(BookLiveEvent evt)
    {
        lock (gate)
        {
            status = evt.Name == "built" ? null : evt;
            foreach (var channel in subscribers)
            {
                channel.Writer.TryWrite(evt);
            }
        }
    }

    /// <summary>Extracts the complete unsharded heatmap JSON from <c>data/heatmap*.js</c> in a built site when present.</summary>
    /// <param name="site">The built site.</param>
    /// <returns>The merged unsharded heatmap JSON, or null when missing.</returns>
    static JsonObject? ExtractHeatmap(BookSite site)
    {
        if (!site.TryGet("data/heatmap.js", out var file))
        {
            return null;
        }

        var heatmap = ParseShardObject(Utf8NoBom.GetString(file.Bytes), "heatmap");

        if (heatmap is null)
        {
            return null;
        }

        if (heatmap["shards"] is JsonArray extraKeys && extraKeys.Count > 0)
        {
            var mergedRows = (heatmap["rows"] as JsonArray) ?? [];
            heatmap["rows"] = mergedRows;

            foreach (var shardNode in extraKeys)
            {
                if (shardNode is JsonValue value
                    && value.TryGetValue<string>(out var shardKey)
                    && shardKey.Length > 0
                    && site.TryGet($"data/{shardKey}.js", out var extraFile))
                {
                    var extraRows = ParseShardArray(Utf8NoBom.GetString(extraFile.Bytes), shardKey);

                    if (extraRows is not null)
                    {
                        foreach (var row in extraRows)
                        {
                            mergedRows.Add(row?.DeepClone());
                        }
                    }
                }
            }

            heatmap.Remove("shards");
        }

        return heatmap;
    }

    /// <summary>Parses a <c>BookData.put("&lt;key&gt;", [...]);</c> array shard payload into a <see cref="JsonArray"/>.</summary>
    /// <param name="text">The shard file text.</param>
    /// <param name="key">The expected shard key.</param>
    /// <returns>The parsed JSON array, or null when malformed.</returns>
    static JsonArray? ParseShardArray(string text, string key)
    {
        var prefix = $"BookData.put(\"{key}\", ";

        if (!text.StartsWith(prefix, StringComparison.Ordinal))
        {
            return null;
        }

        var end = text.LastIndexOf(");", StringComparison.Ordinal);

        if (end <= prefix.Length)
        {
            return null;
        }

        return JsonNode.Parse(text[prefix.Length..end]) as JsonArray;
    }

    /// <summary>Extracts known record identifiers from <c>data/manifest.js</c> <c>shardOf</c> keys.</summary>
    /// <param name="site">The built site.</param>
    /// <returns>The record identifiers listed in the manifest shard map.</returns>
    static List<string> ExtractManifestRecordIds(BookSite site)
    {
        if (!site.TryGet("data/manifest.js", out var file))
        {
            return [];
        }

        var manifest = ParseShardObject(Utf8NoBom.GetString(file.Bytes), "manifest");

        if (manifest?["shardOf"] is not JsonObject shardOf)
        {
            return [];
        }

        return [.. shardOf.Select(pair => pair.Key)];
    }

    /// <summary>Parses a <c>BookData.put("&lt;key&gt;", ...);</c> shard payload into a <see cref="JsonObject"/>.</summary>
    /// <param name="text">The shard file text.</param>
    /// <param name="key">The expected shard key.</param>
    /// <returns>The parsed JSON object, or null when malformed.</returns>
    static JsonObject? ParseShardObject(string text, string key)
    {
        var prefix = $"BookData.put(\"{key}\", ";

        if (!text.StartsWith(prefix, StringComparison.Ordinal))
        {
            return null;
        }

        var end = text.LastIndexOf(");", StringComparison.Ordinal);

        if (end <= prefix.Length)
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(text[prefix.Length..end]) as JsonObject;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    /// <summary>The checked-out commit of the consumer, or HEAD when the folder is not a git checkout.</summary>
    /// <param name="consumerRoot">The consumer root.</param>
    /// <returns>The full commit identifier, or HEAD.</returns>
    static string CommitOf(string consumerRoot)
    {
        var result = ProcessRunner.Git(consumerRoot, "rev-parse", "HEAD");
        var commit = result.Status == 0 ? result.Stdout.Trim() : "";
        return commit.Length > 0 ? commit : "HEAD";
    }

    /// <summary>One line of a message, for the single-line notification data.</summary>
    /// <param name="text">The message, possibly with line breaks.</param>
    /// <returns>The message with each line break replaced by a space.</returns>
    static string OneLine(string text) => string.Join(" ", text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)).Trim();
}
