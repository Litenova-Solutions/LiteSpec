using System.Text.Json.Nodes;

namespace LiteSpec.Cli.Model.Configuration;

/// <summary>
///     The top-level <c>verify</c> block of the consumer declaration: where the API host listens,
///     how a cast person signs in, the fixed values probes name, and the persistence and production
///     settings. Every part is optional; an absent block reads as <see cref="Empty"/>.
/// </summary>
/// <param name="BaseUrl">The API host address, or null when the declaration names none.</param>
/// <param name="SignIn">The requests that sign one cast person in, in order.</param>
/// <param name="Values">The fixed values a probe path or body names as {name}.</param>
/// <param name="Headers">The headers sent on every sign-in and probe request, such as a marker header cookie writes need.</param>
/// <param name="ValuesFrom">The command whose JSON object output overlays the fixed values, or null for none.</param>
/// <param name="Cleanup">The optional shell command run after all scenario probes complete, or null for none.</param>
/// <param name="Persistence">The persistence harness, or null when the declaration names none.</param>
/// <param name="Production">The production smoke settings, or null when the declaration names none.</param>
/// <param name="UiBaseUrl">The web UI host address for full verification, or null when omitted.</param>
/// <param name="Filmstrip">The optional shell command that renders the cast-seeded filmstrip during full verification, or null when omitted.</param>
/// <param name="Ui">The UI audit options of the <c>verify.ui</c> block, or null when the declaration names none.</param>
/// <param name="Tests">The optional shell command that runs backend and unit tests with result output before the model check during full verification, or null when omitted.</param>
/// <param name="Withheld">The optional shell command that executes the held-back proofs under .litespec/proof/withheld/ during full verification, or null when omitted.</param>
sealed record VerifyConfig(
    string? BaseUrl,
    IReadOnlyList<VerifyRequest> SignIn,
    IReadOnlyDictionary<string, string> Values,
    IReadOnlyDictionary<string, string> Headers,
    string? ValuesFrom,
    string? Cleanup,
    VerifyPersistence? Persistence,
    VerifyProduction? Production,
    string? UiBaseUrl = null,
    string? Filmstrip = null,
    VerifyUi? Ui = null,
    string? Tests = null,
    string? Withheld = null)
{
    /// <summary>Gets the settings of a declaration with no <c>verify</c> block.</summary>
    public static VerifyConfig Empty { get; } = new(null, [], new Dictionary<string, string>(StringComparer.Ordinal), new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase), null, null, null, null, null, null);

    /// <summary>Reads the <c>verify</c> block, or returns <see cref="Empty"/> when the block is absent.</summary>
    /// <param name="block">The <c>verify</c> object of the declaration, or null.</param>
    /// <returns>The verify settings.</returns>
    public static VerifyConfig Read(JsonObject? block)
    {
        if (block is null)
        {
            return Empty;
        }

        var signIn = new List<VerifyRequest>();

        if (block["signIn"] is JsonArray requests)
        {
            foreach (var request in requests.OfType<JsonObject>())
            {
                if (Text(request, "method") is { } method && Text(request, "path") is { } path)
                {
                    signIn.Add(new VerifyRequest(method, path, request["body"]?.DeepClone()));
                }
            }
        }

        var values = new Dictionary<string, string>(StringComparer.Ordinal);

        if (block["values"] is JsonObject named)
        {
            foreach (var (name, value) in named)
            {
                if (value is JsonValue scalar)
                {
                    values[name] = scalar.ToString();
                }
            }
        }

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (block["headers"] is JsonObject sent)
        {
            foreach (var (name, value) in sent)
            {
                if (value is JsonValue scalar)
                {
                    headers[name] = scalar.ToString();
                }
            }
        }

        var persistence = block["persistence"] is JsonObject harness && Text(harness, "command") is { } command
            ? new VerifyPersistence(command)
            : null;

        VerifyProduction? production = null;

        if (block["production"] is JsonObject smoke
            && Text(smoke, "compose") is { } compose
            && Text(smoke, "envFile") is { } envFile
            && Text(smoke, "baseUrl") is { } smokeUrl
            && Text(smoke, "health") is { } health)
        {
            var paths = smoke["paths"] is JsonArray listed
                ? listed.OfType<JsonValue>().Select(path => path.ToString()).Where(path => path.Length > 0).ToList()
                : [];
            production = new VerifyProduction(compose, envFile, smokeUrl, Text(smoke, "migrate"), health, paths);
        }

        VerifyUi? ui = null;

        if (block["ui"] is JsonObject uiBlock)
        {
            ui = new VerifyUi(
                StringList(uiBlock, "states"),
                Text(uiBlock, "storageState"),
                IntList(uiBlock, "widths"),
                StringList(uiBlock, "schemes"),
                Text(uiBlock, "routes"));
        }

        return new VerifyConfig(
            Text(block, "baseUrl"),
            signIn,
            values,
            headers,
            Text(block, "valuesFrom"),
            Text(block, "cleanup"),
            persistence,
            production,
            Text(block, "uiBaseUrl"),
            Text(block, "filmstrip"),
            ui,
            Text(block, "tests"),
            Text(block, "withheld"));
    }

    /// <summary>The non-empty string a property holds, or null.</summary>
    /// <param name="node">The object to read.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The string, or null when the property is absent, not a string, or empty.</returns>
    private static string? Text(JsonObject node, string name) =>
        node[name] is JsonValue value && value.TryGetValue<string>(out var text) && text.Length > 0 ? text : null;

    /// <summary>The non-empty strings a list property holds, in declaration order.</summary>
    /// <param name="node">The object to read.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The string entries, or an empty list when the property is absent or not a list.</returns>
    private static List<string> StringList(JsonObject node, string name) =>
        node[name] is JsonArray entries
            ? entries.OfType<JsonValue>().Select(entry => entry.ToString()).Where(entry => entry.Length > 0).ToList()
            : [];

    /// <summary>The integers a list property holds, in declaration order.</summary>
    /// <param name="node">The object to read.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The integer entries, or an empty list when the property is absent or not a list.</returns>
    private static List<int> IntList(JsonObject node, string name)
    {
        var widths = new List<int>();

        if (node[name] is JsonArray entries)
        {
            foreach (var entry in entries.OfType<JsonValue>())
            {
                if (entry.TryGetValue<int>(out var width))
                {
                    widths.Add(width);
                }
                else if (int.TryParse(entry.ToString(), out var parsed))
                {
                    widths.Add(parsed);
                }
            }
        }

        return widths;
    }
}

#pragma warning disable SA1402 // The verify.ui settings live beside VerifyConfig in this file by the slice contract.
/// <summary>The UI audit options of the <c>verify.ui</c> block, forwarded to the UI audit during full verification.</summary>
/// <param name="States">The session states to audit in, in declaration order.</param>
/// <param name="StorageState">The Playwright storage state path, resolved relative to the consumer root when forwarded, or null for none.</param>
/// <param name="Widths">The viewport widths to audit at, in pixels, in declaration order.</param>
/// <param name="Schemes">The color schemes to audit in, in declaration order.</param>
/// <param name="Routes">The routes file path, resolved relative to the consumer root when forwarded, or null to collect routes from the screen records.</param>
sealed record VerifyUi(
    IReadOnlyList<string> States,
    string? StorageState,
    IReadOnlyList<int> Widths,
    IReadOnlyList<string> Schemes,
    string? Routes);
#pragma warning restore SA1402
