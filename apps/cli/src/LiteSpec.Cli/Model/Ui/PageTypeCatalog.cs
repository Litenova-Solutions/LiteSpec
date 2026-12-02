using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Model.Ui;

/// <summary>
///     The page types every UI check, the book, the route generator and the docs read: the LiteSpec set from
///     <c>schemas/page-types.yaml</c> in the LiteSpec home. A project's custom page types use the same entry
///     format and are read through <see cref="ReadDefinition" />.
/// </summary>
/// <follows>litespec/core/ui-ia#declare-each-screen-job-and-page-type</follows>
internal static class PageTypeCatalog
{
    /// <summary>The definitions file, relative to the LiteSpec home.</summary>
    public const string DefinitionsFile = "schemas/page-types.yaml";

    /// <summary>The LiteSpec page types, read once per process.</summary>
    static readonly Lazy<IReadOnlyDictionary<string, PageTypeDefinition>> LiteSpecTypes =
        new(() => Parse(File.ReadAllText(LiteSpecHome.PathTo(DefinitionsFile))));

    /// <summary>Gets the names of the five standard page types.</summary>
    public static IReadOnlySet<string> StandardNames { get; } =
        new HashSet<string>(StringComparer.Ordinal) { "HomePage", "ListPage", "RecordPage", "FormPage", "SettingsPage" };

    /// <summary>The LiteSpec page types by name.</summary>
    /// <returns>Every page type the definitions file states.</returns>
    public static IReadOnlyDictionary<string, PageTypeDefinition> Load() => LiteSpecTypes.Value;

    /// <summary>The LiteSpec page types with the project's custom page types added.</summary>
    /// <param name="config">The consumer configuration holding the custom page types.</param>
    /// <returns>Every LiteSpec page type, with each custom page type a LiteSpec name does not already carry.</returns>
    public static IReadOnlyDictionary<string, PageTypeDefinition> ForProject(ConsumerConfig config)
    {
        var merged = new Dictionary<string, PageTypeDefinition>(Load(), StringComparer.Ordinal);

        foreach (var custom in config.UiPageTypes.Custom)
        {
            if (!merged.ContainsKey(custom.Name))
            {
                merged[custom.Name] = custom.Definition;
            }
        }

        return merged;
    }

    /// <summary>Parses the definitions file text into page types.</summary>
    /// <param name="yaml">The text of <c>schemas/page-types.yaml</c>.</param>
    /// <returns>The page types by name, in file order.</returns>
    internal static IReadOnlyDictionary<string, PageTypeDefinition> Parse(string yaml)
    {
        var root = RecordFile.NodeOf(YamlText.Parse(yaml)) as JsonObject;
        var types = new Dictionary<string, PageTypeDefinition>(StringComparer.Ordinal);

        if (root?["pageTypes"] is not JsonObject listed)
        {
            return types;
        }

        foreach (var (name, node) in listed)
        {
            if (node is JsonObject entry)
            {
                types[name] = ReadDefinition(name, entry, why: null);
            }
        }

        return types;
    }

    /// <summary>Reads one page type entry, in the format the definitions file and <c>ui.pageTypes.custom</c> share.</summary>
    /// <param name="name">The page type name.</param>
    /// <param name="entry">The entry object.</param>
    /// <param name="why">The project's reason for a custom page type, or null.</param>
    /// <returns>The page type; a missing key reads as false, zero, empty or wide.</returns>
    internal static PageTypeDefinition ReadDefinition(string name, JsonObject entry, string? why)
    {
        var regions = new List<PageTypeRegion>();

        if (entry["regions"] is JsonObject listed)
        {
            foreach (var (regionName, node) in listed)
            {
                if (node is JsonObject region)
                {
                    regions.Add(new PageTypeRegion(
                        regionName,
                        Text(region, "holds") ?? "",
                        Flag(region, "required"),
                        Number(region, "min"),
                        Number(region, "max"),
                        Number(region, "maxFields"),
                        Text(region, "of"),
                        Text(region, "pageType"),
                        region["excludes"] is JsonArray excluded
                            ? excluded.OfType<JsonValue>().Select(value => value.TryGetValue<string>(out var text) ? text : null).OfType<string>().ToList()
                            : []));
                }
            }
        }

        return new PageTypeDefinition(
            name,
            Flag(entry, "standard"),
            Flag(entry, "generated"),
            Text(entry, "width") ?? "wide",
            Number(entry, "maxSections") ?? 3,
            Text(entry, "job") ?? "",
            regions,
            why);
    }

    /// <summary>The text value of a key, or null.</summary>
    /// <param name="node">The object holding the key.</param>
    /// <param name="key">The key.</param>
    /// <returns>The non-empty text, or null.</returns>
    static string? Text(JsonObject node, string key) =>
        node[key] is JsonValue value && value.TryGetValue<string>(out var text) && text.Length > 0 ? text : null;

    /// <summary>The boolean value of a key; absent reads false.</summary>
    /// <param name="node">The object holding the key.</param>
    /// <param name="key">The key.</param>
    /// <returns>The flag, or false.</returns>
    static bool Flag(JsonObject node, string key) =>
        node[key] is JsonValue value && value.TryGetValue<bool>(out var flag) && flag;

    /// <summary>The integer value of a key, or null.</summary>
    /// <param name="node">The object holding the key.</param>
    /// <param name="key">The key.</param>
    /// <returns>The integer, or null.</returns>
    static int? Number(JsonObject node, string key) =>
        node[key] is JsonValue value && value.TryGetValue<int>(out var number) ? number : null;
}
