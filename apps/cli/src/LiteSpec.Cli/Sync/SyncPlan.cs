using System.Runtime.ExceptionServices;
using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.OpenApi;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Readers.Settings;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Cli.Ui;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     The files <c>litespec sync</c> writes: the C# data files every configured .NET target
///     renders in memory from the built model, the TypeScript files every frontend with
///     a client receives beside its client, and the navigation and screen contracts
///     of every Svelte frontend. The command and the sync-drift check share this
///     plan, so the check reports exactly what the command would write.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static partial class SyncPlan
{
    /// <summary>One file the plan renders: its absolute path and its expected text.</summary>
    /// <param name="AbsolutePath">The absolute file path.</param>
    /// <param name="Content">The expected file text with LF line endings.</param>
    public sealed record SyncedFile(string AbsolutePath, string Content);

    /// <summary>One replaced file the plan deletes: the old generated file with the file that replaces it.</summary>
    /// <param name="AbsolutePath">The absolute path of the old file, which exists on disk.</param>
    /// <param name="ReplacedBy">The absolute path of the file that replaces it.</param>
    public sealed record DeletedFile(string AbsolutePath, string ReplacedBy);

    /// <summary>The rendered files with the target errors and non-blocking shape warnings: an invalid target reports and renders nothing.</summary>
    /// <param name="Files">The rendered files in target then module order.</param>
    /// <param name="Deletions">The replaced files that exist on disk, in the order of the files that replace them.</param>
    /// <param name="Errors">The target errors, one per invalid target, in target order.</param>
    /// <param name="Warnings">Non-blocking shape-gate warnings from opt-in ceiling generators that leave exit codes clean.</param>
    /// <param name="SkippedOrphans">Orphan generated files a target error stood the recursive sweep down from deleting, relative to the consumer root with forward slashes and sorted, or null when no sweep was stood down.</param>
    public sealed record Plan(
        IReadOnlyList<SyncedFile> Files,
        IReadOnlyList<DeletedFile> Deletions,
        IReadOnlyList<string> Errors,
        IReadOnlyList<string> Warnings,
        IReadOnlyList<string>? SkippedOrphans = null)
    {
        /// <summary>Initializes a new instance of the <see cref="Plan"/> class with no non-blocking warnings.</summary>
        /// <param name="files">The rendered files in target then module order.</param>
        /// <param name="deletions">The replaced files that exist on disk, in the order of the files that replace them.</param>
        /// <param name="errors">The target errors, one per invalid target, in target order.</param>
        public Plan(IReadOnlyList<SyncedFile> files, IReadOnlyList<DeletedFile> deletions, IReadOnlyList<string> errors)
            : this(files, deletions, errors, [])
        {
        }
    }

    /// <summary>Options controlling filtered, audited, or suppression-bypassed sync plan builds.</summary>
    /// <param name="FilterKind">Optional sync target kind filter.</param>
    /// <param name="FilterModule">Optional kebab-case or PascalCase module filter.</param>
    /// <param name="FilterRecord">Optional record identifier filter.</param>
    /// <param name="BypassSuppression">When true, renderers emit files even when hand-written suppressors exist.</param>
    /// <param name="AuditSink">Optional sink collecting per-record generated/suppressed/refused entries.</param>
    /// <param name="DeletedPaths">Optional set of full file paths deleted during an adoption pass so in-memory code indices ignore them.</param>
    /// <param name="DotnetOnly">When true, skips non-dotnet sync targets and frontend client/browser rendering.</param>
    /// <param name="SkipDeletions">When true, skips orphan deletion scanning.</param>
    public sealed record SyncBuildOptions(
        string? FilterKind = null,
        string? FilterModule = null,
        string? FilterRecord = null,
        bool BypassSuppression = false,
        List<SyncAuditEntry>? AuditSink = null,
        IReadOnlySet<string>? DeletedPaths = null,
        bool DotnetOnly = false,
        bool SkipDeletions = false);

    /// <summary>Whether <paramref name="filePath"/> was deleted in the active adoption pass.</summary>
    /// <param name="filePath">The candidate source file path.</param>
    /// <returns>True when the path belongs to <see cref="SyncBuildOptions.DeletedPaths"/>.</returns>
    internal static bool IsDeletedPath(string? filePath) =>
        filePath is { Length: > 0 }
        && CurrentOptions.DeletedPaths is { Count: > 0 } deleted
        && deleted.Contains(Path.GetFullPath(filePath));

    /// <summary>One audit entry reported by <c>litespec sync --audit</c>.</summary>
    /// <param name="Kind">The sync target kind.</param>
    /// <param name="Module">The module or frontend name.</param>
    /// <param name="RecordId">The record identifier.</param>
    /// <param name="TargetPath">The expected output file path relative to the consumer root.</param>
    /// <param name="Status">One of generated, suppressed, shape-refused, or unconfigured.</param>
    /// <param name="SuppressorPath">The repo-relative path of the hand-written file suppressing generation, if any.</param>
    /// <param name="Trigger">The suppression or refusal trigger.</param>
    /// <param name="Reason">Optional detail explaining why the file was suppressed or refused.</param>
    public sealed record SyncAuditEntry(
        string Kind,
        string Module,
        string RecordId,
        string TargetPath,
        string Status,
        string? SuppressorPath = null,
        string? Trigger = null,
        string? Reason = null);

    /// <summary>Async-local active build options read by renderers during <see cref="Build(ProjectModel, SyncBuildOptions)"/>, so parallel target renders on worker threads observe the same options as the sequential pass they replace.</summary>
    private static readonly AsyncLocal<SyncBuildOptions?> CurrentOptionsSlot = new();

    /// <summary>Async-local per-target audit buffer of the parallel render running on this execution context, or null outside one. Entries recorded inside a target render land in that target's buffer and merge into the caller's sink in target order, so the sink order matches the sequential pass exactly.</summary>
    private static readonly AsyncLocal<List<SyncAuditEntry>?> AuditBufferSlot = new();

    /// <summary>Async-local per-build memoization cache shared by the parallel target renders of one <see cref="Build(ProjectModel, SyncBuildOptions)" /> pass, or null outside one. Whole-model indexes a renderer would otherwise rebuild per record live here for the pass only, so a later build (a bypass pass, an adoption pass) never reuses a stale index.</summary>
    private static readonly AsyncLocal<BuildMemoCache?> MemoSlot = new();

    /// <summary>The sentinel stored for a memoized null result.</summary>
    private static readonly object MemoNull = new();

    /// <summary>The per-build memoization values keyed by lookup name.</summary>
    private sealed class BuildMemoCache
    {
        /// <summary>Gets the gate guarding the memoization values.</summary>
        public object Gate { get; } = new();

        /// <summary>Gets the memoized values by lookup name.</summary>
        public Dictionary<string, object?> Values { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>Gets the active sync build options for the current build pass.</summary>
    internal static SyncBuildOptions CurrentOptions => CurrentOptionsSlot.Value ?? new SyncBuildOptions();

    /// <summary>Returns the memoized value of one per-build lookup, computing and storing it on first use in the active build pass. Outside a build pass the factory runs uncached, so direct renderer calls keep their exact behavior. A factory that throws stores nothing, so the next caller retries the computation. The disk state a build reads does not change while the build renders, so a value computed once stays exact for the whole pass.</summary>
    /// <typeparam name="T">The memoized value type.</typeparam>
    /// <param name="key">The lookup name, unique per computed index.</param>
    /// <param name="factory">Computes the value on a cache miss.</param>
    /// <returns>The memoized value.</returns>
    internal static T Memoize<T>(string key, Func<T> factory)
    {
        var cache = MemoSlot.Value;

        if (cache is null)
        {
            return factory();
        }

        lock (cache.Gate)
        {
            if (cache.Values.TryGetValue(key, out var held))
            {
                return held is null || ReferenceEquals(held, MemoNull) ? default! : (T)held;
            }

            var value = factory();
            cache.Values[key] = value is null ? MemoNull : value;
            return value;
        }
    }

    /// <summary>The parsed root of one C# file from the shared parse cache, or null when the file cannot be read. Callers that parse a file per record share one parse per last-write timestamp instead of re-reading and re-parsing it on every call.</summary>
    /// <param name="absolutePath">The absolute C# source path.</param>
    /// <returns>The syntax root, or null when the file cannot be read.</returns>
    internal static Microsoft.CodeAnalysis.SyntaxNode? CachedCSharpRootOf(string absolutePath) =>
        SyncAudit.CachedCSharpRootOf(absolutePath);

    /// <summary>Records an audit entry when an audit sink is attached to the active sync build. Inside a parallel target render the entry goes to that target's buffer under its lock; outside one it appends to the sink under the sink lock.</summary>
    /// <param name="entry">The audit entry to append.</param>
    internal static void RecordAudit(SyncAuditEntry entry)
    {
        if (AuditBufferSlot.Value is { } buffer)
        {
            lock (buffer)
            {
                buffer.Add(entry);
            }

            return;
        }

        var sink = CurrentOptionsSlot.Value?.AuditSink;

        if (sink is null)
        {
            return;
        }

        lock (sink)
        {
            sink.Add(entry);
        }
    }

    /// <summary>Whether the current sync build matches the given module name (case-insensitive kebab or Pascal).</summary>
    /// <param name="module">The module name to test.</param>
    /// <returns>True when no module filter is set or the filter matches.</returns>
    internal static bool MatchesModuleFilter(string module)
    {
        var filter = CurrentOptions.FilterModule;
        if (string.IsNullOrWhiteSpace(filter))
        {
            return true;
        }

        return string.Equals(module, filter, StringComparison.OrdinalIgnoreCase)
            || string.Equals(SyncNaming.Pascal(module), filter, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether the current sync build matches the given record identifier.</summary>
    /// <param name="recordId">The record identifier to test.</param>
    /// <returns>True when no record filter is set or the filter matches.</returns>
    internal static bool MatchesRecordFilter(string recordId)
    {
        var filter = CurrentOptions.FilterRecord;
        return string.IsNullOrWhiteSpace(filter)
            || string.Equals(recordId, filter, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Derives all applicable convention-driven sync targets from the project model.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The derived sync targets in canonical order.</returns>
    public static IReadOnlyList<SyncTarget> DeriveTargets(ProjectModel model) => DeriveTargets(model.Config);

    /// <summary>Derives all applicable convention-driven sync targets from the consumer configuration.</summary>
    /// <param name="config">The loaded consumer configuration.</param>
    /// <returns>The derived sync targets in canonical order.</returns>
    internal static IReadOnlyList<SyncTarget> DeriveTargets(ConsumerConfig config)
    {
        if (string.Equals(config.Shape, "records-only", StringComparison.Ordinal))
        {
            return [];
        }

        var targets = new List<SyncTarget>();
        var product = DeriveProductNamespace(config);
        var persistence = PersistenceResolution.Resolve(config);
        var dialect = persistence.Dialect;

        if (config.Stacks.Contains("dotnet", StringComparer.OrdinalIgnoreCase))
        {
            var modulePath = $"apps/api/src/Modules/{product}.{{Module}}";
            var moduleNamespace = $"{product}.{{Module}}";

            void AddModule(string kind) => targets.Add(new SyncTarget(kind, "dotnet", modulePath, moduleNamespace, dialect));

            AddModule("refusal-codes");
            AddModule("permissions");
            AddModule("event-decisions");
            AddModule("closed-sets");
            AddModule("module-wiring");
            AddModule("outbox-wiring");
            AddModule("telemetry-wiring");
            AddModule("persistence-registry");
            AddModule("aggregate-transitions");
            AddModule("typed-ids");
            AddModule("aggregate-states");
            AddModule("aggregate-transition-guards");
            AddModule("domain-events");
            AddModule("domain-exceptions");
            AddModule("contract-events");
            AddModule("rule-tables");
            AddModule("use-case-messages");
            AddModule("validators");
            AddModule("pipeline-definitions");
            AddModule("parsers");
            AddModule("context-loaders");
            AddModule("command-handlers");
            AddModule("sweep-persistence");
            AddModule("query-handlers");
            AddModule("reaction-dispatch");
            AddModule("process-dispatch");
            AddModule("recurring-jobs");
            AddModule("notifications");
            AddModule("settings-accessors");

            if (dialect == "efcore")
            {
                AddModule("efcore-repositories");
                AddModule("efcore-configurations");
            }
            else
            {
                AddModule("marten-repositories");
                AddModule("marten-configurations");
            }

            AddModule("read-models");
            AddModule("read-model-projectors");
            AddModule("cross-module-readers");
            AddModule("scope-owners-and-erasers");

            if (StoredContractsTarget(config, product, dialect) is { } storedContracts)
            {
                targets.Add(storedContracts);
            }

            AddModule("webapi-transport");
            AddModule("external-systems");

            if (config.Extensions.Contains("ai-mcp", StringComparer.OrdinalIgnoreCase))
            {
                AddModule("mcp-tools");
            }

            targets.Add(new SyncTarget("cast", "dotnet", $"apps/api/src/{product}.Platform/Http", $"{product}.Platform.Http", dialect));
            targets.Add(new SyncTarget("calculation-examples", "dotnet", $"apps/api/tests/{product}.{{Module}}.UnitTests/Calculations", $"{product}.{{Module}}.UnitTests.Calculations", dialect));
            targets.Add(new SyncTarget("scenario-harness", "dotnet", $"apps/api/tests/{product}.IntegrationTests/Support", $"{product}.IntegrationTests.Support", dialect));
            targets.Add(new SyncTarget("scenario-tests", "dotnet", $"apps/api/tests/{product}.IntegrationTests/{{Module}}/Scenarios", $"{product}.IntegrationTests.{{Module}}.Scenarios", dialect));
            targets.Add(ResolveWithheldTarget(
                config.Root,
                new SyncTarget("withheld-tests", "dotnet", $".litespec/proof/withheld/{product}.WithheldTests", $"{product}.WithheldTests", dialect)));
        }

        if (config.Stacks.Contains("svelte", StringComparer.OrdinalIgnoreCase))
        {
            var svelteFrontends = config.Frontends.Where(frontend => frontend.Platform == "svelte").ToList();
            if (svelteFrontends.Count == 0)
            {
                targets.Add(new SyncTarget("svelte-use-case-hooks", "svelte", "apps/web/src/lib/hooks", "", ""));
                targets.Add(new SyncTarget("screen-data-slices", "svelte", "apps/web/src/lib/screens/{screen}", "", ""));
                targets.Add(new SyncTarget("screen-forms", "svelte", "apps/web/src/lib/screens/{screen}", "", ""));
                targets.Add(new SyncTarget("screen-shells", "svelte", "apps/web/src/lib/screens/{screen}", "", ""));
                targets.Add(new SyncTarget("browser-scenario-harness", "svelte", "apps/web/tests/scenarios", "", ""));
                targets.Add(new SyncTarget("cast", "svelte", "apps/web/src/lib/app/dev", "", ""));
            }
            else
            {
                var sharedHooks = config.DeclaredApiClientRoot is not null;
                var hooksEmitted = false;
                foreach (var frontend in svelteFrontends)
                {
                    var rel = PathText.Relative(config.Root, frontend.Path).Replace('\\', '/').TrimEnd('/');
                    if (!sharedHooks || !hooksEmitted)
                    {
                        targets.Add(new SyncTarget("svelte-use-case-hooks", "svelte", $"{rel}/src/lib/hooks", "", ""));
                        hooksEmitted = true;
                    }
                    targets.Add(new SyncTarget("screen-data-slices", "svelte", $"{rel}/src/lib/screens/{{screen}}", "", ""));
                    targets.Add(new SyncTarget("screen-forms", "svelte", $"{rel}/src/lib/screens/{{screen}}", "", ""));
                    targets.Add(new SyncTarget("screen-shells", "svelte", $"{rel}/src/lib/screens/{{screen}}", "", ""));
                    targets.Add(new SyncTarget("browser-scenario-harness", "svelte", $"{rel}/tests/scenarios", "", ""));
                    targets.Add(new SyncTarget("cast", "svelte", $"{rel}/src/lib/app/dev", "", ""));
                }
            }
        }

        return targets;
    }

    /// <summary>Derives the PascalCase product root namespace from <c>project.name</c>, kernel root, or module folders.</summary>
    /// <param name="config">The loaded consumer configuration.</param>
    /// <returns>The PascalCase product namespace stem.</returns>
    internal static string DeriveProductNamespace(ConsumerConfig config)
    {
        if (!string.IsNullOrWhiteSpace(config.KernelRoot))
        {
            var leaf = Path.GetFileName(config.KernelRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (leaf.EndsWith(".Kernel", StringComparison.Ordinal) && leaf.Length > ".Kernel".Length && !leaf.Contains('*', StringComparison.Ordinal))
            {
                return leaf[..^".Kernel".Length];
            }
        }

        foreach (var moduleRoot in config.ModulesRoots)
        {
            var leaf = Path.GetFileName(moduleRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            var dot = leaf.IndexOf('.');
            if (dot > 0 && !leaf[..dot].Contains('*', StringComparison.Ordinal))
            {
                return leaf[..dot];
            }
        }

        if (!string.IsNullOrWhiteSpace(config.ProjectName))
        {
            var sanitized = string.Concat(
                config.ProjectName
                    .Split([' ', '\t', '-', '_', '.', '/'], StringSplitOptions.RemoveEmptyEntries)
                    .Select(part => new string(part.Where(char.IsLetterOrDigit).ToArray()))
                    .Where(part => part.Length > 0)
                    .Select(SyncNaming.Pascal));
            if (sanitized.Length > 0)
            {
                return sanitized;
            }
        }

        return "App";
    }

    /// <summary>The derived stored-contracts target: the product-level catalog belongs to the Platform project when one stands on disk, else to the single modules project when the project keeps one, and otherwise no target derives, so the catalog never lands in an orphan product folder under <c>Modules/</c> that no project file anchors.</summary>
    /// <param name="config">The loaded consumer configuration.</param>
    /// <param name="product">The PascalCase product namespace stem.</param>
    /// <param name="dialect">The persistence dialect of the derived dotnet targets.</param>
    /// <returns>The stored-contracts target, or null when neither project stands on disk.</returns>
    private static SyncTarget? StoredContractsTarget(ConsumerConfig config, string product, string dialect)
    {
        if (config.ModulesRoots.Count == 1
            && SourceRoots.IsSingleModulesProject(config.ModulesRoots[0])
            && Directory.Exists(config.ModulesRoots[0]))
        {
            return PersistenceTargetOf(config, config.ModulesRoots[0], dialect);
        }

        foreach (var platformFolder in PlatformFolderCandidatesOf(config, product))
        {
            if (IsPlatformFolder(platformFolder)
                && !ModulesReferencePlatform(config, platformFolder)
                && PersistenceTargetOf(config, platformFolder, dialect) is { } platformTarget)
            {
                return platformTarget;
            }
        }

        if (string.Equals(product, "__NAMESPACE__", StringComparison.Ordinal))
        {
            return new SyncTarget(
                "stored-contracts",
                "dotnet",
                $"apps/api/src/{product}.Platform/Persistence",
                $"{product}.Platform.Persistence",
                dialect);
        }

        return null;
    }

    /// <summary>Whether separate module projects under <c>Modules/</c> reference the Platform project (so Platform cannot compile a cross-module <c>typeof</c> catalog without a circular project dependency).</summary>
    /// <param name="config">The loaded consumer configuration.</param>
    /// <param name="platformFolder">The candidate Platform project folder.</param>
    /// <returns>True when at least one module project file references the Platform project.</returns>
    private static bool ModulesReferencePlatform(ConsumerConfig config, string platformFolder)
    {
        var platformCsproj = Directory.EnumerateFiles(platformFolder, "*.csproj").FirstOrDefault();
        if (platformCsproj is null)
        {
            return false;
        }

        var platformFileName = Path.GetFileName(platformCsproj);
        var modulesContainer = Path.Combine(config.Root, "apps", "api", "src", "Modules");
        if (!Directory.Exists(modulesContainer))
        {
            return false;
        }

        try
        {
            foreach (var csproj in Directory.EnumerateFiles(modulesContainer, "*.csproj", SearchOption.AllDirectories))
            {
                if (File.ReadAllText(csproj).Contains(platformFileName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        return false;
    }

    /// <summary>Whether a candidate Platform folder exists and is not merely a cast-only Http output folder created by an earlier cast sync in a repository without a Platform project.</summary>
    /// <param name="folder">The absolute candidate project folder.</param>
    /// <returns>True when the folder exists as a Platform project root.</returns>
    private static bool IsPlatformFolder(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return false;
        }

        try
        {
            var files = Directory.GetFiles(folder);
            var dirs = Directory.GetDirectories(folder);
            if (files.Length == 0
                && dirs.Length == 1
                && string.Equals(Path.GetFileName(dirs[0]), "Http", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>The stored-contracts target at one project folder: its <c>Persistence</c> subfolder with the folder leaf as the namespace stem, or null when the folder sits outside the consumer root.</summary>
    /// <param name="config">The loaded consumer configuration.</param>
    /// <param name="folder">The absolute project folder holding the target.</param>
    /// <param name="dialect">The persistence dialect of the derived dotnet targets.</param>
    /// <returns>The stored-contracts target at the folder, or null when the folder names no usable relative path.</returns>
    private static SyncTarget? PersistenceTargetOf(ConsumerConfig config, string folder, string dialect)
    {
        var leaf = FolderLeafOf(folder);
        var relative = PathText.Relative(config.Root, folder).Replace('\\', '/').TrimEnd('/');

        if (leaf.Length == 0
            || relative.Length == 0
            || relative.StartsWith("../", StringComparison.Ordinal)
            || string.Equals(relative, "..", StringComparison.Ordinal))
        {
            return null;
        }

        return new SyncTarget(
            "stored-contracts",
            "dotnet",
            $"{relative}/Persistence",
            $"{leaf}.Persistence",
            dialect);
    }

    /// <summary>The candidate Platform project folders in preference order: the configured platform root (expanded when it names a folder pattern, with the product Platform folder first), then the convention <c>apps/api/src/{Product}.Platform</c> folder. The caller keeps the first candidate that stands on disk, so a configured root that is absent never hides a convention folder that exists.</summary>
    /// <param name="config">The loaded consumer configuration.</param>
    /// <param name="product">The PascalCase product namespace stem.</param>
    /// <returns>The candidate Platform folder paths, most preferred first.</returns>
    private static List<string> PlatformFolderCandidatesOf(ConsumerConfig config, string product)
    {
        var candidates = new List<string>();

        void Add(string? folder)
        {
            if (!string.IsNullOrWhiteSpace(folder)
                && !candidates.Contains(folder, StringComparer.OrdinalIgnoreCase))
            {
                candidates.Add(folder);
            }
        }

        var configured = config.PlatformRoot;

        if (!string.IsNullOrWhiteSpace(configured)
            && !configured.Contains('*', StringComparison.Ordinal))
        {
            Add(string.IsNullOrWhiteSpace(config.Root)
                ? Path.GetFullPath(configured)
                : Path.GetFullPath(configured, config.Root));
        }
        else if (!string.IsNullOrWhiteSpace(configured))
        {
            var fullPattern = string.IsNullOrWhiteSpace(config.Root)
                ? Path.GetFullPath(configured)
                : Path.GetFullPath(configured, config.Root);
            var leafPattern = FolderLeafOf(fullPattern);
            var star = leafPattern.IndexOf('*');
            var parent = Path.GetDirectoryName(fullPattern);

            if (star >= 0
                && parent is { Length: > 0 }
                && !parent.Contains('*', StringComparison.Ordinal)
                && Directory.Exists(parent))
            {
                var prefix = leafPattern[..star];
                var suffix = leafPattern[(star + 1)..];
                var preferredLeaf = $"{product}.Platform";

                foreach (var folder in Directory.GetDirectories(parent)
                    .Where(folder =>
                    {
                        var leaf = FolderLeafOf(folder);
                        return leaf.StartsWith(prefix, StringComparison.Ordinal)
                            && leaf.EndsWith(suffix, StringComparison.Ordinal);
                    })
                    .OrderBy(folder => string.Equals(FolderLeafOf(folder), preferredLeaf, StringComparison.Ordinal) ? 0 : 1)
                    .ThenBy(folder => FolderLeafOf(folder), StringComparer.Ordinal))
                {
                    Add(folder);
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(config.Root))
        {
            Add(Path.GetFullPath(Path.Combine(config.Root, "apps", "api", "src", $"{product}.Platform")));
        }

        return candidates;
    }

    /// <summary>The leaf folder name of one absolute folder path, without a trailing separator.</summary>
    /// <param name="folder">The absolute folder path.</param>
    /// <returns>The leaf folder name, or empty when the path names none.</returns>
    private static string FolderLeafOf(string folder) =>
        Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) ?? string.Empty;

    /// <summary>Renders every configured target and every frontend client in memory from the built model.</summary>
    /// <param name="model">The built project model the files render from.</param>
    /// <returns>The rendered files with the target errors and non-blocking warnings.</returns>
    public static Plan Build(ProjectModel model) => Build(model, new SyncBuildOptions());

    /// <summary>Renders configured targets in memory from the built model under the given build options.</summary>
    /// <param name="model">The built project model the files render from.</param>
    /// <param name="options">Optional filtering, bypass, and audit options.</param>
    /// <returns>The rendered files with the target errors and non-blocking warnings.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "A parallel target render failure is captured on its worker and rethrown unchanged in target order during the ordered merge, so the plan reports the first failing target exactly as the sequential pass did.")]
    public static Plan Build(ProjectModel model, SyncBuildOptions options)
    {
        var previous = CurrentOptionsSlot.Value;
        var previousMemo = MemoSlot.Value;
        CurrentOptionsSlot.Value = options;
        MemoSlot.Value = new BuildMemoCache();
        try
        {
            var files = new List<SyncedFile>();
            var errors = new List<string>();
            var warnings = new List<string>();

            var targets = model.Config.Sync.Count > 0 ? model.Config.Sync : DeriveTargets(model);
            var anchor = new ProjectFileAnchor(model.Config.Root);

            // Independent targets render in parallel into per-target slots, then merge
            // in the original target order below, so the plan stays byte-identical to
            // the sequential pass: files, errors, warnings, and audit entries keep
            // target order regardless of which worker finished first. The cheap
            // target filters run first, in order, over the declared targets.
            var selected = new List<SyncTarget>();

            foreach (var target in targets)
            {
                if (!string.IsNullOrWhiteSpace(options.FilterKind)
                    && !string.Equals(target.Kind, options.FilterKind, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(options.FilterModule)
                    && !target.Path.Contains("{Module}", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (options.DotnetOnly && target.Stack != "dotnet")
                {
                    continue;
                }

                // Targets of other stacks belong to other tools. A dotnet or svelte
                // target whose kind belongs to the other stack fails validation
                // below instead of being skipped silently.
                if (target.Stack is not ("dotnet" or "svelte"))
                {
                    continue;
                }

                selected.Add(target);
            }

            var slots = new TargetRender[selected.Count];

            for (var index = 0; index < slots.Length; index++)
            {
                slots[index] = new TargetRender();
            }

            Parallel.For(
                0,
                selected.Count,
                index =>
                {
                    CurrentOptionsSlot.Value = options;
                    var slot = slots[index];
                    var target = selected[index];
                    var previousBuffer = AuditBufferSlot.Value;
                    AuditBufferSlot.Value = slot.AuditEntries;

                    try
                    {
                        var effectiveTarget = string.Equals(target.Kind, "withheld-tests", StringComparison.OrdinalIgnoreCase)
                            ? ResolveWithheldTarget(model.Config.Root, target)
                            : target;
                        slot.EffectiveTarget = effectiveTarget;

                        if (Validate(model.Config, effectiveTarget, out var error) is false)
                        {
                            slot.ValidationError = error;
                            return;
                        }

                        slot.Files = RenderTarget(model, effectiveTarget, slot.Errors, slot.Warnings);
                    }
                    catch (Exception exception)
                    {
                        slot.Exception = exception;
                    }
                    finally
                    {
                        AuditBufferSlot.Value = previousBuffer;
                    }
                });

            foreach (var slot in slots)
            {
                if (slot.Exception is not null)
                {
                    ExceptionDispatchInfo.Capture(slot.Exception).Throw();
                }

                if (slot.ValidationError is not null)
                {
                    errors.Add(slot.ValidationError);
                    continue;
                }

                errors.AddRange(slot.Errors);
                warnings.AddRange(slot.Warnings);

                var rendered = slot.Files;
                var effectiveTarget = slot.EffectiveTarget!;

                if (!string.IsNullOrWhiteSpace(options.FilterModule))
                {
                    var pascal = SyncNaming.Pascal(options.FilterModule);
                    var kebab = options.FilterModule.ToLowerInvariant();
                    rendered = rendered
                        .Where(file => file.AbsolutePath.Contains(pascal, StringComparison.OrdinalIgnoreCase)
                            || file.AbsolutePath.Contains(kebab, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                }

                if (effectiveTarget.Stack == "dotnet")
                {
                    rendered = rendered
                        .Where(file => !file.AbsolutePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                            || anchor.Allows(file.AbsolutePath))
                        .ToList();
                }

                if (options.AuditSink is { } auditSink)
                {
                    lock (auditSink)
                    {
                        auditSink.AddRange(slot.AuditEntries);

                        foreach (var file in rendered)
                        {
                            var rel = Path.GetRelativePath(model.Config.Root, file.AbsolutePath).Replace('\\', '/');
                            auditSink.Add(new SyncAuditEntry(
                                effectiveTarget.Kind,
                                options.FilterModule ?? "",
                                "",
                                rel,
                                "generated"));
                        }
                    }
                }

                files.AddRange(rendered);
            }

            if (string.IsNullOrWhiteSpace(options.FilterKind)
                && string.IsNullOrWhiteSpace(options.FilterModule)
                && !options.DotnetOnly)
            {
                files.AddRange(RenderFrontends(model));
                files.AddRange(RenderBrowserFrontends(model, errors));
            }

            CheckPathCollisions(files, model.Config.Root, errors);

            List<DeletedFile> deletions;
            IReadOnlyList<string> skippedOrphans;

            if (options.SkipDeletions)
            {
                deletions = [];
                skippedOrphans = [];
            }
            else
            {
                deletions = DeletionsOf(model, files, errors, out skippedOrphans);
            }

            // Blocking self-check: every rendered generated C# file must carry the unified
            // header, a nullable directive, zero nested types, no placeholder summary, and a
            // trace mark. It runs after deletions are collected so a self-check failure does
            // not stand the recursive orphan sweep down. Bypass and deletion-skipping
            // passes (audit and adoption builds) never write these files, so they skip
            // the self-check entirely.
            if (!options.BypassSuppression && !options.SkipDeletions)
            {
                errors.AddRange(SyncVerifyRunner.SelfCheckFiles(files, model.Config.Root));
            }

            return new Plan(files, deletions, errors, warnings, skippedOrphans);
        }
        finally
        {
            CurrentOptionsSlot.Value = previous;
            MemoSlot.Value = previousMemo;
        }
    }

    /// <summary>Validates that no two rendered files in one sync plan claim the same case-insensitive output path.</summary>
    /// <param name="files">The rendered files collected across all targets and frontends.</param>
    /// <param name="root">The consumer root used to display relative paths in diagnostics.</param>
    /// <param name="errors">The error list receiving collision diagnostics.</param>
    internal static void CheckPathCollisions(IReadOnlyList<SyncedFile> files, string root, List<string> errors)
    {
        var seen = new Dictionary<string, SyncedFile>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in files)
        {
            var normalized = string.IsNullOrWhiteSpace(file.AbsolutePath)
                ? file.AbsolutePath
                : Path.GetFullPath(file.AbsolutePath);

            if (seen.TryGetValue(normalized, out var existing))
            {
                var display = !string.IsNullOrWhiteSpace(root) && Path.IsPathRooted(normalized)
                    ? Path.GetRelativePath(root, normalized).Replace('\\', '/')
                    : normalized.Replace('\\', '/');
                var kind = string.Equals(existing.Content, file.Content, StringComparison.Ordinal)
                    ? "duplicate identical output"
                    : "conflicting output content";
                errors.Add($"sync-path-collision: '{display}' is claimed by multiple sync targets ({kind}).");
                continue;
            }

            seen[normalized] = file;
        }
    }

    /// <summary>One parallel target render slot: the files, errors, and warnings of one target, merged in target order after every slot finishes.</summary>
    private sealed class TargetRender
    {
        /// <summary>Gets or sets the rendered files of the target, in module order.</summary>
        public List<SyncedFile> Files { get; set; } = [];

        /// <summary>Gets the target errors rendered into this slot, in render order.</summary>
        public List<string> Errors { get; } = [];

        /// <summary>Gets the non-blocking warnings rendered into this slot, in render order.</summary>
        public List<string> Warnings { get; } = [];

        /// <summary>Gets or sets the validated target with any withheld folder resolved.</summary>
        public SyncTarget? EffectiveTarget { get; set; }

        /// <summary>Gets or sets the validation error when the target named an unsupported kind, stack, or path combination.</summary>
        public string? ValidationError { get; set; }

        /// <summary>Gets or sets the exception the render raised outside the handled contract errors, rethrown in target order during the merge.</summary>
        public Exception? Exception { get; set; }

        /// <summary>Gets the audit entries the render recorded into this slot's buffer, in record order, merged into the sink before the generated entries of the target.</summary>
        public List<SyncAuditEntry> AuditEntries { get; } = [];
    }

    /// <summary>Builds the deterministic <c>.litespec/generated/litespec-model.json</c> Roslyn <c>AdditionalFiles</c> bridge for the project model.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The rendered model bridge file.</returns>
    internal static SyncedFile BuildModelBridge(ProjectModel model) =>
        ModelBridgeRenderer.BuildFile(model);

    /// <summary>Whether the target names a supported kind, stack, and path combination.</summary>
    /// <param name="config">The consumer configuration used to validate frontend-relative paths.</param>
    /// <param name="target">The declared target.</param>
    /// <param name="error">The target error when the combination is unsupported.</param>
    /// <returns>True when the target renders; otherwise false.</returns>
    private static bool Validate(ConsumerConfig config, SyncTarget target, out string? error)
    {
        error = null;

        if (!SyncTarget.IsKnownKind(target.Kind))
        {
            error = $"Sync target kind '{target.Kind}' is unknown; use {string.Join(", ", SyncTarget.AllowedKinds.Take(SyncTarget.AllowedKinds.Count - 1))} or {SyncTarget.AllowedKinds[^1]}.";
            return false;
        }

        if (target.Kind is "svelte-use-case-hooks" or "browser-scenario-harness"
            or "screen-data-slices" or "screen-forms" or "screen-shells")
        {
            if (target.Stack != "svelte")
            {
                error = $"Sync target '{target.Kind}' does not support stack '{target.Stack}'; use svelte.";
                return false;
            }

            return ValidateCeilingTarget(config, target, out error);
        }

        if (target.Kind is "efcore-repositories" or "use-case-messages" or "webapi-transport" or "scenario-harness"
            or "validators" or "parsers" or "settings-accessors" or "aggregate-transition-guards" or "mcp-tools"
            or "read-model-projectors" or "cross-module-readers" or "scope-owners-and-erasers" or "outbox-wiring"
            or "reaction-dispatch" or "recurring-jobs" or "telemetry-wiring" or "scenario-tests"
            or "command-handlers" or "sweep-persistence" or "query-handlers" or "external-systems" or "notifications")
        {
            if (target.Stack != "dotnet")
            {
                error = $"Sync target '{target.Kind}' does not support stack '{target.Stack}'; use dotnet.";
                return false;
            }

            if (target.Namespace.Length == 0)
            {
                error = $"Sync target '{target.Kind}' for stack '{target.Stack}' names no namespace.";
                return false;
            }

            return true;
        }

        if (target.Kind == "cast")
        {
            if (target.Stack is not ("dotnet" or "svelte"))
            {
                error = $"Sync target 'cast' does not support stack '{target.Stack}'; use dotnet or svelte.";
                return false;
            }

            if (target.Stack == "dotnet" && target.Namespace.Length == 0)
            {
                error = $"Sync target '{target.Kind}' for stack '{target.Stack}' names no namespace.";
                return false;
            }

            return true;
        }

        if (target.Stack is not "dotnet")
        {
            error = $"Sync target stack '{target.Stack}' is unknown; use dotnet.";
            return false;
        }

        if (target.Namespace.Length == 0)
        {
            error = $"Sync target '{target.Kind}' for stack '{target.Stack}' names no namespace.";
            return false;
        }

        return true;
    }

    /// <summary>Renders one validated sync target.</summary>
    /// <param name="model">The built project model the files render from.</param>
    /// <param name="target">The validated target.</param>
    /// <param name="errors">The target error list that receives sync-time contract errors.</param>
    /// <param name="warnings">The non-blocking warning list that receives opt-in shape-gate skips.</param>
    /// <returns>The rendered files in module or target order.</returns>
    private static List<SyncedFile> RenderTarget(ProjectModel model, SyncTarget target, List<string> errors, List<string> warnings)
    {
        var profile = string.Equals(Environment.GetEnvironmentVariable("LITESPEC_SYNC_PROFILE"), "1", StringComparison.Ordinal);
        var sw = profile ? System.Diagnostics.Stopwatch.StartNew() : null;
        try
        {
            var result = RenderTargetCore(model, target, errors, warnings);
            if (sw is not null)
            {
                Console.Error.WriteLine($"[sync-profile] {target.Kind} ({target.Stack}): {sw.ElapsedMilliseconds}ms, files={result.Count}, errors={errors.Count}");
            }
            return result;
        }
        catch (InvalidOperationException exception)
        {
            errors.Add(exception.Message);
            return [];
        }
    }

    /// <summary>Dispatches one validated sync target to its renderer.</summary>
    /// <param name="model">The built project model the files render from.</param>
    /// <param name="target">The validated target.</param>
    /// <param name="errors">The target error list that receives sync-time contract errors.</param>
    /// <param name="warnings">The non-blocking warning list that receives opt-in shape-gate skips.</param>
    /// <returns>The rendered files in module or target order.</returns>
    private static List<SyncedFile> RenderTargetCore(ProjectModel model, SyncTarget target, List<string> errors, List<string> warnings)
    {
        switch (target.Kind)
        {
            case "refusal-codes":
                return RenderRefusalCodesDotnet(model, target);
            case "permissions":
                return RenderPermissionsDotnet(model, target);
            case "event-decisions":
                return RenderEventDecisions(model, target);
            case "module-wiring":
                return RenderModuleWiring(model, target);
            case "cast":
                return RenderCast(model, target);
            case "typed-ids":
            {
                var files = new List<SyncedFile>();
                CollectTypedIds(model, target, files);
                return files;
            }
            case "aggregate-states":
            {
                var files = new List<SyncedFile>();
                CollectAggregateStates(model, target, files);
                return files;
            }
            case "domain-events":
            {
                var files = new List<SyncedFile>();
                CollectDomainEvents(model, target, files);
                return files;
            }
            case "domain-exceptions":
            {
                var files = new List<SyncedFile>();
                CollectDomainExceptions(model, target, files);
                return files;
            }
            case "marten-repositories":
            {
                var files = new List<SyncedFile>();
                CollectMartenRepositories(model, target, files);
                return files;
            }
            case "efcore-repositories":
            {
                var files = new List<SyncedFile>();
                CollectEfCoreRepositories(model, target, files);
                return files;
            }
            case "pipeline-definitions":
            {
                var files = new List<SyncedFile>();
                CollectPipelineDefinitions(model, target, files);
                return files;
            }
            case "use-case-messages":
            {
                var files = new List<SyncedFile>();
                CollectUseCaseMessages(model, target, files);
                return files;
            }
            case "webapi-transport":
            {
                var files = new List<SyncedFile>();
                CollectWebApiTransport(model, target, files);
                return files;
            }
            case "svelte-use-case-hooks":
            {
                var files = new List<SyncedFile>();
                CollectSvelteUseCaseHooks(model, target, files);
                return files;
            }
            case "calculation-examples":
            {
                var files = new List<SyncedFile>();
                CollectCalculationExamples(model, target, files);
                return files;
            }
            case "aggregate-transitions":
            {
                var files = new List<SyncedFile>();
                CollectAggregateTransitions(model, target, files);
                return files;
            }
            case "scenario-harness":
            {
                var files = new List<SyncedFile>();
                CollectScenarioHarness(model, target, files);
                return files;
            }
            case "efcore-configurations":
            {
                var files = new List<SyncedFile>();
                CollectEfCoreConfigurations(model, target, files);
                return files;
            }
            case "marten-configurations":
            {
                var files = new List<SyncedFile>();
                CollectMartenConfigurations(model, target, files);
                return files;
            }
            case "read-models":
            {
                var files = new List<SyncedFile>();
                CollectReadModels(model, target, files);
                return files;
            }
            case "contract-events":
            {
                var files = new List<SyncedFile>();
                CollectContractEvents(model, target, files);
                return files;
            }
            case "rule-tables":
            {
                var files = new List<SyncedFile>();
                CollectRuleTables(model, target, files);
                return files;
            }
            case "persistence-registry":
            {
                var files = new List<SyncedFile>();
                CollectPersistenceRegistry(model, target, files);
                return files;
            }
            case "validators":
            {
                var files = new List<SyncedFile>();
                CollectValidators(model, target, files, errors);
                return files;
            }
            case "parsers":
            {
                var files = new List<SyncedFile>();
                CollectParsers(model, target, files, errors);
                return files;
            }
            case "context-loaders":
            {
                var files = new List<SyncedFile>();
                CollectContextLoaders(model, target, files, errors);
                return files;
            }
            case "settings-accessors":
            {
                var files = new List<SyncedFile>();
                CollectSettingsAccessors(model, target, files, errors);
                return files;
            }
            case "aggregate-transition-guards":
            {
                var files = new List<SyncedFile>();
                CollectAggregateTransitionGuards(model, target, files, errors, warnings);
                return files;
            }
            case "mcp-tools":
            {
                var files = new List<SyncedFile>();
                CollectMcpTools(model, target, files, errors);
                return files;
            }
            case "read-model-projectors":
            {
                var files = new List<SyncedFile>();
                CollectReadModelProjectors(model, target, files, errors);
                return files;
            }
            case "cross-module-readers":
            {
                var files = new List<SyncedFile>();
                CollectCrossModuleReaders(model, target, files, errors);
                return files;
            }
            case "scope-owners-and-erasers":
            {
                var files = new List<SyncedFile>();
                ScopeOwnerAndEraserRenderer.Collect(model, target, files, errors);
                return files;
            }
            case "outbox-wiring":
            {
                var files = new List<SyncedFile>();
                CollectOutboxWiring(model, target, files, errors);
                return files;
            }
            case "reaction-dispatch":
            {
                var files = new List<SyncedFile>();
                CollectReactionDispatch(model, target, files, errors);
                return files;
            }
            case "process-dispatch":
            {
                var files = new List<SyncedFile>();
                CollectProcessDispatch(model, target, files, errors);
                return files;
            }
            case "recurring-jobs":
            {
                var files = new List<SyncedFile>();
                CollectRecurringJobs(model, target, files, errors);
                return files;
            }
            case "telemetry-wiring":
            {
                var files = new List<SyncedFile>();
                CollectTelemetryWiring(model, target, files, errors);
                return files;
            }
            case "scenario-tests":
            {
                var files = new List<SyncedFile>();
                CollectScenarioTests(model, target, files, errors);
                return files;
            }
            case "browser-scenario-harness":
            {
                var files = new List<SyncedFile>();
                CollectBrowserScenarioHarness(model, target, files, errors);
                return files;
            }
            case "command-handlers":
            {
                var files = new List<SyncedFile>();
                CollectCommandHandlers(model, target, files, errors, warnings);
                return files;
            }
            case "sweep-persistence":
            {
                var files = new List<SyncedFile>();
                CollectSweepPersistence(model, target, files, errors);
                return files;
            }
            case "query-handlers":
            {
                var files = new List<SyncedFile>();
                CollectQueryHandlers(model, target, files, errors, warnings);
                return files;
            }
            case "external-systems":
            {
                var files = new List<SyncedFile>();
                CollectExternalSystems(model, target, files, errors);
                return files;
            }
            case "notifications":
            {
                var files = new List<SyncedFile>();
                CollectNotifications(model, target, files, errors);
                return files;
            }
            case "screen-data-slices":
            {
                var files = new List<SyncedFile>();
                CollectScreenDataSlices(model, target, files, errors);
                return files;
            }
            case "screen-forms":
            {
                var files = new List<SyncedFile>();
                CollectScreenForms(model, target, files, errors);
                return files;
            }
            case "screen-shells":
            {
                var files = new List<SyncedFile>();
                CollectScreenShells(model, target, files, errors);
                return files;
            }
            case "closed-sets":
                return RenderClosedSets(model, target);
            case "withheld-tests":
            {
                var files = new List<SyncedFile>();
                CollectWithheldTests(model, target, files, errors);
                return files;
            }
            case "stored-contracts":
            {
                var files = new List<SyncedFile>();
                CollectStoredContracts(model, target, files, errors);
                return files;
            }
            default:
                return [];
        }
    }

    /// <summary>Resolves the output folder of a .NET sync target for one module.</summary>
    /// <param name="root">The consumer repository root.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="module">The kebab-case module name.</param>
    /// <returns>The resolved absolute output folder.</returns>
    internal static string ResolveDotnetFolder(string root, SyncTarget target, string module) => DotnetFolder(root, target, module);

    /// <summary>Collects generated typed aggregate identifier files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectTypedIds(ProjectModel model, SyncTarget target, List<SyncedFile> files);

    /// <summary>Collects generated withheld YAML proof test files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list to append validation errors to.</param>
    static partial void CollectWithheldTests(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors);

    /// <summary>Collects generated stored-contract catalog files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list to append validation errors to.</param>
    static partial void CollectStoredContracts(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors);

    /// <summary>Collects generated aggregate state base files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectAggregateStates(ProjectModel model, SyncTarget target, List<SyncedFile> files);

    /// <summary>Collects generated domain event shell files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectDomainEvents(ProjectModel model, SyncTarget target, List<SyncedFile> files);

    /// <summary>Collects generated domain exception shell files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectDomainExceptions(ProjectModel model, SyncTarget target, List<SyncedFile> files);

    /// <summary>Collects generated Marten repository files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectMartenRepositories(ProjectModel model, SyncTarget target, List<SyncedFile> files);

    /// <summary>Collects generated use-case pipeline definition files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectPipelineDefinitions(ProjectModel model, SyncTarget target, List<SyncedFile> files);

    /// <summary>Collects generated EF Core repository files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectEfCoreRepositories(ProjectModel model, SyncTarget target, List<SyncedFile> files);

    /// <summary>Collects generated use-case command, query, and result message files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectUseCaseMessages(ProjectModel model, SyncTarget target, List<SyncedFile> files);

    /// <summary>Collects generated WebApi request, response, and endpoint contract files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectWebApiTransport(ProjectModel model, SyncTarget target, List<SyncedFile> files);

    /// <summary>Collects generated Svelte use-case hook contracts when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectSvelteUseCaseHooks(ProjectModel model, SyncTarget target, List<SyncedFile> files);

    /// <summary>Collects generated calculation-examples test data files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectCalculationExamples(ProjectModel model, SyncTarget target, List<SyncedFile> files);

    /// <summary>Collects generated scenario harness support files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectScenarioHarness(ProjectModel model, SyncTarget target, List<SyncedFile> files);

    /// <summary>Collects generated aggregate-transitions test matrix files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectAggregateTransitions(ProjectModel model, SyncTarget target, List<SyncedFile> files);

    /// <summary>Collects generated EF Core entity configuration files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectEfCoreConfigurations(ProjectModel model, SyncTarget target, List<SyncedFile> files);

    /// <summary>Collects generated Marten document configuration files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectMartenConfigurations(ProjectModel model, SyncTarget target, List<SyncedFile> files);

    /// <summary>Collects generated read-model record files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectReadModels(ProjectModel model, SyncTarget target, List<SyncedFile> files);

    /// <summary>Collects generated module and integration contract event files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectContractEvents(ProjectModel model, SyncTarget target, List<SyncedFile> files);

    /// <summary>Collects generated rule-table data files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectRuleTables(ProjectModel model, SyncTarget target, List<SyncedFile> files);

    /// <summary>Collects generated module persistence registry files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectPersistenceRegistry(ProjectModel model, SyncTarget target, List<SyncedFile> files);

    /// <summary>Collects generated structural validator files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectValidators(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors);

    /// <summary>Collects generated message parser and parsed payload files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectParsers(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors);

    /// <summary>Collects generated per-slice LiteBus 8.3.0 <c>IMessageContext</c> and <c>IMessageContextLoader</c> files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectContextLoaders(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors);

    /// <summary>Collects generated process dispatch orchestrator files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectProcessDispatch(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors);

    /// <summary>Collects generated typed settings accessor files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectSettingsAccessors(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors);

    /// <summary>Collects generated aggregate transition guard files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    /// <param name="warnings">The non-blocking warning list.</param>
    static partial void CollectAggregateTransitionGuards(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors, List<string> warnings);

    /// <summary>Collects generated MCP tool files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectMcpTools(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors);

    /// <summary>Collects generated read-model projector files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectReadModelProjectors(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors);

    /// <summary>Collects generated cross-module read-model reader files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectCrossModuleReaders(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors);

    /// <summary>Collects generated outbox wiring and event translator files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectOutboxWiring(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors);

    /// <summary>Collects generated reaction, process, and job dispatch files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectReactionDispatch(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors);

    /// <summary>Collects generated recurring job registration and per-tenant batch source files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectRecurringJobs(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors);

    /// <summary>Collects generated OpenTelemetry wiring files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectTelemetryWiring(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors);

    /// <summary>Collects generated executable xUnit scenario test files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectScenarioTests(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors);

    /// <summary>Collects generated Playwright browser scenario harness files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectBrowserScenarioHarness(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors);

    /// <summary>
    ///     Returns true when the project uses the workspace-level API client split: either
    ///     <c>paths.apiClient</c> is declared explicitly or more than one frontend is configured,
    ///     so shared refusals and permissions live once in the API client package while
    ///     <c>capabilities.ts</c> lives per frontend beside <c>navigation.generated.ts</c>.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <returns>True when shared client tables and per-frontend capabilities split.</returns>
    internal static bool UsesWorkspaceApiClientSplit(ProjectModel model) =>
        model.Config.DeclaredApiClientRoot is not null || model.Config.Frontends.Count > 1;

    /// <summary>The workspace-level <c>src/litespec</c> folder for shared API client artifacts when configured, or null.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The absolute <c>litespec</c> folder under <c>paths.apiClient</c>, or the first frontend client's folder.</returns>
    internal static string? WorkspaceClientLitespecFolder(ProjectModel model)
    {
        if (model.Config.DeclaredApiClientRoot is not null)
        {
            return Path.Combine(model.Config.ApiClientSrc, "litespec");
        }

        var firstClient = model.Config.Frontends.FirstOrDefault(frontend => frontend.Client is not null);
        return firstClient?.Client is { } client ? LitespecFolder(client.Generated) : null;
    }

    /// <summary>Renders the shared TypeScript tables (<c>refusals.ts</c>, <c>permissions.ts</c>, and single-app <c>capabilities.ts</c>) once per distinct API client folder.</summary>
    /// <param name="model">The built project model the files render from.</param>
    /// <returns>The rendered files in deterministic folder order.</returns>
    private static List<SyncedFile> RenderFrontends(ProjectModel model)
    {
        var files = new List<SyncedFile>();
        var refusals = model.RefusalSets.OrderBy(entry => entry.Code, StringComparer.Ordinal).ToList();
        var permissions = model.Records
            .Where(record => record.Type == RecordTypes.Permission && !record.Derived && record.Module is not null)
            .Select(record => (record.Module!, Permission: record))
            .ToList();
        var split = UsesWorkspaceApiClientSplit(model);
        var capabilities = split ? [] : ScreenCapabilities(model);

        var folders = new List<string>();
        var seenFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (model.Config.DeclaredApiClientRoot is not null)
        {
            var workspaceFolder = Path.GetFullPath(Path.Combine(model.Config.ApiClientSrc, "litespec"));

            if (seenFolders.Add(workspaceFolder))
            {
                folders.Add(workspaceFolder);
            }
        }

        foreach (var frontend in model.Config.Frontends)
        {
            if (frontend.Client is null)
            {
                continue;
            }

            var folder = Path.GetFullPath(LitespecFolder(frontend.Client.Generated));

            if (seenFolders.Add(folder))
            {
                folders.Add(folder);
            }
        }

        var useCaseRefusals = UseCaseRefusalsOf(model);
        var (defaultLocale, secondaryLocales) = DeclaredBrowserLocales(model);

        foreach (var folder in folders)
        {
            if (refusals.Count > 0 || useCaseRefusals.Count > 0)
            {
                files.Add(new SyncedFile(
                    Path.Combine(folder, "refusals.ts"),
                    RefusalCodesRenderer.RenderTypeScript(
                        refusals,
                        useCaseRefusals.Count > 0 ? useCaseRefusals : null,
                        defaultLocale,
                        secondaryLocales)));
            }

            if (permissions.Count > 0 || capabilities.Count > 0)
            {
                files.Add(new SyncedFile(
                    Path.Combine(folder, "permissions.ts"),
                    PermissionsRenderer.RenderTypeScript(permissions)));
            }

            if (!split && capabilities.Count > 0)
            {
                files.Add(new SyncedFile(
                    Path.Combine(folder, "capabilities.generated.ts"),
                    CapabilitiesRenderer.RenderTypeScript(capabilities)));
            }
        }

        return files;
    }

    /// <summary>Renders the per-frontend browser files of every Svelte frontend: navigation, screen contracts, and entry-point-scoped capabilities in workspace-split projects.</summary>
    /// <param name="model">The built project model holding the screens and entry points.</param>
    /// <param name="errors">The target errors the rendering adds to, such as a screen with no default page template.</param>
    /// <returns>The rendered files in frontend order.</returns>
    private static List<SyncedFile> RenderBrowserFrontends(ProjectModel model, List<string> errors)
    {
        var files = new List<SyncedFile>();
        var split = UsesWorkspaceApiClientSplit(model);
        const string moneyWireAmount = "string";

        foreach (var frontend in model.Config.Frontends)
        {
            if (frontend.Platform is not "svelte")
            {
                continue;
            }

            files.Add(new SyncedFile(
                Path.Combine(frontend.FrameRoot, "navigation.generated.ts"),
                RenderNavigation(model, frontend)));

            var contracts = ScreenContracts(model, frontend, errors);

            if (contracts.Count > 0)
            {
                var formats = EntryPointFormatsOf(model, frontend);

                foreach (var splitFile in ScreenContractsRenderer.RenderFiles(contracts, formats, moneyWireAmount))
                {
                    files.Add(new SyncedFile(
                        Path.Combine(frontend.FrameRoot, splitFile.RelativePath.Replace('/', Path.DirectorySeparatorChar)),
                        splitFile.Content));
                }
            }

            if (split)
            {
                var scopedCapabilities = ScreenCapabilities(model, frontend);

                if (scopedCapabilities.Count > 0)
                {
                    var permissionsImport = PermissionsImportFor(model, frontend);
                    files.Add(new SyncedFile(
                        Path.Combine(frontend.FrameRoot, "capabilities.generated.ts"),
                        CapabilitiesRenderer.RenderTypeScript(scopedCapabilities, permissionsImport)));
                }
            }
        }

        return files;
    }

    /// <summary>Every screen contract of one frontend: the screens of its entry points with their offers, permissions and targets.</summary>
    /// <param name="model">The built project model holding the screen and use case records.</param>
    /// <param name="frontend">The frontend whose screens the contracts cover.</param>
    /// <param name="errors">The target errors the contracts add to; a screen whose archetype has no default page template is left out.</param>
    /// <returns>The contracts in route then identifier order.</returns>
    internal static List<ScreenContractsRenderer.ScreenContract> ScreenContracts(ProjectModel model, FrontendConfig frontend, List<string> errors)
    {
        var contracts = new List<ScreenContractsRenderer.ScreenContract>();
        var entryPoints = new HashSet<string>(FrontendRecords.EntryPointsOf(model, frontend), StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var screen in model.Records
            .Where(record => record.Type == RecordTypes.Screen && !record.Derived)
            .OrderBy(record => record.Field(RecordFields.Route) ?? "", StringComparer.Ordinal)
            .ThenBy(record => record.Id, StringComparer.Ordinal))
        {
            if (screen.Field(RecordFields.Route) is not { Length: > 0 } route)
            {
                continue;
            }

            if (FrontendRecords.EntryPointOf(screen) is not { } point || !entryPoints.Contains(point))
            {
                continue;
            }

            if (!seen.Add(screen.Id))
            {
                continue;
            }

            var offers = screen.Ids(RecordFields.Offers)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();
            var permissions = new SortedSet<string>(StringComparer.Ordinal);

            foreach (var offered in offers)
            {
                if (model.ById.TryGetValue(offered, out var useCase)
                    && UseCaseQueries.GrantedPermission(useCase) is { } grant)
                {
                    permissions.Add(grant);
                }
            }

            var leadsTo = new List<ScreenContractsRenderer.LeadsToTarget>();

            foreach (var target in screen.Ids(RecordFields.LeadsTo)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(id => id, StringComparer.Ordinal))
            {
                var targetRoute = model.ById.TryGetValue(target, out var reached)
                    ? reached.Field(RecordFields.Route)
                    : null;

                leadsTo.Add(new ScreenContractsRenderer.LeadsToTarget(target, targetRoute));
            }

            var states = ObjectsIn(screen.Raw, RecordFields.States)
                .Select(state => JsonString(state, RecordFields.Name) ?? "")
                .Where(name => name.Length > 0)
                .ToList();
            var archetype = screen.Field(ArchetypeField) ?? "";

            if (!PageTemplates.TryTemplateOf(PageTemplates.ArchetypeOf(archetype), out var template, out var templateError))
            {
                errors.Add($"Screen '{screen.Id}': {templateError}");
                continue;
            }

            var listFacts = archetype == ListArchetype ? ListFactsOf(model, offers) : null;
            ScreenContractsRenderer.ScreenList? list = null;

            if (listFacts is { Identity: { } identity })
            {
                list = new ScreenContractsRenderer.ScreenList(
                    listFacts.Filters,
                    identity,
                    RowOpensOf(model, leadsTo, identity),
                    listFacts.DefaultLimit,
                    listFacts.Inputs);
            }

            var recordOffers = screen.Ids(RecordFields.Offers).Distinct(StringComparer.Ordinal).ToList();
            var commands = CommandsOf(model, recordOffers, route);
            var read = archetype is DetailArchetype or WorkbenchArchetype ? DetailOf(model, recordOffers, route) : null;
            var form = archetype is FormArchetype or WizardArchetype ? commands.FirstOrDefault() : null;
            var forms = archetype is FormArchetype or WizardArchetype ? commands : null;
            var settings = archetype == SettingsArchetype ? new ScreenContractsRenderer.ScreenSettings(commands) : null;
            var reports = archetype == ReportArchetype ? ReportsOf(model, recordOffers, commands) : null;
            var report = reports?.FirstOrDefault();
            ScreenContractsRenderer.ScreenWorkbench? workbench = null;

            if (archetype == WorkbenchArchetype)
            {
                var modes = ModesOf(screen);

                if (commands.Count > 0 || read is not null || modes.Count > 0)
                {
                    workbench = new ScreenContractsRenderer.ScreenWorkbench(
                        read,
                        commands,
                        modes.Count > 0 ? modes : null);
                }
            }

            var openApiIndex = OpenApiMetadataReader.ForContract(model, frontend.Client?.Contract);
            var offeredOperations = OfferedOperationsOf(model, offers, openApiIndex);
            var offlineCapable = screen.Raw.TryGetProperty("offlineCapable", out var offlineProp)
                && offlineProp.ValueKind == JsonValueKind.True;
            var searchParameters = ObjectsIn(screen.Raw, "searchParameters")
                .Select(param => new ScreenContractsRenderer.ScreenSearchParameter(
                    JsonString(param, RecordFields.Name) ?? "",
                    JsonString(param, RecordFields.Type) ?? "string",
                    JsonStrings(param, RecordFields.Choices) is { Count: > 0 } choices ? choices : null,
                    JsonString(param, "default")))
                .Where(param => param.Name.Length > 0)
                .ToList();

            contracts.Add(new ScreenContractsRenderer.ScreenContract(
                screen.Id,
                route,
                archetype,
                template!.Component,
                offers,
                [.. permissions],
                leadsTo,
                states,
                listFacts?.Columns,
                list,
                archetype == DetailArchetype ? read : null,
                form,
                settings,
                report,
                workbench,
                forms,
                reports,
                offeredOperations.Count > 0 ? offeredOperations : null,
                screen.Field("shell"),
                screen.Field("transport"),
                offlineCapable,
                searchParameters.Count > 0 ? searchParameters : null));
        }

        return contracts;
    }

    /// <summary>The archetype whose screens carry columns and list facts.</summary>
    private const string ListArchetype = "list";

    /// <summary>The archetype whose screens carry detail facts.</summary>
    private const string DetailArchetype = "detail";

    /// <summary>The archetype whose screens carry a submitted command's fields.</summary>
    private const string FormArchetype = "form";

    /// <summary>The archetype whose screen carries its one command's fields, as a form does.</summary>
    private const string WizardArchetype = "wizard";

    /// <summary>The archetype whose screens carry one section for each command they offer.</summary>
    private const string SettingsArchetype = "settings";

    /// <summary>The archetype whose screens carry a report query, its parameters, columns and exports.</summary>
    private const string ReportArchetype = "report";

    /// <summary>The archetype whose screens carry the facts of a record read and one decision for each command they offer.</summary>
    private const string WorkbenchArchetype = "workbench";

    /// <summary>
    ///     The detail facts of a detail screen. The read query is the first offered query in record order whose
    ///     caller input matches a route parameter and whose output holds at least one scalar fact and neither a
    ///     list nor a file; the matched parameter names the record as the identity, and the facts are its scalar
    ///     output fields in record order, with object and list fields left out. Null when the route names no
    ///     parameter or no offered query reads one record.
    /// </summary>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="recordOffers">The offered use-case ids in record order.</param>
    /// <param name="route">The screen route.</param>
    /// <returns>The detail facts, or null.</returns>
    private static ScreenContractsRenderer.ScreenDetail? DetailOf(ProjectModel model, IReadOnlyList<string> recordOffers, string route)
    {
        var parameters = ScreenContractsRenderer.RouteParameters(route);

        if (parameters.Count == 0)
        {
            return null;
        }

        ScreenContractsRenderer.ScreenDetail? fallback = null;

        foreach (var offered in recordOffers)
        {
            if (!model.ById.TryGetValue(offered, out var query) || !IsQuery(query))
            {
                continue;
            }

            var facts = new List<ScreenContractsRenderer.ScreenFact>();
            var hasFile = false;

            if (query.Raw.TryGetProperty(RecordFields.Outputs, out var outputs)
                && outputs.TryGetProperty(RecordFields.Include, out var include)
                && include.ValueKind == JsonValueKind.Object)
            {
                foreach (var group in include.EnumerateObject())
                {
                    foreach (var field in ObjectsIn(group.Value, RecordFields.Fields))
                    {
                        var type = JsonString(field, RecordFields.Type) ?? "";

                        if (type == "file")
                        {
                            hasFile = true;
                            continue;
                        }

                        if (type is "object" or "list")
                        {
                            continue;
                        }

                        facts.Add(new ScreenContractsRenderer.ScreenFact(
                            JsonString(field, RecordFields.Name) ?? "",
                            FactKindOf(type)));
                    }
                }
            }

            if (hasFile || facts.Count == 0)
            {
                continue;
            }

            var callerInputs = ObjectsIn(query.Raw, RecordFields.Inputs)
                .Where(input => JsonString(input, RecordFields.Origin) == "caller")
                .ToList();
            string? identity = null;

            foreach (var parameter in parameters)
            {
                if (callerInputs.Any(input => MatchesParameter(input, parameter)))
                {
                    identity = parameter;
                    break;
                }
            }

            if (identity is not null)
            {
                return new ScreenContractsRenderer.ScreenDetail(offered, identity, facts);
            }

            if (fallback is null && IsUnpaged(query) && IsSingleRecordFallback(query, callerInputs))
            {
                fallback = new ScreenContractsRenderer.ScreenDetail(offered, parameters[^1], facts);
            }
        }

        return fallback;
    }

    /// <summary>
    ///     Whether an unpaged query with scalar facts reads one identified record when its input name differs from the
    ///     screen's route parameter (for example a screen route using a shorter domain alias than the aggregate name).
    /// </summary>
    /// <param name="query">The candidate query record.</param>
    /// <param name="callerInputs">The caller inputs declared by the query.</param>
    /// <returns>True when the query's HTTP route or required identity inputs indicate a single-record read.</returns>
    private static bool IsSingleRecordFallback(Record query, IReadOnlyList<JsonElement> callerInputs)
    {
        if (query.Raw.TryGetProperty(RecordFields.Http, out var http)
            && http.ValueKind == JsonValueKind.Object
            && JsonString(http, RecordFields.Route) is { } httpRoute)
        {
            var routeParameters = ScreenContractsRenderer.RouteParameters(httpRoute);
            var lastSegment = httpRoute.TrimEnd('/').Split('/')[^1];

            if (routeParameters.Count > 0 && lastSegment.StartsWith('{') && lastSegment.EndsWith('}'))
            {
                return callerInputs.Any(input =>
                    JsonString(input, RecordFields.Type) == RecordFields.Id
                    && MatchesParameter(input, routeParameters[^1]));
            }
        }

        return false;
    }

    /// <summary>
    ///     Whether one caller input matches one route parameter: by exact name, by standard identifier suffix
    ///     (Id, Code, Key), or because the parameter names the aggregate the input identifies, either as the
    ///     aggregate's own name or with the Id suffix its route parameter carries.
    /// </summary>
    /// <param name="input">The caller input record node.</param>
    /// <param name="parameter">The route parameter name.</param>
    /// <returns>True when the input reads its value from that parameter.</returns>
    private static bool MatchesParameter(JsonElement input, string parameter)
    {
        if (JsonString(input, RecordFields.Name) is { Length: > 0 } name)
        {
            if (name == parameter
                || string.Equals(parameter, name + "Id", StringComparison.Ordinal)
                || string.Equals(parameter, name + "Code", StringComparison.Ordinal)
                || string.Equals(parameter, name + "Key", StringComparison.Ordinal))
            {
                return true;
            }
        }

        if (JsonString(input, RecordFields.Identifies) is not { } identifies)
        {
            return false;
        }

        var aggregate = identifies.Split('/')[^1].Split('.')[^1];

        return aggregate.Length > 0 && (parameter == aggregate || parameter == RouteParameterOf(identifies));
    }

    /// <summary>
    ///     The kind a detail fact shows with: a choice is a status, as the detail rule states, and every other type
    ///     takes the column kind its record type gives.
    /// </summary>
    /// <param name="type">The output field record type.</param>
    /// <returns>The fact kind text.</returns>
    private static string FactKindOf(string type) =>
        type == RecordFields.Choice ? "status" : ScreenContractsRenderer.ColumnKindOf(type, isLifecycleState: false);

    /// <summary>Whether a query returns its result unpaged: it declares no paging, or paging mode none.</summary>
    /// <param name="query">The query use-case record.</param>
    /// <returns>True when the query is not paged.</returns>
    private static bool IsUnpaged(Record query) =>
        !query.Raw.TryGetProperty(RecordFields.Paging, out var paging)
        || JsonString(paging, RecordFields.Mode) is null or "none";

    /// <summary>Whether a record is a query use case.</summary>
    /// <param name="record">The record.</param>
    /// <returns>True for a use case whose kind is query.</returns>
    private static bool IsQuery(Record record) =>
        record.Type == RecordTypes.UseCase && record.Field(RecordFields.Kind) == "query";

    /// <summary>
    ///     Whether a query reads one record: an unpaged query that takes a caller identifier and returns no list.
    ///     A query that returns a list reads many records, so it never counts here even when it takes a caller
    ///     scope identifier. The report exclusion uses this one rule, so a query counts as a read in one place only.
    /// </summary>
    /// <param name="query">The use-case record.</param>
    /// <returns>True when the query reads one record by identity.</returns>
    private static bool ReadsOneRecord(Record query) =>
        IsQuery(query)
        && IsUnpaged(query)
        && ListItemsOf(query) is null
        && ObjectsIn(query.Raw, RecordFields.Inputs).Any(input => JsonString(input, RecordFields.Origin) == "caller"
            && JsonString(input, RecordFields.Type) == RecordFields.Id);

    /// <summary>
    ///     The commands a screen offers, in record order. Each carries its caller inputs in record order, leaving out
    ///     the input the created route names, because the app mints that identity.
    /// </summary>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="recordOffers">The offered use-case ids in record order.</param>
    /// <param name="route">The screen route, which supplies the route-bound fields.</param>
    /// <returns>The offered commands in record order; empty when the screen offers none.</returns>
    private static List<ScreenContractsRenderer.ScreenCommand> CommandsOf(ProjectModel model, IReadOnlyList<string> recordOffers, string route)
    {
        var commands = new List<ScreenContractsRenderer.ScreenCommand>();

        foreach (var offered in recordOffers)
        {
            if (!model.ById.TryGetValue(offered, out var command)
                || command.Type != RecordTypes.UseCase
                || command.Field(RecordFields.Kind) != "command")
            {
                continue;
            }

            var minted = CreatedParameters(command);
            var fields = ObjectsIn(command.Raw, RecordFields.Inputs)
                .Where(input => JsonString(input, RecordFields.Origin) == "caller"
                    && !minted.Contains(JsonString(input, RecordFields.Name) ?? "", StringComparer.Ordinal))
                .Select(input => FormFieldOf(input, ""))
                .ToList();

            commands.Add(new ScreenContractsRenderer.ScreenCommand(offered, RouteBound(fields, route)));
        }

        return commands;
    }

    /// <summary>
    ///     Marks the id fields the route supplies. An id field that identifies aggregate A is route-bound when the
    ///     route has a parameter named after A (its name in camelCase with Id, such as expenseId for the expense
    ///     aggregate) and the command takes exactly one field that identifies A. A command with two fields that
    ///     identify A gets none, because the route cannot tell which one it names.
    /// </summary>
    /// <param name="fields">The caller fields of the command in record order.</param>
    /// <param name="route">The screen route.</param>
    /// <returns>The fields, with the route parameter set on each route-bound field.</returns>
    private static List<ScreenContractsRenderer.ScreenFormField> RouteBound(
        IReadOnlyList<ScreenContractsRenderer.ScreenFormField> fields,
        string route)
    {
        var parameters = ScreenContractsRenderer.RouteParameters(route);

        return fields.Select(field =>
        {
            if (field.Kind != RecordFields.Id || field.Identifies is null)
            {
                return field;
            }

            var parameter = RouteParameterOf(field.Identifies);
            var identifying = fields.Count(other => other.Kind == RecordFields.Id && other.Identifies == field.Identifies);

            return identifying == 1 && parameters.Contains(parameter, StringComparer.Ordinal)
                ? field with { FromRoute = parameter }
                : field;
        }).ToList();
    }

    /// <summary>The route parameter that names an aggregate: its name in camelCase with an Id suffix.</summary>
    /// <param name="identifies">The aggregate reference, such as aggregate/spending.expense.</param>
    /// <returns>The parameter name, such as expenseId.</returns>
    private static string RouteParameterOf(string identifies)
    {
        var name = Naming.Pascal(identifies.Split('/')[^1].Split('.')[^1]);
        return char.ToLowerInvariant(name[0]) + name[1..] + "Id";
    }

    /// <summary>
    ///     Every report of a report screen, in record order: each offered query that is not a read of one record
    ///     and that either pages its result or returns a list, with its caller inputs as parameters, the columns
    ///     of its list output, and the offered commands as exports. Empty when no offered query qualifies.
    /// </summary>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="recordOffers">The offered use-case ids in record order.</param>
    /// <param name="commands">The offered commands in record order.</param>
    /// <returns>The qualifying reports in record order.</returns>
    private static List<ScreenContractsRenderer.ScreenReport> ReportsOf(
        ProjectModel model,
        IReadOnlyList<string> recordOffers,
        IReadOnlyList<ScreenContractsRenderer.ScreenCommand> commands)
    {
        var reports = new List<ScreenContractsRenderer.ScreenReport>();

        foreach (var offered in recordOffers)
        {
            if (!model.ById.TryGetValue(offered, out var query) || !IsQuery(query) || ReadsOneRecord(query))
            {
                continue;
            }

            var items = ListItemsOf(query);

            if (items is null && IsUnpaged(query))
            {
                continue;
            }

            var parameters = ObjectsIn(query.Raw, RecordFields.Inputs)
                .Where(input => JsonString(input, RecordFields.Origin) == "caller")
                .Select(input => FormFieldOf(input, ""))
                .ToList();
            var columns = items is { } rows
                ? ColumnsOf(rows, StatesOfReads(model, query))
                : new List<ScreenContractsRenderer.ScreenColumn>();

            reports.Add(new ScreenContractsRenderer.ScreenReport(
                offered,
                parameters,
                columns,
                commands.Select(command => command.Command).ToList()));
        }

        return reports;
    }

    /// <summary>The decision branches a screen declares in its modes field, in record order, each with its name, label and offered use cases.</summary>
    /// <param name="screen">The screen record whose modes are read.</param>
    /// <returns>The declared modes; empty when the screen declares none.</returns>
    private static List<ScreenContractsRenderer.ScreenMode> ModesOf(Record screen) =>
        ObjectsIn(screen.Raw, RecordFields.Modes)
            .Select(mode => new ScreenContractsRenderer.ScreenMode(
                JsonString(mode, RecordFields.Name) ?? "",
                JsonString(mode, "label") ?? "",
                JsonStrings(mode, RecordFields.Offers)))
            .Where(mode => mode.Name.Length > 0)
            .ToList();

    /// <summary>The route parameters of the created-resource route a command answers with, or none.</summary>
    /// <param name="command">The command use-case record.</param>
    /// <returns>The parameter names, which name the inputs the app mints.</returns>
    private static List<string> CreatedParameters(Record command) =>
        command.Raw.TryGetProperty(RecordFields.Http, out var http)
        && http.ValueKind == JsonValueKind.Object
        && JsonString(http, RecordFields.Created) is { } created
            ? ScreenContractsRenderer.RouteParameters(created)
            : [];

    /// <summary>
    ///     One form field read from one input or item node: its name, its record type as the kind, whether it is
    ///     required, and the control facts the record states. A list item takes the list's name, and a row shape
    ///     with fields reads as an object.
    /// </summary>
    /// <param name="node">The input, field or item node.</param>
    /// <param name="fallbackName">The name used when the node names none, such as a list item.</param>
    /// <returns>The form field.</returns>
    private static ScreenContractsRenderer.ScreenFormField FormFieldOf(JsonElement node, string fallbackName)
    {
        var name = JsonString(node, RecordFields.Name) ?? fallbackName;
        var kind = JsonString(node, RecordFields.Type)
            ?? (node.TryGetProperty(RecordFields.Fields, out _) ? "object" : "");
        var required = node.TryGetProperty(RecordFields.Required, out var requiredValue)
            && requiredValue.ValueKind == JsonValueKind.True;
        var choices = JsonStrings(node, RecordFields.Choices);
        var contentTypes = JsonStrings(node, RecordFields.ContentTypes);
        var fields = ObjectsIn(node, RecordFields.Fields).Select(field => FormFieldOf(field, "")).ToList();
        var item = node.TryGetProperty(RecordFields.Items, out var items) && items.ValueKind == JsonValueKind.Object
            ? FormFieldOf(items, name)
            : null;

        return new ScreenContractsRenderer.ScreenFormField(
            name,
            kind,
            required,
            choices.Count > 0 ? choices : null,
            JsonString(node, RecordFields.Identifies),
            contentTypes.Count > 0 ? contentTypes : null,
            ScreenContractsRenderer.MaxSizeBytesOf(JsonString(node, RecordFields.MaxSize)),
            fields.Count > 0 ? fields : null,
            item);
    }

    /// <summary>The list facts a list screen reads from its first offered list query.</summary>
    /// <param name="Columns">The columns in output order, each with the kind its record type gives.</param>
    /// <param name="Filters">The choice inputs the caller sets, in record order.</param>
    /// <param name="Inputs">All caller inputs of the query as form fields, in record order.</param>
    /// <param name="Identity">The row identity field, or null when the rows name none.</param>
    /// <param name="DefaultLimit">The default page size, or null when the query is not paged.</param>
    private sealed record ListFacts(
        IReadOnlyList<ScreenContractsRenderer.ScreenColumn> Columns,
        IReadOnlyList<ScreenContractsRenderer.ScreenFilter> Filters,
        IReadOnlyList<ScreenContractsRenderer.ScreenFormField> Inputs,
        string? Identity,
        int? DefaultLimit);

    /// <summary>
    ///     The list facts of the list query a screen offers: the fields of the first list output of the first
    ///     offered query that has one, in output order, each with the kind its record type gives; the caller
    ///     choice inputs; the row identity; and the page size.
    /// </summary>
    /// <param name="model">The built project model holding the use case and aggregate records.</param>
    /// <param name="offers">The offered use-case ids in identifier order.</param>
    /// <returns>The list facts, or null when no offered query returns a list.</returns>
    private static ListFacts? ListFactsOf(ProjectModel model, IReadOnlyList<string> offers)
    {
        foreach (var offered in offers)
        {
            if (!model.ById.TryGetValue(offered, out var query)
                || !IsQuery(query)
                || ListItemsOf(query) is not { } items)
            {
                continue;
            }

            var fields = ObjectsIn(items, RecordFields.Fields).ToList();

            return new ListFacts(
                ColumnsOf(items, StatesOfReads(model, query)),
                FiltersOf(query),
                InputsOf(query),
                IdentityOf(items, fields),
                PageSizeOf(query));
        }

        return null;
    }

    /// <summary>
    ///     The row item node of the first list output of a query: the first output group field whose type is a list
    ///     with an item shape, in output order. Null when the query returns no list.
    /// </summary>
    /// <param name="query">The query use-case record.</param>
    /// <returns>The item node, or null.</returns>
    private static JsonElement? ListItemsOf(Record query)
    {
        if (!query.Raw.TryGetProperty(RecordFields.Outputs, out var outputs)
            || !outputs.TryGetProperty(RecordFields.Include, out var include)
            || include.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var group in include.EnumerateObject())
        {
            foreach (var listField in ObjectsIn(group.Value, RecordFields.Fields))
            {
                if (JsonString(listField, RecordFields.Type) == "list"
                    && listField.TryGetProperty(RecordFields.Items, out var items)
                    && items.ValueKind == JsonValueKind.Object)
                {
                    return items;
                }
            }
        }

        return null;
    }

    /// <summary>The columns of a list's row fields in output order, each with the kind its record type gives.</summary>
    /// <param name="items">The row item node of the list output.</param>
    /// <param name="readStates">The lifecycle states of the aggregate the query reads.</param>
    /// <returns>The columns.</returns>
    private static List<ScreenContractsRenderer.ScreenColumn> ColumnsOf(JsonElement items, IReadOnlySet<string> readStates) =>
        ObjectsIn(items, RecordFields.Fields)
            .Select(field => new ScreenContractsRenderer.ScreenColumn(
                JsonString(field, RecordFields.Name) ?? "",
                ScreenContractsRenderer.ColumnKindOf(
                    JsonString(field, RecordFields.Type),
                    IsLifecycleChoice(field, readStates))))
            .ToList();

    /// <summary>The choice inputs a query takes from its caller, with their choices in record order.</summary>
    /// <param name="query">The query use-case record.</param>
    /// <returns>One filter per caller choice input.</returns>
    private static List<ScreenContractsRenderer.ScreenFilter> FiltersOf(Record query) =>
        ObjectsIn(query.Raw, RecordFields.Inputs)
            .Where(input => JsonString(input, RecordFields.Origin) == "caller"
                && JsonString(input, RecordFields.Type) == RecordFields.Choice)
            .Select(input => new ScreenContractsRenderer.ScreenFilter(
                JsonString(input, RecordFields.Name) ?? "",
                JsonStrings(input, RecordFields.Choices)))
            .ToList();

    /// <summary>All caller inputs of a query as form fields, in record order.</summary>
    /// <param name="query">The query use-case record.</param>
    /// <returns>One form field per caller input.</returns>
    private static List<ScreenContractsRenderer.ScreenFormField> InputsOf(Record query) =>
        ObjectsIn(query.Raw, RecordFields.Inputs)
            .Where(input => JsonString(input, RecordFields.Origin) == "caller")
            .Select(input => FormFieldOf(input, ""))
            .ToList();

    /// <summary>
    ///     The row identity: the field of any type the rows list as unique, else the first id field that names the
    ///     aggregate it identifies. Null when the rows carry no such field.
    /// </summary>
    /// <param name="items">The row item node of the list output.</param>
    /// <param name="fields">The row fields in output order.</param>
    /// <returns>The identity field name, or null.</returns>
    private static string? IdentityOf(JsonElement items, IReadOnlyList<JsonElement> fields)
    {
        var unique = JsonStrings(items, RecordFields.Unique);

        return fields.Select(field => JsonString(field, RecordFields.Name))
                .FirstOrDefault(name => name is { Length: > 0 } && unique.Contains(name))
            ?? fields.Where(field => JsonString(field, RecordFields.Type) == RecordFields.Id
                    && field.TryGetProperty(RecordFields.Identifies, out _))
                .Select(field => JsonString(field, RecordFields.Name))
                .FirstOrDefault(name => name is { Length: > 0 });
    }

    /// <summary>The default page size of a query that pages its result, or null when it declares none.</summary>
    /// <param name="query">The query use-case record.</param>
    /// <returns>The default limit, or null.</returns>
    private static int? PageSizeOf(Record query)
    {
        if (query.Raw.TryGetProperty(RecordFields.Paging, out var paging)
            && paging.ValueKind == JsonValueKind.Object
            && JsonString(paging, RecordFields.Mode) == "pages"
            && paging.TryGetProperty(RecordFields.DefaultLimit, out var limit)
            && limit.TryGetInt32(out var value))
        {
            return value;
        }

        return null;
    }

    /// <summary>
    ///     The detail screen a row opens: the first leadsTo target of archetype detail whose route takes the row
    ///     identity as its parameter. Null when no target does.
    /// </summary>
    /// <param name="model">The built project model holding the target screens.</param>
    /// <param name="leadsTo">The screens the list leads to, in identifier order.</param>
    /// <param name="identity">The row identity field name.</param>
    /// <returns>The target screen id, or null.</returns>
    private static string? RowOpensOf(ProjectModel model, IReadOnlyList<ScreenContractsRenderer.LeadsToTarget> leadsTo, string identity) =>
        leadsTo.FirstOrDefault(target => model.ById.TryGetValue(target.Id, out var reached)
            && reached.Field(ArchetypeField) == "detail"
            && target.Route is { } route
            && ScreenContractsRenderer.RouteParameters(route).Contains(identity, StringComparer.Ordinal))?.Id;

    /// <summary>The string entries of one array property, in order.</summary>
    /// <param name="node">The object holding the array.</param>
    /// <param name="key">The array property name.</param>
    /// <returns>The string entries, or none when the property is absent or not an array.</returns>
    private static List<string> JsonStrings(JsonElement node, string key) =>
        node.ValueKind == JsonValueKind.Object
        && node.TryGetProperty(key, out var array)
        && array.ValueKind == JsonValueKind.Array
            ? array.EnumerateArray()
                .Where(entry => entry.ValueKind == JsonValueKind.String)
                .Select(entry => entry.GetString()!)
                .ToList()
            : [];

    /// <summary>Whether a choice field holds only lifecycle states of the aggregates its query reads.</summary>
    /// <param name="field">The output field record node.</param>
    /// <param name="readStates">The state names of every aggregate the query reads.</param>
    /// <returns>True when the field is a non-empty choice whose every choice is a read lifecycle state.</returns>
    private static bool IsLifecycleChoice(JsonElement field, IReadOnlySet<string> readStates)
    {
        if (JsonString(field, RecordFields.Type) != RecordFields.Choice
            || !field.TryGetProperty(RecordFields.Choices, out var choices)
            || choices.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        var values = choices.EnumerateArray()
            .Where(choice => choice.ValueKind == JsonValueKind.String)
            .Select(choice => choice.GetString()!)
            .ToList();

        return values.Count > 0 && values.All(readStates.Contains);
    }

    /// <summary>The lifecycle state names of every aggregate a use case reads.</summary>
    /// <param name="model">The built project model holding the aggregate records.</param>
    /// <param name="useCase">The use case record whose reads are named.</param>
    /// <returns>The distinct state names with ordinal comparison.</returns>
    private static HashSet<string> StatesOfReads(ProjectModel model, Record useCase)
    {
        var states = new HashSet<string>(StringComparer.Ordinal);

        foreach (var id in useCase.Ids(RecordFields.Reads))
        {
            if (!model.ById.TryGetValue(id, out var aggregate))
            {
                continue;
            }

            foreach (var state in ObjectsIn(aggregate.Raw, RecordFields.States))
            {
                if (JsonString(state, RecordFields.Name) is { Length: > 0 } name)
                {
                    states.Add(name);
                }
            }
        }

        return states;
    }

    /// <summary>The object entries of one array property, in order.</summary>
    /// <param name="node">The object holding the array.</param>
    /// <param name="key">The array property name.</param>
    /// <returns>The object entries, or none when the property is absent or not an array.</returns>
    private static IEnumerable<JsonElement> ObjectsIn(JsonElement node, string key)
    {
        if (node.ValueKind != JsonValueKind.Object
            || !node.TryGetProperty(key, out var array)
            || array.ValueKind != JsonValueKind.Array)
        {
            yield break;
        }

        foreach (var entry in array.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.Object)
            {
                yield return entry;
            }
        }
    }

    /// <summary>The entry point formats of a frontend: the money and moment patterns its first entry point declares.</summary>
    /// <param name="model">The built project model holding the entry point records.</param>
    /// <param name="frontend">The frontend whose entry points are read.</param>
    /// <returns>The formats, or null when no entry point of the frontend declares both patterns.</returns>
    internal static ScreenContractsRenderer.EntryPointFormats? EntryPointFormatsOf(ProjectModel model, FrontendConfig frontend)
    {
        foreach (var point in FrontendRecords.EntryPointsOf(model, frontend))
        {
            if (model.ById.TryGetValue(point, out var entry)
                && entry.Raw.TryGetProperty(RecordFields.Formats, out var formats)
                && JsonString(formats, "money") is { Length: > 0 } money
                && JsonString(formats, "moment") is { Length: > 0 } moment)
            {
                return new ScreenContractsRenderer.EntryPointFormats(money, moment);
            }
        }

        return null;
    }

    /// <summary>The screen field holding the advisory intent family.</summary>
    private const string ArchetypeField = "archetype";

    /// <summary>Renders the navigation of one frontend: the groups, levels and storage of its entry points.</summary>
    /// <param name="model">The built project model holding the entry point and screen records.</param>
    /// <param name="frontend">The frontend the navigation belongs to.</param>
    /// <returns>The navigation file text with LF line endings.</returns>
    private static string RenderNavigation(ProjectModel model, FrontendConfig frontend)
    {
        var groups = new List<NavigationRenderer.NavigationGroup>();
        var levels = new List<NavigationRenderer.DetailLevel>();
        var seenLevels = new HashSet<string>(StringComparer.Ordinal);
        string? storage = null;

        var recordIds = FrontendRecords.EntryPointsOf(model, frontend);
        foreach (var point in recordIds)
        {
            if (!model.ById.TryGetValue(point, out var entry)
                || entry.Raw.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            groups.AddRange(NavigationGroupsOf(entry.Raw, model));

            if (entry.Raw.TryGetProperty("detailLevels", out var declared)
                && declared.ValueKind == JsonValueKind.Array)
            {
                foreach (var level in declared.EnumerateArray())
                {
                    if (level.ValueKind == JsonValueKind.Object
                        && level.TryGetProperty("id", out var id)
                        && id.ValueKind == JsonValueKind.String
                        && id.GetString() is { Length: > 0 } levelId
                        && level.TryGetProperty("label", out var label)
                        && label.ValueKind == JsonValueKind.String
                        && label.GetString() is { Length: > 0 } levelLabel
                        && seenLevels.Add(levelId))
                    {
                        levels.Add(new NavigationRenderer.DetailLevel(levelId, levelLabel));
                    }
                }
            }

            storage ??= JsonString(entry.Raw, "detailLevelStorage");
        }

        return NavigationRenderer.RenderTypeScript(groups, levels, storage, recordIds);
    }

    /// <summary>The navigation groups one entry point declares, with each item href resolved from its screen route.</summary>
    /// <param name="entry">The entry point record node.</param>
    /// <param name="model">The built project model holding the screen records.</param>
    /// <returns>The groups in declaration order, skipping items with no label or no address.</returns>
    private static List<NavigationRenderer.NavigationGroup> NavigationGroupsOf(JsonElement entry, ProjectModel model)
    {
        var groups = new List<NavigationRenderer.NavigationGroup>();

        if (!entry.TryGetProperty("navigation", out var navigation)
            || navigation.ValueKind != JsonValueKind.Array)
        {
            return groups;
        }

        foreach (var group in navigation.EnumerateArray())
        {
            if (group.ValueKind != JsonValueKind.Object
                || JsonString(group, "name") is not { Length: > 0 } name)
            {
                continue;
            }

            var items = new List<NavigationRenderer.NavigationItem>();

            if (group.TryGetProperty("items", out var declared)
                && declared.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in declared.EnumerateArray())
                {
                    if (ReadNavigationItem(item, model, allowChildren: true) is { } navItem)
                    {
                        items.Add(navItem);
                    }
                }
            }

            groups.Add(new NavigationRenderer.NavigationGroup(
                name, items, JsonString(group, "detailLevel")));
        }

        return groups;
    }

    /// <summary>Reads one navigation item from the entry point JSON, recursing one level for child subpage links.</summary>
    /// <param name="item">The navigation item JSON object.</param>
    /// <param name="model">The project model used to resolve screen routes.</param>
    /// <param name="allowChildren">Whether one level of child subpage links is read.</param>
    /// <returns>The parsed navigation item, or null when it lacks a label and both href and children.</returns>
    private static NavigationRenderer.NavigationItem? ReadNavigationItem(
        JsonElement item,
        ProjectModel model,
        bool allowChildren)
    {
        if (item.ValueKind != JsonValueKind.Object
            || JsonString(item, "label") is not { Length: > 0 } label)
        {
            return null;
        }

        var href = ItemHrefOf(item, model);
        List<NavigationRenderer.NavigationItem>? children = null;

        if (allowChildren
            && item.TryGetProperty("children", out var rawChildren)
            && rawChildren.ValueKind == JsonValueKind.Array)
        {
            var collected = new List<NavigationRenderer.NavigationItem>();
            foreach (var child in rawChildren.EnumerateArray())
            {
                if (ReadNavigationItem(child, model, allowChildren: false) is { } childItem)
                {
                    collected.Add(childItem);
                }
            }

            if (collected.Count > 0)
            {
                children = collected;
            }
        }

        if (href is not { Length: > 0 } && children is null)
        {
            return null;
        }

        var defaultOpen = item.TryGetProperty("defaultOpen", out var openProp)
            && openProp.ValueKind == JsonValueKind.True;
        var navPermissions = NavigationPermissionsOf(item, model);

        return new NavigationRenderer.NavigationItem(
            label,
            href,
            JsonString(item, "detailLevel"),
            JsonString(item, "icon"),
            defaultOpen,
            children,
            navPermissions);
    }

    /// <summary>Computes the sorted distinct permission identifiers for one navigation item's linked screen, or null when none apply.</summary>
    /// <param name="item">The navigation item JSON object.</param>
    /// <param name="model">The built project model holding screens and use cases.</param>
    /// <returns>Sorted distinct permission identifiers, or null.</returns>
    private static List<string>? NavigationPermissionsOf(JsonElement item, ProjectModel model)
    {
        if (JsonString(item, "screen") is not { Length: > 0 } screenId
            || !model.ById.TryGetValue(screenId, out var screen))
        {
            return null;
        }

        var permissions = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var offered in screen.Ids(RecordFields.Offers))
        {
            if (model.ById.TryGetValue(offered, out var useCase)
                && UseCaseQueries.GrantedPermission(useCase) is { } grant)
            {
                permissions.Add(grant);
            }
        }

        return permissions.Count > 0 ? [.. permissions] : null;
    }

    /// <summary>Builds per-offered-use-case operation descriptors (operationId, kind, refusals, queryKey) for a screen contract.</summary>
    /// <param name="model">The built project model holding use-case and result records.</param>
    /// <param name="offers">The offered use-case identifiers.</param>
    /// <param name="openApiIndex">The parsed OpenAPI metadata index for the frontend's client contract.</param>
    /// <returns>The offered operation descriptors in offer order.</returns>
    private static List<ScreenContractsRenderer.OfferedOperation> OfferedOperationsOf(
        ProjectModel model,
        IReadOnlyList<string> offers,
        OpenApiMetadataIndex openApiIndex)
    {
        var operations = new List<ScreenContractsRenderer.OfferedOperation>();

        foreach (var useCaseId in offers)
        {
            if (!model.ById.TryGetValue(useCaseId, out var useCase))
            {
                continue;
            }

            var kind = useCase.Field(RecordFields.Kind) ?? "";
            var openApiOp = openApiIndex.OperationsByUseCase.TryGetValue(useCaseId, out var found) ? found : null;
            var fallbackOpId = Identifiers.TrySplit(useCaseId, out _, out _, out var name) && name.Length > 0
                ? SyncNaming.ModulePascal(name)
                : "";
            var operationId = openApiOp is { OperationId.Length: > 0 } ? openApiOp.OperationId : fallbackOpId;

            var refusalCodes = new SortedSet<string>(StringComparer.Ordinal);

            if (openApiOp is { Refusals.Count: > 0 })
            {
                foreach (var refusal in openApiOp.Refusals)
                {
                    refusalCodes.Add(refusal.Code);
                }
            }

            foreach (var result in ObjectsIn(useCase.Raw, RecordFields.Results))
            {
                if (JsonString(result, RecordFields.Outcome) == "refusal"
                    && RefusalCode.CodeOf(JsonString(result, RecordFields.Refusal) ?? JsonString(result, RecordFields.Code)) is { Length: > 0 } code)
                {
                    refusalCodes.Add(code);
                }
            }

            foreach (var child in model.Records.Where(record => record.Type == RecordTypes.Result && string.Equals(record.PageId, useCaseId, StringComparison.Ordinal)))
            {
                if (child.Field(RecordFields.Outcome) == "refusal"
                    && RefusalCode.Of(child) is { Length: > 0 } code)
                {
                    refusalCodes.Add(code);
                }
            }

            IReadOnlyList<string>? queryKey = null;

            if (string.Equals(kind, "query", StringComparison.Ordinal)
                && Identifiers.TrySplit(useCaseId, out _, out var home, out var useCaseName)
                && home is { Length: > 0 }
                && useCaseName.Length > 0)
            {
                queryKey = [home, useCaseName];
            }

            operations.Add(new ScreenContractsRenderer.OfferedOperation(
                useCaseId,
                operationId,
                kind,
                [.. refusalCodes],
                queryKey));
        }

        return operations;
    }

    /// <summary>Builds per-use-case localized refusal dictionaries from every use-case record's declared refusal results.</summary>
    /// <param name="model">The built project model holding use-case and result records.</param>
    /// <returns>The per-use-case refusal dictionaries in use-case identifier order.</returns>
    private static List<RefusalCodesRenderer.UseCaseRefusalDictionary> UseCaseRefusalsOf(ProjectModel model)
    {
        var dictionaries = new List<RefusalCodesRenderer.UseCaseRefusalDictionary>();

        foreach (var useCase in model.Records
            .Where(record => record.Type == RecordTypes.UseCase && !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            var results = new List<RefusalCodesRenderer.UseCaseRefusalResult>();

            foreach (var result in ObjectsIn(useCase.Raw, RecordFields.Results))
            {
                if (JsonString(result, RecordFields.Outcome) != "refusal")
                {
                    continue;
                }

                var code = RefusalCode.CodeOf(JsonString(result, RecordFields.Refusal) ?? JsonString(result, RecordFields.Code));

                if (code is not { Length: > 0 })
                {
                    continue;
                }

                var message = JsonString(result, RecordFields.Message);
                Dictionary<string, string>? translations = null;

                if (result.TryGetProperty("translations", out var translationsNode)
                    && translationsNode.ValueKind == JsonValueKind.Object)
                {
                    translations = new Dictionary<string, string>(StringComparer.Ordinal);

                    foreach (var prop in translationsNode.EnumerateObject())
                    {
                        if (prop.Value.ValueKind == JsonValueKind.String
                            && prop.Value.GetString() is { } translated)
                        {
                            translations[prop.Name] = translated;
                        }
                    }
                }

                results.Add(new RefusalCodesRenderer.UseCaseRefusalResult(code, message, translations));
            }

            if (results.Count > 0)
            {
                dictionaries.Add(new RefusalCodesRenderer.UseCaseRefusalDictionary(useCase.Id, results));
            }
        }

        return dictionaries;
    }

    /// <summary>Reads the default locale and secondary locales declared on browser entry points.</summary>
    /// <param name="model">The built project model holding entry-point records.</param>
    /// <returns>The default locale (defaulting to <c>en</c>) and any secondary locales in sorted order.</returns>
    private static (string DefaultLocale, IReadOnlyList<string>? SecondaryLocales) DeclaredBrowserLocales(ProjectModel model)
    {
        var ordered = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var ep in model.Records
            .Where(record => record.Type == RecordTypes.EntryPoint && !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            foreach (var lang in JsonStrings(ep.Raw, RecordFields.Languages))
            {
                var trimmed = lang.Trim();

                if (trimmed.Length > 0 && seen.Add(trimmed))
                {
                    ordered.Add(trimmed);
                }
            }
        }

        if (ordered.Count == 0)
        {
            return ("en", null);
        }

        var defaultLocale = ordered[0];
        var secondary = ordered.Skip(1).ToList();
        return (defaultLocale, secondary.Count > 0 ? secondary : null);
    }

    /// <summary>The address one navigation item opens: its screen's route, or the item's own route.</summary>
    /// <param name="item">The navigation item node.</param>
    /// <param name="model">The built project model holding the screen records.</param>
    /// <returns>The route, or null when neither the screen nor the item names one.</returns>
    private static string? ItemHrefOf(JsonElement item, ProjectModel model)
    {
        if (JsonString(item, "screen") is { Length: > 0 } screenId
            && model.ById.TryGetValue(screenId, out var screen)
            && screen.Field(RecordFields.Route) is { Length: > 0 } route)
        {
            return route;
        }

        return JsonString(item, "route");
    }

    /// <summary>The string a JSON object holds under a key, or null.</summary>
    /// <param name="node">The object holding the key.</param>
    /// <param name="key">The key.</param>
    /// <returns>The string, or null.</returns>
    private static string? JsonString(JsonElement node, string key) =>
        node.ValueKind == JsonValueKind.Object
        && node.TryGetProperty(key, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>Resolves the TypeScript import specifier for <c>PermissionId</c> from a frontend's shared API client package when available.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="frontend">The frontend emitting <c>capabilities.ts</c>.</param>
    /// <returns>The package import specifier such as <c>@claimwick/api/litespec/permissions</c>, or null.</returns>
    private static string? PermissionsImportFor(ProjectModel model, FrontendConfig frontend)
    {
        var packageRoot = model.Config.DeclaredApiClientRoot
            ?? (frontend.Client is { } client ? Path.GetDirectoryName(LitespecFolder(client.Generated)) : null);

        if (packageRoot is not { Length: > 0 })
        {
            return null;
        }

        var packageJson = Path.Combine(packageRoot, "package.json");

        if (!File.Exists(packageJson) && Path.GetFileName(packageRoot).Equals("src", StringComparison.OrdinalIgnoreCase))
        {
            packageJson = Path.Combine(Path.GetDirectoryName(packageRoot) ?? "", "package.json");
        }

        if (!File.Exists(packageJson))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(packageJson));

            if (doc.RootElement.TryGetProperty("name", out var nameProp)
                && nameProp.ValueKind == JsonValueKind.String
                && nameProp.GetString() is { Length: > 0 } packageName)
            {
                return $"{packageName}/litespec/permissions";
            }
        }
        catch (IOException)
        {
        }
        catch (JsonException)
        {
        }

        return null;
    }

    /// <summary>One screen capability per screen route in route order, optionally filtered to one frontend's entry points.</summary>
    /// <param name="model">The built project model holding the screens and use cases.</param>
    /// <param name="frontend">Optional frontend restricting routes to that frontend's entry points; null includes every screen.</param>
    /// <returns>The screen capabilities in route order.</returns>
    private static List<CapabilitiesRenderer.ScreenCapability> ScreenCapabilities(ProjectModel model, FrontendConfig? frontend = null)
    {
        var screens = new List<CapabilitiesRenderer.ScreenCapability>();
        var entryPoints = frontend is not null
            ? new HashSet<string>(FrontendRecords.EntryPointsOf(model, frontend), StringComparer.Ordinal)
            : null;

        foreach (var screen in model.Records
            .Where(record => record.Type == RecordTypes.Screen && !record.Derived)
            .OrderBy(record => record.Field(RecordFields.Route) ?? "", StringComparer.Ordinal)
            .ThenBy(record => record.Id, StringComparer.Ordinal))
        {
            if (screen.Field(RecordFields.Route) is not { Length: > 0 } route)
            {
                continue;
            }

            if (entryPoints is not null
                && (FrontendRecords.EntryPointOf(screen) is not { } point || !entryPoints.Contains(point)))
            {
                continue;
            }

            var permissions = new SortedSet<string>(StringComparer.Ordinal);

            foreach (var offered in screen.Ids(RecordFields.Offers))
            {
                if (model.ById.TryGetValue(offered, out var useCase)
                    && UseCaseQueries.GrantedPermission(useCase) is { } grant)
                {
                    permissions.Add(grant);
                }
            }

            if (screens.All(known => known.Route != route))
            {
                screens.Add(new CapabilitiesRenderer.ScreenCapability(route, [.. permissions]));
            }
        }

        return screens;
    }

    /// <summary>
    ///     The generated files that exist on disk and the current plan no longer produces: the old
    ///     generated file beside each rendered C# file that replaces it, and every orphan
    ///     <c>*.generated.cs</c> file in a folder a rendered file lands in that no rendered file
    ///     produces any more, so <c>sync</c> removes it and <c>sync --check</c> reports it. A file
    ///     both replaced and orphaned is deleted once, as the replaced file.
    /// </summary>
    /// <param name="model">The built project model used to scan frontend generated slice and shell directories.</param>
    /// <param name="files">The rendered files.</param>
    /// <param name="errors">The target errors of the plan; a non-empty list stands the recursive orphan sweep down from deleting.</param>
    /// <param name="skippedOrphans">Receives the orphan generated files the stood-down recursive sweep records instead of deleting, relative to the consumer root with forward slashes and sorted; empty when the sweep ran or a filter stood it down.</param>
    /// <returns>The old files that exist and the command deletes, in render order, then orphans in path order.</returns>
    private static List<DeletedFile> DeletionsOf(
        ProjectModel model,
        IReadOnlyList<SyncedFile> files,
        List<string> errors,
        out IReadOnlyList<string> skippedOrphans)
    {
        var deletions = new List<DeletedFile>();
        var deleted = new HashSet<string>(StringComparer.Ordinal);

        foreach (var file in files)
        {
            if (!file.AbsolutePath.EndsWith(".cs", StringComparison.Ordinal))
            {
                continue;
            }

            var old = Path.Combine(
                Path.GetDirectoryName(file.AbsolutePath) ?? "",
                Path.GetFileNameWithoutExtension(file.AbsolutePath) + ".generated.cs");

            if (File.Exists(old) && deleted.Add(old))
            {
                deletions.Add(new DeletedFile(old, file.AbsolutePath));
            }
        }

        var produced = files
            .Select(file => Path.GetFullPath(file.AbsolutePath))
            .ToHashSet(StringComparer.Ordinal);
        var folders = files
            .Where(file => file.AbsolutePath.EndsWith(".cs", StringComparison.Ordinal))
            .Select(file => Path.GetDirectoryName(file.AbsolutePath))
            .Where(folder => folder is { Length: > 0 })
            .Select(folder => folder!)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(folder => folder, StringComparer.Ordinal);

        foreach (var folder in folders)
        {
            string[] orphans;

            try
            {
                orphans = Directory.GetFiles(folder, "*.generated.cs");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var orphan in orphans.Select(Path.GetFullPath).OrderBy(path => path, StringComparer.Ordinal))
            {
                if (!produced.Contains(orphan) && deleted.Add(orphan))
                {
                    deletions.Add(new DeletedFile(orphan, orphan));
                }
            }
        }

        CollectLegacyDotnetOrphanDeletions(model, produced, deleted, deletions);

        if (string.IsNullOrWhiteSpace(CurrentOptions.FilterKind)
            && string.IsNullOrWhiteSpace(CurrentOptions.FilterModule)
            && !CurrentOptions.DotnetOnly)
        {
            CollectFrontendOrphanDeletions(model, produced, deleted, deletions);
        }

        skippedOrphans = [];

        // With target errors the sweep cannot tell the files of a failed target
        // from orphans, so it stands down from deleting; the folder-level
        // deletions above still run, and the sweep records the orphans it
        // stood down from deleting so the caller can report them.
        if (string.IsNullOrWhiteSpace(CurrentOptions.FilterKind)
            && string.IsNullOrWhiteSpace(CurrentOptions.FilterModule)
            && string.IsNullOrWhiteSpace(CurrentOptions.FilterRecord))
        {
            if (errors.Count == 0)
            {
                CollectRecursiveOrphanDeletions(model, produced, deleted, deletions);
            }
            else
            {
                var skipped = new List<string>();
                CollectRecursiveOrphanDeletions(model, produced, deleted, deletions, skipped);
                skippedOrphans = skipped
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(path => path, StringComparer.Ordinal)
                    .ToList();
            }
        }

        return deletions;
    }

    /// <summary>
    ///     The orphan generated files a full recursive sweep finds under the configured backend
    ///     roots, their Contracts sibling folders, the test roots, the withheld root, and the
    ///     declared sync target folders, plus the frontend generated files under the declared
    ///     frontend library folders and the client litespec folder when the plan is not
    ///     dotnet-only: every <c>*.generated.cs</c> file (and frontend
    ///     <c>*.generated.ts</c> or <c>*.generated.svelte.ts</c> file) that stands on disk
    ///     under one of those roots and that the current plan does not produce, including
    ///     files in renamed or retired subfolders no rendered file lands in any more. Build
    ///     output and dependency folders are never descended into. When
    ///     <paramref name="skippedOrphans"/> is given, the sweep records the orphan paths
    ///     there instead of scheduling deletions, so a stood-down sweep reports them
    ///     without deleting files of a failed target.
    /// </summary>
    /// <param name="model">The built project model holding the configured roots and targets.</param>
    /// <param name="produced">The full paths of every file produced by the current sync plan.</param>
    /// <param name="deleted">The set of already scheduled deletion paths to avoid duplicates.</param>
    /// <param name="deletions">The deletion list to append the orphan files to.</param>
    /// <param name="skippedOrphans">When non-null, collects the relative paths of sweep orphans here instead of appending them to <paramref name="deletions"/>.</param>
    private static void CollectRecursiveOrphanDeletions(
        ProjectModel model,
        HashSet<string> produced,
        HashSet<string> deleted,
        List<DeletedFile> deletions,
        List<string>? skippedOrphans = null)
    {
        var backendRoots = new SortedSet<string>(StringComparer.Ordinal);
        var frontendRoots = new SortedSet<string>(StringComparer.Ordinal);

        void AddBackendRoot(string? folder)
        {
            if (!string.IsNullOrWhiteSpace(folder))
            {
                var full = Path.GetFullPath(folder);

                if (Directory.Exists(full))
                {
                    backendRoots.Add(full);
                }
            }
        }

        void AddFrontendRoot(string? folder)
        {
            if (!string.IsNullOrWhiteSpace(folder))
            {
                var full = Path.GetFullPath(folder);

                if (Directory.Exists(full))
                {
                    frontendRoots.Add(full);
                }
            }
        }

        foreach (var moduleRoot in model.Config.ModulesRoots)
        {
            AddBackendRoot(moduleRoot);
            var modulesFolder = Path.GetDirectoryName(
                Path.GetFullPath(moduleRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

            if (!string.IsNullOrEmpty(modulesFolder))
            {
                AddBackendRoot(modulesFolder);
            }
        }

        foreach (var root in model.Config.WebApiRoots)
        {
            AddBackendRoot(root);
        }

        foreach (var root in model.Config.WorkerRoots)
        {
            AddBackendRoot(root);
        }

        foreach (var root in model.Config.TestRoots)
        {
            AddBackendRoot(root);
        }

        AddBackendRoot(model.Config.KernelRoot);
        AddBackendRoot(model.Config.PlatformRoot);
        AddBackendRoot(Path.Combine(model.Config.Root, ".litespec", "proof", "withheld"));

        var targets = model.Config.Sync.Count > 0 ? model.Config.Sync : DeriveTargets(model);

        foreach (var target in targets.Where(candidate => candidate.Stack == "dotnet"))
        {
            var scanRelative = ScanRootOf(target.Path);

            if (scanRelative.Length > 0)
            {
                AddBackendRoot(Combine(model.Config.Root, scanRelative));
            }
        }

        if (!CurrentOptions.DotnetOnly)
        {
            foreach (var frontend in model.Config.Frontends.Where(candidate => candidate.Platform == "svelte"))
            {
                AddFrontendRoot(Path.Combine(frontend.Path, "src", "lib"));
            }

            if (!string.IsNullOrWhiteSpace(model.Config.ApiClientSrc))
            {
                AddFrontendRoot(Path.Combine(model.Config.ApiClientSrc, "litespec"));
            }

            foreach (var target in targets.Where(candidate => candidate.Stack == "svelte"))
            {
                var scanRelative = ScanRootOf(target.Path);

                if (scanRelative.Length > 0)
                {
                    AddFrontendRoot(Combine(model.Config.Root, scanRelative));
                }
            }
        }

        foreach (var root in backendRoots)
        {
            CollectSweepOrphans(root, backend: true, produced, deleted, deletions, skippedOrphans, model.Config.Root);
        }

        foreach (var root in frontendRoots)
        {
            CollectSweepOrphans(root, backend: false, produced, deleted, deletions, skippedOrphans, model.Config.Root);
        }
    }

    /// <summary>The scan root of one sync target path: the folder before the first placeholder segment, or the whole path when it holds no placeholder.</summary>
    /// <param name="path">The target path relative to the consumer root, with forward slashes.</param>
    /// <returns>The relative scan root, or empty when the path names no folder.</returns>
    private static string ScanRootOf(string path)
    {
        var placeholder = path.IndexOf('{', StringComparison.Ordinal);

        if (placeholder < 0)
        {
            return path.TrimEnd('/', '\\');
        }

        var before = path[..placeholder];
        var slash = before.LastIndexOfAny(['/','\\']);
        return slash >= 0 ? before[..slash] : before.TrimEnd('/', '\\');
    }

    /// <summary>Appends every generated file under one root that the current plan does not produce, skipping build output and dependency folders.</summary>
    /// <param name="root">The absolute root folder to sweep.</param>
    /// <param name="backend">True for backend roots holding <c>.generated.cs</c> files; false for frontend roots holding generated TypeScript files.</param>
    /// <param name="produced">The full paths of every file produced by the current sync plan.</param>
    /// <param name="deleted">The set of already scheduled deletion paths to avoid duplicates.</param>
    /// <param name="deletions">The deletion list to append the orphan files to.</param>
    /// <param name="skippedOrphans">When non-null, collects orphan paths relative to <paramref name="consumerRoot"/> here instead of appending them to <paramref name="deletions"/>.</param>
    /// <param name="consumerRoot">The consumer root a skipped orphan path is made relative to; the swept root stands in when it is null.</param>
    private static void CollectSweepOrphans(
        string root,
        bool backend,
        HashSet<string> produced,
        HashSet<string> deleted,
        List<DeletedFile> deletions,
        List<string>? skippedOrphans = null,
        string? consumerRoot = null)
    {
        var skipped = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "bin",
            "obj",
            "node_modules",
            ".git",
        };
        var found = new List<string>();
        var pending = new Stack<string>();
        pending.Push(Path.GetFullPath(root));

        while (pending.Count > 0)
        {
            var folder = pending.Pop();

            try
            {
                foreach (var file in Directory.GetFiles(folder))
                {
                    if (IsSweepGenerated(file, backend))
                    {
                        found.Add(Path.GetFullPath(file));
                    }
                }

                foreach (var subfolder in Directory.GetDirectories(folder))
                {
                    if (!skipped.Contains(Path.GetFileName(subfolder)))
                    {
                        pending.Push(Path.GetFullPath(subfolder));
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }
        }

        foreach (var orphan in found.OrderBy(path => path, StringComparer.Ordinal))
        {
            if (!produced.Contains(orphan) && deleted.Add(orphan))
            {
                if (skippedOrphans is not null)
                {
                    skippedOrphans.Add(PathText.Relative(consumerRoot ?? root, orphan));
                }
                else
                {
                    deletions.Add(new DeletedFile(orphan, orphan));
                }
            }
        }
    }

    /// <summary>Whether one file name is a generated file of the swept kind: a backend <c>.generated.cs</c> file, or a frontend generated TypeScript file.</summary>
    /// <param name="file">The absolute file path.</param>
    /// <param name="backend">True when sweeping a backend root.</param>
    /// <returns>True when the file name matches the swept generated suffix.</returns>
    private static bool IsSweepGenerated(string file, bool backend) =>
        backend
            ? file.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
            : file.EndsWith(".generated.ts", StringComparison.OrdinalIgnoreCase)
                || file.EndsWith(".generated.svelte.ts", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    ///     Every generated file left in a legacy <c>Generated</c> folder, the legacy projector file beside each read model,
    ///     the legacy unprefixed refusal codes, permissions, and event decisions files beside each module,
    ///     the stale generated product DbContext in module <c>Infrastructure/Persistence</c> folders the current plan no longer
    ///     produces, and the stale aggregate companion files in <c>Domain</c> folders no rendered file lands in any more, so
    ///     <c>sync</c> removes them and <c>sync --check</c> reports them. The current homes outside <c>Generated</c> folders are
    ///     never scheduled here: the folder scan visits only folders named <c>Generated</c>, and the projector scan visits only
    ///     the one legacy projector file name.
    /// </summary>
    /// <param name="model">The built project model used to resolve aggregate folders.</param>
    /// <param name="produced">The full paths of every file produced by the current sync plan.</param>
    /// <param name="deleted">The set of already scheduled deletion paths to avoid duplicates.</param>
    /// <param name="deletions">The deletion list to append the legacy and stale files to.</param>
    private static void CollectLegacyDotnetOrphanDeletions(
        ProjectModel model,
        HashSet<string> produced,
        HashSet<string> deleted,
        List<DeletedFile> deletions)
    {
        CollectLegacyWithheldDeletions(model, produced, deleted, deletions);
        CollectLegacyGeneratedFolderDeletions(model, produced, deleted, deletions);
        CollectLegacyProjectorDeletions(model, produced, deleted, deletions);
        CollectLegacyUnprefixedStemDeletions(model, produced, deleted, deletions);

        if (string.IsNullOrWhiteSpace(CurrentOptions.FilterKind)
            || string.Equals(CurrentOptions.FilterKind, "persistence-registry", StringComparison.OrdinalIgnoreCase))
        {
            var product = DeriveProductNamespace(model.Config);
            var dbContextFileName = product + "DbContext.generated.cs";
            var moduleRoots = new SortedSet<string>(StringComparer.Ordinal);

            foreach (var configuredRoot in model.Config.ModulesRoots)
            {
                if (string.IsNullOrWhiteSpace(configuredRoot))
                {
                    continue;
                }

                var fullConfigured = Path.GetFullPath(configuredRoot);
                moduleRoots.Add(fullConfigured);
                var modulesFolder = Path.GetDirectoryName(
                    fullConfigured.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

                if (string.IsNullOrEmpty(modulesFolder) || !Directory.Exists(modulesFolder))
                {
                    continue;
                }

                string[] siblings;

                try
                {
                    siblings = Directory.GetDirectories(modulesFolder);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                foreach (var sibling in siblings)
                {
                    moduleRoots.Add(Path.GetFullPath(sibling));
                }
            }

            var persistenceTargets = model.Config.Sync.Count > 0 ? model.Config.Sync : DeriveTargets(model);
            var persistenceTarget = persistenceTargets.FirstOrDefault(
                target => string.Equals(target.Kind, "persistence-registry", StringComparison.OrdinalIgnoreCase));

            if (persistenceTarget is not null)
            {
                var recordModules = model.Records
                    .Where(record => !record.Derived && record.Module is { Length: > 0 }
                        && (record.Type == RecordTypes.Aggregate || record.Type == RecordTypes.ReadModel))
                    .Select(record => record.Module!)
                    .Distinct(StringComparer.Ordinal);

                foreach (var module in recordModules)
                {
                    if (!MatchesModuleFilter(module))
                    {
                        continue;
                    }

                    moduleRoots.Add(Path.GetFullPath(DotnetFolder(model.Config.Root, persistenceTarget, module)));
                }
            }

            foreach (var moduleRoot in moduleRoots)
            {
                var leaf = Path.GetFileName(moduleRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                var dot = leaf.LastIndexOf('.');
                var moduleName = dot >= 0 && dot + 1 < leaf.Length ? leaf[(dot + 1)..] : leaf;

                if (!MatchesModuleFilter(moduleName))
                {
                    continue;
                }

                var full = Path.GetFullPath(Path.Combine(moduleRoot, "Infrastructure", "Persistence", dbContextFileName));

                if (produced.Contains(full) || deleted.Contains(full) || !File.Exists(full))
                {
                    continue;
                }

                string text;

                try
                {
                    text = File.ReadAllText(full);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                if (text.StartsWith(SyncNaming.HeaderLine, StringComparison.Ordinal) && deleted.Add(full))
                {
                    deletions.Add(new DeletedFile(full, full));
                }
            }
        }

        if (string.IsNullOrWhiteSpace(CurrentOptions.FilterRecord)
            && (string.IsNullOrWhiteSpace(CurrentOptions.FilterKind)
                || string.Equals(CurrentOptions.FilterKind, "reaction-dispatch", StringComparison.OrdinalIgnoreCase)))
        {
            var reactionTargets = model.Config.Sync.Count > 0 ? model.Config.Sync : DeriveTargets(model);
            var reactionTarget = reactionTargets.FirstOrDefault(
                target => string.Equals(target.Kind, "reaction-dispatch", StringComparison.OrdinalIgnoreCase));

            if (reactionTarget is not null)
            {
                var reactionModules = model.Records
                    .Where(record => record.Type == RecordTypes.Reaction && !record.Derived && record.Module is { Length: > 0 })
                    .Select(record => record.Module!)
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(module => module, StringComparer.Ordinal);

                foreach (var module in reactionModules)
                {
                    if (!MatchesModuleFilter(module))
                    {
                        continue;
                    }

                    var reactionsRoot = Path.Combine(DotnetFolder(model.Config.Root, reactionTarget, module), "Application", "Reactions");

                    if (!Directory.Exists(reactionsRoot))
                    {
                        continue;
                    }

                    string[] staleHandlers;

                    try
                    {
                        staleHandlers = Directory.GetFiles(reactionsRoot, "*EventHandler.generated.cs", SearchOption.AllDirectories);
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        continue;
                    }

                    foreach (var handler in staleHandlers.OrderBy(path => path, StringComparer.Ordinal))
                    {
                        var full = Path.GetFullPath(handler);

                        if (produced.Contains(full) || deleted.Contains(full))
                        {
                            continue;
                        }

                        string text;

                        try
                        {
                            text = File.ReadAllText(full);
                        }
                        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                        {
                            continue;
                        }

                        if (text.StartsWith(SyncNaming.HeaderLine, StringComparison.Ordinal) && deleted.Add(full))
                        {
                            deletions.Add(new DeletedFile(full, full));
                        }
                    }
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(CurrentOptions.FilterKind)
            && !string.Equals(CurrentOptions.FilterKind, "aggregate-transition-guards", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var targets = model.Config.Sync.Count > 0 ? model.Config.Sync : DeriveTargets(model);
        var guardsTarget = targets.FirstOrDefault(
            target => string.Equals(target.Kind, "aggregate-transition-guards", StringComparison.OrdinalIgnoreCase));

        if (guardsTarget is null)
        {
            return;
        }

        foreach (var record in model.Records
            .Where(record => record.Type == RecordTypes.Aggregate && !record.Derived && record.Module is { Length: > 0 })
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            var module = record.Module!;

            if (!MatchesModuleFilter(module))
            {
                continue;
            }

            if (!Identifiers.TrySplit(record.Id, out _, out _, out var name) || name.Length == 0)
            {
                continue;
            }

            var pascal = SyncNaming.ModulePascal(name);
            var plural = SyncNaming.PluralPascal(name);
            var folder = Path.Combine(DotnetFolder(model.Config.Root, guardsTarget, module), "Domain", plural);
            var candidate = Path.GetFullPath(Path.Combine(folder, $"{pascal}.generated.cs"));

            if (produced.Contains(candidate) || deleted.Contains(candidate) || !File.Exists(candidate))
            {
                continue;
            }

            string text;

            try
            {
                text = File.ReadAllText(candidate);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            if (text.StartsWith(SyncNaming.HeaderLine, StringComparison.Ordinal) && deleted.Add(candidate))
            {
                deletions.Add(new DeletedFile(candidate, candidate));
            }
        }
    }

    /// <summary>Appends every generated C# file standing in a legacy <c>Generated</c> folder under the configured roots and the declared sync targets to the deletion list, so sync removes the files and the command prunes the emptied folders.</summary>
    /// <param name="model">The built project model holding the configured roots and targets.</param>
    /// <param name="produced">The full paths of every file produced by the current sync plan.</param>
    /// <param name="deleted">The set of already scheduled deletion paths to avoid duplicates.</param>
    /// <param name="deletions">The deletion list to append the legacy files to.</param>
    private static void CollectLegacyGeneratedFolderDeletions(
        ProjectModel model,
        HashSet<string> produced,
        HashSet<string> deleted,
        List<DeletedFile> deletions)
    {
        var roots = new SortedSet<string>(StringComparer.Ordinal);

        void AddRoot(string? folder)
        {
            if (!string.IsNullOrWhiteSpace(folder))
            {
                roots.Add(Path.GetFullPath(folder));
            }
        }

        void AddRootAndParent(string? folder)
        {
            if (string.IsNullOrWhiteSpace(folder))
            {
                return;
            }

            var full = Path.GetFullPath(folder);
            roots.Add(full);
            var parent = Path.GetDirectoryName(full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

            if (!string.IsNullOrEmpty(parent))
            {
                roots.Add(parent);
            }
        }

        foreach (var folder in model.Config.ModulesRoots)
        {
            AddRootAndParent(folder);
        }

        foreach (var folder in model.Config.WebApiRoots)
        {
            AddRootAndParent(folder);
        }

        foreach (var folder in model.Config.WorkerRoots)
        {
            AddRootAndParent(folder);
        }

        foreach (var folder in model.Config.TestRoots)
        {
            AddRootAndParent(folder);
        }

        AddRoot(model.Config.KernelRoot);
        AddRoot(model.Config.PlatformRoot);
        AddRoot(Path.Combine(model.Config.Root, ".litespec", "proof", "withheld"));

        var targets = model.Config.Sync.Count > 0 ? model.Config.Sync : DeriveTargets(model);

        foreach (var target in targets.Where(candidate => candidate.Stack == "dotnet"))
        {
            var scanRelative = ScanRootOf(target.Path);

            if (scanRelative.Length > 0)
            {
                AddRoot(Combine(model.Config.Root, scanRelative));
            }
        }

        var kept = new List<string>();

        foreach (var root in roots)
        {
            var covered = kept.Any(keptRoot =>
                root.Length > keptRoot.Length
                && root.StartsWith(keptRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal));

            if (!covered)
            {
                kept.Add(root);
            }
        }

        var skipped = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "bin",
            "obj",
            "node_modules",
            ".git",
        };
        var legacy = new List<string>();

        foreach (var root in kept)
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            var pending = new Stack<string>();
            pending.Push(root);

            while (pending.Count > 0)
            {
                var folder = pending.Pop();
                var isGenerated = string.Equals(
                    Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
                    "Generated",
                    StringComparison.OrdinalIgnoreCase);

                try
                {
                    if (isGenerated)
                    {
                        foreach (var file in Directory.EnumerateFiles(folder, "*.generated.cs", SearchOption.AllDirectories))
                        {
                            legacy.Add(Path.GetFullPath(file));
                        }

                        continue;
                    }

                    foreach (var subfolder in Directory.GetDirectories(folder))
                    {
                        if (!skipped.Contains(Path.GetFileName(subfolder)))
                        {
                            pending.Push(Path.GetFullPath(subfolder));
                        }
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }
            }
        }

        foreach (var candidate in legacy.Distinct(StringComparer.Ordinal).OrderBy(path => path, StringComparer.Ordinal))
        {
            if (!produced.Contains(candidate) && PathMatchesModuleFilter(candidate) && deleted.Add(candidate))
            {
                deletions.Add(new DeletedFile(candidate, candidate));
            }
        }
    }

    /// <summary>Whether one legacy file path passes the active module filter, by any folder segment or dot-separated part of a segment naming the filtered module.</summary>
    /// <param name="path">The absolute candidate path.</param>
    /// <returns>True when no module filter is set or a path segment names the filtered module.</returns>
    private static bool PathMatchesModuleFilter(string path)
    {
        if (string.IsNullOrWhiteSpace(CurrentOptions.FilterModule))
        {
            return true;
        }

        foreach (var segment in path.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries))
        {
            if (MatchesModuleFilter(segment))
            {
                return true;
            }

            foreach (var part in segment.Split('.'))
            {
                if (part.Length > 0 && MatchesModuleFilter(part))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    ///     Appends every generated C# file standing in a legacy withheld tests folder to the
    ///     deletion list, so sync removes the duplicate layout and keeps only the resolved
    ///     withheld project folder: every withheld-named sibling folder beside the resolved
    ///     folder under the withheld proof root, the declared target folder when resolution
    ///     moved the target to an existing project folder, and withheld-named folders at the
    ///     consumer root and under the test roots. Only <c>*.generated.cs</c> files the current
    ///     plan does not produce are scheduled; hand-written files are never scheduled here.
    /// </summary>
    /// <param name="model">The built project model holding the consumer root and the withheld target.</param>
    /// <param name="produced">The full paths of every file produced by the current sync plan.</param>
    /// <param name="deleted">The set of already scheduled deletion paths to avoid duplicates.</param>
    /// <param name="deletions">The deletion list to append the legacy files to.</param>
    private static void CollectLegacyWithheldDeletions(
        ProjectModel model,
        HashSet<string> produced,
        HashSet<string> deleted,
        List<DeletedFile> deletions)
    {
        if (!string.IsNullOrWhiteSpace(CurrentOptions.FilterKind)
            && !string.Equals(CurrentOptions.FilterKind, "withheld-tests", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var targets = model.Config.Sync.Count > 0 ? model.Config.Sync : DeriveTargets(model);
        var target = targets.FirstOrDefault(
            candidate => string.Equals(candidate.Kind, "withheld-tests", StringComparison.OrdinalIgnoreCase));

        if (target is null)
        {
            return;
        }

        var root = model.Config.Root;
        var resolved = ResolveWithheldTarget(root, target);
        var resolvedFolder = Path.GetFullPath(Combine(root, resolved.Path));
        var legacyFolders = new SortedSet<string>(StringComparer.Ordinal);

        void AddFolder(string? folder)
        {
            if (string.IsNullOrWhiteSpace(folder))
            {
                return;
            }

            var full = Path.GetFullPath(folder);

            if (!string.Equals(full, resolvedFolder, StringComparison.Ordinal) && Directory.Exists(full))
            {
                legacyFolders.Add(full);
            }
        }

        void AddWithheldNamedChildren(string? parent)
        {
            if (string.IsNullOrWhiteSpace(parent) || !Directory.Exists(parent))
            {
                return;
            }

            string[] children;

            try
            {
                children = Directory.GetDirectories(parent);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return;
            }

            foreach (var child in children)
            {
                var leaf = Path.GetFileName(Path.GetFullPath(child).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

                if (leaf.Contains("Withheld", StringComparison.OrdinalIgnoreCase))
                {
                    AddFolder(child);
                }
            }
        }

        AddWithheldNamedChildren(Path.Combine(root, ".litespec", "proof", "withheld"));
        AddFolder(Combine(root, target.Path));
        AddWithheldNamedChildren(root);
        AddWithheldNamedChildren(Path.Combine(root, "apps", "api", "tests"));

        foreach (var testRoot in model.Config.TestRoots)
        {
            AddWithheldNamedChildren(Path.IsPathRooted(testRoot) ? testRoot : Combine(root, testRoot));
        }

        var skipped = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "bin",
            "obj",
            "node_modules",
            ".git",
        };

        foreach (var legacyFolder in legacyFolders)
        {
            var found = new List<string>();
            var pending = new Stack<string>();
            pending.Push(legacyFolder);

            while (pending.Count > 0)
            {
                var folder = pending.Pop();

                try
                {
                    foreach (var file in Directory.GetFiles(folder, "*.generated.cs"))
                    {
                        found.Add(Path.GetFullPath(file));
                    }

                    foreach (var subfolder in Directory.GetDirectories(folder))
                    {
                        if (!skipped.Contains(Path.GetFileName(subfolder)))
                        {
                            pending.Push(Path.GetFullPath(subfolder));
                        }
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }
            }

            foreach (var candidate in found.OrderBy(path => path, StringComparer.Ordinal))
            {
                if (!produced.Contains(candidate) && PathMatchesModuleFilter(candidate) && deleted.Add(candidate))
                {
                    deletions.Add(new DeletedFile(candidate, candidate));
                }
            }
        }
    }

    /// <summary>Appends the legacy projector file beside each read model the records declare, directly under its ReadModels folder, to the deletion list.</summary>
    /// <param name="model">The built project model holding the read-model records.</param>
    /// <param name="produced">The full paths of every file produced by the current sync plan.</param>
    /// <param name="deleted">The set of already scheduled deletion paths to avoid duplicates.</param>
    /// <param name="deletions">The deletion list to append the legacy files to.</param>
    private static void CollectLegacyProjectorDeletions(
        ProjectModel model,
        HashSet<string> produced,
        HashSet<string> deleted,
        List<DeletedFile> deletions)
    {
        var targets = model.Config.Sync.Count > 0 ? model.Config.Sync : DeriveTargets(model);
        var target = targets.FirstOrDefault(
            candidate => string.Equals(candidate.Kind, "read-model-projectors", StringComparison.OrdinalIgnoreCase));

        if (target is null)
        {
            return;
        }

        foreach (var record in model.Records
            .Where(candidate => candidate.Type == RecordTypes.ReadModel && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out var home, out var name) || name.Length == 0)
            {
                continue;
            }

            var module = record.Module
                ?? RecordPlacement.ModuleOf(record.File, model.Config)
                ?? home
                ?? name;

            if (!MatchesModuleFilter(module))
            {
                continue;
            }

            var folder = Path.Combine(
                DotnetFolder(model.Config.Root, target, module),
                "ReadModels",
                Naming.PluralPascal(name));
            var candidate = Path.GetFullPath(Path.Combine(folder, $"{SyncNaming.ModulePascal(name)}Projector.generated.cs"));

            if (!produced.Contains(candidate) && File.Exists(candidate) && deleted.Add(candidate))
            {
                deletions.Add(new DeletedFile(candidate, candidate));
            }
        }
    }

    /// <summary>Appends the legacy unprefixed refusal codes, permissions, and event decisions files beside each module to the deletion list, so sync replaces them with the module-prefixed files whose stems match the types they declare.</summary>
    /// <param name="model">The built project model holding the refusal sets and the permission and domain event records.</param>
    /// <param name="produced">The full paths of every file produced by the current sync plan.</param>
    /// <param name="deleted">The set of already scheduled deletion paths to avoid duplicates.</param>
    /// <param name="deletions">The deletion list to append the legacy files to.</param>
    private static void CollectLegacyUnprefixedStemDeletions(
        ProjectModel model,
        HashSet<string> produced,
        HashSet<string> deleted,
        List<DeletedFile> deletions)
    {
        var targets = model.Config.Sync.Count > 0 ? model.Config.Sync : DeriveTargets(model);

        AddLegacyUnprefixedStemDeletions(
            model,
            targets,
            "refusal-codes",
            model.RefusalSets.Select(entry => entry.Module),
            ["Application", "Refusals"],
            "RefusalCodes.generated.cs",
            produced,
            deleted,
            deletions);
        AddLegacyUnprefixedStemDeletions(
            model,
            targets,
            "permissions",
            model.Records
                .Where(record => record.Type == RecordTypes.Permission && !record.Derived && record.Module is { Length: > 0 })
                .Select(record => record.Module!),
            ["Application", "Security"],
            "Permissions.generated.cs",
            produced,
            deleted,
            deletions);
        AddLegacyUnprefixedStemDeletions(
            model,
            targets,
            "event-decisions",
            model.Records
                .Where(record => record.Type == RecordTypes.DomainEvent && !record.Derived && record.Module is { Length: > 0 })
                .Select(record => record.Module!),
            ["Infrastructure", "Messaging"],
            "EventDecisions.generated.cs",
            produced,
            deleted,
            deletions);
    }

    /// <summary>Appends one legacy unprefixed generated file per module for one sync kind to the deletion list, when the file exists and the current plan no longer produces it.</summary>
    /// <param name="model">The built project model used to resolve module folders.</param>
    /// <param name="targets">The declared sync targets, or the derived targets when none are declared.</param>
    /// <param name="kind">The sync kind whose legacy file this call collects.</param>
    /// <param name="modules">The modules that declare records of the kind.</param>
    /// <param name="segments">The folder segments from the module folder to the legacy file.</param>
    /// <param name="legacyFileName">The legacy unprefixed generated file name.</param>
    /// <param name="produced">The full paths of every file produced by the current sync plan.</param>
    /// <param name="deleted">The set of already scheduled deletion paths to avoid duplicates.</param>
    /// <param name="deletions">The deletion list to append the legacy files to.</param>
    private static void AddLegacyUnprefixedStemDeletions(
        ProjectModel model,
        IReadOnlyList<SyncTarget> targets,
        string kind,
        IEnumerable<string> modules,
        string[] segments,
        string legacyFileName,
        HashSet<string> produced,
        HashSet<string> deleted,
        List<DeletedFile> deletions)
    {
        if (!string.IsNullOrWhiteSpace(CurrentOptions.FilterKind)
            && !string.Equals(CurrentOptions.FilterKind, kind, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var target = targets.FirstOrDefault(
            candidate => string.Equals(candidate.Kind, kind, StringComparison.OrdinalIgnoreCase));

        if (target is null)
        {
            return;
        }

        foreach (var module in modules.Distinct(StringComparer.Ordinal).OrderBy(module => module, StringComparer.Ordinal))
        {
            if (!MatchesModuleFilter(module))
            {
                continue;
            }

            var folder = DotnetFolder(model.Config.Root, target, module);

            foreach (var segment in segments)
            {
                folder = Path.Combine(folder, segment);
            }

            var candidate = Path.GetFullPath(Path.Combine(folder, legacyFileName));

            if (!produced.Contains(candidate) && File.Exists(candidate) && deleted.Add(candidate))
            {
                deletions.Add(new DeletedFile(candidate, candidate));
            }
        }
    }

    /// <summary>Renders one C# file per module holding refusals.</summary>
    /// <param name="model">The built project model holding the refusal sets.</param>
    /// <param name="target">The validated target.</param>
    /// <returns>The rendered files in module order.</returns>
    private static List<SyncedFile> RenderRefusalCodesDotnet(ProjectModel model, SyncTarget target)
    {
        var files = new List<SyncedFile>();

        foreach (var (module, entries) in ByModule(model.RefusalSets.Select(entry => (entry.Module, Entry: entry))))
        {
            if (!MatchesModuleFilter(module))
            {
                continue;
            }

            var folder = Path.Combine(DotnetFolder(model.Config.Root, target, module), "Application", "Refusals");

            files.Add(new SyncedFile(
                Path.Combine(folder, $"{SyncNaming.ModulePascal(module)}RefusalCodes.generated.cs"),
                RefusalCodesRenderer.RenderDotnet(module, [.. entries], SyncNaming.ResolveModule(target.Namespace, module))));
        }

        return files;
    }

    /// <summary>Renders one C# file per module holding permissions.</summary>
    /// <param name="model">The built project model holding the permission records.</param>
    /// <param name="target">The validated target.</param>
    /// <returns>The rendered files in module order.</returns>
    private static List<SyncedFile> RenderPermissionsDotnet(ProjectModel model, SyncTarget target)
    {
        var files = new List<SyncedFile>();
        var permissions = model.Records
            .Where(record => record.Type == RecordTypes.Permission && !record.Derived && record.Module is not null)
            .Select(record => (record.Module!, record));

        foreach (var (module, entries) in ByModule(permissions))
        {
            if (!MatchesModuleFilter(module))
            {
                continue;
            }

            var folder = Path.Combine(DotnetFolder(model.Config.Root, target, module), "Application", "Security");

            files.Add(new SyncedFile(
                Path.Combine(folder, $"{SyncNaming.ModulePascal(module)}Permissions.generated.cs"),
                PermissionsRenderer.RenderDotnet(module, entries, SyncNaming.ResolveModule(target.Namespace, module))));
        }

        return files;
    }

    /// <summary>Renders one C# file per module holding domain events, with the decision the records state for each event.</summary>
    /// <param name="model">The built project model holding the domain event records.</param>
    /// <param name="target">The validated target.</param>
    /// <returns>The rendered files in module order.</returns>
    private static List<SyncedFile> RenderEventDecisions(ProjectModel model, SyncTarget target)
    {
        var files = new List<SyncedFile>();
        var consumers = RecordEntries.DomainEventConsumers(model);
        var events = model.Records
            .Where(record => record.Type == RecordTypes.DomainEvent && !record.Derived && record.Module is not null)
            .Select(record => (record.Module!, record));

        foreach (var (module, entries) in ByModule(events))
        {
            if (!MatchesModuleFilter(module))
            {
                continue;
            }

            var decisions = new List<EventDecisionsRenderer.EventDecision>();

            foreach (var record in entries)
            {
                if (!Identifiers.TrySplit(record.Id, out _, out var aggregate, out var eventName) || aggregate is null)
                {
                    continue;
                }

                var ignored = record.Flag(RecordFields.Ignored);
                var consumed = consumers.TryGetValue(record.Id, out var named) && named.Count > 0;

                decisions.Add(new EventDecisionsRenderer.EventDecision(
                    record.Id, aggregate, eventName, DomainEventOutcomes.FromRecord(ignored, consumed)));
            }

            if (decisions.Count == 0)
            {
                continue;
            }

            var folder = Path.Combine(DotnetFolder(model.Config.Root, target, module), "Infrastructure", "Messaging");

            files.Add(new SyncedFile(
                Path.Combine(folder, $"{SyncNaming.ModulePascal(module)}EventDecisions.generated.cs"),
                EventDecisionsRenderer.RenderDotnet(module, decisions, SyncNaming.ResolveModule(target.Namespace, module))));
        }

        return files;
    }

    /// <summary>Renders one C# wiring file per module holding its refusal map, its message contracts and its generated services.</summary>
    /// <param name="model">The built project model holding the refusal sets, the use case records and the scanned code.</param>
    /// <param name="target">The validated target.</param>
    /// <returns>The rendered files in module order.</returns>
    private static List<SyncedFile> RenderModuleWiring(ProjectModel model, SyncTarget target)
    {
        var refusals = ByModule(model.RefusalSets.Select(entry => (entry.Module, Entry: entry)))
            .ToDictionary(group => group.Module, group => group.Entries, StringComparer.Ordinal);
        var contracts = ByModule(model.Records
                .Where(record => record.Type == RecordTypes.UseCase && !record.Derived && record.Module is not null)
                .Select(record => (record.Module!, new ModuleWiringRenderer.WiredUseCase(record.Id, record.Field(RecordFields.Kind) ?? "command"))))
            .ToDictionary(group => group.Module, group => group.Entries, StringComparer.Ordinal);
        var modules = refusals.Keys
            .Union(contracts.Keys, StringComparer.Ordinal)
            .Where(MatchesModuleFilter)
            .OrderBy(candidate => candidate, StringComparer.Ordinal)
            .ToList();
        var servicesByModule = modules.Count == 0
            ? new Dictionary<string, ModuleWiringRenderer.GeneratedServices>(StringComparer.Ordinal)
            : GeneratedServicesByModule(model, target, modules, refusals);

        var files = new List<SyncedFile>();

        foreach (var module in modules)
        {
            var entries = refusals.TryGetValue(module, out var held) ? held : [];
            var uses = contracts.TryGetValue(module, out var named) ? named : [];

            if (entries.Count == 0 && uses.Count == 0)
            {
                continue;
            }

            var moduleFolder = DotnetFolder(model.Config.Root, target, module);
            var name = SyncNaming.ModulePascal(module);
            var resolvedNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var services = servicesByModule.TryGetValue(module, out var generated)
                ? generated
                : new ModuleWiringRenderer.GeneratedServices([], [], [], []);

            var startupFolder = Path.Combine(moduleFolder, "Application", "Startup");
            var contractTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "contract-events" && item.Stack == "dotnet") ?? target;
            var inboundEventTypes = OutboxWiringRenderer.InboundEventTypesOf(model, contractTarget, module);

            files.Add(new SyncedFile(
                Path.Combine(startupFolder, $"{name}ModuleWiring.generated.cs"),
                ModuleWiringRenderer.RenderDotnet(module, [.. entries], [.. uses], resolvedNamespace, services, liteBus: null, inboundEventTypes)));
            files.Add(new SyncedFile(
                Path.Combine(startupFolder, $"{name}RefusalWiring.generated.cs"),
                ModuleWiringRenderer.RenderRefusalWiringDotnet(module, [.. entries], resolvedNamespace, services)));
            files.Add(new SyncedFile(
                Path.Combine(startupFolder, $"{name}MessageContracts.generated.cs"),
                ModuleWiringRenderer.RenderMessageContractsDotnet(module, [.. uses], resolvedNamespace)));
            files.Add(new SyncedFile(
                Path.Combine(startupFolder, $"{name}MessageContract.generated.cs"),
                ModuleWiringRenderer.RenderMessageContractRecordDotnet(module, resolvedNamespace)));
            files.Add(new SyncedFile(
                Path.Combine(startupFolder, $"{name}RefusalProblemEntry.generated.cs"),
                ModuleWiringRenderer.RenderRefusalProblemEntryRecordDotnet(module, resolvedNamespace)));

            var moduleEntryPath = Path.Combine(moduleFolder, $"{name}Module.generated.cs");
            if (!HasCompleteHandWrittenModuleEntry(moduleFolder, name) || CurrentOptions.BypassSuppression)
            {
                var storeConfigs = MartenStoreConfigurationsForModule(model, target, module, resolvedNamespace);
                var contractsAnchor = ContractsAssemblyAnchorTypeOf(model, contractTarget, moduleFolder, module);
                var httpClientRegistrations = ExternalHttpClientRegistrationsForModule(moduleFolder, resolvedNamespace);
                files.Add(new SyncedFile(
                    moduleEntryPath,
                    ModuleWiringRenderer.RenderModuleEntryDotnet(module, resolvedNamespace, target.PersistenceDialect, storeConfigs, contractsAnchor, httpClientRegistrations)));
            }
            else
            {
                RecordAudit(new SyncAuditEntry(
                    "module-wiring",
                    module,
                    $"module/{module}",
                    PathText.Relative(model.Config.Root, moduleEntryPath),
                    "suppressed",
                    PathText.Relative(model.Config.Root, Path.Combine(moduleFolder, $"{name}Module.cs")),
                    "method-decl",
                    "A hand-written module entry suppresses generation."));
            }
        }

        return files;
    }

    /// <summary>Collects the generated external-system HttpClient registration calls declared under one module's Infrastructure folder so the generated module entry binds and registers every adapter's options and resilient HttpClient.</summary>
    /// <param name="moduleFolder">The resolved module project folder.</param>
    /// <param name="resolvedNamespace">The resolved module root namespace.</param>
    /// <returns>Sorted namespace and extension method name pairs.</returns>
    private static IReadOnlyList<(string Namespace, string MethodName)> ExternalHttpClientRegistrationsForModule(
        string moduleFolder,
        string resolvedNamespace)
    {
        var infraFolder = Path.Combine(moduleFolder, "Infrastructure");
        if (!Directory.Exists(infraFolder))
        {
            return [];
        }

        const string suffix = "HttpClientRegistration.generated.cs";
        var registrations = new SortedSet<(string Namespace, string MethodName)>();

        foreach (var file in Directory.EnumerateFiles(infraFolder, "*" + suffix, SearchOption.AllDirectories))
        {
            var fileName = Path.GetFileName(file);
            if (!fileName.EndsWith(suffix, StringComparison.Ordinal) || fileName.Length <= suffix.Length)
            {
                continue;
            }

            var pascal = fileName[..^suffix.Length];
            var folderName = Path.GetFileName(Path.GetDirectoryName(file) ?? "");
            if (string.IsNullOrWhiteSpace(folderName))
            {
                continue;
            }

            registrations.Add(($"{resolvedNamespace}.Infrastructure.{folderName}", $"Add{pascal}HttpClient"));
        }

        return [.. registrations];
    }

    /// <summary>Finds one deterministic public top-level type in the module's separate contracts project so the generated entry type registers its contracts assembly.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="contractTarget">The contract sync target.</param>
    /// <param name="moduleFolder">The resolved module project folder.</param>
    /// <param name="module">The module slug.</param>
    /// <returns>The fully qualified type name in the contracts assembly, or null when no separate contracts project exists.</returns>
    private static string? ContractsAssemblyAnchorTypeOf(
        ProjectModel model,
        SyncTarget contractTarget,
        string moduleFolder,
        string module)
    {
        var contractsFolder = DotnetFolder(model.Config.Root, contractTarget, module);
        var fullModuleFolder = Path.GetFullPath(moduleFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var fullContractsFolder = Path.GetFullPath(contractsFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        if (string.Equals(fullContractsFolder, fullModuleFolder, StringComparison.OrdinalIgnoreCase))
        {
            fullContractsFolder = fullModuleFolder + ".Contracts";
            contractsFolder = fullContractsFolder;
        }

        if (!Directory.Exists(contractsFolder)
            || !Directory.EnumerateFiles(contractsFolder, "*.csproj", SearchOption.TopDirectoryOnly).Any())
        {
            return null;
        }

        var prefix = fullContractsFolder + Path.DirectorySeparatorChar;
        var candidates = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var file in Directory.EnumerateFiles(contractsFolder, "*.cs", SearchOption.AllDirectories))
        {
            var full = Path.GetFullPath(file);
            if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var relative = full[prefix.Length..];
            if (relative.StartsWith("obj" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                || relative.StartsWith("bin" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                || relative.StartsWith("Generated" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Microsoft.CodeAnalysis.SyntaxTree tree;
            if (!model.SourceTrees.TryGetValue(file, out tree!)
                && !model.SourceTrees.TryGetValue(full, out tree!))
            {
                try
                {
                    tree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(File.ReadAllText(full));
                }
                catch (IOException)
                {
                    continue;
                }
            }

            var root = tree.GetRoot();
            foreach (var typeDecl in root.DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.TypeDeclarationSyntax>())
            {
                if (typeDecl.Parent is Microsoft.CodeAnalysis.CSharp.Syntax.TypeDeclarationSyntax
                    || typeDecl.TypeParameterList is { Parameters.Count: > 0 })
                {
                    continue;
                }

                var isPublic = typeDecl.Modifiers.Any(token => token.RawKind == (int)Microsoft.CodeAnalysis.CSharp.SyntaxKind.PublicKeyword);
                if (!isPublic)
                {
                    continue;
                }

                var ns = typeDecl.Ancestors()
                    .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.BaseNamespaceDeclarationSyntax>()
                    .FirstOrDefault()?.Name.ToString();
                if (!string.IsNullOrWhiteSpace(ns))
                {
                    candidates.Add($"{ns}.{typeDecl.Identifier.ValueText}");
                }
            }
        }

        return candidates.Count > 0 ? candidates.Min : null;
    }

    /// <summary>Collects the fully qualified Marten store configuration types declared for one module so the generated module entry registers every aggregate and summary projection.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The module-wiring sync target.</param>
    /// <param name="module">The module slug.</param>
    /// <param name="resolvedNamespace">The resolved module root namespace.</param>
    /// <returns>The sorted store configuration type names for Marten modules, or empty for non-Marten modules.</returns>
    private static IReadOnlyList<string> MartenStoreConfigurationsForModule(
        ProjectModel model,
        SyncTarget target,
        string module,
        string resolvedNamespace)
    {
        if (!string.Equals(target.PersistenceDialect, "marten", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(model.Config.DotnetPersistenceOrm, "marten", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        var configs = new SortedSet<string>(StringComparer.Ordinal);
        var moduleFolder = DotnetFolder(model.Config.Root, target, module);

        foreach (var record in model.Records)
        {
            if (record.Derived || !string.Equals(record.Module, module, StringComparison.Ordinal))
            {
                continue;
            }

            if (record.Type is not (RecordTypes.Aggregate or RecordTypes.ReadModel))
            {
                continue;
            }

            if (!Identifiers.TrySplit(record.Id, out _, out _, out var rawName) || rawName.Length == 0)
            {
                continue;
            }

            var entityName = SyncNaming.Pascal(rawName);
            var plural = SyncNaming.Pascal(Naming.PluralKebab(rawName));
            var configName = $"{entityName}StoreConfiguration";
            var persistenceDir = Path.Combine(moduleFolder, "Infrastructure", "Persistence", plural);

            if (record.Type == RecordTypes.ReadModel
                || File.Exists(Path.Combine(persistenceDir, $"{configName}.generated.cs"))
                || File.Exists(Path.Combine(persistenceDir, $"{configName}.cs")))
            {
                configs.Add($"{resolvedNamespace}.Infrastructure.Persistence.{plural}.{configName}");
            }
        }

        return [.. configs];
    }

    /// <summary>Whether the module root already carries a complete hand-written module entry: a top-level <c>{Module}Module</c> class that is not partial, or that already declares <c>AddServices</c>, so the generated partial entry would collide with it.</summary>
    /// <param name="moduleFolder">The absolute module folder.</param>
    /// <param name="modulePascal">The module name in PascalCase.</param>
    /// <returns>True when a complete hand-written module entry stands at the module root.</returns>
    private static bool HasCompleteHandWrittenModuleEntry(string moduleFolder, string modulePascal)
    {
        var candidate = Path.Combine(moduleFolder, $"{modulePascal}Module.cs");

        if (!File.Exists(candidate))
        {
            return false;
        }

        string text;

        try
        {
            text = File.ReadAllText(candidate);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        var root = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(text).GetRoot();

        foreach (var declaration in root.DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax>())
        {
            if (declaration.Parent is Microsoft.CodeAnalysis.CSharp.Syntax.TypeDeclarationSyntax
                || declaration.Identifier.ValueText != $"{modulePascal}Module")
            {
                continue;
            }

            var isPartial = declaration.Modifiers.Any(token => token.RawKind == (int)Microsoft.CodeAnalysis.CSharp.SyntaxKind.PartialKeyword);
            var declaresAddServices = declaration.Members
                .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.MethodDeclarationSyntax>()
                .Any(method => method.Identifier.ValueText == "AddServices");

            if (!isPartial || declaresAddServices)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Builds the generated services of each module that renders wiring: its repository, port adapter, read-model reader and domain service registrations, its marked options, its outbox harvest entries and its refusal problem catalog entries. Every keyed read model registers its generated cross-module reader pair directly from the record, without scanning for a class name.</summary>
    /// <param name="model">The built project model holding the scanned code, the marked options and the refusal sets.</param>
    /// <param name="target">The validated module-wiring target resolving read-model reader namespaces and persistence.</param>
    /// <param name="modules">The modules that render a wiring file.</param>
    /// <param name="refusals">The declared refusals by module.</param>
    /// <returns>The generated services by module.</returns>
    private static Dictionary<string, ModuleWiringRenderer.GeneratedServices> GeneratedServicesByModule(
        ProjectModel model,
        SyncTarget target,
        IReadOnlyList<string> modules,
        Dictionary<string, IReadOnlyList<RefusalEntry>> refusals)
    {
        var services = modules.ToDictionary(module => module, _ => new List<ModuleWiringRenderer.ServiceRegistration>(), StringComparer.Ordinal);
        var seen = modules.ToDictionary(module => module, _ => new HashSet<(string Interface, string Implementation)>(), StringComparer.Ordinal);
        var options = modules.ToDictionary(module => module, _ => new List<ModuleWiringRenderer.OptionsRegistration>(), StringComparer.Ordinal);
        var harvest = modules.ToDictionary(module => module, _ => new HashSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);
        var usings = modules.ToDictionary(module => module, _ => new HashSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);
        var categories = RefusalCategories(model);
        var ports = model.Code.Elements
            .Where(element => !element.InTests && element.Kind == CodeKind.Port)
            .OrderBy(element => element.Class, StringComparer.Ordinal)
            .ToList();
        var repoFiles = model.Code.DomainTypes
            .Where(domainType => domainType.Name.EndsWith("Repository", StringComparison.Ordinal))
            .GroupBy(domainType => domainType.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Select(domainType => domainType.File).ToList(), StringComparer.Ordinal);

        void AddUsingFromFile(string? module, string? file)
        {
            if (module is null || string.IsNullOrEmpty(file))
            {
                return;
            }

            if (NamespaceOfFile(model, file) is { Length: > 0 } ns)
            {
                usings[module].Add(ns);
            }
        }

        void AddService(string? module, string face, string implementation, string? faceFile = null, string? implFile = null)
        {
            if (module is null || !seen[module].Add((face, implementation)))
            {
                return;
            }

            services[module].Add(new ModuleWiringRenderer.ServiceRegistration(face, implementation, "Scoped"));
            AddUsingFromFile(module, faceFile);
            AddUsingFromFile(module, implFile);
        }

        foreach (var implementation in model.Code.RepositoryImplementations)
        {
            var implementationModule = ModuleOfFile(implementation.File, modules);
            string? faceFile = null;

            if (repoFiles.TryGetValue(implementation.Interface, out var faceFiles))
            {
                faceFile = faceFiles.FirstOrDefault(file => string.Equals(ModuleOfFile(file, modules), implementationModule, StringComparison.Ordinal))
                    ?? faceFiles.FirstOrDefault();
            }

            AddService(implementationModule, implementation.Interface, implementation.Class, faceFile, implementation.File);
        }

        if ((model.Config.Sync.Count > 0 ? model.Config.Sync : DeriveTargets(model))
            .FirstOrDefault(candidate => string.Equals(candidate.Kind, "sweep-persistence", StringComparison.OrdinalIgnoreCase)) is { } sweepTarget)
        {
            foreach (var entry in SweepPersistenceRenderer.ServiceEntries(model, sweepTarget, modules))
            {
                if (seen[entry.Module].Add((entry.InterfaceName, entry.ImplementationName)))
                {
                    services[entry.Module].Add(new ModuleWiringRenderer.ServiceRegistration(entry.InterfaceName, entry.ImplementationName, "Scoped"));
                    usings[entry.Module].Add(entry.InterfaceNamespace);
                    usings[entry.Module].Add(entry.ImplementationNamespace);
                }
            }
        }

        var readersUseEfCore = ReadModelsRenderer.UsesEfCore(model, target);

        try
        {
            readersUseEfCore = PersistenceResolution.Resolve(model, target).IsEfCore;
        }
        catch (InvalidOperationException)
        {
            // The closed binding stays authoritative in the readers target; wiring falls back to the target dialect.
        }

        foreach (var record in model.Records
            .Where(candidate => candidate.Type == RecordTypes.ReadModel && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out var home, out var name) || name.Length == 0)
            {
                continue;
            }

            var readerModule = record.Module ?? home ?? name;

            if (!services.ContainsKey(readerModule))
            {
                continue;
            }

            var readerModuleNamespace = SyncNaming.ResolveModule(target.Namespace, readerModule);
            var readerPascal = SyncNaming.ModulePascal(name);
            var readerPlural = Naming.PluralPascal(name);

            try
            {
                var readerFields = DomainEventsRenderer.FieldsOf(record.Objects(RecordFields.Fields), readerPascal);
                var (keyType, _, keyFields) = ReadModelsRenderer.KeyOf(record, readerModule, readerModuleNamespace, readerFields, model, target);

                if (keyFields.Count == 0 && keyType is null)
                {
                    continue;
                }
            }
            catch (InvalidOperationException)
            {
                continue;
            }

            var (_, _, readerContractsNamespace, _) = ReadModelHomeOf(model, target, readerModule, name);
            AddService(
                readerModule,
                $"I{readerPascal}Reader",
                $"{(readersUseEfCore ? "EfCore" : "Marten")}{readerPascal}Reader");
            usings[readerModule].Add(readerContractsNamespace);
            usings[readerModule].Add(readerModuleNamespace + ".Infrastructure.Readers." + readerPlural);
        }

        var notificationTarget = (model.Config.Sync.Count > 0 ? model.Config.Sync : DeriveTargets(model))
            .FirstOrDefault(candidate => string.Equals(candidate.Kind, "notifications", StringComparison.OrdinalIgnoreCase)
                && string.Equals(candidate.Stack, "dotnet", StringComparison.OrdinalIgnoreCase));

        if (notificationTarget is not null && NotificationsRenderer.MessengerPresent(model, "IMessenger"))
        {
            foreach (var record in model.Records
                .Where(candidate => candidate.Type == RecordTypes.Notification && !candidate.Derived)
                .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
            {
                if (!Identifiers.TrySplit(record.Id, out _, out var home, out var name) || name.Length == 0)
                {
                    continue;
                }

                var notificationModule = record.Module ?? home ?? name;

                if (!services.ContainsKey(notificationModule))
                {
                    continue;
                }

                var notificationModuleNamespace = SyncNaming.ResolveModule(notificationTarget.Namespace, notificationModule);
                var notificationPascal = SyncNaming.ModulePascal(name);
                var notificationTypeName = NotificationsRenderer.TypeNameOf(name);
                var dispatcherName = notificationTypeName + "Dispatcher";
                var notificationNamespace = notificationModuleNamespace + ".Application.Notifications." + notificationPascal;
                var folder = Path.Combine(
                    ResolveDotnetFolder(model.Config.Root, notificationTarget, notificationModule),
                    "Application",
                    "Notifications",
                    notificationPascal);

                if (NotificationsRenderer.SuppressorOf(folder, notificationTypeName, []) is not null
                    && !CurrentOptions.BypassSuppression)
                {
                    continue;
                }

                if (NotificationsRenderer.SuppressorOf(folder, dispatcherName, ["SendAsync"]) is not null
                    && !CurrentOptions.BypassSuppression)
                {
                    continue;
                }

                var dummyErrors = new List<string>();
                if (!NotificationsRenderer.TryBuildSpec(record, model, dummyErrors, out var spec, notificationTarget) || spec is null)
                {
                    continue;
                }

                AddService(notificationModule, dispatcherName, dispatcherName);
                usings[notificationModule].Add(notificationNamespace);
            }
        }

        foreach (var element in model.Code.Elements.Where(entry => !entry.InTests))
        {
            var isAdapter = element.Kind == CodeKind.Adapter
                || (element.Class.EndsWith("Adapter", StringComparison.Ordinal) && element.Class.Length > "Adapter".Length);
            var isReader = (element.Class.EndsWith("ReadModelReader", StringComparison.Ordinal)
                && element.Class.Length > "ReadModelReader".Length)
                || IsGeneratedReaderClass(element.Class);
            var isService = element.Kind == CodeKind.DomainService
                || (element.Class.EndsWith("DomainService", StringComparison.Ordinal) && element.Class.Length > "DomainService".Length);

            if (!isAdapter && !isReader && !isService)
            {
                continue;
            }

            if (ModuleOfFile(element.File, modules) is not { } elementModule)
            {
                continue;
            }

            var (isConcrete, baseTypes) = InspectConcreteService(model, element.File, element.Class);
            if (!isConcrete)
            {
                continue;
            }

            if (isAdapter)
            {
                var portElement = MatchAdapterPort(element, ports, baseTypes);
                if (portElement is not null)
                {
                    AddService(elementModule, portElement.Class, element.Class, portElement.File, element.File);
                }
                else
                {
                    AddService(elementModule, element.Class, element.Class, element.File, element.File);
                }
            }
            else if (isReader)
            {
                var readerInterface = baseTypes.FirstOrDefault(name => name == $"I{element.Class}");

                if (readerInterface is null && GeneratedReaderInterfaceOf(element.Class) is { } generatedInterface)
                {
                    readerInterface = baseTypes.FirstOrDefault(name => name == generatedInterface);
                }
                if (readerInterface is not null)
                {
                    var faceCandidates = model.Code.Elements
                        .Where(candidate => !candidate.InTests && candidate.Class == readerInterface)
                        .ToList();
                    var faceFile = faceCandidates.FirstOrDefault(candidate => string.Equals(ModuleOfFile(candidate.File, modules), elementModule, StringComparison.Ordinal))?.File
                        ?? faceCandidates.FirstOrDefault()?.File;
                    AddService(elementModule, readerInterface, element.Class, faceFile, element.File);
                }
                else
                {
                    AddService(elementModule, element.Class, element.Class, element.File, element.File);
                }
            }
            else if (isService)
            {
                AddService(elementModule, element.Class, element.Class, element.File, element.File);
            }
        }

        var allOptions = OptionsClassReader.Read(model);
        var handCoveredSettings = allOptions
            .Where(entry => !entry.File.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            .SelectMany(entry => entry.Settings)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var bound in allOptions)
        {
            if (bound.File.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                && bound.Class.EndsWith("SettingAccessor", StringComparison.Ordinal)
                && bound.Settings.Count > 0
                && bound.Settings.All(handCoveredSettings.Contains))
            {
                continue;
            }

            if (ModuleOfFile(bound.File, modules) is { } module
                && IsOptionsActivatable(model, bound.File, bound.Class)
                && options[module].All(entry => entry.OptionsName != bound.Class))
            {
                options[module].Add(new ModuleWiringRenderer.OptionsRegistration(bound.Class, bound.SectionName));
                AddUsingFromFile(module, bound.File);
            }
        }

        foreach (var method in model.Code.AggregateMethods.Where(entry => entry.Events.Count > 0))
        {
            if (ModuleOfFile(method.File, modules) is { } module)
            {
                harvest[module].Add(method.Aggregate);
            }
        }

        var byModule = new Dictionary<string, ModuleWiringRenderer.GeneratedServices>(StringComparer.Ordinal);

        foreach (var module in modules)
        {
            var problems = new List<ModuleWiringRenderer.RefusalProblemEntry>();

            if (refusals.TryGetValue(module, out var entries))
            {
                foreach (var entry in entries)
                {
                    if (ExpectedRefusalStatus(entry, categories) is { } status)
                    {
                        problems.Add(new ModuleWiringRenderer.RefusalProblemEntry(entry.Code, status, entry.Meaning, entry.Module));
                    }
                }
            }

            var ambiguousInterfaces = services[module]
                .GroupBy(entry => entry.InterfaceName, StringComparer.Ordinal)
                .Where(group => group.Select(entry => entry.ImplementationName).Distinct(StringComparer.Ordinal).Count() > 1)
                .Select(group => group.Key)
                .ToHashSet(StringComparer.Ordinal);
            var resolvedServices = ambiguousInterfaces.Count == 0
                ? services[module]
                : services[module].Where(entry => !ambiguousInterfaces.Contains(entry.InterfaceName)).ToList();

            byModule[module] = new ModuleWiringRenderer.GeneratedServices(
                resolvedServices,
                options[module],
                [.. harvest[module].OrderBy(name => name, StringComparer.Ordinal).Select(name => new ModuleWiringRenderer.OutboxHarvestEntry(name))],
                problems,
                [.. usings[module].OrderBy(ns => ns, StringComparer.Ordinal)]);
        }

        return byModule;
    }

    /// <summary>Whether a class name is a generated cross-module reader implementation (<c>EfCore{Pascal}Reader</c> or <c>Marten{Pascal}Reader</c>), as opposed to a hand-written <c>{Pascal}ReadModelReader</c>.</summary>
    /// <param name="className">The simple class name.</param>
    /// <returns>True when the class names a generated reader implementation.</returns>
    private static bool IsGeneratedReaderClass(string className)
    {
        foreach (var prefix in new[] { "EfCore", "Marten" })
        {
            if (className.StartsWith(prefix, StringComparison.Ordinal)
                && className.EndsWith("Reader", StringComparison.Ordinal)
                && className.Length > prefix.Length + "Reader".Length)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The reader interface a generated reader implementation implements: <c>EfCore{Pascal}Reader</c> and <c>Marten{Pascal}Reader</c> both implement <c>I{Pascal}Reader</c>.</summary>
    /// <param name="className">The simple generated reader class name.</param>
    /// <returns>The interface simple name, or null when the class is not a generated reader.</returns>
    private static string? GeneratedReaderInterfaceOf(string className)
    {
        foreach (var prefix in new[] { "EfCore", "Marten" })
        {
            if (className.StartsWith(prefix, StringComparison.Ordinal)
                && className.EndsWith("Reader", StringComparison.Ordinal)
                && className.Length > prefix.Length + "Reader".Length)
            {
                return "I" + className[prefix.Length..];
            }
        }

        return null;
    }

    /// <summary>Returns true when the named type in <paramref name="file"/> can be constructed by <c>Microsoft.Extensions.Options.OptionsFactory&lt;T&gt;</c> (non-static, non-abstract, with a public parameterless constructor).</summary>
    /// <param name="model">The built project model holding cached syntax trees.</param>
    /// <param name="file">The source file declaring the type.</param>
    /// <param name="className">The simple type name.</param>
    /// <returns>True when the type has a parameterless constructor suitable for <c>AddOptions&lt;T&gt;</c>; otherwise false.</returns>
    internal static bool IsOptionsActivatable(ProjectModel model, string file, string className)
    {
        if (!model.SourceTrees.TryGetValue(file, out var tree))
        {
            try
            {
                if (!File.Exists(file))
                {
                    return true;
                }

                tree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(File.ReadAllText(file));
            }
            catch (IOException)
            {
                return true;
            }
        }

        foreach (var typeDecl in tree.GetRoot().DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.TypeDeclarationSyntax>())
        {
            if (!string.Equals(typeDecl.Identifier.ValueText, className, StringComparison.Ordinal))
            {
                continue;
            }

            if (typeDecl.Modifiers.Any(token =>
                    token.RawKind == (int)Microsoft.CodeAnalysis.CSharp.SyntaxKind.StaticKeyword
                    || token.RawKind == (int)Microsoft.CodeAnalysis.CSharp.SyntaxKind.AbstractKeyword))
            {
                return false;
            }

            if (typeDecl.ParameterList is { Parameters.Count: > 0 })
            {
                return false;
            }

            var instanceCtors = typeDecl.Members
                .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ConstructorDeclarationSyntax>()
                .Where(ctor => !ctor.Modifiers.Any(token => token.RawKind == (int)Microsoft.CodeAnalysis.CSharp.SyntaxKind.StaticKeyword))
                .ToList();

            if (instanceCtors.Count == 0)
            {
                return true;
            }

            return instanceCtors.Any(ctor =>
                ctor.ParameterList.Parameters.Count == 0
                && ctor.Modifiers.Any(token => token.RawKind == (int)Microsoft.CodeAnalysis.CSharp.SyntaxKind.PublicKeyword));
        }

        return true;
    }

    /// <summary>Reads the first declared namespace from one C# source file, or null when unreadable or in the global namespace.</summary>
    /// <param name="model">The built project model holding cached syntax trees.</param>
    /// <param name="file">The full path of the C# source file.</param>
    /// <returns>The declared namespace name, or null.</returns>
    private static string? NamespaceOfFile(ProjectModel model, string file)
    {
        if (!model.SourceTrees.TryGetValue(file, out var tree))
        {
            if (!File.Exists(file))
            {
                return null;
            }

            try
            {
                tree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(File.ReadAllText(file));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        return tree.GetRoot()
            .DescendantNodes()
            .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.BaseNamespaceDeclarationSyntax>()
            .Select(space => space.Name.ToString())
            .FirstOrDefault();
    }

    /// <summary>Inspects the C# declaration for a marked element to check whether it is a concrete instantiable type and collect its simple base-list type names.</summary>
    /// <param name="model">The built project model holding cached syntax trees.</param>
    /// <param name="file">The path of the C# source file.</param>
    /// <param name="typeName">The simple name of the declared type.</param>
    /// <returns>Whether the type is concrete (not an interface, abstract, or static type) and the set of simple type names in its base list.</returns>
    internal static (bool IsConcrete, HashSet<string> BaseTypes) InspectConcreteService(ProjectModel model, string file, string typeName)
    {
        var baseTypes = new HashSet<string>(StringComparer.Ordinal);
        if (!model.SourceTrees.TryGetValue(file, out var tree))
        {
            if (!File.Exists(file))
            {
                var looksLikeInterface = typeName.Length > 1 && typeName[0] == 'I' && char.IsUpper(typeName[1]);
                return (!looksLikeInterface, baseTypes);
            }

            try
            {
                tree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(File.ReadAllText(file));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                var looksLikeInterface = typeName.Length > 1 && typeName[0] == 'I' && char.IsUpper(typeName[1]);
                return (!looksLikeInterface, baseTypes);
            }
        }

        var declarations = tree.GetRoot()
            .DescendantNodes()
            .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.TypeDeclarationSyntax>()
            .Where(decl => decl.Identifier.ValueText == typeName)
            .ToList();

        if (declarations.Count == 0)
        {
            var looksLikeInterface = typeName.Length > 1 && typeName[0] == 'I' && char.IsUpper(typeName[1]);
            return (!looksLikeInterface, baseTypes);
        }

        var isConcrete = true;
        foreach (var decl in declarations)
        {
            if (decl is Microsoft.CodeAnalysis.CSharp.Syntax.InterfaceDeclarationSyntax
                || decl.Modifiers.Any(token => token.Text is "abstract" or "static"))
            {
                isConcrete = false;
            }

            if (decl.BaseList is null)
            {
                continue;
            }

            foreach (var entry in decl.BaseList.Types)
            {
                var simple = entry.Type switch
                {
                    Microsoft.CodeAnalysis.CSharp.Syntax.QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
                    Microsoft.CodeAnalysis.CSharp.Syntax.AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
                    Microsoft.CodeAnalysis.CSharp.Syntax.SimpleNameSyntax name => name.Identifier.ValueText,
                    _ => entry.Type.ToString(),
                };
                if (!string.IsNullOrEmpty(simple))
                {
                    baseTypes.Add(simple);
                }
            }
        }

        return (isConcrete, baseTypes);
    }

    /// <summary>Matches an adapter element to the port interface it actually implements, preferring ports sharing one of its marks and, among same-named ports, the port declared inside the adapter module own folder.</summary>
    /// <param name="adapter">The concrete adapter element.</param>
    /// <param name="ports">Every port element outside tests, in class name order.</param>
    /// <param name="baseTypes">The simple type names in the adapter's declared base list.</param>
    /// <returns>The matched port element, or null when the adapter implements no known port interface.</returns>
    internal static MarkedElement? MatchAdapterPort(
        MarkedElement adapter,
        IReadOnlyList<MarkedElement> ports,
        IReadOnlySet<string> baseTypes)
    {
        var marks = adapter.Marks.Select(mark => mark.RecordId).ToHashSet(StringComparer.Ordinal);
        var adapterFolder = ModuleFolderSegmentOf(adapter.File);

        static bool IsAccessibleFrom(string? candidateFolder, string? consumerFolder) =>
            candidateFolder is null
            || candidateFolder.EndsWith(".Contracts", StringComparison.OrdinalIgnoreCase)
            || (consumerFolder is not null && string.Equals(candidateFolder, consumerFolder, StringComparison.OrdinalIgnoreCase));

        MarkedElement? Pick(Func<MarkedElement, bool> predicate) =>
            (adapterFolder is not null
                ? ports.FirstOrDefault(candidate => predicate(candidate)
                    && string.Equals(ModuleFolderSegmentOf(candidate.File), adapterFolder, StringComparison.OrdinalIgnoreCase))
                : null)
            ?? ports.FirstOrDefault(candidate => predicate(candidate)
                && IsAccessibleFrom(ModuleFolderSegmentOf(candidate.File), adapterFolder));

        if (baseTypes.Count > 0)
        {
            return Pick(candidate =>
                    baseTypes.Contains(candidate.Class)
                    && candidate.Marks.Any(mark => marks.Contains(mark.RecordId)))
                ?? Pick(candidate => baseTypes.Contains(candidate.Class));
        }

        return Pick(candidate => candidate.Marks.Any(mark => marks.Contains(mark.RecordId)));
    }

    /// <summary>The module folder segment naming the module a code file belongs to: the folder after the Modules folder, or null when the path names none.</summary>
    /// <param name="file">The code file path.</param>
    /// <returns>The module folder segment, or null.</returns>
    private static string? ModuleFolderSegmentOf(string file)
    {
        var parts = file.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        for (var index = 0; index + 1 < parts.Length; index++)
        {
            if (parts[index].Equals("Modules", StringComparison.OrdinalIgnoreCase))
            {
                return parts[index + 1];
            }
        }

        return null;
    }

    /// <summary>The module a code file belongs to: the record module whose PascalCase name ends the folder after the Modules folder, or null when the file names none of the modules.</summary>
    /// <param name="file">The code file path.</param>
    /// <param name="modules">The modules that render a wiring file.</param>
    /// <returns>The record module the file belongs to, or null.</returns>
    private static string? ModuleOfFile(string file, IReadOnlyList<string> modules)
    {
        var parts = file.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        for (var index = 0; index + 1 < parts.Length; index++)
        {
            if (!parts[index].Equals("Modules", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var folder = parts[index + 1];
            var stem = folder[(folder.LastIndexOf('.') + 1)..];

            foreach (var module in modules)
            {
                if (string.Equals(SyncNaming.ModulePascal(module), stem, StringComparison.OrdinalIgnoreCase))
                {
                    return module;
                }
            }

            return null;
        }

        return null;
    }

    /// <summary>The HTTP status a declared refusal requires for the problem catalog: its stated status, else the status its category decides.</summary>
    /// <param name="entry">The declared refusal.</param>
    /// <param name="categories">The refusal category by refusal code.</param>
    /// <returns>The required status, or null when the refusal states neither.</returns>
    private static int? ExpectedRefusalStatus(RefusalEntry entry, Dictionary<string, string> categories) =>
        entry.Status ?? (categories.TryGetValue(entry.Code, out var category) ? CategoryStatusOf(category) : null);

    /// <summary>The HTTP status a refusal category decides.</summary>
    /// <param name="category">The refusal category as written.</param>
    /// <returns>The status, or null for an unknown category.</returns>
    private static int? CategoryStatusOf(string category) => category switch
    {
        "not-found" => 404,
        "conflict" => 409,
        "forbidden" => 403,
        "invalid-input" => 400,
        "precondition" => 422,
        "gone" => 410,
        "rate-limited" => 429,
        "unavailable" => 503,
        _ => null,
    };

    /// <summary>The refusal category each declared refusal states, by refusal code, read from the refusal set files.</summary>
    /// <param name="model">The loaded project model that holds the behavior folder.</param>
    /// <returns>The category by refusal code.</returns>
    private static Dictionary<string, string> RefusalCategories(ProjectModel model)
    {
        var categories = new Dictionary<string, string>(StringComparer.Ordinal);
        var modules = Path.Combine(model.Config.BehaviorDocs, "modules");

        if (!Directory.Exists(modules))
        {
            return categories;
        }

        List<string> files;

        try
        {
            files = Directory.EnumerateFiles(modules, "refusals.yaml", SearchOption.AllDirectories)
                .OrderBy(file => file, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return categories;
        }

        foreach (var file in files)
        {
            JsonText root;

            try
            {
                root = YamlText.Parse(File.ReadAllText(file));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonTextException)
            {
                continue;
            }

            if (root.Kind != JsonKind.Object
                || !root.TryGetProperty(RecordFields.Refusals, out var list)
                || list.Kind != JsonKind.Array)
            {
                continue;
            }

            foreach (var item in list.Items)
            {
                var id = TextOf(item, RecordFields.Id);
                var category = TextOf(item, RecordFields.Category);

                if (id is { Length: > 0 } refusal && category is { Length: > 0 }
                    && Identifiers.TrySplit(refusal, out _, out var home, out var name)
                    && home is { Length: > 0 } && name.Length > 0)
                {
                    categories.TryAdd(home + "." + name, category);
                }
            }
        }

        return categories;
    }

    /// <summary>The string value of one property on a refusal set entry, or null when it holds none.</summary>
    /// <param name="item">The refusal set entry being read.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The property string, or null.</returns>
    private static string? TextOf(JsonText item, string name) =>
        item.TryGetProperty(name, out var value) ? value.GetString() : null;

    /// <summary>Renders one C# file per closed value set in its home Domain Values folder, or its Domain Rulebooks folder when the home is a rulebook.</summary>
    /// <param name="model">The built project model holding the rule-table and setting records.</param>
    /// <param name="target">The validated target.</param>
    /// <returns>The rendered files in home then set order.</returns>
    private static List<SyncedFile> RenderClosedSets(ProjectModel model, SyncTarget target)
    {
        var files = new List<SyncedFile>();
        var candidates = model.Records
            .Where(record => !record.Derived && record.Type is RecordTypes.RuleTable or RecordTypes.Setting)
            .Select(record => (Home: HomeOf(record), Record: record))
            .Where(entry => entry.Home is not null)
            .Select(entry => (entry.Home!, entry.Record));

        foreach (var (home, entries) in ByModule(candidates))
        {
            if (!MatchesModuleFilter(home))
            {
                continue;
            }

            var sets = new List<ClosedSetsRenderer.ClosedSet>();

            foreach (var record in entries)
            {
                if (!Identifiers.TrySplit(record.Id, out _, out _, out var setName))
                {
                    continue;
                }

                var values = ChoiceTexts(record);

                if (values is null)
                {
                    continue;
                }

                sets.Add(new ClosedSetsRenderer.ClosedSet(record.Id, setName, values));
            }

            if (sets.Count == 0)
            {
                continue;
            }

            var rulebookOwned = IsRulebookHome(model, home);
            var homeFolder = DotnetFolder(model.Config.Root, target, home);
            var folder = rulebookOwned
                ? Path.Combine(homeFolder, "Domain", "Rulebooks")
                : Path.Combine(homeFolder, "Domain", "Values");
            var folderNamespace = SyncNaming.ResolveModule(target.Namespace, home)
                + (rulebookOwned ? ".Domain.Rulebooks" : ".Domain.Values");

            foreach (var set in sets.OrderBy(candidate => candidate.RecordId, StringComparer.Ordinal))
            {
                files.Add(new SyncedFile(
                    Path.Combine(folder, $"{SyncNaming.ConstName(set.Name)}ClosedSet.generated.cs"),
                    ClosedSetsRenderer.RenderSetDotnet(set, folderNamespace)));
            }
        }

        return files;
    }

    /// <summary>Whether one closed-set home names a rulebook model project under the rulebooks root, rather than a module.</summary>
    /// <param name="model">The built project model holding the consumer configuration.</param>
    /// <param name="home">The record home name: a module or a rulebook.</param>
    /// <returns>True when a rulebook model or set folder under the rulebooks root names the home.</returns>
    private static bool IsRulebookHome(ProjectModel model, string home)
    {
        var rulebooks = SourceRoots.RulebookRoot(model.Config);

        if (rulebooks.Length == 0 || !Directory.Exists(rulebooks))
        {
            return false;
        }

        var pascal = SyncNaming.ModulePascal(home);
        string[] folders;

        try
        {
            folders = Directory.GetDirectories(rulebooks);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        foreach (var folder in folders)
        {
            var segments = Path.GetFileName(folder).Split('.');

            if (segments.Length >= 2 && string.Equals(segments[1], pascal, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Renders the cast record as C# or TypeScript into the target folder when the project declares a cast.</summary>
    /// <param name="model">The built project model holding the cast record and its entries.</param>
    /// <param name="target">The validated cast target.</param>
    /// <returns>The rendered files, or empty when the project declares no cast.</returns>
    private static List<SyncedFile> RenderCast(ProjectModel model, SyncTarget target)
    {
        var cast = model.Records.FirstOrDefault(record => record.Type == RecordTypes.Cast && !record.Derived);

        if (cast is null)
        {
            return [];
        }

        var folder = Combine(model.Config.Root, target.Path);

        if (target.Stack == "svelte")
        {
            return [new SyncedFile(Path.Combine(folder, "cast.generated.ts"), CastRenderer.RenderTypeScript(cast, model))];
        }

        return CastRenderer.CollectDotnet(cast, model, target.Namespace, folder);
    }

    /// <summary>Groups entries by module in module order, skipping empty groups.</summary>
    /// <param name="entries">The entries with their module.</param>
    /// <typeparam name="T">The entry type.</typeparam>
    /// <returns>The non-empty groups in module order.</returns>
    private static IReadOnlyList<(string Module, IReadOnlyList<T> Entries)> ByModule<T>(IEnumerable<(string Module, T Entry)> entries)
    {
        var groups = new Dictionary<string, List<T>>(StringComparer.Ordinal);

        foreach (var (module, entry) in entries)
        {
            if (!groups.TryGetValue(module, out var held))
            {
                held = [];
                groups[module] = held;
            }

            held.Add(entry);
        }

        return [.. groups
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => (group.Key, (IReadOnlyList<T>)group.Value))];
    }

    /// <summary>The home declaring a closed value set: the record's module, or the home its identifier names.</summary>
    /// <param name="record">The rule-table or setting record.</param>
    /// <returns>The home name, or null when neither the folder nor the identifier names one.</returns>
    private static string? HomeOf(Record record)
    {
        if (record.Module is not null)
        {
            return record.Module;
        }

        return Identifiers.TrySplit(record.Id, out _, out var home, out _) ? home : null;
    }

    /// <summary>The allowed value texts of a closed value set, or null when the record states no choices list.</summary>
    /// <param name="record">The rule-table or setting record.</param>
    /// <returns>The value texts, or null when the record holds no choices array.</returns>
    private static List<string>? ChoiceTexts(Record record)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Choices, out var choices)
            || choices.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var values = new List<string>();

        foreach (var choice in choices.EnumerateArray())
        {
            if (choice.ValueKind == JsonValueKind.String && choice.GetString() is { } text)
            {
                values.Add(text);
            }
            else if (choice.ValueKind is JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False)
            {
                values.Add(choice.GetRawText());
            }
        }

        return values;
    }

    /// <summary>
    ///     Resolves one withheld-tests target to the withheld project folder that already
    ///     exists on disk: when the target folder holds no project file but a sibling folder
    ///     directly under the withheld root holds one (for example a project named with a
    ///     dot before the tests suffix), the sibling folder becomes the target folder and its
    ///     project file stem becomes the namespace, so sync never invents a second folder
    ///     beside the real withheld project. A target whose folder already holds a project
    ///     file, and a repository with no withheld project at all, keep the target unchanged.
    /// </summary>
    /// <param name="root">The consumer repository root.</param>
    /// <param name="target">The withheld-tests sync target to resolve.</param>
    /// <returns>The resolved target, with the existing withheld project folder and namespace when one stands on disk.</returns>
    private static SyncTarget ResolveWithheldTarget(string root, SyncTarget target)
    {
        if (string.IsNullOrWhiteSpace(root))
        {
            return target;
        }

        var withheldRoot = Path.GetFullPath(Path.Combine(root, ".litespec", "proof", "withheld"));

        if (!Directory.Exists(withheldRoot))
        {
            return target;
        }

        var targetFolder = Combine(root, target.Path);

        if (HasProjectFile(targetFolder))
        {
            return target;
        }

        string[] subfolders;

        try
        {
            subfolders = Directory.GetDirectories(withheldRoot);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return target;
        }

        var candidates = new List<(string Folder, string ProjectStem)>();

        foreach (var subfolder in subfolders.OrderBy(folder => folder, StringComparer.Ordinal))
        {
            if (ProjectStemOf(subfolder) is { } stem)
            {
                candidates.Add((Path.GetFullPath(subfolder), stem));
            }
        }

        if (candidates.Count == 0)
        {
            return target;
        }

        var chosen = candidates.FirstOrDefault(
            candidate => Path.GetFileName(candidate.Folder).Contains("Withheld", StringComparison.OrdinalIgnoreCase),
            candidates[0]);

        var relativePath = Path.GetRelativePath(Path.GetFullPath(root), chosen.Folder).Replace('\\', '/');
        return target with { Path = relativePath, Namespace = chosen.ProjectStem };
    }

    /// <summary>Whether one folder directly holds a <c>.csproj</c> file.</summary>
    /// <param name="folder">The absolute folder to inspect.</param>
    /// <returns>True when the folder holds a project file.</returns>
    private static bool HasProjectFile(string folder)
    {
        try
        {
            return Directory.Exists(folder)
                && Directory.GetFiles(folder, "*.csproj").Length > 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>The stem of the first project file a folder directly holds, or null when it holds none.</summary>
    /// <param name="folder">The absolute folder to inspect.</param>
    /// <returns>The project file stem without the extension, or null.</returns>
    private static string? ProjectStemOf(string folder)
    {
        try
        {
            var projects = Directory.GetFiles(folder, "*.csproj")
                .OrderBy(file => file, StringComparer.Ordinal)
                .ToList();
            return projects.Count > 0 ? Path.GetFileNameWithoutExtension(projects[0]) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    ///     The project-file anchor for one sync build: the folders under <c>apps/api</c> and
    ///     under the withheld proof root that directly hold a <c>.csproj</c> file. A rendered
    ///     C# file is anchored when its folder or an ancestor up to the consumer root holds a
    ///     project file. Anchoring is
    ///     decided per area (modules, sources, tests, withheld): an area with no project
    ///     file anywhere imposes no requirement, so a synthetic workspace without project
    ///     files renders as before, while an area that holds real projects refuses to invent
    ///     a phantom project folder that no project file anchors.
    /// </summary>
    private sealed class ProjectFileAnchor
    {
        /// <summary>The folder names a project scan never descends into.</summary>
        private static readonly HashSet<string> SkippedSegments = new(StringComparer.OrdinalIgnoreCase)
        {
            "bin",
            "obj",
            "node_modules",
            ".git",
        };

        /// <summary>The consumer repository root the anchor walks up to.</summary>
        private readonly string _root;

        /// <summary>The folders that directly hold a project file.</summary>
        private readonly HashSet<string> _projectFolders = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Whether the project folders were scanned from disk.</summary>
        private bool _scanned;

        /// <summary>Initializes a new instance of the <see cref="ProjectFileAnchor" /> class for one consumer root.</summary>
        /// <param name="root">The consumer repository root.</param>
        internal ProjectFileAnchor(string root)
        {
            _root = Path.GetFullPath(root);
        }

        /// <summary>Whether one rendered C# file may be written: its folder or an ancestor holds a real project file, or its area holds no project file at all.</summary>
        /// <param name="absolutePath">The absolute rendered file path.</param>
        /// <returns>True when the file is anchored and may be written.</returns>
        internal bool Allows(string absolutePath)
        {
            EnsureScanned();

            var folder = Path.GetDirectoryName(Path.GetFullPath(absolutePath));

            if (folder is null)
            {
                return true;
            }

            var relative = Path.GetRelativePath(_root, folder).Replace('\\', '/');

            if (relative.StartsWith("../", StringComparison.Ordinal)
                || string.Equals(relative, "..", StringComparison.Ordinal)
                || Path.IsPathRooted(relative))
            {
                return true;
            }

            var segments = relative.Split('/', StringSplitOptions.RemoveEmptyEntries);
            var areaLength = AreaLengthOf(segments);

            if (areaLength == 0)
            {
                return true;
            }

            var areaFolder = FolderOf(segments, areaLength);

            if (!_projectFolders.Any(projectFolder => IsAtOrUnder(projectFolder, areaFolder)))
            {
                return true;
            }

            for (var current = folder; ; current = Path.GetDirectoryName(current) ?? current)
            {
                if (_projectFolders.Contains(Path.GetFullPath(current)))
                {
                    return true;
                }

                if (string.Equals(Path.GetFullPath(current), _root, StringComparison.OrdinalIgnoreCase)
                    || Path.GetDirectoryName(current) is null)
                {
                    break;
                }
            }

            // A project folder that merely stands on disk anchors nothing: a
            // phantom folder an earlier sync invented holds no project file,
            // so its files stay unplanned and the orphan sweep removes them.
            return false;
        }

        /// <summary>The area segment count of one relative folder: the withheld root, the tests root, the modules root, the sources root, or the api root.</summary>
        /// <param name="segments">The relative folder segments.</param>
        /// <returns>The segment count of the area the folder belongs to, or 0 when the folder belongs to no anchored area.</returns>
        private static int AreaLengthOf(string[] segments)
        {
            if (segments.Length >= 3
                && string.Equals(segments[0], ".litespec", StringComparison.OrdinalIgnoreCase)
                && string.Equals(segments[1], "proof", StringComparison.OrdinalIgnoreCase)
                && string.Equals(segments[2], "withheld", StringComparison.OrdinalIgnoreCase))
            {
                return 3;
            }

            if (segments.Length >= 2
                && string.Equals(segments[0], "apps", StringComparison.OrdinalIgnoreCase)
                && string.Equals(segments[1], "api", StringComparison.OrdinalIgnoreCase))
            {
                if (segments.Length >= 3
                    && string.Equals(segments[2], "tests", StringComparison.OrdinalIgnoreCase))
                {
                    return 3;
                }

                if (segments.Length >= 4
                    && string.Equals(segments[2], "src", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(segments[3], "Modules", StringComparison.OrdinalIgnoreCase))
                {
                    return 4;
                }

                return segments.Length >= 3
                    && string.Equals(segments[2], "src", StringComparison.OrdinalIgnoreCase)
                        ? 3
                        : 2;
            }

            return 0;
        }

        /// <summary>Whether one project folder stands at or under one area folder.</summary>
        /// <param name="projectFolder">The folder holding a project file.</param>
        /// <param name="areaFolder">The area folder.</param>
        /// <returns>True when the project folder is the area folder or stands under it.</returns>
        private static bool IsAtOrUnder(string projectFolder, string areaFolder) =>
            string.Equals(projectFolder, areaFolder, StringComparison.OrdinalIgnoreCase)
            || projectFolder.StartsWith(areaFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

        /// <summary>Scans the api and withheld areas for project folders once, on first use.</summary>
        private void EnsureScanned()
        {
            if (_scanned)
            {
                return;
            }

            _scanned = true;
            ScanArea(Path.Combine(_root, "apps", "api"));
            ScanArea(Path.Combine(_root, ".litespec", "proof", "withheld"));
        }

        /// <summary>Adds every folder under one area that directly holds a project file, skipping build output and dependency folders.</summary>
        /// <param name="area">The absolute area folder to scan.</param>
        private void ScanArea(string area)
        {
            if (!Directory.Exists(area))
            {
                return;
            }

            var pending = new Stack<string>();
            pending.Push(Path.GetFullPath(area));

            while (pending.Count > 0)
            {
                var folder = pending.Pop();

                try
                {
                    if (Directory.GetFiles(folder, "*.csproj").Length > 0)
                    {
                        _projectFolders.Add(folder);
                    }

                    foreach (var subfolder in Directory.GetDirectories(folder))
                    {
                        var name = Path.GetFileName(subfolder);

                        if (!SkippedSegments.Contains(name))
                        {
                            pending.Push(Path.GetFullPath(subfolder));
                        }
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }
            }
        }

        /// <summary>The absolute folder of the first <paramref name="count" /> relative segments under the consumer root.</summary>
        /// <param name="segments">The relative folder segments.</param>
        /// <param name="count">The segment count to combine.</param>
        /// <returns>The absolute combined folder.</returns>
        private string FolderOf(string[] segments, int count) =>
            Path.GetFullPath(Path.Combine([_root, .. segments.Take(count)]));

    }

    /// <summary>The folder one .NET module writes into: the resolved path, or the path with a PascalCase module folder.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="target">The validated target.</param>
    /// <param name="module">The record module name.</param>
    /// <returns>The absolute module folder.</returns>
    private static string DotnetFolder(string root, SyncTarget target, string module) =>
        SyncNaming.HasModulePlaceholder(target.Path)
            ? Combine(root, SyncNaming.ResolveModule(target.Path, module))
            : Path.Combine(Combine(root, target.Path), SyncNaming.ModulePascal(module));

    /// <summary>The litespec folder beside a frontend client: the src folder of the generated client folder with litespec appended.</summary>
    /// <param name="generated">The absolute generated client folder.</param>
    /// <returns>The absolute litespec folder.</returns>
    private static string LitespecFolder(string generated) =>
        Path.Combine(Path.GetDirectoryName(generated) ?? generated, "litespec");

    /// <summary>Combines a root with a forward-slash relative path into an absolute path.</summary>
    /// <param name="root">The absolute root.</param>
    /// <param name="relative">The relative path, written with forward slashes.</param>
    /// <returns>The absolute combined path.</returns>
    private static string Combine(string root, string relative) =>
        Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
}
