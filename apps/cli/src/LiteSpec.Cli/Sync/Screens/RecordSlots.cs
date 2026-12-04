using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync.Screens;

/// <summary>
///     The resolved slot values of one record screen that the route renderer reads: the names
///     the generated import and title derive from, the metric tiles with the inputs that fill
///     them, the commands with the link target or the supplied inputs that run them in place,
///     the exports with the inputs the download reads, the modes with the commands each mode
///     offers, the document field and the tab, section, line and aside regions with the model
///     lookups the renderer would otherwise repeat. A renderer stays pure string templating
///     over this record; every record lookup lives in <see cref="From" />.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal sealed record RecordSlots(
    string Id,
    string ScreenName,
    string Route,
    string QueryModule,
    string QueryOptions,
    string QueryMapper,
    string Aggregate,
    string TitleField,
    string? StateField,
    IReadOnlyList<RecordSlots.SlotRecordMetric> Metrics,
    IReadOnlyList<ScreenSlotLookup.SlotRecordCommand> Commands,
    IReadOnlyList<RecordSlots.SlotRecordExport> Exports,
    IReadOnlyList<ScreenSlotLookup.SlotRecordMode> Modes,
    string? DocumentField,
    IReadOnlyList<ScreenSlotLookup.SlotRecordTab> Tabs,
    IReadOnlyList<ScreenSlotLookup.SlotFieldGroup> Sections,
    IReadOnlyList<RecordSlots.SlotRecordLine> Lines,
    IReadOnlyList<ScreenSlotLookup.SlotFieldGroup> Aside,
    IReadOnlyDictionary<string, string> OutputTypes)
{
    /// <summary>One metric tile of a record route: the shared metric shape with the caller inputs that fill the query from the address and the loaded record.</summary>
    /// <param name="Metric">The metric tile with the module and helper names of its query.</param>
    /// <param name="Inputs">The caller inputs of the metric query, each supplied by an address parameter or a loaded record field.</param>
    internal sealed record SlotRecordMetric(
        ScreenSlotLookup.SlotMetric Metric,
        IReadOnlyList<ScreenSlotLookup.SlotCommandInput> Inputs);

    /// <summary>One file export of a record route: the download helper with the inputs it reads, which the reader saves through the browser.</summary>
    /// <param name="Query">The export query use case id the slot names.</param>
    /// <param name="Key">The camelCase use case name, which the dictionary keys carry.</param>
    /// <param name="Module">The module the query lives in.</param>
    /// <param name="Method">The download helper that fetches the file the query returns.</param>
    /// <param name="Inputs">The caller inputs of the export query, each supplied by an address parameter or a loaded record field.</param>
    internal sealed record SlotRecordExport(
        string Query,
        string Key,
        string Module,
        string Method,
        IReadOnlyList<ScreenSlotLookup.SlotCommandInput> Inputs);

    /// <summary>One collection field a record route shows as lines, with the row link of the screen an item opens.</summary>
    /// <param name="Field">The collection field as the use case spells it.</param>
    /// <param name="Columns">The line columns in slot order.</param>
    /// <param name="RowHref">The row address expression reading each row field, or null when the line opens no screen.</param>
    internal sealed record SlotRecordLine(
        string Field,
        IReadOnlyList<ScreenSlotLookup.SlotColumn> Columns,
        string? RowHref);

    /// <summary>
    ///     Resolves the slot values of one record screen against the built model: the module and
    ///     helper names from the detail query use case, the title and state fields from the slots,
    ///     the commands with their link target or supplied inputs, the modes with the commands
    ///     each offers, the document field, the tabs with their sections, the sections, lines and
    ///     aside, and the output types the field shapes derive from, with the aggregate the record
    ///     helper reads.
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
        var loadedFields = ScreenSlotLookup.LoadedFieldsOf(queryRecord);
        var sections = FieldGroupsOf(slots, "sections");
        var aside = FieldGroupsOf(slots, "aside");
        var metrics = RecordMetricsOf(screen, model, slots, routeParameters, loadedFields);
        var exports = RecordExportsOf(screen, model, slots, routeParameters, loadedFields);
        var lines = RecordLinesOf(screen, model, slots, queryRecord);
        ScreenSlotLookup.FailOnObjectInner(
            screen,
            "sections",
            sections.SelectMany(static group => group.Fields.Select(static field => field.Field))
                .Concat(aside.SelectMany(static group => group.Fields.Select(static field => field.Field)))
                .Concat(lines.SelectMany(static line => line.Columns.Select(static column => column.Field))),
            ScreenSlotLookup.OutputsNodeOf(queryRecord));

        return new RecordSlots(
            screen.Id,
            ScreenSlotLookup.NameOf(screen.Id),
            screen.Field(RecordFields.Route) ?? "",
            queryModule,
            queryOptions,
            recordMapper,
            aggregate,
            ScreenSlotLookup.TextOf(slots, "title") ?? (routeParameters.Count > 0 ? routeParameters[0] : ""),
            ScreenSlotLookup.TextOf(slots, "state"),
            metrics,
            RecordCommandsOf(screen, model, slots, routeParameters, queryInputs, loadedFields, "commands"),
            exports,
            RecordModesOf(screen, model, slots, routeParameters, queryInputs, loadedFields),
            ScreenSlotLookup.TextOf(slots, "document"),
            RecordTabsOf(slots),
            sections,
            lines,
            aside,
            ScreenSlotLookup.OutputTypesOf(queryRecord));
    }

    /// <summary>The record commands of one slot list: each command with its link target or its supplied inputs.</summary>
    /// <param name="screen">The screen record holding the leads-to screens.</param>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="slots">The slots object holding the commands array.</param>
    /// <param name="routeParameters">The screen route address parameters.</param>
    /// <param name="queryInputs">The caller inputs of the screen query, which the module helper supplies.</param>
    /// <param name="loadedFields">The top-level output fields of the loaded record, which supply the input of the same name.</param>
    /// <param name="key">The slots key holding the commands array.</param>
    /// <returns>The commands in slot order.</returns>
    static List<ScreenSlotLookup.SlotRecordCommand> RecordCommandsOf(
        Record screen,
        ProjectModel model,
        JsonElement slots,
        IReadOnlyList<string> routeParameters,
        IReadOnlyCollection<string> queryInputs,
        IReadOnlyCollection<string> loadedFields,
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
                commands.Add(ResolveCommand(screen, model, command, routeParameters, queryInputs, loadedFields, key));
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
    /// <param name="loadedFields">The top-level output fields of the loaded record, which supply the input of the same name.</param>
    /// <param name="region">The slots region the command fills, for the failure message.</param>
    /// <returns>The resolved command.</returns>
    static ScreenSlotLookup.SlotRecordCommand ResolveCommand(
        Record screen,
        ProjectModel model,
        string command,
        IReadOnlyList<string> routeParameters,
        IReadOnlyCollection<string> queryInputs,
        IReadOnlyCollection<string> loadedFields,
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
        var sources = new ScreenSlotLookup.CommandInputSources(routeParameters, [], queryInputs, ScreenSlotLookup.SessionHeldOf(screen, model), loadedFields);

        if (ScreenSlotLookup.InPlaceFileCommandOf(commandRecord, sources) is { } inPlace)
        {
            return new ScreenSlotLookup.SlotRecordCommand(command, key, module, method, null, inPlace.Inputs, inPlace.FileInput, inPlace.Accept, inPlace.IsList);
        }

        var inputs = ScreenSlotLookup.CommandInputsOf(commandRecord, sources, screen.Id, command, region);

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
    /// <param name="loadedFields">The top-level output fields of the loaded record, which supply the input of the same name.</param>
    /// <returns>The modes in slot order.</returns>
    static List<ScreenSlotLookup.SlotRecordMode> RecordModesOf(
        Record screen,
        ProjectModel model,
        JsonElement slots,
        IReadOnlyList<string> routeParameters,
        IReadOnlyCollection<string> queryInputs,
        IReadOnlyCollection<string> loadedFields)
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
                    commands.Add(ResolveCommand(screen, model, command, routeParameters, queryInputs, loadedFields, "modes"));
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

    /// <summary>The metric tiles of one record screen: one metric per entry with the helper names of its query and the inputs the address and the loaded record supply.</summary>
    /// <param name="screen">The screen record holding the slots, for the failure message.</param>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="slots">The slots object holding the metrics array.</param>
    /// <param name="routeParameters">The screen route address parameters supplying the metric inputs.</param>
    /// <param name="loadedFields">The top-level output fields of the loaded record, supplying the input of the same name.</param>
    /// <returns>The metrics in slot order.</returns>
    static List<SlotRecordMetric> RecordMetricsOf(
        Record screen,
        ProjectModel model,
        JsonElement slots,
        IReadOnlyList<string> routeParameters,
        IReadOnlyCollection<string> loadedFields)
    {
        var metrics = new List<SlotRecordMetric>();

        if (slots.ValueKind != JsonValueKind.Object
            || !slots.TryGetProperty("metrics", out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return metrics;
        }

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object
                || ScreenSlotLookup.TextOf(entry, "query") is not { Length: > 0 } query
                || ScreenSlotLookup.TextOf(entry, RecordFields.Field) is not { Length: > 0 } field)
            {
                continue;
            }

            var queryRecord = ScreenSlotLookup.QueryRecordOf(query, model);
            var (module, options, _, _, _, _, _) =
                ScreenSlotLookup.QueryNamesOf(query, queryRecord);
            var map = ScreenSlotLookup.InputMapOf(entry);

            metrics.Add(new SlotRecordMetric(
                new ScreenSlotLookup.SlotMetric(
                    module,
                    options,
                    field,
                    ScreenSlotLookup.LabelOf(entry),
                    ScreenSlotLookup.IsMoneyOutput(queryRecord, field),
                    ScreenSlotLookup.IsListField(queryRecord, field)),
                ScreenSlotLookup.CommandInputsOf(
                    queryRecord,
                    new ScreenSlotLookup.CommandInputSources(routeParameters, [], [], ScreenSlotLookup.SessionHeldOf(screen, model), loadedFields),
                    screen.Id,
                    query,
                    "metrics",
                    map)));
        }

        return metrics;
    }

    /// <summary>The file exports of one record screen: one export per offered query with the download helper and the inputs the address and the loaded record supply.</summary>
    /// <param name="screen">The screen record holding the slots, for the failure message.</param>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="slots">The slots object holding the exports array.</param>
    /// <param name="routeParameters">The screen route address parameters supplying the export inputs.</param>
    /// <param name="loadedFields">The top-level output fields of the loaded record, supplying the input of the same name.</param>
    /// <returns>The exports in slot order.</returns>
    static List<SlotRecordExport> RecordExportsOf(
        Record screen,
        ProjectModel model,
        JsonElement slots,
        IReadOnlyList<string> routeParameters,
        IReadOnlyCollection<string> loadedFields)
    {
        var exports = new List<SlotRecordExport>();

        if (slots.ValueKind != JsonValueKind.Object
            || !slots.TryGetProperty("exports", out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return exports;
        }

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.String
                || entry.GetString() is not { Length: > 0 } query)
            {
                continue;
            }

            var queryRecord = ScreenSlotLookup.QueryRecordOf(query, model);

            if (queryRecord is not null && !string.Equals(queryRecord.Field(RecordFields.Kind), "query", StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Screen '{screen.Id}' names '{query}' in slot 'exports', which is a {queryRecord.Field(RecordFields.Kind)} use case, not a query one; exports offer queries that each return one file of the record.");
            }

            var (module, method) = ScreenSlotLookup.DownloadOf(query);

            exports.Add(new SlotRecordExport(
                query,
                CommandKeyOf(query),
                module,
                method,
                ScreenSlotLookup.CommandInputsOf(
                    queryRecord,
                    new ScreenSlotLookup.CommandInputSources(routeParameters, [], [], ScreenSlotLookup.SessionHeldOf(screen, model), loadedFields),
                    screen.Id,
                    query,
                    "exports")));
        }

        return exports;
    }

    /// <summary>The collection fields one record shows as lines: every lines entry with its columns and the row link of the screen an item opens.</summary>
    /// <param name="screen">The screen record holding the page type slots, for the failure message.</param>
    /// <param name="model">The built project model holding the screens the entries open.</param>
    /// <param name="slots">The slots object holding the lines array.</param>
    /// <param name="query">The detail query use case record, or null when the slot names none the model holds.</param>
    /// <returns>The lines in slot order.</returns>
    static List<SlotRecordLine> RecordLinesOf(Record screen, ProjectModel model, JsonElement slots, Record? query)
    {
        var lines = new List<SlotRecordLine>();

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

                lines.Add(new SlotRecordLine(field, columns, RowHrefOf(screen, model, entry, query)));
            }
        }

        return lines;
    }

    /// <summary>The row link of one record line: the address of the screen an item opens, reading each route parameter from its mapped item field.</summary>
    /// <param name="screen">The screen record holding the page type slots, for the failure message.</param>
    /// <param name="model">The built project model holding the screens the entry opens.</param>
    /// <param name="entry">The line entry holding the row target screen.</param>
    /// <param name="query">The detail query use case record, or null when the slot names none the model holds.</param>
    /// <returns>The row address expression, or null when the line opens no screen.</returns>
    static string? RowHrefOf(Record screen, ProjectModel model, JsonElement entry, Record? query)
    {
        var target = ScreenSlotLookup.TextOf(entry, "rowOpens");

        if (target is null)
        {
            return null;
        }

        var route = ScreenSlotLookup.RowOpensRouteOf(entry, model);

        if (route is null)
        {
            throw new InvalidOperationException(
                $"Screen '{screen.Id}' names target '{target}' in slot 'lines.rowOpens', which resolves to no routed screen.");
        }

        return ScreenSlotLookup.RowAddressOf(route, query, "item", ScreenSlotLookup.RowInputsMapOf(entry)).Href;
    }
}
