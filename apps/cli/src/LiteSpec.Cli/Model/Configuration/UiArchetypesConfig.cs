using System.Text.Json.Nodes;

namespace LiteSpec.Cli.Model.Configuration;

/// <summary>
///     The archetypes the screens may follow: whether the baseline set applies, and the
///     custom archetypes the project adds. The project file states them under
///     <c>ui.archetypes</c>; anything missing or outside the schema reads as its default.
///     The project schema reports a value of the wrong shape, so this reader never reports one.
/// </summary>
/// <param name="Baseline">Whether the baseline archetypes apply.</param>
/// <param name="Custom">The custom archetypes the project adds, in declaration order.</param>
sealed record UiArchetypesConfig(bool Baseline, IReadOnlyList<UiArchetypeSpec> Custom)
{
    /// <summary>Gets the archetypes of a project without <c>ui.archetypes</c>: the baseline set and no custom archetype.</summary>
    public static UiArchetypesConfig Defaults { get; } = new(true, []);

    /// <summary>Reads the archetypes from the project declaration, with the defaults for anything missing.</summary>
    /// <param name="document">The project declaration root object.</param>
    /// <returns>The archetypes the checks read.</returns>
    public static UiArchetypesConfig Read(JsonObject document)
    {
        var archetypes = document["ui"] is JsonObject ui && ui["archetypes"] is JsonObject found ? found : null;

        if (archetypes is null)
        {
            return Defaults;
        }

        var baseline = archetypes["baseline"] is not JsonValue baselineValue
            || !baselineValue.TryGetValue<bool>(out var baselineFlag)
            || baselineFlag;

        var custom = archetypes["custom"] is JsonArray listed
            ? listed.OfType<JsonObject>().Select(UiArchetypeSpec.Read).OfType<UiArchetypeSpec>().ToList()
            : [];

        return new UiArchetypesConfig(baseline, custom);
    }
}
