using LiteSpec.Cli.Sync;

namespace LiteSpec.Cli.Scaffold.Screens.Templates;

/// <summary>Builds the route of a settings screen: a SettingsPage with one section for each command the screen offers.</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class SettingsRoute
{
    /// <summary>Renders the settings route.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The page file text.</returns>
    internal static string Render(RouteContext context)
    {
        var sections = context.Contract.Settings?.Sections ?? [];

        var parts = new RouteParts();
        parts.TemplateTypes.Add("SettingsPageLabels");
        parts.HelperTypes.AddRange(["FormValue", "FormValues", "TemplateState"]);

        var bound = TemplateRoute.AddRouteBoundValues(parts, sections);
        parts.Body.Add("// Saves the draft of one section to its command. A refusal goes to the page through refusals.");
        parts.Body.Add("function save(sectionId: string, submitted: FormValues): void {");

        if (bound)
        {
            parts.Body.Add("  const payload: FormValues = { ...submitted, ...fromRoute[sectionId] };");
        }

        parts.Body.Add(bound ? "  // The route calls the command of sectionId here with the payload." : "  // The route calls the command of sectionId here with the submitted values.");
        parts.Body.Add("}");
        parts.Body.Add("");
        parts.Body.Add("// Applies one switch of a section at once. A rejected change reverts the switch.");
        parts.Body.Add("function change(sectionId: string, name: string, value: FormValue): void {");
        parts.Body.Add("  // The route applies value to the field name of sectionId here.");
        parts.Body.Add("}");
        parts.Body.Add("");
        parts.Body.Add("// Set to saving or refused while a section's command runs.");
        parts.Body.Add("let pageState = $state<TemplateState>(\"ready\");");
        TemplateRoute.AddLeaveGuard(parts);
        parts.Body.Add("");
        parts.Body.Add("const labels: SettingsPageLabels = {");
        parts.Body.Add($"  title: {TemplateRoute.Str(context.Screen.Title)},");
        parts.Body.Add("  railLabel: \"Sections\",");
        parts.Body.Add("  sections: {");

        foreach (var section in sections)
        {
            parts.Body.Add($"    {TemplateRoute.Key(section.Command)}: {{");
            parts.Body.Add($"      title: {TemplateRoute.Str(TemplateRoute.TitleOf(context, section.Command))},");
            parts.Body.Add("      save: \"Save\",");
            parts.Body.Add("      saving: \"Saving\",");
            parts.Body.Add("      saved: \"Saved\",");
            parts.Body.Add("      applying: \"Applying\",");
            parts.Body.Add("    },");
        }

        parts.Body.Add("  },");
        parts.Body.Add("  fields: {");
        parts.Body.AddRange(TemplateRoute.FieldEntries(sections.SelectMany(section => section.Fields).DistinctBy(field => field.Name)).Select(entry => "    " + entry));
        parts.Body.Add("  },");
        TemplateRoute.AddLeaveLabels(parts);
        parts.Body.Add("  states: {");
        parts.Body.AddRange(TemplateRoute.StateEntries(context.Contract.States).Select(entry => "    " + entry));
        parts.Body.Add("  },");
        parts.Body.Add("};");

        parts.Attributes.Add("state={pageState}");
        parts.Attributes.Add("onSave={save}");
        parts.Attributes.Add("onChange={change}");

        return TemplateRoute.Compose(context, parts);
    }
}
