using LiteSpec.Cli.Scaffold.Screens.Templates;

namespace LiteSpec.Cli.Scaffold.Screens;

/// <summary>
///     Renders the starting route of a screen: a hand-owned page file that composes the page template its
///     archetype maps to, filled from the record. The file carries no generated header, so <c>litespec sync</c>
///     never owns it and never overwrites it.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ScreenScaffoldRender
{
    /// <summary>Renders the page file of one screen with the renderer its archetype names.</summary>
    /// <param name="context">The route inputs: the screen, its contract and the template its archetype maps to.</param>
    /// <returns>The page file text with LF line endings.</returns>
    /// <exception cref="ScreenRouteException">The record holds too little to draw the screen's template.</exception>
    internal static string Render(RouteContext context) =>
        context.Contract.Archetype switch
        {
            "list" => ListRoute.Render(context),
            "home" => HomeRoute.Render(context),
            "detail" => DetailRoute.Render(context),
            "form" => FormRoute.Render(context),
            "wizard" => WizardRoute.Render(context),
            "settings" => SettingsRoute.Render(context),
            "workbench" => WorkbenchRoute.Render(context),
            "report" => ReportRoute.Render(context),
            "auth" => AuthRoute.Render(context),
            "outcome" => OutcomeRoute.Render(context),
            "landing" => LandingRoute.Render(context),
            _ => CustomRoute.Render(context),
        };
}
