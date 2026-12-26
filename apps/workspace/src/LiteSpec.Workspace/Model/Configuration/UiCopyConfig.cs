using System.Text.Json.Nodes;

namespace LiteSpec.Cli.Model.Configuration;

/// <summary>
///     Capitalization rules for interface labels across every screen, with optional overrides
///     per label role or locale and the acronyms and proper nouns the casing check keeps. The project file
///     states them under <c>ui.copy</c>; anything missing or outside the schema reads
///     as its default. The project schema reports a value of the wrong shape, so this
///     reader never reports one.
/// </summary>
/// <param name="Casing">Casing style for titles, headings, tabs, navigation items and buttons: sentence-case, title-case or none.</param>
/// <param name="Buttons">Casing style for buttons, or null for the base casing.</param>
/// <param name="Headings">Casing style for headings, or null for the base casing.</param>
/// <param name="Tabs">Casing style for tabs, or null for the base casing.</param>
/// <param name="Breadcrumbs">Casing style for breadcrumb items, or null for the base casing.</param>
/// <param name="Acronyms">The acronyms the casing check keeps as stated, in declaration order.</param>
/// <param name="ProperNouns">The proper nouns the casing check keeps as stated, in declaration order.</param>
/// <param name="Locales">Per-locale casing overrides keyed by locale tag.</param>
sealed record UiCopyConfig(
    string Casing,
    string? Buttons,
    string? Headings,
    string? Tabs,
    string? Breadcrumbs,
    IReadOnlyList<string> Acronyms,
    IReadOnlyList<string> ProperNouns,
    IReadOnlyDictionary<string, string> Locales)
{
    /// <summary>Gets the copy of a project without <c>ui.copy</c>: sentence-case with no role override, acronym, proper noun, or locale override.</summary>
    public static UiCopyConfig Defaults { get; } = new(
        "sentence-case",
        null,
        null,
        null,
        null,
        [],
        [],
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

    /// <summary>Gets the combined list of acronyms and proper nouns kept as stated.</summary>
    public IReadOnlyList<string> KeptWords =>
        ProperNouns.Count == 0
            ? Acronyms
            : Acronyms.Concat(ProperNouns).Distinct(StringComparer.Ordinal).ToList();

    /// <summary>Reads the copy from the project declaration, with the defaults for anything missing.</summary>
    /// <param name="document">The project declaration root object.</param>
    /// <returns>The copy the checks read.</returns>
    public static UiCopyConfig Read(JsonObject document)
    {
        var copy = document["ui"] is JsonObject ui && ui["copy"] is JsonObject found ? found : null;

        if (copy is null)
        {
            return Defaults;
        }

        return new UiCopyConfig(
            CasingOf(copy, "casing", Defaults.Casing) ?? Defaults.Casing,
            CasingOf(copy, "buttons", null),
            CasingOf(copy, "headings", null),
            CasingOf(copy, "tabs", null),
            CasingOf(copy, "breadcrumbs", null),
            WordsOf(copy, "acronyms"),
            WordsOf(copy, "properNouns"),
            LocalesOf(copy));
    }

    /// <summary>The casing one label role reads: its override, or the base casing.</summary>
    /// <param name="role">The label role: buttons, headings, tabs or breadcrumbs.</param>
    /// <returns>The role casing.</returns>
    public string CasingFor(string role) =>
        role switch
        {
            "buttons" => Buttons ?? Casing,
            "headings" => Headings ?? Casing,
            "tabs" => Tabs ?? Casing,
            "breadcrumbs" => Breadcrumbs ?? Casing,
            _ => Casing,
        };

    /// <summary>The configured casing override for a locale, matching exact tag or primary language subtag, or null when none is stated.</summary>
    /// <param name="locale">The BCP 47 locale tag.</param>
    /// <returns>The configured locale casing, or null.</returns>
    public string? LocaleCasingFor(string locale)
    {
        if (Locales.TryGetValue(locale, out var exact))
        {
            return exact;
        }

        var primary = locale.Split('-', '_')[0];
        return primary.Length > 0 && Locales.TryGetValue(primary, out var byPrimary) ? byPrimary : null;
    }

    /// <summary>The casing one field states, or the fallback when the field is missing or outside the schema.</summary>
    /// <param name="copy">The <c>ui.copy</c> object.</param>
    /// <param name="field">The casing field name.</param>
    /// <param name="fallback">The value used when the field is missing or outside the schema.</param>
    /// <returns>The stated casing, or the fallback.</returns>
    private static string? CasingOf(JsonObject copy, string field, string? fallback) =>
        copy[field] is JsonValue value
        && value.TryGetValue<string>(out var stated)
        && stated is "title-case" or "sentence-case" or "none"
            ? stated
            : fallback;

    /// <summary>The word list one array field states, keeping the first naming of each non-empty entry.</summary>
    /// <param name="copy">The <c>ui.copy</c> object.</param>
    /// <param name="field">The array field name.</param>
    /// <returns>The stated words, in declaration order.</returns>
    private static List<string> WordsOf(JsonObject copy, string field)
    {
        var words = new List<string>();

        if (copy[field] is JsonArray listed)
        {
            foreach (var entry in listed.OfType<JsonValue>())
            {
                if (entry.TryGetValue<string>(out var word)
                    && word.Length > 0
                    && !words.Contains(word, StringComparer.Ordinal))
                {
                    words.Add(word);
                }
            }
        }

        return words;
    }

    /// <summary>Reads per-locale casing overrides from <c>ui.copy.locales</c>.</summary>
    /// <param name="copy">The <c>ui.copy</c> object.</param>
    /// <returns>A case-insensitive map of locale tag to casing style.</returns>
    private static Dictionary<string, string> LocalesOf(JsonObject copy)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (copy["locales"] is JsonObject locales)
        {
            foreach (var pair in locales)
            {
                if (pair.Value is JsonObject entry
                    && CasingOf(entry, "casing", null) is { } casing)
                {
                    map[pair.Key] = casing;
                }
            }
        }

        return map;
    }
}
