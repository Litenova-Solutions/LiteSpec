using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.OpenApi;
using LiteSpec.Cli.Rules;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Serve;

/// <summary>
///     Shared warm snapshot service unifying file-system watching, settle-window
///     debouncing, immutable snapshot publication, and per-record freshness delta
///     computation for both <see cref="ServeModel"/> and <c>BookLive</c>.
/// </summary>
/// <follows>litespec/core/model#compute-proof-statuses-in-the-builder</follows>
sealed class WarmSnapshotService : IDisposable
{
    /// <summary>The default quiet time after the last watched change before rebuilding, in milliseconds.</summary>
    public const int DefaultSettleMs = 300;

    /// <summary>The watchers on the record, code, frontend, and optional test-result roots.</summary>
    readonly List<FileSystemWatcher> watchers = [];

    /// <summary>The roots the watchers currently cover.</summary>
    List<string> watchedRoots = [];

    /// <summary>The consumer root every rebuild reloads its configuration from.</summary>
    readonly string rootPath;

    /// <summary>The quiet settle window in milliseconds.</summary>
    readonly int settleMs;

    /// <summary>Whether test-result folders are included in watched roots.</summary>
    readonly bool includeTestResults;

    /// <summary>Optional module filter limiting backend/test reads when the daemon is module-scoped.</summary>
    readonly string? onlyModule;

    /// <summary>Serializes rebuilds so only one thread builds and publishes a snapshot.</summary>
    readonly object rebuildGate = new();

    /// <summary>Serializes judgment bundle loads so concurrent packets load once per snapshot.</summary>
    readonly object judgmentGate = new();

    /// <summary>Guards watcher list, subscribers, dirty path tracking, and initial seed state.</summary>
    readonly object stateGate = new();

    /// <summary>The subscribers receiving snapshot freshness deltas.</summary>
    readonly List<Channel<SnapshotDelta>> deltaSubscribers = [];

    /// <summary>Wakes async loops when a watched change lands.</summary>
    readonly Channel<bool> wake = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    /// <summary>The absolute file paths changed since the last build.</summary>
    readonly HashSet<string> dirtyPaths = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Initial record IDs seeded when the first snapshot build was deferred.</summary>
    HashSet<string>? initialKnownIds;

    /// <summary>Whether a watched change arrived since the last rebuild.</summary>
    volatile bool dirty;

    /// <summary>The ticks of the last watched change, in UTC.</summary>
    long lastChangeTicks;

    /// <summary>Whether watchers have been disposed.</summary>
    volatile bool disposed;

    /// <summary>The last reload failure, or empty when the last reload held.</summary>
    volatile string reloadError = "";

    /// <summary>The current published snapshot, or null only before a deferred initial build.</summary>
    volatile ServeModel.Snapshot? current;

    /// <summary>Monotonic snapshot generation counter.</summary>
    long generation;

    /// <summary>
    ///     Initializes a new instance of the <see cref="WarmSnapshotService"/> class: optionally builds
    ///     the initial snapshot immediately and starts watching the consumer roots.
    /// </summary>
    /// <param name="config">The consumer configuration the service starts from.</param>
    /// <param name="settleMs">The quiet settle window in milliseconds.</param>
    /// <param name="includeTestResults">Whether to watch the configured test-results folder.</param>
    /// <param name="deferInitialBuild">When true, skips the initial model build and starts watching from <paramref name="config"/>.</param>
    /// <param name="onlyModule">Optional module filter scoping the snapshot build to one module.</param>
    public WarmSnapshotService(
        ConsumerConfig config,
        int settleMs = DefaultSettleMs,
        bool includeTestResults = false,
        bool deferInitialBuild = false,
        string? onlyModule = null)
    {
        rootPath = config.Root;
        this.settleMs = Math.Max(0, settleMs);
        this.includeTestResults = includeTestResults;
        this.onlyModule = string.IsNullOrWhiteSpace(onlyModule) ? null : onlyModule;

        if (!deferInitialBuild)
        {
            current = BuildSnapshot(1);
            generation = 1;
            StartWatchers(config);
        }
        else
        {
            StartWatchers(config);
        }
    }

    /// <summary>Gets the consumer configuration of the current snapshot.</summary>
    public ConsumerConfig Config => RequireSnapshot().Config;

    /// <summary>Gets the built project model of the current snapshot.</summary>
    public ProjectModel Model => RequireSnapshot().Model;

    /// <summary>Gets the open findings of the current snapshot.</summary>
    public IReadOnlyList<Finding> Findings => RequireSnapshot().Findings;

    /// <summary>Gets the covered findings of the current snapshot.</summary>
    public IReadOnlyList<Finding> Covered => RequireSnapshot().Covered;

    /// <summary>Gets the current published snapshot.</summary>
    internal ServeModel.Snapshot CurrentSnapshot => RequireSnapshot();

    /// <summary>Gets the current published snapshot, or null when a deferred initial build has not run yet.</summary>
    /// <returns>The current published snapshot, or null when the initial build was deferred.</returns>
    internal ServeModel.Snapshot? TryGetSnapshot() => current;

