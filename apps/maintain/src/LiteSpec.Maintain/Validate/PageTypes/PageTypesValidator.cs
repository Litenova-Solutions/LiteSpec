using System.Text.Json.Nodes;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Maintain.Validate.RepositoryWalk;

namespace LiteSpec.Maintain.Validate.PageTypes;

/// <summary>
///     The page type checks: the generated page type file matches the page type
///     definitions, and the page type docs tables repeat them.
/// </summary>
/// <follows>litespec/core/authoring#run-repeatable-authoring-checks</follows>
internal sealed class PageTypesValidator
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PageTypesValidator"/> class.
    /// </summary>
    /// <param name="context">The shared validation context.</param>
    public PageTypesValidator(ValidationContext context)
    {
        Context = context;
    }

    /// <summary>Gets the shared validation context.</summary>
    private ValidationContext Context { get; }

    /// <summary>The page type definitions, relative to the repository root.</summary>
    private const string PageTypesRelative = "schemas/page-types.yaml";

    /// <summary>The generated page type file, relative to the repository root.</summary>
    private const string GeneratedRelative = "apps/ui-svelte/src/page-types.generated.ts";

    /// <summary>The page types page holding the reader tables, relative to the repository root.</summary>
    private const string DocsRelative = "docs/core/ui-page-types.md";

    // The definitions file is the one source of the page types, so the
    // generated file and the docs tables repeat it and fail when they differ.
    // (litespec/core/designing#define-every-page-type-in-the-page-type-definitions)
    /// <summary>Checks the generated page type file and the docs tables against the definitions.</summary>
    internal void CheckPageTypes()
    {
        CheckGeneratedPageTypes();
        CheckPageTypeDocs();
        CheckRegionNames();
    }

    // Every reader of a slot, the check, the book, and the package props, reads a
    // region name the same way on every page type, so a name keeps one holds
    // meaning and the screen record schema declares a slots property for it. The
    // three query kinds fill one slot shape, a use case ID, so they are one meaning;
    // of names the region-local source and stays out of the comparison.
    // (litespec/core/designing#give-each-region-name-one-meaning)
    /// <summary>Checks that each region name has one meaning and one screen slot property.</summary>
    internal void CheckRegionNames()
    {
        var add = Context.Add;
        var pageTypes = TryReadPageTypes();
        if (pageTypes is null)
        {
            return;
        }

        var slotNames = TryReadSlotNames();
        var meanings = new Dictionary<string, (string Meaning, string PageType)>(StringComparer.Ordinal);
        foreach (var (pageType, definition) in pageTypes)
        {
            if ((definition as JsonObject)?["regions"] is not JsonObject regions)
            {
                continue;
            }

            foreach (var (region, entry) in regions)
            {
                var meaning = HoldsMeaning((entry as JsonObject)?["holds"]?.ToString() ?? string.Empty);
                if (meanings.TryGetValue(region, out var first))
                {
                    if (!string.Equals(first.Meaning, meaning, StringComparison.Ordinal))
                    {
                        add(PageTypesRelative, 1, MaintainerDiagnostics.Codes.PageTypeRegion, $"region `{region}` holds `{meaning}` on {pageType} and `{first.Meaning}` on {first.PageType}; give each region name one meaning");
                    }
                }
                else
                {
                    meanings[region] = (meaning, pageType);
                }

                if (slotNames is not null && !slotNames.Contains(region))
                {
                    add(PageTypesRelative, 1, MaintainerDiagnostics.Codes.PageTypeRegion, $"region `{region}` of {pageType} has no `slots` property in schemas/record.schema.yaml");
                }
            }
        }
    }

    /// <summary>Gets the meaning a holds value gives its region: the three query kinds are one query meaning.</summary>
    /// <param name="holds">The holds value.</param>
    /// <returns>The meaning compared across page types.</returns>
    private static string HoldsMeaning(string holds) =>
        holds is "listQuery" or "detailQuery" ? "query" : holds;

    /// <summary>Reads the property names of the screen `slots` object in the record schema, or null when the schema is missing or holds none.</summary>
    /// <returns>The slot property names, or null.</returns>
    private HashSet<string>? TryReadSlotNames()
    {
        var file = JoinRoot(Context.Root, "schemas/record.schema.yaml");
        if (!File.Exists(file))
        {
            return null;
        }

        JsonNode? root;
        try
        {
            root = RecordText.Read(file);
        }
        catch (JsonTextException)
        {
            return null;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }

        var slots = FindSlotProperties(root);
        return slots is null ? null : slots.Select(pair => pair.Key).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Finds the first `slots` schema whose `properties` lists the slot names.</summary>
    /// <param name="node">The schema node to search.</param>
    /// <returns>The slot properties, or null when no `slots` schema holds any.</returns>
    private static JsonObject? FindSlotProperties(JsonNode? node)
    {
        if (node is JsonObject obj)
        {
            if (obj["slots"] is JsonObject slots && slots["properties"] is JsonObject properties)
            {
                return properties;
            }

            foreach (var (_, child) in obj)
            {
                var found = FindSlotProperties(child);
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
                var found = FindSlotProperties(child);
                if (found is not null)
                {
                    return found;
                }
            }
        }

        return null;
    }

    // The generator writes one PageTypeName union and one regions type per page
    // type, so the check rebuilds that text and fails a file that differs.
    // (litespec/core/designing#define-every-page-type-in-the-page-type-definitions)
    /// <summary>Checks that the generated page type file matches the page type definitions.</summary>
    internal void CheckGeneratedPageTypes()
    {
        var add = Context.Add;
        var pageTypes = TryReadPageTypes();
        if (pageTypes is null)
        {
            return;
        }

        var expected = BuildExpectedPageTypes(pageTypes);
        var file = JoinRoot(Context.Root, GeneratedRelative);
        if (!File.Exists(file))
        {
            add(GeneratedRelative, 1, MaintainerDiagnostics.Codes.GeneratedStale, "generated page type file is missing; run pnpm --dir apps/ui-svelte generate");
            return;
        }

        string actual;
        try
        {
            actual = FileText.ReadText(file);
        }
        catch (IOException)
        {
            return;
        }
        catch (UnauthorizedAccessException)
        {
            return;
        }

        if (NormalizeNewlines(actual) != NormalizeNewlines(expected))
        {
            add(GeneratedRelative, 1, MaintainerDiagnostics.Codes.GeneratedStale, "generated page type file differs from schemas/page-types.yaml; run pnpm --dir apps/ui-svelte generate");
        }
    }

    // The reader tables repeat the definitions file, so each row names the same
    // page type, width, section limit, job, region, holds, requirement, limit,
    // and source the definitions state.
    // (litespec/core/designing#define-every-page-type-in-the-page-type-definitions)
    /// <summary>Checks that the page type docs tables repeat the page type definitions.</summary>
    internal void CheckPageTypeDocs()
    {
        var add = Context.Add;
        var pageTypes = TryReadPageTypes();
        if (pageTypes is null)
        {
            return;
        }

        var file = JoinRoot(Context.Root, DocsRelative);
        if (!File.Exists(file))
        {
            return;
        }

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

        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        CheckOverviewTable(pageTypes, lines);
        foreach (var name in PageTypeNames(pageTypes).OrderBy(value => value, StringComparer.Ordinal))
        {
            CheckRegionTable(pageTypes, name, lines);
        }
    }

    /// <summary>Reads the page type definitions, or null when they are missing or do not parse.</summary>
    /// <returns>The page types object, or null.</returns>
    internal JsonObject? TryReadPageTypes()
    {
        var file = JoinRoot(Context.Root, PageTypesRelative);
        if (!File.Exists(file))
        {
            return null;
        }

        JsonNode? root;
        try
        {
            root = RecordText.Read(file);
        }
        catch (JsonTextException)
        {
            return null;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }

        return (root as JsonObject)?["pageTypes"] as JsonObject;
    }

    /// <summary>Lists the page type names of the definitions, in file order.</summary>
    /// <param name="pageTypes">The page types object.</param>
    /// <returns>The page type names.</returns>
    internal static List<string> PageTypeNames(JsonObject pageTypes) =>
        pageTypes.Select(pair => pair.Key).ToList();

    /// <summary>Builds the expected text of the generated page type file.</summary>
    /// <param name="pageTypes">The page types object.</param>
    /// <returns>The expected generated text.</returns>
    internal static string BuildExpectedPageTypes(JsonObject pageTypes)
    {
        var names = pageTypes.Select(pair => pair.Key).OrderBy(name => name, StringComparer.Ordinal).ToList();
        var lines = new List<string>
        {
            "// Generated by apps/ui-svelte/scripts/generate-page-types.mjs from schemas/page-types.yaml. Do not edit by hand.",
            string.Empty,
            "export type Width = \"form\" | \"narrow\" | \"medium\" | \"wide\";",
            string.Empty,
            $"export type PageTypeName = {string.Join(" | ", names.Select(name => $"\"{name}\""))};",
            string.Empty,
        };

        foreach (var name in names)
        {
            var regions = (pageTypes[name] as JsonObject)?["regions"] as JsonObject ?? [];
            lines.Add($"export type {name}Regions = {{");
            foreach (var (region, node) in regions)
            {
                var optional = JsonBool((node as JsonObject)?["required"]) ? string.Empty : "?";
                lines.Add($"  {region}{optional}: {RegionType(node as JsonObject)};");
            }

            lines.Add("};");
            lines.Add(string.Empty);
        }

        return string.Join("\n", lines);
    }

    /// <summary>Builds the region type the generator writes for one region.</summary>
    /// <param name="region">The region definition, or null.</param>
    /// <returns>The region type text.</returns>
    internal static string RegionType(JsonObject? region)
    {
        var parts = new List<string> { $"holds: \"{JsonString(region?["holds"]) ?? string.Empty}\"" };
        if (JsonBool(region?["required"]))
        {
            parts.Add("required: true");
        }

        if (TryInt(region?["min"], out var min))
        {
            parts.Add($"min: {min}");
        }

        if (TryInt(region?["max"], out var max))
        {
            parts.Add($"max: {max}");
        }

        if (TryInt(region?["maxFields"], out var maxFields))
        {
            parts.Add($"maxFields: {maxFields}");
        }

        if (JsonString(region?["of"]) is { Length: > 0 } of)
        {
            parts.Add($"of: \"{of}\"");
        }

        if (JsonString(region?["pageType"]) is { Length: > 0 } pageType)
        {
            parts.Add($"pageType: \"{pageType}\"");
        }

        if (region?["excludes"] is JsonArray excludes)
        {
            var names = excludes.Select(JsonString).Where(value => value is not null).Select(value => $"\"{value}\"").ToList();
            if (names.Count > 0)
            {
                parts.Add($"excludes: [{string.Join(", ", names)}]");
            }
        }

        return $"{{ {string.Join("; ", parts)} }}";
    }

    /// <summary>Checks the page type overview table against the definitions.</summary>
    /// <param name="pageTypes">The page types object.</param>
    /// <param name="lines">The docs lines.</param>
    internal void CheckOverviewTable(JsonObject pageTypes, string[] lines)
    {
        var add = Context.Add;
        var header = FindLine(lines, 0, "| Page Type | Standard | Generated | Width | Max Sections | Job |");
        if (header < 0)
        {
            return;
        }

        var rows = ReadTableRows(lines, header + 2);
        var byName = new Dictionary<string, (int Line, string[] Cells)>(StringComparer.Ordinal);
        foreach (var (line, cells) in rows)
        {
            if (cells.Length != 6)
            {
                continue;
            }

            byName[StripCode(cells[0])] = (line, cells);
        }

        var expectedOrder = PageTypeNames(pageTypes);
        var actualOrder = rows.Select(row => StripCode(row.Cells[0])).Where(name => expectedOrder.Contains(name, StringComparer.Ordinal)).ToList();
        if (!actualOrder.SequenceEqual(expectedOrder, StringComparer.Ordinal))
        {
            add(DocsRelative, header + 1, MaintainerDiagnostics.Codes.GeneratedStale, "page type overview table order differs from schemas/page-types.yaml");
        }

        foreach (var name in expectedOrder)
        {
            if (!byName.TryGetValue(name, out var found))
            {
                add(DocsRelative, header + 1, MaintainerDiagnostics.Codes.GeneratedStale, $"page type overview table has no row for `{name}` in schemas/page-types.yaml");
                continue;
            }

            var entry = pageTypes[name] as JsonObject;
            var standard = JsonBool(entry?["standard"]) ? "`true`" : "`false`";
            var generated = JsonBool(entry?["generated"]) ? "`true`" : "`false`";
            var width = $"`{JsonString(entry?["width"]) ?? string.Empty}`";
            var maxSections = TryInt(entry?["maxSections"], out var sections) ? sections.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty;
            var job = JsonString(entry?["job"]) ?? string.Empty;
            var expected = new[] { $"`{name}`", standard, generated, width, maxSections, job };
            for (var index = 0; index < expected.Length; index++)
            {
                if (!string.Equals(found.Cells[index].Trim(), expected[index], StringComparison.Ordinal))
                {
                    add(DocsRelative, found.Line, MaintainerDiagnostics.Codes.GeneratedStale, $"page type overview row for `{name}` differs from schemas/page-types.yaml");
                    break;
                }
            }
        }

        foreach (var name in byName.Keys.OrderBy(value => value, StringComparer.Ordinal))
        {
            if (!pageTypes.ContainsKey(name))
            {
                add(DocsRelative, byName[name].Line, MaintainerDiagnostics.Codes.GeneratedStale, $"page type overview row for `{name}` names no page type in schemas/page-types.yaml");
            }
        }
    }

    /// <summary>Checks one page type region table against the definitions.</summary>
    /// <param name="pageTypes">The page types object.</param>
    /// <param name="name">The page type name.</param>
    /// <param name="lines">The docs lines.</param>
    internal void CheckRegionTable(JsonObject pageTypes, string name, string[] lines)
    {
        var add = Context.Add;
        var heading = FindLine(lines, 0, $"### {name} Regions");
        if (heading < 0)
        {
            add(DocsRelative, 1, MaintainerDiagnostics.Codes.GeneratedStale, $"page type docs have no `{name} Regions` table for schemas/page-types.yaml");
            return;
        }

        var header = FindLine(lines, heading, "| Region | Holds | Required | Limit | Source | Also |");
        if (header < 0)
        {
            add(DocsRelative, heading + 1, MaintainerDiagnostics.Codes.GeneratedStale, $"page type docs have no region table under `### {name} Regions`");
            return;
        }

        var regions = (pageTypes[name] as JsonObject)?["regions"] as JsonObject ?? [];
        var expectedNames = regions.Select(pair => pair.Key).ToList();
        var rows = ReadTableRows(lines, header + 2);
        var actualNames = new List<string>();
        var byRegion = new Dictionary<string, (int Line, string[] Cells)>(StringComparer.Ordinal);
        foreach (var (line, cells) in rows)
        {
            if (cells.Length != 6)
            {
                continue;
            }

            var region = StripCode(cells[0]);
            actualNames.Add(region);
            byRegion[region] = (line, cells);
        }

        if (!actualNames.SequenceEqual(expectedNames, StringComparer.Ordinal))
        {
            add(DocsRelative, header + 1, MaintainerDiagnostics.Codes.GeneratedStale, $"`{name}` region table rows differ from schemas/page-types.yaml");
        }

        foreach (var region in expectedNames)
        {
            if (!byRegion.TryGetValue(region, out var found))
            {
                continue;
            }

            var node = regions[region] as JsonObject;
            var expected = ExpectedRegionCells(region, node);
            for (var index = 0; index < expected.Length; index++)
            {
                if (!string.Equals(found.Cells[index].Trim(), expected[index], StringComparison.Ordinal))
                {
                    add(DocsRelative, found.Line, MaintainerDiagnostics.Codes.GeneratedStale, $"`{name}` region `{region}` differs from schemas/page-types.yaml");
                    break;
                }
            }
        }

        foreach (var region in byRegion.Keys.OrderBy(value => value, StringComparer.Ordinal))
        {
            if (!regions.ContainsKey(region))
            {
                add(DocsRelative, byRegion[region].Line, MaintainerDiagnostics.Codes.GeneratedStale, $"`{name}` region `{region}` names no region in schemas/page-types.yaml");
            }
        }
    }

    /// <summary>Builds the expected docs cells of one region row.</summary>
    /// <param name="region">The region name.</param>
    /// <param name="node">The region definition.</param>
    /// <returns>The six expected cell texts.</returns>
    internal static string[] ExpectedRegionCells(string region, JsonObject? node)
    {
        var holds = $"`{JsonString(node?["holds"]) ?? string.Empty}`";
        var required = JsonBool(node?["required"]) ? "`true`" : "-";
        var limit = LimitText(node);
        var source = JsonString(node?["of"]) is { Length: > 0 } of ? $"`{of}`" : "-";
        var also = AlsoText(node);
        return [$"`{region}`", holds, required, limit, source, also];
    }

    /// <summary>Builds the limit cell the docs write for one region.</summary>
    /// <param name="node">The region definition.</param>
    /// <returns>The limit cell text.</returns>
    internal static string LimitText(JsonObject? node)
    {
        if (TryInt(node?["maxFields"], out var maxFields))
        {
            return $"max {maxFields} per group";
        }

        var hasMin = TryInt(node?["min"], out var min);
        var hasMax = TryInt(node?["max"], out var max);
        if (hasMin && hasMax)
        {
            return $"min {min}, max {max}";
        }

        if (hasMin)
        {
            return $"min {min}";
        }

        return hasMax ? $"max {max}" : "-";
    }

    /// <summary>Builds the also cell the docs write for one region.</summary>
    /// <param name="node">The region definition.</param>
    /// <returns>The also cell text.</returns>
    internal static string AlsoText(JsonObject? node)
    {
        var parts = new List<string>();
        if (JsonString(node?["pageType"]) is { Length: > 0 } pageType)
        {
            parts.Add($"`pageType: {pageType}`");
        }

        if (node?["excludes"] is JsonArray excludes)
        {
            var names = excludes.Select(JsonString).Where(value => !string.IsNullOrEmpty(value)).Select(value => $"`{value}`").ToList();
            if (names.Count > 0)
            {
                parts.Add($"excludes {string.Join(", ", names)}");
            }
        }

        return parts.Count == 0 ? "-" : string.Join(", ", parts);
    }

    /// <summary>Finds the first line holding the text, searching from a start line.</summary>
    /// <param name="lines">The lines to search.</param>
    /// <param name="start">The zero-based start line.</param>
    /// <param name="text">The text to find.</param>
    /// <returns>The zero-based line number, or -1.</returns>
    internal static int FindLine(string[] lines, int start, string text)
    {
        for (var index = start; index < lines.Length; index++)
        {
            if (lines[index].Contains(text, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>Reads the table rows starting at a line: each leading pipe line split into cells with its one-based line number.</summary>
    /// <param name="lines">The lines to read.</param>
    /// <param name="start">The zero-based start line.</param>
    /// <returns>Each row line number and its cells.</returns>
    internal static List<(int Line, string[] Cells)> ReadTableRows(string[] lines, int start)
    {
        var rows = new List<(int Line, string[] Cells)>();
        for (var index = start; index < lines.Length; index++)
        {
            var trimmed = lines[index].Trim();
            if (!trimmed.StartsWith('|'))
            {
                break;
            }

            var cells = trimmed.Trim('|').Split('|').Select(cell => cell.Trim()).ToArray();
            rows.Add((index + 1, cells));
        }

        return rows;
    }

    /// <summary>Strips one pair of backticks from a table cell.</summary>
    /// <param name="cell">The cell text.</param>
    /// <returns>The cell text without its backticks.</returns>
    internal static string StripCode(string cell)
    {
        var trimmed = cell.Trim();
        return trimmed.Length >= 2 && trimmed.StartsWith('`') && trimmed.EndsWith('`')
            ? trimmed[1..^1]
            : trimmed;
    }

    /// <summary>Reads a JSON node as a string, or null when it holds no string.</summary>
    /// <param name="node">The JSON node.</param>
    /// <returns>The string value, or null.</returns>
    internal static string? JsonString(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    /// <summary>Reads a JSON node as a boolean, or false when it holds no boolean.</summary>
    /// <param name="node">The JSON node.</param>
    /// <returns>True when the node holds true.</returns>
    internal static bool JsonBool(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<bool>(out var flag) && flag;

    /// <summary>Reads a JSON node as an integer.</summary>
    /// <param name="node">The JSON node.</param>
    /// <param name="value">The integer value.</param>
    /// <returns>True when the node holds an integer.</returns>
    internal static bool TryInt(JsonNode? node, out int value)
    {
        value = 0;
        if (node is not JsonValue json)
        {
            return false;
        }

        if (json.TryGetValue<int>(out var direct))
        {
            value = direct;
            return true;
        }

        if (json.TryGetValue<long>(out var wide) && wide >= int.MinValue && wide <= int.MaxValue)
        {
            value = (int)wide;
            return true;
        }

        return false;
    }

    /// <summary>Replaces carriage returns so generated text compares on every OS.</summary>
    /// <param name="text">The text to normalize.</param>
    /// <returns>The text with Unix line endings.</returns>
    internal static string NormalizeNewlines(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal);
}
