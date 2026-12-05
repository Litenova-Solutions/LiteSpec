using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Cli.Model.Ui;
using LiteSpec.Cli.Sync.Screens;
using LiteSpec.Model;

namespace LiteSpec.Cli.Scaffold.Screens;

/// <summary>
///     The files <c>litespec scaffold screen/&lt;id&gt;</c> writes for one screen: the plan the
///     command renders in memory from the built model before it touches the disk.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ScreenScaffoldPlan
{
    /// <summary>One region the starting route fills: the region name, what the slot holds, and the component drawing it.</summary>
    /// <param name="Name">The region name, the key the screen record uses under <c>slots</c> or <c>custom</c>.</param>
    /// <param name="Holds">What the slot holds: a use case kind, fields, a screen, a sentence or a composite.</param>
    /// <param name="Component">The component drawing the region, or null when no record names one.</param>
    internal sealed record ScreenRegion(string Name, string Holds, string? Component);

    /// <summary>The resolved screen scaffold: the screen identity with the rendered files in write order.</summary>
    /// <param name="ScreenId">The screen identifier.</param>
    /// <param name="PageType">The page type the screen follows, or custom for a local layout.</param>
    /// <param name="Generated">Whether the page type is generated, so the files match <c>litespec sync</c>.</param>
    /// <param name="Route">The screen route the files render under.</param>
    /// <param name="Title">The screen title the starting route shows.</param>
    /// <param name="Files">The rendered files in write order, relative to the consumer root.</param>
    internal sealed record ScaffoldedScreen(
        string ScreenId,
        string PageType,
        bool Generated,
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

        if (record.Field(RecordFields.PageType) is not { Length: > 0 } pageType)
        {
            error = $"Screen '{id}' states no page type.";
            return false;
        }

        var frontends = ServingFrontends(model, record);

        if (frontends.Count == 0)
        {
            error = $"Screen '{id}' is served by no svelte frontend.";
            return false;
        }

        if (string.Equals(pageType, "custom", StringComparison.Ordinal))
        {
            var regions = CustomRegions(record);
            var files = new List<ScaffoldPlan.ScaffoldFile>();

            foreach (var frontend in frontends)
            {
                var relative = ConsumerRelative(model.Config.Root, frontend.Path, ScreenRouteRenderers.RouteFile(route, "+page.svelte"));
                files.Add(new ScaffoldPlan.ScaffoldFile(relative, ScreenScaffoldRender.RenderCustom(record, regions)));
            }

            plan = new ScaffoldedScreen(id, pageType, Generated: false, route, record.Title, files);
            return true;
        }

        var catalog = PageTypeCatalog.ForProject(model.Config);

        if (!catalog.TryGetValue(pageType, out var definition))
        {
            error = $"Screen '{id}' follows unknown page type '{pageType}'.";
            return false;
        }

        if (!definition.Generated)
        {
            var regions = definition.Regions
                .Select(region => new ScreenRegion(region.Name, region.Holds, Component: null))
                .ToList();
            var files = new List<ScaffoldPlan.ScaffoldFile>();

            try
            {
                foreach (var frontend in frontends)
                {
                    var rendered = StartingRoutes.Render(record, model, definition, regions);
                    files.Add(new ScaffoldPlan.ScaffoldFile(
                        ConsumerRelative(model.Config.Root, frontend.Path, ScreenRouteRenderers.RouteFile(route, "+page.svelte")),
                        rendered.Svelte));

                    if (rendered.TypeScript is { } typescript)
                    {
                        files.Add(new ScaffoldPlan.ScaffoldFile(
                            ConsumerRelative(model.Config.Root, frontend.Path, ScreenRouteRenderers.RouteFile(route, "+page.ts")),
                            typescript));
                    }
                }
            }
            catch (InvalidOperationException exception)
            {
                error = exception.Message;
                return false;
            }

            plan = new ScaffoldedScreen(id, pageType, Generated: false, route, record.Title, files);
            return true;
        }

        var renderer = ScreenRouteRenderers.For(pageType);

        if (renderer is null)
        {
            error = $"Screen '{id}' follows page type '{pageType}' with no route renderer.";
            return false;
        }

        var filesOfScreen = new List<ScaffoldPlan.ScaffoldFile>();

        try
        {
            foreach (var frontend in frontends)
            {
                var rendered = renderer.Render(record, model, definition, FrontendInfo.From(frontend));
                filesOfScreen.Add(new ScaffoldPlan.ScaffoldFile(
                    ConsumerRelative(model.Config.Root, frontend.Path, rendered.SveltePath), rendered.Svelte));
                filesOfScreen.Add(new ScaffoldPlan.ScaffoldFile(
                    ConsumerRelative(model.Config.Root, frontend.Path, rendered.TypeScriptPath), rendered.TypeScript));
            }
        }
        catch (InvalidOperationException exception)
        {
            error = exception.Message;
            return false;
        }

        plan = new ScaffoldedScreen(id, pageType, Generated: true, route, record.Title, filesOfScreen);
        return true;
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

    /// <summary>The regions of an inline custom layout: the screen's own region names with what each holds and draws.</summary>
    /// <param name="screen">The screen record holding the custom layout.</param>
    /// <returns>The custom regions in display order.</returns>
    private static List<ScreenRegion> CustomRegions(Record screen)
    {
        var regions = new List<ScreenRegion>();

        if (screen.Raw.ValueKind == JsonValueKind.Object
            && screen.Raw.TryGetProperty(RecordFields.Custom, out var custom)
            && custom.ValueKind == JsonValueKind.Object
            && custom.TryGetProperty("regions", out var listed)
            && listed.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in listed.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var name = TextOf(entry, RecordFields.Name);
                var holds = TextOf(entry, RecordFields.Holds);

                if (name is { Length: > 0 } && holds is { Length: > 0 })
                {
                    regions.Add(new ScreenRegion(name, holds, TextOf(entry, "component")));
                }
            }
        }

        return regions;
    }

    /// <summary>The consumer-relative path of a frontend-relative route file.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="frontendPath">The absolute frontend path.</param>
    /// <param name="frontendRelative">The route path relative to the frontend, with forward slashes.</param>
    /// <returns>The path relative to the consumer root.</returns>
    private static string ConsumerRelative(string root, string frontendPath, string frontendRelative) =>
        Path.GetRelativePath(root, Path.Combine(frontendPath, frontendRelative.Replace('/', Path.DirectorySeparatorChar)));

    /// <summary>The text value of a key, or null.</summary>
    /// <param name="node">The object holding the key.</param>
    /// <param name="key">The key.</param>
    /// <returns>The non-empty text, or null.</returns>
    private static string? TextOf(JsonElement node, string key) =>
        node.TryGetProperty(key, out var value)
        && value.ValueKind == JsonValueKind.String
        && value.GetString() is { Length: > 0 } text
            ? text
            : null;
}
