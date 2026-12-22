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
                var hooksModule = HooksModuleOf(model, frontend);
                var usesDataSlices = HasFrontendSliceTarget(model, frontend, "screen-data-slices");
                var usesGeneratedForms = HasFrontendSliceTarget(model, frontend, "screen-forms")
                    && !string.Equals(contract.Transport, "server-session", StringComparison.Ordinal)
                    && !contract.OfflineCapable
                    && contract.Archetype is "form" or "wizard" or "settings"
                    && (contract.Form is not null || contract.Settings is { Sections.Count: > 0 });
                var shellComponent = HasRequiredTemplateFacts(contract.Archetype, contract)
                    ? ScreenContractsRenderer.ShellComponentOf(contract.Archetype, record.Field("shell"))
                    : null;
                var shellsImportBase = ShellsImportBaseOf(model, frontend);
                var context = new RouteContext(
                    model,
                    record,
                    contract,
                    template.Component,
                    hooksModule,
                    usesDataSlices,
                    usesGeneratedForms,
                    shellComponent,
                    shellsImportBase);
                var folder = ScreenScaffoldRender.FolderOf(id);
                var sliceDir = $"src/lib/screens/{folder}";
                files.Add(new ScaffoldPlan.ScaffoldFile(
                    ConsumerRelative(model.Config.Root, frontend.Path, RouteFile(route, "+page.svelte")),
                    ScreenScaffoldRender.Render(context)));

                if (!usesDataSlices)
                {
                    files.Add(new ScaffoldPlan.ScaffoldFile(
                        ConsumerRelative(model.Config.Root, frontend.Path, RouteFile(route, "+page.ts")),
                        ScreenScaffoldRender.RenderPageLoad(context)));
                    files.Add(new ScaffoldPlan.ScaffoldFile(
                        ConsumerRelative(model.Config.Root, frontend.Path, $"{sliceDir}/commands.ts"),
                        ScreenScaffoldRender.RenderCommands(context)));
                    files.Add(new ScaffoldPlan.ScaffoldFile(
                        ConsumerRelative(model.Config.Root, frontend.Path, $"{sliceDir}/queries.ts"),
                        ScreenScaffoldRender.RenderQueries(context)));
                }

                files.Add(new ScaffoldPlan.ScaffoldFile(
                    ConsumerRelative(model.Config.Root, frontend.Path, $"{sliceDir}/view.ts"),
                    ScreenScaffoldRender.RenderView(context)));
                files.Add(new ScaffoldPlan.ScaffoldFile(
                    ConsumerRelative(model.Config.Root, frontend.Path, $"{sliceDir}/state.svelte.ts"),
                    ScreenScaffoldRender.RenderState(context)));

                if (!usesDataSlices)
                {
                    files.Add(new ScaffoldPlan.ScaffoldFile(
                        ConsumerRelative(model.Config.Root, frontend.Path, $"{sliceDir}/prefetch.ts"),
                        ScreenScaffoldRender.RenderPrefetch(context)));
                }

                files.Add(new ScaffoldPlan.ScaffoldFile(
                    ConsumerRelative(model.Config.Root, frontend.Path, $"{sliceDir}/view.test.ts"),
                    ScreenScaffoldRender.RenderViewTest(context)));
                files.Add(new ScaffoldPlan.ScaffoldFile(
                    ConsumerRelative(model.Config.Root, frontend.Path, $"tests/routes/{folder}.spec.ts"),
                    ScreenScaffoldRender.RenderRouteTest(context)));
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

    /// <summary>The import specifier of the generated use-case hooks file of one frontend.</summary>
    /// <param name="model">The built project model holding the sync targets.</param>
    /// <param name="frontend">The frontend whose hooks file the slice imports.</param>
    /// <returns>The <c>#lib/</c> import specifier of <c>use-case-hooks.generated.ts</c>.</returns>
    private static string HooksModuleOf(ProjectModel model, FrontendConfig frontend)
    {
        var target = model.Config.Sync.FirstOrDefault(candidate => candidate.Kind == "svelte-use-case-hooks");

        if (target is null)
        {
            return "#lib/litespec/use-case-hooks.generated.ts";
        }

        var folder = Path.GetFullPath(Path.Combine(model.Config.Root, target.Path.Replace('/', Path.DirectorySeparatorChar)));
        var relative = Path.GetRelativePath(frontend.Path, folder).Replace(Path.DirectorySeparatorChar, '/');

        if (relative.StartsWith("src/lib/", StringComparison.Ordinal))
        {
            relative = relative["src/lib/".Length..];
        }

        return $"#lib/{relative}/use-case-hooks.generated.ts";
    }

    /// <summary>Determines whether a CRUD screen supplies the required template facts for its generated shell, matching the sync shell renderer.</summary>
    /// <param name="archetype">The CRUD archetype.</param>
    /// <param name="contract">The built screen contract, or null when no route contract exists.</param>
    /// <returns>True when every required fact is present; otherwise false.</returns>
    private static bool HasRequiredTemplateFacts(
        string archetype,
        ScreenContractsRenderer.ScreenContract? contract) =>
        archetype switch
        {
            "list" => contract is { Columns: { Count: > 0 }, List: not null },
            "detail" => contract is { Detail: { Read.Length: > 0, Identity.Length: > 0 } },
            "form" => contract is { Form.Command.Length: > 0 },
            "settings" => contract is { Settings.Sections.Count: > 0 },
            _ => false,
        };

    /// <summary>Whether a <c>{screen}</c>-parameterized sync target of the given kind serves the frontend.</summary>
    /// <param name="model">The built project model holding sync targets.</param>
    /// <param name="frontend">The Svelte frontend under inspection.</param>
    /// <param name="kind">The sync target kind, such as <c>screen-data-slices</c> or <c>screen-forms</c>.</param>
    /// <returns>True when a matching Svelte target resolves inside the frontend root.</returns>
    private static bool HasFrontendSliceTarget(ProjectModel model, FrontendConfig frontend, string kind)
    {
        var frontendRoot = Path.GetFullPath(frontend.Path);

        foreach (var target in model.Config.Sync)
        {
            if (!string.Equals(target.Kind, kind, StringComparison.Ordinal)
                || !string.Equals(target.Stack, "svelte", StringComparison.Ordinal))
            {
                continue;
            }

            var placeholderIndex = target.Path.IndexOf("{screen}", StringComparison.Ordinal);

            if (placeholderIndex < 0)
            {
                continue;
            }

            var prefix = target.Path[..placeholderIndex].TrimEnd('/', '\\');

            if (prefix.Length == 0)
            {
                return true;
            }

            var resolved = Path.GetFullPath(Path.Combine(model.Config.Root, prefix.Replace('/', Path.DirectorySeparatorChar)));

            if (string.Equals(resolved, frontendRoot, StringComparison.OrdinalIgnoreCase)
                || resolved.StartsWith(frontendRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The <c>#lib/</c> import base folder for generated screen shell components on one frontend.</summary>
    /// <param name="model">The built project model holding the sync targets.</param>
    /// <param name="frontend">The frontend whose shell components the route imports.</param>
    /// <returns>The <c>#lib/</c> base specifier without trailing slash.</returns>
    private static string ShellsImportBaseOf(ProjectModel model, FrontendConfig frontend)
    {
        var frontendRoot = Path.GetFullPath(frontend.Path);

        foreach (var target in model.Config.Sync)
        {
            if (!string.Equals(target.Kind, "screen-shells", StringComparison.Ordinal)
                || !string.Equals(target.Stack, "svelte", StringComparison.Ordinal))
            {
                continue;
            }

            var folder = Path.GetFullPath(Path.Combine(model.Config.Root, target.Path.Replace('/', Path.DirectorySeparatorChar)));

            if (!string.Equals(folder, frontendRoot, StringComparison.OrdinalIgnoreCase)
                && !folder.StartsWith(frontendRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var relative = Path.GetRelativePath(frontendRoot, folder).Replace(Path.DirectorySeparatorChar, '/').TrimEnd('/');

            if (string.Equals(relative, "src/lib", StringComparison.Ordinal))
            {
                return "#lib";
            }

            if (relative.StartsWith("src/lib/", StringComparison.Ordinal))
            {
                relative = relative["src/lib/".Length..];
            }

            return $"#lib/{relative}";
        }

        return "#lib/components/blocks";
    }

    /// <summary>The consumer-relative path of a frontend-relative route file.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="frontendPath">The absolute frontend path.</param>
    /// <param name="frontendRelative">The route path relative to the frontend, with forward slashes.</param>
    /// <returns>The path relative to the consumer root.</returns>
    private static string ConsumerRelative(string root, string frontendPath, string frontendRelative) =>
        Path.GetRelativePath(root, Path.Combine(frontendPath, frontendRelative.Replace('/', Path.DirectorySeparatorChar)));
}
