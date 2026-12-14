using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Rules;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Serve;

/// <summary>
///     The warm project model one serve session answers from: the built model with its
///     open findings, rebuilt after a watched change under the record or code roots
///     settles for <see cref="SettleMs"/> milliseconds.
/// </summary>
/// <follows>litespec/core/model#compute-proof-statuses-in-the-builder</follows>
sealed class ServeModel : IDisposable
{
    /// <summary>The quiet time after the last watched change before the model rebuilds, in milliseconds.</summary>
    public const int SettleMs = 300;

    /// <summary>The watchers on the record and code roots.</summary>
    readonly List<FileSystemWatcher> watchers = [];

    /// <summary>The roots the watchers cover, replaced when a rebuild reads a changed configuration.</summary>
    List<string> watchedRoots = [];

    /// <summary>The consumer root every rebuild reloads its configuration from.</summary>
    readonly string rootPath;

    /// <summary>Serializes rebuilds, so only one thread rebuilds a dirty model and publishes its snapshot.</summary>
    readonly object rebuildGate = new();

    /// <summary>Serializes judgment bundle loads, so concurrent packets load the bundle once per snapshot.</summary>
    readonly object judgmentGate = new();

    /// <summary>Whether a watched change arrived since the last rebuild.</summary>
    volatile bool dirty;

    /// <summary>The ticks of the last watched change, in coordinated universal time.</summary>
    long lastChangeTicks;

    /// <summary>Whether the watchers were started.</summary>
    bool disposed;

    /// <summary>The last reload failure, or empty when the last reload held.</summary>
    volatile string reloadError = "";

    /// <summary>
    ///     The published snapshot concurrent callers read: one immutable generation of the
    ///     model, its findings and its judgment bundle. A rebuild swaps this reference
    ///     atomically, so a reader sees one whole generation or the next, never a mix.
    /// </summary>
    volatile Snapshot current;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ServeModel"/> class: builds the model
    ///     once and starts the watchers.
    /// </summary>
    /// <param name="config">The consumer configuration the model is built from.</param>
    public ServeModel(ConsumerConfig config)
    {
        rootPath = config.Root;
        current = BuildSnapshot();
        StartWatchers();
    }

    /// <summary>Gets the consumer configuration the published snapshot was built from.</summary>
    public ConsumerConfig Config => current.Config;

    /// <summary>Gets the built project model the tools answer from, read from the published snapshot with no locking.</summary>
    public ProjectModel Model => current.Model;

    /// <summary>Gets the open findings the check tool answers from, read from the published snapshot with no locking.</summary>
    public IReadOnlyList<Finding> Findings => current.Findings;

    /// <summary>Gets the findings waivers cover, kept beside the open findings in the published snapshot.</summary>
    public IReadOnlyList<Finding> Covered => current.Covered;

    /// <summary>Gets the published snapshot: the model, the findings and the judgment bundle of one generation.</summary>
    internal Snapshot CurrentSnapshot => current;

    /// <summary>Gets the last reload failure, or empty when the last reload held.</summary>
    public string ReloadError => reloadError;

    /// <summary>Gets the cached provision catalog judgment retrieval answers from, or null when it is not loaded.</summary>
    internal ProvisionCatalog? JudgmentCatalog => CurrentJudgment()?.Catalog;

    /// <summary>Gets the cached release manifest judgment retrieval answers from, or null when it is not loaded.</summary>
    internal JsonObject? JudgmentManifest => CurrentJudgment()?.Manifest;

    /// <summary>Gets the cached project conventions judgment retrieval answers from.</summary>
    internal IReadOnlyList<ProvisionEntry> JudgmentConventions => CurrentJudgment()?.Conventions ?? [];

    /// <summary>Gets the cached live waivers judgment retrieval answers from.</summary>
    internal IReadOnlyList<WaiverFiles.Waiver> JudgmentWaivers => CurrentJudgment()?.Waivers ?? [];

    /// <summary>Gets the cached record index judgment retrieval answers from, or null when it is not loaded.</summary>
    internal ProvisionRecordIndex? JudgmentIndex => CurrentJudgment()?.Index;

    /// <summary>Gets the backend stack identifier judgment retrieval resolves targets against.</summary>
    internal string JudgmentBackend => CurrentJudgment()?.Backend ?? "";