    /// <summary>Gets the last reload failure, or empty when the last reload succeeded.</summary>
    public string ReloadError => reloadError;

    /// <summary>Gets a value indicating whether a watched change arrived since the last rebuild.</summary>
    internal bool IsDirty => dirty;

    /// <summary>Gets the settle window in milliseconds.</summary>
    internal int SettleMs => settleMs;

    /// <summary>Gets the optional module scope of this warm snapshot service, or null for whole-repository mode.</summary>
    internal string? OnlyModule => onlyModule;

    /// <summary>Seeds known record identifiers when the initial build was deferred until the first change.</summary>
    /// <param name="recordIds">The record identifiers known from the initial site build.</param>
    internal void SeedInitialRecordIds(IEnumerable<string> recordIds)
    {
        lock (stateGate)
        {
            initialKnownIds = new HashSet<string>(recordIds, StringComparer.Ordinal);
        }
    }

    /// <summary>
    ///     Rebuilds the model when a watched change arrived, waiting out the remaining settle window.
    /// </summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "A failed rebuild restores the dirty flag, keeps the last good snapshot, and records the failure in ReloadError so callers surface it instead of answering from stale state.")]
    public void EnsureFresh()
    {
        if (!dirty && current is not null)
        {
            return;
        }

        lock (rebuildGate)
        {
            while (dirty || current is null)
            {
                WaitRemainingSettle();
                var changedAt = Interlocked.Read(ref lastChangeTicks);

                try
                {
                    RebuildLocked();
                    reloadError = "";
                }
                catch (Exception exception)
                {
                    reloadError = exception.Message;
                    Interlocked.Exchange(ref lastChangeTicks, DateTime.UtcNow.Ticks);
                    dirty = true;
                    return;
                }

                dirty = false;

                if (Interlocked.Read(ref lastChangeTicks) != changedAt)
                {
                    dirty = true;
                }
            }
        }
    }

    /// <summary>
    ///     Forces a settled rebuild and returns the published snapshot together with the
    ///     computed per-record freshness delta against the prior generation.
    /// </summary>
    /// <returns>The newly published snapshot and its per-record freshness delta.</returns>
    internal (ServeModel.Snapshot Snapshot, SnapshotDelta Delta) RebuildAndCaptureDelta()
    {
        lock (rebuildGate)
        {
            var changedAt = Interlocked.Read(ref lastChangeTicks);
            var (snapshot, delta) = RebuildLocked();
            reloadError = "";
            dirty = false;

            if (Interlocked.Read(ref lastChangeTicks) != changedAt)
            {
                dirty = true;
            }

            return (snapshot, delta);
        }
    }

    /// <summary>
    ///     Waits asynchronously until a watched file change arrives and the quiet settle
    ///     window elapses without further changes.
    /// </summary>
    /// <param name="token">The cancellation token stopping the wait.</param>
    /// <returns>A task completing when a settled change is ready to rebuild.</returns>
    internal async Task WaitForSettledChangeAsync(CancellationToken token)
    {
        await wake.Reader.ReadAsync(token);
        var pause = TimeSpan.FromMilliseconds(settleMs);

        while (true)
        {
            var idle = DateTime.UtcNow - new DateTime(Interlocked.Read(ref lastChangeTicks), DateTimeKind.Utc);

            if (idle >= pause)
            {
                break;
            }

            var wait = pause - idle;

            if (wait > pause)
            {
                wait = pause;
            }

            await Task.Delay(wait, token);
        }
    }

    /// <summary>Subscribes to per-record freshness deltas emitted whenever a new snapshot publishes.</summary>
    /// <returns>A channel receiving every subsequent <see cref="SnapshotDelta"/>.</returns>
    internal Channel<SnapshotDelta> SubscribeDeltas()
    {
        var channel = Channel.CreateUnbounded<SnapshotDelta>(new UnboundedChannelOptions { SingleReader = true });
        lock (stateGate)
        {
            if (!disposed)
            {
                deltaSubscribers.Add(channel);
            }
            else
            {
                channel.Writer.TryComplete();
            }
        }

        return channel;
    }

    /// <summary>Removes a freshness delta subscriber when it disconnects.</summary>
    /// <param name="channel">The channel returned by <see cref="SubscribeDeltas"/>.</param>
    internal void UnsubscribeDeltas(Channel<SnapshotDelta> channel)
    {
        lock (stateGate)
        {
            deltaSubscribers.Remove(channel);
        }

        channel.Writer.TryComplete();
    }

