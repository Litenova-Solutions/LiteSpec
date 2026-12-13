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

    /// <summary>Reads every Svelte frontend of the consumer, in declared order.</summary>
    /// <param name="config">The consumer configuration that locates the roots and files to read.</param>
    /// <returns>The facts of every Svelte frontend, in declared order.</returns>
    public static IReadOnlyList<FrontendFacts> Read(ConsumerConfig config) =>
        Read(config, LocateBundle(), FindNode());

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
                Text(element, "file"), Line(element), Text(element, "message"))));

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

    /// <summary>Whether a response entry sets the named flag: true only when the field is present and true.</summary>
    /// <param name="owner">The JSON object that holds the field.</param>
    /// <param name="field">The field name to read.</param>
    /// <returns>True when the field is present and true; otherwise false.</returns>
    private static bool Flag(JsonElement owner, string field) =>
        owner.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.True;
}
