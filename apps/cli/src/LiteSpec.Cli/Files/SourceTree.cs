using Microsoft.Extensions.FileSystemGlobbing;
using Microsoft.Extensions.FileSystemGlobbing.Abstractions;

namespace LiteSpec.Cli.Files;

/// <summary>
///     Every file under a directory, with build output and installed packages left out.
/// </summary>
/// <follows>litespec/core/model#compute-proof-statuses-in-the-builder</follows>
static class SourceTree
{
    /// <summary>
    ///     The text of a file, read again after a short wait while another process holds it open.
    /// </summary>
    /// <param name="file">The path of the file to read.</param>
    /// <returns>The full text of the file.</returns>
    public static string Read(string file)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return File.ReadAllText(file);
            }
            catch (IOException) when (attempt < 10 && File.Exists(file))
            {
                Thread.Sleep(200 * attempt);
            }
        }
    }

    /// <summary>
    ///     Directory names every walk of a consumer leaves out: build output, installed packages,
    ///     framework caches and test reports. Every walk reads this one list. Kept for callers that
    ///     match folder names without positions; walks themselves use <see cref="IsSkippedAt" />.
    /// </summary>
    public static readonly IReadOnlySet<string> SkippedFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "bin", "obj", "out", "build", "dist", ".output", "coverage", "TestResults", "test-results",
        "playwright-report", "node_modules", ".git", ".svelte-kit", ".next", ".tanstack", ".agents",
    };

    /// <summary>Folder names that no walk skips when they nest inside a module layer folder.</summary>
    private static readonly HashSet<string> LayerFolders = new(StringComparer.Ordinal)
    {
        "Domain", "Application", "Infrastructure",
    };

    /// <summary>Folder names a walk skips at every position outside a module layer folder.</summary>
    private static readonly HashSet<string> SkippedEverywhere = new(StringComparer.OrdinalIgnoreCase)
    {
        "bin", "obj", "out", "build", "dist", ".output", "coverage", "TestResults", "test-results",
        "playwright-report", "node_modules", ".svelte-kit", ".next", ".tanstack",
    };

    /// <summary>
    ///     Whether a path sits in a folder a walk leaves out, by the position of each folder name on
    ///     the path from the root: <c>.git</c> and <c>.agents</c> skip only at the root, <c>bin</c> and
    ///     <c>obj</c> skip under project folders, and <c>node_modules</c>, <c>.svelte-kit</c>, <c>.next</c>
    ///     and <c>.tanstack</c> skip under frontend and root folders. No folder skips when it nests inside
    ///     a C# module <c>Domain/</c>, <c>Application/</c>, or <c>Infrastructure/</c> folder, so authored
    ///     <c>build</c>, <c>dist</c>, <c>out</c>, and nested <c>.agents</c> folders inside a module always walk.
    /// </summary>
    /// <param name="root">The walk root the path is read against.</param>
    /// <param name="fullPath">The file or folder path to test.</param>
    /// <returns>True when any folder segment of the path skips at its position; otherwise false.</returns>
    public static bool IsSkippedAt(string root, string fullPath)
    {
        if (root.Length == 0 || fullPath.Length == 0)
        {
            return false;
        }

        string relative;

        try
        {
            relative = Path.GetRelativePath(Path.GetFullPath(root), Path.GetFullPath(fullPath));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }

        if (relative == ".")
        {
            return false;
        }

        var segments = relative.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (segments.Length == 0 || segments[0] == "..")
        {
            return false;
        }

        var rootInLayer = RootIsInLayer(root);

        for (var index = 0; index < segments.Length; index++)
        {
            var inLayer = rootInLayer
                || segments.Take(index).Any(segment => LayerFolders.Contains(segment));

            if (inLayer)
            {
                continue;
            }

            if (index == 0
                && (string.Equals(segments[index], ".git", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(segments[index], ".agents", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            if (SkippedEverywhere.Contains(segments[index]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the walk root itself sits in or under a module layer folder, so every path under it stays walked.</summary>
    /// <param name="root">The walk root path.</param>
    /// <returns>True when the root ends at a layer folder or holds a layer folder under a <c>Modules</c> folder.</returns>
    private static bool RootIsInLayer(string root)
    {
        var segments = root.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (segments.Length == 0)
        {
            return false;
        }

        if (LayerFolders.Contains(segments[^1]))
        {
            return true;
        }

        var modulesAt = -1;

        for (var index = 0; index < segments.Length; index++)
        {
            if (string.Equals(segments[index], "Modules", StringComparison.Ordinal))
            {
                modulesAt = index;
            }
        }

        return modulesAt >= 0
            && segments.Skip(modulesAt + 1).Any(segment => LayerFolders.Contains(segment));
    }

    /// <summary>
    ///     Every file under a directory, recursively, in a stable order.
    /// </summary>
    /// <param name="directory">The directory to walk, recursively.</param>
    /// <returns>Every file under the directory in ordinal path order, or an empty list when the directory does not exist.</returns>
    public static IReadOnlyList<string> Files(string directory) => Walk(directory, null);

    /// <summary>
    ///     Every file matching one of several extensions under a directory.
    /// </summary>
    /// <param name="directory">The directory to walk, recursively.</param>
    /// <param name="extensions">The file extensions to keep, matched without regard to case.</param>
    /// <returns>Every file under the directory whose name ends in one of the extensions, in ordinal path order.</returns>
    public static IReadOnlyList<string> Files(string directory, params string[] extensions)
    {
        if (extensions.Length == 0)
        {
            return [];
        }

        return Walk(directory, extensions);
    }

    /// <summary>
    ///     Every file under a directory, skipping every skipped folder, in a stable order.
    ///     The walk is repeated on every call and never reads the folders it leaves out.
    /// </summary>
    /// <param name="directory">The directory to walk, recursively.</param>
    /// <param name="extensions">The file endings to keep, or null to keep every file.</param>
    /// <returns>The collected files in ordinal path order, or an empty list when the directory does not exist.</returns>
    private static List<string> Walk(string directory, string[]? extensions)
    {
        if (!Directory.Exists(directory))
        {
            return [];
        }

        var files = new List<string>();
        var pending = new Stack<string>();
        pending.Push(directory);
        // Skip no attributes: on Linux and macOS every dotfile counts as hidden, and
        // hidden files and folders walk like every other file.
        var options = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = false, AttributesToSkip = 0 };

        while (pending.Count > 0)
        {
            var folder = pending.Pop();

            try
            {
                foreach (var file in Directory.EnumerateFiles(folder, "*", options))
                {
                    if (extensions is null || extensions.Any(extension => file.EndsWith(extension, StringComparison.OrdinalIgnoreCase)))
                    {
                        files.Add(file);
                    }
                }

                foreach (var child in Directory.EnumerateDirectories(folder, "*", options))
                {
                    if (!IsSkippedAt(directory, child))
                    {
                        pending.Push(child);
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A folder that cannot be read holds no readable file; the rest of the tree still counts.
            }
        }

        files.Sort(StringComparer.Ordinal);

        return files.Distinct(StringComparer.Ordinal).ToList();
    }

    /// <summary>
    ///     Every file under a directory that matches one of the include patterns and none of the exclude patterns, in a stable order.
    /// </summary>
    /// <param name="directory">The directory to walk, recursively.</param>
    /// <param name="includes">The glob patterns a file matches to be collected.</param>
    /// <param name="excludes">The glob patterns that leave a file out, or null for none.</param>
    /// <param name="comparison">How patterns compare against file names.</param>
    /// <returns>Every matching file under the directory in ordinal path order, or an empty list when the directory does not exist.</returns>
    public static IReadOnlyList<string> Match(string directory, IEnumerable<string> includes, IEnumerable<string>? excludes = null, StringComparison comparison = StringComparison.OrdinalIgnoreCase)
    {
        if (!Directory.Exists(directory))
        {
            return [];
        }

        var matcher = new Matcher(comparison);
        matcher.AddIncludePatterns(includes);

        if (excludes is not null)
        {
            matcher.AddExcludePatterns(excludes);
        }

        var found = matcher.Execute(new DirectoryInfoWrapper(new DirectoryInfo(directory)))
            .Files
            .Select(match => Path.Combine(directory, match.Path.Replace('/', Path.DirectorySeparatorChar)))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        found.Sort(StringComparer.Ordinal);

        return found;
    }
}
