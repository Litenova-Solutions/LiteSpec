using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     The audit, suppressed-diff and scoped-adopt support behind
///     <c>litespec sync --audit</c>, <c>--diff-suppressed</c> and <c>--adopt</c>:
///     it builds the scoped sync plan once normally and once with every candidate
///     hand-written file in the scoped folders passed in memory as deleted paths
///     with suppression bypassed, pairs each newly rendered file with the
///     hand-written file that suppressed it, and adopts a
///     pair only by deleting that verified suppressor and writing the generated
///     replacement. A hand-written partial companion is never a verified
///     suppressor for deletion: adoption preserves it and skips its pair, so a
///     companion that adds behavior beside the generated type survives adoption.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class SyncAudit
{
    /// <summary>The file extensions a suppressor candidate may carry.</summary>
    static readonly HashSet<string> CandidateExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs", ".ts", ".tsx", ".js", ".mjs", ".svelte",
    };

    /// <summary>Matches candidate LiteSpec record identifiers in rendered source text.</summary>
    static readonly Regex RecordIdTokenRegex = new(@"[a-z][a-z0-9-]*/[a-z0-9._-]+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Caches the known record ID set per loaded <see cref="ProjectModel"/>.</summary>
    static readonly ConditionalWeakTable<ProjectModel, HashSet<string>> RecordIdsCache = new();

    /// <summary>Caches parsed C# syntax roots by file path and write timestamp so multi-kind adoption parses each candidate once.</summary>
    static readonly ConcurrentDictionary<(string Path, long Ticks), SyntaxNode?> ParsedCSharpCache = new();

    /// <summary>
    ///     One generated file and the hand-written file that suppresses it.
    /// </summary>
    /// <param name="Kind">The sync target kind rendering the generated file.</param>
    /// <param name="Module">The module name in scope, or an empty string when none is known.</param>
    /// <param name="RecordId">The record the generated file implements, or an empty string when the content names none.</param>
    /// <param name="SuppressorPath">The absolute path of the hand-written suppressor file.</param>
    /// <param name="GeneratedPath">The absolute path of the generated replacement file.</param>
    /// <param name="GeneratedContent">The generated replacement text.</param>
    /// <param name="Trigger">The suppression trigger: file-name, non-partial-type, interface-impl or method-decl.</param>
    /// <param name="PreservesSuppressor">Whether the suppressor is a partial companion adoption must preserve.</param>
    public sealed record SuppressedPair(
        string Kind,
        string Module,
        string RecordId,
        string SuppressorPath,
        string GeneratedPath,
        string GeneratedContent,
        string Trigger,
        bool PreservesSuppressor);

    /// <summary>
    ///     The outcome of one audit build: the audit entries, the suppressed pairs
    ///     the discovery build verified, and the normal scoped plan.
    /// </summary>
    /// <param name="Entries">The audit entries in kind, module, record and path order.</param>
    /// <param name="Suppressed">The verified suppressed pairs in generated path order.</param>
    /// <param name="Plan">The normal scoped plan, rendered with suppression in force.</param>
    public sealed record AuditReport(
        IReadOnlyList<SyncPlan.SyncAuditEntry> Entries,
        IReadOnlyList<SuppressedPair> Suppressed,
        SyncPlan.Plan Plan);

    /// <summary>
    ///     The outcome of one adoption, before the command prints it.
    /// </summary>
    /// <param name="Deleted">The consumer-relative suppressor paths deleted, or that a dry run would delete.</param>
    /// <param name="Written">The consumer-relative generated paths written, or that a dry run would write.</param>
    /// <param name="Preserved">The consumer-relative partial companion paths adoption preserved.</param>
    /// <param name="Refusals">The refusal lines; non-empty means nothing was deleted or written.</param>
    /// <param name="Skipped">The skipped shape-refused entry lines reported when adoption skips refused slices.</param>
    public sealed record AdoptResult(
        IReadOnlyList<string> Deleted,
        IReadOnlyList<string> Written,
        IReadOnlyList<string> Preserved,
        IReadOnlyList<string> Refusals,
        IReadOnlyList<string> Skipped);

    /// <summary>
    ///     Builds the audit report for the scoped options: the normal plan entries,
    ///     one suppressed entry per verified pair, one shape-refused entry per
    ///     scoped target error, and an unconfigured entry when the requested kind
    ///     has no configured target. Nothing is written.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="options">The scoped sync build options; an audit sink attached here is honored and enriched.</param>
    /// <param name="includeAccurateContents">Whether to run the third accuracy pass populating <see cref="SuppressedPair.GeneratedContent" /> for diffs.</param>
    /// <returns>The audit report.</returns>
    public static AuditReport Build(ProjectModel model, SyncPlan.SyncBuildOptions options, bool includeAccurateContents = true)
    {
        var sink = options.AuditSink ?? [];

        var normal = SyncPlan.Build(model, options with { AuditSink = sink, BypassSuppression = false, SkipDeletions = true });

        var contentByPath = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in normal.Files)
        {
            contentByPath[file.AbsolutePath] = file.Content;
        }

        var entries = new List<SyncPlan.SyncAuditEntry>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var generatedPaths = new HashSet<string>(StringComparer.Ordinal);

        void Add(SyncPlan.SyncAuditEntry entry)
        {
            var key = string.Join('\0', entry.Kind, entry.Module, entry.RecordId, entry.TargetPath, entry.Status, entry.SuppressorPath ?? "");
            if (seen.Add(key))
            {
                entries.Add(entry);
                if (string.Equals(entry.Status, "generated", StringComparison.Ordinal))
                {
                    generatedPaths.Add(entry.TargetPath);
                }
            }
        }

        var (suppressed, bypassRefused) = DiscoverSuppressed(model, options, normal, sink, includeAccurateContents);
        var refusedTargets = new HashSet<string>(
            bypassRefused
                .Where(candidate => candidate.TargetPath.Length > 0)
                .Select(candidate => candidate.TargetPath),
            StringComparer.OrdinalIgnoreCase);
        var refusedRecords = new HashSet<(string Kind, string RecordId)>(
            bypassRefused
                .Where(candidate => candidate.Kind.Length > 0 && candidate.RecordId.Length > 0)
                .Select(candidate => (candidate.Kind, candidate.RecordId)));
        var verifiedSuppressedTargets = new HashSet<string>(
            suppressed.Select(pair => PathText.Relative(model.Config.Root, pair.GeneratedPath)),
            StringComparer.OrdinalIgnoreCase);

        foreach (var raw in sink)
        {
            var absolute = Path.GetFullPath(Path.Combine(model.Config.Root, raw.TargetPath.Replace('/', Path.DirectorySeparatorChar)));
            contentByPath.TryGetValue(absolute, out var content);
            var enriched = Enrich(model, options, raw, content);

            if (string.Equals(enriched.Status, "suppressed", StringComparison.Ordinal)
                && (refusedTargets.Contains(enriched.TargetPath)
                    || (enriched.Kind.Length > 0 && enriched.RecordId.Length > 0 && refusedRecords.Contains((enriched.Kind, enriched.RecordId)))
                    || verifiedSuppressedTargets.Contains(enriched.TargetPath)))
            {
                continue;
            }

            if (MatchesRecord(options.FilterRecord, enriched, content))
            {
                Add(enriched);
            }
        }

        foreach (var file in normal.Files)
        {
            var relative = PathText.Relative(model.Config.Root, file.AbsolutePath);
            if (generatedPaths.Contains(relative))
            {
                continue;
            }

            var entry = new SyncPlan.SyncAuditEntry(
                KindOfFile(model, options, file.AbsolutePath),
                ModuleOf(options),
                RecordIdOf(model, file.Content),
                relative,
                "generated");
            if (MatchesRecord(options.FilterRecord, entry, file.Content))
            {
                Add(entry);
            }
        }

        foreach (var pair in suppressed)
        {
            Add(new SyncPlan.SyncAuditEntry(
                pair.Kind,
                pair.Module,
                pair.RecordId,
                PathText.Relative(model.Config.Root, pair.GeneratedPath),
                "suppressed",
                PathText.Relative(model.Config.Root, pair.SuppressorPath),
                pair.Trigger,
                pair.PreservesSuppressor
                    ? "Partial companion preserved; adoption skips this file."
                    : null));
        }

        foreach (var raw in bypassRefused)
        {
            var enriched = Enrich(model, options, raw, null);
            if (MatchesRecord(options.FilterRecord, enriched, null))
            {
                Add(enriched);
            }
        }

        foreach (var error in normal.Errors)
        {
            var errorRecordId = options.FilterRecord is { Length: > 0 } explicitRecord
                ? explicitRecord
                : RecordIdOf(model, error);
            var errorModule = options.FilterModule is { Length: > 0 } explicitModule
                ? explicitModule
                : (errorRecordId.Length > 0 && LiteSpec.Model.Identifiers.TrySplit(errorRecordId, out _, out var parsedModule, out _) && parsedModule is not null
                    ? parsedModule
                    : "");
            var entry = new SyncPlan.SyncAuditEntry(
                options.FilterKind ?? "",
                errorModule,
                errorRecordId,
                TargetPathOf(model, options),
                "shape-refused",
                null,
                "shape-gate",
                error);
            Add(entry);
        }

        if (!string.IsNullOrWhiteSpace(options.FilterKind)
            && !EffectiveTargets(model).Any(target => string.Equals(target.Kind, options.FilterKind, StringComparison.OrdinalIgnoreCase)))
        {
            Add(new SyncPlan.SyncAuditEntry(
                options.FilterKind,
                options.FilterModule ?? "",
                options.FilterRecord ?? "",
                options.FilterKind,
                "unconfigured",
                null,
                null,
                $"No sync target of kind '{options.FilterKind}' is configured."));
        }

        entries.Sort(static (left, right) =>
        {
            var byKind = string.Compare(left.Kind, right.Kind, StringComparison.Ordinal);
            if (byKind != 0)
            {
                return byKind;
            }

            var byModule = string.Compare(left.Module, right.Module, StringComparison.Ordinal);
            if (byModule != 0)
            {
                return byModule;
            }

            var byRecord = string.Compare(left.RecordId, right.RecordId, StringComparison.Ordinal);
            if (byRecord != 0)
            {
                return byRecord;
            }

            var byPath = string.Compare(left.TargetPath, right.TargetPath, StringComparison.Ordinal);
            return byPath != 0 ? byPath : string.Compare(left.Status, right.Status, StringComparison.Ordinal);
        });

        return new AuditReport(entries, suppressed, normal);
    }

    /// <summary>
    ///     Adopts the suppressed pairs in scope: refuses before touching any file
    ///     when a slice is shape-refused or the kind is unconfigured, otherwise
    ///     deletes each verified non-companion suppressor and writes its
    ///     generated replacement from a fresh scoped build with the suppressors
    ///     gone. Partial companions are preserved and their pairs skipped. When
    ///     <paramref name="skipRefused" /> is true, adoption refuses only when the
    ///     kind is unconfigured, adopts every cleanly suppressed pair outside the
    ///     refused slices, and reports each skipped shape-refused entry.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="options">The scoped sync build options naming the kind and module to adopt.</param>
    /// <param name="dryRun">Whether to list the exact files without deleting or writing anything.</param>
    /// <param name="skipRefused">Whether to skip shape-refused slices and adopt the remaining clean pairs beside them.</param>
    /// <returns>The adoption outcome with consumer-relative paths.</returns>
    public static AdoptResult Adopt(ProjectModel model, SyncPlan.SyncBuildOptions options, bool dryRun, bool skipRefused = false)
    {
        var report = Build(model, options, includeAccurateContents: false);

        var shapeRefused = report.Entries.Where(entry => entry.Status == "shape-refused").ToList();
        var skipped = skipRefused
            ? shapeRefused.Select(SkippedLineOf).ToList()
            : new List<string>();

        var refusals = new List<string>();
        if (!skipRefused)
        {
            foreach (var entry in shapeRefused)
            {
                refusals.Add(entry.Reason is { Length: > 0 } reason
                    ? $"Refusing to adopt {entry.Kind} for module {entry.Module}: {reason}"
                    : $"Refusing to adopt {entry.Kind} for module {entry.Module}: the target slice is shape-refused.");
            }
        }

        foreach (var entry in report.Entries.Where(entry => entry.Status == "unconfigured"))
        {
            refusals.Add(entry.Reason is { Length: > 0 } reason
                ? $"Refusing to adopt: {reason}"
                : $"Refusing to adopt: no sync target of kind '{entry.Kind}' is configured.");
        }

        if (refusals.Count > 0)
        {
            return new AdoptResult([], [], [], refusals, skipped);
        }

        var adoptable = report.Suppressed
            .Where(pair => !pair.PreservesSuppressor && !IsRefusedPair(pair, shapeRefused))
            .ToList();
        var preserved = report.Suppressed
            .Where(pair => pair.PreservesSuppressor)
            .Select(pair => PathText.Relative(model.Config.Root, pair.SuppressorPath))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToList();
        var suppressors = adoptable
            .Select(pair => pair.SuppressorPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToList();
        var generatedPaths = adoptable
            .Select(pair => Path.GetFullPath(pair.GeneratedPath))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var generatedSet = new HashSet<string>(generatedPaths, StringComparer.OrdinalIgnoreCase);

        if (dryRun)
        {
            return new AdoptResult(
                suppressors.Select(path => PathText.Relative(model.Config.Root, path)).ToList(),
                generatedPaths
                    .Select(path => PathText.Relative(model.Config.Root, path))
                    .OrderBy(path => path, StringComparer.Ordinal)
                    .ToList(),
                preserved,
                [],
                skipped);
        }

        var deleted = new List<string>();
        foreach (var suppressor in suppressors)
        {
            try
            {
                File.Delete(suppressor);
                deleted.Add(PathText.Relative(model.Config.Root, suppressor));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                refusals.Add($"Cannot delete '{PathText.Relative(model.Config.Root, suppressor)}': {exception.Message}");
                return new AdoptResult(deleted, [], preserved, refusals, skipped);
            }
        }

        var deletedSet = suppressors
            .Select(Path.GetFullPath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var final = SyncPlan.Build(model, options with { AuditSink = null, BypassSuppression = false, DeletedPaths = deletedSet, SkipDeletions = true });
        var written = new List<string>();
        foreach (var file in final.Files
            .Where(file => generatedSet.Contains(Path.GetFullPath(file.AbsolutePath)))
            .OrderBy(file => file.AbsolutePath, StringComparer.Ordinal))
        {
            try
            {
                if (Path.GetDirectoryName(file.AbsolutePath) is { Length: > 0 } folder)
                {
                    Directory.CreateDirectory(folder);
                }

                if (!File.Exists(file.AbsolutePath) || File.ReadAllText(file.AbsolutePath) != file.Content)
                {
                    File.WriteAllText(file.AbsolutePath, file.Content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                }

                written.Add(PathText.Relative(model.Config.Root, file.AbsolutePath));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                refusals.Add($"Cannot write '{PathText.Relative(model.Config.Root, file.AbsolutePath)}': {exception.Message}");
                return new AdoptResult(deleted, written, preserved, refusals, skipped);
            }
        }

        return new AdoptResult(deleted, written, preserved, refusals, skipped);
    }

    /// <summary>The skipped line reporting one shape-refused entry adoption skipped under <c>--skip-refused</c>.</summary>
    /// <param name="entry">The shape-refused audit entry.</param>
    /// <returns>The skipped line naming the kind, module and record with the refusal reason.</returns>
    static string SkippedLineOf(SyncPlan.SyncAuditEntry entry)
    {
        var reason = entry.Reason is { Length: > 0 } text ? text : "the target slice is shape-refused.";
        return entry.RecordId.Length > 0
            ? $"Skipped {entry.Kind} for module {entry.Module} record {entry.RecordId}: {reason}"
            : $"Skipped {entry.Kind} for module {entry.Module}: {reason}";
    }

    /// <summary>Whether one suppressed pair belongs to a shape-refused slice adoption must skip.</summary>
    /// <param name="pair">The suppressed pair under test.</param>
    /// <param name="shapeRefused">The shape-refused audit entries in scope.</param>
    /// <returns>True when a refused entry names the pair record, or a target with no record in the pair scope.</returns>
    static bool IsRefusedPair(SuppressedPair pair, IReadOnlyList<SyncPlan.SyncAuditEntry> shapeRefused) =>
        shapeRefused.Any(entry =>
            string.Equals(entry.Kind, pair.Kind, StringComparison.OrdinalIgnoreCase)
            && (entry.RecordId.Length > 0
                ? string.Equals(entry.RecordId, pair.RecordId, StringComparison.Ordinal)
                : entry.Module.Length == 0
                    || pair.Module.Length == 0
                    || string.Equals(entry.Module, pair.Module, StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    ///     Discovers the suppressed pairs in scope without changing any file: every
    ///     candidate hand-written file in the scoped folders is passed to one bypass
    ///     build as an in-memory deleted path, each newly rendered file is paired
    ///     with the candidate that suppressed it, and a second build passing only
    ///     the deletable suppressors as deleted paths supplies the exact
    ///     replacement text. No file is renamed or moved.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="options">The scoped sync build options.</param>
    /// <param name="normal">The normal scoped plan rendered with suppression in force.</param>
    /// <param name="normalSink">The audit entries recorded during the normal scoped build.</param>
    /// <param name="includeAccurateContents">Whether to rebuild with deletable suppressors removed to compute exact diff content.</param>
    /// <returns>The verified suppressed pairs in generated path order and any shape-refused entries uncovered when suppression is bypassed.</returns>
    static (List<SuppressedPair> Pairs, List<SyncPlan.SyncAuditEntry> Refused) DiscoverSuppressed(
        ProjectModel model,
        SyncPlan.SyncBuildOptions options,
        SyncPlan.Plan normal,
        IReadOnlyList<SyncPlan.SyncAuditEntry> normalSink,
        bool includeAccurateContents)
    {
        var recordedSuppressors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in normalSink)
        {
            if (string.Equals(entry.Status, "suppressed", StringComparison.Ordinal)
                && entry.TargetPath.Length > 0
                && entry.SuppressorPath is { Length: > 0 } suppressorPath)
            {
                var targetAbs = Path.GetFullPath(Path.Combine(model.Config.Root, entry.TargetPath.Replace('/', Path.DirectorySeparatorChar)));
                var suppressorAbs = Path.GetFullPath(Path.Combine(model.Config.Root, suppressorPath.Replace('/', Path.DirectorySeparatorChar)));
                recordedSuppressors.TryAdd(targetAbs, suppressorAbs);
            }
        }

        var candidates = CandidateFiles(model, options, normal);
        if (candidates.Count == 0 && recordedSuppressors.Count == 0)
        {
            return ([], []);
        }

        List<SyncPlan.SyncedFile> bypassFiles;
        var bypassSink = new List<SyncPlan.SyncAuditEntry>();
        try
        {
            bypassFiles = SyncPlan.Build(model, options with
            {
                AuditSink = bypassSink,
                BypassSuppression = true,
                DeletedPaths = null,
                SkipDeletions = true,
            }).Files.ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return ([], []);
        }

        var bypassRefused = bypassSink
            .Where(entry => string.Equals(entry.Status, "shape-refused", StringComparison.Ordinal))
            .ToList();

        var normalPaths = new HashSet<string>(
            normal.Files.Select(file => file.AbsolutePath),
            StringComparer.OrdinalIgnoreCase);
        var kindByPath = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in bypassSink)
        {
            var absolute = Path.GetFullPath(Path.Combine(model.Config.Root, entry.TargetPath.Replace('/', Path.DirectorySeparatorChar)));
            kindByPath[absolute] = entry.Kind;
        }

        var fresh = bypassFiles
            .Where(file => !normalPaths.Contains(file.AbsolutePath))
            .OrderBy(file => file.AbsolutePath, StringComparer.Ordinal)
            .ToList();

        var pairs = new List<SuppressedPair>();
        var pairedSuppressors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var candidateIndex = new CandidateIndex(candidates);
        foreach (var file in fresh)
        {
            var suppressor = BestSuppressor(file, candidateIndex, pairedSuppressors, recordedSuppressors);
            if (suppressor is null)
            {
                continue;
            }

            var stem = GeneratedStem(file.AbsolutePath);
            var preserves = IsPartialCompanion(suppressor, stem);
            var probeEntry = new SyncPlan.SyncAuditEntry(
                kindByPath.GetValueOrDefault(file.AbsolutePath) ?? options.FilterKind ?? KindOfFile(model, options, file.AbsolutePath),
                ModuleOf(options),
                RecordIdOf(model, file.Content),
                PathText.Relative(model.Config.Root, file.AbsolutePath),
                "suppressed");
            if (!MatchesRecord(options.FilterRecord, probeEntry, file.Content))
            {
                continue;
            }

            pairs.Add(new SuppressedPair(
                probeEntry.Kind,
                probeEntry.Module,
                probeEntry.RecordId,
                suppressor,
                file.AbsolutePath,
                file.Content,
                TriggerOf(suppressor, stem),
                preserves));
            pairedSuppressors.Add(suppressor);
        }

        if (pairs.Count == 0 || !includeAccurateContents)
        {
            return (pairs, bypassRefused);
        }

        var accurate = AccurateContents(model, options, pairs);
        var resolved = pairs
            .Select(pair => accurate.TryGetValue(pair.GeneratedPath, out var content)
                ? pair with { GeneratedContent = content }
                : pair)
            .OrderBy(pair => pair.GeneratedPath, StringComparer.Ordinal)
            .ToList();
        return (resolved, bypassRefused);
    }

    /// <summary>
    ///     Rebuilds the scoped plan passing only the deletable suppressors as
    ///     in-memory deleted paths, so the replacement text matches what adoption
    ///     writes once those files are gone and every companion stands beside it.
    ///     No file is renamed or moved.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="options">The scoped sync build options.</param>
    /// <param name="pairs">The verified pairs from the discovery build.</param>
    /// <returns>The generated path to replacement text map, keyed case-insensitively.</returns>
    static Dictionary<string, string> AccurateContents(ProjectModel model, SyncPlan.SyncBuildOptions options, IReadOnlyList<SuppressedPair> pairs)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var suppressors = pairs
            .Where(pair => !pair.PreservesSuppressor)
            .Select(pair => pair.SuppressorPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (suppressors.Count == 0)
        {
            return result;
        }

        try
        {
            var deletedPaths = suppressors
                .Select(Path.GetFullPath)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var file in SyncPlan.Build(model, options with { AuditSink = null, BypassSuppression = true, DeletedPaths = deletedPaths, SkipDeletions = true }).Files)
            {
                result[file.AbsolutePath] = file.Content;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            result.Clear();
        }

        return result;
    }

    /// <summary>
    ///     The candidate suppressor files in scope: every non-generated source
    ///     file under the scoped target folders and beside the normal plan
    ///     files, outside <c>bin</c> and <c>obj</c> folders, in path order.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="options">The scoped sync build options.</param>
    /// <param name="normal">The normal scoped plan.</param>
    /// <returns>The candidate absolute paths.</returns>
    internal static List<string> CandidateFiles(ProjectModel model, SyncPlan.SyncBuildOptions options, SyncPlan.Plan normal)
    {
        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var folder in CandidateFolders(model, options))
        {
            folders.Add(folder);
        }

        foreach (var file in normal.Files)
        {
            if (Path.GetDirectoryName(file.AbsolutePath) is { Length: > 0 } folder)
            {
                folders.Add(Path.GetFullPath(folder));
            }
        }

        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var folder in folders)
        {
            if (!Directory.Exists(folder))
            {
                continue;
            }

            try
            {
                foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                {
                    if (!CandidateExtensions.Contains(Path.GetExtension(file))
                        || file.Contains(".generated.", StringComparison.OrdinalIgnoreCase)
                        || SegmentsOf(file).Any(segment => segment is "bin" or "obj" or "node_modules" or ".svelte-kit" or "dist" or "build" or ".git" or ".agents" or "coverage" or ".output"))
                    {
                        continue;
                    }

                    files.Add(Path.GetFullPath(file));
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // An unreadable folder contributes no candidates; the audit
                // still reports every generated and refused entry it rendered.
            }
        }

        return files.OrderBy(file => file, StringComparer.Ordinal).ToList();
    }

    /// <summary>The sync targets in force for one model: the configured targets when any are declared, otherwise the convention-derived targets.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The effective sync targets.</returns>
    static IReadOnlyList<SyncTarget> EffectiveTargets(ProjectModel model) =>
        model.Config.Sync.Count > 0 ? model.Config.Sync : SyncPlan.DeriveTargets(model);

    /// <summary>The folders a discovery build may scan for candidate files: the scoped targets' folders with the module placeholder resolved.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="options">The scoped sync build options.</param>
    /// <returns>The absolute candidate folders.</returns>
    static List<string> CandidateFolders(ProjectModel model, SyncPlan.SyncBuildOptions options)
    {
        var folders = new List<string>();
        foreach (var target in EffectiveTargets(model))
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

            var resolved = ResolveTargetFolder(model.Config.Root, target, options.FilterModule);
            if (resolved.Length > 0 && !folders.Contains(resolved, StringComparer.OrdinalIgnoreCase))
            {
                folders.Add(resolved);
            }
        }

        return folders;
    }

    /// <summary>
    ///     Resolves one target path pattern against the consumer root and the
    ///     module filter: a placeholder segment with a module filter becomes
    ///     that module folder; without a filter the scan root is the folder
    ///     above the placeholder segment, which holds every module folder.
    /// </summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="target">The declared sync target.</param>
    /// <param name="moduleFilter">The optional module filter in kebab-case or PascalCase.</param>
    /// <returns>The absolute resolved folder, or an empty string when the pattern names none.</returns>
    static string ResolveTargetFolder(string root, SyncTarget target, string? moduleFilter)
    {
        var segments = target.Path.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        var resolved = new List<string>();
        foreach (var segment in segments)
        {
            if (segment.Contains("{Module}", StringComparison.Ordinal) || segment.Contains("{module}", StringComparison.Ordinal))
            {
                if (!string.IsNullOrWhiteSpace(moduleFilter))
                {
                    resolved.Add(segment
                        .Replace("{Module}", SyncNaming.Pascal(moduleFilter), StringComparison.Ordinal)
                        .Replace("{module}", moduleFilter.ToLowerInvariant(), StringComparison.Ordinal));
                }
                else if (resolved.Count > 0)
                {
                    break;
                }

                continue;
            }

            resolved.Add(segment);
        }

        return resolved.Count == 0
            ? ""
            : Path.GetFullPath(Path.Combine([root, .. resolved]));
    }

    /// <summary>The folder segments of one absolute path.</summary>
    /// <param name="path">The absolute path.</param>
    /// <returns>The path segments.</returns>
    static string[] SegmentsOf(string path) =>
        path.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    ///     Pre-indexes candidate suppressor files by folder+stem, stem, and (lazily,
    ///     at most one parse per candidate) declared type name so pairing thousands of
    ///     generated files runs in linear time.
    /// </summary>
    internal sealed class CandidateIndex
    {
        /// <summary>Empty string list shared across bucket misses.</summary>
        static readonly List<string> Empty = [];

        /// <summary>All candidate suppressor paths in scope.</summary>
        readonly IReadOnlyList<string> _candidates;

        /// <summary>Candidates indexed by folder and file stem.</summary>
        readonly Dictionary<string, List<string>> _byFolderAndStem = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Candidates indexed by file stem.</summary>
        readonly Dictionary<string, List<string>> _byStem = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Lazily populated candidates indexed by declared symbol name.</summary>
        Dictionary<string, List<string>>? _byDeclaredType;

        /// <summary>Initializes a new instance of the <see cref="CandidateIndex"/> class.</summary>
        /// <param name="candidates">The candidate suppressor paths in scope.</param>
        public CandidateIndex(IReadOnlyList<string> candidates)
        {
            _candidates = candidates;
            foreach (var candidate in candidates)
            {
                var folder = Path.GetDirectoryName(candidate) ?? "";
                var stem = FileStem(candidate);
                var folderStemKey = folder + "\0" + stem;
                if (!_byFolderAndStem.TryGetValue(folderStemKey, out var folderList))
                {
                    folderList = [];
                    _byFolderAndStem[folderStemKey] = folderList;
                }

                folderList.Add(candidate);

                if (!_byStem.TryGetValue(stem, out var stemList))
                {
                    stemList = [];
                    _byStem[stem] = stemList;
                }

                stemList.Add(candidate);
            }
        }

        /// <summary>Returns candidate paths matching both folder and file stem.</summary>
        /// <param name="folder">The directory path.</param>
        /// <param name="stem">The file stem.</param>
        /// <returns>Matching candidate paths.</returns>
        public List<string> ByFolderAndStem(string folder, string stem) =>
            _byFolderAndStem.TryGetValue(folder + "\0" + stem, out var list) ? list : Empty;

        /// <summary>Returns candidate paths matching the file stem.</summary>
        /// <param name="stem">The file stem.</param>
        /// <returns>Matching candidate paths.</returns>
        public List<string> ByStem(string stem) =>
            _byStem.TryGetValue(stem, out var list) ? list : Empty;

        /// <summary>Returns candidate paths declaring the given symbol name.</summary>
        /// <param name="typeName">The declared symbol name.</param>
        /// <returns>Matching candidate paths.</returns>
        public List<string> ByDeclaredType(string typeName)
        {
            if (string.IsNullOrWhiteSpace(typeName))
            {
                return Empty;
            }

            _byDeclaredType ??= BuildDeclaredTypeMap(_candidates);
            return _byDeclaredType.TryGetValue(typeName, out var list) ? list : Empty;
        }

        /// <summary>Builds the declared symbol map across all candidate files in parallel.</summary>
        /// <param name="candidates">The candidate suppressor paths.</param>
        /// <returns>Map from declared symbol name to candidate paths in deterministic order.</returns>
        static Dictionary<string, List<string>> BuildDeclaredTypeMap(IReadOnlyList<string> candidates)
        {
            var concurrent = new ConcurrentDictionary<string, ConcurrentBag<string>>(StringComparer.Ordinal);
            Parallel.ForEach(candidates, candidate =>
            {
                foreach (var declared in DeclaredTypesOf(candidate))
                {
                    concurrent.GetOrAdd(declared, static _ => []).Add(candidate);
                }
            });

            var map = new Dictionary<string, List<string>>(concurrent.Count, StringComparer.Ordinal);
            foreach (var pair in concurrent)
            {
                var list = pair.Value.ToList();
                list.Sort(StringComparer.Ordinal);
                map[pair.Key] = list;
            }

            return map;
        }
    }

    /// <summary>
    ///     The candidate that suppressed one freshly rendered file: a same-folder
    ///     file of the generated stem first, then any file of that stem, then a
    ///     file declaring the generated type name; unpaired candidates win when
    ///     one exists, and otherwise an already paired suppressor is reused so
    ///     one hand-written file may suppress several sibling generated files.
    /// </summary>
    /// <param name="generated">The freshly rendered generated file.</param>
    /// <param name="candidates">The pre-indexed candidate suppressor paths.</param>
    /// <param name="paired">The suppressor paths already paired with an earlier file.</param>
    /// <param name="recordedSuppressors">Suppressors recorded by target path during the normal build.</param>
    /// <returns>The best suppressor path, or null when no candidate matches.</returns>
    internal static string? BestSuppressor(
        SyncPlan.SyncedFile generated,
        CandidateIndex candidates,
        HashSet<string> paired,
        Dictionary<string, string> recordedSuppressors)
    {
        var folder = Path.GetDirectoryName(generated.AbsolutePath) ?? "";
        var stem = GeneratedStem(generated.AbsolutePath);
        var generatedModule = ModuleSegmentOf(generated.AbsolutePath);

        string? BestFrom(List<string> bucket, bool ignorePaired = false)
        {
            string? unpaired = null;
            foreach (var candidate in bucket)
            {
                if (string.Equals(candidate, generated.AbsolutePath, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (generatedModule is not null)
                {
                    var candidateModule = ModuleSegmentOf(candidate);
                    if (candidateModule is not null
                        && !string.Equals(generatedModule, candidateModule, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                }

                if (ignorePaired || !paired.Contains(candidate))
                {
                    unpaired ??= candidate;
                    if (string.Equals(Path.GetDirectoryName(candidate), folder, StringComparison.OrdinalIgnoreCase))
                    {
                        return candidate;
                    }
                }
            }

            return unpaired;
        }

        var matched = BestFrom(candidates.ByFolderAndStem(folder, stem))
            ?? BestFrom(candidates.ByStem(stem));

        if (matched is not null)
        {
            return matched;
        }

        string? recorded = null;
        if (recordedSuppressors.TryGetValue(generated.AbsolutePath, out var recordedFound)
            && File.Exists(recordedFound))
        {
            recorded = recordedFound;
        }

        if (recorded is not null && !paired.Contains(recorded))
        {
            return recorded;
        }

        var declared = BestFrom(candidates.ByDeclaredType(stem));

        if (declared is not null)
        {
            return declared;
        }

        // No unpaired candidate stands: reuse the already paired suppressor so
        // one hand-written file that suppresses several sibling generated
        // files pairs with each of them. Callers deduplicate by target and
        // suppressor pair, so reuse never reports the same pair twice.
        return BestFrom(candidates.ByFolderAndStem(folder, stem), ignorePaired: true)
            ?? BestFrom(candidates.ByStem(stem), ignorePaired: true)
            ?? recorded
            ?? BestFrom(candidates.ByDeclaredType(stem), ignorePaired: true);
    }

    /// <summary>The module directory segment directly under <c>Modules/</c>, or null when the path does not sit under a module folder.</summary>
    /// <param name="absolutePath">The absolute file path.</param>
    /// <returns>The module folder name, or null.</returns>
    static string? ModuleSegmentOf(string absolutePath)
    {
        var normalized = absolutePath.Replace('\\', '/');
        var marker = "/Modules/";
        var index = normalized.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
        {
            return null;
        }

        var start = index + marker.Length;
        var slash = normalized.IndexOf('/', start);
        return slash > start ? normalized[start..slash] : null;
    }

    /// <summary>The type stem a generated file renders: its file name without the generated infix and extension.</summary>
    /// <param name="absolutePath">The generated file path.</param>
    /// <returns>The stem, such as <c>ExampleCommand</c> for <c>ExampleCommand.generated.cs</c>.</returns>
    static string GeneratedStem(string absolutePath)
    {
        var name = Path.GetFileName(absolutePath);
        var generatedAt = name.IndexOf(".generated.", StringComparison.OrdinalIgnoreCase);
        if (generatedAt >= 0)
        {
            return name[..generatedAt];
        }

        var dot = name.LastIndexOf('.');
        return dot > 0 ? name[..dot] : name;
    }

    /// <summary>The type stem a hand-written file names: its file name without the extension.</summary>
    /// <param name="absolutePath">The hand-written file path.</param>
    /// <returns>The stem, such as <c>ExampleCommand</c> for <c>ExampleCommand.cs</c>.</returns>
    static string FileStem(string absolutePath)
    {
        var name = Path.GetFileName(absolutePath);
        var dot = name.LastIndexOf('.');
        return dot > 0 ? name[..dot] : name;
    }

    /// <summary>Parses a C# candidate file once per last-write timestamp and caches its root node.</summary>
    /// <param name="absolutePath">The C# source path.</param>
    /// <returns>The cached syntax root, or null when the file cannot be read.</returns>
    internal static SyntaxNode? CachedCSharpRootOf(string absolutePath)
    {
        try
        {
            var ticks = File.GetLastWriteTimeUtc(absolutePath).Ticks;
            return ParsedCSharpCache.GetOrAdd((absolutePath, ticks), static key =>
            {
                try
                {
                    var text = File.ReadAllText(key.Path);
                    return CSharpSyntaxTree.ParseText(text, path: key.Path).GetRoot();
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    return null;
                }
            });
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Extracts every declared type, function, or exported constant name from one hand-written source file.</summary>
    /// <param name="absolutePath">The hand-written file path.</param>
    /// <returns>The declared symbol names in the file.</returns>
    static List<string> DeclaredTypesOf(string absolutePath)
    {
        try
        {
            if (string.Equals(Path.GetExtension(absolutePath), ".cs", StringComparison.OrdinalIgnoreCase))
            {
                var root = CachedCSharpRootOf(absolutePath);
                if (root is null)
                {
                    return [];
                }

                var names = new List<string>();
                foreach (var declaration in root.DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
                {
                    if (declaration.Parent is BaseNamespaceDeclarationSyntax or CompilationUnitSyntax)
                    {
                        names.Add(declaration.Identifier.ValueText);
                    }
                }

                foreach (var declaration in root.DescendantNodes().OfType<DelegateDeclarationSyntax>())
                {
                    if (declaration.Parent is BaseNamespaceDeclarationSyntax or CompilationUnitSyntax)
                    {
                        names.Add(declaration.Identifier.ValueText);
                    }
                }

                return names;
            }

            var text = File.ReadAllText(absolutePath);
            var exported = new List<string>();
            foreach (Match match in ExportedSymbolRegex.Matches(text))
            {
                exported.Add(match.Groups[1].Value);
            }

            return exported;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>Matches TypeScript/JavaScript exported declarations in candidate files.</summary>
    static readonly Regex ExportedSymbolRegex = new(
        @"\bexport\s+(?:default\s+)?(?:abstract\s+)?(?:declare\s+)?(?:type|interface|class|function|const)\s+([A-Za-z0-9_$]+)\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    ///     Whether a candidate is a partial companion of the generated type: it
    ///     declares the type <c>partial</c>, so adoption preserves it instead of
    ///     deleting it as a suppressor.
    /// </summary>
    /// <param name="absolutePath">The hand-written file path.</param>
    /// <param name="typeName">The generated type name.</param>
    /// <returns>True when the file declares a partial type of that name.</returns>
    internal static bool IsPartialCompanion(string absolutePath, string typeName)
    {
        if (string.Equals(Path.GetExtension(absolutePath), ".cs", StringComparison.OrdinalIgnoreCase))
        {
            var root = CachedCSharpRootOf(absolutePath);
            return root is not null
                && root.DescendantNodes()
                    .OfType<TypeDeclarationSyntax>()
                    .Any(declaration =>
                        declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                        && string.Equals(declaration.Identifier.ValueText, typeName, StringComparison.Ordinal));
        }

        string text;
        try
        {
            text = File.ReadAllText(absolutePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        var words = WordsOf(text);
        for (var index = 0; index < words.Count; index++)
        {
            if (!string.Equals(words[index], "partial", StringComparison.Ordinal))
            {
                continue;
            }

            for (var look = index + 1; look < Math.Min(words.Count, index + 5); look++)
            {
                if (string.Equals(words[look], typeName, StringComparison.Ordinal))
                {
                    return true;
                }

                if (words[look] is not ("class" or "record" or "struct" or "interface"))
                {
                    break;
                }
            }
        }

        return false;
    }

    /// <summary>The trigger classifying why one candidate suppresses generation.</summary>
    /// <param name="absolutePath">The hand-written file path.</param>
    /// <param name="typeName">The generated type name.</param>
    /// <returns>One of file-name, method-decl, interface-impl or non-partial-type.</returns>
    static string TriggerOf(string absolutePath, string typeName)
    {
        if (string.Equals(FileStem(absolutePath), typeName, StringComparison.OrdinalIgnoreCase))
        {
            return "file-name";
        }

        try
        {
            var text = File.ReadAllText(absolutePath);
            if (text.Contains("partial", StringComparison.Ordinal))
            {
                return "method-decl";
            }

            return text.Contains(": I", StringComparison.Ordinal) || text.Contains(":I", StringComparison.Ordinal)
                ? "interface-impl"
                : "non-partial-type";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return "file-name";
        }
    }

    /// <summary>The word tokens of one source text, split on every non-identifier character.</summary>
    /// <param name="text">The source text.</param>
    /// <returns>The identifier words in order.</returns>
    static List<string> WordsOf(string text)
    {
        var words = new List<string>();
        var start = -1;
        for (var index = 0; index <= text.Length; index++)
        {
            var inside = index < text.Length && (char.IsLetterOrDigit(text[index]) || text[index] == '_');
            if (inside && start < 0)
            {
                start = index;
            }
            else if (!inside && start >= 0)
            {
                words.Add(text[start..index]);
                start = -1;
            }
        }

        return words;
    }

    /// <summary>Fills the module and record of one renderer audit entry from the scope and the rendered content when the entry leaves them empty.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="options">The scoped sync build options.</param>
    /// <param name="entry">The audit entry to enrich.</param>
    /// <param name="content">The rendered content of the entry target file, or null.</param>
    /// <returns>The enriched entry.</returns>
    static SyncPlan.SyncAuditEntry Enrich(ProjectModel model, SyncPlan.SyncBuildOptions options, SyncPlan.SyncAuditEntry entry, string? content)
    {
        var module = entry.Module.Length > 0 ? entry.Module : ModuleOf(options);
        var recordId = entry.RecordId.Length > 0 ? entry.RecordId : content is null ? "" : RecordIdOf(model, content);
        return entry with { Module = module, RecordId = recordId };
    }

    /// <summary>Whether one audit entry belongs to the record filter scope.</summary>
    /// <param name="filterRecord">The optional record identifier filter.</param>
    /// <param name="entry">The audit entry to test.</param>
    /// <param name="content">The rendered content of the entry target file, or null.</param>
    /// <returns>True when no filter is set or the entry matches it.</returns>
    static bool MatchesRecord(string? filterRecord, SyncPlan.SyncAuditEntry entry, string? content)
    {
        if (string.IsNullOrWhiteSpace(filterRecord))
        {
            return true;
        }

        if (string.Equals(entry.RecordId, filterRecord, StringComparison.OrdinalIgnoreCase)
            || (content?.Contains(filterRecord, StringComparison.OrdinalIgnoreCase) ?? false))
        {
            return true;
        }

        var stem = filterRecord[(filterRecord.LastIndexOf('.') + 1)..];
        return entry.TargetPath.Contains(SyncNaming.Pascal(stem), StringComparison.OrdinalIgnoreCase)
            || (entry.SuppressorPath?.Contains(SyncNaming.Pascal(stem), StringComparison.OrdinalIgnoreCase) ?? false);
    }

    /// <summary>The record identifier a rendered file names, longest first so a longer identifier wins over its prefix.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="content">The rendered file text.</param>
    /// <returns>The record identifier the content names, or an empty string.</returns>
    static string RecordIdOf(ProjectModel model, string content)
    {
        if (string.IsNullOrEmpty(content))
        {
            return "";
        }

        var known = RecordIdsCache.GetValue(model, static current =>
            new HashSet<string>(current.Records.Select(static record => record.Id), StringComparer.Ordinal));

        var best = "";
        foreach (Match match in RecordIdTokenRegex.Matches(content))
        {
            var candidate = match.Value;
            if (candidate.Length > best.Length && known.Contains(candidate))
            {
                best = candidate;
            }
        }

        return best;
    }

    /// <summary>The module name an audit entry carries: the scope filter when set, otherwise an empty string.</summary>
    /// <param name="options">The scoped sync build options.</param>
    /// <returns>The module name, or an empty string.</returns>
    static string ModuleOf(SyncPlan.SyncBuildOptions options) =>
        string.IsNullOrWhiteSpace(options.FilterModule) ? "" : options.FilterModule;

    /// <summary>The sync kind a rendered file belongs to: the scope filter, else the first configured target whose folder prefix holds the file.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="options">The scoped sync build options.</param>
    /// <param name="absolutePath">The rendered file path.</param>
    /// <returns>The sync kind name.</returns>
    static string KindOfFile(ProjectModel model, SyncPlan.SyncBuildOptions options, string absolutePath)
    {
        if (!string.IsNullOrWhiteSpace(options.FilterKind))
        {
            return options.FilterKind;
        }

        var relative = PathText.Relative(model.Config.Root, absolutePath);
        foreach (var target in EffectiveTargets(model))
        {
            var pattern = target.Path.Replace('\\', '/');
            var placeholderAt = pattern.IndexOf('{', StringComparison.Ordinal);
            var prefix = placeholderAt >= 0 ? pattern[..placeholderAt] : pattern;
            if (prefix.Length > 0 && relative.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return target.Kind;
            }
        }

        return "";
    }

    /// <summary>The target path pattern a shape-refused entry names: the first scoped target folder pattern, else the kind filter.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="options">The scoped sync build options.</param>
    /// <returns>The target path pattern.</returns>
    static string TargetPathOf(ProjectModel model, SyncPlan.SyncBuildOptions options)
    {
        foreach (var target in EffectiveTargets(model))
        {
            if (string.IsNullOrWhiteSpace(options.FilterKind)
                || string.Equals(target.Kind, options.FilterKind, StringComparison.OrdinalIgnoreCase))
            {
                return target.Path;
            }
        }

        return options.FilterKind ?? "";
    }

    /// <summary>
    ///     The unified diff between two texts with three lines of context per
    ///     hunk, or an empty string when the texts are equal. Line endings are
    ///     normalized to LF before the longest-common-subsequence comparison.
    /// </summary>
    /// <param name="oldText">The suppressor file text.</param>
    /// <param name="newText">The generated replacement text.</param>
    /// <param name="oldLabel">The label printed after <c>---</c>, such as <c>a/path/File.cs</c>.</param>
    /// <param name="newLabel">The label printed after <c>+++</c>, such as <c>b/path/File.generated.cs</c>.</param>
    /// <returns>The unified diff text with LF line endings, or an empty string.</returns>
    public static string UnifiedDiff(string oldText, string newText, string oldLabel, string newLabel)
    {
        var oldLines = LinesOf(oldText);
        var newLines = LinesOf(newText);
        var operations = Operations(oldLines, newLines);
        if (operations.All(operation => operation.Kind == ' '))
        {
            return "";
        }

        const int context = 3;
        var builder = new StringBuilder();
        builder.Append("--- ").Append(oldLabel).Append('\n');
        builder.Append("+++ ").Append(newLabel).Append('\n');

        var index = 0;
        while (index < operations.Count)
        {
            while (index < operations.Count && operations[index].Kind == ' ')
            {
                index++;
            }

            if (index >= operations.Count)
            {
                break;
            }

            var start = Math.Max(0, index - context);
            var lastChange = index;
            var scan = index;
            while (scan < operations.Count)
            {
                if (operations[scan].Kind != ' ')
                {
                    lastChange = scan;
                }
                else if (scan - lastChange > 2 * context)
                {
                    break;
                }

                scan++;
            }

            var end = Math.Min(operations.Count - 1, lastChange + context);
            var oldStart = operations[start].OldIndex;
            var newStart = operations[start].NewIndex;
            var oldCount = 0;
            var newCount = 0;
            for (var at = start; at <= end; at++)
            {
                if (operations[at].Kind is ' ' or '-')
                {
                    oldCount++;
                }

                if (operations[at].Kind is ' ' or '+')
                {
                    newCount++;
                }
            }

            builder.Append("@@ -")
                .Append(oldCount == 0 ? oldStart : oldStart + 1).Append(',').Append(oldCount)
                .Append(" +")
                .Append(newCount == 0 ? newStart : newStart + 1).Append(',').Append(newCount)
                .Append(" @@\n");
            for (var at = start; at <= end; at++)
            {
                var operation = operations[at];
                builder.Append(operation.Kind).Append(operation.Text).Append('\n');
            }

            index = end + 1;
        }

        return builder.ToString();
    }

    /// <summary>One line operation of a diff: an equal, deleted or inserted line with its positions.</summary>
    /// <param name="Kind">The marker: space for equal, minus for deleted, plus for inserted.</param>
    /// <param name="Text">The line text without its ending.</param>
    /// <param name="OldIndex">The zero-based old line index.</param>
    /// <param name="NewIndex">The zero-based new line index.</param>
    sealed record DiffOperation(char Kind, string Text, int OldIndex, int NewIndex);

    /// <summary>The lines of one text with LF endings, without a trailing empty line.</summary>
    /// <param name="text">The file text.</param>
    /// <returns>The lines in order.</returns>
    static List<string> LinesOf(string text)
    {
        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var lines = normalized.Split('\n').ToList();
        if (lines.Count > 0 && lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        return lines;
    }

    /// <summary>The equal, deleted and inserted operations turning the old lines into the new lines.</summary>
    /// <param name="oldLines">The old lines.</param>
    /// <param name="newLines">The new lines.</param>
    /// <returns>The operations in file order.</returns>
    static List<DiffOperation> Operations(List<string> oldLines, List<string> newLines)
    {
        var rows = oldLines.Count + 1;
        var columns = newLines.Count + 1;
        var lengths = new int[rows, columns];
        for (var row = oldLines.Count - 1; row >= 0; row--)
        {
            for (var column = newLines.Count - 1; column >= 0; column--)
            {
                lengths[row, column] = string.Equals(oldLines[row], newLines[column], StringComparison.Ordinal)
                    ? lengths[row + 1, column + 1] + 1
                    : Math.Max(lengths[row + 1, column], lengths[row, column + 1]);
            }
        }

        var operations = new List<DiffOperation>();
        int oldAt = 0, newAt = 0;
        while (oldAt < oldLines.Count && newAt < newLines.Count)
        {
            if (string.Equals(oldLines[oldAt], newLines[newAt], StringComparison.Ordinal))
            {
                operations.Add(new(' ', oldLines[oldAt], oldAt, newAt));
                oldAt++;
                newAt++;
            }
            else if (lengths[oldAt + 1, newAt] >= lengths[oldAt, newAt + 1])
            {
                operations.Add(new('-', oldLines[oldAt], oldAt, newAt));
                oldAt++;
            }
            else
            {
                operations.Add(new('+', newLines[newAt], oldAt, newAt));
                newAt++;
            }
        }

        while (oldAt < oldLines.Count)
        {
            operations.Add(new('-', oldLines[oldAt], oldAt, newAt));
            oldAt++;
        }

        while (newAt < newLines.Count)
        {
            operations.Add(new('+', newLines[newAt], oldAt, newAt));
            newAt++;
        }

        return operations;
    }

    /// <summary>
    ///     Classifies whether a hand-written suppressor stands in a sanctioned slot:
    ///     a preserved partial companion (aggregate root, module entry, scenario test) or a
    ///     declared <c>customHandler: true</c> use-case handler with a closed
    ///     <c>customHandlerReason</c>. Unauthorized suppressors fail Lock 2 (<c>sync --check</c>).
    /// </summary>
    /// <param name="pair">The verified suppressed pair.</param>
    /// <param name="model">The built project model.</param>
    /// <returns>True when the suppressor occupies a sanctioned slot; otherwise false.</returns>
    public static bool IsSanctionedSuppressor(SuppressedPair pair, ProjectModel model)
    {
        if (pair.PreservesSuppressor)
        {
            return true;
        }

        if (pair.Kind is "command-handlers" or "query-handlers"
            && pair.RecordId.Length > 0
            && model.ById.TryGetValue(pair.RecordId, out var useCase)
            && useCase.Flag(RecordFields.CustomHandler) == true)
        {
            return true;
        }

        return false;
    }
}
