using System.Text;
using System.Text.Json;

namespace LiteSpec.Cli.Model.Cache;

/// <summary>
///     Content-hash cache stored under <c>.litespec/.cache/</c> keyed by SHA-256 of YAML records,
///     <c>project.yaml</c>, and source files. Uses reflection-free <see cref="Utf8JsonWriter" /> and
///     <see cref="JsonDocument" /> so it stays NativeAOT- and trim-safe. Safe to delete at any time;
///     corrupt or stale entries fall back cleanly to a cache miss.
/// </summary>
/// <follows>litespec/core/model#compute-proof-statuses-in-the-builder</follows>
internal sealed class ModelCacheStore
{
    /// <summary>The relative cache directory under a consumer repository root.</summary>
    internal const string RelativeDirectory = ".litespec/.cache";

    /// <summary>The cache format version bumped whenever serialized entry layouts change.</summary>
    internal const int CacheFormatVersion = 1;

    /// <summary>UTF-8 encoding without byte order mark.</summary>
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Initializes a new instance of the <see cref="ModelCacheStore" /> class.</summary>
    /// <param name="consumerRoot">The consumer repository root directory.</param>
    internal ModelCacheStore(string consumerRoot)
    {
        Root = consumerRoot;
        CacheDirectory = Path.Combine(consumerRoot, ".litespec", ".cache");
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

    /// <summary>Attempts to read a cached JSON payload matching the expected content hash.</summary>
    /// <param name="bucket">The cache bucket subdirectory name (for example <c>records</c> or <c>syntax</c>).</param>
    /// <param name="key">The stable entry key (for example normalized relative path).</param>
    /// <param name="expectedHash">The expected SHA-256 content hash.</param>
    /// <param name="document">The parsed JSON envelope document (caller disposes); read <c>document.RootElement.GetProperty("payload")</c>.</param>
    /// <returns>True when a valid matching cache entry was read; otherwise false.</returns>
    internal bool TryReadJson(string bucket, string key, string expectedHash, out JsonDocument? document)
    {
        document = null;

        if (string.IsNullOrEmpty(expectedHash))
        {
            return false;
        }

        var path = EntryPath(bucket, key);
        if (!File.Exists(path))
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
                || !string.Equals(hashNode.GetString(), expectedHash, StringComparison.Ordinal)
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

    /// <summary>Writes a cached JSON payload atomically under <c>.litespec/.cache/&lt;bucket&gt;/</c>.</summary>
    /// <param name="bucket">The cache bucket subdirectory name.</param>
    /// <param name="key">The stable entry key.</param>
    /// <param name="contentHash">The SHA-256 content hash for this payload.</param>
    /// <param name="writePayload">Delegate that writes the <c>payload</c> JSON value.</param>
    internal void WriteJson(string bucket, string key, string contentHash, Action<Utf8JsonWriter> writePayload)
    {
        if (string.IsNullOrEmpty(contentHash) || !Directory.Exists(Path.Combine(Root, ".litespec")))
        {
            return;
        }

        var path = EntryPath(bucket, key);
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
}
