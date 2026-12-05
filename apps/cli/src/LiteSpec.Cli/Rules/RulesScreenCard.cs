using System.Text.Json;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Ui;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Rules;

/// <summary>
///     The screen card of <c>litespec rules</c>: one restatement of the screen record a
///     route or a screen names, with its page type definition and the regions it fills,
///     printed before the provisions so the agent reads the screen without opening its file.
/// </summary>
/// <follows>litespec/core/agent#load-applicable-provisions-before-editing</follows>
static class RulesScreenCard
{
    /// <summary>The longest summary one slot value prints before it is cut.</summary>
    const int MaxSummaryLength = 160;

    /// <summary>Prints the screen card when the target names a screen: the screen record itself, a marked route, or a route file.</summary>
    /// <param name="config">The consumer configuration holding the record roots and frontends.</param>
    /// <param name="context">The rules target.</param>
    public static void Print(ConsumerConfig config, PathContext context)
    {
        if (FindRaw(config, context) is not { } found)
        {
            return;
        }

        foreach (var line in DescribeRaw(config, found.Id, found.File, found.Raw))
        {
            CliHost.Out.WriteLine(line);
        }
    }

    /// <summary>The screen card lines for one screen record: the record, its page type definition and the regions it fills.</summary>
    /// <param name="config">The consumer configuration holding the project's custom page types.</param>
    /// <param name="id">The screen record id.</param>
    /// <param name="file">The screen record file, root-relative or absolute.</param>
    /// <param name="raw">The parsed screen record object.</param>
    /// <returns>The card lines.</returns>
    internal static List<string> DescribeRaw(ConsumerConfig config, string id, string file, JsonElement raw)
    {
        var lines = new List<string>();
        var title = Text(raw, RecordFields.Title);
        lines.Add(title.Length > 0 ? $"Screen: {id} - {title}" : $"Screen: {id}");
        lines.Add($"file: {file}");

        if (Text(raw, RecordFields.Job) is { Length: > 0 } job)
        {
            lines.Add($"job: {job}");
        }

        if (Text(raw, RecordFields.Route) is { Length: > 0 } route)
        {
            lines.Add($"route: {route}");
        }

        var types = PageTypes(config);
        lines.AddRange(PageTypeLines(types, raw));
        lines.AddRange(RegionLines(types, raw));
        return lines;
    }

    /// <summary>The page type lines of a screen: the LiteSpec or project definition, the local layout for a custom page type, or the name of a page type nothing defines.</summary>
    /// <param name="types">The LiteSpec and project page types by name.</param>
    /// <param name="raw">The parsed screen record object.</param>
    /// <returns>The page type lines.</returns>
    static List<string> PageTypeLines(IReadOnlyDictionary<string, PageTypeDefinition> types, JsonElement raw)
    {
        var pageType = Text(raw, RecordFields.PageType);

        if (pageType.Length == 0)
        {
            return ["page type: (not stated)"];
        }

        if (pageType == "custom")
        {
            return CustomPageTypeLines(raw);
        }

        if (types.TryGetValue(pageType, out var definition))
        {
            List<string> described = [$"Page type {definition.Name} (width {definition.Width}, at most {definition.MaxSections} sections):"];

            if (definition.Job.Length > 0)
            {
                described.Add($"answers: {definition.Job}");
            }

            if (definition.Why is { Length: > 0 } projectWhy)
            {
                described.Add($"project reason: {projectWhy}");
            }

            if (Text(raw, RecordFields.Why) is { Length: > 0 } screenWhy)
            {
                described.Add($"why: {screenWhy}");
            }

            return described;
        }

        var lines = new List<string> { $"Page type {pageType} (not defined by LiteSpec or the project file):" };

        if (Text(raw, RecordFields.Why) is { Length: > 0 } why)
        {
            lines.Add($"why: {why}");
        }

        return lines;
    }

