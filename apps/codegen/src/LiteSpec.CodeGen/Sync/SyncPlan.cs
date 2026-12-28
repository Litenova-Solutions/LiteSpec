using System.Runtime.ExceptionServices;
using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.OpenApi;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Cli.Ui;
using LiteSpec.Model;
using LiteSpec.Standards;

#pragma warning disable SA1600, SA1601 // Internal private helpers in SyncPlan carry targeted summaries on public/internal entry points.

namespace LiteSpec.Cli.Sync;

/// <summary>
///     The files <c>litespec sync</c> writes: deterministic C# constant tables and optional
///     typed identifiers for .NET modules (<c>refusal-codes</c>, <c>permissions</c>, <c>typed-ids</c>),
///     shared TypeScript refusal/permission tables for frontends with a client, and navigation,
///     capabilities, and screen contracts for Svelte frontends.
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
    /// <param name="Warnings">Non-blocking warnings that leave exit codes clean.</param>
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

    private static readonly AsyncLocal<SyncBuildOptions?> CurrentOptionsSlot = new();
    private static readonly AsyncLocal<List<SyncAuditEntry>?> AuditBufferSlot = new();
    private static readonly AsyncLocal<BuildMemoCache?> MemoSlot = new();
    private static readonly object MemoNull = new();

    private const string ArchetypeField = "archetype";
    private const string ListArchetype = "list";
    private const string DetailArchetype = "detail";
    private const string FormArchetype = "form";
    private const string WizardArchetype = "wizard";
    private const string SettingsArchetype = "settings";
    private const string ReportArchetype = "report";
    private const string WorkbenchArchetype = "workbench";

    private sealed class BuildMemoCache
    {
        public object Gate { get; } = new();
        public Dictionary<string, object?> Values { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>Gets the active sync build options for the current build pass.</summary>
    internal static SyncBuildOptions CurrentOptions => CurrentOptionsSlot.Value ?? new SyncBuildOptions();

    /// <summary>Whether <paramref name="filePath"/> was deleted in the active adoption pass.</summary>
    /// <param name="filePath">The candidate source file path.</param>
    /// <returns>True when the path belongs to <see cref="SyncBuildOptions.DeletedPaths"/>.</returns>
    internal static bool IsDeletedPath(string? filePath) =>
        filePath is { Length: > 0 }
        && CurrentOptions.DeletedPaths is { Count: > 0 } deleted
        && deleted.Contains(Path.GetFullPath(filePath));

    /// <summary>Returns the memoized value of one per-build lookup, computing and storing it on first use in the active build pass.</summary>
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

    /// <summary>The parsed root of one C# file from the shared parse cache, or null when the file cannot be read.</summary>
    /// <param name="absolutePath">The absolute C# source path.</param>
    /// <returns>The syntax root, or null when the file cannot be read.</returns>
    internal static Microsoft.CodeAnalysis.SyntaxNode? CachedCSharpRootOf(string absolutePath) =>
        SyncAudit.CachedCSharpRootOf(absolutePath);

    /// <summary>Records an audit entry when an audit sink is attached to the active sync build.</summary>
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
    public static IReadOnlyList<SyncTarget> DeriveTargets(ProjectModel model) => SyncTargetDerivation.DeriveTargets(model.Config);

    /// <summary>Derives all applicable convention-driven sync targets from the consumer configuration.</summary>
    /// <param name="config">The loaded consumer configuration.</param>
    /// <returns>The derived sync targets in canonical order.</returns>
    internal static IReadOnlyList<SyncTarget> DeriveTargets(ConsumerConfig config) => SyncTargetDerivation.DeriveTargets(config);

    /// <summary>Derives the PascalCase product root namespace from <c>project.name</c>, kernel root, or module folders.</summary>
    /// <param name="config">The loaded consumer configuration.</param>
    /// <returns>The PascalCase product namespace stem.</returns>
    internal static string DeriveProductNamespace(ConsumerConfig config) => SyncTargetDerivation.DeriveProductNamespace(config);

    /// <summary>Renders every configured target and every frontend client in memory from the built model.</summary>
    /// <param name="model">The built project model the files render from.</param>
    /// <returns>The rendered files with the target errors and non-blocking warnings.</returns>
    public static Plan Build(ProjectModel model) => Build(model, new SyncBuildOptions());

    /// <summary>Renders configured targets in memory from the built model under the given build options.</summary>
    /// <param name="model">The built project model the files render from.</param>
    /// <param name="options">Optional filtering, bypass, and audit options.</param>
    /// <returns>The rendered files with the target errors and non-blocking warnings.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "A parallel target render failure is captured on its worker and rethrown unchanged in target order during the ordered merge.")]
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

                if (target.Stack is not "dotnet")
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
                        slot.EffectiveTarget = target;

                        if (!Validate(target, out var error))
                        {
                            slot.ValidationError = error;
                            return;
                        }

                        slot.Files = RenderTarget(model, target, slot.Errors, slot.Warnings);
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

                rendered = rendered
                    .Where(file => !file.AbsolutePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                        || anchor.Allows(file.AbsolutePath))
                    .ToList();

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

    private sealed class TargetRender
    {
        public List<SyncedFile> Files { get; set; } = [];
        public List<string> Errors { get; } = [];
        public List<string> Warnings { get; } = [];
        public SyncTarget? EffectiveTarget { get; set; }
        public string? ValidationError { get; set; }
        public Exception? Exception { get; set; }
        public List<SyncAuditEntry> AuditEntries { get; } = [];
    }

    /// <summary>Builds the deterministic <c>.litespec/generated/litespec-model.json</c> Roslyn <c>AdditionalFiles</c> bridge for the project model.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The rendered model bridge file.</returns>
    internal static SyncedFile BuildModelBridge(ProjectModel model) =>
        ModelBridgeRenderer.BuildFile(model);

    private static bool Validate(SyncTarget target, out string? error)
    {
        error = null;

        if (!SyncTarget.IsKnownKind(target.Kind))
        {
            error = $"Sync target kind '{target.Kind}' is unknown; use {string.Join(", ", SyncTarget.AllowedKinds.Take(SyncTarget.AllowedKinds.Count - 1))} or {SyncTarget.AllowedKinds[^1]}.";
            return false;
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

    private static List<SyncedFile> RenderTarget(ProjectModel model, SyncTarget target, List<string> errors, List<string> warnings)
    {
        try
        {
            return DefaultRenderers.Render(model, target, errors, warnings);
        }
        catch (InvalidOperationException exception)
        {
            errors.Add(exception.Message);
            return [];
        }
    }

    private static readonly SyncTargetRegistry DefaultRenderers = new(
    [
        new DelegateSyncTargetRenderer("refusal-codes", ctx => ctx.Files.AddRange(RenderRefusalCodesDotnet(ctx.Model, ctx.Target))),
        new DelegateSyncTargetRenderer("permissions", ctx => ctx.Files.AddRange(RenderPermissionsDotnet(ctx.Model, ctx.Target))),
        new DelegateSyncTargetRenderer("typed-ids", ctx => CollectTypedIds(ctx.Model, ctx.Target, ctx.Files)),
    ]);

    /// <summary>Resolves the output folder of a .NET sync target for one module.</summary>
    /// <param name="root">The consumer repository root.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="module">The kebab-case module name.</param>
    /// <returns>The resolved absolute output folder.</returns>
    internal static string ResolveDotnetFolder(string root, SyncTarget target, string module) => DotnetFolder(root, target, module);

    static partial void CollectTypedIds(ProjectModel model, SyncTarget target, List<SyncedFile> files);

    /// <summary>Returns true when the project uses the workspace-level API client split.</summary>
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
    /// <param name="errors">The target errors the contracts add to.</param>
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

    private static string FactKindOf(string type) =>
        type == RecordFields.Choice ? "status" : ScreenContractsRenderer.ColumnKindOf(type, isLifecycleState: false);

    private static bool IsUnpaged(Record query) =>
        !query.Raw.TryGetProperty(RecordFields.Paging, out var paging)
        || JsonString(paging, RecordFields.Mode) is null or "none";

    private static bool IsQuery(Record record) =>
        record.Type == RecordTypes.UseCase && record.Field(RecordFields.Kind) == "query";

    private static bool ReadsOneRecord(Record query) =>
        IsQuery(query)
        && IsUnpaged(query)
        && ListItemsOf(query) is null
        && ObjectsIn(query.Raw, RecordFields.Inputs).Any(input => JsonString(input, RecordFields.Origin) == "caller"
            && JsonString(input, RecordFields.Type) == RecordFields.Id);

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

    private static string RouteParameterOf(string identifies)
    {
        var name = Naming.Pascal(identifies.Split('/')[^1].Split('.')[^1]);
        return char.ToLowerInvariant(name[0]) + name[1..] + "Id";
    }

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

    private static List<ScreenContractsRenderer.ScreenMode> ModesOf(Record screen) =>
        ObjectsIn(screen.Raw, RecordFields.Modes)
            .Select(mode => new ScreenContractsRenderer.ScreenMode(
                JsonString(mode, RecordFields.Name) ?? "",
                JsonString(mode, "label") ?? "",
                JsonStrings(mode, RecordFields.Offers)))
            .Where(mode => mode.Name.Length > 0)
            .ToList();

    private static List<string> CreatedParameters(Record command) =>
        command.Raw.TryGetProperty(RecordFields.Http, out var http)
        && http.ValueKind == JsonValueKind.Object
        && JsonString(http, RecordFields.Created) is { } created
            ? ScreenContractsRenderer.RouteParameters(created)
            : [];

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

    private sealed record ListFacts(
        IReadOnlyList<ScreenContractsRenderer.ScreenColumn> Columns,
        IReadOnlyList<ScreenContractsRenderer.ScreenFilter> Filters,
        IReadOnlyList<ScreenContractsRenderer.ScreenFormField> Inputs,
        string? Identity,
        int? DefaultLimit);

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

    private static List<ScreenContractsRenderer.ScreenColumn> ColumnsOf(JsonElement items, IReadOnlySet<string> readStates) =>
        ObjectsIn(items, RecordFields.Fields)
            .Select(field => new ScreenContractsRenderer.ScreenColumn(
                JsonString(field, RecordFields.Name) ?? "",
                ScreenContractsRenderer.ColumnKindOf(
                    JsonString(field, RecordFields.Type),
                    IsLifecycleChoice(field, readStates))))
            .ToList();

    private static List<ScreenContractsRenderer.ScreenFilter> FiltersOf(Record query) =>
        ObjectsIn(query.Raw, RecordFields.Inputs)
            .Where(input => JsonString(input, RecordFields.Origin) == "caller"
                && JsonString(input, RecordFields.Type) == RecordFields.Choice)
            .Select(input => new ScreenContractsRenderer.ScreenFilter(
                JsonString(input, RecordFields.Name) ?? "",
                JsonStrings(input, RecordFields.Choices)))
            .ToList();

    private static List<ScreenContractsRenderer.ScreenFormField> InputsOf(Record query) =>
        ObjectsIn(query.Raw, RecordFields.Inputs)
            .Where(input => JsonString(input, RecordFields.Origin) == "caller")
            .Select(input => FormFieldOf(input, ""))
            .ToList();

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

    private static string? RowOpensOf(ProjectModel model, IReadOnlyList<ScreenContractsRenderer.LeadsToTarget> leadsTo, string identity) =>
        leadsTo.FirstOrDefault(target => model.ById.TryGetValue(target.Id, out var reached)
            && reached.Field(ArchetypeField) == "detail"
            && target.Route is { } route
            && ScreenContractsRenderer.RouteParameters(route).Contains(identity, StringComparer.Ordinal))?.Id;

    private static List<string> JsonStrings(JsonElement node, string key) =>
        node.ValueKind == JsonValueKind.Object
        && node.TryGetProperty(key, out var array)
        && array.ValueKind == JsonValueKind.Array
            ? array.EnumerateArray()
                .Where(entry => entry.ValueKind == JsonValueKind.String)
                .Select(entry => entry.GetString()!)
                .ToList()
            : [];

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

    private static string? JsonString(JsonElement node, string key) =>
        node.ValueKind == JsonValueKind.Object
        && node.TryGetProperty(key, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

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
        catch (Exception exception) when (exception is IOException or JsonException)
        {
            return null;
        }

        return null;
    }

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

    private static List<DeletedFile> DeletionsOf(
        ProjectModel model,
        IReadOnlyList<SyncedFile> files,
        List<string> errors,
        out IReadOnlyList<string> skippedOrphans)
    {
        var deletions = new List<DeletedFile>();
        var deleted = new HashSet<string>(StringComparer.Ordinal);
        var produced = files
            .Select(file => Path.GetFullPath(file.AbsolutePath))
            .ToHashSet(StringComparer.Ordinal);

        skippedOrphans = [];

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

    private static string ScanRootOf(string path)
    {
        var placeholder = path.IndexOf('{', StringComparison.Ordinal);
        if (placeholder < 0)
        {
            return path.TrimEnd('/', '\\');
        }

        var before = path[..placeholder];
        var slash = before.LastIndexOfAny(['/', '\\']);
        return slash >= 0 ? before[..slash] : before.TrimEnd('/', '\\');
    }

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

    private static bool IsSweepGenerated(string file, bool backend) =>
        backend
            ? file.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
            : file.EndsWith(".generated.ts", StringComparison.OrdinalIgnoreCase)
                || file.EndsWith(".generated.svelte.ts", StringComparison.OrdinalIgnoreCase);

    private static List<SyncedFile> RenderRefusalCodesDotnet(ProjectModel model, SyncTarget target)
    {
        var files = new List<SyncedFile>();

        foreach (var (module, entries) in ByModule(model.RefusalSets.Select(entry => (entry.Module, Entry: entry))))
        {
            if (!MatchesModuleFilter(module))
            {
                continue;
            }

            var moduleFolder = DotnetFolder(model.Config.Root, target, module);
            var contractsFolder = ResolveContractsFolder(moduleFolder);
            var typeName = $"{SyncNaming.ModulePascal(module)}RefusalCodes";
            var separateContracts = HasSeparateContractsProject(moduleFolder) || HasSeparateContractsProject(model, module);
            var folder = separateContracts
                ? contractsFolder
                : Path.Combine(moduleFolder, "Application", "Refusals");
            var resolvedNs = SyncNaming.ResolveModule(target.Namespace, module);
            var outputNs = separateContracts ? resolvedNs + ".Contracts" : resolvedNs;
            var targetPath = Path.Combine(folder, $"{typeName}.generated.cs");

            if (!CurrentOptions.BypassSuppression
                && FindDeclaredTypeNamespace(model, moduleFolder, contractsFolder, typeName) is { Length: > 0 })
            {
                RecordAudit(new SyncAuditEntry(
                    target.Kind,
                    module,
                    $"module/{SyncNaming.Kebab(module)}",
                    RelativeTo(model.Config.Root, targetPath),
                    "suppressed",
                    null,
                    "hand-written",
                    $"Hand-written '{typeName}' suppresses the generated refusal codes table."));
                continue;
            }

            files.Add(new SyncedFile(
                targetPath,
                RefusalCodesRenderer.RenderDotnet(module, [.. entries], outputNs)));
        }

        return files;
    }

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

            var moduleFolder = DotnetFolder(model.Config.Root, target, module);
            var contractsFolder = ResolveContractsFolder(moduleFolder);
            var typeName = $"{SyncNaming.ModulePascal(module)}Permissions";
            var separateContracts = HasSeparateContractsProject(moduleFolder) || HasSeparateContractsProject(model, module);
            var folder = separateContracts
                ? contractsFolder
                : Path.Combine(moduleFolder, "Application", "Security");
            var resolvedNs = SyncNaming.ResolveModule(target.Namespace, module);
            var outputNs = separateContracts ? resolvedNs + ".Contracts" : resolvedNs;
            var targetPath = Path.Combine(folder, $"{typeName}.generated.cs");

            if (!CurrentOptions.BypassSuppression
                && FindDeclaredTypeNamespace(model, moduleFolder, contractsFolder, typeName) is { Length: > 0 })
            {
                RecordAudit(new SyncAuditEntry(
                    target.Kind,
                    module,
                    $"module/{SyncNaming.Kebab(module)}",
                    RelativeTo(model.Config.Root, targetPath),
                    "suppressed",
                    null,
                    "hand-written",
                    $"Hand-written '{typeName}' suppresses the generated permissions table."));
                continue;
            }

            files.Add(new SyncedFile(
                targetPath,
                PermissionsRenderer.RenderDotnet(module, entries, outputNs)));
        }

        return files;
    }

    private static List<(string Module, IReadOnlyList<T> Entries)> ByModule<T>(IEnumerable<(string Module, T Entry)> entries) =>
        entries
            .GroupBy(item => item.Module, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => (group.Key, (IReadOnlyList<T>)group.Select(item => item.Entry).ToList()))
            .ToList();

    private sealed class ProjectFileAnchor
    {
        private static readonly HashSet<string> SkippedSegments = new(StringComparer.OrdinalIgnoreCase)
        {
            "bin",
            "obj",
            "node_modules",
            ".git",
        };

        private readonly string _root;
        private readonly HashSet<string> _projectFolders = new(StringComparer.OrdinalIgnoreCase);
        private bool _scanned;

        internal ProjectFileAnchor(string root)
        {
            _root = Path.GetFullPath(root);
        }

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

            return false;
        }

        private static int AreaLengthOf(string[] segments)
        {
            if (segments.Length >= 2
                && string.Equals(segments[0], "apps", StringComparison.OrdinalIgnoreCase)
                && string.Equals(segments[1], "api", StringComparison.OrdinalIgnoreCase))
            {
                if (segments.Length >= 3
                    && (string.Equals(segments[2], "tests", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(segments[2], "Modules", StringComparison.OrdinalIgnoreCase)))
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

        private static bool IsAtOrUnder(string projectFolder, string areaFolder) =>
            string.Equals(projectFolder, areaFolder, StringComparison.OrdinalIgnoreCase)
            || projectFolder.StartsWith(areaFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

        private void EnsureScanned()
        {
            if (_scanned)
            {
                return;
            }

            _scanned = true;
            ScanArea(Path.Combine(_root, "apps", "api"));
        }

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
                        if (!SkippedSegments.Contains(Path.GetFileName(subfolder)))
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

        private string FolderOf(string[] segments, int count) =>
            Path.GetFullPath(Path.Combine([_root, .. segments.Take(count)]));
    }

    private static string DotnetFolder(string root, SyncTarget target, string module) =>
        SyncNaming.HasModulePlaceholder(target.Path)
            ? Combine(root, SyncNaming.ResolveModule(target.Path, module))
            : Path.Combine(Combine(root, target.Path), SyncNaming.ModulePascal(module));

    private static string LitespecFolder(string generated) =>
        Path.Combine(Path.GetDirectoryName(generated) ?? generated, "litespec");

    private static string Combine(string root, string relative) =>
        Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
}
