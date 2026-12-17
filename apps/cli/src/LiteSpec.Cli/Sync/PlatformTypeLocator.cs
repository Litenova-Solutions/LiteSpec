using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Discovers the declared C# namespace of Platform types from the consumer's
///     codebase so generated files emit accurate <c>using</c> directives regardless
///     of how the Platform project organizes its subfolders.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal static class PlatformTypeLocator
{
    /// <summary>
    ///     Resolves the declared C# namespace of <paramref name="typeName" /> by scanning
    ///     <see cref="ProjectModel.SourceTrees" /> and Platform C# files under the
    ///     configured Platform root (or <c>apps/api/src/*.Platform</c>), falling back
    ///     to <paramref name="fallbackNamespace" /> when no matching type declaration exists.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="typeName">The simple C# type name (<c>class</c>, <c>interface</c>, <c>record</c>, or <c>struct</c>).</param>
    /// <param name="fallbackNamespace">The default namespace returned when the type is not found.</param>
    /// <returns>The declared namespace of the type, or <paramref name="fallbackNamespace" />.</returns>
    internal static string ResolveNamespace(ProjectModel model, string typeName, string fallbackNamespace)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentException.ThrowIfNullOrWhiteSpace(fallbackNamespace);

        if (string.IsNullOrWhiteSpace(typeName))
        {
            return fallbackNamespace;
        }

        var platformTreeFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (file, tree) in model.SourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (!IsPlatformFile(model.Config, file))
            {
                continue;
            }

            platformTreeFiles.Add(NormalizeKey(file));

            if (FindTypeNamespace(tree, typeName) is { } found)
            {
                return found;
            }
        }

        foreach (var platformRoot in PlatformRootsOf(model.Config))
        {
            if (FindTypeNamespaceOnDisk(platformRoot, typeName, model.SourceTrees, platformTreeFiles) is { } found)
            {
                return found;
            }
        }

        foreach (var (file, tree) in model.SourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (platformTreeFiles.Contains(NormalizeKey(file)))
            {
                continue;
            }

            if (FindTypeNamespace(tree, typeName) is { } found)
            {
                return found;
            }
        }

        return fallbackNamespace;
    }

    /// <summary>Finds the declared namespace of one top-level type declaration in a syntax tree.</summary>
    /// <param name="tree">The syntax tree to inspect.</param>
    /// <param name="typeName">The simple C# type identifier to match.</param>
    /// <returns>The declared namespace, or null when the tree declares no matching type inside a namespace.</returns>
    private static string? FindTypeNamespace(SyntaxTree tree, string typeName)
    {
        var root = tree.GetRoot();

        foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (declaration.Parent is TypeDeclarationSyntax
                || !string.Equals(declaration.Identifier.ValueText, typeName, StringComparison.Ordinal))
            {
                continue;
            }

            var parts = declaration.Ancestors()
                .OfType<BaseNamespaceDeclarationSyntax>()
                .Select(namespaceNode => namespaceNode.Name.ToString())
                .Reverse()
                .Where(name => name.Length > 0)
                .ToList();

            if (parts.Count > 0)
            {
                return string.Join('.', parts);
            }
        }

        return null;
    }

    /// <summary>Scans C# files under one Platform directory on disk for a type declaration.</summary>
    /// <param name="platformRoot">The Platform directory to search.</param>
    /// <param name="typeName">The simple C# type identifier to match.</param>
    /// <param name="sourceTrees">The already parsed trees from the model.</param>
    /// <param name="checkedFiles">The normalized file paths already inspected from <paramref name="sourceTrees" />.</param>
    /// <returns>The declared namespace, or null when no file declares the type.</returns>
    private static string? FindTypeNamespaceOnDisk(
        string platformRoot,
        string typeName,
        IReadOnlyDictionary<string, SyntaxTree> sourceTrees,
        HashSet<string> checkedFiles)
    {
        IEnumerable<string> files;

        try
        {
            files = Directory.EnumerateFiles(platformRoot, "*.cs", SearchOption.AllDirectories);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        foreach (var file in files.OrderBy(path => path, StringComparer.Ordinal))
        {
            if (IsBuildOutputPath(platformRoot, file))
            {
                continue;
            }

            var normalized = NormalizeKey(file);

            if (checkedFiles.Contains(normalized) || sourceTrees.ContainsKey(file))
            {
                continue;
            }

            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            if (!text.Contains(typeName, StringComparison.Ordinal))
            {
                continue;
            }

            if (FindTypeNamespace(CSharpSyntaxTree.ParseText(text), typeName) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>The existing Platform project directories to search on disk in deterministic order.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <returns>The existing Platform directories.</returns>
    private static List<string> PlatformRootsOf(ConsumerConfig config)
    {
        var roots = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddIfExists(string candidate)
        {
            if (candidate.Length == 0 || !Directory.Exists(candidate))
            {
                return;
            }

            var full = Path.GetFullPath(candidate);

            if (seen.Add(full))
            {
                roots.Add(full);
            }
        }

        AddIfExists(config.PlatformRoot);

        if (config.Root.Length > 0)
        {
            var apiSrc = Path.Combine(config.Root, "apps", "api", "src");

            if (Directory.Exists(apiSrc))
            {
                try
                {
                    foreach (var dir in Directory.EnumerateDirectories(apiSrc, "*.Platform")
                        .OrderBy(path => path, StringComparer.Ordinal))
                    {
                        AddIfExists(dir);
                    }

                    AddIfExists(Path.Combine(apiSrc, "Platform"));
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // Ignore unreadable source directories.
                }
            }
        }

        return roots;
    }

    /// <summary>Whether a file path sits under the configured Platform root or a <c>*.Platform</c> folder.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="file">The file path to inspect.</param>
    /// <returns>True when the path belongs to Platform; otherwise false.</returns>
    private static bool IsPlatformFile(ConsumerConfig config, string file)
    {
        if (config.PlatformRoot.Length > 0 && IsUnder(config.PlatformRoot, file))
        {
            return true;
        }

        return file.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(segment => string.Equals(segment, "Platform", StringComparison.OrdinalIgnoreCase)
                || segment.EndsWith(".Platform", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Whether a candidate path lies under a root directory.</summary>
    /// <param name="root">The root directory path.</param>
    /// <param name="file">The candidate file path.</param>
    /// <returns>True when the file is under the root; otherwise false.</returns>
    private static bool IsUnder(string root, string file)
    {
        if (!Path.IsPathFullyQualified(file))
        {
            return false;
        }

        var normalizedRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var normalizedFile = Path.GetFullPath(file);

        return normalizedFile.StartsWith(normalizedRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether a file under the Platform root sits inside a <c>bin</c> or <c>obj</c> build output folder.</summary>
    /// <param name="platformRoot">The Platform root directory.</param>
    /// <param name="file">The candidate file path.</param>
    /// <returns>True when any relative segment is <c>bin</c> or <c>obj</c>; otherwise false.</returns>
    private static bool IsBuildOutputPath(string platformRoot, string file)
    {
        var relative = Path.GetRelativePath(platformRoot, file);

        return relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(segment => string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase)
                || string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Normalizes a source tree key for deduplication across path separators.</summary>
    /// <param name="file">The source file path or synthetic key.</param>
    /// <returns>The full path when rooted, otherwise the input with native directory separators.</returns>
    private static string NormalizeKey(string file) =>
        Path.IsPathFullyQualified(file)
            ? Path.GetFullPath(file)
            : file.Replace('/', Path.DirectorySeparatorChar);
}
