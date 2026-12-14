using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Readers.Dotnet.Backend;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Cli.Model.Checks.Review;

/// <summary>
///     Every backend C# file a review signal reads, and its parsed tree: the backend roots in read
///     order, outside the test projects and generated file names, skipping auto-generated markers
///     and files that do not parse. The trees arrive in ordinal path order, so findings stay stable
///     between runs. Checks leave out generated and migrated types themselves. One configuration
///     lists and parses its files once, so every check of that configuration shares the result; a
///     new configuration, as a reload loads, parses again. A model projects the trees its backend
///     read already parsed instead of parsing the same files again.
/// </summary>
/// <follows>litespec/core/model#mark-every-check-with-its-level</follows>
internal static class ReviewSources
{
    /// <summary>The backend files of one configuration, computed once and shared by every check of that configuration.</summary>
    private static readonly ConditionalWeakTable<ConsumerConfig, Lazy<IReadOnlyList<string>>> BackendFilesCache = new();

    /// <summary>The parsed trees of one configuration, computed once and shared by every check of that configuration.</summary>
    private static readonly ConditionalWeakTable<ConsumerConfig, Lazy<IReadOnlyList<ReviewSource>>> TreesCache = new();

    /// <summary>The parsed trees of one model, computed once and shared by every check of that model.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, Lazy<IReadOnlyList<ReviewSource>>> ModelTreesCache = new();

    /// <summary>Guards creation of the cached lazy values so concurrent checks share one instance per configuration.</summary>
    private static readonly object CacheGate = new();

    /// <summary>Every backend file with its parsed tree, in ordinal path order.</summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <returns>Each readable backend file with its tree.</returns>
    internal static IReadOnlyList<ReviewSource> Trees(ConsumerConfig config) => TreesLazyFor(config).Value;

    /// <summary>Every backend file with its parsed tree, in ordinal path order, projected from the trees the model already parsed.</summary>
    /// <param name="model">The loaded project model that holds the parsed backend trees.</param>
    /// <returns>Each readable backend file with its tree.</returns>
    internal static IReadOnlyList<ReviewSource> Trees(ProjectModel model) => ModelTreesLazyFor(model).Value;

    /// <summary>The shared lazy trees of one model.</summary>
    /// <param name="model">The loaded project model that holds the parsed backend trees.</param>
    /// <returns>The lazy trees that project on first use.</returns>
    private static Lazy<IReadOnlyList<ReviewSource>> ModelTreesLazyFor(ProjectModel model)
    {
        lock (CacheGate)
        {
            return ModelTreesCache.GetValue(
                model,
                key => new Lazy<IReadOnlyList<ReviewSource>>(() => LoadModelTrees(key), LazyThreadSafetyMode.ExecutionAndPublication));
        }
    }

    /// <summary>Every backend file with the tree the model parsed for it, in ordinal path order.</summary>
    /// <param name="model">The loaded project model that holds the parsed backend trees.</param>
    /// <returns>Each readable backend file with its tree.</returns>
    private static ReadOnlyCollection<ReviewSource> LoadModelTrees(ProjectModel model)
    {
        var files = BackendFilesOf(model.Config);

        // Each file reads as a slot on its own, so the files run in parallel into one slot each,
        // and the slots join in file order, which keeps the findings stable between runs.
        var read = new ReviewSource?[files.Count];

        Parallel.For(0, files.Count, index => read[index] = TreeOfModel(model, files[index]));

        var sources = new List<ReviewSource>();

        foreach (var source in read)
        {
            if (source is not null)
            {
                sources.Add(source);
            }
        }

        return sources.AsReadOnly();
    }

    /// <summary>The model tree of one backend file, or null when the file cannot be read or parsed or is generated.</summary>
    /// <param name="model">The loaded project model that holds the parsed backend trees.</param>
    /// <param name="file">The absolute path of the file.</param>
    /// <returns>The file with its tree, or null when the file reads as no tree.</returns>
    private static ReviewSource? TreeOfModel(ProjectModel model, string file)
    {
        var tree = SyntaxTreeCache.GetOrParse(model, file);

        if (tree is null
            || HasAutoGeneratedMarker(tree)
            || HasErrorDiagnostics(tree))
        {
            return null;
        }

        return new ReviewSource(file, tree);
    }

    /// <summary>The shared lazy trees of one configuration.</summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <returns>The lazy trees that parse on first use.</returns>
    private static Lazy<IReadOnlyList<ReviewSource>> TreesLazyFor(ConsumerConfig config)
    {
        lock (CacheGate)
        {
            return TreesCache.GetValue(
                config,
                key => new Lazy<IReadOnlyList<ReviewSource>>(() => LoadTrees(key), LazyThreadSafetyMode.ExecutionAndPublication));
        }
    }

    /// <summary>Every backend file with its parsed tree, in ordinal path order.</summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <returns>Each readable backend file with its tree.</returns>
    private static ReadOnlyCollection<ReviewSource> LoadTrees(ConsumerConfig config)
    {
        var files = BackendFilesOf(config);

        // Each file reads and parses on its own, so the files run in parallel into one slot each,
        // and the slots join in file order, which keeps the findings stable between runs.
        var read = new ReviewSource?[files.Count];

        Parallel.For(0, files.Count, index => read[index] = TreeOf(config, files[index]));

        var sources = new List<ReviewSource>();

        foreach (var source in read)
        {
            if (source is not null)
            {
                sources.Add(source);
            }
        }

        return sources.AsReadOnly();
    }

