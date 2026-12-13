namespace LiteSpec.Cli.Scaffold.Screens.Templates;

/// <summary>
///     Builds the route of a custom screen, or of a screen with no archetype: the record states nothing the
///     route can fill, so the route composes the page frame with the layout primitives and leaves the content to the person.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class CustomRoute
{
    /// <summary>Renders the custom route: the page frame, one stack and one empty section named by the screen title.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The page file text with LF line endings.</returns>
    internal static string Render(RouteContext context)
    {
        var title = LiteSpec.Cli.Sync.SyncNaming.EscapeLiteral(context.Screen.Title);
        var lines = new List<string>();
        lines.AddRange(TemplateRoute.MarkLines(context.Screen.Id));
        lines.Add("<script lang=\"ts\">");
        lines.Add("  import PageFrame from \"#lib/components/blocks/PageFrame.svelte\";");
        lines.Add("  import Section from \"#lib/components/blocks/Section.svelte\";");
        lines.Add("  import Stack from \"#lib/components/blocks/Stack.svelte\";");
        lines.Add("");
        lines.Add("  // This screen has the custom archetype: compose PageFrame with the layout primitives.");
        lines.Add("</script>");
        lines.Add("");
        lines.Add("<svelte:head>");
        lines.Add($"  <title>{title}</title>");
        lines.Add("</svelte:head>");
        lines.Add("");
        lines.Add($"<PageFrame title=\"{title}\" state=\"ready\">");
        lines.Add("  {#snippet children()}");
        lines.Add("    <Stack>");
        lines.Add($"      <Section title=\"{title}\" />");
        lines.Add("    </Stack>");
        lines.Add("  {/snippet}");
        lines.Add("</PageFrame>");

        return string.Join('\n', lines) + "\n";
    }
}
