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

        TemplateRoute.AddScreenState(parts, context);
        TemplateRoute.AddLeaveGuard(parts);
        parts.Body.Add("");
        parts.Body.Add("const labels: SettingsPageLabels = {");
        AddLabelEntries(parts.Body, context, sections);
        parts.Body.Add("};");

        parts.Attributes.Add("state={screenState.pageState}");
        parts.Attributes.Add("onSave={screenState.save}");
        parts.Attributes.Add("onChange={screenState.change}");

        return TemplateRoute.Compose(context, parts);
    }

    /// <summary>Appends the object-body entries of <c>SettingsPageLabels</c> for the settings screen.</summary>
    /// <param name="lines">The target line buffer.</param>
    /// <param name="context">The route inputs.</param>
    /// <param name="sections">The settings sections.</param>
    internal static void AddLabelEntries(
        List<string> lines,
        RouteContext context,
        IReadOnlyList<ScreenContractsRenderer.ScreenCommand> sections)
    {
        lines.Add($"  title: {TemplateRoute.Str(context.Screen.Title)},");
        lines.Add("  railLabel: \"Sections\",");
        lines.Add("  sections: {");

        foreach (var section in sections)
        {
            lines.Add($"    {TemplateRoute.Key(section.Command)}: {{");
            lines.Add($"      title: {TemplateRoute.Str(TemplateRoute.TitleOf(context, section.Command))},");
            lines.Add("      save: \"Save\",");
            lines.Add("      saving: \"Saving\",");
            lines.Add("      saved: \"Saved\",");
            lines.Add("      applying: \"Applying\",");
            lines.Add("    },");
        }

        lines.Add("  },");
        lines.Add("  fields: {");
        lines.AddRange(TemplateRoute.FieldEntries(sections.SelectMany(section => section.Fields).DistinctBy(field => field.Name)).Select(entry => "    " + entry));
        lines.Add("  },");
        lines.Add("  leave: {");
        lines.Add("    title: \"Leave without saving?\",");
        lines.Add("    description: \"Your changes will be lost.\",");
        lines.Add("    stay: \"Stay\",");
        lines.Add("    leave: \"Leave\",");
        lines.Add("  },");
        lines.Add("  states: {");
        lines.AddRange(TemplateRoute.StateEntries(context.Contract.States).Select(entry => "    " + entry));
        lines.Add("  },");
    }
}
