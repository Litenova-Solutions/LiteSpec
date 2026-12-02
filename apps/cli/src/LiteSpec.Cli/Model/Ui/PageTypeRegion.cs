namespace LiteSpec.Cli.Model.Ui;

/// <summary>One region of a page type: what a screen writes in its slot and the limits the checks read.</summary>
/// <param name="Name">The region name, the key a screen record uses under <c>slots</c>.</param>
/// <param name="Holds">What the slot holds: a use case kind, fields, a screen, a sentence or a composite.</param>
/// <param name="Required">Whether every screen of the page type fills the region.</param>
/// <param name="Min">The fewest entries a list slot holds, or null.</param>
/// <param name="Max">The most entries a list slot holds, or null.</param>
/// <param name="MaxFields">The most fields one field group holds, or null.</param>
/// <param name="Of">The region whose use case the slot's fields belong to, or null.</param>
/// <param name="PageType">The page type a named screen must have, or null.</param>
/// <param name="Excludes">The regions a screen cannot fill together with this one.</param>
internal sealed record PageTypeRegion(
    string Name,
    string Holds,
    bool Required,
    int? Min,
    int? Max,
    int? MaxFields,
    string? Of,
    string? PageType,
    IReadOnlyList<string> Excludes);
