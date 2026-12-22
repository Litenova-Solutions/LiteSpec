using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LiteSpec.Standards;
using static LiteSpec.Maintain.Validate.RepositoryWalk;

namespace LiteSpec.Maintain.Validate.Repository;

/// <summary>
///     The published UI Registry checks: the UI Registry payload parses as the
///     copy-in UI Registry item list, every UI Registry item file on disk is registered in it, each
///     item's declared dependencies and registryDependencies match the imports
///     of its files, no UI Registry item file names a consumer product, and each starter
///     template copy of a UI Registry item matches the UI Registry item, each core UI Registry
///     item has a starter copy, and each archetype of the
///     record schema has exactly one default page template, and each UI Registry item an extension owns
///     is listed by that extension and depends only on core items and items of its own extension.
/// </summary>
/// <follows>litespec/core/authoring#run-repeatable-authoring-checks</follows>
internal sealed class RegistryValidator
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="RegistryValidator"/> class.
    /// </summary>
    /// <param name="context">The shared validation context.</param>
    public RegistryValidator(ValidationContext context)
    {
        Context = context;
    }

    /// <summary>Gets the shared validation context.</summary>
    private ValidationContext Context { get; }

    /// <summary>The published UI Registry, relative to the repository root.</summary>
    private const string RegistryRelative = "registry/registry.json";

    /// <summary>The published UI Registry item files directory, relative to the repository root.</summary>
    private const string BlocksRelative = "registry/blocks";

    /// <summary>The starter web root whose UI Registry item copies mirror UI Registry items.</summary>
    private const string StarterWebRelative = "templates/bootstrap/dotnet-svelte/apps/web";

    /// <summary>The starter UI Registry item copies directory, relative to the repository root.</summary>
    private const string StarterBlocksRelative = StarterWebRelative + "/src/lib/components/blocks";

    /// <summary>The UI Registry Preview stylesheet that holds the L0 token block, relative to the repository root.</summary>
    private const string PreviewStylesRelative = "apps/registry/src/app.css";

    /// <summary>The starter stylesheet that holds the L0 token block, relative to the repository root.</summary>
    private const string StarterStylesRelative = StarterWebRelative + "/src/app.css";

    /// <summary>The marker that opens the L0 token block in a stylesheet.</summary>
    private const string TokensStartMarker = "litespec-tokens:start";

    /// <summary>The marker that closes the L0 token block in a stylesheet.</summary>
    private const string TokensEndMarker = "litespec-tokens:end";

    /// <summary>The UI Registry Preview demo loader map, relative to the repository root.</summary>
    private const string ShowcaseDemosRelative = "apps/registry/src/lib/demos/index.ts";

    /// <summary>The consumer target prefix a UI Registry item file lands at in a consumer.</summary>
    private const string BlockTargetPrefix = "src/lib/components/blocks/";

    /// <summary>The template regions a UI Registry item may occupy (plan 5.4, plus the app shell and any region).</summary>
    private static readonly string[] RegionTokens =
    [
        "attention", "summary", "content", "header", "toolbar", "results", "bulk-bar", "pager", "facts", "document",
        "activity", "refusal", "error-summary", "field-groups", "review", "actions", "modes", "panes", "decision", "steps",
        "current-step", "parameters", "sections", "section-rail", "exports", "form", "recovery", "result", "next",
        "lead", "shell", "any",
    ];

    /// <summary>The narrowest container width a UI Registry item may declare, from none to xl.</summary>
    private static readonly string[] ContainerWidthTokens = ["none", "xs", "sm", "md", "lg", "xl"];

    /// <summary>The heading policies a UI Registry item may declare.</summary>
    private static readonly string[] HeadingPolicyTokens = ["none", "section", "page"];

    /// <summary>The states a UI Registry item may draw itself (plan 5.5 rule 7).</summary>
    private static readonly string[] StateTokens = ["ready", "empty", "loading", "error", "forbidden", "first-use", "no-results", "not-found", "submitting", "refused"];

    /// <summary>The record schema whose screen archetype enum is the archetype vocabulary, relative to the repository root.</summary>
    private const string RecordSchemaRelative = "schemas/record.schema.yaml";

    /// <summary>Gets or sets the archetype vocabulary the record schema declares, read once per check run.</summary>
    private string[] ArchetypeVocabulary { get; set; } = [];

    /// <summary>The usage contract fields a registry:lib helper item does not carry.</summary>
    private static readonly string[] UsageFields = ["regions", "minContainerWidth", "ownsChrome", "headingPolicy", "states", "archetypes"];

    /// <summary>The fields one departures entry must name.</summary>
    private static readonly string[] DepartureFields = ["what", "why", "evidence"];

    /// <summary>The read date a source names, such as read 2026-12-12.</summary>
    private static readonly Regex SourceReadDate = new(@"\bread (\d{4}-\d{2}-\d{2})\b");

    // A published UI Registry item names no consumer product and no jurisdiction-specific
    // code set. Each term is spelled in two parts so this validator's own
    // source carries no term it forbids.
    /// <summary>Gets the consumer terms no UI Registry item file may name.</summary>
    private static readonly string[] ConsumerTerms =
    [
        "Lite" + "Count",
        "Kv" + "K",
        "5" + "a",
        "5" + "b",
        "5" + "g",
        "1" + "a",
    ];

    /// <summary>The pattern matching a consumer term as a whole word, in any casing.</summary>
    private static readonly Regex ConsumerPattern = new(
        $@"\b(?:{string.Join("|", ConsumerTerms.Select(Regex.Escape))})\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>The pattern of one import statement at line start, or of a dynamic import anywhere.</summary>
    private static readonly Regex ImportPattern = new(
        @"(?:^[ \t]*import\b[^;]*?['""]([^'""]+)['""]|^[ \t]*export\b[^;]*?\bfrom\s*['""]([^'""]+)['""]|\bimport\s*\(\s*['""]([^'""]+)['""])",
        RegexOptions.Multiline | RegexOptions.Compiled);

    /// <summary>Checks the published UI Registry payload and its UI Registry item files.</summary>
    internal void CheckRegistry()
    {
        CheckConsumerNames();
        CheckTokenParity();
        var add = Context.Add;
        var file = JoinRoot(Context.Root, RegistryRelative);
        if (!File.Exists(file))
        {
            return;
        }

        ArchetypeVocabulary = ReadArchetypeVocabulary();

        string text;
        try
        {
            text = FileText.ReadText(file);
        }
        catch (IOException)
        {
            return;
        }
        catch (UnauthorizedAccessException)
        {
            return;
        }

        JsonDocument registry;
        try
        {
            registry = JsonDocument.Parse(text);
        }
        catch (JsonException exception)
        {
            add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry is not valid JSON: {exception.Message}");
            return;
        }

        using (registry)
        {
            if (registry.RootElement.ValueKind != JsonValueKind.Object)
            {
                add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, "UI registry holds no object at its root");
                return;
            }

            if (!registry.RootElement.TryGetProperty("items", out var itemArray) || itemArray.ValueKind != JsonValueKind.Array)
            {
                add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, "UI registry names no items array");
                return;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var registeredPaths = new HashSet<string>(StringComparer.Ordinal);
            var parsedItems = new List<RegistryItemRecord>();
            foreach (var item in itemArray.EnumerateArray())
            {
                var parsed = CheckRegistryItem(item, seen, registeredPaths);
                if (parsed is not null)
                {
                    parsedItems.Add(parsed);
                }
            }

            CheckCompleteness(registeredPaths);
            CheckTemplateMapping(parsedItems);
            CheckItemImports(parsedItems);
            CheckExtensionItems(parsedItems);
            CheckStarterCopies(parsedItems);
            CheckShowcaseCoverage(parsedItems);
        }
    }

    /// <summary>Checks one UI Registry item: it names one item and files the checkout holds.</summary>
    /// <param name="item">The registry item.</param>
    /// <param name="seen">The item names already reported, in order.</param>
    /// <param name="registeredPaths">The file paths registered by earlier items.</param>
    /// <returns>The parsed item, or null when it names no usable name.</returns>
    private RegistryItemRecord? CheckRegistryItem(JsonElement item, HashSet<string> seen, HashSet<string> registeredPaths)
    {
        var add = Context.Add;
        if (item.ValueKind != JsonValueKind.Object)
        {
            add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, "UI registry holds an item that is no object");
            return null;
        }

        var name = item.TryGetProperty("name", out var nameNode) && nameNode.ValueKind == JsonValueKind.String
            ? nameNode.GetString() ?? string.Empty
            : string.Empty;
        if (name.Length == 0)
        {
            add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, "UI registry holds an item with no name");
            return null;
        }

        if (!seen.Add(name))
        {
            add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry names `{name}` twice");
        }

        CheckItemMeta(item, name);
        var extension = ReadExtension(item, name);
        var defaultTemplateFor = ReadDefaultTemplate(item, name);
        var dependencies = ReadStringArray(item, "dependencies", name);
        var registryDependencies = ReadStringArray(item, "registryDependencies", name);
        var files = new List<RegistryFileRecord>();
        if (!item.TryGetProperty("files", out var fileArray) || fileArray.ValueKind != JsonValueKind.Array || fileArray.GetArrayLength() == 0)
        {
            add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{name}` names no files");
            return new RegistryItemRecord(name, files, dependencies, registryDependencies, defaultTemplateFor, extension);
        }

        foreach (var entry in fileArray.EnumerateArray())
        {
            var path = entry.ValueKind == JsonValueKind.Object
                && entry.TryGetProperty("path", out var pathNode)
                && pathNode.ValueKind == JsonValueKind.String
                ? pathNode.GetString() ?? string.Empty
                : string.Empty;
            if (path.Length == 0)
            {
                add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{name}` names a file with no path");
                continue;
            }

            var target = entry.ValueKind == JsonValueKind.Object
                && entry.TryGetProperty("target", out var targetNode)
                && targetNode.ValueKind == JsonValueKind.String
                ? targetNode.GetString()
                : null;
            var registeredPath = NormalizeRegisteredPath(path);
            if (!registeredPaths.Add(registeredPath))
            {
                add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry names file `{path}` twice");
            }

            files.Add(new RegistryFileRecord(registeredPath, target));
            if (!File.Exists(JoinRoot(Context.Root, registeredPath)))
            {
                add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{name}` names missing file `{path}`");
            }
        }

        return new RegistryItemRecord(name, files, dependencies, registryDependencies, defaultTemplateFor, extension);
    }

    /// <summary>Reads the extension a UI Registry item belongs to from its meta object, reporting a field that is no text.</summary>
    /// <param name="item">The registry item.</param>
    /// <param name="name">The item name, for the diagnostic.</param>
    /// <returns>The extension name, or null when the item is core or names no usable extension.</returns>
    private string? ReadExtension(JsonElement item, string name)
    {
        if (!item.TryGetProperty("meta", out var meta) || meta.ValueKind != JsonValueKind.Object || !meta.TryGetProperty("extension", out var node))
        {
            return null;
        }

        if (node.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(node.GetString()))
        {
            Context.Add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI Registry item `{name}` holds `extension` that is no text");
            return null;
        }

        return node.GetString();
    }

    /// <summary>Reads the extensions the manifest declares, each with the UI Registry items it lists in registryItems.</summary>
    /// <returns>The listed item names by extension name, or null when the manifest cannot be read (its own checks report that).</returns>
    private Dictionary<string, List<string>>? ReadExtensionItems()
    {
        var declared = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        if (!File.Exists(JoinRoot(Context.Root, LiteSpecHome.ManifestFile)))
        {
            return declared;
        }

        JsonObject manifest;
        try
        {
            manifest = LiteSpecHome.ReadManifest(Context.Root);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or LiteSpec.Model.JsonTextException)
        {
            return null;
        }

        if (manifest["extensions"] is JsonObject extensions)
        {
            foreach (var (extension, node) in extensions)
            {
                declared[extension] = node is JsonObject entry ? ManifestValidator.JsonStrings(entry["registryItems"]) : [];
            }
        }

        return declared;
    }

    /// <summary>
    ///     Checks which UI Registry items each extension owns: an item names an extension the manifest declares, the
    ///     extension lists that item and no other, and an item depends only on core items and on items of its own extension.
    /// </summary>
    /// <param name="items">The parsed registry items.</param>
    private void CheckExtensionItems(List<RegistryItemRecord> items)
    {
        var declared = ReadExtensionItems();
        if (declared is null)
        {
            return;
        }

        var add = Context.Add;
        var byName = new Dictionary<string, RegistryItemRecord>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            byName.TryAdd(item.Name, item);
        }

        foreach (var item in items)
        {
            if (item.Extension is { } unknown && !declared.ContainsKey(unknown))
            {
                add(RegistryRelative, 1, MaintainerDiagnostics.Codes.RegistryExtensionUnknown, $"UI Registry item `{item.Name}` names extension `{unknown}`, which the manifest does not declare");
            }
            else if (item.Extension is { } owner && !declared[owner].Contains(item.Name, StringComparer.Ordinal))
            {
                add(RegistryRelative, 1, MaintainerDiagnostics.Codes.RegistryExtensionListing, $"UI Registry item `{item.Name}` names extension `{owner}`, whose registryItems do not list it");
            }

            foreach (var dependency in item.RegistryDependencies)
            {
                if (byName.TryGetValue(dependency, out var target) && target.Extension is { } required && required != item.Extension)
                {
                    add(RegistryRelative, 1, MaintainerDiagnostics.Codes.RegistryExtensionDependency, $"UI Registry item `{item.Name}` depends on `{dependency}`, which extension `{required}` owns; an item depends only on core items and on items of its own extension");
                }
            }
        }

        foreach (var (extension, names) in declared)
        {
            foreach (var name in names)
            {
                if (!byName.TryGetValue(name, out var listed))
                {
                    add(LiteSpecHome.ManifestFile, 1, MaintainerDiagnostics.Codes.RegistryExtensionListing, $"extension `{extension}` lists UI Registry item `{name}`, which the registry does not hold");
                }
                else if (listed.Extension != extension)
                {
                    add(LiteSpecHome.ManifestFile, 1, MaintainerDiagnostics.Codes.RegistryExtensionListing, $"extension `{extension}` lists `{name}`, whose meta.extension is {(listed.Extension is { } other ? $"`{other}`" : "absent")}");
                }
            }
        }
    }

    /// <summary>Reads the archetype a page template item is the default for (plan 5.4, the archetype-to-template mapping).</summary>
    /// <param name="item">The registry item.</param>
    /// <param name="name">The item name, for the diagnostic.</param>
    /// <returns>The archetype the item names in defaultTemplateFor, or null when it names none or names none validly.</returns>
    private string? ReadDefaultTemplate(JsonElement item, string name)
    {
        var add = Context.Add;
        if (!item.TryGetProperty("meta", out var meta) || meta.ValueKind != JsonValueKind.Object || !meta.TryGetProperty("defaultTemplateFor", out var node))
        {
            return null;
        }

        var type = item.TryGetProperty("type", out var typeNode) && typeNode.ValueKind == JsonValueKind.String ? typeNode.GetString() : null;
        if (type != "registry:block")
        {
            add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{name}` holds `defaultTemplateFor`, which only a registry:block page template may hold");
            return null;
        }

        if (node.ValueKind != JsonValueKind.String || Array.IndexOf(ArchetypeVocabulary, node.GetString()) < 0)
        {
            add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{name}` holds `defaultTemplateFor` {node.GetRawText()}, which is no accepted archetype");
            return null;
        }

        var archetype = node.GetString()!;
        var serves = meta.TryGetProperty("archetypes", out var archetypes)
            && archetypes.ValueKind == JsonValueKind.Array
            && archetypes.EnumerateArray().Any(entry => entry.ValueKind == JsonValueKind.String && entry.GetString() == archetype);
        if (!serves)
        {
            add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{name}` names `{archetype}` in `defaultTemplateFor`, but its `archetypes` do not list `{archetype}`");
        }

        return archetype;
    }

    /// <summary>Reads the screen archetype vocabulary from the record schema's archetype enum.</summary>
    /// <returns>The accepted archetypes in schema order; empty when the schema cannot be read or declares none.</returns>
    private string[] ReadArchetypeVocabulary()
    {
        var file = JoinRoot(Context.Root, RecordSchemaRelative);
        JsonNode? schema;
        try
        {
            schema = RecordText.Read(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or LiteSpec.Model.JsonTextException or JsonException)
        {
            Context.Add(RecordSchemaRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, "record schema cannot be read, so the archetype vocabulary of the UI Registry cannot be checked");
            return [];
        }

        var values = FindArchetypeEnum(schema);
        if (values is null)
        {
            Context.Add(RecordSchemaRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, "record schema declares no archetype enum, so the archetype vocabulary of the UI Registry cannot be checked");
            return [];
        }

        return values.Select(value => value?.GetValue<string>() ?? string.Empty).Where(value => value.Length > 0).ToArray();
    }

    /// <summary>Finds the enum of the first property named archetype in a record schema.</summary>
    /// <param name="node">The schema node to search.</param>
    /// <returns>The enum values, or null when no archetype property declares one.</returns>
    private static JsonArray? FindArchetypeEnum(JsonNode? node)
    {
        if (node is JsonObject obj)
        {
            if (obj["archetype"] is JsonObject field && field["enum"] is JsonArray values)
            {
                return values;
            }

            foreach (var child in obj)
            {
                var found = FindArchetypeEnum(child.Value);
                if (found is not null)
                {
                    return found;
                }
            }
        }
        else if (node is JsonArray array)
        {
            foreach (var child in array)
            {
                var found = FindArchetypeEnum(child);
                if (found is not null)
                {
                    return found;
                }
            }
        }

        return null;
    }

    /// <summary>Reports each archetype of the record schema that no page template item is the default for, or that more than one is.</summary>
    /// <param name="items">The parsed registry items.</param>
    private void CheckTemplateMapping(List<RegistryItemRecord> items)
    {
        var add = Context.Add;
        foreach (var archetype in ArchetypeVocabulary)
        {
            var named = items.Where(item => item.DefaultTemplateFor == archetype).Select(item => item.Name).ToList();
            if (named.Count == 0)
            {
                add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"archetype `{archetype}` has no default page template; name it in `defaultTemplateFor` of one registry:block item");
            }
            else if (named.Count > 1)
            {
                add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"archetype `{archetype}` has more than one default page template: {string.Join(", ", named.Select(name => "`" + name + "`"))}");
            }
        }
    }

    /// <summary>Reads one declared string array of a registry item, reporting a malformed array once.</summary>
    /// <param name="item">The registry item.</param>
    /// <param name="property">The array property to read.</param>
    /// <param name="name">The item name, for the diagnostic.</param>
    /// <returns>The declared entries in order; an absent array reads as none.</returns>
    private List<string> ReadStringArray(JsonElement item, string property, string name)
    {
        if (!item.TryGetProperty(property, out var node))
        {
            return [];
        }

        if (node.ValueKind != JsonValueKind.Array)
        {
            Context.Add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{name}` holds `{property}` that is no string array");
            return [];
        }

        var result = new List<string>();
        foreach (var entry in node.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.String)
            {
                Context.Add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{name}` holds a non-string entry in `{property}`");
                continue;
            }

            var value = (entry.GetString() ?? string.Empty).Trim();
            if (value.Length > 0)
            {
                result.Add(value);
            }
        }

        return result;
    }

    /// <summary>Checks the meta object of one UI Registry item: its pattern provenance and its usage contract (plan 5.5 rule 3, 8.8).</summary>
    /// <param name="item">The registry item.</param>
    /// <param name="name">The item name, for the diagnostic.</param>
    private void CheckItemMeta(JsonElement item, string name)
    {
        var add = Context.Add;
        if (!item.TryGetProperty("meta", out var meta) || meta.ValueKind != JsonValueKind.Object)
        {
            add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{name}` names no meta object");
            return;
        }

        ReadText(meta, name, "pattern");
        var source = ReadText(meta, name, "source");
        if (source is not null && !HasReadDate(source))
        {
            add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{name}` holds `source` with no valid `read YYYY-MM-DD` date");
        }

        CheckDepartures(meta, name);
        var libraryHelper = item.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String && type.GetString() == "registry:lib";
        if (libraryHelper)
        {
            foreach (var field in UsageFields)
            {
                if (meta.TryGetProperty(field, out _))
                {
                    add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{name}` holds `{field}`, which a registry:lib item does not carry");
                }
            }
        }
        else
        {
            CheckTokenList(meta, name, "regions", RegionTokens, minimum: 1);
            CheckToken(meta, name, "minContainerWidth", ContainerWidthTokens);
            CheckBoolean(meta, name, "ownsChrome");
            CheckToken(meta, name, "headingPolicy", HeadingPolicyTokens);
            CheckTokenList(meta, name, "states", StateTokens, minimum: 0);
            CheckTokenList(meta, name, "archetypes", ArchetypeVocabulary, minimum: 1);
        }

        ReadText(meta, name, "whenToUse");
        ReadText(meta, name, "whenNotToUse");
    }

    /// <summary>Reads one text field of a UI Registry item meta object, reporting a missing or blank field once.</summary>
    /// <param name="meta">The meta object.</param>
    /// <param name="name">The item name, for the diagnostic.</param>
    /// <param name="field">The field to read.</param>
    /// <returns>The text, or null when the field is missing, not text or blank.</returns>
    private string? ReadText(JsonElement meta, string name, string field)
    {
        if (!meta.TryGetProperty(field, out var node))
        {
            Context.Add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{name}` names no `{field}`");
            return null;
        }

        if (node.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(node.GetString()))
        {
            Context.Add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{name}` holds `{field}` that is no text");
            return null;
        }

        return node.GetString();
    }

    /// <summary>Reports whether a source names a real calendar date after the word read, such as read 2026-12-12.</summary>
    /// <param name="source">The source text.</param>
    /// <returns>True when the source carries a valid read date.</returns>
    private static bool HasReadDate(string source)
    {
        var match = SourceReadDate.Match(source);
        return match.Success && DateOnly.TryParseExact(match.Groups[1].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
    }

    /// <summary>Checks the departures array of a UI Registry item: each entry names what differs, why, and the evidence.</summary>
    /// <param name="meta">The meta object.</param>
    /// <param name="name">The item name, for the diagnostic.</param>
    private void CheckDepartures(JsonElement meta, string name)
    {
        if (!meta.TryGetProperty("departures", out var departures) || departures.ValueKind != JsonValueKind.Array)
        {
            Context.Add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{name}` names no `departures` array");
            return;
        }

        foreach (var entry in departures.EnumerateArray())
        {
            var missing = DepartureFields.FirstOrDefault(field =>
                entry.ValueKind != JsonValueKind.Object
                || !entry.TryGetProperty(field, out var value)
                || value.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(value.GetString()));
            if (missing is not null)
            {
                Context.Add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{name}` holds a `departures` entry with no `{missing}`");
            }
        }
    }

    /// <summary>Checks a single-value vocabulary field of a UI Registry item meta object.</summary>
    /// <param name="meta">The meta object.</param>
    /// <param name="name">The item name, for the diagnostic.</param>
    /// <param name="field">The field to read.</param>
    /// <param name="tokens">The accepted values.</param>
    private void CheckToken(JsonElement meta, string name, string field, string[] tokens)
    {
        if (!meta.TryGetProperty(field, out var node))
        {
            Context.Add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{name}` names no `{field}`");
            return;
        }

        if (node.ValueKind != JsonValueKind.String || Array.IndexOf(tokens, node.GetString()) < 0)
        {
            Context.Add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{name}` holds `{field}` {node.GetRawText()}, which is no accepted value");
        }
    }

    /// <summary>Checks a list vocabulary field of a UI Registry item meta object: every entry is accepted and the list holds at least the minimum count.</summary>
    /// <param name="meta">The meta object.</param>
    /// <param name="name">The item name, for the diagnostic.</param>
    /// <param name="field">The field to read.</param>
    /// <param name="tokens">The accepted values.</param>
    /// <param name="minimum">The fewest entries the list may hold.</param>
    private void CheckTokenList(JsonElement meta, string name, string field, string[] tokens, int minimum)
    {
        if (!meta.TryGetProperty(field, out var node))
        {
            Context.Add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{name}` names no `{field}`");
            return;
        }

        if (node.ValueKind != JsonValueKind.Array || node.GetArrayLength() < minimum)
        {
            Context.Add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{name}` holds `{field}` that is no list of at least {minimum} accepted value(s)");
            return;
        }

        foreach (var entry in node.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.String || Array.IndexOf(tokens, entry.GetString()) < 0)
            {
                Context.Add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{name}` holds `{field}` value {entry.GetRawText()}, which is no accepted value");
            }
        }
    }

    /// <summary>Checks a boolean field of a UI Registry item meta object.</summary>
    /// <param name="meta">The meta object.</param>
    /// <param name="name">The item name, for the diagnostic.</param>
    /// <param name="field">The field to read.</param>
    private void CheckBoolean(JsonElement meta, string name, string field)
    {
        if (!meta.TryGetProperty(field, out var node))
        {
            Context.Add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{name}` names no `{field}`");
            return;
        }

        if (node.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            Context.Add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{name}` holds `{field}` that is no boolean");
        }
    }

    /// <summary>Reports every UI Registry item file on disk that no UI Registry item registers.</summary>
    /// <param name="registeredPaths">The file paths the registry registers.</param>
    private void CheckCompleteness(HashSet<string> registeredPaths)
    {
        var directory = JoinRoot(Context.Root, BlocksRelative);
        foreach (var file in Walk(directory, _ => true))
        {
            var relative = PathText.Relative(Context.Root, file);
            if (!registeredPaths.Contains(relative))
            {
                Context.Add(relative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI Registry item file `{relative}` is not registered in `{RegistryRelative}`");
            }
        }
    }

    /// <summary>Reports every consumer term a UI Registry item file names, at the line that names it.</summary>
    private void CheckConsumerNames()
    {
        var directory = JoinRoot(Context.Root, BlocksRelative);
        foreach (var file in Walk(directory, _ => true))
        {
            var text = TryReadNormalized(file);
            if (text is null)
            {
                continue;
            }

            var relative = PathText.Relative(Context.Root, file);
            var lines = text.Split('\n');
            for (var index = 0; index < lines.Length; index++)
            {
                var match = ConsumerPattern.Match(lines[index]);
                if (match.Success)
                {
                    Context.Add(relative, index + 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI Registry item file names consumer term `{match.Value}`; a published UI Registry item names no consumer product");
                }
            }
        }
    }

    /// <summary>Reports each item whose declared dependencies differ from the imports of its files.</summary>
    /// <param name="items">The parsed registry items.</param>
    private void CheckItemImports(List<RegistryItemRecord> items)
    {
        var add = Context.Add;
        var ownerByPath = new Dictionary<string, string>(StringComparer.Ordinal);
        var ownerByStem = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            foreach (var file in item.Files)
            {
                ownerByPath.TryAdd(file.Path, item.Name);
                ownerByStem.TryAdd(StripExtension(file.Path), item.Name);
            }
        }

        foreach (var item in items)
        {
            var declaredPackages = new HashSet<string>(StringComparer.Ordinal);
            foreach (var declared in item.Dependencies)
            {
                var package = PackageName(declared);
                if (!declaredPackages.Add(package))
                {
                    add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{item.Name}` declares dependency `{declared}` twice");
                }
            }

            var declaredRegistry = new HashSet<string>(StringComparer.Ordinal);
            foreach (var declared in item.RegistryDependencies)
            {
                if (!declaredRegistry.Add(declared))
                {
                    add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{item.Name}` declares registryDependency `{declared}` twice");
                }
            }

            var requiredPackages = new Dictionary<string, string>(StringComparer.Ordinal);
            var requiredPrimitives = new Dictionary<string, string>(StringComparer.Ordinal);
            var requiredPeers = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var file in item.Files)
            {
                var text = TryReadNormalized(JoinRoot(Context.Root, file.Path));
                if (text is null)
                {
                    continue;
                }

                foreach (var specifier in ImportSpecifiers(text))
                {
                    ClassifyImport(specifier, file.Path, item.Name, ownerByPath, ownerByStem, requiredPackages, requiredPrimitives, requiredPeers);
                }
            }

            foreach (var (package, source) in requiredPackages)
            {
                if (!declaredPackages.Contains(package))
                {
                    add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{item.Name}` imports package `{package}` in `{source}` but does not declare it in `dependencies`");
                }
            }

            foreach (var package in declaredPackages)
            {
                if (!requiredPackages.ContainsKey(package))
                {
                    add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{item.Name}` declares dependency `{package}` that no file in the item imports");
                }
            }

            foreach (var (primitive, source) in requiredPrimitives)
            {
                if (!declaredRegistry.Contains(primitive))
                {
                    add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{item.Name}` imports UI Registry primitive `{primitive}` in `{source}` but does not declare it in `registryDependencies`");
                }
            }

            foreach (var (peer, source) in requiredPeers)
            {
                if (!declaredRegistry.Contains(peer))
                {
                    add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{item.Name}` imports `{source}` from UI Registry item `{peer}` but does not declare it in `registryDependencies`");
                }
            }

            foreach (var declared in item.RegistryDependencies)
            {
                if (!requiredPrimitives.ContainsKey(declared) && !requiredPeers.ContainsKey(declared))
                {
                    add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{item.Name}` declares registryDependency `{declared}` that no file in the item imports");
                }
            }
        }
    }

    // One import of one UI Registry item file, sorted into the declaration it needs: a
    // `#lib/components/ui/<primitive>` import needs that primitive, a relative
    // import of a UI Registry item file another item owns needs that item, and a bare
    // specifier needs its package. The consumer scaffold imports (`#lib/utils.js`
    // and other `#lib` aliases) and the `svelte` runtime itself need no
    // declaration.
    /// <summary>Classifies one import specifier into the declarations its item needs.</summary>
    /// <param name="specifier">The import specifier as written.</param>
    /// <param name="importingPath">The registry-relative path of the importing file.</param>
    /// <param name="itemName">The importing item name.</param>
    /// <param name="ownerByPath">Registered file paths mapped to their item names.</param>
    /// <param name="ownerByStem">Registered file stems mapped to their item names.</param>
    /// <param name="requiredPackages">Packages required so far, mapped to their first importing file.</param>
    /// <param name="requiredPrimitives">Primitives required so far, mapped to their first importing file.</param>
    /// <param name="requiredPeers">Peer items required so far, mapped to their first importing file.</param>
    private void ClassifyImport(
        string specifier,
        string importingPath,
        string itemName,
        Dictionary<string, string> ownerByPath,
        Dictionary<string, string> ownerByStem,
        Dictionary<string, string> requiredPackages,
        Dictionary<string, string> requiredPrimitives,
        Dictionary<string, string> requiredPeers)
    {
        if (specifier.StartsWith("#lib/components/ui/", StringComparison.Ordinal))
        {
            var primitive = specifier.Split('/')[3];
            if (primitive.Length > 0)
            {
                requiredPrimitives.TryAdd(primitive, importingPath);
            }

            return;
        }

        if (specifier.StartsWith('#'))
        {
            return;
        }

        if (specifier.StartsWith('.'))
        {
            var resolved = ResolveRelative(importingPath, specifier);
            string? owner = null;
            if (ownerByPath.TryGetValue(resolved, out var byPath))
            {
                owner = byPath;
            }
            else if (ownerByStem.TryGetValue(StripExtension(resolved), out var byStem))
            {
                owner = byStem;
            }

            if (owner is null)
            {
                Context.Add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{itemName}` imports `{specifier}` in `{importingPath}`, which names no registered UI Registry item file");
            }
            else if (!string.Equals(owner, itemName, StringComparison.Ordinal))
            {
                requiredPeers.TryAdd(owner, importingPath);
            }

            return;
        }

        if (specifier.StartsWith('/') || specifier.Contains("://", StringComparison.Ordinal) || specifier.StartsWith("node:", StringComparison.Ordinal))
        {
            return;
        }

        if (specifier.Equals("svelte", StringComparison.Ordinal) || specifier.StartsWith("svelte/", StringComparison.Ordinal))
        {
            return;
        }

        requiredPackages.TryAdd(PackageName(specifier), importingPath);
    }

    /// <summary>Reduces a package specifier or declaration to its package name.</summary>
    /// <param name="specifier">The specifier or declared entry.</param>
    /// <returns>The package name: two segments for a scoped name, one otherwise, with no version suffix.</returns>
    private static string PackageName(string specifier)
    {
        var parts = specifier.Trim().Split('/');
        if (specifier.StartsWith('@') && parts.Length > 1)
        {
            return parts[0] + "/" + parts[1].Split('@')[0];
        }

        return parts[0].Split('@')[0];
    }

    /// <summary>Resolves a relative import against the importing file's directory.</summary>
    /// <param name="importingPath">The registry-relative path of the importing file.</param>
    /// <param name="specifier">The relative specifier as written.</param>
    /// <returns>The resolved registry-relative path, with leading dot segments kept when it escapes the root.</returns>
    private static string ResolveRelative(string importingPath, string specifier)
    {
        var bare = specifier.Split('?')[0].Split('#')[0];
        var segments = new List<string>();
        var slash = importingPath.LastIndexOf('/');
        if (slash > 0)
        {
            segments.AddRange(importingPath[..slash].Split('/'));
        }

        foreach (var segment in bare.Split('/'))
        {
            if (segment is "." or "")
            {
                continue;
            }

            if (segment == "..")
            {
                if (segments.Count > 0 && segments[^1] != "..")
                {
                    segments.RemoveAt(segments.Count - 1);
                }
                else
                {
                    segments.Add(segment);
                }

                continue;
            }

            segments.Add(segment);
        }

        return string.Join('/', segments);
    }

    /// <summary>Removes the module extension of a UI Registry item path, so `./x.js` finds `x.ts`.</summary>
    /// <param name="path">The registry-relative path.</param>
    /// <returns>The path with its known module extension removed.</returns>
    private static string StripExtension(string path)
    {
        foreach (var extension in new[] { ".svelte.ts", ".svelte.js", ".d.ts", ".svelte", ".ts", ".js", ".mts", ".mjs" })
        {
            if (path.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            {
                return path[..^extension.Length];
            }
        }

        return path;
    }

    /// <summary>Collects the specifier of every import, re-export, and dynamic import in one UI Registry item file.</summary>
    /// <param name="text">The normalized UI Registry item file text.</param>
    /// <returns>The import specifiers in document order.</returns>
    private static List<string> ImportSpecifiers(string text)
    {
        var result = new List<string>();
        foreach (Match match in ImportPattern.Matches(text))
        {
            for (var group = 1; group <= 3; group++)
            {
                if (match.Groups[group].Success)
                {
                    result.Add(match.Groups[group].Value);
                    break;
                }
            }
        }

        return result;
    }

    /// <summary>Reports each starter UI Registry item copy that differs from its UI Registry item, each missing starter copy of a core UI Registry item, and each starter copy with no UI Registry item.</summary>
    /// <param name="items">The parsed registry items.</param>
    private void CheckStarterCopies(List<RegistryItemRecord> items)
    {
        var add = Context.Add;
        var starterCopies = new Dictionary<string, RegistryFileRecord>(StringComparer.Ordinal);
        var coreStarterCopies = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            foreach (var file in item.Files)
            {
                if (file.Target is null)
                {
                    continue;
                }

                var target = FileText.Slash(file.Target.Trim());
                if (!target.StartsWith(BlockTargetPrefix, StringComparison.Ordinal))
                {
                    continue;
                }

                var starterRelative = StarterWebRelative + "/" + target;
                starterCopies.TryAdd(starterRelative, file);
                if (item.Extension is null)
                {
                    coreStarterCopies.Add(starterRelative);
                }
            }
        }

        foreach (var (starterRelative, file) in starterCopies)
        {
            var starterText = TryReadNormalized(JoinRoot(Context.Root, starterRelative));
            if (starterText is null)
            {
                continue;
            }

            var sourceText = TryReadNormalized(JoinRoot(Context.Root, file.Path));
            if (sourceText is null || string.Equals(starterText, sourceText, StringComparison.Ordinal))
            {
                continue;
            }

            add(starterRelative, FirstDifferenceLine(sourceText, starterText), MaintainerDiagnostics.Codes.SchemaInvalid, $"starter UI Registry item copy differs from UI Registry item `{file.Path}`; sync the copy from the UI Registry item");
        }

        var directory = JoinRoot(Context.Root, StarterBlocksRelative);

        // A checkout with no starter copies folder holds no starter, so the
        // missing-copy rule applies only where the starter copies live. An
        // extension UI Registry item is copied into a starter only when a
        // project selects its extension, so only core copies must exist.
        if (Directory.Exists(directory))
        {
            foreach (var starterRelative in coreStarterCopies)
            {
                if (!File.Exists(JoinRoot(Context.Root, starterRelative)))
                {
                    add(starterRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"starter UI Registry item copy is missing for UI Registry item `{starterCopies[starterRelative].Path}`; copy the UI Registry item into the starter");
                }
            }
        }

        foreach (var file in Walk(directory, _ => true))
        {
            var relative = PathText.Relative(Context.Root, file);
            if (!starterCopies.ContainsKey(relative)
                && !relative.EndsWith(".generated.svelte", StringComparison.Ordinal))
            {
                add(relative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"starter UI Registry item copy has no UI Registry item in `{RegistryRelative}`; remove it or register its item");
            }
        }
    }

    /// <summary>Reports a starter stylesheet whose L0 token block differs from the UI Registry Preview token block.</summary>
    private void CheckTokenParity()
    {
        var previewText = TryReadNormalized(JoinRoot(Context.Root, PreviewStylesRelative));
        var starterText = TryReadNormalized(JoinRoot(Context.Root, StarterStylesRelative));
        if (previewText is null || starterText is null)
        {
            return;
        }

        var add = Context.Add;
        var previewBlock = TokenBlock(previewText);
        var starterBlock = TokenBlock(starterText);
        if (previewBlock is null)
        {
            add(PreviewStylesRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"stylesheet holds no L0 token block between the `{TokensStartMarker}` and `{TokensEndMarker}` markers");
            return;
        }

        if (starterBlock is null)
        {
            add(StarterStylesRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"starter stylesheet holds no L0 token block between the `{TokensStartMarker}` and `{TokensEndMarker}` markers");
            return;
        }

        if (!string.Equals(previewBlock, starterBlock, StringComparison.Ordinal))
        {
            add(StarterStylesRelative, FirstDifferenceLine(previewBlock, starterBlock), MaintainerDiagnostics.Codes.SchemaInvalid, $"starter L0 token block differs from the one in `{PreviewStylesRelative}`; copy the block between the markers so both hold the same tokens");
        }
    }

    /// <summary>Extracts the L0 token block, markers included, from a stylesheet.</summary>
    /// <param name="stylesheet">The normalized stylesheet text.</param>
    /// <returns>The block text, or null when the stylesheet holds no complete block.</returns>
    private static string? TokenBlock(string stylesheet)
    {
        var start = stylesheet.IndexOf(TokensStartMarker, StringComparison.Ordinal);
        var end = stylesheet.IndexOf(TokensEndMarker, StringComparison.Ordinal);
        return start < 0 || end < start ? null : stylesheet[start..(end + TokensEndMarker.Length)];
    }

    /// <summary>Reports each registered UI Registry item missing a demo loader in the UI Registry Preview.</summary>
    /// <param name="items">The parsed registry items.</param>
    private void CheckShowcaseCoverage(List<RegistryItemRecord> items)
    {
        var demosFile = JoinRoot(Context.Root, ShowcaseDemosRelative);
        var demosText = TryReadNormalized(demosFile);
        if (demosText is null)
        {
            return;
        }

        var add = Context.Add;
        foreach (var item in items)
        {
            var singleQuoted = "'" + item.Name + "'";
            var doubleQuoted = "\"" + item.Name + "\"";
            if (!demosText.Contains(singleQuoted, StringComparison.Ordinal) && !demosText.Contains(doubleQuoted, StringComparison.Ordinal))
            {
                add(ShowcaseDemosRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"UI registry item `{item.Name}` has no UI Registry Preview demo loader in `{ShowcaseDemosRelative}`");
            }
        }
    }

    /// <summary>Finds the first line on which two normalized texts differ.</summary>
    /// <param name="expected">The UI Registry item text.</param>
    /// <param name="actual">The starter copy text.</param>
    /// <returns>The 1-based first differing line.</returns>
    private static int FirstDifferenceLine(string expected, string actual)
    {
        var expectedLines = expected.Split('\n');
        var actualLines = actual.Split('\n');
        var count = Math.Min(expectedLines.Length, actualLines.Length);
        for (var index = 0; index < count; index++)
        {
            if (!string.Equals(expectedLines[index], actualLines[index], StringComparison.Ordinal))
            {
                return index + 1;
            }
        }

        return count + 1;
    }

    /// <summary>Normalizes a registered file path to the forward-slash form the completeness walk produces.</summary>
    /// <param name="path">The path as the registry spells it.</param>
    /// <returns>The normalized path.</returns>
    private static string NormalizeRegisteredPath(string path)
    {
        var normalized = FileText.Slash(path.Trim());
        while (normalized.StartsWith("./", StringComparison.Ordinal))
        {
            normalized = normalized[2..];
        }

        return normalized;
    }

    /// <summary>Reads a UI Registry item file as normalized text, or null when the file cannot be read.</summary>
    /// <param name="file">The full file path.</param>
    /// <returns>The text with its byte order mark removed and its line endings as line feeds, or null.</returns>
    private static string? TryReadNormalized(string file)
    {
        string text;
        try
        {
            text = FileText.ReadText(file);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }

        return FileText.TrimBom(text).Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
    }

    /// <summary>One file a registry item names.</summary>
    /// <param name="Path">The registry-relative UI Registry item path.</param>
    /// <param name="Target">The consumer target path, when the item names one.</param>
    private sealed record RegistryFileRecord(string Path, string? Target);

    /// <summary>One parsed registry item: its name, files, and declared dependencies.</summary>
    /// <param name="Name">The registry item name.</param>
    /// <param name="Files">The files the item names.</param>
    /// <param name="Dependencies">The declared package dependencies, as written.</param>
    /// <param name="RegistryDependencies">The declared registry dependencies, as written.</param>
    /// <param name="DefaultTemplateFor">The archetype the item is the default page template for, or null.</param>
    /// <param name="Extension">The extension that owns the item, or null for a core item.</param>
    private sealed record RegistryItemRecord(string Name, List<RegistryFileRecord> Files, List<string> Dependencies, List<string> RegistryDependencies, string? DefaultTemplateFor, string? Extension);
}
