using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Sync.Screens;
using LiteSpec.Model;

namespace LiteSpec.Cli.Scaffold.Screens;

/// <summary>
///     The OutcomePage starting route: the page file of one confirmation screen. The
///     page states what happened through the dictionary and moves on through the
///     next screen the slots name.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class OutcomePageStartingRoute
{
    /// <summary>
    ///     The resolved slot values of one outcome screen that the starting route
    ///     reads: the sentence the page states with the address it moves to. The
    ///     renderer stays pure string templating over this record; every record
    ///     lookup lives in <see cref="From" />.
    /// </summary>
    /// <param name="Id">The screen record id.</param>
    /// <param name="ScreenName">The screen name, which the dictionary keys carry.</param>
    /// <param name="Route">The screen route.</param>
    /// <param name="Locale">The locale the route reads its dictionary in.</param>
    /// <param name="HasSentence">Whether the screen states what happened.</param>
    /// <param name="NextHref">The next screen address, or null when the screen moves nowhere.</param>
    internal sealed record OutcomeStartingSlots(
        string Id,
        string ScreenName,
        string Route,
        string Locale,
        bool HasSentence,
        string? NextHref)
    {
        /// <summary>
        ///     Resolves the slot values of one outcome screen against the built model:
        ///     the sentence the screen states with the route of the next screen.
        /// </summary>
        /// <param name="screen">The screen record holding the page type slots.</param>
        /// <param name="model">The built project model holding the screens the slots name.</param>
        /// <returns>The resolved slot values the renderer reads.</returns>
        public static OutcomeStartingSlots From(Record screen, ProjectModel model)
        {
            var slots = ScreenSlotLookup.SlotsOf(screen);
            var next = ScreenSlotLookup.TextOf(slots, "next");
            string? href = null;

            if (next is { Length: > 0 })
            {
                if (model.ById.TryGetValue(next, out var target)
                    && target.Field(RecordFields.Route) is { Length: > 0 } route)
                {
                    href = route;
                }
                else
                {
                    throw new InvalidOperationException(
                        $"Screen '{screen.Id}' names target '{next}' in slot 'next', which resolves to no routed screen.");
                }
            }

            return new OutcomeStartingSlots(
                screen.Id,
                ScreenSlotLookup.NameOf(screen.Id),
                screen.Field(RecordFields.Route) ?? "",
                ScreenSlotLookup.LocaleOf(screen, model),
                ScreenSlotLookup.TextOf(slots, "sentence") is { Length: > 0 },
                href);
        }
    }

    /// <summary>Renders the starting page file of one outcome screen.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The page file text with LF line endings.</returns>
    internal static string RenderPage(OutcomeStartingSlots screen)
    {
        if (!screen.HasSentence)
        {
            throw new InvalidOperationException(
                $"Screen '{screen.Id}' fills OutcomePage without a sentence in its slots.");
        }

        var lines = new List<string>();
        lines.AddRange(ScreenRouteMark.Lines(screen.Id));
        lines.Add("<script lang=\"ts\">");
        lines.Add("  import { OutcomePage } from \"@litespec/ui-svelte\";");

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
        lines.Add("<OutcomePage");
        lines.Add("  title={screen.title}");
        lines.Add("  sentence={screen.sentence}");

        if (screen.NextHref is { Length: > 0 } next)
        {
            lines.Add($"  next={{{{ label: screen.next, href: {ScreenRouteRenderers.PageAddress(screen.Id, screen.Route, next)} }}}}");
        }

        lines.Add("  state=\"ready\"");
        lines.Add("  errorText={screen.failed}");
        lines.Add("/>");

        return string.Join('\n', lines) + "\n";
    }
}
