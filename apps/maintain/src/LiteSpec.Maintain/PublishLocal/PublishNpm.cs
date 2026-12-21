using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace LiteSpec.Maintain.PublishLocal;

/// <summary>
///     The npm packs behind <c>litespec-maintain publish-local</c>: the tarball names,
///     the package version stamping, and the consumer package.json rewrites.
/// </summary>
/// <follows>litespec/core/release#run-one-litespec-build</follows>
static class PublishNpm
{
    /// <summary>The LiteSpec Svelte lint package.</summary>
    internal const string LintPackage = "@litespec/eslint-plugin";

    /// <summary>The pnpm workspace file a consumer root may hold.</summary>
    internal const string WorkspaceFile = "pnpm-workspace.yaml";

    /// <summary>The overrides key that starts a pnpm overrides block or flow map.</summary>
    static readonly Regex OverridesStart = new(
        """^\s*["']?(overrides|pnpm\.overrides)["']?\s*:\s*(?<rest>.*)$""",
        RegexOptions.Compiled);

    /// <summary>The dependency sections a consumer package.json rewrite covers.</summary>
    static readonly string[] DependencySections = ["dependencies", "devDependencies", "peerDependencies", "optionalDependencies"];

    /// <summary>Gets the npm package names the command packs, in pack order.</summary>
    internal static IReadOnlyList<string> PackageNames { get; } = [LintPackage];

    /// <summary>The absolute folder of one npm package in the checkout.</summary>
    /// <param name="root">The LiteSpec repository root the command packs from.</param>
    /// <param name="package">The npm package name.</param>
    /// <returns>The absolute package folder.</returns>
    /// <exception cref="InvalidOperationException">The package name is not one the command packs.</exception>
    internal static string PackageDirectory(string root, string package) => package switch
    {
        LintPackage => Path.Combine(root, "apps", "eslint-plugin"),
        _ => throw new InvalidOperationException($"The npm package '{package}' is not one the command packs."),
    };

    /// <summary>The npm feed folder under a package feed.</summary>
    /// <param name="feed">The absolute package feed folder.</param>
    /// <returns>The absolute npm feed folder.</returns>
    internal static string NpmFeedFor(string feed) => Path.Combine(feed, "npm");

    /// <summary>The tarball file name for a scoped package at a version.</summary>
    /// <param name="packageName">The npm package name, such as @litespec/eslint-plugin.</param>
    /// <param name="version">The dev version the tarball carries.</param>
    /// <returns>The tarball file name, such as litespec-eslint-plugin-7.0.0-dev.42.tgz.</returns>
    internal static string TarballFileName(string packageName, string version)
    {
        var bare = packageName.StartsWith('@')
            ? packageName[1..].Replace("/", "-", StringComparison.Ordinal)
            : packageName.Replace("/", "-", StringComparison.Ordinal);

        return $"{bare}-{version}.tgz";
    }

    /// <summary>The absolute tarball path in the npm feed.</summary>
    /// <param name="npmFeed">The absolute npm feed folder.</param>
    /// <param name="packageName">The npm package name.</param>
    /// <param name="version">The dev version the tarball carries.</param>
    /// <returns>The absolute tarball path.</returns>
    internal static string TarballPath(string npmFeed, string packageName, string version) =>
        Path.Combine(npmFeed, TarballFileName(packageName, version));

    /// <summary>The file: reference from a consumer package to a tarball.</summary>
    /// <param name="packageDir">The absolute folder holding the consumer package.json.</param>
    /// <param name="tarballPath">The absolute tarball path.</param>
    /// <returns>The file: reference with forward-slash segments.</returns>
    internal static string FileReference(string packageDir, string tarballPath)
    {
        var relative = Path.GetRelativePath(packageDir, tarballPath);

        if (Path.IsPathRooted(relative))
        {
            return "file:" + tarballPath.Replace(Path.DirectorySeparatorChar, '/');
        }

        return "file:" + relative.Replace(Path.DirectorySeparatorChar, '/');
    }

