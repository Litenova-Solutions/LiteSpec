using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Cli.Model.Readers.Dotnet.Backend;

/// <summary>The parse cache of one backend read: every file parsed once, in parallel.</summary>
/// <follows>litespec/core/model#mark-every-check-with-its-level</follows>
static class SyntaxTreeCache
{
    /// <summary>The trees parsed for one configuration, shared by every check of that configuration.</summary>
    private static readonly ConditionalWeakTable<ConsumerConfig, ConcurrentDictionary<string, CachedEntry>> ConfigTrees = new();

    /// <summary>Every tree parsed in this process by file path, with the content hash and stamp of the file text it was parsed from, so a check that holds only a path finds the backend parse.</summary>
    private static readonly ConcurrentDictionary<string, CachedEntry> RegisteredTrees = new(StringComparer.Ordinal);

    /// <summary>
    ///     Parses every file once, in parallel, into a cache from file path to
    ///     syntax tree. A file that cannot be read or parsed is left out and
    ///     reported as one <c>reader-missing</c> problem naming the file.
    /// </summary>
    /// <param name="files">The files to parse.</param>
    /// <param name="onParsed">Invoked with each file after it parses, or null for no callback.</param>
    /// <returns>The parsed syntax trees by file path and the reader problems.</returns>
    public static (IReadOnlyDictionary<string, SyntaxTree> Trees, List<Finding> Problems) Parse(
        IReadOnlyList<string> files, Action<string>? onParsed)
    {
        var (trees, _, problems) = ParseCore(files, onParsed, buildSummaries: false, config: null);

        return (trees, problems);
    }

    /// <summary>
    ///     Parses every file once, in parallel, into a cache from file path to
    ///     syntax tree and to the file summary one walk of the tree collects, so
    ///     the pre-passes and the per-file read share that one walk. A file that
    ///     cannot be read or parsed is left out and reported as one
    ///     <c>reader-missing</c> problem naming the file.
    /// </summary>
    /// <param name="files">The files to parse.</param>
    /// <param name="onParsed">Invoked with each file after it parses, or null for no callback.</param>
    /// <returns>The parsed syntax trees and summaries by file path and the reader problems.</returns>
    public static (IReadOnlyDictionary<string, SyntaxTree> Trees, IReadOnlyDictionary<string, FileSummary> Summaries, List<Finding> Problems) ParseWithSummaries(
        IReadOnlyList<string> files, Action<string>? onParsed) =>
        ParseCore(files, onParsed, buildSummaries: true, config: null);

    /// <summary>
    ///     Parses every file once, in parallel, into a cache from file path to
    ///     syntax tree and to the file summary one walk of the tree collects,
    ///     reusing the tree and summary already parsed for the configuration or
    ///     in this process when the file text still hashes to the cached content
    ///     hash, so an unchanged file is not re-parsed on a warm run.
    /// </summary>
    /// <param name="config">The consumer configuration the trees are shared with.</param>
    /// <param name="files">The files to parse.</param>
    /// <param name="onParsed">Invoked with each file after it parses, or null for no callback.</param>
    /// <returns>The parsed syntax trees and summaries by file path and the reader problems.</returns>
    public static (IReadOnlyDictionary<string, SyntaxTree> Trees, IReadOnlyDictionary<string, FileSummary> Summaries, List<Finding> Problems) ParseWithSummaries(
        ConsumerConfig config, IReadOnlyList<string> files, Action<string>? onParsed) =>
        ParseCore(files, onParsed, buildSummaries: true, config);

