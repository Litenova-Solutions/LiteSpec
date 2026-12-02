using System.Text.Json.Nodes;

namespace LiteSpec.Cli.Model.Configuration;

/// <summary>
///     One custom archetype the project adds beside the baseline set: its name ends in
///     <c>Page</c>, with the width it composes at, the most sections it holds, the slots
///     it fills, and whether screens of this archetype may nest surfaces. The project file
///     states them under <c>ui.archetypes.custom</c>; anything missing or outside the
///     schema reads as its default. The project schema reports a value of the wrong shape,
///     so this reader never reports one.
/// </summary>
/// <param name="Name">The archetype name, in PascalCase ending in Page.</param>
/// <param name="MaxWidth">The width the archetype composes at: narrow, form, page or full.</param>
/// <param name="MaxSections">The most sections the archetype holds, or null when it states none.</param>
/// <param name="Slots">The slot names the archetype fills.</param>
/// <param name="AllowNestedSurfaces">Whether screens of this archetype may nest surfaces.</param>
sealed record UiArchetypeSpec(
    string Name,
    string MaxWidth,
    int? MaxSections,
    IReadOnlyList<string> Slots,
    bool AllowNestedSurfaces)
{
    /// <summary>Reads one custom archetype, or null when the entry names no valid archetype name.</summary>
    /// <param name="entry">The custom archetype object.</param>
    /// <returns>The archetype spec, or null.</returns>
    public static UiArchetypeSpec? Read(JsonObject entry)
    {
        if (entry["name"] is not JsonValue nameValue
            || !nameValue.TryGetValue<string>(out var name)
            || !IsPageName(name))
        {
            return null;
        }

        var maxWidth = entry["maxWidth"] is JsonValue widthValue
            && widthValue.TryGetValue<string>(out var width)
            && width is "narrow" or "form" or "page" or "full"
            ? width
            : "page";

        int? maxSections = entry["maxSections"] is JsonValue sectionsValue
            && sectionsValue.TryGetValue<int>(out var sections)
            && sections >= 1
            ? sections
            : null;

        var slots = entry["slots"] is JsonArray listed
            ? listed
                .OfType<JsonValue>()
                .Select(value => value.TryGetValue<string>(out var text) ? text : null)
                .OfType<string>()
                .Where(text => text.Length > 0)
                .ToList()
            : [];

        var allowNested = entry["allowNestedSurfaces"] is JsonValue nestedValue
            && nestedValue.TryGetValue<bool>(out var nested)
            && nested;

        return new UiArchetypeSpec(name, maxWidth, maxSections, slots, allowNested);
    }

    /// <summary>Whether the name is a custom archetype name: PascalCase ending in Page.</summary>
    /// <param name="name">The candidate archetype name.</param>
    /// <returns>True when the name starts with an upper-case letter, holds only letters and digits, and ends in Page.</returns>
    private static bool IsPageName(string name) =>
        name.Length > 4
        && name.EndsWith("Page", StringComparison.Ordinal)
        && char.IsUpper(name[0])
        && name.All(character => char.IsAsciiLetterOrDigit(character));
}
