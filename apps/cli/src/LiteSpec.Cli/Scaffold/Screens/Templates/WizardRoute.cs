using LiteSpec.Cli.Sync;

namespace LiteSpec.Cli.Scaffold.Screens.Templates;

/// <summary>Builds the route of a wizard screen: a WizardPage whose fields come from the command its last step submits.</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class WizardRoute
{
    /// <summary>Renders the wizard route.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The page file text.</returns>
    /// <exception cref="ScreenRouteException">The screen submits no command, so the wizard has no fields to draw.</exception>
    internal static string Render(RouteContext context)
    {
        if (context.Contract.Form is not { } form)
        {
            throw new ScreenRouteException($"Screen '{context.Screen.Id}' submits no command, so its wizard has no fields to draw.");
        }

        var parts = new RouteParts();
        parts.TemplateTypes.AddRange(["WizardPageLabels", "WizardPageStep"]);
        parts.HelperTypes.AddRange(["FormValues", "TemplateState"]);

        parts.Body.Add("// Fill with the steps in order, each with the names of the fields it asks.");
        parts.Body.Add("const steps: WizardPageStep[] = [];");
        parts.Body.Add("");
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
        parts.Body.Add("const labels: WizardPageLabels = {");
        parts.Body.Add($"  title: {TemplateRoute.Str(context.Screen.Title)},");
        parts.Body.Add("  back: \"Back\",");
        parts.Body.Add("  previous: \"Previous\",");
        parts.Body.Add("  next: \"Next\",");
        parts.Body.Add("  fields: {");
        parts.Body.AddRange(TemplateRoute.FieldEntries(form.Fields).Select(entry => "    " + entry));
        parts.Body.Add("  },");
        parts.Body.Add("  review: {");
        parts.Body.Add("    heading: \"Review\",");
        parts.Body.Add("    yes: \"Yes\",");
        parts.Body.Add("    no: \"No\",");
        parts.Body.Add("    change: (label: string): string => `Change ${label}`,");
        parts.Body.Add("  },");
        parts.Body.Add($"  submit: {TemplateRoute.Str(TemplateRoute.TitleOf(context, form.Command))},");
        parts.Body.Add("  submitting: \"Submitting\",");
        TemplateRoute.AddLeaveLabels(parts);
        parts.Body.Add("  states: {");
        parts.Body.AddRange(TemplateRoute.StateEntries(context.Contract.States).Select(entry => "    " + entry));
        parts.Body.Add("  },");
        parts.Body.Add("};");

        parts.Attributes.Add("{steps}");
        parts.Attributes.Add("state={pageState}");
        parts.Attributes.Add("onSubmit={submit}");
        TemplateRoute.AddCommands(parts, context, [form.Command]);

        return TemplateRoute.Compose(context, parts);
    }
}