    /// <summary>Parses every file once, in parallel, collecting a summary per file when the caller shares it.</summary>
    /// <param name="files">The files to parse.</param>
    /// <param name="onParsed">Invoked with each file after it parses, or null for no callback.</param>
    /// <param name="buildSummaries">Whether each parsed file also builds its summary.</param>
    /// <param name="config">The consumer configuration the trees are shared with, or null for the process-wide index only.</param>
    /// <returns>The parsed syntax trees and summaries by file path and the reader problems.</returns>
    private static (IReadOnlyDictionary<string, SyntaxTree> Trees, IReadOnlyDictionary<string, FileSummary> Summaries, List<Finding> Problems) ParseCore(
        IReadOnlyList<string> files, Action<string>? onParsed, bool buildSummaries, ConsumerConfig? config)
    {
        var parsedTrees = new SyntaxTree?[files.Count];
        var parsedSummaries = buildSummaries ? new FileSummary?[files.Count] : null;
        var problems = new List<Finding>();
        var gate = new object();
        var parseOptions = new CSharpParseOptions(LanguageVersion.Preview);

        System.Threading.Tasks.Parallel.For(
            0,
            files.Count,
            () => new List<Finding>(),
            (index, _, local) =>
            {
                var file = files[index];
                SyntaxTree tree;
                string text;
                byte[] contentHash;
                CachedEntry? cached;

                try
                {
                    text = SourceTree.Read(file);
                    contentHash = ContentHashOf(text);

                    // The content hash decides reuse, not the stamp alone: an unchanged
                    // file is not re-parsed on a warm run even when only its write time
                    // moved, and a same-length edit that kept its write time still
                    // hashes differently and is re-parsed below.
                    cached = FindEntry(config, file, contentHash);
                    tree = cached?.Tree ?? CSharpSyntaxTree.ParseText(text, parseOptions, file);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    local.Add(new Finding(
                        "reader-missing",
                        $"Backend source file '{file}' could not be read: {exception.Message}",
                        file,
                        1,
                        null)
                    {
                        Reader = Finding.RoslynReader,
                        ReaderIsQualified = true,
                    });

                    return local;
                }

                // The root flag says in O(1) whether the tree holds any diagnostic, so a
                // cleanly parsed file never enumerates its diagnostics.
                var root = (CompilationUnitSyntax)tree.GetRoot();
                var parseError = root.ContainsDiagnostics
                    ? tree.GetDiagnostics().FirstOrDefault(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                    : null;

                if (parseError is not null)
                {
                    local.Add(new Finding(
                        "reader-missing",
                        $"Backend source file '{file}' could not be parsed: {parseError.GetMessage(CultureInfo.InvariantCulture)}",
                        file,
                        1,
                        null)
                    {
                        Reader = Finding.RoslynReader,
                        ReaderIsQualified = true,
                    });

                    return local;
                }

                parsedTrees[index] = tree;

                FileSummary? summary = null;

                if (parsedSummaries is not null)
                {
                    summary = cached?.Summary is { } heldSummary && ReferenceEquals(heldSummary.Tree, tree)
                        ? heldSummary
                        : BuildSummary(tree, text, root);
                    parsedSummaries[index] = summary;
                }

                var entry = cached ?? new CachedEntry(tree, contentHash, summary, StampOf(file));
                entry.Summary ??= summary;
                entry.Stamp = StampOf(file);
                RegisteredTrees[file] = entry;

                if (config is not null)
                {
                    HeldTrees(config)[file] = entry;
                }

                onParsed?.Invoke(file);

                return local;
            },
            local =>
            {
                if (local.Count == 0)
                {
                    return;
                }

                lock (gate)
                {
                    problems.AddRange(local);
                }
            });

        var trees = new Dictionary<string, SyntaxTree>(files.Count, StringComparer.Ordinal);
        var summaries = new Dictionary<string, FileSummary>(buildSummaries ? files.Count : 0, StringComparer.Ordinal);

        for (var index = 0; index < files.Count; index++)
        {
            if (parsedTrees[index] is { } tree)
            {
                trees[files[index]] = tree;

                if (parsedSummaries is not null && parsedSummaries[index] is { } summary)
                {
                    summaries[files[index]] = summary;
                }
            }
        }

        return (trees, summaries, problems);
    }

    /// <summary>
    ///     Builds the summary of one parsed file in one walk of its root: every
    ///     type and method declaration in document order, the constant candidates
    ///     and the constant string fields the refusal reads need, and whether the
    ///     file text holds a string literal, a comment, or the word Repository,
    ///     so a pass that needs none of those skips its walk of the file.
    /// </summary>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="text">The file text the tree was parsed from.</param>
    /// <param name="root">The root of the tree.</param>
    /// <returns>The summary of the file.</returns>
    internal static FileSummary BuildSummary(SyntaxTree tree, string text, CompilationUnitSyntax root)
    {
        var baseTypes = new List<BaseTypeDeclarationSyntax>();
        var typeDeclarations = new List<TypeDeclarationSyntax>();
        var typesBySpan = new Dictionary<TextSpan, TypeDeclarationSyntax>();
        var methodsBySpan = new Dictionary<TextSpan, MethodDeclarationSyntax>();
        var constantCandidates = new List<ExpressionSyntax>();
        var constFields = new List<(string Key, ExpressionSyntax Value, string Type)>();

        foreach (var node in root.DescendantNodes())
        {
            switch (node)
            {
                case BaseTypeDeclarationSyntax baseType:
                    baseTypes.Add(baseType);

                    if (baseType is TypeDeclarationSyntax declared)
                    {
                        typeDeclarations.Add(declared);

                        // A C# 14 extension block is a type declaration with no name, so it has no identifier to key on.
                        if (!declared.Identifier.IsMissing && declared.Identifier.Span.Length > 0)
                        {
                            typesBySpan[declared.Identifier.Span] = declared;
                        }
                    }

                    break;
                case MethodDeclarationSyntax method:
                    methodsBySpan[method.Identifier.Span] = method;
                    break;
                case FieldDeclarationSyntax field:
                    if (field.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.ConstKeyword))
                        && ConstRefusalCodes.IsStringType(field.Declaration.Type)
                        && field.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault()?.Identifier.ValueText is { Length: > 0 } constType)
                    {
                        foreach (var variable in field.Declaration.Variables)
                        {
                            if (variable.Initializer?.Value is { } value && variable.Identifier.ValueText.Length > 0)
                            {
                                constFields.Add((constType + "." + variable.Identifier.ValueText, value, constType));
                            }
                        }
                    }

                    break;
            }

            if (node is MemberAccessExpressionSyntax access && access.Parent is not MemberAccessExpressionSyntax)
            {
                constantCandidates.Add(access);
            }
            else if (node is IdentifierNameSyntax identifier && identifier.Parent is not MemberAccessExpressionSyntax)
            {
                constantCandidates.Add(identifier);
            }
        }