    /// <summary>Every backend C# file the review signals read, outside the test projects and generated file names, in ordinal path order.</summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <returns>Each compared file in ordinal path order.</returns>
    internal static List<string> BackendFiles(ConsumerConfig config) => new(BackendFilesOf(config));

    /// <summary>The backend files of one configuration, shared by every check of that configuration.</summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <returns>Each compared file in ordinal path order.</returns>
    private static IReadOnlyList<string> BackendFilesOf(ConsumerConfig config) => BackendFilesLazyFor(config).Value;

    /// <summary>The shared lazy backend files of one configuration.</summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <returns>The lazy backend files that are listed on first use.</returns>
    private static Lazy<IReadOnlyList<string>> BackendFilesLazyFor(ConsumerConfig config)
    {
        lock (CacheGate)
        {
            return BackendFilesCache.GetValue(
                config,
                key => new Lazy<IReadOnlyList<string>>(() => LoadBackendFiles(key), LazyThreadSafetyMode.ExecutionAndPublication));
        }
    }

    /// <summary>Every backend C# file the review signals read, outside the test projects and generated file names, in ordinal path order.</summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <returns>Each compared file in ordinal path order.</returns>
    private static ReadOnlyCollection<string> LoadBackendFiles(ConsumerConfig config)
    {
        var files = new List<string>();

        foreach (var root in SourceRoots.BackendRoots(config))
        {
            foreach (var file in SourceTree.Files(root, ".cs"))
            {
                if (GeneratedCode.IsGeneratedFileName(file) || UnderTestRoots(config, file))
                {
                    continue;
                }

                files.Add(file);
            }
        }

        files.Sort(StringComparer.Ordinal);

        return files.AsReadOnly();
    }

    /// <summary>Whether the file sits under a configured test root.</summary>
    /// <param name="config">The consumer configuration naming the test roots.</param>
    /// <param name="file">The file path.</param>
    /// <returns>True when the file sits under a test root.</returns>
    internal static bool UnderTestRoots(ConsumerConfig config, string file) =>
        config.TestRoots.Any(root => SourceRoots.IsUnder(root, file));

    /// <summary>Whether an auto-generated marker sits on one of the first two lines, as the shared generated-code reader judges.</summary>
    /// <param name="text">The file text.</param>
    /// <returns>True when one of the first two lines carries the marker.</returns>
    internal static bool HasAutoGeneratedMarker(string text)
    {
        var start = 0;

        for (var line = 0; line < 2; line++)
        {
            var end = text.IndexOf('\n', start);
            var current = end < 0 ? text.Substring(start) : text.Substring(start, end - start);

            if (current.Contains("<auto-generated", StringComparison.Ordinal))
            {
                return true;
            }

            if (end < 0)
            {
                return false;
            }

            start = end + 1;
        }

        return false;
    }

    /// <summary>One backend file with its parsed tree.</summary>
    /// <param name="File">The absolute path of the file.</param>
    /// <param name="Tree">The parsed tree.</param>
    internal sealed record ReviewSource(string File, SyntaxTree Tree);

    /// <summary>Whether an auto-generated marker sits on one of the first two lines of a parsed tree, reading only those two lines.</summary>
    /// <param name="tree">The parsed tree.</param>
    /// <returns>True when one of the first two lines carries the marker.</returns>
    private static bool HasAutoGeneratedMarker(SyntaxTree tree)
    {
        var text = tree.GetText();
        var start = 0;

        for (var line = 0; line < 2; line++)
        {
            var end = start;

            while (end < text.Length && text[end] != '\n')
            {
                end++;
            }

            if (text.GetSubText(new TextSpan(start, end - start)).ToString().Contains("<auto-generated", StringComparison.Ordinal))
            {
                return true;
            }

            if (end >= text.Length)
            {
                return false;
            }

            start = end + 1;
        }

        return false;
    }

    /// <summary>Whether a parsed tree carries an error diagnostic, asked of the root flag first so a clean tree never enumerates its diagnostics.</summary>
    /// <param name="tree">The parsed tree.</param>
    /// <returns>True when one diagnostic of the tree is an error.</returns>
    private static bool HasErrorDiagnostics(SyntaxTree tree) =>
        tree.GetRoot().ContainsDiagnostics
        && tree.GetDiagnostics().Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

    /// <summary>The shared parsed tree of one backend file, or null when the file cannot be read or parsed or is generated.</summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <param name="file">The absolute path of the file.</param>
    /// <returns>The file with its tree, or null when the file reads as no tree.</returns>
    private static ReviewSource? TreeOf(ConsumerConfig config, string file)
    {
        var tree = SyntaxTreeCache.GetOrParse(config, file);

        if (tree is null
            || HasAutoGeneratedMarker(tree)
            || HasErrorDiagnostics(tree))
        {
            return null;
        }

        return new ReviewSource(file, tree);
    }
}
