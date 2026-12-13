using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace LiteSpec.Cli.Model.Checks.Review;

/// <summary>
///     Every backend C# file a review signal reads, and its parsed tree: the backend roots in read
///     order, outside the test projects and generated file names, skipping auto-generated markers
///     and files that do not parse. The trees arrive in ordinal path order, so findings stay stable
///     between runs. Checks leave out generated and migrated types themselves. One configuration
///     lists and parses its files once, so every check of that configuration shares the result; a
///     new configuration, as a reload loads, parses again.
/// </summary>
/// <follows>litespec/core/model#mark-every-check-with-its-level</follows>
internal static class ReviewSources
{
    /// <summary>The backend files of one configuration, computed once and shared by every check of that configuration.</summary>
    private static readonly ConditionalWeakTable<ConsumerConfig, Lazy<IReadOnlyList<string>>> BackendFilesCache = new();

    /// <summary>The parsed trees of one configuration, computed once and shared by every check of that configuration.</summary>
    private static readonly ConditionalWeakTable<ConsumerConfig, Lazy<IReadOnlyList<ReviewSource>>> TreesCache = new();

    /// <summary>Guards creation of the cached lazy values so concurrent checks share one instance per configuration.</summary>
    private static readonly object CacheGate = new();

    /// <summary>Every backend file with its parsed tree, in ordinal path order.</summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <returns>Each readable backend file with its tree.</returns>
    internal static IReadOnlyList<ReviewSource> Trees(ConsumerConfig config) => TreesLazyFor(config).Value;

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

        Parallel.For(0, files.Count, index => read[index] = TreeOf(files[index]));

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

    /// <summary>The parsed tree of one backend file, or null when the file cannot be read or parsed or is generated.</summary>
    /// <param name="file">The absolute path of the file.</param>
    /// <returns>The file with its tree, or null when the file reads as no tree.</returns>
    private static ReviewSource? TreeOf(string file)
    {
        string text;

        try
        {
            text = File.ReadAllText(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        if (HasAutoGeneratedMarker(text))
        {
            return null;
        }

        var tree = CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.Preview), file);

        if (tree.GetDiagnostics().Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
        {
            return null;
        }

        return new ReviewSource(file, tree);
    }
}
