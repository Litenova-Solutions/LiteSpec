using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Sync.Screens;
using LiteSpec.Model;

namespace LiteSpec.Cli.Scaffold.Screens;

/// <summary>
///     The LandingPage starting route: the page file of one opening screen. The page
///     names each label through the dictionary and opens each entry point through
///     the first screen its navigation serves.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class LandingPageStartingRoute
{
    /// <summary>
    ///     The resolved slot values of one landing screen that the starting route
    ///     reads: the entry points the page opens with the address each opens. The
    ///     renderer stays pure string templating over this record; every record
    ///     lookup lives in <see cref="From" />.
    /// </summary>
    /// <param name="Id">The screen record id.</param>
    /// <param name="ScreenName">The screen name, which the dictionary keys carry.</param>
    /// <param name="Route">The screen route.</param>
    /// <param name="Locale">The locale the route reads its dictionary in.</param>
    /// <param name="EntryPoints">The entry points the page opens in slot order.</param>
    internal sealed record LandingStartingSlots(
        string Id,
        string ScreenName,
        string Route,
        string Locale,
        IReadOnlyList<LandingStartingSlots.SlotEntryPoint> EntryPoints)
    {
        /// <summary>One entry point the landing page opens: the dictionary key with the address it opens.</summary>
        /// <param name="Key">The entry point home, which the dictionary keys carry.</param>
        /// <param name="Href">The first screen address the entry point serves, or # when it serves no routed screen.</param>
        public sealed record SlotEntryPoint(string Key, string Href);

        /// <summary>
        ///     Resolves the slot values of one landing screen against the built model:
        ///     the entry points the slots name with the first screen address each
        ///     serves.
        /// </summary>
        /// <param name="screen">The screen record holding the page type slots.</param>
        /// <param name="model">The built project model holding the entry points and screens the slots name.</param>
        /// <returns>The resolved slot values the renderer reads.</returns>
        public static LandingStartingSlots From(Record screen, ProjectModel model)
        {
            var slots = ScreenSlotLookup.SlotsOf(screen);
            var points = new List<SlotEntryPoint>();

            if (slots.ValueKind == JsonValueKind.Object
                && slots.TryGetProperty("entryPoints", out var listed)
                && listed.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in listed.EnumerateArray())
                {
                    if (entry.ValueKind != JsonValueKind.String
                        || entry.GetString() is not { Length: > 0 } point)
                    {
                        continue;
                    }

                    var home = point.Contains('/', StringComparison.Ordinal)
                        ? point[(point.IndexOf('/') + 1)..]
                        : point;

                    points.Add(new SlotEntryPoint(home, EntryHrefOf(model, screen.Id, point)));
                }
            }

            return new LandingStartingSlots(
                screen.Id,
                ScreenSlotLookup.NameOf(screen.Id),
                screen.Field(RecordFields.Route) ?? "",
                ScreenSlotLookup.LocaleOf(screen, model),
                points);
        }

        /// <summary>The address one entry point opens: the route of the first screen its navigation serves.</summary>
        /// <param name="model">The built project model holding the entry point and screen records.</param>
        /// <param name="landingScreenId">The landing screen id, named in the failure.</param>
        /// <param name="entryPointId">The entry point id the slot names.</param>
        /// <returns>The route of the first routed screen the entry point serves.</returns>
        /// <exception cref="InvalidOperationException">The entry point serves no routed screen, so the landing page has no address to open.</exception>
        static string EntryHrefOf(ProjectModel model, string landingScreenId, string entryPointId)
        {
            if (model.ById.TryGetValue(entryPointId, out var point)
                && point.Raw.ValueKind == JsonValueKind.Object
                && point.Raw.TryGetProperty("navigation", out var navigation)
                && navigation.ValueKind == JsonValueKind.Array)
            {
                foreach (var section in navigation.EnumerateArray())
                {
                    if (section.ValueKind != JsonValueKind.Object
                        || !section.TryGetProperty("items", out var items)
                        || items.ValueKind != JsonValueKind.Array)
                    {
                        continue;
                    }

                    foreach (var item in items.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.Object
                            && item.TryGetProperty("screen", out var target)
                            && target.ValueKind == JsonValueKind.String
                            && target.GetString() is { Length: > 0 } screenId
                            && model.ById.TryGetValue(screenId, out var screen)
                            && screen.Field(RecordFields.Route) is { Length: > 0 } route)
                        {
                            return route;
                        }
                    }
                }
            }

            throw new InvalidOperationException($"Screen '{landingScreenId}' names entry point '{entryPointId}' in slot 'entryPoints', but that entry point serves no screen with a route; add a navigation item naming a routed screen to the entry point.");
        }
    }

    /// <summary>Renders the starting page file of one landing screen.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The page file text with LF line endings.</returns>
    internal static string RenderPage(LandingStartingSlots screen)
    {
        if (screen.EntryPoints.Count == 0)
        {
            throw new InvalidOperationException(
                $"Screen '{screen.Id}' fills LandingPage without an entry point in its slots.");
        }

        var lines = new List<string>();
        lines.AddRange(ScreenRouteMark.Lines(screen.Id));
        lines.Add("<script lang=\"ts\">");
        lines.Add("  import { LandingPage } from \"@litespec/ui-svelte\";");

        if (ScreenRouteRenderers.RouteParameters(screen.Route).Count > 0)
        {
            lines.Add("  import { page } from \"$app/state\";");
        }

        lines.Add($"  import {{ words }} from \"#lib/app/i18n/{screen.Locale}.ts\";");
        lines.Add("");
        lines.Add($"  const screen = words.screens[\"{screen.ScreenName}\"];");
        lines.Add("</script>");
        lines.Add("");
        lines.Add("<svelte:head>");
        lines.Add("  <title>{screen.title}</title>");
        lines.Add("  <meta name=\"robots\" content=\"noindex\" />");
        lines.Add("</svelte:head>");
        lines.Add("");
        lines.Add("<LandingPage");
        lines.Add("  title={screen.title}");
        lines.Add("  description={screen.description}");
        lines.Add("  entryPoints={[");

        foreach (var point in screen.EntryPoints)
        {
            var key = SyncNaming.EscapeLiteral(point.Key);
            lines.Add("    {");
            lines.Add($"      key: \"{key}\",");
            lines.Add($"      title: screen.entryPoints[\"{key}\"].title,");
            lines.Add($"      command: {{ label: screen.entryPoints[\"{key}\"].command, href: {ScreenRouteRenderers.PageAddress(screen.Id, screen.Route, point.Href)} }},");
            lines.Add("    },");
        }

        lines.Add("  ]}");
        lines.Add("  state=\"ready\"");
        lines.Add("  errorText={screen.failed}");
        lines.Add("/>");

        return string.Join('\n', lines) + "\n";
    }
}
