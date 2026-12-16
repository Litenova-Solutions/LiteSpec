using System.Text;
using System.Text.Json;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Tests;
using LiteSpec.Model;

namespace LiteSpec.Cli.Model.Proof;








/// <summary>
///     The run commit each scenario's proof last passed at, kept in the committed
///     <c>.litespec/proof/proofs.json</c>. A proof is fresh when its run commit is
///     HEAD or only record paths changed since it.
/// </summary>
/// <follows>litespec/core/model#compute-proof-statuses-in-the-builder</follows>
sealed class ProofLedger
{
    /// <summary>The recorded proofs by scenario id, updated in place when a run passes.</summary>
    private readonly Dictionary<string, ProofEntry> entries;

    /// <summary>Initializes a new instance of the <see cref="ProofLedger" /> class with its recorded proofs.</summary>
    /// <param name="entries">The recorded proofs by scenario id.</param>
    /// <param name="problems">The problems to report, empty when the ledger reads.</param>
    private ProofLedger(Dictionary<string, ProofEntry> entries, IReadOnlyList<Finding> problems)
    {
        this.entries = entries;
        Problems = problems;
    }

    /// <summary>Gets a value indicating whether whether a build recorded a new proof since the ledger was read.</summary>
    public bool Changed { get; private set; }

    /// <summary>Gets the problem a ledger that does not parse reports, empty when the ledger reads.</summary>
    public IReadOnlyList<Finding> Problems { get; }

    /// <summary>Gets the recorded proofs, by scenario id.</summary>
    public IReadOnlyDictionary<string, ProofEntry> Entries => entries;

    /// <summary>The ledger file of a project: <c>proof/proofs.json</c> under its documentation root.</summary>
    /// <param name="config">The consumer configuration holding the documentation root.</param>
    /// <returns>The absolute path of the ledger file.</returns>
    public static string PathOf(ConsumerConfig config) =>
        Path.Combine(config.RecordRoots.Count > 0 ? config.RecordRoots[0] : Path.Combine(config.Root, ".litespec"), "proof", "proofs.json");

    /// <summary>A ledger with no recorded proof.</summary>
    /// <returns>A ledger holding no recorded proof and no problems.</returns>
    public static ProofLedger Empty() => new(new Dictionary<string, ProofEntry>(StringComparer.Ordinal), []);

    /// <summary>
    ///     Reads the ledger, or an empty one when the file is missing. A ledger
    ///     that does not parse reads empty and reports a model problem, so a
    ///     damaged ledger never counts as a ledger with no proof.
    /// </summary>
    /// <param name="config">The consumer configuration holding the documentation root.</param>
    /// <returns>The ledger read from disk, or an empty ledger when the file is missing or does not parse.</returns>
    public static ProofLedger Load(ConsumerConfig config)
    {
        var entries = new Dictionary<string, ProofEntry>(StringComparer.Ordinal);
        var path = PathOf(config);

        if (!File.Exists(path))
        {
            return new ProofLedger(entries, []);
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));

            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var commit = property.Value.TryGetProperty("commit", out var commitId)
                    ? commitId.GetString() ?? ""
                    : "";
                var outcome = property.Value.TryGetProperty("outcome", out var result)
                    ? result.GetString() ?? ""
                    : "";
                var run = property.Value.TryGetProperty("run", out var runId)
                    ? runId.GetString() ?? ""
                    : "";
                var treeHash = property.Value.TryGetProperty("treeHash", out var hashId)
                    ? hashId.GetString() ?? ""
                    : "";
                var plane = property.Value.TryGetProperty("plane", out var planeId)
                    && planeId.ValueKind == JsonValueKind.String
                    && planeId.GetString() is { Length: > 0 } planeName
                    && Identifiers.IsProofPlane(planeName)
                        ? planeName
                        : null;

