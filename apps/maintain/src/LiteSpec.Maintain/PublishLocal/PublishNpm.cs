using System.Text.Json;
using System.Text.Json.Nodes;

namespace LiteSpec.Maintain.PublishLocal;

/// <summary>
///     The npm packs behind <c>litespec-maintain publish-local</c>: the tarball names,
///     the package version stamping, and the consumer package.json rewrites.
/// </summary>
/// <follows>litespec/core/release#run-one-litespec-build</follows>
static class PublishNpm
{
    /// <summary>The LiteSpec Svelte page type package.</summary>
    internal const string UiPackage = "@litespec/ui-svelte";

    /// <summary>The LiteSpec Svelte lint package.</summary>
    internal const string LintPackage = "@litespec/eslint-plugin";

    /// <summary>The dependency sections a consumer package.json rewrite covers.</summary>
    static readonly string[] DependencySections = ["dependencies", "devDependencies", "peerDependencies", "optionalDependencies"];

    /// <summary>Gets the npm package names the command packs, in pack order.</summary>
    internal static IReadOnlyList<string> PackageNames { get; } = [UiPackage, LintPackage];

    /// <summary>The absolute folder of one npm package in the checkout.</summary>
    /// <param name="root">The LiteSpec repository root the command packs from.</param>
    /// <param name="package">The npm package name.</param>
    /// <returns>The absolute package folder.</returns>
    /// <exception cref="InvalidOperationException">The package name is not one the command packs.</exception>
    internal static string PackageDirectory(string root, string package) => package switch
    {
        UiPackage => Path.Combine(root, "apps", "ui-svelte"),
        LintPackage => Path.Combine(root, "apps", "eslint-plugin"),
        _ => throw new InvalidOperationException($"The npm package '{package}' is not one the command packs."),
    };

    /// <summary>The npm feed folder under a package feed.</summary>
    /// <param name="feed">The absolute package feed folder.</param>
    /// <returns>The absolute npm feed folder.</returns>
    internal static string NpmFeedFor(string feed) => Path.Combine(feed, "npm");

    /// <summary>The tarball file name for a scoped package at a version.</summary>
    /// <param name="packageName">The npm package name, such as @litespec/ui-svelte.</param>
    /// <param name="version">The dev version the tarball carries.</param>
    /// <returns>The tarball file name, such as litespec-ui-svelte-7.0.0-dev.42.tgz.</returns>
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
        var found = new List<string>();
        var waiting = new Stack<string>();
        waiting.Push(consumer);

        while (waiting.Count > 0)
        {
            var folder = waiting.Pop();
            string[] entries;

            try
            {
                entries = Directory.GetFileSystemEntries(folder);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var entry in entries)
            {
                bool folderEntry;

                try
                {
                    folderEntry = Directory.Exists(entry);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                if (folderEntry)
                {
                    var name = Path.GetFileName(entry);

                    if (name.Equals("node_modules", StringComparison.OrdinalIgnoreCase)
                        || name.Equals(".git", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    waiting.Push(entry);
                    continue;
                }

                if (Path.GetFileName(entry).Equals("package.json", StringComparison.OrdinalIgnoreCase))
                {
                    found.Add(entry);
                }
            }
        }

        return found;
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
