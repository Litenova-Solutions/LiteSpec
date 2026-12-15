using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Model.Readers.Frontend;

/// <summary>
///     Runs the TypeScript reader through Node once per build or check, as the
///     frontend facts protocol states: one JSON request on standard input, one
///     JSON response on standard output. The bundle sits beside the tool, or at
///     <c>apps/cli/fe-reader/dist/litespec-fe-reader.mjs</c> in a source checkout.
///     Node absent, a non-zero exit, unparseable output or a protocol mismatch
///     leaves every affected frontend with empty facts and one
///     <c>reader-missing</c> cause. The reader is qualified when its
///     handshake matched; nothing in <c>.litespec/project.yaml</c> disqualifies it.
/// </summary>
/// <follows>litespec/packs/svelte/structure#mark-each-web-route-entry-with-its-screen</follows>
static class NodeFrontendReader
{
    /// <summary>The frontend facts protocol version this CLI speaks.</summary>
    public const int Protocol = 1;

    /// <summary>How long a Node reader run may take before it is stopped: two minutes.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

    /// <summary>
    ///     Gets or sets a value indicating whether reads through <see cref="Read(ConsumerConfig)"/>
    ///     reuse facts by content hash. Off by default; the test suite turns it on, so repeated
    ///     builds of identical source skip the Node run. A read that names its own bundle and
    ///     Node never uses the cache.
    /// </summary>
    internal static bool EnableContentCache { get; set; }

    /// <summary>The cached facts by content hash, held in path-independent form.</summary>
    static readonly ConcurrentDictionary<string, Lazy<IReadOnlyList<FrontendFacts>>> ContentCache = new(StringComparer.Ordinal);

    /// <summary>The cached bundle hashes by bundle path, with the length and stamp they were read at.</summary>
    static readonly ConcurrentDictionary<string, (long Length, long Ticks, string Hash)> BundleHashes = new(StringComparer.Ordinal);

