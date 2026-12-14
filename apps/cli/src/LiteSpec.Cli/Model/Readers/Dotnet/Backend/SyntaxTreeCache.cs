using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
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
    private static readonly ConditionalWeakTable<ConsumerConfig, ConcurrentDictionary<string, SyntaxTree>> ConfigTrees = new();

    /// <summary>Every tree parsed in this process by file path, with the stamp of the file text it was parsed from, so a check that holds only a path finds the backend parse.</summary>
    private static readonly ConcurrentDictionary<string, RegisteredTree> RegisteredTrees = new(StringComparer.Ordinal);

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
        var (trees, _, problems) = ParseCore(files, onParsed, buildSummaries: false);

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
        ParseCore(files, onParsed, buildSummaries: true);

    /// <summary>Parses every file once, in parallel, collecting a summary per file when the caller shares it.</summary>
    /// <param name="files">The files to parse.</param>
    /// <param name="onParsed">Invoked with each file after it parses, or null for no callback.</param>
    /// <param name="buildSummaries">Whether each parsed file also builds its summary.</param>
    /// <returns>The parsed syntax trees and summaries by file path and the reader problems.</returns>
    private static (IReadOnlyDictionary<string, SyntaxTree> Trees, IReadOnlyDictionary<string, FileSummary> Summaries, List<Finding> Problems) ParseCore(
        IReadOnlyList<string> files, Action<string>? onParsed, bool buildSummaries)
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

                try
                {
                    text = SourceTree.Read(file);
                    tree = CSharpSyntaxTree.ParseText(text, parseOptions, file);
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

                if (parsedSummaries is not null)
                {
                    parsedSummaries[index] = BuildSummary(tree, text, root);
                }

                Register(file, tree);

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
            held[file] = tree;
            Register(file, tree);
        }
    }

    /// <summary>Records one parsed tree for its configuration and in the process-wide index.</summary>
    /// <param name="config">The consumer configuration the tree was parsed for.</param>
    /// <param name="file">The absolute path of the file the tree was parsed from.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    internal static void Record(ConsumerConfig config, string file, SyntaxTree tree)
    {
        HeldTrees(config)[file] = tree;
        Register(file, tree);
    }

    /// <summary>The parsed tree of one file in one model: the backend parse in <see cref="ProjectModel.SourceTrees" /> when it holds the file, else the tree parsed for the model's configuration, else a fresh parse that is recorded for both.</summary>
    /// <param name="model">The loaded project model that holds the backend trees.</param>
    /// <param name="path">The absolute path of the file.</param>
    /// <returns>The parsed tree, or null when the file cannot be read.</returns>
    public static SyntaxTree? GetOrParse(ProjectModel model, string path)
    {
        if (model.SourceTrees.TryGetValue(path, out var tree))
        {
            HeldTrees(model.Config)[path] = tree;

            return tree;
        }

        return GetOrParse(model.Config, path);
    }

    /// <summary>The parsed tree of one file for one configuration: the tree already parsed for the configuration or in this process when the file still holds that text, else a fresh parse that is recorded for both.</summary>
    /// <param name="config">The consumer configuration the tree is shared with.</param>
    /// <param name="path">The absolute path of the file.</param>
    /// <returns>The parsed tree, or null when the file cannot be read.</returns>
    public static SyntaxTree? GetOrParse(ConsumerConfig config, string path)
    {
        if (HeldTrees(config).TryGetValue(path, out var held))
        {
            return held;
        }

        if (TryGetRegistered(path, out var registered))
        {
            HeldTrees(config)[path] = registered!;

            return registered;
        }

        var tree = ParseFile(path);

        if (tree is not null)
        {
            Record(config, path, tree);
        }

        return tree;
    }

    /// <summary>The parsed tree of one file: the tree already parsed in this process when the file still holds that text, else a fresh parse that is recorded.</summary>
    /// <param name="path">The absolute path of the file.</param>
    /// <returns>The parsed tree, or null when the file cannot be read.</returns>
    public static SyntaxTree? GetOrParse(string path)
    {
        if (TryGetRegistered(path, out var registered))
        {
            return registered;
        }

        var tree = ParseFile(path);

        if (tree is not null)
        {
            Register(path, tree);
        }

        return tree;
    }

    /// <summary>Whether a tree of the file was already parsed for one configuration or in this process, without reading or parsing the file.</summary>
    /// <param name="config">The consumer configuration the tree may have been parsed for.</param>
    /// <param name="path">The absolute path of the file.</param>
    /// <param name="tree">The parsed tree when one is held.</param>
    /// <returns>True when a parsed tree is held.</returns>
    public static bool TryGetCached(ConsumerConfig config, string path, out SyntaxTree? tree)
    {
        if (HeldTrees(config).TryGetValue(path, out tree))
        {
            return true;
        }

        return TryGetRegistered(path, out tree);
    }

    /// <summary>Whether a tree of the file was already parsed in this process and the file still holds that text, without reading or parsing the file.</summary>
    /// <param name="path">The absolute path of the file.</param>
    /// <param name="tree">The parsed tree when one is held.</param>
    /// <returns>True when a parsed tree is held.</returns>
    public static bool TryGetCached(string path, out SyntaxTree? tree) => TryGetRegistered(path, out tree);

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

        trees = new Dictionary<string, SyntaxTree>(held, StringComparer.Ordinal);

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
    private static ConcurrentDictionary<string, SyntaxTree> HeldTrees(ConsumerConfig config) =>
        ConfigTrees.GetValue(config, static _ => new ConcurrentDictionary<string, SyntaxTree>(StringComparer.Ordinal));

    /// <summary>Parses one file as the backend parse reads it, or null when the file cannot be read.</summary>
    /// <param name="path">The absolute path of the file.</param>
    /// <returns>The parsed tree, or null when the file cannot be read.</returns>
    private static SyntaxTree? ParseFile(string path)
    {
        try
        {
            return CSharpSyntaxTree.ParseText(SourceTree.Read(path), new CSharpParseOptions(LanguageVersion.Preview), path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Records one parsed tree in the process-wide index with the stamp of the file it was parsed from.</summary>
    /// <param name="file">The absolute path of the file.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    private static void Register(string file, SyntaxTree tree)
    {
        if (StampOf(file) is { } stamp)
        {
            RegisteredTrees[file] = new RegisteredTree(tree, stamp);
        }
    }

    /// <summary>Whether the process-wide index holds a tree parsed from the text the file still holds.</summary>
    /// <param name="path">The absolute path of the file.</param>
    /// <param name="tree">The parsed tree when one is held.</param>
    /// <returns>True when a parsed tree of the current file text is held.</returns>
    private static bool TryGetRegistered(string path, out SyntaxTree? tree)
    {
        tree = null;

        if (!RegisteredTrees.TryGetValue(path, out var registered) || StampOf(path) != registered.Stamp)
        {
            return false;
        }

        tree = registered.Tree;

        return true;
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

    /// <summary>One parsed tree with the stamp of the file text it was parsed from.</summary>
    /// <param name="Tree">The parsed syntax tree.</param>
    /// <param name="Stamp">The write ticks and length of the file when it was parsed.</param>
    private sealed record RegisteredTree(SyntaxTree Tree, (long WriteTicks, long Length) Stamp);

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
