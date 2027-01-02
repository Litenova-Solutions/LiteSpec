using System.Text;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Ui;
using LiteSpec.Model;

namespace LiteSpec.Cli.Scaffold.Screens;

/// <summary>
///     The files <c>litespec sync --scaffold screen/&lt;id&gt;</c> writes for one screen:
///     a LiteUI screen component using the archetype's locked page frame from <c>@liteui/svelte</c>
///     and its typed view helper, rendered in memory before touching disk.
/// </summary>
static class ScreenScaffoldPlan
{
    /// <summary>The resolved screen scaffold: the screen identity with the rendered files in write order.</summary>
    /// <param name="ScreenId">The screen identifier.</param>
    /// <param name="Archetype">The screen archetype, or custom when the record states none.</param>
    /// <param name="Template">The LiteUI page frame component name the archetype maps to.</param>
    /// <param name="Route">The screen route the record declares.</param>
    /// <param name="Title">The screen title the starting screen shows.</param>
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
            error = $"Screen '{id}' states no route.";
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

        var slug = FolderOf(id);
        var pascal = SyncNaming.Pascal(slug);
        var files = new List<ScaffoldPlan.ScaffoldFile>();

        foreach (var frontend in frontends)
        {
            files.Add(new ScaffoldPlan.ScaffoldFile(
                ConsumerRelative(model.Config.Root, frontend.Path, $"src/screens/{pascal}Screen.svelte"),
                RenderScreen(record, template.Component, slug)));
            files.Add(new ScaffoldPlan.ScaffoldFile(
                ConsumerRelative(model.Config.Root, frontend.Path, $"src/screens/{slug}-view.ts"),
                RenderView(record)));
        }

        plan = new ScaffoldedScreen(id, archetype, template.Component, route, record.Title, files);
        return true;
    }

    /// <summary>The kebab-case leaf name of a screen identifier, such as <c>orders</c> from <c>screen/storefront-web.orders</c>.</summary>
    /// <param name="screenId">The full screen identifier.</param>
    /// <returns>The kebab-case screen name.</returns>
    internal static string FolderOf(string screenId)
    {
        var tail = Identifiers.TrySplit(screenId, out _, out _, out var name) && name.Length > 0 ? name : screenId;
        var dot = tail.LastIndexOf('.');
        return Naming.Kebab(dot >= 0 ? tail[(dot + 1)..] : tail);
    }

    /// <summary>Renders the LiteUI screen component source for one screen record.</summary>
    /// <param name="screen">The screen record being scaffolded.</param>
    /// <param name="frameComponent">The LiteUI locked page frame component name.</param>
    /// <param name="slug">The kebab-case screen slug.</param>
    /// <returns>The rendered Svelte screen source.</returns>
    private static string RenderScreen(Record screen, string frameComponent, string slug)
    {
        var title = string.IsNullOrWhiteSpace(screen.Title) ? SyncNaming.Pascal(slug) : screen.Title.Replace("\"", "\\\"", StringComparison.Ordinal);
        var builder = new StringBuilder();
        builder.AppendLine("<script module lang=\"ts\">");
        builder.AppendLine("  import type { LiteSpecMark } from '#lib/app/litespec-records.ts';");
        builder.AppendLine();
        builder.AppendLine($"  export const litespec = {{ implements: '{screen.Id}' }} as const satisfies LiteSpecMark;");
        builder.AppendLine("</script>");
        builder.AppendLine();
        builder.AppendLine("<script lang=\"ts\">");
        builder.AppendLine($"  import {{ {frameComponent}, Inset, Text }} from '@liteui/svelte';");
        builder.AppendLine($"  import {{ screenSummary }} from './{slug}-view.ts';");
        builder.AppendLine("</script>");
        builder.AppendLine();
        builder.AppendLine($"<{frameComponent} title=\"{title}\">");
        builder.AppendLine("  <Inset surface=\"raised\">");
        builder.AppendLine("    <Text value={screenSummary} />");
        builder.AppendLine("  </Inset>");
        builder.AppendLine($"</{frameComponent}>");
        return builder.ToString();
    }

    /// <summary>Renders the view helper module for one screen record.</summary>
    /// <param name="screen">The screen record being scaffolded.</param>
    /// <returns>The rendered TypeScript helper source.</returns>
    private static string RenderView(Record screen)
    {
        var title = string.IsNullOrWhiteSpace(screen.Title) ? screen.Id : screen.Title.Replace("'", "\\'", StringComparison.Ordinal);
        return $"export const screenSummary = '{title}';\n";
    }

    /// <summary>The Svelte frontends serving the screen's entry point.</summary>
    /// <param name="model">The built project model holding frontend declarations.</param>
    /// <param name="screen">The screen record being scaffolded.</param>
    /// <returns>The serving Svelte frontends in declaration order.</returns>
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

    /// <summary>Resolves a frontend-relative path relative to the consumer root.</summary>
    /// <param name="root">The consumer repository root.</param>
    /// <param name="frontendPath">The absolute frontend directory path.</param>
    /// <param name="frontendRelative">The slash-separated file path under the frontend directory.</param>
    /// <returns>The consumer-relative path.</returns>
    private static string ConsumerRelative(string root, string frontendPath, string frontendRelative) =>
        Path.GetRelativePath(root, Path.Combine(frontendPath, frontendRelative.Replace('/', Path.DirectorySeparatorChar)));
}
