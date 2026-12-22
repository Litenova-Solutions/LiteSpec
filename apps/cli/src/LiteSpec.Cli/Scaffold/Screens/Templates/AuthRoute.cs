namespace LiteSpec.Cli.Scaffold.Screens.Templates;

/// <summary>Builds the route of an auth screen: an AuthPage whose fields and command the route fills.</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class AuthRoute
{
    /// <summary>Renders the auth route.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The page file text.</returns>
    /// <exception cref="ScreenRouteException">The screen offers no use case, so the page has no command to submit.</exception>
    internal static string Render(RouteContext context)
    {
        var command = context.Contract.Offers.Where(offered => TemplateRoute.IsCommand(context, offered)).FirstOrDefault()
            ?? (context.Contract.Offers.Count > 0 ? context.Contract.Offers[0] : null);

        if (command is null)
        {
            throw new ScreenRouteException($"Screen '{context.Screen.Id}' offers no use case, so its sign-in page has no command to submit.");
        }

        var parts = new RouteParts { TakesContract = false };
        parts.TemplateTypes.AddRange(["AuthPageLabels", "AuthField"]);

        TemplateRoute.AddScreenState(parts, context);
        parts.Body.Add("// Fill with the fields the command takes.");
        parts.Body.Add("const fields: AuthField[] = [];");
        parts.Body.Add("");
        parts.Body.Add("const labels: AuthPageLabels = {");
        parts.Body.Add($"  title: {TemplateRoute.Str(context.Screen.Title)},");
        parts.Body.Add("  fields: {},");
        parts.Body.Add("  reveal: { show: \"Show\", hide: \"Hide\" },");
        parts.Body.Add($"  submit: {TemplateRoute.Str(TemplateRoute.TitleOf(context, command))},");
        parts.Body.Add("  submitting: \"Submitting\",");
        parts.Body.Add("  states: {");
        parts.Body.AddRange(TemplateRoute.StateEntries(context.Contract.States).Select(entry => "    " + entry));
        parts.Body.Add("  },");
        parts.Body.Add("};");

        parts.Attributes.Add("{fields}");
        parts.Attributes.Add("state={screenState.pageState}");
        parts.Attributes.Add("command=\"" + command + "\"");
        parts.Attributes.Add("onSubmit={screenState.submit}");

        return TemplateRoute.Compose(context, parts);
    }
}
