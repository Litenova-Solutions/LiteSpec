using System.Collections.Concurrent;
using System.Text;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>
///     Copies a model fixture to a fresh temporary folder and applies a broken overlay.
///     Fixture bytes and folder lists are read from disk once and kept in memory, so a
///     prepare writes from the buffer instead of enumerating and re-reading the fixture;
///     the committed fixture files themselves are only ever read, never written.
/// </summary>
static class ModelFixture
{
    /// <summary>Reads every fixture and overlay once, by folder name.</summary>
    static readonly ConcurrentDictionary<string, Snapshot> Cache = new(StringComparer.Ordinal);

    /// <summary>Copies <c>Fixtures/Model/&lt;fixture&gt;</c> to a fresh temp folder, then overlays <c>broken/&lt;overlay&gt;</c> when one is named.</summary>
    /// <param name="fixtureName">The fixture to copy, <c>small</c> or <c>large</c>.</param>
    /// <param name="overlayName">The broken overlay to apply, or <c>null</c> for a clean fixture.</param>
    /// <returns>The temp folder holding the prepared fixture; the caller deletes it.</returns>
    public static TempFolder Prepare(string fixtureName, string? overlayName = null)
    {
        var temp = TestCli.Temp("model-cases");
        try
        {
            WriteSnapshot(For(fixtureName, TestCli.Fixture($"Model/{fixtureName}")), temp.Path);
            if (overlayName is not null)
            {
                ApplyOverlay(overlayName, temp.Path);
            }

            return temp;
        }
        catch
        {
            temp.Dispose();
            throw;
        }
    }

    /// <summary>The cached snapshot of one fixture folder, read from disk on first use.</summary>
    /// <param name="key">The cache key: the fixture name, or the overlay name under <c>broken/</c>.</param>
    /// <param name="source">The fixture folder on disk.</param>
    /// <returns>The snapshot of the folder.</returns>
    static Snapshot For(string key, string source) =>
        Cache.GetOrAdd(key, _ => Load(source));

    /// <summary>Reads one fixture folder: its subfolders and every file's bytes, in path order.</summary>
    /// <param name="source">The fixture folder on disk.</param>
    /// <returns>The snapshot of the folder.</returns>
    static Snapshot Load(string source) =>
        new(
            [.. Directory.GetDirectories(source, "*", SearchOption.AllDirectories)
                .Select(directory => Path.GetRelativePath(source, directory))
                .OrderBy(relative => relative, StringComparer.Ordinal)],
            [.. Directory.GetFiles(source, "*", SearchOption.AllDirectories)
                .OrderBy(file => Path.GetRelativePath(source, file), StringComparer.Ordinal)
                .Select(file => (Path.GetRelativePath(source, file), File.ReadAllBytes(file)))]);

    /// <summary>Writes one snapshot into a folder: its subfolders first, then every file's bytes.</summary>
    /// <param name="snapshot">The snapshot to write.</param>
    /// <param name="target">The folder to write into.</param>
    static void WriteSnapshot(Snapshot snapshot, string target)
    {
        var created = new HashSet<string>(StringComparer.Ordinal) { target };

        foreach (var directory in snapshot.Directories)
        {
            var path = Path.Combine(target, directory);
            Directory.CreateDirectory(path);
            created.Add(path);
        }

        foreach (var file in snapshot.Files)
        {
            var destination = Path.Combine(target, file.RelativePath);
            var parent = Path.GetDirectoryName(destination);

            if (parent is not null && !created.Contains(parent))
            {
                Directory.CreateDirectory(parent);
                created.Add(parent);
            }

            File.WriteAllBytes(destination, file.Bytes);
        }
    }

    // Copies the overlay files over the fixture, skipping DELETES.txt itself,
    // then deletes the paths DELETES.txt lists, one per line.
    static void ApplyOverlay(string overlayName, string target)
    {
        var snapshot = For($"broken/{overlayName}", TestCli.Fixture($"Model/broken/{overlayName}"));

        var created = new HashSet<string>(StringComparer.Ordinal) { target };

        foreach (var directory in snapshot.Directories)
        {
            var path = Path.Combine(target, directory);
            Directory.CreateDirectory(path);
            created.Add(path);
        }

        foreach (var (relative, bytes) in snapshot.Files)
        {
            if (relative == "DELETES.txt")
            {
                continue;
            }

            var destination = Path.Combine(target, relative);
            var parent = Path.GetDirectoryName(destination);

            if (parent is not null && !created.Contains(parent))
            {
                Directory.CreateDirectory(parent);
                created.Add(parent);
            }

            File.WriteAllBytes(destination, bytes);
        }

        var deletes = snapshot.Files.FirstOrDefault(file => file.RelativePath == "DELETES.txt");

        if (deletes.Bytes is null)
        {
            return;
        }

        foreach (var line in Encoding.UTF8.GetString(deletes.Bytes).Split('\n'))
        {
            var relative = line.Trim();
            if (relative.Length == 0)
            {
                continue;
            }

            File.Delete(Path.Combine(target, relative.Replace('/', Path.DirectorySeparatorChar)));
        }
    }

    /// <summary>One fixture folder held in memory: its subfolders and every file's bytes.</summary>
    /// <param name="Directories">The subfolders, relative to the fixture folder.</param>
    /// <param name="Files">Every file, by its relative path and its bytes.</param>
    sealed record Snapshot(string[] Directories, (string RelativePath, byte[] Bytes)[] Files);

    /// <summary>
    ///     Removes the <c>transitions</c> field from the record file of one lending aggregate page, so a
    ///     test can start from an aggregate whose lifecycle is not yet written. The page's approval reopens,
    ///     so a test that runs the check stamps the aggregate again.
    /// </summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="folder">The aggregate's folder under <c>.litespec/behavior/modules/lending</c>, such as <c>loans</c>.</param>
    public static void RemoveTransitions(string root, string folder)
    {
        var page = Path.Combine(root, ".litespec", "behavior", "modules", "lending", folder, "aggregate.yaml");
        var record = JsonNode.Parse(YamlText.Parse(File.ReadAllText(page)).ToJson())!.AsObject();

        record.Remove("transitions");

        File.WriteAllText(page, RecordFile.Write(record));
    }
}
