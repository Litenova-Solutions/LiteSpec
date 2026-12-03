using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync.Screens;

/// <summary>
///     The resolved slot values of one record screen that the route renderer reads: the names
///     the generated import and title derive from, the commands with the link target or the
///     supplied inputs that run them in place, the modes with the commands each mode offers,
///     the document field and the tab, section, line and aside regions with the model lookups
///     the renderer would otherwise repeat. A renderer stays pure string templating over this
///     record; every record lookup lives in <see cref="From" />.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal sealed record RecordSlots(
    string Id,
    string ScreenName,
    string Route,
    string Locale,
    string QueryModule,
    string QueryOptions,
    string QueryMapper,
    string Aggregate,
    string TitleField,
    string? StateField,
    IReadOnlyList<ScreenSlotLookup.SlotRecordCommand> Commands,
    IReadOnlyList<ScreenSlotLookup.SlotRecordMode> Modes,
    string? DocumentField,
    IReadOnlyList<ScreenSlotLookup.SlotRecordTab> Tabs,
    IReadOnlyList<ScreenSlotLookup.SlotFieldGroup> Sections,
    IReadOnlyList<ScreenSlotLookup.SlotLines> Lines,
    IReadOnlyList<ScreenSlotLookup.SlotFieldGroup> Aside,
    IReadOnlyDictionary<string, string> OutputTypes)
{
    /// <summary>
    ///     Resolves the slot values of one record screen against the built model: the module and
    ///     helper names from the detail query use case, the title and state fields from the slots,
    ///     the commands with their link target or supplied inputs, the modes with the commands
    ///     each offers, the document field, the tabs with their sections, the sections, lines and
    ///     aside, and the output types the field shapes derive from, with the aggregate the record
    ///     helper reads and the locale from the screen's entry point.
    /// </summary>
    /// <param name="screen">The screen record holding the page type slots.</param>
    /// <param name="model">The built project model holding the use cases and screens the slots name.</param>
    /// <returns>The resolved slot values the renderer reads.</returns>
    public static RecordSlots From(Record screen, ProjectModel model)
    {
        var slots = ScreenSlotLookup.SlotsOf(screen);
        var query = ScreenSlotLookup.TextOf(slots, "query");
        var queryRecord = ScreenSlotLookup.QueryRecordOf(query, model);
        var (queryModule, queryOptions, _, _, recordMapper, aggregate, _) =
            ScreenSlotLookup.QueryNamesOf(query, queryRecord);
        var routeParameters = ScreenRouteRenderers.RouteParameters(screen.Field(RecordFields.Route) ?? "");
        var queryInputs = ScreenSlotLookup.QueryInputsOf(queryRecord).Select(static input => input.Name).ToList();

        return new RecordSlots(
            screen.Id,
            ScreenSlotLookup.NameOf(screen.Id),
            screen.Field(RecordFields.Route) ?? "",
            ScreenSlotLookup.LocaleOf(screen, model),
            queryModule,
            queryOptions,
            recordMapper,
            aggregate,
            ScreenSlotLookup.TextOf(slots, "title") ?? (routeParameters.Count > 0 ? routeParameters[0] : ""),
            ScreenSlotLookup.TextOf(slots, "state"),
            RecordCommandsOf(screen, model, slots, routeParameters, queryInputs, "commands"),
            RecordModesOf(screen, model, slots, routeParameters, queryInputs),
            ScreenSlotLookup.TextOf(slots, "document"),
            RecordTabsOf(slots),
            FieldGroupsOf(slots, "sections"),
            RecordLinesOf(screen, slots),
            FieldGroupsOf(slots, "aside"),
            OutputTypesOf(queryRecord));
    }

    /// <summary>The record commands of one slot list: each command with its link target or its supplied inputs.</summary>
    /// <param name="screen">The screen record holding the leads-to screens.</param>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="slots">The slots object holding the commands array.</param>
    /// <param name="routeParameters">The screen route address parameters.</param>
    /// <param name="queryInputs">The caller inputs of the screen query, which the module helper supplies.</param>
    /// <param name="key">The slots key holding the commands array.</param>
    /// <returns>The commands in slot order.</returns>
    static List<ScreenSlotLookup.SlotRecordCommand> RecordCommandsOf(
        Record screen,
        ProjectModel model,
        JsonElement slots,
        IReadOnlyList<string> routeParameters,
        IReadOnlyCollection<string> queryInputs,
        string key)
    {
        var commands = new List<ScreenSlotLookup.SlotRecordCommand>();

        if (slots.ValueKind != JsonValueKind.Object
            || !slots.TryGetProperty(key, out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return commands;
        }

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.String
                && entry.GetString() is { Length: > 0 } command)
            {
                commands.Add(ResolveCommand(screen, model, command, routeParameters, queryInputs, key));
            }
        }

        return commands;
    }

    /// <summary>Resolves one record command: a link through the page address to the first leads-to screen that offers it, otherwise an in-place run with the supplied inputs.</summary>
    /// <param name="screen">The screen record holding the leads-to screens.</param>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="command">The command use case id the slot runs.</param>
    /// <param name="routeParameters">The screen route address parameters supplying the command inputs.</param>
    /// <param name="queryInputs">The caller inputs of the screen query, which the module helper supplies.</param>
    /// <param name="region">The slots region the command fills, for the failure message.</param>
    /// <returns>The resolved command.</returns>
    static ScreenSlotLookup.SlotRecordCommand ResolveCommand(
        Record screen,
        ProjectModel model,
        string command,
        IReadOnlyList<string> routeParameters,
        IReadOnlyCollection<string> queryInputs,
        string region)
    {
        var (module, method) = ScreenSlotLookup.CommandOf(command);
        var key = CommandKeyOf(command);
        var href = ScreenSlotLookup.CommandHrefOf(screen, command, model);

        if (href is not null)
        {
            return new ScreenSlotLookup.SlotRecordCommand(command, key, module, method, href, []);
        }

        var commandRecord = ScreenSlotLookup.CommandRecordOf(command, model);
        var inputs = ScreenSlotLookup.CommandInputsOf(commandRecord, routeParameters, [], queryInputs, screen.Id, command, region);

        return new ScreenSlotLookup.SlotRecordCommand(command, key, module, method, null, inputs);
    }

    /// <summary>The dictionary key of one record command: the camelCase use case name.</summary>
    /// <param name="command">The command use case id the slot runs.</param>
    /// <returns>The command key.</returns>
    static string CommandKeyOf(string command)
    {
        if (Identifiers.TrySplit(command, out _, out _, out var name) && name.Length > 0)
        {
            return ScreenSlotLookup.Camel(Naming.Pascal(name));
        }

        return "command";
    }

    /// <summary>The named modes of one record screen: one entry per mode with the commands the mode offers.</summary>
    /// <param name="screen">The screen record holding the leads-to screens.</param>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="slots">The slots object holding the modes array.</param>
    /// <param name="routeParameters">The screen route address parameters supplying the command inputs.</param>
    /// <param name="queryInputs">The caller inputs of the screen query, which the module helper supplies.</param>
    /// <returns>The modes in slot order.</returns>
    static List<ScreenSlotLookup.SlotRecordMode> RecordModesOf(
        Record screen,
        ProjectModel model,
        JsonElement slots,
        IReadOnlyList<string> routeParameters,
        IReadOnlyCollection<string> queryInputs)
    {
        var modes = new List<ScreenSlotLookup.SlotRecordMode>();

        if (slots.ValueKind != JsonValueKind.Object
            || !slots.TryGetProperty("modes", out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return modes;
        }

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object
                || ScreenSlotLookup.TextOf(entry, RecordFields.Name) is not { Length: > 0 } name
                || !entry.TryGetProperty(RecordFields.Offers, out var offers)
                || offers.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            var commands = new List<ScreenSlotLookup.SlotRecordCommand>();

            foreach (var offer in offers.EnumerateArray())
            {
                if (offer.ValueKind == JsonValueKind.String
                    && offer.GetString() is { Length: > 0 } command)
                {
                    commands.Add(ResolveCommand(screen, model, command, routeParameters, queryInputs, "modes"));
                }
            }

            modes.Add(new ScreenSlotLookup.SlotRecordMode(name, ScreenSlotLookup.LabelOf(entry), commands));
        }

        return modes;
    }

    /// <summary>The named tabs of one record screen: one entry per tab with the field groups the tab shows.</summary>
    /// <param name="slots">The slots object holding the tabs array.</param>
    /// <returns>The tabs in slot order.</returns>
    static List<ScreenSlotLookup.SlotRecordTab> RecordTabsOf(JsonElement slots)
    {
        var tabs = new List<ScreenSlotLookup.SlotRecordTab>();

        if (slots.ValueKind != JsonValueKind.Object
            || !slots.TryGetProperty("tabs", out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return tabs;
        }

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object
                || ScreenSlotLookup.TextOf(entry, RecordFields.Name) is not { Length: > 0 } name)
            {
                continue;
            }

            tabs.Add(new ScreenSlotLookup.SlotRecordTab(name, ScreenSlotLookup.LabelOf(entry), FieldGroupsOf(entry, "sections")));
        }

        return tabs;
    }

    /// <summary>The field groups of one section list: the authored title with the output fields it shows.</summary>
    /// <param name="node">The slots object or tab entry holding the sections array.</param>
    /// <param name="key">The key holding the sections array.</param>
    /// <returns>The sections in slot order.</returns>
    static List<ScreenSlotLookup.SlotFieldGroup> FieldGroupsOf(JsonElement node, string key)
    {
        var sections = new List<ScreenSlotLookup.SlotFieldGroup>();

        if (node.ValueKind != JsonValueKind.Object
            || !node.TryGetProperty(key, out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return sections;
        }

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object
                || ScreenSlotLookup.TextOf(entry, RecordFields.Title) is not { Length: > 0 } title
                || !entry.TryGetProperty(RecordFields.Fields, out var fields)
                || fields.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            sections.Add(new ScreenSlotLookup.SlotFieldGroup(title, ScreenSlotLookup.FieldsOf(entry)));
        }

        return sections;
    }

    /// <summary>The collection fields one record shows as lines: every lines entry with its columns.</summary>
    /// <param name="screen">The screen record holding the page type slots, for the failure message.</param>
    /// <param name="slots">The slots object holding the lines array.</param>
    /// <returns>The lines in slot order.</returns>
    static List<ScreenSlotLookup.SlotLines> RecordLinesOf(Record screen, JsonElement slots)
    {
        var lines = new List<ScreenSlotLookup.SlotLines>();

        if (slots.ValueKind != JsonValueKind.Object
            || !slots.TryGetProperty("lines", out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return lines;
        }

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.Object
                && ScreenSlotLookup.TextOf(entry, RecordFields.Field) is { Length: > 0 } field)
            {
                var columns = ScreenSlotLookup.ColumnsOf(entry);

                foreach (var column in columns)
                {
                    if (ScreenSlotLookup.IsCell(column.As))
                    {
                        throw new InvalidOperationException(
                            $"Screen '{screen.Id}' fills RecordPage with cell component '{ScreenSlotLookup.CellName(column.As)}' in slot 'lines', which the generated route cannot type; show the field in a section field group instead.");
                    }
                }

                lines.Add(new ScreenSlotLookup.SlotLines(field, columns));
            }
        }

        return lines;
    }

    /// <summary>The output types of one detail query: each output field name with its declared type.</summary>
    /// <param name="query">The query use case record, or null when the slot names none the model holds.</param>
    /// <returns>The field types by field name.</returns>
    static Dictionary<string, string> OutputTypesOf(Record? query)
    {
        var types = new Dictionary<string, string>(StringComparer.Ordinal);

        if (query?.Raw.ValueKind == JsonValueKind.Object
            && query.Raw.TryGetProperty(RecordFields.Outputs, out var outputs))
        {
            CollectOutputTypes(outputs, types);
        }

        return types;
    }

    /// <summary>Collects the output field types of a use case record node: every entry holding both a name and a type.</summary>
    /// <param name="node">The record node to search.</param>
    /// <param name="types">The field types by field name.</param>
    static void CollectOutputTypes(JsonElement node, Dictionary<string, string> types)
    {
        if (node.ValueKind == JsonValueKind.Object)
        {
            if (ScreenSlotLookup.TextOf(node, RecordFields.Name) is { Length: > 0 } name
                && ScreenSlotLookup.TextOf(node, RecordFields.Type) is { Length: > 0 } type
                && !types.ContainsKey(name))
            {
                types[name] = type;
            }

            foreach (var property in node.EnumerateObject())
            {
                CollectOutputTypes(property.Value, types);
            }
        }
        else if (node.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in node.EnumerateArray())
            {
                CollectOutputTypes(entry, types);
            }
        }
    }
}
