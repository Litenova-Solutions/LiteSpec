namespace LiteSpec.Cli.Scaffold.Screens.Templates;

/// <summary>Builds the route of an outcome screen: an OutcomePage that says what a command did, with the facts of the result.</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class OutcomeRoute
{
    /// <summary>Renders the outcome route.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The page file text.</returns>
    internal static string Render(RouteContext context)
    {
        var parts = new RouteParts { TakesContract = false, TakesEntryFormats = false };
        parts.TemplateTypes.AddRange(["OutcomePageLabels", "OutcomeFact", "OutcomeTone"]);
        parts.HelperTypes.Add("TemplateState");

        parts.Body.Add("// Set to success, info, warning or danger to match what the result says.");
        parts.Body.Add("const tone: OutcomeTone = \"info\";");
        parts.Body.Add("// Fill with the facts of the result.");
        parts.Body.Add("const facts: OutcomeFact[] = [];");
        parts.Body.Add("// Set to loading or error while the result is read.");
        parts.Body.Add("let pageState = $state<TemplateState>(\"ready\");");
        parts.Body.Add("");
        parts.Body.Add("const labels: OutcomePageLabels = {");
        parts.Body.Add($"  title: {TemplateRoute.Str(context.Screen.Title)},");
        parts.Body.Add("  tones: {");
        parts.Body.Add("    success: \"Done\",");
        parts.Body.Add("    info: \"Information\",");
        parts.Body.Add("    warning: \"Check this\",");
        parts.Body.Add("    danger: \"Not completed\",");
        parts.Body.Add("  },");
        parts.Body.Add("  facts: \"Details\",");
        parts.Body.Add("  states: {");
        parts.Body.AddRange(TemplateRoute.StateEntries(context.Contract.States).Select(entry => "    " + entry));
        parts.Body.Add("  },");
        parts.Body.Add("};");

        parts.Attributes.Add("tone={tone}");
        parts.Attributes.Add("{facts}");
        parts.Attributes.Add("state={pageState}");
        TemplateRoute.AddCommands(parts, context, []);

        return TemplateRoute.Compose(context, parts);
    }
}