    /// <summary>Whether a package.json names a LiteSpec npm package in a dependency section.</summary>
    /// <param name="text">The package.json text.</param>
    /// <returns>True when a dependency section names one of the LiteSpec npm packages.</returns>
    /// <exception cref="InvalidOperationException">The text is not valid JSON or holds no object.</exception>
    internal static bool NamesNpmPackage(string text)
    {
        var root = ParsePackage(text);

        foreach (var section in DependencySections)
        {
            if (root[section] is not JsonObject dependencies)
            {
                continue;
            }

            foreach (var package in PackageNames)
            {
                if (dependencies[package] is not null)
                {
                    return true;
                }
            }
        }

        if (root["pnpm"] is JsonObject pnpm && pnpm["overrides"] is JsonObject overrides)
        {
            foreach (var package in PackageNames)
            {
                if (overrides[package] is JsonValue pinned
                    && pinned.TryGetValue<string>(out var stated)
                    && stated.StartsWith("file:", StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Sets the version a package.json states.</summary>
    /// <param name="text">The package.json text.</param>
    /// <param name="version">The version to state.</param>
    /// <returns>The package.json text and whether it changed.</returns>
    /// <exception cref="InvalidOperationException">The text is not valid JSON or holds no object.</exception>
    internal static (string Text, bool Changed) SetPackageVersion(string text, string version)
    {
        var root = ParsePackage(text);

        if (root["version"] is JsonValue current
            && current.TryGetValue<string>(out var pinned)
            && pinned == version)
        {
            return (text, false);
        }

        root["version"] = version;

        return (root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n", true);
    }

    /// <summary>Rewrites the LiteSpec npm dependencies a package.json states to file: tarball paths.</summary>
    /// <param name="text">The package.json text.</param>
    /// <param name="packageDir">The absolute folder holding the package.json.</param>
    /// <param name="tarballsByPackage">Each LiteSpec npm package with its absolute tarball path.</param>
    /// <returns>The package.json text and whether it changed.</returns>
    /// <exception cref="InvalidOperationException">The text is not valid JSON or holds no object.</exception>
    internal static (string Text, bool Changed) SetNpmReferences(
        string text,
        string packageDir,
        IReadOnlyDictionary<string, string> tarballsByPackage)
    {
        var root = ParsePackage(text);
        var changed = false;

        foreach (var section in DependencySections)
        {
            if (root[section] is not JsonObject dependencies)
            {
                continue;
            }

            foreach (var (package, tarball) in tarballsByPackage)
            {
                if (dependencies[package] is null)
                {
                    continue;
                }

                string? current = null;

                if (dependencies[package] is JsonValue value && value.TryGetValue<string>(out var stated))
                {
                    current = stated;
                }

                var reference = FileReference(packageDir, tarball);

                if (current == reference)
                {
                    continue;
                }

                dependencies[package] = reference;
                changed = true;
            }
        }

        if (root["pnpm"] is JsonObject pnpm && pnpm["overrides"] is JsonObject overrides)
        {
            foreach (var (package, tarball) in tarballsByPackage)
            {
                if (overrides[package] is not JsonValue pinned
                    || !pinned.TryGetValue<string>(out var stated)
                    || !stated.StartsWith("file:", StringComparison.Ordinal))
                {
                    continue;
                }

                var reference = FileReference(packageDir, tarball);

                if (stated == reference)
                {
                    continue;
                }

                overrides[package] = reference;
                changed = true;
            }
        }

        if (!changed)
        {
            return (text, false);
        }

        return (root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n", true);
    }

    /// <summary>Every package.json file under the consumer.</summary>
    /// <param name="consumer">The absolute consumer folder.</param>
    /// <returns>The absolute paths of the files found; folders that cannot be read are skipped.</returns>
    internal static List<string> NpmPackageFiles(string consumer)
    {
        return SourceTree.Files(consumer, static name => name.Equals("package.json", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The ESLint cache file name a consumer install may leave behind.</summary>
    internal const string EslintCacheFile = ".eslintcache";

    /// <summary>The folder names a cache clear never looks inside, because they hold installed or built files.</summary>
    static readonly string[] CacheExcludedFolders = ["node_modules", ".git", "bin", "obj", "dist"];

    /// <summary>Deletes the ESLint cache in the consumer root and in each matched package folder.</summary>
    /// <param name="consumer">The absolute consumer folder.</param>
    /// <param name="npmFiles">The matched npm files, such as the package.json files and the workspace file a plan rewrote or found current.</param>
    /// <returns>The sorted absolute paths of the cache files removed; a cache that cannot be removed is skipped.</returns>
    internal static IReadOnlyList<string> ClearEslintCaches(string consumer, IEnumerable<string> npmFiles)
    {
        ArgumentNullException.ThrowIfNull(consumer);
        ArgumentNullException.ThrowIfNull(npmFiles);

        if (string.IsNullOrWhiteSpace(consumer))
        {
            return [];
        }

        var consumerFull = Path.GetFullPath(consumer);
        var folders = new HashSet<string>(StringComparer.Ordinal) { consumerFull };

        foreach (var file in npmFiles)
        {
            if (string.IsNullOrWhiteSpace(file)
                || !Path.GetFileName(file).Equals("package.json", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var folder = Path.GetDirectoryName(file);

            if (string.IsNullOrWhiteSpace(folder))
            {
                continue;
            }

            var folderFull = Path.GetFullPath(folder);
            var relative = Path.GetRelativePath(consumerFull, folderFull);

            if (Path.IsPathRooted(relative)
                || relative.Equals("..", StringComparison.Ordinal)
                || relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                || relative.StartsWith($"..{Path.AltDirectorySeparatorChar}", StringComparison.Ordinal))
            {
                continue;
            }

            var segments = relative.Split(
                [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                StringSplitOptions.RemoveEmptyEntries);

            if (segments.Any(segment => CacheExcludedFolders.Contains(segment, StringComparer.OrdinalIgnoreCase)))
            {
                continue;
            }

            folders.Add(folderFull);
        }

        var removed = new List<string>();

        foreach (var folder in folders)
        {
            var cache = Path.Combine(folder, EslintCacheFile);

            if (!File.Exists(cache))
            {
                continue;
            }

            try
            {
                File.Delete(cache);
                removed.Add(cache);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A cache that cannot be removed must not fail the publish; the next lint run rebuilds it.
            }
        }

        removed.Sort(StringComparer.Ordinal);

        return removed;
    }

    /// <summary>Whether a pnpm workspace file pins a LiteSpec npm package to a file: tarball in its overrides.</summary>
    /// <param name="text">The pnpm-workspace.yaml text.</param>
    /// <returns>True when an overrides entry names a LiteSpec npm package with a file: value.</returns>
    internal static bool NamesWorkspaceOverride(string text) => WorkspaceOverrideValues(text).Count > 0;

    /// <summary>Rewrites the file: tarball an overrides entry pins a LiteSpec npm package to, line by line.</summary>
    /// <param name="text">The pnpm-workspace.yaml text.</param>
    /// <param name="packageDir">The absolute consumer folder holding the workspace file.</param>
    /// <param name="tarballsByPackage">Each LiteSpec npm package with its absolute tarball path.</param>
    /// <returns>The workspace file text and whether it changed; every other line, comment, and indentation stays untouched.</returns>
    internal static (string Text, bool Changed) SetWorkspaceReferences(
        string text,
        string packageDir,
        IReadOnlyDictionary<string, string> tarballsByPackage)
    {
        var values = WorkspaceOverrideValues(text);

        if (values.Count == 0)
        {
            return (text, false);
        }

        var lines = text.Split('\n');
        var changed = false;

        foreach (var (line, package, value, index, length) in values
            .OrderByDescending(entry => entry.Line)
            .ThenByDescending(entry => entry.Index))
        {
            if (!tarballsByPackage.TryGetValue(package, out var tarball))
            {
                continue;
            }

            var reference = FileReference(packageDir, tarball);

            if (value == reference)
            {
                continue;
            }

            var core = lines[line];
            lines[line] = core[..index] + reference + core[(index + length)..];
            changed = true;
        }

        return changed ? (string.Join("\n", lines), true) : (text, false);
    }

    /// <summary>Every overrides entry that pins a packed npm package to a file: value, with the span holding the value.</summary>
    /// <param name="text">The pnpm-workspace.yaml text.</param>
    /// <returns>Each entry with its line number, package, stated value, and the value span on that line.</returns>
    static List<(int Line, string Package, string Value, int Index, int Length)> WorkspaceOverrideValues(string text)
    {
        var values = new List<(int Line, string Package, string Value, int Index, int Length)>();
        var lines = text.Split('\n');
        var inBlock = false;
        var blockIndent = 0;
        var flowDepth = 0;

        for (var i = 0; i < lines.Length; i++)
        {
            var core = lines[i].TrimEnd('\r');

            if (string.IsNullOrWhiteSpace(core) || core.TrimStart().StartsWith('#'))
            {
                continue;
            }

            var indent = core.Length - core.TrimStart().Length;

            if (inBlock && indent <= blockIndent)
            {
                inBlock = false;
            }

            if (flowDepth == 0 && OverridesStart.Match(core) is { Success: true } start)
            {
                var rest = start.Groups["rest"].Value.TrimStart();

                if (rest.Length == 0 || rest.StartsWith('#'))
                {
                    inBlock = true;
                    blockIndent = indent;
                }
                else if (rest.StartsWith('{'))
                {
                    ScanWorkspaceLine(core, i, anchored: false, values);
                    flowDepth = BraceBalance(rest);
                }

                continue;
            }

            if (inBlock)
            {
                ScanWorkspaceLine(core, i, anchored: true, values);
            }
            else if (flowDepth > 0)
            {
                ScanWorkspaceLine(core, i, anchored: false, values);
                flowDepth = Math.Max(0, flowDepth + BraceBalance(core));
            }
        }

        return values;
    }

    /// <summary>Adds every file: entry for a packed npm package on one workspace line to the values.</summary>
    /// <param name="core">The line without its line ending.</param>
    /// <param name="line">The line number.</param>
    /// <param name="anchored">Whether the entry must start the line after its indentation.</param>
    /// <param name="values">The entries found so far.</param>
    static void ScanWorkspaceLine(
        string core,
        int line,
        bool anchored,
        List<(int Line, string Package, string Value, int Index, int Length)> values)
    {
        foreach (var package in PackageNames)
        {
            var name = Regex.Escape(package);
            var pattern = (anchored ? "^\\s*(?:" : "(?:") + $"\"{name}\"|'{name}'|{name}" + ")\\s*:\\s*(?<q>[\"']?)(?<val>file:[^\"'\\s,}]+)\\k<q>";
            var match = Regex.Match(core, pattern);

            if (match.Success)
            {
                var value = match.Groups["val"];
                values.Add((line, package, value.Value, value.Index, value.Length));
            }
        }
    }

    /// <summary>The net count of opening over closing braces on one line.</summary>
    /// <param name="line">The line text.</param>
    /// <returns>Opening braces minus closing braces.</returns>
    static int BraceBalance(string line)
    {
        var balance = 0;

        foreach (var character in line)
        {
            if (character == '{')
            {
                balance++;
            }
            else if (character == '}')
            {
                balance--;
            }
        }

        return balance;
    }

    /// <summary>Parses a package.json file.</summary>
    /// <param name="text">The package.json text.</param>
    /// <returns>The parsed package object.</returns>
    /// <exception cref="InvalidOperationException">The text is not valid JSON or holds no object.</exception>
    static JsonObject ParsePackage(string text)
    {
        JsonNode? root;

        try
        {
            root = JsonNode.Parse(text);
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException($"The package file is not valid JSON: {exception.Message}", exception);
        }

        if (root as JsonObject is not JsonObject package)
        {
            throw new InvalidOperationException("The package file holds no object to update the LiteSpec packages in.");
        }

        return package;
    }
}
