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

    /// <summary>Whether a watched change arrived since the last rebuild.</summary>
    volatile bool dirty;

    /// <summary>The ticks of the last watched change, in coordinated universal time.</summary>
    long lastChangeTicks;

    /// <summary>Whether the watchers were started.</summary>
    bool disposed;

    /// <summary>The cached provision catalog for judgment retrieval, or null when no packet has loaded it since the last rebuild.</summary>
    ProvisionCatalog? judgmentCatalog;

    /// <summary>The cached release manifest for judgment retrieval, or null when no packet has loaded it since the last rebuild.</summary>
    JsonObject? judgmentManifest;

    /// <summary>The cached project conventions for judgment retrieval.</summary>
    IReadOnlyList<ProvisionEntry> judgmentConventions = [];

    /// <summary>The cached live waivers for judgment retrieval.</summary>
    IReadOnlyList<WaiverFiles.Waiver> judgmentWaivers = [];

    /// <summary>The cached record index for judgment retrieval, or null when no packet has loaded it since the last rebuild.</summary>
    ProvisionRecordIndex? judgmentIndex;

    /// <summary>The backend stack identifier judgment retrieval resolves targets against.</summary>
    string judgmentBackend = "";

    /// <summary>
    ///     Initializes a new instance of the <see cref="ServeModel"/> class: builds the model
    ///     once and starts the watchers.
    /// </summary>
    /// <param name="config">The consumer configuration the model is built from.</param>
    public ServeModel(ConsumerConfig config)
    {
        Config = config;
        Rebuild();
        StartWatchers();
    }

    /// <summary>Gets the consumer configuration the model is built from.</summary>
    public ConsumerConfig Config { get; }

    /// <summary>Gets the built project model the tools answer from.</summary>
    public ProjectModel Model { get; private set; } = null!;

    /// <summary>Gets the open findings the check tool answers from.</summary>
    public IReadOnlyList<Finding> Findings { get; private set; } = [];

    /// <summary>Gets the findings waivers cover, kept beside the open findings.</summary>
    public IReadOnlyList<Finding> Covered { get; private set; } = [];

    /// <summary>Gets the last reload failure, or empty when the last reload held.</summary>
    public string ReloadError { get; private set; } = "";

    /// <summary>Gets the cached provision catalog judgment retrieval answers from, or null when it is not loaded.</summary>
    internal ProvisionCatalog? JudgmentCatalog => judgmentCatalog;

    /// <summary>Gets the cached release manifest judgment retrieval answers from, or null when it is not loaded.</summary>
    internal JsonObject? JudgmentManifest => judgmentManifest;

    /// <summary>Gets the cached project conventions judgment retrieval answers from.</summary>
    internal IReadOnlyList<ProvisionEntry> JudgmentConventions => judgmentConventions;

    /// <summary>Gets the cached live waivers judgment retrieval answers from.</summary>
    internal IReadOnlyList<WaiverFiles.Waiver> JudgmentWaivers => judgmentWaivers;

    /// <summary>Gets the cached record index judgment retrieval answers from, or null when it is not loaded.</summary>
    internal ProvisionRecordIndex? JudgmentIndex => judgmentIndex;

    /// <summary>Gets the backend stack identifier judgment retrieval resolves targets against.</summary>
    internal string JudgmentBackend => judgmentBackend;

    /// <summary>Gets a value indicating whether a watched change arrived since the last rebuild.</summary>
    internal bool IsDirty => dirty;

    /// <summary>
    ///     Rebuilds the model when a watched change arrived. A call that arrives inside
    ///     the settle window waits out the remaining settle duration, capped at
    ///     <see cref="SettleMs"/>, and then rebuilds, so an immediate post-edit call never
    ///     reads stale state. A watched change that arrives while a rebuild runs, including
    ///     a late watcher event for a change the rebuild already read, starts another
    ///     settle-and-rebuild round, so the call returns only from a model no change
    ///     landed during. A failed reload keeps the last good model, so the session
    ///     keeps answering from cache.
    /// </summary>
    public void EnsureFresh()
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
            dirty = false;

            try
            {
                Rebuild();
                ReloadError = "";
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                ReloadError = exception.Message;
                dirty = true;
                lastChangeTicks = DateTime.UtcNow.Ticks;
                return;
            }

            if (dirty || Interlocked.Read(ref lastChangeTicks) != changedAt)
            {
                dirty = true;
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
        if (judgmentCatalog is not null && judgmentManifest is not null && judgmentIndex is not null)
        {
            return true;
        }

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

            judgmentManifest = manifest;
            judgmentBackend = backend;
            judgmentCatalog = catalog;
            judgmentConventions = conventions;
            judgmentWaivers = waivers;
            judgmentIndex = index;
            return true;
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException or JsonException or JsonTextException)
        {
            return false;
        }
    }

    /// <summary>Drops the cached judgment bundle, so the next packet reloads it from disk.</summary>
    void InvalidateJudgment()
    {
        judgmentCatalog = null;
        judgmentManifest = null;
        judgmentConventions = [];
        judgmentWaivers = [];
        judgmentIndex = null;
        judgmentBackend = "";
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
    }

    /// <summary>Builds the model and reads its open findings. A rebuild drops the cached judgment bundle.</summary>
    void Rebuild()
    {
        InvalidateJudgment();
        var model = ModelBuilder.Build(Config);
        var (findings, covered) = ModelCommand.Collect(model, Config.Root);
        Model = model;
        Findings = findings;
        Covered = covered;
    }

    /// <summary>Marks the model dirty at the current time: the next request rebuilds it after the settle window.</summary>
    internal void MarkDirty() => MarkDirtyAt(DateTime.UtcNow);

    /// <summary>Marks the model dirty at the stated time.</summary>
    /// <param name="atUtc">The time of the watched change, in coordinated universal time.</param>
    internal void MarkDirtyAt(DateTime atUtc)
    {
        lastChangeTicks = atUtc.Ticks;
        dirty = true;
    }

    /// <summary>Starts one watcher per record and code root that exists.</summary>
    void StartWatchers()
    {
        foreach (var root in WatchedRoots())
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
                continue;
            }

            watcher.Changed += (_, _) => MarkDirty();
            watcher.Created += (_, _) => MarkDirty();
            watcher.Deleted += (_, _) => MarkDirty();
            watcher.Renamed += (_, _) => MarkDirty();
            watchers.Add(watcher);
        }

        lastChangeTicks = DateTime.UtcNow.Ticks;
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
}
