using System.Text;
using System.Text.Json;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Cache;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Model;

/// <summary>
///     Pre-build metadata cache for <c>litespec check</c>: hashes file paths, UTC mtime ticks,
///     and byte lengths across the scoped YAML and backend files before constructing
///     <see cref="ProjectModel" />, returning the exact cached stdout and exit code in tens of
///     milliseconds when nothing in scope changed.
/// </summary>
/// <follows>litespec/core/model#mark-every-check-with-its-level</follows>
internal static class FastCheckCache
{
    /// <summary>Cache schema version stamped into every fast-check key.</summary>
    private const string CacheVersion = "fast-check-v1";

    /// <summary>Computes a stable cache file key and a live stat signature for the current check scope.</summary>
    /// <param name="config">The loaded consumer configuration.</param>
    /// <param name="onlyModule">Optional <c>--module</c> filter.</param>
    /// <param name="onlyPaths">Optional <c>--only-paths</c> filter.</param>
    /// <param name="release">Whether <c>--release</c> was passed.</param>
    /// <param name="json">Whether JSON output was requested.</param>
    /// <param name="tier">Optional tier stage filter.</param>
    /// <param name="brief">Whether brief repair packets were requested.</param>
    /// <param name="groupBy">Optional grouping mode.</param>
    /// <param name="noSemanticCompile">Whether semantic compilation was disabled.</param>
    /// <returns>The scope key and current filesystem stat signature.</returns>
    internal static (string ScopeKey, string Signature) ComputeKeyAndSignature(
        ConsumerConfig config,
        string? onlyModule,
        IReadOnlyList<string> onlyPaths,
        bool release,
        bool json,
        string? tier,
        bool brief,
        string? groupBy,
        bool noSemanticCompile)
    {
        var scopeDescriptor = string.Join(
            "|",
            CacheVersion,
            Checker.FindingsCacheVersion,
            LiteSpecHome.Version ?? "dev",
            onlyModule ?? string.Empty,
            string.Join(",", onlyPaths),
            release ? "1" : "0",
            json ? "1" : "0",
            tier ?? string.Empty,
            brief ? "1" : "0",
            groupBy ?? string.Empty,
            noSemanticCompile ? "1" : "0");
        var scopeKey = ModelCacheStore.HashText(scopeDescriptor)[..24];

        var sb = new StringBuilder(16 * 1024);
        sb.Append(scopeDescriptor).Append('\n');

        var projectFile = ConsumerRoot.ProjectFile(config.Root);
        AppendFileStat(sb, config.Root, projectFile);

        foreach (var root in config.RecordRoots)
        {
            AppendDirectoryStats(sb, config.Root, root, static ext =>
                ext.Equals(".yaml", StringComparison.OrdinalIgnoreCase)
                || ext.Equals(".md", StringComparison.OrdinalIgnoreCase));
        }

        if (onlyModule is { Length: > 0 })
        {
            foreach (var root in config.ModulesRoots)
            {
                if (SourceRoots.IsSingleModulesProject(root)
                    || (SourceRoots.ModuleNameOf(root) is { Length: > 0 } owner && ModelOptions.ModuleMatches(owner, onlyModule)))
                {
                    AppendDirectoryStats(sb, config.Root, root, IsCodeOrProjectFile);
                }
            }

            foreach (var testRoot in config.TestRoots)
            {
                if (MatchesModuleSegment(testRoot, onlyModule))
                {
                    AppendDirectoryStats(sb, config.Root, testRoot, IsCodeOrProjectFile);
                }
            }
        }
        else
        {
            foreach (var root in SourceRoots.BackendRoots(config))
            {
                AppendDirectoryStats(sb, config.Root, root, IsCodeOrProjectFile);
            }

            foreach (var testRoot in config.TestRoots)
            {
                AppendDirectoryStats(sb, config.Root, testRoot, IsCodeOrProjectFile);
            }

            foreach (var frontend in config.Frontends)
            {
                AppendDirectoryStats(sb, config.Root, frontend.Path, static ext =>
                    ext.Equals(".ts", StringComparison.OrdinalIgnoreCase)
                    || ext.Equals(".svelte", StringComparison.OrdinalIgnoreCase)
                    || ext.Equals(".json", StringComparison.OrdinalIgnoreCase));
            }
        }

        return (scopeKey, ModelCacheStore.HashText(sb.ToString()));
    }

