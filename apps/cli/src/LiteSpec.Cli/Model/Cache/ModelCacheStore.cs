using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;

namespace LiteSpec.Cli.Model.Cache;

/// <summary>
///     Content-hash cache stored under <c>.litespec/.cache/</c> keyed by SHA-256 of YAML records,
///     <c>project.yaml</c>, and source files. Uses reflection-free <see cref="Utf8JsonWriter" /> and
///     <see cref="JsonDocument" /> so it stays NativeAOT- and trim-safe. Safe to delete at any time;
///     corrupt or stale entries fall back cleanly to a cache miss. One compact manifest,
///     <c>file-index.json</c>, maps each normalized relative path to its length, write-time ticks and
///     content hash, so an unchanged file's hash comes from its stat alone instead of a fresh read:
///     <see cref="HashFileFast" /> trusts a matching length plus write-time pair as proof the content
///     still hashes to the stored digest, the same stat trust a version-control index makes.
/// </summary>
/// <follows>litespec/core/model#compute-proof-statuses-in-the-builder</follows>
internal sealed class ModelCacheStore
{
    /// <summary>The relative cache directory under a consumer repository root.</summary>
    internal const string RelativeDirectory = ".litespec/.cache";

    /// <summary>The cache format version bumped whenever serialized entry layouts change.</summary>
    internal const int CacheFormatVersion = 1;

    /// <summary>The file-index manifest format version.</summary>
    internal const int FileIndexFormatVersion = 1;

    /// <summary>The file name of the one stat-and-hash manifest under the cache directory.</summary>
    internal const string FileIndexFileName = "file-index.json";

    /// <summary>UTF-8 encoding without byte order mark.</summary>
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>The loaded file indexes by consumer root, shared by every store of that root in this process.</summary>
    private static readonly ConcurrentDictionary<string, FileIndex> Indexes = new(StringComparer.Ordinal);

    /// <summary>The stat-and-hash manifest of this store's root.</summary>
    private readonly FileIndex index;

    /// <summary>Initializes a new instance of the <see cref="ModelCacheStore" /> class.</summary>
    /// <param name="consumerRoot">The consumer repository root directory.</param>
    internal ModelCacheStore(string consumerRoot)
    {
        Root = consumerRoot;
        CacheDirectory = Path.Combine(consumerRoot, ".litespec", ".cache");
        var fullRoot = Path.GetFullPath(consumerRoot);
        index = Indexes.GetOrAdd(fullRoot, static root => new FileIndex(root));
    }

    /// <summary>Gets the consumer repository root directory.</summary>
    internal string Root { get; }

    /// <summary>Gets the absolute cache directory path (<c>&lt;root&gt;/.litespec/.cache</c>).</summary>
    internal string CacheDirectory { get; }

    /// <summary>Computes the lowercase hexadecimal SHA-256 hash of a UTF-8 string.</summary>
    /// <param name="content">The text content to hash.</param>
    /// <returns>The 64-character lowercase SHA-256 digest.</returns>
    internal static string HashText(string content)
    {
        var bytes = Sha256.Hash(Utf8NoBom.GetBytes(content));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    /// <summary>Computes the lowercase hexadecimal SHA-256 hash of a file on disk.</summary>
    /// <param name="filePath">The absolute file path.</param>
    /// <returns>The 64-character lowercase SHA-256 digest, or empty string if the file cannot be read.</returns>
    internal static string HashFile(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return string.Empty;
        }

        try
        {
            var bytes = Sha256.Hash(File.ReadAllBytes(filePath));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return string.Empty;
        }
    }

    /// <summary>Computes a combined SHA-256 digest over ordered (key, hash) pairs.</summary>
    /// <param name="entries">The ordered pairs to combine.</param>
    /// <returns>The 64-character lowercase SHA-256 digest.</returns>
    internal static string CombineHashes(IEnumerable<(string Key, string Hash)> entries)
    {
        var builder = new StringBuilder();
        builder.Append('v').Append(CacheFormatVersion).Append('\n');
        foreach (var (key, hash) in entries.OrderBy(item => item.Key, StringComparer.Ordinal))
        {
            builder.Append(key).Append('=').Append(hash).Append('\n');
        }

        return HashText(builder.ToString());
    }

