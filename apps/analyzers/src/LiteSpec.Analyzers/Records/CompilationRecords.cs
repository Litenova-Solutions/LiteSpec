using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.Records;

/// <summary>
///     The consumer's records for one compilation: the project settings and the
///     record index built from the record files. Loads from the project file and
///     the record files found among the additional files, and stays silent
///     (returns null) when no project file is in reach, when it does not read
///     through <see cref="ProjectPaths" />, or when no record page sits under its
///     docs roots; the CLI owns those configuration errors. Results are cached under
///     a key of file paths and content checksums, and each analyzer options instance
///     loads them once, so every analyzer of one compilation shares the load and a
///     keystroke in C# does not reparse record files. Only the project file and the record files under its
///     docs roots are read, and their texts are materialized only on a cache miss.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
public sealed class CompilationRecords
{
    /// <summary>The most entries the shared records cache holds before it clears.</summary>
    private const int MaxCacheEntries = 128;

    /// <summary>Guards the shared records cache against concurrent access.</summary>
    private static readonly object CacheLock = new object();
    /// <summary>Holds the cache used by the containing code.</summary>
    private static readonly Dictionary<string, CompilationRecords?> Cache =
        new Dictionary<string, CompilationRecords?>(StringComparer.Ordinal);

    /// <summary>Holds the checksum each source text produced, so every load reuses it instead of copying and encoding the bytes again.</summary>
    private static readonly ConditionalWeakTable<SourceText, string> Checksums =
        new ConditionalWeakTable<SourceText, string>();

    /// <summary>Holds the records each analyzer options instance loaded, so the analyzers of one compilation load them once.</summary>
    private static readonly ConditionalWeakTable<AnalyzerOptions, OptionsLoad> OptionsLoads =
        new ConditionalWeakTable<AnalyzerOptions, OptionsLoad>();