        return new FileSummary
        {
            Tree = tree,
            Root = root,
            BaseTypes = baseTypes,
            TypeDeclarations = typeDeclarations,
            TypesBySpan = typesBySpan,
            MethodsBySpan = methodsBySpan,
            ConstantCandidates = constantCandidates,
            ConstFields = constFields,
            HasStringLiteral = text.Contains('"'),
            HasComment = text.Contains("//", StringComparison.Ordinal) || text.Contains("/*", StringComparison.Ordinal),
            HasRepository = text.Contains("Repository", StringComparison.Ordinal),
        };
    }

    /// <summary>Records parsed trees for one configuration and in the process-wide index, so later checks of that configuration and checks that hold only a path reuse them.</summary>
    /// <param name="config">The consumer configuration the trees were parsed for.</param>
    /// <param name="trees">The parsed syntax trees by file path.</param>
    public static void RecordForConfig(ConsumerConfig config, IReadOnlyDictionary<string, SyntaxTree> trees)
    {
        var held = HeldTrees(config);

        foreach (var (file, tree) in trees)
        {
            held[file] = EntryFor(file, tree);
        }
    }

    /// <summary>Records one parsed tree for its configuration and in the process-wide index.</summary>
    /// <param name="config">The consumer configuration the tree was parsed for.</param>
    /// <param name="file">The absolute path of the file the tree was parsed from.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    internal static void Record(ConsumerConfig config, string file, SyntaxTree tree)
    {
        HeldTrees(config)[file] = EntryFor(file, tree);
    }

    /// <summary>The parsed tree of one file in one model: the backend parse in <see cref="ProjectModel.SourceTrees" /> when it holds the file, else the tree parsed for the model's configuration, else a fresh parse that is recorded for both.</summary>
    /// <param name="model">The loaded project model that holds the backend trees.</param>
    /// <param name="path">The absolute path of the file.</param>
    /// <returns>The parsed tree, or null when the file cannot be read.</returns>
    public static SyntaxTree? GetOrParse(ProjectModel model, string path)
    {
        model.SourceTrees.TryGetValue(path, out var modelTree);

        return GetOrParseFresh(model.Config, path, modelTree);
    }

    /// <summary>The parsed tree of one file for one configuration: the tree already parsed for the configuration or in this process when the file still holds that text, else a fresh parse that is recorded for both.</summary>
    /// <param name="config">The consumer configuration the tree is shared with.</param>
    /// <param name="path">The absolute path of the file.</param>
    /// <returns>The parsed tree, or null when the file cannot be read.</returns>
    public static SyntaxTree? GetOrParse(ConsumerConfig config, string path) =>
        GetOrParseFresh(config, path, modelTree: null);

    /// <summary>The parsed tree of one file: the tree already parsed in this process when the file still holds that text, else a fresh parse that is recorded.</summary>
    /// <param name="path">The absolute path of the file.</param>
    /// <returns>The parsed tree, or null when the file cannot be read.</returns>
    public static SyntaxTree? GetOrParse(string path) =>
        GetOrParseFresh(config: null, path, modelTree: null);

    /// <summary>Whether a tree of the file was already parsed for one configuration or in this process and the file still holds that text, checked by content hash, without parsing the file.</summary>
    /// <param name="config">The consumer configuration the tree may have been parsed for.</param>
    /// <param name="path">The absolute path of the file.</param>
    /// <param name="tree">The parsed tree when one is held.</param>
    /// <returns>True when a parsed tree of the current file text is held.</returns>
    public static bool TryGetCached(ConsumerConfig config, string path, out SyntaxTree? tree)
    {
        tree = null;

        if (!TryReadText(path, out var text))
        {
            return false;
        }

        var entry = FindEntry(config, path, ContentHashOf(text));

        if (entry is null)
        {
            return false;
        }

        entry.Stamp = StampOf(path);
        RegisteredTrees[path] = entry;
        HeldTrees(config)[path] = entry;
        tree = entry.Tree;

        return true;
    }

    /// <summary>Whether a tree of the file was already parsed in this process and the file still holds that text, checked by content hash, without parsing the file.</summary>
    /// <param name="path">The absolute path of the file.</param>
    /// <param name="tree">The parsed tree when one is held.</param>
    /// <returns>True when a parsed tree of the current file text is held.</returns>
    public static bool TryGetCached(string path, out SyntaxTree? tree)
    {
        tree = null;

        if (!TryReadText(path, out var text))
        {
            return false;
        }

        var entry = FindEntry(config: null, path, ContentHashOf(text));

        if (entry is null)
        {
            return false;
        }

        entry.Stamp = StampOf(path);
        tree = entry.Tree;

        return true;
    }

    /// <summary>Whether trees were already parsed for one configuration, with every held tree by file path.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="trees">Every parsed tree held for the configuration when one is held.</param>
    /// <returns>True when at least one tree is held for the configuration.</returns>
    public static bool TryGetForConfig(ConsumerConfig config, out IReadOnlyDictionary<string, SyntaxTree>? trees)
    {
        var held = HeldTrees(config);

        if (held.IsEmpty)
        {
            trees = null;

            return false;
        }

        trees = held.ToDictionary(entry => entry.Key, entry => entry.Value.Tree, StringComparer.Ordinal);

        return true;
    }

    /// <summary>Whether the tree of one file was already parsed for one configuration or in this process.</summary>
    /// <param name="config">The consumer configuration the tree may have been parsed for.</param>
    /// <param name="path">The absolute path of the file.</param>
    /// <param name="tree">The parsed tree when one is held.</param>
    /// <returns>True when a parsed tree is held.</returns>
    public static bool TryGetTree(ConsumerConfig config, string path, out SyntaxTree? tree) =>
        TryGetCached(config, path, out tree);

    /// <summary>The trees held for one configuration, created on first use.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <returns>The parsed trees of the configuration by file path.</returns>
    private static ConcurrentDictionary<string, CachedEntry> HeldTrees(ConsumerConfig config) =>
        ConfigTrees.GetValue(config, static _ => new ConcurrentDictionary<string, CachedEntry>(StringComparer.Ordinal));

    /// <summary>
    ///     The parsed tree of one file, validated against the current file text by
    ///     content hash: the cached tree when its hash still matches, a fresh parse
    ///     when it does not, and the model tree only when the file cannot be read.
    /// </summary>
    /// <param name="config">The consumer configuration the tree is shared with, or null for the process-wide index only.</param>
    /// <param name="path">The absolute path of the file.</param>
    /// <param name="modelTree">The tree the caller's model already holds for the file, or null.</param>
    /// <returns>The parsed tree of the current file text, or null when the file cannot be read and no model tree is held.</returns>
    private static SyntaxTree? GetOrParseFresh(ConsumerConfig? config, string path, SyntaxTree? modelTree)
    {
        if (!TryReadText(path, out var text))
        {
            return modelTree;
        }

        var contentHash = ContentHashOf(text);
        var entry = FindEntry(config, path, contentHash);

        if (entry is not null)
        {
            entry.Stamp = StampOf(path);
            RegisteredTrees[path] = entry;

            if (config is not null)
            {
                HeldTrees(config)[path] = entry;
            }

            return entry.Tree;
        }

        if (modelTree is not null && ContentHashOf(modelTree).SequenceEqual(contentHash))
        {
            var held = EntryFor(path, modelTree, contentHash);

            if (config is not null)
            {
                HeldTrees(config)[path] = held;
            }

            return modelTree;
        }

        var tree = CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.Preview), path);
        var fresh = new CachedEntry(tree, contentHash, summary: null, StampOf(path));
        RegisteredTrees[path] = fresh;

        if (config is not null)
        {
            HeldTrees(config)[path] = fresh;
        }

        return tree;
    }

    /// <summary>The cache entry of one file whose content hash still matches the given hash, from the configuration or the process-wide index.</summary>
    /// <param name="config">The consumer configuration the tree may have been parsed for, or null for the process-wide index only.</param>
    /// <param name="path">The absolute path of the file.</param>
    /// <param name="contentHash">The SHA-256 hash of the current file text as UTF-8 bytes.</param>
    /// <returns>The matching cache entry, or null when no held entry holds this text.</returns>
    private static CachedEntry? FindEntry(ConsumerConfig? config, string path, byte[] contentHash)
    {
        if (config is not null
            && HeldTrees(config).TryGetValue(path, out var held)
            && held.ContentHash.SequenceEqual(contentHash))
        {
            return held;
        }

        return RegisteredTrees.TryGetValue(path, out var registered) && registered.ContentHash.SequenceEqual(contentHash)
            ? registered
            : null;
    }

    /// <summary>The cache entry of one parsed tree, reusing the entry already held for that tree in the process-wide index.</summary>
    /// <param name="file">The absolute path of the file.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="contentHash">The SHA-256 hash of the file text, or null to hash the tree text.</param>
    /// <returns>The cache entry held for the tree.</returns>
    private static CachedEntry EntryFor(string file, SyntaxTree tree, byte[]? contentHash = null)
    {
        if (RegisteredTrees.TryGetValue(file, out var existing) && ReferenceEquals(existing.Tree, tree))
        {
            return existing;
        }

        var entry = new CachedEntry(tree, contentHash ?? ContentHashOf(tree), summary: null, StampOf(file));
        RegisteredTrees[file] = entry;

        return entry;
    }

    /// <summary>The SHA-256 content hash of one file text as UTF-8 bytes.</summary>
    /// <param name="text">The file text.</param>
    /// <returns>The 32-byte hash.</returns>
    internal static byte[] ContentHashOf(string text) => Sha256.Hash(Encoding.UTF8.GetBytes(text));

    /// <summary>The SHA-256 content hash of the text one syntax tree was parsed from.</summary>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <returns>The 32-byte hash.</returns>
    private static byte[] ContentHashOf(SyntaxTree tree) => ContentHashOf(tree.GetText().ToString());

    /// <summary>Reads one file text as the backend parse reads it.</summary>
    /// <param name="path">The absolute path of the file.</param>
    /// <param name="text">The file text when it could be read.</param>
    /// <returns>True when the file could be read.</returns>
    private static bool TryReadText(string path, out string text)
    {
        try
        {
            text = SourceTree.Read(path);

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            text = "";

            return false;
        }
    }

    /// <summary>The stamp of a file: its write time and length, so a tree parsed from other text is never read as this file's tree.</summary>
    /// <param name="file">The absolute path of the file.</param>
    /// <returns>The write ticks and length, or null when the file cannot be stated.</returns>
    private static (long WriteTicks, long Length)? StampOf(string file)
    {
        try
        {
            var info = new FileInfo(file);

            return info.Exists ? (info.LastWriteTimeUtc.Ticks, info.Length) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>One parsed tree with the content hash, summary and stamp of the file text it was parsed from.</summary>
    private sealed class CachedEntry
    {
        /// <summary>Initializes a new instance of the <see cref="CachedEntry"/> class.</summary>
        /// <param name="tree">The parsed syntax tree.</param>
        /// <param name="contentHash">The SHA-256 hash of the file text as UTF-8 bytes.</param>
        /// <param name="summary">The summary collected from the tree, or null when none was built.</param>
        /// <param name="stamp">The write ticks and length of the file when it was parsed, or null when the file cannot be stated.</param>
        public CachedEntry(SyntaxTree tree, byte[] contentHash, FileSummary? summary, (long WriteTicks, long Length)? stamp)
        {
            Tree = tree;
            ContentHash = contentHash;
            Summary = summary;
            Stamp = stamp;
        }

        /// <summary>Gets the parsed syntax tree.</summary>
        public SyntaxTree Tree { get; }

        /// <summary>Gets the SHA-256 content hash of the file text the tree was parsed from.</summary>
        public byte[] ContentHash { get; }

        /// <summary>Gets or sets the summary collected from the tree, or null when none was built yet.</summary>
        public FileSummary? Summary { get; set; }

        /// <summary>Gets or sets the stamp of the file when the tree was parsed, refreshed when a content hash match reuses the tree after only the stamp moved.</summary>
        public (long WriteTicks, long Length)? Stamp { get; set; }
    }

    /// <summary>
    ///     The summary of one parsed file, collected in one walk of its root and
    ///     shared by the kind closure, the helper index, the repository holder
    ///     scan, the constant refusal codes, and the per-file read, so none of
    ///     them walks the tree again.
    /// </summary>
    internal sealed class FileSummary
    {
        /// <summary>Gets the parsed syntax tree of the file.</summary>
        public required SyntaxTree Tree { get; init; }

        /// <summary>Gets the root of the tree.</summary>
        public required CompilationUnitSyntax Root { get; init; }

        /// <summary>Gets every base type declaration of the file, in document order.</summary>
        public required IReadOnlyList<BaseTypeDeclarationSyntax> BaseTypes { get; init; }

        /// <summary>Gets every type declaration of the file, in document order.</summary>
        public required IReadOnlyList<TypeDeclarationSyntax> TypeDeclarations { get; init; }

        /// <summary>Gets the named type declarations by identifier span.</summary>
        public required IReadOnlyDictionary<TextSpan, TypeDeclarationSyntax> TypesBySpan { get; init; }

        /// <summary>Gets the method declarations by identifier span.</summary>
        public required IReadOnlyDictionary<TextSpan, MethodDeclarationSyntax> MethodsBySpan { get; init; }

        /// <summary>Gets every constant candidate of the file, in document order: each outermost member access and each identifier outside one.</summary>
        public required IReadOnlyList<ExpressionSyntax> ConstantCandidates { get; init; }

        /// <summary>Gets every constant string field of the file, in document order, by declaring type and member.</summary>
        public required IReadOnlyList<(string Key, ExpressionSyntax Value, string Type)> ConstFields { get; init; }

        /// <summary>Gets a value indicating whether the file text holds a quote, so a string literal token may sit in it.</summary>
        public required bool HasStringLiteral { get; init; }

        /// <summary>Gets a value indicating whether the file text holds a comment opener, so a comment trivia may sit in it.</summary>
        public required bool HasComment { get; init; }

        /// <summary>Gets a value indicating whether the file text holds the word Repository, so a repository constructor parameter may sit in it.</summary>
        public required bool HasRepository { get; init; }
    }
}