    /// <summary>
    ///     Computes the hash of one file through the stat-and-hash manifest: when the file's length
    ///     and last-write-time ticks still match the manifest entry, the stored digest is returned
    ///     without opening or reading the file; otherwise the file is hashed once, the manifest entry
    ///     is refreshed, and the manifest is marked dirty for the next <see cref="FlushFileIndex" />.
    /// </summary>
    /// <param name="filePath">The file path, rooted or relative to the working directory.</param>
    /// <returns>The 64-character lowercase SHA-256 digest, or empty string if the file cannot be read.</returns>
    internal string HashFileFast(string filePath)
    {
        if (filePath.Length == 0)
        {
            return string.Empty;
        }

        string full;

        try
        {
            full = Path.GetFullPath(filePath);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return string.Empty;
        }

        var key = NormalizeKey(full);

        if (IsCacheFileKey(key))
        {
            // The cache's own output never enters the manifest: its changing bytes would churn
            // the index on every flush, and no input hash may key on tool output.
            return HashFile(full);
        }

        for (var attempt = 0; attempt < 2; attempt++)
        {
            if (!TryStat(full, out var length, out var ticks))
            {
                index.Remove(key);
                return string.Empty;
            }

            if (index.TryGet(key, length, ticks, out var cached))
            {
                return cached;
            }

            var hash = HashFile(full);

            if (hash.Length == 0)
            {
                return string.Empty;
            }

            if (!TryStat(full, out var afterLength, out var afterTicks) || afterLength != length || afterTicks != ticks)
            {
                // The file changed while it was hashed; the digest may not describe the stat it
                // would be stored under, so hash it again or return it uncached.
                continue;
            }

            index.Set(key, length, ticks, hash);
            return hash;
        }

        return HashFile(full);
    }

    /// <summary>Reads the manifest hash of one file when its current stat still matches the stored entry, without reading the file or marking the manifest dirty.</summary>
    /// <param name="filePath">The file path, rooted or relative to the working directory.</param>
    /// <param name="hash">The stored 64-character lowercase SHA-256 digest when the stat matches.</param>
    /// <returns>True when the manifest holds a matching entry; otherwise false.</returns>
    internal bool TryGetManifestHash(string filePath, out string hash)
    {
        hash = string.Empty;

        if (filePath.Length == 0)
        {
            return false;
        }

        string full;

        try
        {
            full = Path.GetFullPath(filePath);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }

        var key = NormalizeKey(full);

        return !IsCacheFileKey(key)
            && TryStat(full, out var length, out var ticks)
            && index.TryGet(key, length, ticks, out hash);
    }

    /// <summary>Writes the stat-and-hash manifest once when any fast hash refreshed an entry since it was loaded; a clean manifest writes nothing.</summary>
    internal void FlushFileIndex() => index.Flush();

    /// <summary>Attempts to read a cached JSON payload matching the expected content hash.</summary>
    /// <param name="bucket">The cache bucket subdirectory name (for example <c>records</c> or <c>syntax</c>).</param>
    /// <param name="key">The stable entry key (for example normalized relative path).</param>
    /// <param name="expectedHash">The expected SHA-256 content hash.</param>
    /// <param name="document">The parsed JSON envelope document (caller disposes); read <c>document.RootElement.GetProperty("payload")</c>.</param>
    /// <returns>True when a valid matching cache entry was read; otherwise false.</returns>
    internal bool TryReadJson(string bucket, string key, string expectedHash, out JsonDocument? document) =>
        TryReadEnvelope(EntryPath(bucket, key), expectedHash, out document);

    /// <summary>Attempts to read a cached JSON payload without comparing its stored hash, for a probe that verifies one input hash inside the payload itself.</summary>
    /// <param name="bucket">The cache bucket subdirectory name.</param>
    /// <param name="key">The stable entry key.</param>
    /// <param name="document">The parsed JSON envelope document (caller disposes); read <c>document.RootElement.GetProperty("payload")</c>.</param>
    /// <returns>True when a valid cache entry was read; otherwise false.</returns>
    internal bool TryReadJsonPayload(string bucket, string key, out JsonDocument? document) =>
        TryReadEnvelope(EntryPath(bucket, key), expectedHash: null, out document);

    /// <summary>Attempts to read one named cache file directly under the cache directory, matching the expected content hash.</summary>
    /// <param name="fileName">The cache file name (for example <c>screens.json</c>).</param>
    /// <param name="expectedHash">The expected SHA-256 content hash.</param>
    /// <param name="document">The parsed JSON envelope document (caller disposes); read <c>document.RootElement.GetProperty("payload")</c>.</param>
    /// <returns>True when a valid matching cache entry was read; otherwise false.</returns>
    internal bool TryReadCacheFile(string fileName, string expectedHash, out JsonDocument? document) =>
        TryReadEnvelope(CacheFilePath(fileName), expectedHash, out document);

