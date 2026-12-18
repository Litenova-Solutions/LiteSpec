using System.Text;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     The audit, suppressed-diff and scoped-adopt support behind
///     <c>litespec sync --audit</c>, <c>--diff-suppressed</c> and <c>--adopt</c>:
///     it builds the scoped sync plan once normally and once with every candidate
///     hand-written file in the scoped folders held aside, pairs each newly
///     rendered file with the hand-written file that suppressed it, and adopts a
///     pair only by deleting that verified suppressor and writing the generated
///     replacement. A hand-written partial companion is never a verified
///     suppressor for deletion: adoption preserves it and skips its pair, so a
///     companion that adds behavior beside the generated type survives adoption.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class SyncAudit
{
    /// <summary>The suffix appended to a hand-written file while a discovery build holds it aside.</summary>
    const string HoldSuffix = ".litespec-adopt-hold";

    /// <summary>The file extensions a suppressor candidate may carry.</summary>
    static readonly HashSet<string> CandidateExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs", ".ts", ".tsx", ".js", ".mjs", ".svelte",
    };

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
    public sealed record AdoptResult(
        IReadOnlyList<string> Deleted,
        IReadOnlyList<string> Written,
        IReadOnlyList<string> Preserved,
        IReadOnlyList<string> Refusals);

    /// <summary>
    ///     Builds the audit report for the scoped options: the normal plan entries,
    ///     one suppressed entry per verified pair, one shape-refused entry per
    ///     scoped target error, and an unconfigured entry when the requested kind
    ///     has no configured target. Nothing is written.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="options">The scoped sync build options; an audit sink attached here is honored and enriched.</param>
    /// <returns>The audit report.</returns>
    public static AuditReport Build(ProjectModel model, SyncPlan.SyncBuildOptions options)
    {
        var sink = options.AuditSink ?? [];

        var normal = SyncPlan.Build(model, options with { AuditSink = sink, BypassSuppression = false });

        var contentByPath = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in normal.Files)
        {
            contentByPath[file.AbsolutePath] = file.Content;
        }

        var entries = new List<SyncPlan.SyncAuditEntry>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        void Add(SyncPlan.SyncAuditEntry entry)
        {
            var key = string.Join('\0', entry.Kind, entry.Module, entry.RecordId, entry.TargetPath, entry.Status, entry.SuppressorPath ?? "");
            if (seen.Add(key))
            {
                entries.Add(entry);
            }
        }

        foreach (var raw in sink)
        {
            var absolute = Path.GetFullPath(Path.Combine(model.Config.Root, raw.TargetPath.Replace('/', Path.DirectorySeparatorChar)));
            contentByPath.TryGetValue(absolute, out var content);
            var enriched = Enrich(model, options, raw, content);
            if (MatchesRecord(options.FilterRecord, enriched, content))
            {
                Add(enriched);
            }
        }

        foreach (var file in normal.Files)
        {
            var relative = PathText.Relative(model.Config.Root, file.AbsolutePath);
            var entry = new SyncPlan.SyncAuditEntry(
                KindOfFile(model, options, file.AbsolutePath),
                ModuleOf(options),
                RecordIdOf(model, file.Content),
                relative,
                "generated");
            if (!entries.Any(existing => string.Equals(existing.TargetPath, relative, StringComparison.Ordinal)
                && string.Equals(existing.Status, "generated", StringComparison.Ordinal))
                && MatchesRecord(options.FilterRecord, entry, file.Content))
            {
                Add(entry);
            }
        }

        var suppressed = DiscoverSuppressed(model, options, normal);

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

        foreach (var error in normal.Errors)
        {
            var entry = new SyncPlan.SyncAuditEntry(
                options.FilterKind ?? "",
                options.FilterModule ?? "",
                options.FilterRecord ?? "",
                TargetPathOf(model, options),
                "shape-refused",
                null,
                "shape-gate",
                error);
            Add(entry);
        }

        if (!string.IsNullOrWhiteSpace(options.FilterKind)
            && !model.Config.Sync.Any(target => string.Equals(target.Kind, options.FilterKind, StringComparison.OrdinalIgnoreCase)))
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
    ///     gone. Partial companions are preserved and their pairs skipped.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="options">The scoped sync build options naming the kind and module to adopt.</param>
    /// <param name="dryRun">Whether to list the exact files without deleting or writing anything.</param>
    /// <returns>The adoption outcome with consumer-relative paths.</returns>
    public static AdoptResult Adopt(ProjectModel model, SyncPlan.SyncBuildOptions options, bool dryRun)
    {
        var report = Build(model, options);

        var refusals = new List<string>();
        foreach (var entry in report.Entries.Where(entry => entry.Status == "shape-refused"))
        {
            refusals.Add(entry.Reason is { Length: > 0 } reason
                ? $"Refusing to adopt {entry.Kind} for module {entry.Module}: {reason}"
                : $"Refusing to adopt {entry.Kind} for module {entry.Module}: the target slice is shape-refused.");
        }

        foreach (var entry in report.Entries.Where(entry => entry.Status == "unconfigured"))
        {
            refusals.Add(entry.Reason is { Length: > 0 } reason
                ? $"Refusing to adopt: {reason}"
                : $"Refusing to adopt: no sync target of kind '{entry.Kind}' is configured.");
        }

        if (refusals.Count > 0)
        {
            return new AdoptResult([], [], [], refusals);
        }

        var adoptable = report.Suppressed.Where(pair => !pair.PreservesSuppressor).ToList();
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
                []);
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
                return new AdoptResult(deleted, [], preserved, refusals);
            }
        }

        var deletedSet = suppressors
            .Select(Path.GetFullPath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var final = SyncPlan.Build(model, options with { AuditSink = null, BypassSuppression = false, DeletedPaths = deletedSet });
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
                return new AdoptResult(deleted, written, preserved, refusals);
            }
        }

        return new AdoptResult(deleted, written, preserved, refusals);
    }

    /// <summary>
    ///     Discovers the suppressed pairs in scope without changing any file at
    ///     rest: every candidate hand-written file in the scoped folders is held
    ///     aside for one bypass build, each newly rendered file is paired with
    ///     the candidate that suppressed it, and a second build holding aside
    ///     only the deletable suppressors supplies the exact replacement text.
    ///     Every held file is restored before this method returns.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="options">The scoped sync build options.</param>
    /// <param name="normal">The normal scoped plan rendered with suppression in force.</param>
    /// <returns>The verified suppressed pairs in generated path order.</returns>
    static List<SuppressedPair> DiscoverSuppressed(ProjectModel model, SyncPlan.SyncBuildOptions options, SyncPlan.Plan normal)
    {
        var candidates = CandidateFiles(model, options, normal);
        if (candidates.Count == 0)
        {
            return [];
        }

        List<SyncPlan.SyncedFile> bypassFiles;
        var bypassSink = new List<SyncPlan.SyncAuditEntry>();
        try
        {
            using var hold = HoldScope.Hold(candidates);
            bypassFiles = SyncPlan.Build(model, options with
            {
                AuditSink = bypassSink,
                BypassSuppression = true,
            }).Files.ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return [];
        }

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
        foreach (var file in fresh)
        {
            var suppressor = BestSuppressor(file, candidates, pairedSuppressors);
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

        if (pairs.Count == 0)
        {
            return pairs;
        }

        var accurate = AccurateContents(model, options, pairs);
        return pairs
            .Select(pair => accurate.TryGetValue(pair.GeneratedPath, out var content)
                ? pair with { GeneratedContent = content }
                : pair)
            .OrderBy(pair => pair.GeneratedPath, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    ///     Rebuilds the scoped plan holding aside only the deletable suppressors,
    ///     so the replacement text matches what adoption writes once those files
    ///     are gone and every companion stands beside it. All held files return.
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
            using var hold = HoldScope.Hold(suppressors);
            foreach (var file in SyncPlan.Build(model, options with { AuditSink = null, BypassSuppression = true }).Files)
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
    static List<string> CandidateFiles(ProjectModel model, SyncPlan.SyncBuildOptions options, SyncPlan.Plan normal)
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
                        || file.EndsWith(HoldSuffix, StringComparison.OrdinalIgnoreCase)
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

    /// <summary>The folders a discovery build may hold candidate files from: the scoped targets' folders with the module placeholder resolved.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="options">The scoped sync build options.</param>
    /// <returns>The absolute candidate folders.</returns>
    static List<string> CandidateFolders(ProjectModel model, SyncPlan.SyncBuildOptions options)
    {
        var folders = new List<string>();
        foreach (var target in model.Config.Sync)
        {
            if (!string.IsNullOrWhiteSpace(options.FilterKind)
                && !string.Equals(target.Kind, options.FilterKind, StringComparison.OrdinalIgnoreCase))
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
    ///     Holds files aside by renaming each one next to itself with the hold
    ///     suffix, which no source scan matches, and restores every file on
    ///     dispose, including when the held build throws.
    /// </summary>
    sealed class HoldScope : IDisposable
    {
        /// <summary>The held moves, each original path with its held path.</summary>
        readonly List<(string Original, string Held)> moves = [];

        /// <summary>Initializes a new instance of the <see cref="HoldScope"/> class.</summary>
        /// <param name="moves">The held moves.</param>
        HoldScope(List<(string Original, string Held)> moves) => this.moves = moves;

        /// <summary>Holds every file aside and returns the scope that restores them.</summary>
        /// <param name="files">The absolute file paths to hold.</param>
        /// <returns>The hold scope; disposing it restores every file.</returns>
        public static HoldScope Hold(IReadOnlyList<string> files)
        {
            var moves = new List<(string Original, string Held)>();
            try
            {
                foreach (var file in files)
                {
                    var held = file + HoldSuffix;
                    var counter = 0;
                    while (File.Exists(held))
                    {
                        counter++;
                        held = file + HoldSuffix + counter;
                    }

                    File.Move(file, held);
                    moves.Add((file, held));
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                foreach (var (original, held) in moves)
                {
                    Restore(original, held);
                }

                throw;
            }

            return new HoldScope(moves);
        }

        /// <summary>Restores every held file to its original path.</summary>
        public void Dispose()
        {
            foreach (var (original, held) in moves)
            {
                Restore(original, held);
            }
        }

        /// <summary>Moves one held file back when its original path is still free.</summary>
        /// <param name="original">The original absolute path.</param>
        /// <param name="held">The held absolute path.</param>
        static void Restore(string original, string held)
        {
            try
            {
                if (File.Exists(held) && !File.Exists(original))
                {
                    File.Move(held, original);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                // A restore that fails leaves the held file beside its original
                // name with the hold suffix; the caller reports the failure.
            }
        }
    }

    /// <summary>
    ///     The candidate that suppressed one freshly rendered file: a same-folder
    ///     file of the generated stem first, then any file of that stem, then a
    ///     file declaring the generated type name; unpaired candidates win over
    ///     one suppressor shared by several generated files.
    /// </summary>
    /// <param name="generated">The freshly rendered generated file.</param>
    /// <param name="candidates">The candidate suppressor paths.</param>
    /// <param name="paired">The suppressor paths already paired with an earlier file.</param>
    /// <returns>The best suppressor path, or null when no candidate matches.</returns>
    static string? BestSuppressor(SyncPlan.SyncedFile generated, IReadOnlyList<string> candidates, HashSet<string> paired)
    {
        var folder = Path.GetDirectoryName(generated.AbsolutePath) ?? "";
        var stem = GeneratedStem(generated.AbsolutePath);

        string? Best(Func<string, bool> matches)
        {
            string? unpaired = null;
            foreach (var candidate in candidates)
            {
                if (string.Equals(candidate, generated.AbsolutePath, StringComparison.OrdinalIgnoreCase)
                    || !matches(candidate))
                {
                    continue;
                }

                if (!paired.Contains(candidate))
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

        return Best(candidate => string.Equals(Path.GetDirectoryName(candidate), folder, StringComparison.OrdinalIgnoreCase)
                && string.Equals(FileStem(candidate), stem, StringComparison.OrdinalIgnoreCase))
            ?? Best(candidate => string.Equals(FileStem(candidate), stem, StringComparison.OrdinalIgnoreCase))
            ?? Best(candidate => DeclaresType(candidate, stem));
    }

    /// <summary>The type stem a generated file renders: its file name without the generated infix and extension.</summary>
    /// <param name="absolutePath">The generated file path.</param>
    /// <returns>The stem, such as <c>BorrowCopyCommand</c> for <c>BorrowCopyCommand.generated.cs</c>.</returns>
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
    /// <returns>The stem, such as <c>BorrowCopyCommand</c> for <c>BorrowCopyCommand.cs</c>.</returns>
    static string FileStem(string absolutePath)
    {
        var name = Path.GetFileName(absolutePath);
        var dot = name.LastIndexOf('.');
        return dot > 0 ? name[..dot] : name;
    }

    /// <summary>Whether a hand-written file actually declares the named type.</summary>
    /// <param name="absolutePath">The hand-written file path.</param>
    /// <param name="typeName">The generated type name.</param>
    /// <returns>True when the file declares a matching type, function, or exported constant.</returns>
    static bool DeclaresType(string absolutePath, string typeName)
    {
        if (string.IsNullOrWhiteSpace(typeName))
        {
            return false;
        }

        try
        {
            var text = File.ReadAllText(absolutePath);

            if (string.Equals(Path.GetExtension(absolutePath), ".cs", StringComparison.OrdinalIgnoreCase))
            {
                var root = CSharpSyntaxTree.ParseText(text, path: absolutePath).GetRoot();
                return root.DescendantNodes()
                        .OfType<BaseTypeDeclarationSyntax>()
                        .Any(declaration => string.Equals(declaration.Identifier.ValueText, typeName, StringComparison.Ordinal))
                    || root.DescendantNodes()
                        .OfType<DelegateDeclarationSyntax>()
                        .Any(declaration => string.Equals(declaration.Identifier.ValueText, typeName, StringComparison.Ordinal));
            }

            return Regex.IsMatch(
                text,
                $@"\bexport\s+(?:default\s+)?(?:abstract\s+)?(?:declare\s+)?(?:type|interface|class|function|const)\s+{Regex.Escape(typeName)}\b",
                RegexOptions.CultureInvariant);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Whether a candidate is a partial companion of the generated type: it
    ///     declares the type <c>partial</c>, so adoption preserves it instead of
    ///     deleting it as a suppressor.
    /// </summary>
    /// <param name="absolutePath">The hand-written file path.</param>
    /// <param name="typeName">The generated type name.</param>
    /// <returns>True when the file declares a partial type of that name.</returns>
    static bool IsPartialCompanion(string absolutePath, string typeName)
    {
        string text;
        try
        {
            text = File.ReadAllText(absolutePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        if (string.Equals(Path.GetExtension(absolutePath), ".cs", StringComparison.OrdinalIgnoreCase))
        {
            var root = CSharpSyntaxTree.ParseText(text, path: absolutePath).GetRoot();
            return root.DescendantNodes()
                .OfType<TypeDeclarationSyntax>()
                .Any(declaration =>
                    declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                    && string.Equals(declaration.Identifier.ValueText, typeName, StringComparison.Ordinal));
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
        foreach (var record in model.Records.OrderByDescending(record => record.Id.Length))
        {
            if (content.Contains(record.Id, StringComparison.Ordinal))
            {
                return record.Id;
            }
        }

        return "";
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
        foreach (var target in model.Config.Sync)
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
        foreach (var target in model.Config.Sync)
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
}
