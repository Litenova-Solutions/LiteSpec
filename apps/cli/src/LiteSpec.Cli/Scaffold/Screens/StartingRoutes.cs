using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Ui;

namespace LiteSpec.Cli.Scaffold.Screens;

/// <summary>
///     The starting routes of screens whose page type is special: one renderer per
///     special page type, each composing the page type component with the regions
///     the screen fills in its slots. The files carry no generated header, so
///     <c>litespec sync</c> never owns them and never overwrites them.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class StartingRoutes
{
    /// <summary>One rendered starting route: the page file with the load file, or null when the page type reads no query.</summary>
    /// <param name="Svelte">The page file text with LF line endings.</param>
    /// <param name="TypeScript">The load file text with LF line endings, or null.</param>
    internal sealed record StartingRoute(string Svelte, string? TypeScript);

    /// <summary>Renders the starting route of one special or project page type screen.</summary>
    /// <param name="screen">The screen record holding the title and slots.</param>
    /// <param name="model">The built project model holding the screens and use cases the slots name.</param>
    /// <param name="definition">The page type definition the screen follows.</param>
    /// <param name="regions">The page type regions in display order, read for a project page type.</param>
    /// <returns>The rendered starting route.</returns>
    internal static StartingRoute Render(
        Record screen,
        ProjectModel model,
        PageTypeDefinition definition,
        IReadOnlyList<ScreenScaffoldPlan.ScreenRegion> regions) =>
        definition.Name switch
        {
            "WorkPage" => Work(screen, model),
            "WizardPage" => Wizard(screen, model),
            "ReportPage" => Report(screen, model),
            "AuthPage" => Auth(screen, model),
            "OutcomePage" => Outcome(screen, model),
            "LandingPage" => Landing(screen, model),
            _ => new StartingRoute(ScreenScaffoldRender.Render(screen, definition.Name, regions, model), null),
        };

    /// <summary>Renders the starting route of one decision screen.</summary>
    /// <param name="screen">The screen record holding the title and slots.</param>
    /// <param name="model">The built project model holding the screens and use cases the slots name.</param>
    /// <returns>The rendered starting route with its load file.</returns>
    static StartingRoute Work(Record screen, ProjectModel model)
    {
        var slots = WorkPageStartingRoute.WorkStartingSlots.From(screen, model);

        return new StartingRoute(
            WorkPageStartingRoute.RenderPage(slots),
            WorkPageStartingRoute.RenderLoad(slots));
    }

    /// <summary>Renders the starting route of one wizard screen.</summary>
    /// <param name="screen">The screen record holding the title and slots.</param>
    /// <param name="model">The built project model holding the use cases the slots name.</param>
    /// <returns>The rendered starting route without a load file.</returns>
    static StartingRoute Wizard(Record screen, ProjectModel model)
    {
        var slots = WizardPageStartingRoute.WizardStartingSlots.From(screen, model);

        return new StartingRoute(WizardPageStartingRoute.RenderPage(slots), null);
    }

    /// <summary>Renders the starting route of one report screen.</summary>
    /// <param name="screen">The screen record holding the title and slots.</param>
    /// <param name="model">The built project model holding the screens and use cases the slots name.</param>
    /// <returns>The rendered starting route with its load file.</returns>
    static StartingRoute Report(Record screen, ProjectModel model)
    {
        var slots = ReportPageStartingRoute.ReportStartingSlots.From(screen, model);

        return new StartingRoute(
            ReportPageStartingRoute.RenderPage(slots),
            ReportPageStartingRoute.RenderLoad(slots));
    }

    /// <summary>Renders the starting route of one authorization screen.</summary>
    /// <param name="screen">The screen record holding the title and slots.</param>
    /// <param name="model">The built project model holding the screens and use cases the slots name.</param>
    /// <returns>The rendered starting route with its load file.</returns>
    static StartingRoute Auth(Record screen, ProjectModel model)
    {
        var slots = AuthPageStartingRoute.AuthStartingSlots.From(screen, model);

        return new StartingRoute(
            AuthPageStartingRoute.RenderPage(slots),
            AuthPageStartingRoute.RenderLoad(slots));
    }

    /// <summary>Renders the starting route of one outcome screen.</summary>
    /// <param name="screen">The screen record holding the title and slots.</param>
    /// <param name="model">The built project model holding the screens the slots name.</param>
    /// <returns>The rendered starting route without a load file.</returns>
    static StartingRoute Outcome(Record screen, ProjectModel model)
    {
        var slots = OutcomePageStartingRoute.OutcomeStartingSlots.From(screen, model);

        return new StartingRoute(OutcomePageStartingRoute.RenderPage(slots), null);
    }

    /// <summary>Renders the starting route of one landing screen.</summary>
    /// <param name="screen">The screen record holding the title and slots.</param>
    /// <param name="model">The built project model holding the entry points the slots name.</param>
    /// <returns>The rendered starting route without a load file.</returns>
    static StartingRoute Landing(Record screen, ProjectModel model)
    {
        var slots = LandingPageStartingRoute.LandingStartingSlots.From(screen, model);

        return new StartingRoute(LandingPageStartingRoute.RenderPage(slots), null);
    }
}