                // A ledger written before outcomes carries the commit and the run without one; its proofs passed.
                // A ledger written before proof planes carries no plane; its proofs name none.
                entries[property.Name] = new ProofEntry(commit, outcome.Length > 0 ? outcome : "Passed", run, treeHash, plane);
            }
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return new ProofLedger(
                new Dictionary<string, ProofEntry>(StringComparer.Ordinal),
                [new Finding("record-invalid", $"Proof ledger '{path}' does not parse, so no proof in it counts.", path, 1, null)]);
        }

        return new ProofLedger(entries, []);
    }

    /// <summary>
    ///     The identity of a test run: a hash over its result files' paths and contents, so
    ///     every new run differs from the last even on the same day with the same counts.
    /// </summary>
    /// <param name="config">The consumer configuration holding the project root.</param>
    /// <param name="run">The test run whose result files identify it.</param>
    /// <returns>The sixteen-hex-character identity of the run.</returns>
    public static string RunOf(ConsumerConfig config, TestRun run)
    {
        var hasher = new Sha256();

        foreach (var file in run.Files.OrderBy(file => file, StringComparer.Ordinal))
        {
            hasher.Append(Encoding.UTF8.GetBytes(file + "\n"));

            var full = Path.Combine(config.Root, file);

            if (File.Exists(full))
            {
                hasher.Append(File.ReadAllBytes(full));
            }
        }

        return Convert.ToHexString(hasher.Finish()).ToLowerInvariant()[..16];
    }

    /// <summary>
    ///     Whether the scenario's passing proof in this run is stale: a run passing the proof for the first time
    ///     records its commit and reads fresh. On every later build against the same run, the proof is stale
    ///     unless its run commit is HEAD or only record paths changed since it. A proof counts only at or
    ///     above the scenario's declared <c>minPlane</c> when one is declared: a passing proof below that
    ///     plane, or a bare proves mark with no plane, reads stale until a proof at a sufficient plane passes.
    /// </summary>
    /// <param name="scenario">The scenario id to test.</param>
    /// <param name="run">The identity of the passing run in this build.</param>
    /// <param name="commit">The commit the passing run was read at.</param>
    /// <param name="freshness">The proof freshness against HEAD, cached per run commit.</param>
    /// <param name="plane">The proof plane of the confirming proves mark in this run, or null for a bare mark.</param>
    /// <param name="minPlane">The lowest proof plane the scenario declares, or null when it declares none.</param>
    /// <returns>True when the recorded proof for the same run is stale or below the declared minimum plane.</returns>
    public bool Stale(
        string scenario, string run, string commit, ProofFreshness freshness, string? plane = null, string? minPlane = null)
    {
        // Only a closed proof plane is recorded; any other text reads as no plane.
        plane = Identifiers.IsProofPlane(plane) ? plane : null;

        if (entries.TryGetValue(scenario, out var entry) && entry.Run == run)
        {
            if (!Identifiers.MeetsMinimumPlane(entry.Plane ?? plane, minPlane))
            {
                return true;
            }

            return freshness.StatusOf(entry.Commit).Status == "stale";
        }

        entries[scenario] = new ProofEntry(commit, "Passed", run, "", plane);
        Changed = true;

        return !Identifiers.MeetsMinimumPlane(plane, minPlane);
    }

    /// <summary>
    ///     The source commit a passing run is read at: the checked-out HEAD of the consumer. Empty when the
    ///     consumer is not a git checkout, so a proof then carries no commit.
    /// </summary>
    /// <param name="config">The consumer configuration holding the project root.</param>
    /// <returns>The full commit identifier, or empty when none can be read.</returns>
    public static string CommitOf(ConsumerConfig config)
    {
        var result = ProcessRunner.Git(config.Root, "rev-parse", "HEAD");

        return result.Status == 0 ? result.Stdout.Trim() : "";
    }

    /// <summary>
    ///     The digest of the touched code and test roots: the HEAD tree hash folded with the
    ///     current contents of every code or test path changed against HEAD, tracked or
    ///     untracked. Without a readable git HEAD the digest covers every file under the
    ///     code and test roots. The ledger stores it per entry, so prove drift reads the
    ///     tree a proof ran against beside its commit.
    /// </summary>
    /// <param name="config">The consumer configuration holding the project root and its code and test roots.</param>
    /// <returns>The sixteen-hex-character digest of the touched roots.</returns>
    public static string TreeHashOf(ConsumerConfig config)
    {
        var roots = CodeAndTestRoots(config);
        var hasher = new Sha256();

        hasher.Append(Encoding.UTF8.GetBytes(GitTreeHash(config) + "\n"));

        var touched = TouchedPaths(config, roots);

        if (touched is not null)
        {
            foreach (var file in touched.OrderBy(file => RelativeOf(config, file), StringComparer.Ordinal))
            {
                AppendFile(hasher, config, file);
            }
        }
        else
        {
            foreach (var file in RootFiles(roots).OrderBy(file => RelativeOf(config, file), StringComparer.Ordinal))
            {
                AppendFile(hasher, config, file);
            }
        }

        return Convert.ToHexString(hasher.Finish()).ToLowerInvariant()[..16];
    }

    /// <summary>The absolute code and test root folders that exist: module, web and worker roots, test roots, and frontend folders.</summary>
    /// <param name="config">The consumer configuration holding the roots.</param>
    /// <returns>The existing root folders, full paths, in declaration order without repeats.</returns>
    private static List<string> CodeAndTestRoots(ConsumerConfig config)
    {
        var roots = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Add(string? root)
        {
            if (string.IsNullOrEmpty(root))
            {
                return;
            }

            var full = Path.GetFullPath(root);

            if (seen.Add(full) && Directory.Exists(full))
            {
                roots.Add(full);
            }
        }

        foreach (var root in config.ModulesRoots)
        {
            Add(root);
        }

        foreach (var root in config.WebApiRoots)
        {
            Add(root);
        }

        foreach (var root in config.WorkerRoots)
        {
            Add(root);
        }

        foreach (var root in config.TestRoots)
        {
            Add(root);
        }

        foreach (var frontend in config.Frontends)
        {
            Add(frontend.Path);
        }

        return roots;
    }

    /// <summary>The HEAD tree hash, or empty when git cannot read it.</summary>
    /// <param name="config">The consumer configuration holding the project root git runs in.</param>
    /// <returns>The full tree hash, or empty.</returns>
    private static string GitTreeHash(ConsumerConfig config)
    {
        var result = ProcessRunner.Git(config.Root, "rev-parse", "HEAD^{tree}");

        return result.Status == 0 ? result.Stdout.Trim() : "";
    }

    /// <summary>
    ///     The code and test paths changed against HEAD: tracked differences plus untracked
    ///     files, as absolute paths. Null when git cannot read them, so the digest falls back
    ///     to every file under the roots.
    /// </summary>
    /// <param name="config">The consumer configuration holding the project root git runs in.</param>
    /// <param name="roots">The code and test root folders a touched path must sit under.</param>
    /// <returns>The touched absolute paths, or null when git cannot read them.</returns>
    private static HashSet<string>? TouchedPaths(ConsumerConfig config, IReadOnlyList<string> roots)
    {
        var up = ProcessRunner.Git(config.Root, "rev-parse", "--show-cdup");

        if (up.Status != 0)
        {
            return null;
        }

        var top = Path.GetFullPath(Path.Combine(config.Root, up.Stdout.Trim()));
        var diff = ProcessRunner.Git(config.Root, "diff", "HEAD", "--name-only", "-z");

        if (diff.Status != 0)
        {
            return null;
        }

        var untracked = ProcessRunner.Git(config.Root, "ls-files", "--others", "--exclude-standard", "-z");

        if (untracked.Status != 0)
        {
            return null;
        }

        var files = AbsolutePaths(top, diff.Stdout);
        files.UnionWith(AbsolutePaths(config.Root, untracked.Stdout));
        files.RemoveWhere(file => !IsUnderRoots(file, roots));

        return files;
    }

    /// <summary>Every file under the roots, build output folders set aside.</summary>
    /// <param name="roots">The code and test root folders.</param>
    /// <returns>The file paths under the roots.</returns>
    private static List<string> RootFiles(IReadOnlyList<string> roots)
    {
        var files = new List<string>();

        foreach (var root in roots)
        {
            try
            {
                foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                {
                    if (!SkipsBuildOutput(file))
                    {
                        files.Add(file);
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }
        }

        return files;
    }

    /// <summary>Returns true when a path segment names build output; otherwise false.</summary>
    /// <param name="file">The file path under test.</param>
    /// <returns>True when a bin, obj, or .git segment holds the path; otherwise false.</returns>
    private static bool SkipsBuildOutput(string file)
    {
        foreach (var segment in file.Replace('\\', '/').Split('/'))
        {
            if (segment.Equals("bin", StringComparison.OrdinalIgnoreCase)
                || segment.Equals("obj", StringComparison.OrdinalIgnoreCase)
                || segment.Equals(".git", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the absolute path sits under one of the roots; otherwise false.</summary>
    /// <param name="file">The absolute file path under test.</param>
    /// <param name="roots">The code and test root folders.</param>
    /// <returns>True when the path sits under a root folder; otherwise false.</returns>
    private static bool IsUnderRoots(string file, IReadOnlyList<string> roots)
    {
        foreach (var root in roots)
        {
            var folder = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;

            if (file.StartsWith(folder, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The NUL-separated git paths as absolute paths under the folder.</summary>
    /// <param name="folder">The folder the paths are relative to.</param>
    /// <param name="output">The NUL-separated git output to split.</param>
    /// <returns>The absolute paths under the folder.</returns>
    private static HashSet<string> AbsolutePaths(string folder, string output)
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var entry in output.Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                paths.Add(Path.GetFullPath(Path.Combine(folder, entry)));
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
            {
                continue;
            }
        }

        return paths;
    }

    /// <summary>Appends one touched file's relative path and current contents, or a deleted marker when the file is gone.</summary>
    /// <param name="hasher">The hasher the digest folds into.</param>
    /// <param name="config">The consumer configuration holding the project root.</param>
    /// <param name="file">The absolute file path to fold in.</param>
    private static void AppendFile(Sha256 hasher, ConsumerConfig config, string file)
    {
        hasher.Append(Encoding.UTF8.GetBytes(RelativeOf(config, file) + "\n"));

        try
        {
            hasher.Append(File.Exists(file) ? File.ReadAllBytes(file) : Encoding.UTF8.GetBytes("<deleted>\n"));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            hasher.Append(Encoding.UTF8.GetBytes("<unreadable>\n"));
        }
    }

    /// <summary>The path of a file relative to the project root, with forward slashes.</summary>
    /// <param name="config">The consumer configuration holding the project root.</param>
    /// <param name="file">The absolute file path.</param>
    /// <returns>The relative path, or the file path when it sits outside the root.</returns>
    private static string RelativeOf(ConsumerConfig config, string file) =>
        Path.GetRelativePath(config.Root, file).Replace('\\', '/');

    /// <summary>Writes the ledger when a build recorded a new proof.</summary>
    /// <param name="config">The consumer configuration holding the documentation root.</param>
    public void Save(ConsumerConfig config)
    {
        if (!Changed)
        {
            return;
        }

        var digest = TreeHashOf(config);

        foreach (var scenario in entries.Keys.ToList())
        {
            if (entries[scenario].TreeHash.Length == 0)
            {
                entries[scenario] = entries[scenario] with { TreeHash = digest };
            }
        }

        var path = PathOf(config);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        using var stream = new MemoryStream();

        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();

            foreach (var entry in entries.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                writer.WriteStartObject(entry.Key);
                writer.WriteString("commit", entry.Value.Commit);
                writer.WriteString("outcome", entry.Value.Outcome);
                writer.WriteString("run", entry.Value.Run);
                writer.WriteString("treeHash", entry.Value.TreeHash);

                if (entry.Value.Plane is { Length: > 0 } plane && Identifiers.IsProofPlane(plane))
                {
                    writer.WriteString("plane", plane);
                }

                writer.WriteEndObject();
            }

            writer.WriteEndObject();
        }

        File.WriteAllText(path, Encoding.UTF8.GetString(stream.ToArray()) + "\n");
        Changed = false;
    }
}
