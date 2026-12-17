using LiteSpec.Cli.Sync;

namespace LiteSpec.Cli.Scaffold.Screens.Templates;

/// <summary>Builds the route of a detail screen: a DetailPage whose record the route fills from the read query.</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class DetailRoute
{
    /// <summary>Renders the detail route.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The page file text.</returns>
    /// <exception cref="ScreenRouteException">The screen offers no read query, so the page has no facts to draw.</exception>
    internal static string Render(RouteContext context)
    {
        if (context.Contract.Detail is not { } detail)
        {
            throw new ScreenRouteException($"Screen '{context.Screen.Id}' offers no read query, so its detail page has no facts to draw.");
        }

        var parts = new RouteParts();
        parts.TemplateTypes.AddRange(["DetailPageLabels", "DetailRecord"]);
        parts.HelperTypes.Add("TemplateState");

        parts.Body.Add($"// Fill from the read query for {detail.Read}.");
        parts.Body.Add("const record: DetailRecord | null = null;");
        parts.Body.Add($"const pageState: TemplateState = record === null ? \"loading\" : \"ready\";");
        parts.Body.Add("");
        parts.Body.Add("const labels: DetailPageLabels = {");
        AddLabelEntries(parts.Body, context, detail);
        parts.Body.Add("};");

        parts.Attributes.Add("record={record}");
        parts.Attributes.Add("state={pageState}");
        TemplateRoute.AddCommands(parts, context, []);

        return TemplateRoute.Compose(context, parts);
    }

    /// <summary>Appends the object-body entries of <c>DetailPageLabels</c> for the detail screen.</summary>
    /// <param name="lines">The target line buffer.</param>
    /// <param name="context">The route inputs.</param>
    /// <param name="detail">The detail contract facts.</param>
    internal static void AddLabelEntries(
        List<string> lines,
        RouteContext context,
        ScreenContractsRenderer.ScreenDetail detail)
    {
        var titleFact = detail.Facts.Where(fact => fact.Kind == "text").Select(fact => fact.Name).FirstOrDefault()
            ?? detail.Facts.Select(fact => fact.Name).FirstOrDefault()
            ?? detail.Identity;
        var statusFact = detail.Facts.Where(fact => fact.Name is "state" or "status").Select(fact => fact.Name).FirstOrDefault()
            ?? detail.Facts.Where(fact => fact.Kind == "status").Select(fact => fact.Name).FirstOrDefault()
            ?? "";

        lines.Add($"  title: {TemplateRoute.Str(context.Screen.Title)},");
        lines.Add("  back: \"Back\",");
        lines.Add("  retry: \"Try again\",");
        lines.Add("  factsLabel: \"Facts\",");
        lines.Add("  activityLabel: \"Activity\",");
        lines.Add("  listLabel: \"Records\",");
        lines.Add("  openFullPage: \"Open full page\",");
        lines.Add("  backToList: \"Back to list\",");
        lines.Add("  emptyDetail: \"Select a record to see its details.\",");
        lines.Add($"  titleFact: {TemplateRoute.Str(titleFact)},");
        lines.Add($"  statusFact: {TemplateRoute.Str(statusFact)},");
        lines.Add("  facts: {");
        lines.AddRange(detail.Facts.Select(fact => $"    {TemplateRoute.Key(fact.Name)}: {TemplateRoute.Str(TemplateRoute.Words(fact.Name))},"));
        lines.Add("  },");
        lines.Add("  choices: {},");
        lines.Add("  states: {");
        lines.AddRange(TemplateRoute.StateEntries(context.Contract.States.Append("loading")).Select(entry => "    " + entry));
        lines.Add("  },");
    }
}
