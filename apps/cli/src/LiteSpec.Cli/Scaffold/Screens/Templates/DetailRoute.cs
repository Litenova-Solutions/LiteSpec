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

        var titleFact = detail.Facts.Where(fact => fact.Kind == "text").Select(fact => fact.Name).FirstOrDefault()
            ?? detail.Facts.Select(fact => fact.Name).FirstOrDefault()
            ?? detail.Identity;
        var statusFact = detail.Facts.Where(fact => fact.Name is "state" or "status").Select(fact => fact.Name).FirstOrDefault()
            ?? detail.Facts.Where(fact => fact.Kind == "status").Select(fact => fact.Name).FirstOrDefault()
            ?? "";

        parts.Body.Add($"// Fill from the read query for {detail.Read}.");
        parts.Body.Add("const record: DetailRecord | null = null;");
        parts.Body.Add($"const pageState: TemplateState = record === null ? \"loading\" : \"ready\";");
        parts.Body.Add("");
        parts.Body.Add("const labels: DetailPageLabels = {");
        parts.Body.Add($"  title: {TemplateRoute.Str(context.Screen.Title)},");
        parts.Body.Add("  back: \"Back\",");
        parts.Body.Add("  retry: \"Try again\",");
        parts.Body.Add("  factsLabel: \"Facts\",");
        parts.Body.Add("  activityLabel: \"Activity\",");
        parts.Body.Add("  listLabel: \"Records\",");
        parts.Body.Add("  openFullPage: \"Open full page\",");
        parts.Body.Add("  backToList: \"Back to list\",");
        parts.Body.Add("  emptyDetail: \"Select a record to see its details.\",");
        parts.Body.Add($"  titleFact: {TemplateRoute.Str(titleFact)},");
        parts.Body.Add($"  statusFact: {TemplateRoute.Str(statusFact)},");
        parts.Body.Add("  facts: {");
        parts.Body.AddRange(detail.Facts.Select(fact => $"    {TemplateRoute.Key(fact.Name)}: {TemplateRoute.Str(TemplateRoute.Words(fact.Name))},"));
        parts.Body.Add("  },");
        parts.Body.Add("  choices: {},");
        parts.Body.Add("  states: {");
        parts.Body.AddRange(TemplateRoute.StateEntries(context.Contract.States.Append("loading")).Select(entry => "    " + entry));
        parts.Body.Add("  },");
        parts.Body.Add("};");

        parts.Attributes.Add("record={record}");
        parts.Attributes.Add("state={pageState}");
        TemplateRoute.AddCommands(parts, context, []);

        return TemplateRoute.Compose(context, parts);
    }
}
