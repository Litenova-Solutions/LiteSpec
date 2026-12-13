using LiteSpec.Cli.Sync;

namespace LiteSpec.Cli.Scaffold.Screens.Templates;

/// <summary>Builds the route of a workbench screen: a WorkbenchPage that draws one record and one decision for each command.</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class WorkbenchRoute
{
    /// <summary>Renders the workbench route.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The page file text.</returns>
    /// <exception cref="ScreenRouteException">The screen offers no read of one record, so the workbench has no facts to draw.</exception>
    internal static string Render(RouteContext context)
    {
        if (context.Contract.Workbench is not { } workbench)
        {
            throw new ScreenRouteException($"Screen '{context.Screen.Id}' offers no read of one record, so its workbench has no facts to draw.");
        }

        var parts = new RouteParts();
        parts.TemplateTypes.AddRange(["WorkbenchPageLabels", "WorkbenchRecord"]);
        parts.HelperTypes.AddRange(["FormValues", "TemplateState"]);

        parts.Body.Add($"// Fill from the read query for {workbench.Detail.Read}.");
        parts.Body.Add("const record: WorkbenchRecord | null = null;");
        parts.Body.Add("const pageState: TemplateState = record === null ? \"loading\" : \"ready\";");
        parts.Body.Add("");
        var bound = TemplateRoute.AddRouteBoundValues(parts, workbench.Decisions);
        parts.Body.Add("// Sends the values of a decision to its command.");
        parts.Body.Add("function decide(command: string, submitted: FormValues): void {");

        if (bound)
        {
            parts.Body.Add("  const payload: FormValues = { ...submitted, ...fromRoute[command] };");
        }

        parts.Body.Add(bound ? "  // The route calls command here with the payload." : "  // The route calls command here with the submitted values.");
        parts.Body.Add("}");
        parts.Body.Add("");
        TemplateRoute.AddLeaveGuard(parts);
        parts.Body.Add("");
        parts.Body.Add("const labels: WorkbenchPageLabels = {");
        parts.Body.Add($"  title: {TemplateRoute.Str(context.Screen.Title)},");
        parts.Body.Add("  factsLabel: \"Facts\",");
        parts.Body.Add("  decisionLabel: \"Decision\",");
        parts.Body.Add("  facts: {");
        parts.Body.AddRange(workbench.Detail.Facts.Select(fact => $"    {TemplateRoute.Key(fact.Name)}: {TemplateRoute.Str(TemplateRoute.Words(fact.Name))},"));
        parts.Body.Add("  },");
        parts.Body.Add("  choices: {},");
        parts.Body.Add("  fields: {");
        parts.Body.AddRange(TemplateRoute.FieldEntries(workbench.Decisions.SelectMany(decision => decision.Fields).DistinctBy(field => field.Name)).Select(entry => "    " + entry));
        parts.Body.Add("  },");
        parts.Body.Add("  decisions: {");

        foreach (var decision in workbench.Decisions)
        {
            var title = TemplateRoute.TitleOf(context, decision.Command);
            parts.Body.Add($"    {TemplateRoute.Key(decision.Command)}: {{");
            parts.Body.Add($"      label: {TemplateRoute.Str(title)},");
            parts.Body.Add($"      sentence: {TemplateRoute.Str($"Decide with {title}.")},");
            parts.Body.Add("    },");
        }

        parts.Body.Add("  },");
        parts.Body.Add("  submitting: \"Submitting\",");
        TemplateRoute.AddLeaveLabels(parts);
        parts.Body.Add("  states: {");
        parts.Body.AddRange(TemplateRoute.StateEntries(context.Contract.States.Append("loading")).Select(entry => "    " + entry));
        parts.Body.Add("  },");
        parts.Body.Add("};");

        parts.Attributes.Add("record={record}");
        parts.Attributes.Add("state={pageState}");
        parts.Attributes.Add("onDecide={decide}");

        return TemplateRoute.Compose(context, parts);
    }
}