    /// <summary>Tries to read a cached check result whose stat signature matches <paramref name="expectedSignature" />.</summary>
    /// <param name="consumerRoot">The consumer repository root.</param>
    /// <param name="scopeKey">The hashed scope cache key.</param>
    /// <param name="expectedSignature">The current stat signature.</param>
    /// <param name="exitCode">Receives the cached exit code.</param>
    /// <param name="output">Receives the cached stdout text.</param>
    /// <returns>True on a valid cache hit; otherwise false.</returns>
    internal static bool TryRead(
        string consumerRoot,
        string scopeKey,
        string expectedSignature,
        out int exitCode,
        out string output)
    {
        exitCode = 0;
        output = string.Empty;

        var path = CachePath(consumerRoot, scopeKey);
        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            using var stream = File.OpenRead(path);
            using var document = JsonDocument.Parse(stream);
            var root = document.RootElement;
            if (!root.TryGetProperty("signature", out var sigProp)
                || !string.Equals(sigProp.GetString(), expectedSignature, StringComparison.Ordinal)
                || !root.TryGetProperty("exitCode", out var exitProp)
                || !root.TryGetProperty("output", out var outProp))
            {
                return false;
            }

            exitCode = exitProp.GetInt32();
            output = outProp.GetString() ?? string.Empty;
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return false;
        }
    }

    /// <summary>Atomically writes a check result keyed by <paramref name="scopeKey" /> and <paramref name="signature" />.</summary>
    /// <param name="consumerRoot">The consumer repository root.</param>
    /// <param name="scopeKey">The hashed scope cache key.</param>
    /// <param name="signature">The current stat signature.</param>
    /// <param name="exitCode">The command exit code.</param>
    /// <param name="output">The rendered stdout output.</param>
    internal static void Write(
        string consumerRoot,
        string scopeKey,
        string signature,
        int exitCode,
        string output)
    {
        try
        {
            var path = CachePath(consumerRoot, scopeKey);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temp = path + "." + Environment.ProcessId + ".tmp";

            using (var stream = File.Create(temp))
            using (var writer = new Utf8JsonWriter(stream))
            {
                writer.WriteStartObject();
                writer.WriteString("signature", signature);
                writer.WriteNumber("exitCode", exitCode);
                writer.WriteString("output", output);
                writer.WriteEndObject();
            }

            File.Move(temp, path, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Cache write failures are non-fatal.
        }
    }

    /// <summary>Returns the cache file path for one scope key under <c>.litespec/.cache/</c>.</summary>
    /// <param name="consumerRoot">The consumer repository root.</param>
    /// <param name="scopeKey">The scope key.</param>
    /// <returns>The full cache file path.</returns>
    private static string CachePath(string consumerRoot, string scopeKey) =>
        Path.Combine(consumerRoot, ModelCacheStore.RelativeDirectory, $"fast-check-{scopeKey}.json");

    /// <summary>Returns true for C# source or MSBuild project files.</summary>
    /// <param name="ext">The file extension including leading dot.</param>
    /// <returns>True when the extension affects .NET check results.</returns>
    private static bool IsCodeOrProjectFile(string ext) =>
        ext.Equals(".cs", StringComparison.OrdinalIgnoreCase)
        || ext.Equals(".csproj", StringComparison.OrdinalIgnoreCase)
        || ext.Equals(".props", StringComparison.OrdinalIgnoreCase);

    /// <summary>Returns true when any path segment or dotted project segment matches <paramref name="onlyModule" />.</summary>
    /// <param name="root">The directory path.</param>
    /// <param name="onlyModule">The target module name.</param>
    /// <returns>True when the path belongs to the module.</returns>
    private static bool MatchesModuleSegment(string root, string onlyModule)
    {
        var normalized = root.Replace('\\', '/').TrimEnd('/');
        foreach (var segment in normalized.Split('/'))
        {
            if (ModelOptions.ModuleMatches(segment, onlyModule))
            {
                return true;
            }

            foreach (var part in segment.Split('.'))
            {
                if (ModelOptions.ModuleMatches(part, onlyModule))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Appends one file's relative path, mtime ticks, and length to the signature builder.</summary>
    /// <param name="sb">The target string builder.</param>
    /// <param name="root">The consumer repository root.</param>
    /// <param name="filePath">The absolute file path.</param>
    private static void AppendFileStat(StringBuilder sb, string root, string filePath)
    {
        if (!File.Exists(filePath))
        {
            return;
        }

        var info = new FileInfo(filePath);
        sb.Append(Path.GetRelativePath(root, filePath).Replace('\\', '/'))
            .Append('|')
            .Append(info.LastWriteTimeUtc.Ticks)
            .Append('|')
            .Append(info.Length)
            .Append('\n');
    }

    /// <summary>Recursively collects sorted file stats under <paramref name="directory" /> skipping build/cache directories.</summary>
    /// <param name="sb">The target string builder.</param>
    /// <param name="consumerRoot">The consumer repository root.</param>
    /// <param name="directory">The root directory to enumerate.</param>
    /// <param name="acceptExtension">Predicate filtering relevant file extensions.</param>
    private static void AppendDirectoryStats(
        StringBuilder sb,
        string consumerRoot,
        string directory,
        Func<string, bool> acceptExtension)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            return;
        }

        var collected = new List<(string Relative, long Ticks, long Length)>();
        var stack = new Stack<string>();
        stack.Push(directory);

        while (stack.Count > 0)
        {
            var current = stack.Pop();
            IEnumerable<string> subDirs;
            try
            {
                subDirs = Directory.EnumerateDirectories(current);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var sub in subDirs)
            {
                var name = Path.GetFileName(sub);
                if (IsSkippedDirectory(name))
                {
                    continue;
                }

                stack.Push(sub);
            }

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(current);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var file in files)
            {
                var ext = Path.GetExtension(file);
                if (!acceptExtension(ext))
                {
                    continue;
                }

                try
                {
                    var info = new FileInfo(file);
                    collected.Add((Path.GetRelativePath(consumerRoot, file).Replace('\\', '/'), info.LastWriteTimeUtc.Ticks, info.Length));
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // Skip transient unreadable files.
                }
            }
        }

        collected.Sort(static (left, right) => string.CompareOrdinal(left.Relative, right.Relative));
        foreach (var item in collected)
        {
            sb.Append(item.Relative)
                .Append('|')
                .Append(item.Ticks)
                .Append('|')
                .Append(item.Length)
                .Append('\n');
        }
    }

    /// <summary>Returns true for directories excluded from stat hashing.</summary>
    /// <param name="name">The directory leaf name.</param>
    /// <returns>True when the directory should be skipped.</returns>
    private static bool IsSkippedDirectory(string name) =>
        name.Equals("bin", StringComparison.OrdinalIgnoreCase)
        || name.Equals("obj", StringComparison.OrdinalIgnoreCase)
        || name.Equals("node_modules", StringComparison.OrdinalIgnoreCase)
        || name.Equals(".git", StringComparison.OrdinalIgnoreCase)
        || name.Equals(".cache", StringComparison.OrdinalIgnoreCase)
        || name.Equals("generated", StringComparison.OrdinalIgnoreCase)
        || name.Equals("model", StringComparison.OrdinalIgnoreCase)
        || name.Equals("book", StringComparison.OrdinalIgnoreCase)
        || name.Equals("TestResults", StringComparison.OrdinalIgnoreCase);
}
