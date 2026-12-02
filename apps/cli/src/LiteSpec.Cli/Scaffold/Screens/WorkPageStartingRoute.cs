using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Sync.Screens;
using LiteSpec.Model;

namespace LiteSpec.Cli.Scaffold.Screens;

/// <summary>
///     The WorkPage starting route: the page file and the load file of one decision
///     screen. The page reads its facts through the module entry point behind the
///     query, names each label through the dictionary, and passes one work region
///     per WorkPage prop: the context groups beside the decision modes.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class WorkPageStartingRoute
{
    /// <summary>
    ///     The resolved slot values of one decision screen that the starting route
    ///     reads: the names the generated import and dictionary key derive from,
    ///     with the model lookups the renderer would otherwise repeat. The renderer
    ///     stays pure string templating over this record; every record lookup lives
    ///     in <see cref="From" />.
    /// </summary>
    /// <param name="Id">The screen record id.</param>
    /// <param name="ScreenName">The screen name, which the dictionary keys carry.</param>
    /// <param name="Route">The screen route.</param>
    /// <param name="Locale">The locale the route reads its dictionary in.</param>
    /// <param name="QueryModule">The module the query options import from.</param>
    /// <param name="QueryOptions">The query options helper name.</param>
    /// <param name="Result">The query result name.</param>
    /// <param name="ContextGroups">The context groups in slot order.</param>
    /// <param name="Modes">The decision modes in slot order.</param>
    internal sealed record WorkStartingSlots(
        string Id,
        string ScreenName,
        string Route,
        string Locale,
        string QueryModule,
        string QueryOptions,
        string Result,
        IReadOnlyList<WorkStartingSlots.SlotContextGroup> ContextGroups,
        IReadOnlyList<WorkStartingSlots.SlotDecisionMode> Modes)
    {
        /// <summary>One context group: the authored title, or null to read it from the dictionary, with the query output fields it shows.</summary>
        /// <param name="Title">The authored group title, or null.</param>
        /// <param name="Fields">The query output fields, in slot order.</param>
        public sealed record SlotContextGroup(string? Title, IReadOnlyList<string> Fields);

        /// <summary>One decision mode: the dictionary key with the commands the mode offers.</summary>
        /// <param name="Key">The camelCase mode name, which the dictionary keys carry.</param>
        /// <param name="Commands">The offered commands in slot order.</param>
        public sealed record SlotDecisionMode(string Key, IReadOnlyList<SlotModeCommand> Commands);

        /// <summary>One command a decision mode offers: the dictionary key with the command target address.</summary>
        /// <param name="Key">The camelCase command name, which the dictionary keys carry.</param>
        /// <param name="Href">The command target address, or null when no screen the screen leads to offers the command.</param>
        public sealed record SlotModeCommand(string Key, string? Href);

        /// <summary>
        ///     Resolves the slot values of one decision screen against the built model:
        ///     the module and helper names from the query use case, the context field
        ///     names from the slots, and the mode command addresses from the screens
        ///     the screen leads to.
        /// </summary>
        /// <param name="screen">The screen record holding the page type slots.</param>
        /// <param name="model">The built project model holding the use cases and screens the slots name.</param>
        /// <returns>The resolved slot values the renderer reads.</returns>
        public static WorkStartingSlots From(Record screen, ProjectModel model)
        {
            var slots = ScreenSlotLookup.SlotsOf(screen);
            var query = ScreenSlotLookup.TextOf(slots, "query");
            var queryRecord = ScreenSlotLookup.QueryRecordOf(query, model);
            var (queryModule, queryOptions, _, _, _, aggregate, _) =
                ScreenSlotLookup.QueryNamesOf(query, queryRecord);

            return new WorkStartingSlots(
                screen.Id,
                ScreenSlotLookup.NameOf(screen.Id),
                screen.Field(RecordFields.Route) ?? "",
                ScreenSlotLookup.LocaleOf(screen, model),
                queryModule,
                queryOptions,
                ScreenSlotLookup.Camel(aggregate),
                ContextGroupsOf(slots),
                ModesOf(slots, screen, model));
        }

        /// <summary>The context groups of the slots: one group per titled object, with the plain fields in one untitled group first.</summary>
        /// <param name="slots">The slots object holding the context object.</param>
        /// <returns>The groups in slot order.</returns>
        static List<SlotContextGroup> ContextGroupsOf(JsonElement slots)
        {
            var groups = new List<SlotContextGroup>();

            if (slots.ValueKind != JsonValueKind.Object
                || !slots.TryGetProperty("context", out var context)
                || context.ValueKind != JsonValueKind.Object
                || !context.TryGetProperty("fields", out var listed)
                || listed.ValueKind != JsonValueKind.Array)
            {
                return groups;
            }

            var plain = new List<string>();

            foreach (var entry in listed.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 } name)
                {
                    plain.Add(name);
                }
                else if (entry.ValueKind == JsonValueKind.Object)
                {
                    var fields = new List<string>();

                    if (entry.TryGetProperty("fields", out var inner) && inner.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var field in inner.EnumerateArray())
                        {
                            if (field.ValueKind == JsonValueKind.String && field.GetString() is { Length: > 0 } fieldName)
                            {
                                fields.Add(fieldName);
                            }
                        }
                    }

                    if (fields.Count > 0)
                    {
                        groups.Add(new SlotContextGroup(ScreenSlotLookup.TextOf(entry, RecordFields.Title), fields));
                    }
                }
            }

            if (plain.Count > 0)
            {
                groups.Insert(0, new SlotContextGroup(null, plain));
            }

            return groups;
        }

        /// <summary>The decision modes of the slots: one mode per entry with the command addresses its offers resolve to.</summary>
        /// <param name="slots">The slots object holding the decision array.</param>
        /// <param name="screen">The screen record holding the leads-to screens.</param>
        /// <param name="model">The built project model holding the screen records.</param>
        /// <returns>The modes in slot order.</returns>
        static List<SlotDecisionMode> ModesOf(JsonElement slots, Record screen, ProjectModel model)
        {
            var modes = new List<SlotDecisionMode>();

            if (slots.ValueKind != JsonValueKind.Object
                || !slots.TryGetProperty("decision", out var listed)
                || listed.ValueKind != JsonValueKind.Array)
            {
                return modes;
            }

            foreach (var entry in listed.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object
                    || ScreenSlotLookup.TextOf(entry, RecordFields.Name) is not { Length: > 0 } name)
                {
                    continue;
                }

                var commands = new List<SlotModeCommand>();

                if (entry.TryGetProperty("offers", out var offers) && offers.ValueKind == JsonValueKind.Array)
                {
                    foreach (var offer in offers.EnumerateArray())
                    {
                        if (offer.ValueKind != JsonValueKind.String || offer.GetString() is not { Length: > 0 } command)
                        {
                            continue;
                        }

                        commands.Add(new SlotModeCommand(
                            CommandKeyOf(command),
                            ScreenSlotLookup.CommandHrefOf(screen, command, model)));
                    }
                }

                modes.Add(new SlotDecisionMode(ScreenSlotLookup.ToCamel(Naming.Kebab(name)), commands));
            }

            return modes;
        }

        /// <summary>The dictionary key of one offered command: the camelCase use case name.</summary>
        /// <param name="command">The command use case id.</param>
        /// <returns>The key the dictionary carries the command label under.</returns>
        static string CommandKeyOf(string command) =>
            Identifiers.TrySplit(command, out _, out _, out var name) && name.Length > 0
                ? ScreenSlotLookup.ToCamel(Naming.Kebab(name))
                : ScreenSlotLookup.ToCamel(Naming.Kebab(command));
    }

    /// <summary>Renders the starting page file of one decision screen.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The page file text with LF line endings.</returns>
    internal static string RenderPage(WorkStartingSlots screen)
    {
        if (screen.QueryModule.Length == 0)
        {
            throw new InvalidOperationException(
                $"Screen '{screen.Id}' fills WorkPage without a query use case in its slots.");
        }

        if (screen.Modes.Count == 0)
        {
            throw new InvalidOperationException(
                $"Screen '{screen.Id}' fills WorkPage without a decision mode in its slots.");
        }

        var parameters = ScreenRouteRenderers.RouteParameters(screen.Route);
        var lines = new List<string>();
        lines.AddRange(ScreenRouteMark.Lines(screen.Id));
        lines.Add("<script lang=\"ts\">");
        lines.Add("  import { createQuery } from \"@tanstack/svelte-query\";");
        lines.Add("  import { WorkPage } from \"@litespec/ui-svelte\";");

        if (parameters.Count > 0)
        {
            lines.Add("  import { page } from \"$app/state\";");
        }

        lines.Add($"  import {{ {screen.QueryOptions} }} from \"#lib/modules/{screen.QueryModule}/index.ts\";");
        lines.Add($"  import {{ words }} from \"#lib/app/i18n/{screen.Locale}.ts\";");
        lines.Add("  import type { PageProps } from \"./$types\";");
        lines.Add("");
        lines.Add($"  const screen = words.screens[\"{screen.ScreenName}\"];");
        lines.Add("");
        lines.Add("  let { data }: PageProps = $props();");
        lines.Add("");
        lines.Add($"  const {screen.Result} = createQuery(() => {screen.QueryOptions}({QueryInput(parameters)}));");
        lines.Add("</script>");
        lines.Add("");
        lines.Add("<svelte:head>");
        lines.Add("  <title>{screen.title}</title>");
        lines.Add("  <meta name=\"robots\" content=\"noindex\" />");
        lines.Add("</svelte:head>");
        lines.Add("");
        lines.Add("<WorkPage");
        lines.Add("  title={screen.title}");

        if (screen.ContextGroups.Count > 0)
        {
            lines.Add("  context={{");
            lines.Add("    title: screen.context.label,");
            lines.Add("    groups: [");

            foreach (var group in screen.ContextGroups)
            {
                var groupKey = group.Title is { Length: > 0 } title ? ScreenSlotLookup.ToCamel(Naming.Kebab(title)) : null;
                lines.Add("      {");
                lines.Add(groupKey is not null
                    ? $"        title: screen.context.{groupKey}.title,"
                    : "        title: screen.context.label,");
                lines.Add("        fields: [");

                foreach (var field in group.Fields)
                {
                    var fieldLabel = groupKey is not null ? $"screen.context.{groupKey}.{field}" : $"screen.context.{field}";
                    lines.Add($"          {{ key: \"{SyncNaming.EscapeLiteral(field)}\", label: {fieldLabel}, value: {screen.Result}.data?.{field} }},");
                }

                lines.Add("        ],");
                lines.Add("      },");
            }

            lines.Add("    ],");
            lines.Add("  }}");
        }

        lines.Add("  modes={[");

        foreach (var mode in screen.Modes)
        {
            lines.Add("    {");
            lines.Add($"      key: \"{SyncNaming.EscapeLiteral(mode.Key)}\",");
            lines.Add($"      label: screen.decision.{mode.Key}.label,");
            lines.Add($"      href: {ScreenRouteRenderers.PageAddress(screen.Id, screen.Route, screen.Route)},");
            lines.Add("      commands: [");

            foreach (var command in mode.Commands)
            {
                lines.Add(command.Href is { Length: > 0 } href
                    ? $"        {{ label: screen.decision.{mode.Key}.{command.Key}, href: {ScreenRouteRenderers.PageAddress(screen.Id, screen.Route, href)} }},"
                    : $"        {{ label: screen.decision.{mode.Key}.{command.Key} }},");
            }

            lines.Add("      ],");
            lines.Add("    },");
        }

        lines.Add("  ]}");
        lines.Add($"  state={{{screen.Result}.isPending ? \"loading\" : {screen.Result}.isError ? \"error\" : \"ready\"}}");
        lines.Add("  errorText={screen.failed}");
        lines.Add($"  onRetry={{() => void {screen.Result}.refetch()}}");
        lines.Add("/>");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the starting load file of one decision screen: the query prefetch through the parent cache.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The load file text with LF line endings.</returns>
    internal static string RenderLoad(WorkStartingSlots screen)
    {
        var parameters = ScreenRouteRenderers.RouteParameters(screen.Route);
        var lines = new List<string>
        {
            "import { noop } from \"@tanstack/svelte-query\";",
            $"import {{ {screen.QueryOptions} }} from \"#lib/modules/{screen.QueryModule}/index.ts\";",
            "import type { PageLoad } from \"./$types\";",
            "",
            "export const load: PageLoad = async ({ parent, params }) => {",
            "  const { queryClient } = await parent();",
        };

        foreach (var parameter in parameters)
        {
            lines.Add($"  const {parameter} = params.{parameter} ?? \"\";");
        }

        lines.Add($"  const options = {screen.QueryOptions}({LoadInput(parameters)});");
        lines.Add("  await queryClient.query({ queryKey: options.queryKey, queryFn: options.queryFn }).catch(noop);");
        lines.Add(parameters.Count > 0
            ? $"  return {{ {string.Join(", ", parameters)} }};"
            : "  return {};");
        lines.Add("};");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The query input of one decision screen: each address parameter read from the page data, keyed by input name.</summary>
    /// <param name="parameters">The screen route address parameters.</param>
    /// <returns>The input object expression, or empty when the route names no parameter.</returns>
    static string QueryInput(IReadOnlyList<string> parameters) =>
        parameters.Count == 0
            ? ""
            : "{ " + string.Join(", ", parameters.Select(parameter => $"{parameter}: data.{parameter}")) + " }";

    /// <summary>The load input of one decision screen: each address parameter read from the page params, keyed by input name.</summary>
    /// <param name="parameters">The screen route address parameters.</param>
    /// <returns>The input object expression, or empty when the route names no parameter.</returns>
    static string LoadInput(IReadOnlyList<string> parameters) =>
        parameters.Count == 0
            ? ""
            : "{ " + string.Join(", ", parameters) + " }";
}
