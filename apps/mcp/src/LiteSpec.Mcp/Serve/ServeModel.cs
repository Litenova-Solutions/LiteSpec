using System.Text.Json.Nodes;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Rules;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Serve;

/// <summary>
///     The warm project model one serve session answers from: delegates file-watching,
///     settle-window debouncing, and atomic snapshot publication to the shared
///     <see cref="WarmSnapshotService"/>.
/// </summary>
/// <follows>litespec/core/model#compute-proof-statuses-in-the-builder</follows>
sealed class ServeModel : IDisposable
{
    /// <summary>The quiet time after the last watched change before the model rebuilds, in milliseconds.</summary>
    public const int SettleMs = WarmSnapshotService.DefaultSettleMs;

    /// <summary>The shared warm snapshot service backing this serve model.</summary>
    readonly WarmSnapshotService service;

    /// <summary>Whether this instance owns and disposes <see cref="service"/>.</summary>
    readonly bool ownsService;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ServeModel"/> class: builds the model
    ///     once and starts the watchers through <see cref="WarmSnapshotService"/>.
    /// </summary>
    /// <param name="config">The consumer configuration the model is built from.</param>
    /// <param name="onlyModule">Optional module filter scoping the warm snapshot to one module.</param>
    public ServeModel(ConsumerConfig config, string? onlyModule = null)
        : this(new WarmSnapshotService(config, SettleMs, includeTestResults: false, deferInitialBuild: false, onlyModule: onlyModule), ownsService: true)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="ServeModel"/> class over an existing
    ///     shared <see cref="WarmSnapshotService"/>.
    /// </summary>
    /// <param name="service">The shared warm snapshot service.</param>
    /// <param name="ownsService">Whether disposing this instance disposes the shared service.</param>
    internal ServeModel(WarmSnapshotService service, bool ownsService = false)
    {
        this.service = service;
        this.ownsService = ownsService;
    }

    /// <summary>Gets the shared warm snapshot service.</summary>
    internal WarmSnapshotService Service => service;

    /// <summary>Gets the optional module filter this warm model is scoped to, or null for full-repository mode.</summary>
    internal string? OnlyModule => service.OnlyModule;

    /// <summary>Gets the consumer configuration the published snapshot was built from.</summary>
    public ConsumerConfig Config => service.Config;

    /// <summary>Gets the built project model the tools answer from, read from the published snapshot with no locking.</summary>
    public ProjectModel Model => service.Model;

    /// <summary>Gets the open findings the check tool answers from, read from the published snapshot with no locking.</summary>
    public IReadOnlyList<Finding> Findings => service.Findings;

    /// <summary>Gets the findings waivers cover, kept beside the open findings in the published snapshot.</summary>
    public IReadOnlyList<Finding> Covered => service.Covered;

    /// <summary>Gets the published snapshot: the model, the findings and the judgment bundle of one generation.</summary>
    internal Snapshot CurrentSnapshot => service.CurrentSnapshot;

    /// <summary>Gets the last reload failure, or empty when the last reload held.</summary>
    public string ReloadError => service.ReloadError;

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

    /// <summary>Gets a value indicating whether a watched change arrived since the last rebuild.</summary>
    internal bool IsDirty => service.IsDirty;

    /// <summary>Rebuilds the model when a watched change arrived and its settle window has elapsed.</summary>
    public void EnsureFresh() => service.EnsureFresh();

    /// <summary>Loads the judgment retrieval bundle once and keeps it until the next rebuild.</summary>
    /// <returns>True when the bundle is loaded, false when the release cannot be read.</returns>
    internal bool EnsureJudgmentLoaded() => service.EnsureJudgmentLoaded();

    /// <summary>Stops the watchers when this instance owns the underlying service.</summary>
    public void Dispose()
    {
        if (ownsService)
        {
            service.Dispose();
        }
    }

    /// <summary>Marks the model dirty at the current time: the next request rebuilds it after the settle window.</summary>
    internal void MarkDirty() => service.MarkDirty();

    /// <summary>Marks the model dirty at the stated time.</summary>
    /// <param name="atUtc">The time of the watched change, in coordinated universal time.</param>
    internal void MarkDirtyAt(DateTime atUtc) => service.MarkDirtyAt(atUtc);

    /// <summary>Whether a path sits in a build or dependency artifact folder whose churn a rebuild must not follow.</summary>
    /// <param name="path">The path to test, or null.</param>
    /// <returns>True when a folder segment names <c>bin</c>, <c>obj</c>, <c>node_modules</c>, <c>.svelte-kit</c>, <c>.vite</c> or <c>.git</c>.</returns>
    internal static bool IsIgnoredArtifactPath(string? path) => WarmSnapshotService.IsIgnoredArtifactPath(path);

    /// <summary>The roots a change rebuilds the model from: the record roots, the code roots and every configured frontend root.</summary>
    /// <returns>The existing folders to watch, without duplicates.</returns>
    internal List<string> WatchedRoots() => service.WatchedRoots();

    /// <summary>Gets the judgment bundle of one published snapshot generation.</summary>
    /// <returns>The judgment bundle of the captured generation, or null when it is not loaded.</returns>
    JudgmentBundle? CurrentJudgment() => service.CurrentSnapshot.Judgment;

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
        /// <param name="generation">The monotonic generation counter.</param>
        /// <param name="generatedOn">The ISO-8601 UTC timestamp of this generation.</param>
        /// <param name="recordDigests">Per-record SHA-256 freshness digests keyed by record identifier.</param>
        internal Snapshot(
            ConsumerConfig config,
            ProjectModel model,
            IReadOnlyList<Finding> findings,
            IReadOnlyList<Finding> covered,
            JudgmentBundle? judgment,
            long generation = 1,
            string generatedOn = "",
            IReadOnlyDictionary<string, string>? recordDigests = null)
        {
            Config = config;
            Model = model;
            Findings = findings;
            Covered = covered;
            Judgment = judgment;
            Generation = generation;
            GeneratedOn = generatedOn;
            RecordDigests = recordDigests ?? new Dictionary<string, string>(StringComparer.Ordinal);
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

        /// <summary>Gets the monotonic generation number of this snapshot.</summary>
        internal long Generation { get; }

        /// <summary>Gets the ISO-8601 UTC timestamp of this snapshot.</summary>
        internal string GeneratedOn { get; }

        /// <summary>Gets per-record SHA-256 freshness digests keyed by record identifier.</summary>
        internal IReadOnlyDictionary<string, string> RecordDigests { get; }

        /// <summary>Gets the provision catalog of the loaded judgment bundle, or null when the bundle is not loaded.</summary>
        internal ProvisionCatalog? Catalog => Judgment?.Catalog;

        /// <summary>Returns this generation with the stated judgment bundle loaded, keeping model and findings.</summary>
        /// <param name="judgment">The judgment bundle to publish with this generation.</param>
        /// <returns>The snapshot to publish in place of this one.</returns>
        internal Snapshot WithJudgment(JudgmentBundle judgment) =>
            new(Config, Model, Findings, Covered, judgment, Generation, GeneratedOn, RecordDigests);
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
