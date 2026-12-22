using LiteSpec.Cli.Sync;

namespace LiteSpec.Cli.Scaffold.Screens.Templates;

/// <summary>Builds the route of a form screen: a FormPage whose fields come from the command the screen submits.</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class FormRoute
{
    /// <summary>Renders the form route.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The page file text.</returns>
    /// <exception cref="ScreenRouteException">The screen submits no command, so the form has no fields to draw.</exception>
    internal static string Render(RouteContext context)
    {
        if (context.Contract.Form is not { } form)
        {
            throw new ScreenRouteException($"Screen '{context.Screen.Id}' submits no command, so its form has no fields to draw.");
        }

        var parts = new RouteParts();
        parts.TemplateTypes.Add("FormPageLabels");

        TemplateRoute.AddScreenState(parts, context);
        TemplateRoute.AddLeaveGuard(parts);
        parts.Body.Add("");
        parts.Body.Add("const labels: FormPageLabels = {");
        AddLabelEntries(parts.Body, context, form);
        parts.Body.Add("};");

        parts.Attributes.Add("state={screenState.pageState}");
        parts.Attributes.Add("onSubmit={screenState.submit}");
        TemplateRoute.AddCommands(parts, context, [form.Command]);

        return TemplateRoute.Compose(context, parts);
    }

    /// <summary>Appends the object-body entries of <c>FormPageLabels</c> for the form screen.</summary>
    /// <param name="lines">The target line buffer.</param>
    /// <param name="context">The route inputs.</param>
    /// <param name="form">The submitted command contract.</param>
    internal static void AddLabelEntries(
        List<string> lines,
        RouteContext context,
        ScreenContractsRenderer.ScreenCommand form)
    {
        lines.Add($"  title: {TemplateRoute.Str(context.Screen.Title)},");
        lines.Add("  fields: {");
        lines.AddRange(TemplateRoute.FieldEntries(form.Fields).Select(entry => "    " + entry));
        lines.Add("  },");
        lines.Add($"  submit: {TemplateRoute.Str(TemplateRoute.TitleOf(context, form.Command))},");
        lines.Add("  submitting: \"Submitting\",");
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