    /// <summary>The folder names a content hash never reads: dependencies, build output and the reader's own cache.</summary>
    static readonly HashSet<string> CacheExcludedFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "node_modules", ".git", ".svelte-kit", ".litespec", "bin", "obj", "dist", "build", "target", "coverage", "TestResults", ".next", ".turbo",
    };

    /// <summary>The placeholder a stored fact path carries for its frontend root.</summary>
    const string FrontendToken = "\u0001frontend\u0001";

    /// <summary>The placeholder a stored fact path carries for the generated client's folder.</summary>
    const string ApiClientToken = "\u0001api-client\u0001";

    /// <summary>The placeholder a stored fact path carries for the consumer root.</summary>
    const string RootToken = "\u0001root\u0001";

    /// <summary>Reads every Svelte frontend of the consumer, in declared order.</summary>
    /// <param name="config">The consumer configuration that locates the roots and files to read.</param>
    /// <returns>The facts of every Svelte frontend, in declared order.</returns>
    public static IReadOnlyList<FrontendFacts> Read(ConsumerConfig config) =>
        EnableContentCache ? ReadCached(config) : Read(config, LocateBundle(), FindNode());

    /// <summary>Reads with an explicit bundle and Node, so a test can name a fake reader.</summary>
    /// <param name="config">The consumer configuration that locates the roots and files to read.</param>
    /// <param name="bundle">The reader bundle path to run.</param>
    /// <param name="node">The Node executable path to run, or null to locate Node on PATH.</param>
    /// <returns>The facts of every Svelte frontend, in declared order.</returns>
    internal static IReadOnlyList<FrontendFacts> Read(ConsumerConfig config, string? bundle, string? node)
    {
        var web = config.Frontends
            .Where(frontend => frontend.Platform is "svelte")
            .ToList();

        if (web.Count == 0)
        {
            return [];
        }

        if (node is null)
        {
            return [.. web.Select(frontend => FrontendFacts.Failed(
                frontend.Name, Finding.TypeScriptReader, "Node is absent from PATH."))];
        }

        if (bundle is null || !File.Exists(bundle))
        {
            return [.. web.Select(frontend => FrontendFacts.Failed(
                frontend.Name, Finding.TypeScriptReader,
                "the TypeScript reader bundle 'litespec-fe-reader.mjs' was not found beside the tool or in 'apps/cli/fe-reader/dist'."))];
        }

        string output;
        string error;

        try
        {
            (output, error) = RunReader(config, web, bundle, node);
        }
        catch (ReaderFailure failure)
        {
            return [.. web.Select(frontend => FrontendFacts.Failed(
                frontend.Name, Finding.TypeScriptReader, failure.Message))];
        }

        return ParseResponse(web, output);
    }

    /// <summary>The bundle beside the tool, else the source checkout's built bundle, else null.</summary>
    /// <returns>The bundle path, or null when no bundle is present beside the tool or in the checkout.</returns>
    public static string? LocateBundle()
    {
        var beside = Path.Combine(AppContext.BaseDirectory, "litespec-fe-reader.mjs");

        if (File.Exists(beside))
        {
            return beside;
        }

        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var candidate = Path.Combine(folder.FullName, "apps", "cli", "fe-reader", "dist", "litespec-fe-reader.mjs");

            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        for (var folder = new DirectoryInfo(CliHost.WorkingDirectory); folder is not null; folder = folder.Parent)
        {
            var candidate = Path.Combine(folder.FullName, "apps", "cli", "fe-reader", "dist", "litespec-fe-reader.mjs");

            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>The Node executable on PATH, or null when Node is absent.</summary>
    /// <returns>The Node executable path, or null when Node is not on PATH.</returns>
    public static string? FindNode()
    {
        var path = CliHost.Variable("PATH") ?? "";

        foreach (var folder in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var name in new[] { "node.exe", "node" })
            {
                var candidate = Path.Combine(folder.Trim(), name);

                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    /// <summary>The failure a Node reader run reports; its message states why the run produced no facts.</summary>
    private sealed class ReaderFailure : Exception
    {
        /// <summary>Initializes a new instance of the <see cref="ReaderFailure"/> class.</summary>
        /// <param name="message">Why the run produced no facts.</param>
        public ReaderFailure(string message)
            : base(message)
        {
        }
    }

    /// <summary>
    ///     Runs the Node reader bundle for the web frontends and captures its output and error text.
    ///     <see cref="ProcessRunner.Capture"/> drains standard output and standard error concurrently
    ///     while the request is written, so a large response cannot deadlock on a full pipe buffer,
    ///     and a reader that exits before reading its input surfaces here as its exit code and error
    ///     text instead of a broken pipe on standard input.
    /// </summary>
    /// <param name="config">The consumer configuration that locates the roots and files to read.</param>
    /// <param name="web">The web frontends the reader is asked for.</param>
    /// <param name="bundle">The reader bundle path to run.</param>
    /// <param name="node">The Node executable path.</param>
    /// <returns>The reader output together with its error output.</returns>
    private static (string Output, string Error) RunReader(
        ConsumerConfig config, IReadOnlyList<FrontendConfig> web, string bundle, string node)
    {
        var result = ProcessRunner.Capture(node, [bundle], config.Root, Timeout, BuildRequest(config, web));

        if (result.TimedOut)
        {
            throw new ReaderFailure("the TypeScript reader did not finish in two minutes.");
        }

        if (result.Status != 0)
        {
            // The first lines carry the cause; a startup failure can put its
            // reason after a short first line, so keep more than the first line
            // and bound the length recorded on every frontend.
            var detail = string.Join(
                " ",
                result.Error.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                    .Select(line => line.Trim())
                    .Take(3));

            if (detail.Length > 300)
            {
                detail = detail[..300].TrimEnd() + "...";
            }

            throw new ReaderFailure(
                $"the TypeScript reader exited with code {result.Status}" + (detail.Length > 0 ? $": {detail}" : "."));
        }

        return (result.Stdout, result.Error);
    }

    /// <summary>The versioned JSON request the protocol states, with absolute forward-slash paths.</summary>
    /// <param name="config">The consumer configuration that locates the roots and files to read.</param>
    /// <param name="web">The web frontends the request asks the reader for.</param>
    /// <returns>The JSON request text for the reader run, with absolute forward-slash paths.</returns>
    internal static string BuildRequest(ConsumerConfig config, IReadOnlyList<FrontendConfig> web)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteNumber("protocol", Protocol);
            writer.WriteStartArray("frontends");

            foreach (var frontend in web)
            {
                writer.WriteStartObject();
                writer.WriteString("name", frontend.Name);
                writer.WriteString("platform", frontend.Platform);
                writer.WriteString("root", FileText.Slash(frontend.Path));
                writer.WriteString("routes", FileText.Slash(frontend.RoutesRoot));
                writer.WriteString("modules", FileText.Slash(frontend.ModulesRoot));
                writer.WriteString("frame", FileText.Slash(frontend.FrameRoot));
                writer.WriteStartArray("testRoots");

                foreach (var root in TestRoots(config, frontend))
                {
                    writer.WriteStringValue(FileText.Slash(root));
                }

                writer.WriteEndArray();
                writer.WriteStartObject("aliases");

                foreach (var (alias, target) in Aliases(frontend))
                {
                    writer.WriteString(alias, FileText.Slash(target));
                }

                writer.WriteEndObject();
                writer.WriteString("apiClient", FileText.Slash(config.ApiClientSrc));
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteString("cache", FileText.Slash(Path.Combine(config.Root, ".litespec", "model", "frontend-facts")));
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>
    ///     The import aliases a frontend resolves: the <c>#</c> subpath imports its
    ///     <c>package.json</c> declares, or the Svelte stack's own alias when it declares
    ///     none (<c>#lib</c> for <c>src/lib</c>).
    /// </summary>
    /// <param name="frontend">The frontend whose import aliases are wanted.</param>
    /// <returns>The alias and target pairs the frontend resolves.</returns>
    internal static IReadOnlyList<(string Alias, string Target)> Aliases(FrontendConfig frontend)
    {
        var declared = new List<(string, string)>();
        var manifest = Path.Combine(frontend.Path, "package.json");

        if (File.Exists(manifest))
        {
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(manifest));

                if (document.RootElement.TryGetProperty("imports", out var imports)
                    && imports.ValueKind == JsonValueKind.Object)
                {
                    foreach (var entry in imports.EnumerateObject())
                    {
                        if (entry.Name.EndsWith("/*", StringComparison.Ordinal)
                            && entry.Value.ValueKind == JsonValueKind.String
                            && entry.Value.GetString() is { } target
                            && target.EndsWith("/*", StringComparison.Ordinal))
                        {
                            declared.Add((entry.Name[..^2], Path.GetFullPath(Path.Combine(frontend.Path, target[..^2]))));
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // An unreadable package file declares nothing; the stack alias applies.
            }
        }

        if (declared.Count > 0)
        {
            return declared;
        }

        return [("#lib", Path.Combine(frontend.Path, "src", "lib"))];
    }

    /// <summary>
    ///     The test roots of one frontend: its tests folder plus every configured test root under the frontend,
    ///     without duplicates.
    /// </summary>
    /// <param name="config">The consumer configuration that locates the roots and files to read.</param>
    /// <param name="frontend">The frontend whose test roots are wanted.</param>
    /// <returns>The test root paths of the frontend, without duplicates.</returns>
    private static List<string> TestRoots(ConsumerConfig config, FrontendConfig frontend)
    {
        var roots = new List<string> { Path.Combine(frontend.Path, "tests") };

        foreach (var root in config.TestRoots)
        {
            if (root.StartsWith(frontend.Path + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                && !roots.Contains(root, StringComparer.OrdinalIgnoreCase))
            {
                roots.Add(root);
            }
        }

        return roots;
    }

    /// <summary>Parses one response; a handshake mismatch fails every frontend it was asked for.</summary>
    /// <param name="web">The web frontends the reader was asked for.</param>
    /// <param name="output">The reader process output text to parse.</param>
    /// <returns>The facts stated in the response, or one failed fact set per frontend on a handshake mismatch.</returns>
    internal static IReadOnlyList<FrontendFacts> ParseResponse(IReadOnlyList<FrontendConfig> web, string output)
    {
        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(output);
        }
        catch (JsonException)
        {
            return FailAll(web, "the TypeScript reader output was not a JSON response.");
        }

        using (document)
        {
            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("protocol", out var protocol)
                || protocol.ValueKind != JsonValueKind.Number
                || !protocol.TryGetInt32(out var version))
            {
                return FailAll(web, "the TypeScript reader response names no protocol version.");
            }

            if (version != Protocol)
            {
                return FailAll(web, $"the TypeScript reader handshake names protocol {version}, not protocol {Protocol}.");
            }

            if (!root.TryGetProperty("reader", out var reader)
                || reader.ValueKind != JsonValueKind.String
                || !root.TryGetProperty("typescript", out var typescript)
                || typescript.ValueKind != JsonValueKind.String)
            {
                return FailAll(web, "the TypeScript reader handshake names no reader or TypeScript version.");
            }

            var byName = new Dictionary<string, JsonElement>(StringComparer.Ordinal);

            if (root.TryGetProperty("frontends", out var frontends) && frontends.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in frontends.EnumerateArray())
                {
                    if (entry.TryGetProperty("name", out var name) && name.GetString() is { } named)
                    {
                        byName[named] = entry.Clone();
                    }
                }
            }

            var found = new List<FrontendFacts>();

            foreach (var frontend in web)
            {
                found.Add(byName.TryGetValue(frontend.Name, out var entry)
                    ? ParseFrontend(frontend.Name, entry)
                    : FrontendFacts.Failed(
                        frontend.Name, Finding.TypeScriptReader,
                        $"the TypeScript reader returned no facts for frontend '{frontend.Name}'."));
            }

            return found;
        }
    }

    /// <summary>One failed fact set per web frontend, each carrying the same cause.</summary>
    /// <param name="web">The web frontends the reader is asked for.</param>
    /// <param name="cause">Why every frontend failed, recorded on each fact set.</param>
    /// <returns>One failed fact set per frontend, each carrying the cause.</returns>
    private static IReadOnlyList<FrontendFacts> FailAll(IReadOnlyList<FrontendConfig> web, string cause) =>
        [.. web.Select(frontend => FrontendFacts.Failed(frontend.Name, Finding.TypeScriptReader, cause))];

    /// <summary>The facts one response entry states for the named frontend.</summary>
    /// <param name="name">The frontend name the entry belongs to.</param>
    /// <param name="entry">The response entry object for the frontend.</param>
    /// <returns>The facts stated by one response entry.</returns>
    private static FrontendFacts ParseFrontend(string name, JsonElement entry) =>
        new(
            name,
            Finding.TypeScriptReader,
            Qualified: true,
            Failure: null,
            Modules: ArrayOf(entry, "modules", element => new ModuleFact(
                Text(element, "folder"), Text(element, "file"), Line(element), Strings(element, "marks"))),
            Routes: ArrayOf(entry, "routes", element => new RouteFact(
                Text(element, "file"), Line(element), Text(element, "address"), Strings(element, "marks"),
                ArrayOf(element, "calls", call => new CallFact(Text(call, "operation"), Text(call, "file"), Line(call), Flag(call, "fromLayout"))),
                Navigations: ArrayOf(element, "navigations", navigation => new NavigationFact(Text(navigation, "path"), Text(navigation, "file"), Line(navigation), Flag(navigation, "fromLayout"))),
                Links: ArrayOf(element, "links", link => new LinkFact(Text(link, "pattern"), Text(link, "file"), Line(link), Flag(link, "fromLayout"))))),
            Tests: ArrayOf(entry, "tests", element => new BrowserTestFact(
                Text(element, "file"), Line(element), Text(element, "title"), Strings(element, "proves"),
                element.TryGetProperty("flow", out var flow) && flow.ValueKind == JsonValueKind.String
                    ? flow.GetString()
                    : null,
                Strings(element, "gotos"), Strings(element, "codes"), Strings(element, "texts"))),
            Diagnostics: ArrayOf(entry, "diagnostics", element => new FrontendDiagnostic(
                Text(element, "file"), Line(element), Text(element, "message"))))
        {
            VitestTests = ArrayOf(entry, "vitestTests", element => new VitestTestFact(
                Text(element, "file"), Line(element), Text(element, "title"), Strings(element, "proves"),
                element.TryGetProperty("expectations", out var count) && count.TryGetInt32(out var n) ? n : 0)),
            Invalidations = ArrayOf(entry, "invalidations", element => new InvalidationFact(
                Text(element, "file"), Line(element), Text(element, "command"), Strings(element, "invalidates"))),
            RefusalSwitches = ArrayOf(entry, "refusalSwitches", element => new RefusalSwitchFact(
                Text(element, "file"), Line(element), Text(element, "useCase"), Strings(element, "handledCodes"), Flag(element, "usesSharedPresenter"))),
            PrefetchCatches = ArrayOf(entry, "prefetchCatches", element => new PrefetchFact(
                Text(element, "file"), Line(element), Text(element, "query"), Flag(element, "hasCatch"))),
            TsConfigFlags = ParseTsConfigFlags(entry),
        };

    /// <summary>Reads optional tsconfig strict flags from a frontend response entry.</summary>
    /// <param name="entry">The frontend JSON element.</param>
    /// <returns>The parsed flags, or null when absent.</returns>
    private static TsConfigFlagsFact? ParseTsConfigFlags(JsonElement entry) =>
        entry.TryGetProperty("tsconfigFlags", out var flags) && flags.ValueKind == JsonValueKind.Object
            ? new TsConfigFlagsFact(
                Text(flags, "file"),
                Flag(flags, "strict"),
                Flag(flags, "noUncheckedIndexedAccess"),
                Flag(flags, "noImplicitOverride"),
                Flag(flags, "noFallthroughCasesInSwitch"),
                Flag(flags, "verbatimModuleSyntax"))
            : null;

    /// <summary>
    ///     The entries of an array field of a JSON object, converted one by one, or an empty list when the
    ///     field is absent or not an array.
    /// </summary>
    /// <typeparam name="T">The fact type one array entry converts to.</typeparam>
    /// <param name="owner">The JSON object that holds the field.</param>
    /// <param name="field">The field name to read.</param>
    /// <param name="read">Converts one array entry to its fact.</param>
    /// <returns>The entries of the array field, or an empty list when the field is absent or not an array.</returns>
    private static IReadOnlyList<T> ArrayOf<T>(JsonElement owner, string field, Func<JsonElement, T> read) =>
        owner.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.Array
            ? [.. value.EnumerateArray().Select(read)]
            : [];

    /// <summary>
    ///     The text entries of an array field of a JSON object, or an empty list when the field is absent or
    ///     not an array.
    /// </summary>
    /// <param name="owner">The JSON object that holds the field.</param>
    /// <param name="field">The field name to read.</param>
    /// <returns>The text entries of the array field, or an empty list when the field is absent or not an array.</returns>
    private static IReadOnlyList<string> Strings(JsonElement owner, string field) =>
        owner.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.Array
            ? [.. value.EnumerateArray()
                .Where(entry => entry.ValueKind == JsonValueKind.String)
                .Select(entry => entry.GetString()!)]
            : [];

    /// <summary>The text of a field of a JSON object, or an empty string when it is absent or not text.</summary>
    /// <param name="owner">The JSON object that holds the field.</param>
    /// <param name="field">The field name to read.</param>
    /// <returns>The text of the field, or an empty string when it is absent or not text.</returns>
    private static string Text(JsonElement owner, string field) =>
        owner.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    /// <summary>The line a response entry states, or 1 when it states none or a non-positive line.</summary>
    /// <param name="owner">The JSON object that holds the field.</param>
    /// <returns>The line the entry states, or 1 when it states none or a non-positive line.</returns>
    private static int Line(JsonElement owner) =>
        owner.TryGetProperty("line", out var value) && value.TryGetInt32(out var line) && line > 0 ? line : 1;

    /// <summary>
    ///     Reads through the content cache: facts are keyed by the bundle and Node, the
    ///     frontend settings, and the relative path and content hash of every file the
    ///     reader can reach, so identical source under a different root reuses one read.
    ///     Stored facts carry placeholders for the frontend, client and consumer roots,
    ///     and a hit rewrites them to the caller's roots. A failed read is never kept,
    ///     and a custom reader variable bypasses the cache.
    /// </summary>
    /// <param name="config">The consumer configuration that locates the roots and files to read.</param>
    /// <returns>The facts of every Svelte frontend, in declared order.</returns>
    static IReadOnlyList<FrontendFacts> ReadCached(ConsumerConfig config)
    {
        var bundle = LocateBundle();
        var node = FindNode();
        var web = config.Frontends.Where(frontend => frontend.Platform is "svelte").ToList();

        if (web.Count == 0 || node is null || bundle is null || !File.Exists(bundle) || ReaderOverrideSet())
        {
            return Read(config, bundle, node);
        }

        string? key;

        try
        {
            key = CacheKey(config, web, bundle, node);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Read(config, bundle, node);
        }

        var entry = ContentCache.GetOrAdd(
            key,
            _ => new Lazy<IReadOnlyList<FrontendFacts>>(() =>
            {
                var raw = Read(config, bundle, node);

                return [.. raw.Select(facts => CloneFacts(facts, path => ToToken(path, FrontendOf(web, facts), config)))];
            }));

        IReadOnlyList<FrontendFacts> stored;

        try
        {
            stored = entry.Value;
        }
        catch
        {
            ContentCache.TryRemove(KeyValuePair.Create(key, entry));
            throw;
        }

        if (stored.Any(facts => facts.Failure is not null))
        {
            ContentCache.TryRemove(KeyValuePair.Create(key, entry));
        }

        return [.. stored.Select(facts => CloneFacts(facts, path => FromToken(path, FrontendOf(web, facts), config)))];
    }

    /// <summary>Environment variables that name a custom frontend reader, which the content cache must not shadow.</summary>
    static readonly string[] ReaderOverrideVariables =
    [
        "LITESPEC_FE_READER",
        "LITESPEC_FE_READER_BUNDLE",
        "LITESPEC_FRONTEND_READER",
        "LITESPEC_TS_READER",
    ];

    /// <summary>Whether a variable names a custom frontend reader, which the content cache must not shadow.</summary>
    /// <returns>True when a custom reader variable is set.</returns>
    static bool ReaderOverrideSet() =>
        ReaderOverrideVariables.Any(name => CliHost.Variable(name) is { Length: > 0 });

    /// <summary>The web frontend a fact set belongs to, by name.</summary>
    /// <param name="web">The web frontends the read asked for.</param>
    /// <param name="facts">The fact set to place.</param>
    /// <returns>The frontend the fact set belongs to.</returns>
    static FrontendConfig FrontendOf(IReadOnlyList<FrontendConfig> web, FrontendFacts facts) =>
        web.First(frontend => frontend.Name == facts.Name);

    /// <summary>
    ///     The cache key of one read: the protocol, bundle and Node, every frontend
    ///     setting the request carries, and the relative path and content hash of every
    ///     file under the consumer root, plus any frontend or client folder outside it.
    /// </summary>
    /// <param name="config">The consumer configuration that locates the roots and files to read.</param>
    /// <param name="web">The web frontends the read asks for.</param>
    /// <param name="bundle">The reader bundle path to run.</param>
    /// <param name="node">The Node executable path to run.</param>
    /// <returns>The content hash of the read, as hex text.</returns>
    static string CacheKey(ConsumerConfig config, IReadOnlyList<FrontendConfig> web, string bundle, string node)
    {
        var hash = new Sha256();

        void Add(string text) => hash.Append(Encoding.UTF8.GetBytes(text + "\n"));

        void AddFile(string label, string file)
        {
            var bytes = File.ReadAllBytes(file);
            Add($"file={label} bytes={bytes.Length}");
            hash.Append(Sha256.Hash(bytes));
        }

        Add($"protocol={Protocol}");
        Add($"node={node}");
        var bundleInfo = new FileInfo(bundle);
        Add($"bundle={Path.GetFullPath(bundle)} bytes={bundleInfo.Length} hash={BundleHash(bundle, bundleInfo)}");

        var roots = new List<(string Prefix, string Path)>();
        var seenRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddRoot(string prefix, string path)
        {
            if (path.Length == 0 || !Directory.Exists(path))
            {
                return;
            }

            var full = Path.GetFullPath(path);

            if (seenRoots.Add(full))
            {
                roots.Add((prefix, full));
            }
        }

        foreach (var frontend in web)
        {
            Add($"frontend={frontend.Name} platform={frontend.Platform} path={RelativeTo(config.Root, frontend.Path)}");
            Add($"routes={RelativeTo(config.Root, frontend.RoutesRoot)} modules={RelativeTo(config.Root, frontend.ModulesRoot)} frame={RelativeTo(config.Root, frontend.FrameRoot)}");
            var testRoots = TestRoots(config, frontend);
            Add($"testRoots={string.Join(",", testRoots.Select(root => RelativeTo(config.Root, root)))}");
            Add($"apiClient={RelativeTo(config.Root, config.ApiClientSrc)}");

            foreach (var (alias, target) in Aliases(frontend))
            {
                Add($"alias={alias}->{RelativeTo(config.Root, target)}");
            }

            AddRoot($"{FrontendToken}:{frontend.Name}", frontend.Path);

            foreach (var testRoot in testRoots)
            {
                AddRoot($"{FrontendToken}:{frontend.Name}:test", testRoot);
            }
        }

        AddRoot(ApiClientToken, config.ApiClientSrc);

        foreach (var (prefix, tree) in roots)
        {
            var files = FilesUnder(tree)
                .Select(file => (Label: $"{prefix}/{RelativeTo(tree, file)}", File: file))
                .OrderBy(entry => entry.Label, StringComparer.Ordinal)
                .ToList();

            foreach (var (label, file) in files)
            {
                AddFile(label, file);
            }
        }

        return Convert.ToHexString(hash.Finish());
    }

    /// <summary>The content hash of the reader bundle, reused while its length and stamp stand.</summary>
    /// <param name="bundle">The reader bundle path.</param>
    /// <param name="info">The bundle's length and stamp.</param>
    /// <returns>The bundle content hash, as hex text.</returns>
    static string BundleHash(string bundle, FileInfo info)
    {
        var key = Path.GetFullPath(bundle);

        if (BundleHashes.TryGetValue(key, out var cached)
            && cached.Length == info.Length
            && cached.Ticks == info.LastWriteTimeUtc.Ticks)
        {
            return cached.Hash;
        }

        var hash = Convert.ToHexString(Sha256.Hash(File.ReadAllBytes(bundle)));
        BundleHashes[key] = (info.Length, info.LastWriteTimeUtc.Ticks, hash);

        return hash;
    }

    /// <summary>Every file under a folder, without descending into dependency, build or cache folders.</summary>
    /// <param name="root">The folder to enumerate.</param>
    /// <returns>The file paths under the folder, in no stated order.</returns>
    static IEnumerable<string> FilesUnder(string root)
    {
        var pending = new Stack<string>();
        pending.Push(root);

        while (pending.TryPop(out var folder))
        {
            foreach (var entry in Directory.EnumerateFileSystemEntries(folder))
            {
                if (Directory.Exists(entry) && !File.Exists(entry))
                {
                    if (!CacheExcludedFolders.Contains(Path.GetFileName(entry)))
                    {
                        pending.Push(entry);
                    }
                }
                else if (File.Exists(entry))
                {
                    yield return entry;
                }
            }
        }
    }

    /// <summary>A path relative to a folder, with forward slashes, or the path itself when it stands outside.</summary>
    /// <param name="folder">The folder the path is relative to.</param>
    /// <param name="path">The path to relativize.</param>
    /// <returns>The relative forward-slash path, or the path itself.</returns>
    static string RelativeTo(string folder, string path) =>
        folder.Length == 0 || path.Length == 0
            ? path.Replace('\\', '/')
            : Path.GetRelativePath(folder, path).Replace('\\', '/');

    /// <summary>Whether a path is a folder or stands under it.</summary>
    /// <param name="folder">The folder to test against.</param>
    /// <param name="path">The path to test.</param>
    /// <returns>True when the path stands under the folder.</returns>
    static bool Under(string folder, string path) =>
        path.Equals(folder, StringComparison.OrdinalIgnoreCase)
        || path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    /// <summary>Replaces a path's root prefix with its placeholder, for storage.</summary>
    /// <param name="path">The fact path to placehold.</param>
    /// <param name="frontend">The frontend the fact set belongs to.</param>
    /// <param name="config">The consumer configuration the read ran under.</param>
    /// <returns>The path with its root prefix held by a placeholder.</returns>
    static string ToToken(string path, FrontendConfig frontend, ConsumerConfig config)
    {
        var slash = path.Replace('\\', '/');
        slash = ReplacePrefix(slash, FileText.Slash(frontend.Path), FrontendToken);

        if (config.ApiClientSrc.Length > 0)
        {
            slash = ReplacePrefix(slash, FileText.Slash(config.ApiClientSrc), ApiClientToken);
        }

        return ReplacePrefix(slash, FileText.Slash(config.Root), RootToken);
    }

    /// <summary>Restores a stored path's placeholder to the caller's roots.</summary>
    /// <param name="path">The stored fact path.</param>
    /// <param name="frontend">The frontend the fact set belongs to.</param>
    /// <param name="config">The consumer configuration reading now.</param>
    /// <returns>The path under the caller's roots.</returns>
    static string FromToken(string path, FrontendConfig frontend, ConsumerConfig config)
    {
        var restored = ReplaceToken(path, FrontendToken, FileText.Slash(frontend.Path));

        if (config.ApiClientSrc.Length > 0)
        {
            restored = ReplaceToken(restored, ApiClientToken, FileText.Slash(config.ApiClientSrc));
        }

        return ReplaceToken(restored, RootToken, FileText.Slash(config.Root));
    }

    /// <summary>Replaces a path's exact prefix, or the prefix through its first separator, with a token.</summary>
    /// <param name="path">The path to rewrite.</param>
    /// <param name="prefix">The forward-slash prefix to replace.</param>
    /// <param name="token">The placeholder to put in its place.</param>
    /// <returns>The rewritten path.</returns>
    static string ReplacePrefix(string path, string prefix, string token) =>
        prefix.Length == 0
            ? path
            : path.Equals(prefix, StringComparison.Ordinal)
                ? token
                : path.StartsWith(prefix + "/", StringComparison.Ordinal)
                    ? token + path[prefix.Length..]
                    : path;

    /// <summary>Replaces a placeholder at a path's head, or the whole path, with a root.</summary>
    /// <param name="path">The stored path to rewrite.</param>
    /// <param name="token">The placeholder to replace.</param>
    /// <param name="root">The forward-slash root to put in its place.</param>
    /// <returns>The rewritten path.</returns>
    static string ReplaceToken(string path, string token, string root) =>
        path.Equals(token, StringComparison.Ordinal)
            ? root
            : path.StartsWith(token + "/", StringComparison.Ordinal)
                ? root + path[token.Length..]
                : path;

    /// <summary>A fresh copy of one fact set with every file path rewritten.</summary>
    /// <param name="facts">The fact set to copy.</param>
    /// <param name="rewrite">The path rewrite to apply to every file path.</param>
    /// <returns>The copied fact set.</returns>
    static FrontendFacts CloneFacts(FrontendFacts facts, Func<string, string> rewrite) =>
        new(
            facts.Name,
            facts.Reader,
            facts.Qualified,
            facts.Failure,
            Modules: [.. facts.Modules.Select(module => new ModuleFact(
                rewrite(module.Folder), rewrite(module.File), module.Line, [.. module.Marks]))],
            Routes:
            [
                .. facts.Routes.Select(route => new RouteFact(
                    rewrite(route.File), route.Line, route.Address, [.. route.Marks],
                    [.. route.Calls.Select(call => new CallFact(call.Operation, rewrite(call.File), call.Line, call.FromLayout))],
                    Styles: route.Styles is null ? null : [.. route.Styles],
                    Navigations: route.Navigations is null
                        ? null
                        : [.. route.Navigations.Select(navigation => new NavigationFact(
                            navigation.Path, rewrite(navigation.File), navigation.Line, navigation.FromLayout))],
                    Links: route.Links is null
                        ? null
                        : [.. route.Links.Select(link => new LinkFact(link.Pattern, rewrite(link.File), link.Line, link.FromLayout))])),
            ],
            Tests:
            [
                .. facts.Tests.Select(test => new BrowserTestFact(
                    rewrite(test.File), test.Line, test.Title, [.. test.Proves], test.Flow,
                    [.. test.Gotos], [.. test.Codes], [.. test.Texts])),
            ],
            Diagnostics: [.. facts.Diagnostics.Select(diagnostic => new FrontendDiagnostic(
                rewrite(diagnostic.File), diagnostic.Line, diagnostic.Message))])
        {
            VitestTests = [.. facts.VitestTests.Select(test => test with { File = rewrite(test.File) })],
            Invalidations = [.. facts.Invalidations.Select(item => item with { File = rewrite(item.File) })],
            RefusalSwitches = [.. facts.RefusalSwitches.Select(item => item with { File = rewrite(item.File) })],
            PrefetchCatches = [.. facts.PrefetchCatches.Select(item => item with { File = rewrite(item.File) })],
            TsConfigFlags = facts.TsConfigFlags is { } flags ? flags with { File = rewrite(flags.File) } : null,
        };

    /// <summary>Whether a response entry sets the named flag: true only when the field is present and true.</summary>
    /// <param name="owner">The JSON object that holds the field.</param>
    /// <param name="field">The field name to read.</param>
    /// <returns>True when the field is present and true; otherwise false.</returns>
    private static bool Flag(JsonElement owner, string field) =>
        owner.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.True;
}
