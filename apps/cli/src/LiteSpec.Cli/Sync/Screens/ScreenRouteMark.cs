namespace LiteSpec.Cli.Sync.Screens;

/// <summary>
///     The screen mark every route file carries: the module script exporting the
///     screen record the route implements. Both <c>litespec sync</c> and
///     <c>litespec scaffold</c> read it from here, so the block has one home.
/// </summary>
/// <follows>litespec/packs/svelte/structure#mark-each-web-route-entry-with-its-screen</follows>
internal static class ScreenRouteMark
{
    /// <summary>The module script lines marking the route file with the screen record it implements.</summary>
    /// <param name="screenId">The screen identifier.</param>
    /// <returns>The module script lines with a trailing blank line.</returns>
    internal static List<string> Lines(string screenId) =>
    [
        "<script module lang=\"ts\">",
        "  import type { LiteSpecMark } from \"#lib/app/litespec-records.ts\";",
        "",
        $"  export const litespec = {{ implements: \"{screenId}\" }} as const satisfies LiteSpecMark;",
        "</script>",
        "",
    ];
}
