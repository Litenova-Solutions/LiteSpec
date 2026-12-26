namespace LiteSpec.Cli.Scaffold.Screens.Templates;

/// <summary>Builds the route of a landing screen: a LandingPage that starts the person's next job.</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class LandingRoute
{
    /// <summary>Renders the landing route.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The page file text.</returns>
    internal static string Render(RouteContext context)
    {
        var parts = new RouteParts { TakesContract = false, TakesEntryFormats = false };
        parts.TemplateTypes.Add("LandingPageLabels");

        parts.Body.Add("const labels: LandingPageLabels = {");
        parts.Body.Add($"  title: {TemplateRoute.Str(context.Screen.Title)},");
        parts.Body.Add($"  lead: {TemplateRoute.Str(context.Screen.Field("description") ?? context.Screen.Title)},");

        if (context.Contract.States.Contains("error"))
        {
            parts.Body.Add("  states: {");
            parts.Body.Add($"    error: {{ title: {TemplateRoute.Str(TemplateRoute.StateSentence("error"))} }},");
            parts.Body.Add("  },");
        }

        parts.Body.Add("};");

        TemplateRoute.AddCommands(parts, context, []);

        return TemplateRoute.Compose(context, parts);
    }
}