    /// <summary>The page type lines of a custom page type: its width and its local regions from the record.</summary>
    /// <param name="raw">The parsed screen record object.</param>
    /// <returns>The custom page type lines.</returns>
    static List<string> CustomPageTypeLines(JsonElement raw)
    {
        var width = raw.TryGetProperty(RecordFields.Custom, out var custom) && custom.ValueKind == JsonValueKind.Object
            ? Text(custom, "width")
            : "";
        var lines = new List<string> { width.Length > 0 ? $"Page type custom (width {width}):" : "Page type custom:" };

        if (Text(raw, RecordFields.Why) is { Length: > 0 } why)
        {
            lines.Add($"why: {why}");
        }

        return lines;
    }

    /// <summary>The region lines of a screen: one line per page type region with the slot value it fills, then the filled slots no region defines.</summary>
    /// <param name="types">The LiteSpec and project page types by name.</param>
    /// <param name="raw">The parsed screen record object.</param>
    /// <returns>The region lines.</returns>
    static List<string> RegionLines(IReadOnlyDictionary<string, PageTypeDefinition> types, JsonElement raw)
    {
        var pageType = Text(raw, RecordFields.PageType);
        var slots = raw.TryGetProperty(RecordFields.Slots, out var found) && found.ValueKind == JsonValueKind.Object
            ? found
            : (JsonElement?)null;

        if (pageType == "custom")
        {
            return CustomRegionLines(raw, slots);
        }

        if (pageType.Length > 0 && types.TryGetValue(pageType, out var definition))
        {
            return CatalogRegionLines(definition, slots);
        }

        return UnknownRegionLines(slots);
    }

    /// <summary>The region lines for a catalog page type: every region in display order, each with its qualifier and slot value.</summary>
    /// <param name="definition">The page type definition.</param>
    /// <param name="slots">The screen slots object, or null when the record states none.</param>
    /// <returns>The region lines.</returns>
    static List<string> CatalogRegionLines(PageTypeDefinition definition, JsonElement? slots)
    {
        var lines = new List<string>();
        var filled = 0;
        var body = new List<string>();

        foreach (var region in definition.Regions)
        {
            var summary = slots is { } all
                && all.TryGetProperty(region.Name, out var value)
                ? Summarize(value)
                : "(empty)";

            if (summary != "(empty)")
            {
                filled++;
            }

            body.Add($"  {region.Name} ({Qualify(region)}): {summary}");
        }

        if (slots is { } present)
        {
            foreach (var property in present.EnumerateObject().OrderBy(entry => entry.Name, StringComparer.Ordinal))
            {
                if (definition.Region(property.Name) is null)
                {
                    var summary = Summarize(property.Value);

                    if (summary != "(empty)")
                    {
                        filled++;
                    }

                    body.Add($"  {property.Name} (not a {definition.Name} region): {summary}");
                }
            }
        }

        lines.Add($"Regions ({filled} filled of {definition.Regions.Count}):");
        lines.AddRange(body);
        return lines;
    }

