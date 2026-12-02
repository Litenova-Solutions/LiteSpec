using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Sync.Screens;
using LiteSpec.Model;

namespace LiteSpec.Cli.Scaffold.Screens;

/// <summary>
///     The AuthPage starting route: the page file and the load file of one
///     authorization screen. The page reads its facts through the module entry
///     point behind the query when the screen states one, names each label through
///     the dictionary, and passes one authorization region per AuthPage prop.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class AuthPageStartingRoute
{
    /// <summary>
    ///     The resolved slot values of one authorization screen that the starting
    ///     route reads: the names the generated import and dictionary key derive
    ///     from, with the model lookups the renderer would otherwise repeat. The
    ///     renderer stays pure string templating over this record; every record
    ///     lookup lives in <see cref="From" />.
    /// </summary>
    /// <param name="Id">The screen record id.</param>
    /// <param name="ScreenName">The screen name, which the dictionary keys carry.</param>
    /// <param name="Route">The screen route.</param>
    /// <param name="Locale">The locale the route reads its dictionary in.</param>
    /// <param name="QueryModule">The module the query options import from, or empty when the screen states no query.</param>
    /// <param name="QueryOptions">The query options helper name, or empty when the screen states no query.</param>
    /// <param name="Result">The query result name.</param>
    /// <param name="Details">The detail fields in slot order.</param>
    /// <param name="Commands">The offered commands in slot order.</param>
    internal sealed record AuthStartingSlots(
        string Id,
        string ScreenName,
        string Route,
        string Locale,
        string QueryModule,
        string QueryOptions,
        string Result,
        IReadOnlyList<ScreenSlotLookup.SlotColumn> Details,
        IReadOnlyList<AuthStartingSlots.SlotAuthCommand> Commands)
    {
        /// <summary>One command an authorization screen offers: the dictionary key with the command target address.</summary>
        /// <param name="Key">The camelCase command name, which the dictionary keys carry.</param>
        /// <param name="Href">The command target address, or null when no screen the screen leads to offers the command.</param>
        public sealed record SlotAuthCommand(string Key, string? Href);

        /// <summary>
        ///     Resolves the slot values of one authorization screen against the built
        ///     model: the module and helper names from the query use case when the
        ///     screen states one, with the detail fields and command addresses from
        ///     the slots and the screens the screen leads to.
        /// </summary>
        /// <param name="screen">The screen record holding the page type slots.</param>
        /// <param name="model">The built project model holding the use cases and screens the slots name.</param>
        /// <returns>The resolved slot values the renderer reads.</returns>
        public static AuthStartingSlots From(Record screen, ProjectModel model)
        {
            var slots = ScreenSlotLookup.SlotsOf(screen);
            var query = ScreenSlotLookup.TextOf(slots, "query");
            var queryRecord = ScreenSlotLookup.QueryRecordOf(query, model);
            var (queryModule, queryOptions, _, _, _, aggregate, _) =
                ScreenSlotLookup.QueryNamesOf(query, queryRecord);

            return new AuthStartingSlots(
                screen.Id,
                ScreenSlotLookup.NameOf(screen.Id),
                screen.Field(RecordFields.Route) ?? "",
                ScreenSlotLookup.LocaleOf(screen, model),
                queryModule,
                queryOptions,
                ScreenSlotLookup.Camel(aggregate),
                DetailsOf(slots),
                CommandsOf(slots, screen, model));
        }

        /// <summary>The detail fields of the slots: a plain name reads as text, an entry carries its field, kind and label.</summary>
        /// <param name="slots">The slots object holding the details array.</param>
        /// <returns>The details in slot order.</returns>
        static List<ScreenSlotLookup.SlotColumn> DetailsOf(JsonElement slots)
        {
            var details = new List<ScreenSlotLookup.SlotColumn>();

            if (slots.ValueKind != JsonValueKind.Object
                || !slots.TryGetProperty("details", out var listed)
                || listed.ValueKind != JsonValueKind.Array)
            {
                return details;
            }

            foreach (var entry in listed.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 } name)
                {
                    details.Add(new ScreenSlotLookup.SlotColumn(name, "text", null));
                }
                else if (entry.ValueKind == JsonValueKind.Object
                    && ScreenSlotLookup.TextOf(entry, RecordFields.Field) is { Length: > 0 } field)
                {
                    var kind = ScreenSlotLookup.TextOf(entry, "as") is { Length: > 0 } named ? named : "text";

                    details.Add(new ScreenSlotLookup.SlotColumn(field, kind, ScreenSlotLookup.LabelOf(entry)));
                }
            }

            return details;
        }

        /// <summary>The offered commands of the slots: one command per id with the address the screens the screen leads to resolve.</summary>
        /// <param name="slots">The slots object holding the commands array.</param>
        /// <param name="screen">The screen record holding the leads-to screens.</param>
        /// <param name="model">The built project model holding the screen records.</param>
        /// <returns>The commands in slot order.</returns>
        static List<SlotAuthCommand> CommandsOf(JsonElement slots, Record screen, ProjectModel model)
        {
            var commands = new List<SlotAuthCommand>();

            if (slots.ValueKind != JsonValueKind.Object
                || !slots.TryGetProperty("commands", out var listed)
                || listed.ValueKind != JsonValueKind.Array)
            {
                return commands;
            }

            foreach (var entry in listed.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.String || entry.GetString() is not { Length: > 0 } command)
                {
                    continue;
                }

                var key = Identifiers.TrySplit(command, out _, out _, out var name) && name.Length > 0
                    ? ScreenSlotLookup.ToCamel(Naming.Kebab(name))
                    : ScreenSlotLookup.ToCamel(Naming.Kebab(command));

                commands.Add(new SlotAuthCommand(key, ScreenSlotLookup.CommandHrefOf(screen, command, model)));
            }

            return commands;
        }
    }

    /// <summary>Renders the starting page file of one authorization screen.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The page file text with LF line endings.</returns>
    internal static string RenderPage(AuthStartingSlots screen)
    {
        var lines = new List<string>();
        lines.AddRange(ScreenRouteMark.Lines(screen.Id));
        lines.Add("<script lang=\"ts\">");

        if (screen.QueryModule.Length > 0)
        {
            lines.Add("  import { createQuery } from \"@tanstack/svelte-query\";");
        }

        lines.Add("  import { AuthPage } from \"@litespec/ui-svelte\";");

        if (ScreenRouteRenderers.RouteParameters(screen.Route).Count > 0)
        {
            lines.Add("  import { page } from \"$app/state\";");
        }

        if (screen.QueryModule.Length > 0)
        {
            lines.Add($"  import {{ {screen.QueryOptions} }} from \"#lib/modules/{screen.QueryModule}/index.ts\";");
        }

        lines.Add($"  import {{ words }} from \"#lib/app/i18n/{screen.Locale}.ts\";");
        lines.Add("");
        lines.Add($"  const screen = words.screens[\"{screen.ScreenName}\"];");
        lines.Add("");

        if (screen.QueryModule.Length > 0)
        {
            lines.Add($"  const {screen.Result} = createQuery(() => {screen.QueryOptions}());");
            lines.Add("");
        }

        lines.Add("</script>");
        lines.Add("");
        lines.Add("<svelte:head>");
        lines.Add("  <title>{screen.title}</title>");
        lines.Add("  <meta name=\"robots\" content=\"noindex\" />");
        lines.Add("</svelte:head>");
        lines.Add("");
        lines.Add("<AuthPage");
        lines.Add("  title={screen.title}");

        if (screen.Details.Count > 0)
        {
            lines.Add("  details={[");
            lines.AddRange(DetailLines(screen));
            lines.Add("  ]}");
        }

        if (screen.Commands.Count > 0)
        {
            lines.Add("  commands={[");
            lines.AddRange(CommandLines(screen));
            lines.Add("  ]}");
        }

        if (screen.QueryModule.Length > 0)
        {
            lines.Add($"  state={{{screen.Result}.isPending ? \"loading\" : {screen.Result}.isError ? \"error\" : \"ready\"}}");
        }
        else
        {
            lines.Add("  state=\"ready\"");
        }

        lines.Add("  errorText={screen.failed}");

        if (screen.QueryModule.Length > 0)
        {
            lines.Add($"  onRetry={{() => void {screen.Result}.refetch()}}");
        }

        lines.Add("/>");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the starting load file of one authorization screen: the query prefetch through the parent cache, or an empty load with no query.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The load file text with LF line endings.</returns>
    internal static string RenderLoad(AuthStartingSlots screen)
    {
        if (screen.QueryModule.Length == 0)
        {
            return string.Join('\n', new List<string>
            {
                "import type { PageLoad } from \"./$types\";",
                "",
                "export const load: PageLoad = async () => {",
                "  return {};",
                "};",
            }) + "\n";
        }

        return string.Join('\n', new List<string>
        {
            "import { noop } from \"@tanstack/svelte-query\";",
            $"import {{ {screen.QueryOptions} }} from \"#lib/modules/{screen.QueryModule}/index.ts\";",
            "import type { PageLoad } from \"./$types\";",
            "",
            "export const load: PageLoad = async ({ parent }) => {",
            "  const { queryClient } = await parent();",
            $"  const options = {screen.QueryOptions}();",
            "  await queryClient.query({ queryKey: options.queryKey, queryFn: options.queryFn }).catch(noop);",
            "  return {};",
            "};",
        }) + "\n";
    }

    /// <summary>The detail field lines of one authorization screen.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The entry lines.</returns>
    static List<string> DetailLines(AuthStartingSlots screen)
    {
        var lines = new List<string>();

        foreach (var detail in screen.Details)
        {
            var label = $"screen.details.{detail.Field}";
            var value = screen.QueryModule.Length > 0
                ? $"{screen.Result}.data?.{detail.Field}"
                : "undefined";
            var kind = detail.As != "text" ? $", as: \"{detail.As}\"" : "";

            lines.Add($"    {{ key: \"{SyncNaming.EscapeLiteral(detail.Field)}\", label: {label}, value: {value}{kind} }},");
        }

        return lines;
    }

    /// <summary>The command lines of one authorization screen.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The entry lines.</returns>
    static List<string> CommandLines(AuthStartingSlots screen)
    {
        var lines = new List<string>();

        foreach (var command in screen.Commands)
        {
            lines.Add(command.Href is { Length: > 0 } href
                ? $"    {{ label: screen.commands.{command.Key}, href: {ScreenRouteRenderers.PageAddress(screen.Id, screen.Route, href)} }},"
                : $"    {{ label: screen.commands.{command.Key} }},");
        }

        return lines;
    }
}
