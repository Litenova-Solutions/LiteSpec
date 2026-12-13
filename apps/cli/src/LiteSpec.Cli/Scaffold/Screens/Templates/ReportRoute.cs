using LiteSpec.Cli.Sync;

namespace LiteSpec.Cli.Scaffold.Screens.Templates;

/// <summary>Builds the route of a report screen: a ReportPage whose parameters and columns come from its report query.</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ReportRoute
{
    /// <summary>Renders the report route.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The page file text.</returns>
    /// <exception cref="ScreenRouteException">The screen offers no report query, so the report has no columns to draw.</exception>
    internal static string Render(RouteContext context)
    {
        if (context.Contract.Report is not { } report)
        {
            throw new ScreenRouteException($"Screen '{context.Screen.Id}' offers no report query, so its report has no columns to draw.");
        }

        var parts = new RouteParts();
        parts.TemplateTypes.AddRange(["ReportPageLabels", "ReportRow"]);
        parts.HelperTypes.AddRange(["FormValues", "TemplateState"]);

        parts.Body.Add($"// Fill from the report query for {report.Query}, one row for each row it returns.");
        parts.Body.Add("const rows: ReportRow[] = [];");
        parts.Body.Add("let values = $state<FormValues>({});");
        parts.Body.Add("");
        parts.Body.Add("// Applies the parameters the person set, then the query runs with them.");
        parts.Body.Add("function apply(submitted: FormValues): void {");
        parts.Body.Add("  values = submitted;");
        parts.Body.Add("}");
        parts.Body.Add("");
        parts.Body.Add($"const pageState: TemplateState = rows.length === 0 ? \"{TemplateRoute.EmptyStateOf(context.Contract.States, "empty")}\" : \"ready\";");
        parts.Body.Add("");
        parts.Body.Add("const labels: ReportPageLabels = {");
        parts.Body.Add($"  title: {TemplateRoute.Str(context.Screen.Title)},");
        parts.Body.Add("  columns: {");
        parts.Body.AddRange(report.Columns.Select(column => $"    {TemplateRoute.Key(column.Name)}: {TemplateRoute.Str(TemplateRoute.Words(column.Name))},"));
        parts.Body.Add("  },");
        parts.Body.Add("  fields: {");
        parts.Body.AddRange(TemplateRoute.FieldEntries(report.Parameters).Select(entry => "    " + entry));
        parts.Body.Add("  },");
        parts.Body.Add("  apply: \"Apply\",");
        parts.Body.Add("  applied: (): string => \"Results updated.\",");
        parts.Body.Add("  resultsTitle: \"Results\",");
        parts.Body.Add("  totals: \"Totals\",");
        parts.Body.Add("  zone: (zone: string): string => `Times in ${zone}`,");
        parts.Body.Add("  exports: {");
        parts.Body.AddRange(report.Exports.Select(export => $"    {TemplateRoute.Key(export)}: {TemplateRoute.Str(TemplateRoute.TitleOf(context, export))},"));
        parts.Body.Add("  },");
        parts.Body.Add("  states: {");
        parts.Body.AddRange(TemplateRoute.StateEntries(context.Contract.States).Select(entry => "    " + entry));
        parts.Body.Add("  },");
        parts.Body.Add("};");

        parts.Attributes.Add("rows={rows}");
        parts.Attributes.Add("bind:values");
        parts.Attributes.Add("state={pageState}");
        parts.Attributes.Add("onApply={apply}");
        TemplateRoute.AddCommands(parts, context, report.Exports);

        return TemplateRoute.Compose(context, parts);
    }
}
