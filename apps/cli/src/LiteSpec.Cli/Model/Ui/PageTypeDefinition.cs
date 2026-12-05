namespace LiteSpec.Cli.Model.Ui;

/// <summary>One page type: its width, its section limit, the question it answers and its regions in display order.</summary>
/// <param name="Name">The page type name, ending in <c>Page</c>.</param>
/// <param name="Standard">Whether a screen uses the type without stating <c>why</c>.</param>
/// <param name="Generated">Whether <c>litespec sync</c> writes the route.</param>
/// <param name="Width">The content width: form, narrow, medium or wide.</param>
/// <param name="MaxSections">The most flat top-level sections the page holds.</param>
/// <param name="Job">The one question the page type answers.</param>
/// <param name="Regions">The regions in display order.</param>
/// <param name="Why">The reason a project gives for a custom page type, or null for a LiteSpec page type.</param>
internal sealed record PageTypeDefinition(
    string Name,
    bool Standard,
    bool Generated,
    string Width,
    int MaxSections,
    string Job,
    IReadOnlyList<PageTypeRegion> Regions,
    string? Why)
{
    /// <summary>Finds a region by name.</summary>
    /// <param name="name">The region name.</param>
    /// <returns>The region, or null when the page type has none of that name.</returns>
    public PageTypeRegion? Region(string name) =>
        Regions.FirstOrDefault(region => string.Equals(region.Name, name, StringComparison.Ordinal));
}
