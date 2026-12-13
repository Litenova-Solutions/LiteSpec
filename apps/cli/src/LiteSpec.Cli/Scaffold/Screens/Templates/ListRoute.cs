using LiteSpec.Cli.Sync;

namespace LiteSpec.Cli.Scaffold.Screens.Templates;

/// <summary>Builds the route of a list screen: a ListPage filled from the list facts and the columns the contract names.</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ListRoute
{
    /// <summary>Renders the list route.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The page file text.</returns>
    /// <exception cref="ScreenRouteException">The screen names no row identity, so the list has no columns to draw.</exception>
    internal static string Render(RouteContext context)
    {
        var contract = context.Contract;

        if (contract.Columns is not { } columns || contract.List is not { } list)
        {
            throw new ScreenRouteException($"Screen '{context.Screen.Id}' names no row identity, so its list has no columns to draw.");
        }

        var parts = new RouteParts();
        parts.TemplateTypes.AddRange(["ListPageLabels", "ListRow"]);
        parts.HelperTypes.Add("TemplateState");

        var query = TemplateRoute.DataUseCaseOf(context);
        parts.Body.Add(query is null
            ? "// Fill from the query the screen offers."
            : $"// Fill from the query for {query}.");
        parts.Body.Add("const rows: ListRow[] = [];");
        parts.Body.Add("const total = rows.length;");
        parts.Body.Add($"const pageState: TemplateState = rows.length === 0 ? \"{TemplateRoute.EmptyStateOf(contract.States, "first-use", "no-results")}\" : \"ready\";");
        parts.Body.Add("");
        parts.Body.Add("const labels: ListPageLabels = {");
        parts.Body.Add($"  title: {TemplateRoute.Str(context.Screen.Title)},");
        parts.Body.Add("  columns: {");
        parts.Body.AddRange(columns.Select(column => $"    {TemplateRoute.Key(column.Name)}: {TemplateRoute.Str(TemplateRoute.Words(column.Name))},"));
        parts.Body.Add("  },");
        parts.Body.Add("  filters: {");
        parts.Body.AddRange(list.Filters.Select(filter => $"    {TemplateRoute.Key(filter.Name)}: {TemplateRoute.Str(TemplateRoute.Words(filter.Name))},"));
        parts.Body.Add("  },");
        parts.Body.Add("  choices: {");

        foreach (var filter in list.Filters)
        {
            parts.Body.Add($"    {TemplateRoute.Key(filter.Name)}: {{");
            parts.Body.AddRange(filter.Choices.Select(choice => $"      {TemplateRoute.Key(choice)}: {TemplateRoute.Str(choice)},"));
            parts.Body.Add("    },");
        }

        parts.Body.Add("  },");
        parts.Body.Add("  all: \"All\",");
        parts.Body.Add("  count: (count: number): string => `${count} results`,");
        parts.Body.Add("  zone: (zone: string): string => `Times in ${zone}`,");
        parts.Body.Add("  states: {");
        parts.Body.AddRange(TemplateRoute.StateEntries(contract.States).Select(entry => "    " + entry));
        parts.Body.Add("  },");
        parts.Body.Add("};");

        parts.Attributes.Add("rows={rows}");
        parts.Attributes.Add("total={total}");
        parts.Attributes.Add("state={pageState}");
        TemplateRoute.AddCommands(parts, context, []);

        return TemplateRoute.Compose(context, parts);
    }
}
