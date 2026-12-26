namespace LiteSpec.Cli.Scaffold.Screens.Templates;

/// <summary>Builds the route of a home screen: a HomePage whose figures and queues the route fills from the offered queries.</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class HomeRoute
{
    /// <summary>Renders the home route.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The page file text.</returns>
    internal static string Render(RouteContext context)
    {
        var parts = new RouteParts();
        parts.TemplateTypes.Add("HomePageLabels");
        parts.TemplateTypes.Add("HomeFigure");
        parts.ExtraImports.Add("import type { QueueListSection } from \"#lib/components/blocks/QueueList.svelte\";");
        parts.HelperTypes.Add("TemplateState");

        parts.Body.Add($"// Fill the figures and queues from the queries of {string.Join(", ", context.Contract.Offers)}.");
        parts.Body.Add("const figures: HomeFigure[] = [];");
        parts.Body.Add("const queues: QueueListSection[] = [];");
        parts.Body.Add($"const pageState: TemplateState = figures.length === 0 ? \"{TemplateRoute.EmptyStateOf(context.Contract.States, "empty")}\" : \"ready\";");
        parts.Body.Add("");
        parts.Body.Add("const labels: HomePageLabels = {");
        parts.Body.Add($"  title: {TemplateRoute.Str(context.Screen.Title)},");
        parts.Body.Add("  attention: \"Attention\",");
        parts.Body.Add("  queues: \"Queues\",");
        parts.Body.Add("  states: {");
        parts.Body.AddRange(TemplateRoute.StateEntries(context.Contract.States).Select(entry => "    " + entry));
        parts.Body.Add("  },");
        parts.Body.Add("};");

        parts.Attributes.Add("{figures}");
        parts.Attributes.Add("{queues}");
        parts.Attributes.Add("state={pageState}");
        TemplateRoute.AddCommands(parts, context, []);

        return TemplateRoute.Compose(context, parts);
    }
}
