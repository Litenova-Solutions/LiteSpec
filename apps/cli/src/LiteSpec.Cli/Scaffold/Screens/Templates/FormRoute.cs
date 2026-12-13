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
        parts.HelperTypes.AddRange(["FormValues", "TemplateState"]);

        var bound = TemplateRoute.AddRouteBoundValues(parts, [form]);
        parts.Body.Add($"// Sends the submitted values to {form.Command}.");
        parts.Body.Add("function submit(submitted: FormValues): void {");

        if (bound)
        {
            parts.Body.Add($"  const payload: FormValues = {{ ...submitted, ...fromRoute[{TemplateRoute.Str(form.Command)}] }};");
        }

        parts.Body.Add(bound ? "  // The route calls the command here with the payload." : "  // The route calls the command here with the submitted values.");
        parts.Body.Add("}");
        parts.Body.Add("");
        parts.Body.Add("// Set to submitting, refused or error while the command runs.");
        parts.Body.Add("let pageState = $state<TemplateState>(\"ready\");");
        TemplateRoute.AddLeaveGuard(parts);
        parts.Body.Add("");
        parts.Body.Add("const labels: FormPageLabels = {");
        parts.Body.Add($"  title: {TemplateRoute.Str(context.Screen.Title)},");
        parts.Body.Add("  fields: {");
        parts.Body.AddRange(TemplateRoute.FieldEntries(form.Fields).Select(entry => "    " + entry));
        parts.Body.Add("  },");
        parts.Body.Add($"  submit: {TemplateRoute.Str(TemplateRoute.TitleOf(context, form.Command))},");
        parts.Body.Add("  submitting: \"Submitting\",");
        TemplateRoute.AddLeaveLabels(parts);
        parts.Body.Add("  states: {");
        parts.Body.AddRange(TemplateRoute.StateEntries(context.Contract.States).Select(entry => "    " + entry));
        parts.Body.Add("  },");
        parts.Body.Add("};");

        parts.Attributes.Add("state={pageState}");
        parts.Attributes.Add("onSubmit={submit}");
        TemplateRoute.AddCommands(parts, context, [form.Command]);

        return TemplateRoute.Compose(context, parts);
    }
}
