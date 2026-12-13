using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Cli.Scaffold.Screens.Templates;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Ui;
using LiteSpec.Model;

namespace LiteSpec.Cli.Scaffold.Screens;

/// <summary>
///     The files <c>litespec scaffold screen/&lt;id&gt;</c> writes for one screen: the plan the
///     command renders in memory from the built model before it touches the disk.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ScreenScaffoldPlan
{
    /// <summary>The resolved screen scaffold: the screen identity with the rendered files in write order.</summary>
    /// <param name="ScreenId">The screen identifier.</param>
    /// <param name="Archetype">The screen archetype, or custom when the record states none.</param>
    /// <param name="Template">The page template the archetype maps to, by component name.</param>
    /// <param name="Route">The screen route the files render under.</param>
    /// <param name="Title">The screen title the starting route shows.</param>
    /// <param name="Files">The rendered files in write order, relative to the consumer root.</param>
    internal sealed record ScaffoldedScreen(
        string ScreenId,
        string Archetype,
        string Template,
        string Route,
        string Title,
        IReadOnlyList<ScaffoldPlan.ScaffoldFile> Files);

    /// <summary>Builds the scaffold plan for one screen id, without touching the disk.</summary>
    /// <param name="model">The built project model the files render from.</param>
    /// <param name="rawId">The screen id, with or without the screen prefix.</param>
    /// <param name="plan">The resolved plan, or null when the id cannot scaffold.</param>
    /// <param name="error">Why the id cannot scaffold, or null when it can.</param>
    /// <returns>True when the plan built; otherwise false.</returns>
    internal static bool TryBuild(ProjectModel model, string rawId, out ScaffoldedScreen? plan, out string? error)
    {
        plan = null;
        error = null;

        var id = rawId.Contains('/', StringComparison.Ordinal) ? rawId : $"screen/{rawId}";

        if (!model.ById.TryGetValue(id, out var record) || record.Derived)
        {
            error = $"Screen '{id}' not found.";
            return false;
        }

        if (record.Type != RecordTypes.Screen)
        {
            error = $"Record '{id}' is a {record.Type}, not a screen.";
            return false;
        }

        if (record.Field(RecordFields.Route) is not { Length: > 0 } route)
        {
            error = $"Screen '{id}' states no route; scaffold writes a route file.";
            return false;
        }

        var archetype = PageTemplates.ArchetypeOf(record.Field("archetype"));

        if (!PageTemplates.TryTemplateOf(archetype, out var template, out var templateError) || template is null)
        {
            error = templateError;
            return false;
        }

        var frontends = ServingFrontends(model, record);

        if (frontends.Count == 0)
        {
            error = $"Screen '{id}' is served by no svelte frontend.";
            return false;
        }

        var files = new List<ScaffoldPlan.ScaffoldFile>();

        foreach (var frontend in frontends)
        {
            if (SyncPlan.EntryPointFormatsOf(model, frontend) is null)
            {
                error = $"Screen '{id}' is served by frontend '{frontend.Name}', whose entry point declares no money and moment formats; the page template formats its tables with them.";
                return false;
            }

            var contractErrors = new List<string>();
            var contract = SyncPlan.ScreenContracts(model, frontend, contractErrors).FirstOrDefault(candidate => candidate.Id == id);

            if (contract is null)
            {
                error = contractErrors.FirstOrDefault() ?? $"Screen '{id}' has no contract in frontend '{frontend.Name}'.";
                return false;
            }

            try
            {
                var rendered = ScreenScaffoldRender.Render(new RouteContext(model, record, contract, template.Component));
                files.Add(new ScaffoldPlan.ScaffoldFile(
                    ConsumerRelative(model.Config.Root, frontend.Path, RouteFile(route, "+page.svelte")),
                    rendered));
            }
            catch (ScreenRouteException exception)
            {
                error = exception.Message;
                return false;
            }
        }

        plan = new ScaffoldedScreen(id, archetype, template.Component, route, record.Title, files);
        return true;
    }

    /// <summary>The frontend-relative path of one route file: each address parameter becomes a folder.</summary>
    /// <param name="route">The screen route, such as /expenses/{expenseId}.</param>
    /// <param name="file">The file name the route renders.</param>
    /// <returns>The route path with forward slashes.</returns>
    internal static string RouteFile(string route, string file)
    {
        var folders = new List<string> { "src", "routes" };

        foreach (var segment in route.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            folders.Add(segment.Length > 2 && segment.StartsWith('{') && segment.EndsWith('}')
                ? $"[{segment[1..^1]}]"
                : segment);
        }

        folders.Add(file);

        return string.Join('/', folders);
    }

    /// <summary>The svelte frontends serving the screen: every svelte frontend holding the screen's entry point.</summary>
    /// <param name="model">The built project model holding the frontend declarations.</param>
    /// <param name="screen">The screen record whose entry point is served.</param>
    /// <returns>The serving frontends in declaration order.</returns>
    private static List<FrontendConfig> ServingFrontends(ProjectModel model, Record screen)
    {
        var point = FrontendRecords.EntryPointOf(screen);
        var frontends = new List<FrontendConfig>();

        foreach (var frontend in model.Config.Frontends)
        {
            if (frontend.Platform is not "svelte")
            {
                continue;
            }

            if (point is null || FrontendRecords.EntryPointsOf(model, frontend).Contains(point, StringComparer.Ordinal))
            {
                frontends.Add(frontend);
            }
        }

        return frontends;
    }

    /// <summary>The consumer-relative path of a frontend-relative route file.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="frontendPath">The absolute frontend path.</param>
    /// <param name="frontendRelative">The route path relative to the frontend, with forward slashes.</param>
    /// <returns>The path relative to the consumer root.</returns>
    private static string ConsumerRelative(string root, string frontendPath, string frontendRelative) =>
        Path.GetRelativePath(root, Path.Combine(frontendPath, frontendRelative.Replace('/', Path.DirectorySeparatorChar)));
}