    /// <summary>Holds the use case by home collected for this operation, keyed or ordered as the type states.</summary>
    private readonly Dictionary<string, string> useCaseByHome;
    /// <summary>Initializes a new instance of the <see cref="CompilationRecords"/> class.</summary>
    /// <param name="settings">The project settings parsed from the project file.</param>
    /// <param name="index">The record index that resolves identifiers to records.</param>
    /// <param name="root">The syntax root of the tree being searched.</param>
    /// <param name="projectFile">The project file path, as the host reported it.</param>
    private CompilationRecords(ProjectSettings settings, RecordIndex index, string root, string projectFile)
    {
        Settings = settings;
        Index = index;
        Root = root;
        ProjectFile = projectFile;
        useCaseByHome = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var record in index.Records)
        {
            if (record.Type == "use-case"
                && Identifiers.TrySplit(record.Id, out _, out _, out var name)
                && name.Length > 0
                && !useCaseByHome.ContainsKey(name))
            {
                useCaseByHome.Add(name, record.Id);
            }
        }
    }

    /// <summary>Gets the check settings from the project file: the mark style.</summary>
    public ProjectSettings Settings { get; }

    /// <summary>Gets the records read from the pages under the docs roots.</summary>
    public RecordIndex Index { get; }

    /// <summary>Gets the project directory holding the project file.</summary>
    public string Root { get; }

    /// <summary>Gets the project file path, as the host reported it.</summary>
    public string ProjectFile { get; }

    /// <summary>
    ///     Loads the records from an analyzer's additional files: the project file
    ///     plus every record file. The host creates one options instance per
    ///     compilation, so the first analyzer to load fills the instance's entry
    ///     and every later analyzer returns it without reading a file again.
    ///     Returns null when the rules must stay silent.
    /// </summary>
    /// <param name="options">The analyzer options carrying the additional files.</param>
    /// <param name="cancellationToken">The analysis cancellation token.</param>
    /// <returns>The records, or null when the rules stay silent.</returns>
    internal static CompilationRecords? Load(AnalyzerOptions options, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var load = OptionsLoads.GetValue(options, static _ => new OptionsLoad());

        lock (load)
        {
            if (load.Completed)
            {
                return load.Records;
            }

            var pending = new List<PendingFile>(options.AdditionalFiles.Length);

            foreach (var file in options.AdditionalFiles)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (ProjectPaths.IsProjectFile(file.Path) || RecordFiles.IsRecordFile(file.Path))
                {
                    pending.Add(new PendingFile(file.Path, file.GetText(cancellationToken), null));
                }
                else
                {
                    pending.Add(new PendingFile(file.Path, null, null));
                }
            }

            load.Records = LoadCore(pending);
            load.Completed = true;
            return load.Records;
        }
    }

    /// <summary>
    ///     Loads the records from file paths and texts, consulting the checksum
    ///     cache first. Returns null when the rules must stay silent: no project
    ///     file, a project file that does not read, or no record page under the
    ///     docs roots.
    /// </summary>
    /// <param name="files">The additional files: the project file plus every record file.</param>
    /// <returns>The records, or null when the rules stay silent.</returns>
    public static CompilationRecords? Load(IReadOnlyList<RecordFile> files)
    {
        var pending = new List<PendingFile>(files.Count);

        foreach (var file in files)
        {
            pending.Add(new PendingFile(file.Path, null, file.Text));
        }

        return LoadCore(pending);
    }

    /// <summary>
    ///     Whether a live waiver covers the finding, as
    ///     <see cref="LiteSpec.Model.Suppression.Partition" /> decides for the CLI.
    ///     A waiver is live when it is present and unexpired, or lasting.
    /// </summary>
    /// <param name="finding">The finding to test.</param>
    /// <returns>True when the finding is known and stays silent.</returns>
    public bool IsKnown(Finding finding)
    {
        var (_, known) = LiteSpec.Model.Suppression.Partition(
            [finding], Index.Records, Root, DateTime.UtcNow.Date, UseCaseOfHome);

        return known.Count > 0;
    }

    /// <summary>The id of the use case a home names, or null when none holds it.</summary>
    /// <param name="home">The home part of a result or scenario id.</param>
    /// <returns>The holding use case id, or null when none applies.</returns>
    public string? UseCaseOfHome(string home) =>
        useCaseByHome.TryGetValue(home, out var id) ? id : null;

    /// <summary>Returns the records read from the project file and the record files, or null when none applies.</summary>
    /// <param name="files">The additional files: the project file plus every record file.</param>
    /// <returns>The records, or null when the project file does not read or no record page sits under its roots.</returns>
    private static CompilationRecords? LoadUncached(IReadOnlyList<RecordFile> files)
    {
        var project = ProjectFileOf(files);

        if (project is null || !ProjectPaths.TryRead(project.Path, project.Text, out var paths, out _) || paths is null)
        {
            return null;
        }

        var records = new List<IRecordFields>();

        foreach (var file in files)
        {
            if (RecordFiles.IsRecordFile(file.Path) && UnderRoots(file.Path, paths.DocsRoots))
            {
                records.AddRange(RecordFiles.Read(file.Path, file.Text));
            }
        }

        if (records.Count == 0)
        {
            return null;
        }

        return new CompilationRecords(paths.Settings, new RecordIndex(records), paths.RepositoryRoot, project.Path);
    }

    /// <summary>Returns the project file among the files, the first by path when several hold one.</summary>
    /// <param name="files">The additional files: the project file plus every record file.</param>
    /// <returns>The project file, or null when none applies.</returns>
    private static RecordFile? ProjectFileOf(IReadOnlyList<RecordFile> files)
    {
        RecordFile? found = null;

        foreach (var file in files)
        {
            if (ProjectPaths.IsProjectFile(file.Path)
                && (found is null || string.Compare(file.Path, found.Path, StringComparison.Ordinal) < 0))
            {
                found = file;
            }
        }

        return found;
    }

    /// <summary>Loads the records from the pending files through the shared checksum cache.</summary>
    /// <param name="pending">The additional files with the texts read so far.</param>
    /// <returns>The records, or null when the rules stay silent.</returns>
    private static CompilationRecords? LoadCore(List<PendingFile> pending)
    {
        var project = ProjectEntryOf(pending);

        if (project is null)
        {
            return CachedSilent(SilentKey(pending));
        }

        if (MaterializedText(project) is not string projectText
            || !ProjectPaths.TryRead(project.Path, projectText, out var paths, out _)
            || paths is null)
        {
            return CachedSilent(UnreadableKey(pending, project));
        }

        var key = RecordsKey(pending, project, paths);

        lock (CacheLock)
        {
            if (Cache.TryGetValue(key, out var cached))
            {
                return cached;
            }
        }

        var files = new List<RecordFile>(pending.Count);

        foreach (var entry in pending)
        {
            if (MaterializedText(entry) is string text)
            {
                files.Add(new RecordFile(entry.Path, text));
            }
        }

        var records = LoadUncached(files);

        lock (CacheLock)
        {
            if (Cache.Count > MaxCacheEntries)
            {
                Cache.Clear();
            }

            Cache[key] = records;
        }

        return records;
    }

    /// <summary>Returns the project file among the pending files, the first by path when several hold one.</summary>
    /// <param name="pending">The additional files with the texts read so far.</param>
    /// <returns>The project file entry, or null when none has text.</returns>
    private static PendingFile? ProjectEntryOf(List<PendingFile> pending)
    {
        PendingFile? found = null;

        foreach (var entry in pending)
        {
            if (entry.HasText && ProjectPaths.IsProjectFile(entry.Path)
                && (found is null || string.Compare(entry.Path, found.Path, StringComparison.Ordinal) < 0))
            {
                found = entry;
            }
        }

        return found;
    }

    /// <summary>Returns the text of the pending file, materializing a source text on first use.</summary>
    /// <param name="entry">The additional file with the text read so far.</param>
    /// <returns>The file text, or null when the host provided none.</returns>
    private static string? MaterializedText(PendingFile entry)
    {
        if (entry.Text is not null)
        {
            return entry.Text;
        }

        if (entry.Source is null)
        {
            return null;
        }

        entry.Text = entry.Source.ToString();
        return entry.Text;
    }

    /// <summary>Returns the checksum of the pending file's text, or null when the host provided none.</summary>
    /// <param name="entry">The additional file with the text read so far.</param>
    /// <returns>The checksum of as text, or null when none applies.</returns>
    private static string? ChecksumOf(PendingFile entry)
    {
        if (entry.Source is not null)
        {
            return Checksums.GetValue(
                entry.Source,
                static source => Convert.ToBase64String(source.GetChecksum().ToArray()));
        }

        if (entry.Text is not null)
        {
            using var hash = SHA256.Create();
            return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(entry.Text)));
        }

        return null;
    }

    /// <summary>Returns the cache key for files with no project file text: every path, since no text decides the null result.</summary>
    /// <param name="pending">The additional files with the texts read so far.</param>
    /// <returns>The key as text.</returns>
    private static string SilentKey(List<PendingFile> pending)
    {
        var builder = new StringBuilder("silent");

        foreach (var path in SortedPaths(pending))
        {
            builder.Append('\0');
            builder.Append(path);
        }

        return builder.ToString();
    }

    /// <summary>Returns the cache key for a project file that does not read: every path plus the project checksum.</summary>
    /// <param name="pending">The additional files with the texts read so far.</param>
    /// <param name="project">The project file entry the key covers.</param>
    /// <returns>The key as text.</returns>
    private static string UnreadableKey(List<PendingFile> pending, PendingFile project)
    {
        var builder = new StringBuilder("unreadable");

        foreach (var path in SortedPaths(pending))
        {
            builder.Append('\0');
            builder.Append(path);
        }

        builder.Append('\0');
        builder.Append(project.Path);
        builder.Append('\0');
        builder.Append(ChecksumOf(project));
        return builder.ToString();
    }

    /// <summary>Returns the cache key for the project file and every record file under its docs roots.</summary>
    /// <param name="pending">The additional files with the texts read so far.</param>
    /// <param name="project">The project file entry the key covers.</param>
    /// <param name="paths">The parsed project paths bounding the record files.</param>
    /// <returns>The key as text.</returns>
    private static string RecordsKey(List<PendingFile> pending, PendingFile project, ProjectPaths paths)
    {
        var builder = new StringBuilder("records");

        foreach (var path in SortedPaths(pending))
        {
            builder.Append('\0');
            builder.Append(path);
        }

        builder.Append('\0');
        builder.Append(project.Path);
        builder.Append('\0');
        builder.Append(ChecksumOf(project));

        var candidates = new List<PendingFile>();

        foreach (var entry in pending)
        {
            if (RecordFiles.IsRecordFile(entry.Path) && UnderRoots(entry.Path, paths.DocsRoots))
            {
                candidates.Add(entry);
            }
        }

        candidates.Sort(static (left, right) => string.Compare(left.Path, right.Path, StringComparison.Ordinal));

        foreach (var candidate in candidates)
        {
            builder.Append('\0');
            builder.Append(candidate.Path);
            builder.Append('\0');
            builder.Append(ChecksumOf(candidate) ?? "-");
        }

        return builder.ToString();
    }

    /// <summary>Returns every pending path in path order.</summary>
    /// <param name="pending">The additional files with the texts read so far.</param>
    /// <returns>The paths, in the order this method builds them.</returns>
    private static List<string> SortedPaths(List<PendingFile> pending)
    {
        var paths = new List<string>(pending.Count);

        foreach (var entry in pending)
        {
            paths.Add(entry.Path);
        }

        paths.Sort(StringComparer.Ordinal);
        return paths;
    }

    /// <summary>Returns the cached silent result for the key, caching null on first use.</summary>
    /// <param name="key">The cache key of files the rules stay silent for.</param>
    /// <returns>The null the rules stay silent with.</returns>
    private static CompilationRecords? CachedSilent(string key)
    {
        lock (CacheLock)
        {
            if (Cache.TryGetValue(key, out var cached))
            {
                return cached;
            }

            if (Cache.Count > MaxCacheEntries)
            {
                Cache.Clear();
            }

            Cache[key] = null;
        }

        return null;
    }

    /// <summary>Returns true when the under-roots condition holds; otherwise false.</summary>
    /// <param name="path">The file path as the host reports it.</param>
    /// <param name="roots">The docs roots that bound the search, as absolute or project-relative paths.</param>
    /// <returns>True when the under-roots condition holds; otherwise false.</returns>
    private static bool UnderRoots(string path, IReadOnlyList<string> roots)
    {
        var candidate = path.Replace('\\', '/');

        foreach (var root in roots)
        {
            var prefix = root.TrimEnd('/') + "/";

            if (candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>One additional file with the text read so far: a source text from the host, or a string already in hand.</summary>
    private sealed class PendingFile
    {
        /// <summary>Initializes a new instance of the <see cref="PendingFile"/> class.Creates a pending file.</summary>
        /// <param name="path">The file path, as the host reports it.</param>
        /// <param name="source">The file text, as the host reports it, or null when the file needs no text.</param>
        /// <param name="text">The file text already in hand, or null when the file needs no text.</param>
        public PendingFile(string path, SourceText? source, string? text)
        {
            Path = path;
            Source = source;
            Text = text;
        }

        /// <summary>Gets the file path, as the host reports it.</summary>
        public string Path { get; }

        /// <summary>Gets the file text, as the host reports it, or null when the file needs no text.</summary>
        public SourceText? Source { get; }

        /// <summary>Gets or sets the file text already in hand, or null when the file needs no text.</summary>
        public string? Text { get; set; }

        /// <summary>Gets a value indicating whether the file has text to read.</summary>
        public bool HasText => Source is not null || Text is not null;
    }

    /// <summary>One load of the records for an analyzer options instance, held by the options until the host drops it.</summary>
    private sealed class OptionsLoad
    {
        /// <summary>Gets or sets a value indicating whether the load completed.</summary>
        public bool Completed { get; set; }

        /// <summary>Gets or sets the records the load produced, or null when the rules stay silent.</summary>
        public CompilationRecords? Records { get; set; }
    }
}