    /// <summary>
    ///     Loads the judgment retrieval bundle once and keeps it until the next rebuild.
    /// </summary>
    /// <returns>True when the bundle is loaded, false when the release cannot be read.</returns>
    internal bool EnsureJudgmentLoaded()
    {
        var snapshot = RequireSnapshot();

        if (snapshot.Judgment is not null)
        {
            return true;
        }

        lock (judgmentGate)
        {
            while (RequireSnapshot().Judgment is null)
            {
                var basis = RequireSnapshot();

                ServeModel.JudgmentBundle bundle;

                try
                {
                    var home = LiteSpecHome.RequireRoot();
                    var manifest = LiteSpecHome.ReadManifest(home);
                    var backend = StackSelection.Stacks(manifest)
                        .FirstOrDefault(stack => stack.Kind == "backend" && basis.Config.Stacks.Contains(stack.Id, StringComparer.Ordinal))
                        ?.Id ?? "";
                    var catalog = ProvisionCatalog.Load(home, manifest, basis.Config.Shape, basis.Config.Stacks, basis.Config.Extensions);
                    var conventions = ConventionFiles.Load(basis.Config);
                    var waivers = WaiverFiles.Load(basis.Config, DateOnly.FromDateTime(DateTime.UtcNow));
                    var index = ProvisionRecordIndex.Load(basis.Config);
                    bundle = new ServeModel.JudgmentBundle(catalog, manifest, conventions, waivers, index, backend);
                }
                catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException or JsonException or JsonTextException)
                {
                    return false;
                }

                lock (rebuildGate)
                {
                    if (ReferenceEquals(current, basis))
                    {
                        current = basis.WithJudgment(bundle);
                        return true;
                    }
                }
            }

            return true;
        }
    }

    /// <summary>Marks the service dirty at the current UTC time and wakes async listeners.</summary>
    internal void MarkDirty() => MarkDirtyAt(DateTime.UtcNow, path: null);

    /// <summary>Marks the service dirty at the stated UTC time without recording a path.</summary>
    /// <param name="atUtc">The timestamp of the change in UTC.</param>
    internal void MarkDirtyAt(DateTime atUtc) => MarkDirtyAt(atUtc, path: null);

    /// <summary>Marks the service dirty at the stated UTC time and optionally records the changed path.</summary>
    /// <param name="atUtc">The timestamp of the change in UTC.</param>
    /// <param name="path">The changed absolute path, or null.</param>
    internal void MarkDirtyAt(DateTime atUtc, string? path)
    {
        if (path is { Length: > 0 })
        {
            lock (stateGate)
            {
                dirtyPaths.Add(Path.GetFullPath(path));
            }
        }

        Interlocked.Exchange(ref lastChangeTicks, atUtc.Ticks);
        dirty = true;
        wake.Writer.TryWrite(true);
    }

    /// <summary>Stops the file-system watchers and closes wake and delta channels while leaving the last snapshot readable.</summary>
    public void Dispose()
    {
        lock (stateGate)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            wake.Writer.TryComplete();

            foreach (var watcher in watchers)
            {
                watcher.Dispose();
            }

            watchers.Clear();
            watchedRoots = [];

            foreach (var subscriber in deltaSubscribers)
            {
                subscriber.Writer.TryComplete();
            }

            deltaSubscribers.Clear();
        }
    }

    /// <summary>Whether a path sits inside a build, cache, socket, or dependency artifact folder whose churn should be ignored.</summary>
    /// <param name="path">The candidate path, or null.</param>
    /// <returns>True when a segment names <c>bin</c>, <c>obj</c>, <c>node_modules</c>, <c>.svelte-kit</c>, <c>.vite</c>, <c>.git</c>, <c>.cache</c>, or <c>.serve.sock</c>.</returns>
    internal static bool IsIgnoredArtifactPath(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        foreach (var segment in path.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment.Equals("bin", StringComparison.OrdinalIgnoreCase)
                || segment.Equals("obj", StringComparison.OrdinalIgnoreCase)
                || segment.Equals("node_modules", StringComparison.OrdinalIgnoreCase)
                || segment.Equals(".svelte-kit", StringComparison.OrdinalIgnoreCase)
                || segment.Equals(".vite", StringComparison.OrdinalIgnoreCase)
                || segment.Equals(".git", StringComparison.OrdinalIgnoreCase)
                || segment.Equals(".cache", StringComparison.OrdinalIgnoreCase)
                || segment.Equals(".serve.sock", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The existing roots watched for a configuration.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="includeTestResults">Whether to include the configured test-results directory.</param>
    /// <returns>The distinct existing full folder paths.</returns>
    internal static List<string> WatchedRoots(ConsumerConfig config, bool includeTestResults = false)
    {
        var roots = new List<string> { Path.Combine(config.Root, ConsumerRoot.FolderName) };
        roots.AddRange(config.RecordRoots);

        if (config.ReadsCode)
        {
            roots.AddRange(config.ModulesRoots);
            roots.AddRange(config.WebApiRoots);
            roots.AddRange(config.WorkerRoots);
            roots.AddRange(config.TestRoots);

            foreach (var frontend in config.Frontends)
            {
                if (frontend.Path.Length == 0)
                {
                    continue;
                }

                roots.Add(frontend.RoutesRoot);
                roots.Add(frontend.ModulesRoot);
                roots.Add(frontend.FrameRoot);

                if (frontend.Client is { } client)
                {
                    if (client.Generated.Length > 0)
                    {
                        roots.Add(client.Generated);

                        try
                        {
                            var parent = Path.GetDirectoryName(Path.GetFullPath(client.Generated));

                            if (parent is { Length: > 0 })
                            {
                                roots.Add(parent);
                            }
                        }
                        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
                        {
                            // The generated folder itself is still watched; an unreadable parent adds nothing.
                        }
                    }

                    if (client.Contract.Length > 0)
                    {
                        try
                        {
                            var contractDir = Path.GetDirectoryName(Path.GetFullPath(client.Contract));

                            if (contractDir is { Length: > 0 })
                            {
                                roots.Add(contractDir);
                            }
                        }
                        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
                        {
                            // An unreadable contract folder adds nothing.
                        }
                    }
                }
            }

            if (config.ContractPath is { Length: > 0 } rootContract)
            {
                try
                {
                    var contractDir = Path.GetDirectoryName(Path.GetFullPath(rootContract));

                    if (contractDir is { Length: > 0 })
                    {
                        roots.Add(contractDir);
                    }
                }
                catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
                {
                    // An unreadable contract folder adds nothing.
                }
            }

            if (config.KernelRoot.Length > 0)
            {
                roots.Add(config.KernelRoot);
            }

            if (config.PlatformRoot.Length > 0)
            {
                roots.Add(config.PlatformRoot);
            }
        }

        if (includeTestResults && config.TestResultsDir.Length > 0)
        {
            roots.Add(config.TestResultsDir);
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var kept = new List<string>();

        foreach (var root in roots)
        {
            string full;

            try
            {
                full = Path.GetFullPath(root);
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
            {
                continue;
            }

            if (Directory.Exists(full) && seen.Add(full))
            {
                kept.Add(full);
            }
        }

        return kept;
    }

    /// <summary>Gets the watched roots for the current snapshot configuration.</summary>
    /// <returns>The existing watched folders.</returns>
    internal List<string> WatchedRoots()
    {
        if (current is { } snapshot)
        {
            return WatchedRoots(snapshot.Config, includeTestResults);
        }

        lock (stateGate)
        {
            return [.. watchedRoots];
        }
    }

    /// <summary>Computes the freshness word (<c>fresh</c>, <c>stale</c>, or <c>unrun</c>) for a record in a model.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="record">The record to classify.</param>
    /// <returns>One of <c>fresh</c>, <c>stale</c>, or <c>unrun</c>.</returns>
    internal static string FreshnessOf(ProjectModel model, LiteSpec.Cli.Model.Records.Record record)
    {
        var ids = ClaimedIdsFor(model, record);
        var hasFresh = false;
        var hasStale = false;

        foreach (var id in ids)
        {
            if (model.ProofStatuses.TryGetValue(id, out var status))
            {
                if (string.Equals(status.Status, "stale", StringComparison.OrdinalIgnoreCase))
                {
                    hasStale = true;
                }
                else if (string.Equals(status.Status, "fresh", StringComparison.OrdinalIgnoreCase))
                {
                    hasFresh = true;
                }
            }
        }

        if (hasStale)
        {
            return "stale";
        }

        if (hasFresh)
        {
            return "fresh";
        }

        if (model.TestRun is not null)
        {
            var hasPassing = model.Proves.Any(link => ids.Contains(link.Claim) && link.Confirmed && link.Passing == true);

            if (hasPassing)
            {
                return "fresh";
            }

            var hasFailing = model.Proves.Any(link => ids.Contains(link.Claim) && link.Passing == false);

            if (hasFailing)
            {
                return "stale";
            }
        }

        return "unrun";
    }

    /// <summary>Computes the proof state summary word for a record in a model.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="record">The record to summarize.</param>
    /// <returns>A short state such as <c>passing</c>, <c>failing</c>, <c>unconfirmed</c>, or <c>norun</c>.</returns>
    internal static string ProofStateOf(ProjectModel model, LiteSpec.Cli.Model.Records.Record record)
    {
        var ids = ClaimedIdsFor(model, record);
        var links = model.Proves.Where(link => ids.Contains(link.Claim)).ToList();

        if (model.TestRun is null)
        {
            return "norun";
        }

        if (links.Count == 0)
        {
            return "unproved";
        }

        if (links.Any(link => link.Passing == false))
        {
            return "failing";
        }

        if (links.All(link => link.Confirmed && link.Passing == true))
        {
            return "passing";
        }

        if (links.Any(link => link.Confirmed && link.Passing == true))
        {
            return "partial";
        }

        return "unconfirmed";
    }

    /// <summary>Waits out the remaining settle window under the rebuild gate.</summary>
    void WaitRemainingSettle()
    {
        if (settleMs <= 0)
        {
            return;
        }

        var elapsed = DateTime.UtcNow - new DateTime(Interlocked.Read(ref lastChangeTicks), DateTimeKind.Utc);
        var remainingMs = settleMs - elapsed.TotalMilliseconds;

        if (remainingMs > 0)
        {
            var waitMs = (int)Math.Min(remainingMs, settleMs);

            if (waitMs > 0)
            {
                Thread.Sleep(waitMs);
            }
        }
    }

    /// <summary>Builds a fresh snapshot, publishes it, refreshes watchers, computes deltas, and notifies delta subscribers.</summary>
    /// <returns>The newly published snapshot and its delta.</returns>
    (ServeModel.Snapshot Snapshot, SnapshotDelta Delta) RebuildLocked()
    {
        var previous = current;
        var nextGeneration = Interlocked.Increment(ref generation);

        HashSet<string> touchedPaths;
        HashSet<string>? seededIds;

        lock (stateGate)
        {
            touchedPaths = new HashSet<string>(dirtyPaths, StringComparer.OrdinalIgnoreCase);
            dirtyPaths.Clear();
            seededIds = initialKnownIds;
            initialKnownIds = null;
        }

        var next = BuildSnapshot(nextGeneration);
        current = next;
        RefreshWatchers(next.Config);

        var delta = ComputeDelta(previous, seededIds, touchedPaths, next);
        PublishDelta(delta);
        return (next, delta);
    }

    /// <summary>Builds one immutable snapshot generation from disk.</summary>
    /// <param name="nextGeneration">The generation number assigned to this snapshot.</param>
    /// <returns>The built snapshot.</returns>
    ServeModel.Snapshot BuildSnapshot(long nextGeneration)
    {
        var fresh = ConsumerConfig.Load(rootPath);
        var model = ModelBuilder.Build(fresh, onlyModule: onlyModule);
        var (findings, covered) = ModelCommand.Collect(model, fresh.Root);
        var digests = ComputeRecordDigests(model, findings);
        var generatedOn = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        return new ServeModel.Snapshot(fresh, model, findings, covered, null, nextGeneration, generatedOn, digests);
    }

    /// <summary>Starts watchers over the configured roots.</summary>
    /// <param name="config">The consumer configuration.</param>
    void StartWatchers(ConsumerConfig config)
    {
        lock (stateGate)
        {
            if (disposed)
            {
                return;
            }

            watchedRoots = WatchedRoots(config, includeTestResults);

            foreach (var root in watchedRoots)
            {
                if (CreateWatcher(root) is { } watcher)
                {
                    watchers.Add(watcher);
                }
            }

            Interlocked.Exchange(ref lastChangeTicks, DateTime.UtcNow.Ticks);
        }
    }

    /// <summary>Replaces watchers when the configured roots changed.</summary>
    /// <param name="config">The newly loaded consumer configuration.</param>
    void RefreshWatchers(ConsumerConfig config)
    {
        lock (stateGate)
        {
            if (disposed)
            {
                return;
            }

            var desired = WatchedRoots(config, includeTestResults);

            if (desired.SequenceEqual(watchedRoots, StringComparer.OrdinalIgnoreCase))
            {
                return;
            }

            foreach (var watcher in watchers)
            {
                watcher.Dispose();
            }

            watchers.Clear();
            watchedRoots = desired;

            foreach (var root in desired)
            {
                if (CreateWatcher(root) is { } watcher)
                {
                    watchers.Add(watcher);
                }
            }
        }
    }

    /// <summary>Starts one file-system watcher over a folder.</summary>
    /// <param name="root">The folder to watch.</param>
    /// <returns>The running watcher, or null when the folder cannot be watched.</returns>
    FileSystemWatcher? CreateWatcher(string root)
    {
        FileSystemWatcher watcher;

        try
        {
            watcher = new FileSystemWatcher(root)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Size | NotifyFilters.CreationTime,
                EnableRaisingEvents = true,
            };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }

        watcher.Changed += (_, args) => NoteWatcherChange(args.FullPath);
        watcher.Created += (_, args) => NoteWatcherChange(args.FullPath);
        watcher.Deleted += (_, args) => NoteWatcherChange(args.FullPath);
        watcher.Renamed += (_, args) => NoteWatcherChange(args.FullPath, args.OldFullPath);
        watcher.Error += (_, _) => MarkDirty();
        return watcher;
    }

    /// <summary>Marks the service dirty unless the change lies inside an ignored build artifact folder.</summary>
    /// <param name="path">The changed path.</param>
    /// <param name="oldPath">The previous path on rename, or null.</param>
    void NoteWatcherChange(string? path, string? oldPath = null)
    {
        if (IsIgnoredArtifactPath(path) && (oldPath is null || IsIgnoredArtifactPath(oldPath)))
        {
            return;
        }

        var changed = path is { Length: > 0 } && !IsIgnoredArtifactPath(path) ? path : oldPath;
        MarkDirtyAt(DateTime.UtcNow, changed);
    }

    /// <summary>Publishes a delta to all live subscribers.</summary>
    /// <param name="delta">The snapshot delta.</param>
    void PublishDelta(SnapshotDelta delta)
    {
        lock (stateGate)
        {
            foreach (var subscriber in deltaSubscribers)
            {
                subscriber.Writer.TryWrite(delta);
            }
        }
    }

    /// <summary>Computes per-record freshness deltas between two generations.</summary>
    /// <param name="previous">The prior snapshot, or null on a deferred first rebuild.</param>
    /// <param name="seededIds">Initial record identifiers seeded from a prior site build when <paramref name="previous"/> is null.</param>
    /// <param name="touchedPaths">Watched paths changed since the prior build.</param>
    /// <param name="next">The newly built snapshot.</param>
    /// <returns>The computed per-record delta.</returns>
    static SnapshotDelta ComputeDelta(
        ServeModel.Snapshot? previous,
        HashSet<string>? seededIds,
        HashSet<string> touchedPaths,
        ServeModel.Snapshot next)
    {
        var changes = new List<RecordFreshnessDelta>();
        var nextRecords = next.Model.Records
            .Where(record => !record.Derived && record.Id.Length > 0)
            .GroupBy(record => record.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        var findingCounts = next.Findings
            .Where(finding => finding.Subject is { Length: > 0 })
            .GroupBy(finding => finding.Subject!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);

        if (previous is not null)
        {
            foreach (var (id, record) in nextRecords.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                var nextDigest = next.RecordDigests.GetValueOrDefault(id, "");

                if (!previous.RecordDigests.TryGetValue(id, out var oldDigest))
                {
                    changes.Add(new RecordFreshnessDelta(
                        id,
                        record.Type,
                        "added",
                        FreshnessOf(next.Model, record),
                        ProofStateOf(next.Model, record),
                        findingCounts.GetValueOrDefault(id)));
                }
                else if (!string.Equals(oldDigest, nextDigest, StringComparison.Ordinal))
                {
                    changes.Add(new RecordFreshnessDelta(
                        id,
                        record.Type,
                        "updated",
                        FreshnessOf(next.Model, record),
                        ProofStateOf(next.Model, record),
                        findingCounts.GetValueOrDefault(id)));
                }
            }

            foreach (var (id, _) in previous.RecordDigests.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                if (!nextRecords.ContainsKey(id))
                {
                    var oldType = previous.Model.ById.TryGetValue(id, out var oldRecord) ? oldRecord.Type : "";
                    changes.Add(new RecordFreshnessDelta(id, oldType, "removed", "removed", null, 0));
                }
            }
        }
        else if (seededIds is not null)
        {
            var touchedRecords = RecordsTouchedByPaths(next.Model, touchedPaths);

            foreach (var (id, record) in nextRecords.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                if (!seededIds.Contains(id))
                {
                    changes.Add(new RecordFreshnessDelta(
                        id,
                        record.Type,
                        "added",
                        FreshnessOf(next.Model, record),
                        ProofStateOf(next.Model, record),
                        findingCounts.GetValueOrDefault(id)));
                }
                else if (touchedRecords.Contains(id) || touchedPaths.Count == 0)
                {
                    changes.Add(new RecordFreshnessDelta(
                        id,
                        record.Type,
                        "updated",
                        FreshnessOf(next.Model, record),
                        ProofStateOf(next.Model, record),
                        findingCounts.GetValueOrDefault(id)));
                }
            }

            foreach (var oldId in seededIds.OrderBy(id => id, StringComparer.Ordinal))
            {
                if (!nextRecords.ContainsKey(oldId))
                {
                    changes.Add(new RecordFreshnessDelta(oldId, "", "removed", "removed", null, 0));
                }
            }
        }

        return new SnapshotDelta(next.Generation, next.GeneratedOn, changes);
    }

    /// <summary>Finds records directly associated with any path in <paramref name="touchedPaths"/>.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="touchedPaths">The changed absolute file paths.</param>
    /// <returns>The affected record identifiers.</returns>
    static HashSet<string> RecordsTouchedByPaths(ProjectModel model, HashSet<string> touchedPaths)
    {
        var touched = new HashSet<string>(StringComparer.Ordinal);

        if (touchedPaths.Count == 0)
        {
            return touched;
        }

        void AddClaimAndParent(string rawId)
        {
            var baseId = Identifiers.BaseId(rawId);

            if (baseId.Length == 0)
            {
                return;
            }

            touched.Add(baseId);

            if (model.ById.TryGetValue(baseId, out var rec) && rec.PageId is { Length: > 0 } parentId)
            {
                touched.Add(parentId);
            }
        }

        foreach (var record in model.Records)
        {
            if (record.Id.Length == 0)
            {
                continue;
            }

            if ((record.File.Length > 0 && touchedPaths.Contains(Path.GetFullPath(record.File)))
                || (record.ExplanationFile is { Length: > 0 } && touchedPaths.Contains(Path.GetFullPath(record.ExplanationFile))))
            {
                AddClaimAndParent(record.Id);
            }
        }

        foreach (var link in model.Implements)
        {
            var full = Path.GetFullPath(Path.Combine(model.Config.Root, link.Path));

            if (touchedPaths.Contains(full))
            {
                AddClaimAndParent(link.To);
            }
        }

        foreach (var follow in model.Follows)
        {
            var full = Path.GetFullPath(Path.Combine(model.Config.Root, follow.Path));

            if (touchedPaths.Contains(full))
            {
                AddClaimAndParent(follow.To);
            }
        }

        foreach (var screen in model.Screens)
        {
            var frontendRoot = model.Config.Frontends
                .FirstOrDefault(f => string.Equals(f.Name, screen.Frontend, StringComparison.Ordinal))
                ?.Path;

            if (frontendRoot is null)
            {
                continue;
            }

            var full = Path.GetFullPath(Path.Combine(frontendRoot, screen.File.Replace('/', Path.DirectorySeparatorChar)));

            if (touchedPaths.Contains(full) && screen.ScreenId is { Length: > 0 })
            {
                touched.Add(screen.ScreenId);
            }
        }

        var provesByScenario = model.Proves
            .GroupBy(p => p.Scenario, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(p => p.Claim).ToList(), StringComparer.Ordinal);

        foreach (var test in model.Tests)
        {
            if (test.File.Length == 0 || !touchedPaths.Contains(Path.GetFullPath(test.File)))
            {
                continue;
            }

            foreach (var claim in test.Claims)
            {
                AddClaimAndParent(claim);
            }

            if (provesByScenario.TryGetValue(test.Name, out var linkedClaims))
            {
                foreach (var claim in linkedClaims)
                {
                    AddClaimAndParent(claim);
                }
            }
        }

        foreach (var browserTest in model.BrowserTests)
        {
            if (browserTest.File.Length == 0 || !touchedPaths.Contains(Path.GetFullPath(browserTest.File)))
            {
                continue;
            }

            foreach (var claim in browserTest.Proves)
            {
                AddClaimAndParent(claim);
            }
        }

        if (model.Config.TestResultsDir.Length > 0)
        {
            var resultsRoot = Path.GetFullPath(model.Config.TestResultsDir)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;

            if (touchedPaths.Any(p => p.StartsWith(resultsRoot, StringComparison.OrdinalIgnoreCase)
                || string.Equals(p.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), resultsRoot.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)))
            {
                foreach (var link in model.Proves)
                {
                    AddClaimAndParent(link.Claim);
                }

                foreach (var statusId in model.ProofStatuses.Keys)
                {
                    AddClaimAndParent(statusId);
                }
            }
        }

        var contractPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (model.Config.ContractPath is { Length: > 0 } rootContract)
        {
            contractPaths.Add(Path.GetFullPath(rootContract));
        }

        foreach (var fe in model.Config.Frontends)
        {
            if (fe.Client?.Contract is { Length: > 0 } clientContract)
            {
                contractPaths.Add(Path.GetFullPath(clientContract));
            }
        }

        var touchedOpenApiUseCases = new HashSet<string>(StringComparer.Ordinal);

        foreach (var contractPath in contractPaths)
        {
            if (!touchedPaths.Contains(contractPath))
            {
                continue;
            }

            var index = OpenApiMetadataReader.ForContract(model, contractPath);

            foreach (var op in index.Operations)
            {
                if (op.UseCaseId is { Length: > 0 } ucId)
                {
                    touched.Add(ucId);
                    touchedOpenApiUseCases.Add(ucId);
                }

                foreach (var perm in op.Permissions)
                {
                    touched.Add(perm);
                }

                foreach (var inv in op.Invalidates)
                {
                    touched.Add(inv);
                }
            }

            foreach (var cs in index.ClosedSetSchemas.Values)
            {
                AddClaimAndParent(cs.ClosedSetAnchor);
            }

            foreach (var recId in index.RecordSchemas.Values)
            {
                AddClaimAndParent(recId);
            }

            foreach (var typedId in index.TypedIdSchemas.Values)
            {
                foreach (var agg in model.RecordsOfType(RecordTypes.Aggregate))
                {
                    if (Identifiers.TrySplit(agg.Id, out _, out _, out var name)
                        && string.Equals(Naming.Pascal(name) + "Id", typedId, StringComparison.Ordinal))
                    {
                        touched.Add(agg.Id);
                    }
                }
            }
        }

        if (touchedOpenApiUseCases.Count > 0)
        {
            foreach (var screen in model.RecordsOfType(RecordTypes.Screen))
            {
                if (screen.Ids(RecordFields.Offers).Any(touchedOpenApiUseCases.Contains))
                {
                    touched.Add(screen.Id);
                }
            }
        }

        return touched;
    }

    /// <summary>Computes deterministic SHA-256 digests per record identifier using managed <see cref="Sha256"/>.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="findings">The open findings.</param>
    /// <returns>Hex digests keyed by record identifier.</returns>
    static Dictionary<string, string> ComputeRecordDigests(ProjectModel model, IReadOnlyList<Finding> findings)
    {
        var digests = new Dictionary<string, string>(StringComparer.Ordinal);
        var implByRecord = model.Implements
            .GroupBy(link => link.To, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.OrderBy(l => l.Path, StringComparer.Ordinal).ThenBy(l => l.Facet ?? "", StringComparer.Ordinal).ToList(), StringComparer.Ordinal);
        var provesByClaim = model.Proves
            .GroupBy(link => link.Claim, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.OrderBy(l => l.Scenario, StringComparer.Ordinal).ThenBy(l => l.Plane ?? "", StringComparer.Ordinal).ToList(), StringComparer.Ordinal);
        var findingsBySubject = findings
            .Where(f => f.Subject is { Length: > 0 })
            .GroupBy(f => f.Subject!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.OrderBy(f => f.Code, StringComparer.Ordinal).ThenBy(f => f.Path, StringComparer.Ordinal).ThenBy(f => f.Line).ToList(), StringComparer.Ordinal);

        foreach (var record in model.Records.Where(r => !r.Derived && r.Id.Length > 0))
        {
            if (digests.ContainsKey(record.Id))
            {
                continue;
            }

            var builder = new StringBuilder();
            builder.Append(record.Id).Append('|')
                .Append(record.Type).Append('|')
                .Append(record.Title).Append('|')
                .Append(record.Raw.ValueKind == JsonValueKind.Undefined ? "" : record.Raw.GetRawText()).Append('|')
                .Append(record.Explanation ?? "");

            if (implByRecord.TryGetValue(record.Id, out var impls))
            {
                foreach (var link in impls)
                {
                    builder.Append("|I:").Append(link.Path).Append(':').Append(link.Kind).Append(':').Append(link.Facet ?? "");
                }
            }

            foreach (var claimId in ClaimedIdsFor(model, record))
            {
                if (provesByClaim.TryGetValue(claimId, out var proves))
                {
                    foreach (var link in proves)
                    {
                        builder.Append("|P:").Append(claimId).Append(':').Append(link.Scenario).Append(':').Append(link.Confirmed).Append(':').Append(link.Passing).Append(':').Append(link.Plane ?? "");
                    }
                }

                if (model.ProofStatuses.TryGetValue(claimId, out var status))
                {
                    builder.Append("|S:").Append(claimId).Append(':').Append(status.Status).Append(':').Append(status.Commit).Append(':').Append(status.StaleReason ?? "");
                }
            }

            if (findingsBySubject.TryGetValue(record.Id, out var ownFindings))
            {
                foreach (var finding in ownFindings)
                {
                    builder.Append("|F:").Append(finding.Code).Append(':').Append(finding.Line).Append(':').Append(finding.Message);
                }
            }

            var hash = Sha256.Hash(Encoding.UTF8.GetBytes(builder.ToString()));
            digests[record.Id] = Convert.ToHexStringLower(hash[..8]);
        }

        return digests;
    }

    /// <summary>Gets the claim identifiers belonging to a record: itself and any child scenarios.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="record">The record.</param>
    /// <returns>The set of claim identifiers.</returns>
    static HashSet<string> ClaimedIdsFor(ProjectModel model, LiteSpec.Cli.Model.Records.Record record)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal) { record.Id };

        if (record.Type is RecordTypes.UseCase or RecordTypes.Reaction or RecordTypes.Job)
        {
            foreach (var child in model.Records)
            {
                if (child.Type == RecordTypes.Scenario
                    && string.Equals(child.PageId, record.Id, StringComparison.Ordinal)
                    && child.Id.Length > 0)
                {
                    ids.Add(child.Id);
                }
            }
        }

        return ids;
    }

    /// <summary>Returns the current snapshot, building it synchronously if the initial build was deferred.</summary>
    /// <returns>The current published snapshot.</returns>
    ServeModel.Snapshot RequireSnapshot()
    {
        if (current is { } existing)
        {
            return existing;
        }

        EnsureFresh();
        return current ?? throw new InvalidOperationException("The warm snapshot has not been built.");
    }

    /// <summary>One per-record freshness delta emitted after a snapshot rebuild.</summary>
    /// <param name="Id">The record identifier.</param>
    /// <param name="Type">The record type, or empty on removal.</param>
    /// <param name="Change">The change kind: <c>added</c>, <c>updated</c>, or <c>removed</c>.</param>
    /// <param name="Freshness">The freshness status: <c>fresh</c>, <c>stale</c>, <c>unrun</c>, or <c>removed</c>.</param>
    /// <param name="ProofState">The proof state, or null when removed.</param>
    /// <param name="FindingsCount">The open findings count on this record.</param>
    internal sealed record RecordFreshnessDelta(
        string Id,
        string Type,
        string Change,
        string Freshness,
        string? ProofState,
        int FindingsCount)
    {
        /// <summary>Serializes this delta record as a compact JSON object.</summary>
        /// <returns>The JSON object.</returns>
        public JsonObject ToJson() => new()
        {
            ["id"] = Id,
            ["type"] = Type,
            ["change"] = Change,
            ["freshness"] = Freshness,
            ["proofState"] = ProofState,
            ["findings"] = FindingsCount,
        };
    }

    /// <summary>The snapshot delta comparing a newly built snapshot against its predecessor.</summary>
    /// <param name="Generation">The published snapshot generation.</param>
    /// <param name="GeneratedOn">The ISO-8601 UTC timestamp of the snapshot.</param>
    /// <param name="Changes">The per-record freshness deltas.</param>
    internal sealed record SnapshotDelta(
        long Generation,
        string GeneratedOn,
        IReadOnlyList<RecordFreshnessDelta> Changes)
    {
        /// <summary>Serializes this delta payload as a compact JSON object suitable for SSE emission.</summary>
        /// <returns>The JSON object.</returns>
        public JsonObject ToJson() => new()
        {
            ["generation"] = Generation,
            ["generatedOn"] = GeneratedOn,
            ["changes"] = new JsonArray([.. Changes.Select(change => (JsonNode?)change.ToJson())]),
        };
    }
}