    /// <summary>Writes a cached JSON payload atomically under <c>.litespec/.cache/&lt;bucket&gt;/</c>.</summary>
    /// <param name="bucket">The cache bucket subdirectory name.</param>
    /// <param name="key">The stable entry key.</param>
    /// <param name="contentHash">The SHA-256 content hash for this payload.</param>
    /// <param name="writePayload">Delegate that writes the <c>payload</c> JSON value.</param>
    internal void WriteJson(string bucket, string key, string contentHash, Action<Utf8JsonWriter> writePayload) =>
        WriteEnvelope(EntryPath(bucket, key), contentHash, writePayload);

    /// <summary>Writes a cached JSON payload atomically as one named file directly under the cache directory.</summary>
    /// <param name="fileName">The cache file name (for example <c>screens.json</c>).</param>
    /// <param name="contentHash">The SHA-256 content hash for this payload.</param>
    /// <param name="writePayload">Delegate that writes the <c>payload</c> JSON value.</param>
    internal void WriteCacheFile(string fileName, string contentHash, Action<Utf8JsonWriter> writePayload) =>
        WriteEnvelope(CacheFilePath(fileName), contentHash, writePayload);

    /// <summary>Attempts to read one JSON envelope file, comparing its stored hash when one is expected.</summary>
    /// <param name="path">The envelope file path.</param>
    /// <param name="expectedHash">The expected SHA-256 content hash, or null to skip the comparison.</param>
    /// <param name="document">The parsed JSON envelope document (caller disposes).</param>
    /// <returns>True when a valid cache entry was read; otherwise false.</returns>
    private bool TryReadEnvelope(string path, string? expectedHash, out JsonDocument? document)
    {
        document = null;

        if (expectedHash is { Length: 0 } || !File.Exists(path))
        {
            return false;
        }

        try
        {
            var raw = File.ReadAllBytes(path);
            var parsed = JsonDocument.Parse(raw);
            var root = parsed.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("version", out var versionNode)
                || versionNode.ValueKind != JsonValueKind.Number
                || !versionNode.TryGetInt32(out var version)
                || version != CacheFormatVersion
                || !root.TryGetProperty("root", out var rootNode)
                || rootNode.ValueKind != JsonValueKind.String
                || !string.Equals(rootNode.GetString(), Path.GetFullPath(Root), StringComparison.Ordinal)
                || !root.TryGetProperty("hash", out var hashNode)
                || hashNode.ValueKind != JsonValueKind.String
                || (expectedHash is not null && !string.Equals(hashNode.GetString(), expectedHash, StringComparison.Ordinal))
                || !root.TryGetProperty("payload", out _))
            {
                parsed.Dispose();
                return false;
            }

            document = parsed;
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Writes one JSON envelope atomically at the given path.</summary>
    /// <param name="path">The envelope file path.</param>
    /// <param name="contentHash">The SHA-256 content hash for this payload.</param>
    /// <param name="writePayload">Delegate that writes the <c>payload</c> JSON value.</param>
    private void WriteEnvelope(string path, string contentHash, Action<Utf8JsonWriter> writePayload)
    {
        if (contentHash.Length == 0 || !Directory.Exists(Path.Combine(Root, ".litespec")))
        {
            return;
        }

        var directory = Path.GetDirectoryName(path);

        try
        {
            if (directory is { Length: > 0 })
            {
                Directory.CreateDirectory(directory);
            }

            using var buffer = new MemoryStream();
            using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = false }))
            {
                writer.WriteStartObject();
                writer.WriteNumber("version", CacheFormatVersion);
                writer.WriteString("root", Path.GetFullPath(Root));
                writer.WriteString("hash", contentHash);
                writer.WritePropertyName("payload");
                writePayload(writer);
                writer.WriteEndObject();
            }