    /// <summary>The region lines for a custom page type: every local region from the record with the slot value it fills.</summary>
    /// <param name="raw">The parsed screen record object.</param>
    /// <param name="slots">The screen slots object, or null when the record states none.</param>
    /// <returns>The region lines.</returns>
    static List<string> CustomRegionLines(JsonElement raw, JsonElement? slots)
    {
        var regions = new List<(string Name, string Qualifier)>();

        if (raw.TryGetProperty(RecordFields.Custom, out var custom)
            && custom.ValueKind == JsonValueKind.Object
            && custom.TryGetProperty("regions", out var listed)
            && listed.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in listed.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object || Text(entry, RecordFields.Name).Length == 0)
                {
                    continue;
                }

                regions.Add((Text(entry, RecordFields.Name), CustomQualify(entry)));
            }
        }

        var lines = new List<string>();
        var filled = 0;
        var body = new List<string>();
        var known = new HashSet<string>(StringComparer.Ordinal);

        foreach (var (name, qualifier) in regions)
        {
            known.Add(name);
            var summary = slots is { } all && all.TryGetProperty(name, out var value)
                ? Summarize(value)
                : "(empty)";

            if (summary != "(empty)")
            {
                filled++;
            }

            body.Add(qualifier.Length > 0 ? $"  {name} ({qualifier}): {summary}" : $"  {name}: {summary}");
        }

        if (slots is { } present)
        {
            foreach (var property in present.EnumerateObject().OrderBy(entry => entry.Name, StringComparer.Ordinal))
            {
                if (known.Contains(property.Name))
                {
                    continue;
                }

                var summary = Summarize(property.Value);

                if (summary != "(empty)")
                {
                    filled++;
                }

                body.Add($"  {property.Name} (not a custom region): {summary}");
            }
        }

        lines.Add($"Regions ({filled} filled of {regions.Count}):");
        lines.AddRange(body);
        return lines;
    }

    /// <summary>The region lines for a page type nothing defines: the filled slots by name, with no definition to order them.</summary>
    /// <param name="slots">The screen slots object, or null when the record states none.</param>
    /// <returns>The region lines.</returns>
    static List<string> UnknownRegionLines(JsonElement? slots)
    {
        var body = new List<string>();
        var filled = 0;

        if (slots is { } present)
        {
            foreach (var property in present.EnumerateObject().OrderBy(entry => entry.Name, StringComparer.Ordinal))
            {
                var summary = Summarize(property.Value);

                if (summary != "(empty)")
                {
                    filled++;
                }

                body.Add($"  {property.Name}: {summary}");
            }
        }

        return [$"Regions ({filled} filled):", .. body];
    }

    /// <summary>The qualifier of a catalog region: what the slot holds with its limits.</summary>
    /// <param name="region">The page type region.</param>
    /// <returns>The qualifier.</returns>
    static string Qualify(PageTypeRegion region)
    {
        var parts = new List<string>();

        if (region.Holds.Length > 0)
        {
            parts.Add(region.Holds);
        }

        parts.Add(region.Required ? "required" : "optional");

        if (region.Max is { } max)
        {
            parts.Add($"at most {max}");
        }

        if (region.Min is { } min)
        {
            parts.Add($"at least {min}");
        }

        if (region.Of is { Length: > 0 } of)
        {
            parts.Add($"of {of}");
        }

        if (region.PageType is { Length: > 0 } named)
        {
            parts.Add($"page type {named}");
        }

        return string.Join(", ", parts);
    }

    /// <summary>The qualifier of a custom region: what the slot holds with its source.</summary>
    /// <param name="region">The custom region object.</param>
    /// <returns>The qualifier.</returns>
    static string CustomQualify(JsonElement region)
    {
        var parts = new List<string>();

        if (Text(region, RecordFields.Holds) is { Length: > 0 } holds)
        {
            parts.Add(holds);
        }

        if (Text(region, RecordFields.From) is { Length: > 0 } from)
        {
            parts.Add($"from {from}");
        }

        if (Text(region, "component") is { Length: > 0 } component)
        {
            parts.Add($"component {component}");
        }

        return string.Join(", ", parts);
    }

    /// <summary>One slot value as a single line: the text itself, the entry count with the first entries, or the field names.</summary>
    /// <param name="value">The slot value.</param>
    /// <returns>The one-line summary, or (empty) when the slot holds nothing.</returns>
    static string Summarize(JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                var text = value.GetString() ?? "";
                return text.Length == 0 ? "(empty)" : Cut(text);
            case JsonValueKind.Number:
            case JsonValueKind.True:
            case JsonValueKind.False:
                return Cut(value.GetRawText());
            case JsonValueKind.Array:
                var entries = value.EnumerateArray().ToList();
                return entries.Count == 0
                    ? "(empty)"
                    : $"{entries.Count} {(entries.Count == 1 ? "entry" : "entries")}: {string.Join("; ", entries.Take(3).Select(Summarize))}"
                        + (entries.Count > 3 ? "; ..." : "");
            case JsonValueKind.Object:
                var properties = value.EnumerateObject().ToList();
                return properties.Count == 0
                    ? "(empty)"
                    : Cut(string.Join("; ", properties.Take(4).Select(entry => $"{entry.Name}: {Summarize(entry.Value)}"))
                        + (properties.Count > 4 ? "; ..." : ""));
            default:
                return "(empty)";
        }
    }

    /// <summary>Cuts a summary to the longest printed length.</summary>
    /// <param name="text">The summary text.</param>
    /// <returns>The text unchanged when it fits, else the head with the cut stated.</returns>
    static string Cut(string text) =>
        text.Length <= MaxSummaryLength ? text : text[..(MaxSummaryLength - 4)] + " ...";

    /// <summary>The LiteSpec page types with the project's custom ones, or none when the definitions cannot be read.</summary>
    /// <param name="config">The consumer configuration holding the custom page types.</param>
    /// <returns>The page types by name.</returns>
    static IReadOnlyDictionary<string, PageTypeDefinition> PageTypes(ConsumerConfig config)
    {
        try
        {
            return PageTypeCatalog.ForProject(config);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException or JsonException)
        {
            return new Dictionary<string, PageTypeDefinition>(StringComparer.Ordinal);
        }
    }

    /// <summary>The screen record the target names: the screen record itself, a marked route's screen, or a route file's screen.</summary>
    /// <param name="config">The consumer configuration holding the record roots and frontends.</param>
    /// <param name="context">The rules target.</param>
    /// <returns>The screen id, file and raw record, or null when the target names no screen.</returns>
    static (string Id, string File, JsonElement Raw)? FindRaw(ConsumerConfig config, PathContext context)
    {
        if (context.IsRecord)
        {
            return string.Equals(PathContext.ArtifactOf(context.Display), RecordTypes.Screen, StringComparison.Ordinal)
                ? LoadById(config, context.Display)
                : null;
        }

        if (!context.IsRecord
            && string.Equals(context.Artifact, RecordTypes.Screen, StringComparison.Ordinal)
            && context.RelativePath.Length > 0
            && LoadFile(Path.Combine(config.Root, context.RelativePath.Replace('/', Path.DirectorySeparatorChar))) is { } filed)
        {
            return (filed.Id, context.RelativePath, filed.Raw);
        }

        foreach (var marked in context.Marked)
        {
            if (marked.StartsWith("screen/", StringComparison.Ordinal) && LoadById(config, marked) is { } found)
            {
                return found;
            }
        }

        if (RouteAddressOf(config, context) is { } address)
        {
            return LoadByRoute(config, address);
        }

        return null;
    }

    /// <summary>Loads one screen record by id from the consumer's record roots.</summary>
    /// <param name="config">The consumer configuration holding the record roots.</param>
    /// <param name="id">The screen record id.</param>
    /// <returns>The screen id, file and raw record, or null when no screen file holds the id.</returns>
    static (string Id, string File, JsonElement Raw)? LoadById(ConsumerConfig config, string id)
    {
        foreach (var file in RecordFiles(config))
        {
            if (RecordFile.TryParse(ReadFile(file), out var parsed, out _, out _)
                && parsed.ValueKind == JsonValueKind.Object
                && string.Equals(Text(parsed, RecordFields.Id), id, StringComparison.Ordinal)
                && string.Equals(Text(parsed, RecordFields.Type), RecordTypes.Screen, StringComparison.Ordinal))
            {
                return (id, PathText.Relative(config.Root, file), parsed);
            }
        }

        return null;
    }

    /// <summary>Loads one screen record from its file, or null when the file holds no screen record.</summary>
    /// <param name="file">The absolute record file path.</param>
    /// <returns>The screen id, file and raw record, or null.</returns>
    static (string Id, string File, JsonElement Raw)? LoadFile(string file)
    {
        var text = ReadFile(file);

        if (RecordFile.TryParse(text, out var parsed, out _, out _)
            && parsed.ValueKind == JsonValueKind.Object
            && string.Equals(Text(parsed, RecordFields.Type), RecordTypes.Screen, StringComparison.Ordinal)
            && Text(parsed, RecordFields.Id) is { Length: > 0 } id)
        {
            return (id, file, parsed);
        }

        return null;
    }

    /// <summary>Loads the screen record serving one route address.</summary>
    /// <param name="config">The consumer configuration holding the record roots.</param>
    /// <param name="address">The route address, such as /expenses.</param>
    /// <returns>The screen id, file and raw record, or null when no screen serves the address.</returns>
    static (string Id, string File, JsonElement Raw)? LoadByRoute(ConsumerConfig config, string address)
    {
        foreach (var file in RecordFiles(config))
        {
            if (RecordFile.TryParse(ReadFile(file), out var parsed, out _, out _)
                && parsed.ValueKind == JsonValueKind.Object
                && string.Equals(Text(parsed, RecordFields.Type), RecordTypes.Screen, StringComparison.Ordinal)
                && string.Equals(Text(parsed, RecordFields.Route), address, StringComparison.Ordinal)
                && Text(parsed, RecordFields.Id) is { Length: > 0 } id)
            {
                return (id, PathText.Relative(config.Root, file), parsed);
            }
        }

        return null;
    }

    /// <summary>The route address a route file serves, or null when the target is no route entry file.</summary>
    /// <param name="config">The consumer configuration holding the frontends.</param>
    /// <param name="context">The rules target.</param>
    /// <returns>The route address, or null.</returns>
    static string? RouteAddressOf(ConsumerConfig config, PathContext context)
    {
        if (context.IsRecord || context.RelativePath.Length == 0)
        {
            return null;
        }

        var absolute = Path.Combine(config.Root, context.RelativePath.Replace('/', Path.DirectorySeparatorChar));

        foreach (var frontend in config.Frontends)
        {
            if (!Under(absolute, frontend.RoutesRoot))
            {
                continue;
            }

            var relative = Path.GetRelativePath(frontend.RoutesRoot, absolute).Replace(Path.DirectorySeparatorChar, '/');

            foreach (var entry in new[] { "/+page.svelte", "/+page.ts", "+page.svelte", "+page.ts" })
            {
                if (relative.EndsWith(entry, StringComparison.Ordinal))
                {
                    var stem = relative[..^entry.Length].Trim('/');
                    return stem.Length == 0 ? "/" : "/" + stem;
                }
            }
        }

        return null;
    }

    /// <summary>Every record file under the consumer's record roots, in order.</summary>
    /// <param name="config">The consumer configuration holding the record roots.</param>
    /// <returns>The absolute record file paths.</returns>
    static List<string> RecordFiles(ConsumerConfig config)
    {
        var files = new List<string>();

        foreach (var root in config.RecordRoots)
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            string[] found;

            try
            {
                found = Directory.GetFiles(root, "*.yaml", SearchOption.AllDirectories);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            files.AddRange(found.OrderBy(name => name, StringComparer.Ordinal));
        }

        return files;
    }

    /// <summary>Reads one file's text, or empty when it cannot be read.</summary>
    /// <param name="file">The absolute file path.</param>
    /// <returns>The file text, or empty.</returns>
    static string ReadFile(string file)
    {
        try
        {
            return File.Exists(file) ? File.ReadAllText(file) : "";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return "";
        }
    }

    /// <summary>Whether the folder holds the path.</summary>
    /// <param name="folder">The absolute folder.</param>
    /// <param name="path">The absolute path.</param>
    /// <returns>True when the folder holds the path.</returns>
    static bool Under(string folder, string path)
    {
        var full = Path.GetFullPath(path);
        var basePath = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return full.StartsWith(basePath, StringComparison.OrdinalIgnoreCase)
            || string.Equals(full.TrimEnd(Path.DirectorySeparatorChar), basePath.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>One string property of a JSON object, or empty when it holds none.</summary>
    /// <param name="item">The JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The property text, or empty.</returns>
    static string Text(JsonElement item, string name) =>
        item.ValueKind == JsonValueKind.Object
        && item.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";
}