    /// <summary>
    ///     Gets the judgment bundle of one published snapshot generation, captured with one
    ///     volatile read: a rebuild that publishes the next generation between two judgment
    ///     reads can still swap the bundle under a multi-read caller, so callers that need
    ///     every field from one generation capture <see cref="CurrentSnapshot"/> themselves.
    /// </summary>
    /// <returns>The judgment bundle of the captured generation, or null when it is not loaded.</returns>
    JudgmentBundle? CurrentJudgment()
    {
        var snapshot = current;
        return snapshot.Judgment;
    }

    /// <summary>Gets a value indicating whether a watched change arrived since the last rebuild.</summary>
    internal bool IsDirty => dirty;

    /// <summary>
    ///     Rebuilds the model when a watched change arrived. A call that arrives inside
    ///     the settle window waits out the remaining settle duration, capped at
    ///     <see cref="SettleMs"/>, and then rebuilds, so an immediate post-edit call never
    ///     reads stale state. A watched change that arrives while a rebuild runs, including
    ///     a late watcher event for a change the rebuild already read, starts another
    ///     settle-and-rebuild round, so the call returns only from a model no change
    ///     landed during. A failed reload keeps the last good model and records the
    ///     failure in <see cref="ReloadError"/>, so the next tool call reports it instead
    ///     of answering from the stale snapshot as fresh; the dirty flag stays set, so
    ///     the next call retries the rebuild after the settle window. With no watched
    ///     change, the call returns at once and readers use the published snapshot with
    ///     no locking; with one, a single thread rebuilds under the rebuild gate and
    ///     publishes the new snapshot with one volatile reference swap.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "A failed rebuild restores the dirty flag, keeps the last good snapshot, and records the failure in ReloadError so tool calls surface it instead of answering from stale state.")]
    public void EnsureFresh()
    {
        if (!dirty)
        {
            return;
        }

        lock (rebuildGate)
        {
            while (dirty)
            {
                var elapsed = DateTime.UtcNow - new DateTime(Interlocked.Read(ref lastChangeTicks), DateTimeKind.Utc);
                var remainingMs = SettleMs - elapsed.TotalMilliseconds;

                if (remainingMs > 0)
                {
                    var waitMs = (int)Math.Min(remainingMs, SettleMs);

                    if (waitMs > 0)
                    {
                        Thread.Sleep(waitMs);
                    }
                }

                var changedAt = Interlocked.Read(ref lastChangeTicks);

                // The dirty flag stays set while the rebuild runs, so a concurrent caller
                // that checks it without the gate waits on the gate instead of reading the
                // stale snapshot as fresh; it clears only after the new snapshot publishes
                // with no change landed during the build.
                try
                {
                    current = BuildSnapshot();
                    reloadError = "";
                    RefreshWatchers();
                }
                catch (Exception exception)
                {
                    // Any failure, such as an unreadable file or the FailFast a malformed
                    // consumer raises, leaves the model dirty: the last good snapshot
                    // stays published, ReloadError carries the failure to the next tool
                    // call, and that call retries the rebuild after the settle window.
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
    ///     Loads the judgment retrieval bundle once and keeps it until the next rebuild:
    ///     the release manifest, the backend stack, the provision catalog, the project
    ///     conventions, the live waivers and the record index. A failed load keeps the
    ///     bundle unloaded, so the next call retries it.
    /// </summary>
    /// <returns>True when the bundle is loaded, false when the release cannot be read.</returns>
    internal bool EnsureJudgmentLoaded()
    {
        if (CurrentJudgment() is not null)
        {
            return true;
        }

        lock (judgmentGate)
        {
            while (current.Judgment is null)
            {
                var basis = current;

                JudgmentBundle bundle;

                try
                {
                    var home = LiteSpecHome.RequireRoot();
                    var manifest = LiteSpecHome.ReadManifest(home);
                    var backend = StackSelection.Stacks(manifest)
                        .FirstOrDefault(stack => stack.Kind == "backend" && Config.Stacks.Contains(stack.Id, StringComparer.Ordinal))
                        ?.Id ?? "";
                    var catalog = ProvisionCatalog.Load(home, manifest, Config.Shape, Config.Stacks, Config.Extensions);
                    var conventions = ConventionFiles.Load(Config);
                    var waivers = WaiverFiles.Load(Config, DateOnly.FromDateTime(DateTime.UtcNow));
                    var index = ProvisionRecordIndex.Load(Config);
                    bundle = new JudgmentBundle(catalog, manifest, conventions, waivers, index, backend);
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

    /// <summary>Stops the watchers.</summary>
    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;

        foreach (var watcher in watchers)
        {
            watcher.Dispose();
        }

        watchers.Clear();
        watchedRoots = [];
    }

    /// <summary>Builds one snapshot generation from a fresh read of the consumer configuration: the configuration, the model and its findings, with no judgment bundle loaded yet.</summary>
    /// <returns>The built snapshot, ready to publish with one volatile reference swap.</returns>
    Snapshot BuildSnapshot()
    {
        var fresh = ConsumerConfig.Load(rootPath);
        var model = ModelBuilder.Build(fresh);
        var (findings, covered) = ModelCommand.Collect(model, fresh.Root);
        return new Snapshot(fresh, model, findings, covered, null);
    }

    /// <summary>Marks the model dirty at the current time: the next request rebuilds it after the settle window.</summary>
    internal void MarkDirty() => MarkDirtyAt(DateTime.UtcNow);

    /// <summary>Marks the model dirty at the stated time.</summary>
    /// <param name="atUtc">The time of the watched change, in coordinated universal time.</param>
    internal void MarkDirtyAt(DateTime atUtc)
    {
        Interlocked.Exchange(ref lastChangeTicks, atUtc.Ticks);
        dirty = true;
    }

    /// <summary>Starts one watcher per record and code root that exists.</summary>
    void StartWatchers()
    {
        watchedRoots = WatchedRoots();

        foreach (var root in watchedRoots)
        {
            if (CreateWatcher(root) is { } watcher)
            {
                watchers.Add(watcher);
            }
        }

        Interlocked.Exchange(ref lastChangeTicks, DateTime.UtcNow.Ticks);
    }

    /// <summary>Replaces the watchers when the configuration a rebuild just read names different roots, so a root created after startup is watched from that rebuild on.</summary>
    void RefreshWatchers()
    {
        if (disposed)
        {
            return;
        }

        var desired = WatchedRoots();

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

    /// <summary>Starts one watcher over one root that marks the model dirty on every change outside the build artifact folders.</summary>
    /// <param name="root">The folder to watch, with its subfolders.</param>
    /// <returns>The running watcher, or null when the system will not watch the folder.</returns>
    FileSystemWatcher? CreateWatcher(string root)
    {
        FileSystemWatcher watcher;

        try
        {
            watcher = new FileSystemWatcher(root)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.DirectoryName,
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
        return watcher;
    }

    /// <summary>Marks the model dirty for one watched change, unless the change sits in a build or dependency artifact folder.</summary>
    /// <param name="path">The changed path.</param>
    /// <param name="oldPath">The path a rename moved from, or null for any other change.</param>
    void NoteWatcherChange(string? path, string? oldPath = null)
    {
        if (IsIgnoredArtifactPath(path) && (oldPath is null || IsIgnoredArtifactPath(oldPath)))
        {
            return;
        }

        MarkDirty();
    }

    /// <summary>Whether a path sits in a build or dependency artifact folder whose churn a rebuild must not follow.</summary>
    /// <param name="path">The path to test, or null.</param>
    /// <returns>True when a folder segment names <c>bin</c>, <c>obj</c>, <c>node_modules</c>, <c>.svelte-kit</c>, <c>.vite</c> or <c>.git</c>.</returns>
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
                || segment.Equals(".git", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The roots a change rebuilds the model from: the record roots, the code roots and every configured frontend root.</summary>
    /// <returns>The existing folders to watch, without duplicates.</returns>
    internal List<string> WatchedRoots()
    {
        var roots = new List<string> { Path.Combine(Config.Root, ConsumerRoot.FolderName) };
        roots.AddRange(Config.RecordRoots);
        roots.AddRange(Config.ModulesRoots);
        roots.AddRange(Config.WebApiRoots);
        roots.AddRange(Config.WorkerRoots);
        roots.AddRange(Config.TestRoots);

        foreach (var frontend in Config.Frontends)
        {
            if (frontend.Path.Length == 0)
            {
                continue;
            }

            roots.Add(frontend.RoutesRoot);
            roots.Add(frontend.ModulesRoot);
            roots.Add(frontend.FrameRoot);

            if (frontend.Client is { } client && client.Generated.Length > 0)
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
        }

        if (Config.KernelRoot.Length > 0)
        {
            roots.Add(Config.KernelRoot);
        }

        if (Config.PlatformRoot.Length > 0)
        {
            roots.Add(Config.PlatformRoot);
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

    /// <summary>
    ///     One immutable generation of the warm model: the built model, its open and
    ///     covered findings, and the judgment bundle loaded for that generation, or null
    ///     when no packet has loaded it yet. A rebuild publishes a fresh snapshot with a
    ///     null bundle, which drops the cached bundle of the previous generation.
    /// </summary>
    internal sealed class Snapshot
    {
        /// <summary>Initializes a new instance of the <see cref="Snapshot"/> class.</summary>
        /// <param name="config">The consumer configuration this generation was built from.</param>
        /// <param name="model">The built project model of this generation.</param>
        /// <param name="findings">The open findings of this generation.</param>
        /// <param name="covered">The findings waivers cover in this generation.</param>
        /// <param name="judgment">The judgment bundle loaded for this generation, or null.</param>
        internal Snapshot(ConsumerConfig config, ProjectModel model, IReadOnlyList<Finding> findings, IReadOnlyList<Finding> covered, JudgmentBundle? judgment)
        {
            Config = config;
            Model = model;
            Findings = findings;
            Covered = covered;
            Judgment = judgment;
        }

        /// <summary>Gets the consumer configuration this generation was built from.</summary>
        internal ConsumerConfig Config { get; }

        /// <summary>Gets the built project model of this generation.</summary>
        internal ProjectModel Model { get; }

        /// <summary>Gets the open findings of this generation.</summary>
        internal IReadOnlyList<Finding> Findings { get; }

        /// <summary>Gets the findings waivers cover in this generation.</summary>
        internal IReadOnlyList<Finding> Covered { get; }

        /// <summary>Gets the judgment bundle loaded for this generation, or null when it is not loaded.</summary>
        internal JudgmentBundle? Judgment { get; }

        /// <summary>Gets the provision catalog of the loaded judgment bundle, or null when the bundle is not loaded.</summary>
        internal ProvisionCatalog? Catalog => Judgment?.Catalog;

        /// <summary>Returns this generation with the stated judgment bundle loaded, keeping model and findings.</summary>
        /// <param name="judgment">The judgment bundle to publish with this generation.</param>
        /// <returns>The snapshot to publish in place of this one.</returns>
        internal Snapshot WithJudgment(JudgmentBundle judgment) => new(Config, Model, Findings, Covered, judgment);
    }

    /// <summary>
    ///     The judgment retrieval bundle one snapshot generation carries: the release
    ///     manifest, the backend stack, the provision catalog, the project conventions,
    ///     the live waivers and the record index, loaded together and published together.
    /// </summary>
    internal sealed class JudgmentBundle
    {
        /// <summary>Initializes a new instance of the <see cref="JudgmentBundle"/> class.</summary>
        /// <param name="catalog">The provision catalog for judgment retrieval.</param>
        /// <param name="manifest">The release manifest judgment retrieval reads.</param>
        /// <param name="conventions">The project conventions for judgment retrieval.</param>
        /// <param name="waivers">The live waivers for judgment retrieval.</param>
        /// <param name="index">The record index for judgment retrieval.</param>
        /// <param name="backend">The backend stack identifier judgment retrieval resolves targets against.</param>
        internal JudgmentBundle(
            ProvisionCatalog catalog,
            JsonObject manifest,
            IReadOnlyList<ProvisionEntry> conventions,
            IReadOnlyList<WaiverFiles.Waiver> waivers,
            ProvisionRecordIndex index,
            string backend)
        {
            Catalog = catalog;
            Manifest = manifest;
            Conventions = conventions;
            Waivers = waivers;
            Index = index;
            Backend = backend;
        }

        /// <summary>Gets the provision catalog for judgment retrieval.</summary>
        internal ProvisionCatalog Catalog { get; }

        /// <summary>Gets the release manifest judgment retrieval reads.</summary>
        internal JsonObject Manifest { get; }

        /// <summary>Gets the project conventions for judgment retrieval.</summary>
        internal IReadOnlyList<ProvisionEntry> Conventions { get; }

        /// <summary>Gets the live waivers for judgment retrieval.</summary>
        internal IReadOnlyList<WaiverFiles.Waiver> Waivers { get; }

        /// <summary>Gets the record index for judgment retrieval.</summary>
        internal ProvisionRecordIndex Index { get; }

        /// <summary>Gets the backend stack identifier judgment retrieval resolves targets against.</summary>
        internal string Backend { get; }
    }
}
