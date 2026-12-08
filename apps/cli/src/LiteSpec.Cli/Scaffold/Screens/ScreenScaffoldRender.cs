using LiteSpec.Cli.Model.Records;

namespace LiteSpec.Cli.Scaffold.Screens;

/// <summary>
///     Renders the starting route stub of a screen: a hand-owned page file a person
///     finishes by hand, composing the block frame with the screen contract the sync
///     emits. The file carries no generated header, so <c>litespec sync</c> never
///     owns it and never overwrites it.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ScreenScaffoldRender
{
    /// <summary>The frame the stub composes: the single heading with the shared state branches.</summary>
    private const string FrameImport = "#lib/components/blocks/PageFrame.svelte";

    /// <summary>The generated glue the stub reads its identity and navigation from.</summary>
    private const string ContractsImport = "#lib/app/screen-contracts.generated.ts";

    /// <summary>Renders the starting page file of one screen.</summary>
    /// <param name="screen">The screen record holding the title and archetype.</param>
    /// <returns>The page file text with LF line endings.</returns>
    internal static string Render(Record screen)
    {
        var title = Sync.SyncNaming.EscapeLiteral(screen.Title);
        var identity = Sync.SyncNaming.EscapeLiteral(screen.Id);
        var archetype = screen.Field("archetype") ?? "custom";
        var lines = new List<string>();
        lines.AddRange(MarkLines(screen.Id));
        lines.Add("<script lang=\"ts\">");
        lines.Add($"  import PageFrame from \"{FrameImport}\";");
        lines.Add($"  import {{ screens }} from \"{ContractsImport}\";");
        lines.Add("");
        lines.Add($"  const contract = screens[\"{identity}\"];");
        lines.Add("</script>");
        lines.Add("");
        lines.Add("<svelte:head>");
        lines.Add($"  <title>{title}</title>");
        lines.Add("</svelte:head>");
        lines.Add("");
        lines.Add($"<!-- archetype: {archetype} -->");
        lines.Add("");
        lines.Add($"<PageFrame title=\"{title}\" state=\"ready\">");
        lines.Add("  {#snippet children()}");
        lines.Add("    <p>{contract.id} is a starting point: replace this with the screen content.</p>");
        lines.Add("  {/snippet}");
        lines.Add("</PageFrame>");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The module script marking the route file with the screen record it implements.</summary>
    /// <param name="screenId">The screen identifier.</param>
    /// <returns>The module script lines with a trailing blank line.</returns>
    private static List<string> MarkLines(string screenId) =>
    [
        "<script module lang=\"ts\">",
        "  import type { LiteSpecMark } from \"#lib/app/litespec-records.ts\";",
        "",
        $"  export const litespec = {{ implements: \"{screenId}\" }} as const satisfies LiteSpecMark;",
        "</script>",
        "",
    ];
}