            var tempPath = $"{path}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp";
            File.WriteAllBytes(tempPath, buffer.ToArray());
            File.Move(tempPath, path, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            // Cache writes are best-effort; a read-only tree or concurrent rename never fails check.
        }
    }

    /// <summary>Computes the on-disk file path for one bucket and key.</summary>
    /// <param name="bucket">The bucket subdirectory name.</param>
    /// <param name="key">The logical entry key.</param>
    /// <returns>The absolute cache file path.</returns>
    private string EntryPath(string bucket, string key) =>
        Path.Combine(CacheDirectory, bucket, HashText(key) + ".json");

    /// <summary>Computes the on-disk file path for one named cache file.</summary>
    /// <param name="fileName">The cache file name.</param>
    /// <returns>The absolute cache file path.</returns>
    private string CacheFilePath(string fileName) => Path.Combine(CacheDirectory, fileName);

    /// <summary>The manifest key of one rooted file: its path relative to the consumer root with forward slashes, or its full path when it sits outside the root.</summary>
    /// <param name="fullPath">The rooted file path.</param>
    /// <returns>The normalized manifest key.</returns>
    private string NormalizeKey(string fullPath)
    {
        var relative = Path.GetRelativePath(index.RootFull, fullPath).Replace('\\', '/');

        return relative is "." or ".." || relative.StartsWith("../", StringComparison.Ordinal)
            ? fullPath.Replace('\\', '/')
            : relative;
    }

    /// <summary>Whether a manifest key names the cache directory itself or a file under it.</summary>
    /// <param name="key">The normalized manifest key.</param>
    /// <returns>True when the key sits under <c>.litespec/.cache/</c>; otherwise false.</returns>
    private static bool IsCacheFileKey(string key) =>
        string.Equals(key, RelativeDirectory, StringComparison.Ordinal)
        || key.StartsWith(RelativeDirectory + "/", StringComparison.Ordinal);

    /// <summary>The length and last-write-time ticks of one file, or false when the file cannot be stated.</summary>
    /// <param name="fullPath">The rooted file path.</param>
    /// <param name="length">The file length in bytes.</param>
    /// <param name="ticks">The last-write-time ticks in UTC.</param>
    /// <returns>True when the file was stated; otherwise false.</returns>
    private static bool TryStat(string fullPath, out long length, out long ticks)
    {
        length = 0;
        ticks = 0;

        try
        {
            var info = new FileInfo(fullPath);

            if (!info.Exists)
            {
                return false;
            }

            length = info.Length;
            ticks = info.LastWriteTimeUtc.Ticks;
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>One manifest entry: the stat a digest was computed at and the digest itself.</summary>
    /// <param name="Length">The file length in bytes at hash time.</param>
    /// <param name="Ticks">The last-write-time ticks in UTC at hash time.</param>
    /// <param name="Hash">The lowercase SHA-256 digest of the file bytes.</param>
    private sealed record IndexEntry(long Length, long Ticks, string Hash);

    /// <summary>The stat-and-hash manifest of one consumer root: loaded once per process, flushed once when dirty.</summary>
    private sealed class FileIndex
    {
        /// <summary>The gate guarding the entries and the loaded and dirty flags.</summary>
        private readonly object gate = new();

        /// <summary>The manifest entries by normalized key.</summary>
        private readonly Dictionary<string, IndexEntry> entries = new(StringComparer.Ordinal);

        /// <summary>Whether the manifest file was read (or found absent) in this process.</summary>
        private bool loaded;

        /// <summary>Whether an entry changed since the manifest file was read or last flushed.</summary>
        private bool dirty;

        /// <summary>Initializes a new instance of the <see cref="FileIndex" /> class.</summary>
        /// <param name="rootFull">The rooted consumer repository root.</param>
        internal FileIndex(string rootFull)
        {
            RootFull = rootFull;
            IndexPath = Path.Combine(rootFull, RelativeDirectory, FileIndexFileName);
        }

        /// <summary>Gets the rooted consumer repository root.</summary>
        internal string RootFull { get; }

        /// <summary>Gets the manifest file path.</summary>
        private string IndexPath { get; }

        /// <summary>The stored digest of one key when the given stat still matches its entry.</summary>
        /// <param name="key">The normalized manifest key.</param>
        /// <param name="length">The current file length in bytes.</param>
        /// <param name="ticks">The current last-write-time ticks in UTC.</param>
        /// <param name="hash">The stored digest when the stat matches.</param>
        /// <returns>True when a matching entry was found; otherwise false.</returns>
        internal bool TryGet(string key, long length, long ticks, out string hash)
        {
            lock (gate)
            {
                EnsureLoaded();
                hash = string.Empty;

                if (entries.TryGetValue(key, out var entry) && entry.Length == length && entry.Ticks == ticks)
                {
                    hash = entry.Hash;
                    return true;
                }

                return false;
            }
        }

        /// <summary>Stores one freshly computed digest under its stat, marking the manifest dirty when the entry actually changes.</summary>
        /// <param name="key">The normalized manifest key.</param>
        /// <param name="length">The file length in bytes at hash time.</param>
        /// <param name="ticks">The last-write-time ticks in UTC at hash time.</param>
        /// <param name="hash">The lowercase SHA-256 digest of the file bytes.</param>
        internal void Set(string key, long length, long ticks, string hash)
        {
            lock (gate)
            {
                EnsureLoaded();

                if (entries.TryGetValue(key, out var existing)
                    && existing.Length == length
                    && existing.Ticks == ticks
                    && string.Equals(existing.Hash, hash, StringComparison.Ordinal))
                {
                    return;
                }

                entries[key] = new IndexEntry(length, ticks, hash);
                dirty = true;
            }
        }

        /// <summary>Drops one key whose file could not be stated, marking the manifest dirty when an entry was present.</summary>
        /// <param name="key">The normalized manifest key.</param>
        internal void Remove(string key)
        {
            lock (gate)
            {
                EnsureLoaded();

                if (entries.Remove(key))
                {
                    dirty = true;
                }
            }
        }

        /// <summary>Writes the manifest file once when it changed since it was loaded or last flushed.</summary>
        internal void Flush()
        {
            lock (gate)
            {
                if (!dirty || !loaded || !Directory.Exists(Path.Combine(RootFull, ".litespec")))
                {
                    return;
                }

                try
                {
                    var directory = Path.GetDirectoryName(IndexPath);

                    if (directory is { Length: > 0 })
                    {
                        Directory.CreateDirectory(directory);
                    }

                    using var buffer = new MemoryStream();
                    using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = false }))
                    {
                        writer.WriteStartObject();
                        writer.WriteNumber("version", FileIndexFormatVersion);
                        writer.WriteString("root", RootFull);
                        writer.WritePropertyName("files");
                        writer.WriteStartObject();

                        foreach (var (key, entry) in entries.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                        {
                            writer.WritePropertyName(key);
                            writer.WriteStartObject();
                            writer.WriteNumber("length", entry.Length);
                            writer.WriteNumber("mtimeUtcTicks", entry.Ticks);
                            writer.WriteString("sha256", entry.Hash);
                            writer.WriteEndObject();
                        }

                        writer.WriteEndObject();
                        writer.WriteEndObject();
                    }

                    var tempPath = $"{IndexPath}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp";
                    File.WriteAllBytes(tempPath, buffer.ToArray());
                    File.Move(tempPath, IndexPath, overwrite: true);
                    dirty = false;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
                {
                    // The manifest is a cache: a failed flush leaves it dirty and the next flush retries.
                }
            }
        }

        /// <summary>Reads the manifest file once into memory; a missing, foreign-root or malformed file reads as an empty manifest.</summary>
        private void EnsureLoaded()
        {
            if (loaded)
            {
                return;
            }

            loaded = true;

            try
            {
                if (!File.Exists(IndexPath))
                {
                    return;
                }

                using var document = JsonDocument.Parse(File.ReadAllBytes(IndexPath));
                var root = document.RootElement;

                if (root.ValueKind != JsonValueKind.Object
                    || !root.TryGetProperty("version", out var versionNode)
                    || versionNode.ValueKind != JsonValueKind.Number
                    || !versionNode.TryGetInt32(out var version)
                    || version != FileIndexFormatVersion
                    || !root.TryGetProperty("root", out var rootNode)
                    || rootNode.ValueKind != JsonValueKind.String
                    || !string.Equals(rootNode.GetString(), RootFull, StringComparison.Ordinal)
                    || !root.TryGetProperty("files", out var files)
                    || files.ValueKind != JsonValueKind.Object)
                {
                    return;
                }

                foreach (var property in files.EnumerateObject())
                {
                    var value = property.Value;

                    if (value.ValueKind == JsonValueKind.Object
                        && value.TryGetProperty("length", out var lengthNode)
                        && lengthNode.TryGetInt64(out var length)
                        && value.TryGetProperty("mtimeUtcTicks", out var ticksNode)
                        && ticksNode.TryGetInt64(out var ticks)
                        && value.TryGetProperty("sha256", out var hashNode)
                        && hashNode.ValueKind == JsonValueKind.String
                        && hashNode.GetString() is { Length: > 0 } hash)
                    {
                        entries[property.Name] = new IndexEntry(length, ticks, hash);
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or NotSupportedException or InvalidOperationException)
            {
                entries.Clear();
            }
        }
    }
}
