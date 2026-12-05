using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync.Screens;

/// <summary>
///     The resolved slot values of one list screen that the route renderer reads: the names
///     every generated import and dictionary key derives from, with the model lookups the
///     renderer would otherwise repeat, and the export command with the supplied inputs
///     that run it in place. A renderer stays pure string templating over this
///     record; every record lookup lives in <see cref="From" />.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal sealed record ListSlots(
    string Id,
    string ScreenName,
    string Route,
    string QueryModule,
    string QueryOptions,
    string RowType,
    string Mapper,
    string Aggregate,
    string Items,
    IReadOnlyList<ScreenSlotLookup.SlotQueryInput> Inputs,
    bool HasPrimary,
    string? PrimaryHref,
    IReadOnlyList<ScreenSlotLookup.SlotFilter> Filters,
    IReadOnlyList<ScreenSlotLookup.SlotFilter> MoreFilters,
    IReadOnlyList<ScreenSlotLookup.SlotColumn> Columns,
    IReadOnlyList<ScreenSlotLookup.SlotView> Views,
    string? RowHref,
    string RowKey,
    ListSlots.SlotListExport? Export,
    ListSlots.SlotListPrimary? PrimaryCommand = null)
{
    /// <summary>
    ///     One list export of a generated route: the command use case with the supplied inputs
    ///     that run it in place.
    /// </summary>
    /// <param name="Command">The query or command use case id the slot runs.</param>
    /// <param name="Module">The module the use case lives in.</param>
    /// <param name="Method">The helper name: the download helper of a query, the command helper of a command.</param>
    /// <param name="Inputs">The caller inputs of the use case, each supplied by an address parameter, a list filter value or a created key value.</param>
    /// <param name="Records">True when the export is a command that records something, so the list reads again after it; false for a query the reader only saves.</param>
    internal sealed record SlotListExport(
        string Command,
        string Module,
        string Method,
        IReadOnlyList<ScreenSlotLookup.SlotCommandInput> Inputs,
        bool Records);

    /// <summary>
    ///     One in-place list primary of a generated route: the command use case with the picked files
    ///     the reader chooses and the other supplied inputs that run it in place.
    /// </summary>
    /// <param name="Command">The command use case id the slot runs.</param>
    /// <param name="Module">The module the command lives in.</param>
    /// <param name="Method">The command helper name.</param>
    /// <param name="Inputs">The caller inputs besides the picked files, each supplied by an address parameter or a created key value.</param>
    /// <param name="FileInput">The required caller input the reader picks, of type file or a list whose items are of type file.</param>
    /// <param name="Accept">The comma-joined content types the picked files accept, or null when the input states none.</param>
    /// <param name="IsList">True when the picked input is a list of files the reader picks several of; false for one picked file.</param>
    internal sealed record SlotListPrimary(
        string Command,
        string Module,
        string Method,
        IReadOnlyList<ScreenSlotLookup.SlotCommandInput> Inputs,
        string FileInput,
        string? Accept,
        bool IsList = false);

    /// <summary>
    ///     Resolves the slot values of one list screen against the built model: the module and
    ///     helper names from the query use case, the caller inputs its filters read, the primary
    ///     target from the screens the screen leads to, the export command with the inputs its
    ///     filters, the route and the key supply, and the row address from the screen the
    ///     row opens. A filter naming a field the query takes no caller input for fails loudly,
    ///     since the route would read a value the query never receives, as does an export input
    ///     no filter, route parameter, key or query input supplies.
    /// </summary>
    /// <param name="screen">The screen record holding the page type slots.</param>
    /// <param name="model">The built project model holding the use cases and screens the slots name.</param>
    /// <returns>The resolved slot values the renderer reads.</returns>
    public static ListSlots From(Record screen, ProjectModel model)
    {
        var slots = ScreenSlotLookup.SlotsOf(screen);
        var query = ScreenSlotLookup.TextOf(slots, "query");
        var queryRecord = ScreenSlotLookup.QueryRecordOf(query, model);
        var (queryModule, queryOptions, rowType, mapper, _, aggregate, items) =
            ScreenSlotLookup.QueryNamesOf(query, queryRecord);
        var inputs = ScreenSlotLookup.QueryInputsOf(queryRecord);
        var filters = ScreenSlotLookup.FiltersOf(slots, "filters");
        var moreFilters = ScreenSlotLookup.FiltersOf(slots, "moreFilters");
        FailOnUnknownFilterField(screen, query, queryRecord, inputs, filters);
        FailOnUnknownFilterField(screen, query, queryRecord, inputs, moreFilters);
        var primary = ScreenSlotLookup.TextOf(slots, "primary");
        var primaryHref = ScreenSlotLookup.PrimaryHrefOf(screen, slots, model);
        var primaryCommand = PrimaryCommandOf(screen, model, primary, primaryHref);

        if (primary is not null && primaryHref is null && primaryCommand is null)
        {
            throw new InvalidOperationException(
                $"Screen '{screen.Id}' names command '{primary}' in slot 'primary', which runs nowhere in place and no screen it leads to offers.");
        }

        var rowTarget = ScreenSlotLookup.TextOf(slots, "rowOpens");
        var rowRoute = ScreenSlotLookup.RowOpensRouteOf(slots, model);
        string? rowHref = null;
        string rowKey = ScreenSlotLookup.RowKeyOf(queryRecord);

        if (rowTarget is not null)
        {
            if (rowRoute is null)
            {
                throw new InvalidOperationException(
                    $"Screen '{screen.Id}' names target '{rowTarget}' in slot 'rowOpens', which resolves to no routed screen.");
            }

            var rowAddress = ScreenSlotLookup.RowAddressOf(rowRoute, queryRecord);
            rowHref = rowAddress.Href;
            rowKey = rowAddress.Key;
        }

        var columns = ScreenSlotLookup.ColumnsOf(slots);
        ScreenSlotLookup.FailOnObjectInner(screen, "columns", columns.Select(static column => column.Field), ScreenSlotLookup.OutputsNodeOf(queryRecord));

        return new ListSlots(
            screen.Id,
            ScreenSlotLookup.NameOf(screen.Id),
            screen.Field(RecordFields.Route) ?? "",
            queryModule,
            queryOptions,
            rowType,
            mapper,
            aggregate,
            items,
            inputs,
            primary is not null,
            primaryHref,
            filters,
            moreFilters,
            columns,
            ViewsOf(slots),
            rowHref,
            rowKey,
            ExportOf(screen, model, slots, filters, moreFilters, inputs),
            primaryCommand);
    }

    /// <summary>Resolves the in-place primary command of one list screen: the module helper with the picked file and each other caller input supplied by a route parameter or a created key value, or null when the primary links to a screen or states none.</summary>
    /// <param name="screen">The screen record holding the page type slots.</param>
    /// <param name="model">The built project model holding the use cases the slots name.</param>
    /// <param name="primary">The primary command use case id the slot names, or null when the slot states none.</param>
    /// <param name="primaryHref">The link target route, or null when no screen the screen leads to offers the command.</param>
    /// <returns>The in-place primary command, or null.</returns>
    static SlotListPrimary? PrimaryCommandOf(
        Record screen,
        ProjectModel model,
        string? primary,
        string? primaryHref)
    {
        if (primary is not { Length: > 0 } || primaryHref is not null)
        {
            return null;
        }

        var commandRecord = ScreenSlotLookup.CommandRecordOf(primary, model);
        var route = screen.Field(RecordFields.Route) ?? "";

        if (ScreenSlotLookup.InPlaceFileCommandOf(
            commandRecord,
            new ScreenSlotLookup.CommandInputSources(ScreenRouteRenderers.RouteParameters(route), [], [], ScreenSlotLookup.SessionHeldOf(screen, model), [])) is not { } inPlace)
        {
            return null;
        }

        var (module, method) = ScreenSlotLookup.CommandOf(primary);

        return new SlotListPrimary(primary, module, method, inPlace.Inputs, inPlace.FileInput, inPlace.Accept, inPlace.IsList);
    }

    /// <summary>Resolves the export command of one list screen: the module helper with each caller input supplied by a route parameter, a filter value or a created key value.</summary>
    /// <param name="screen">The screen record holding the page type slots.</param>
    /// <param name="model">The built project model holding the use cases the slots name.</param>
    /// <param name="slots">The slots object holding the export command.</param>
    /// <param name="filters">The slot filters whose values supply the command inputs.</param>
    /// <param name="moreFilters">The further slot filters whose values supply the command inputs.</param>
    /// <param name="inputs">The caller inputs of the query, which the module helper supplies to the command as it does to the query.</param>
    /// <returns>The export command, or null when the screen states none.</returns>
    static SlotListExport? ExportOf(
        Record screen,
        ProjectModel model,
        System.Text.Json.JsonElement slots,
        IReadOnlyList<ScreenSlotLookup.SlotFilter> filters,
        IReadOnlyList<ScreenSlotLookup.SlotFilter> moreFilters,
        IReadOnlyList<ScreenSlotLookup.SlotQueryInput> inputs)
    {
        if (ScreenSlotLookup.TextOf(slots, "export") is not { Length: > 0 } export)
        {
            return null;
        }

        var commandRecord = ScreenSlotLookup.CommandRecordOf(export, model);
        var records = !string.Equals(commandRecord?.Field(RecordFields.Kind), "query", StringComparison.Ordinal);
        var (module, method) = records
            ? ScreenSlotLookup.CommandOf(export)
            : ScreenSlotLookup.DownloadOf(export);
        var route = screen.Field(RecordFields.Route) ?? "";
        var queryInputs = inputs.Select(input => input.Name).ToList();
        var filterNames = filters.Concat(moreFilters)
            .SelectMany<ScreenSlotLookup.SlotFilter, string>(filter => filter.ToKey is { } toKey ? [filter.Key, toKey] : [filter.Key])
            .ToList();
        var commandInputs = ScreenSlotLookup.CommandInputsOf(
            commandRecord,
            new ScreenSlotLookup.CommandInputSources(ScreenRouteRenderers.RouteParameters(route), filterNames, queryInputs, ScreenSlotLookup.SessionHeldOf(screen, model), []),
            screen.Id,
            export,
            "export");

        return new SlotListExport(export, module, method, commandInputs, records);
    }

    /// <summary>The named saved views of one list screen: one view per entry with the dictionary key of the view name.</summary>
    /// <param name="slots">The slots object holding the views array.</param>
    /// <returns>The views in slot order.</returns>
    static List<ScreenSlotLookup.SlotView> ViewsOf(System.Text.Json.JsonElement slots)
    {
        var views = new List<ScreenSlotLookup.SlotView>();

        if (slots.ValueKind != System.Text.Json.JsonValueKind.Object
            || !slots.TryGetProperty("views", out var listed)
            || listed.ValueKind != System.Text.Json.JsonValueKind.Array)
        {
            return views;
        }

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind == System.Text.Json.JsonValueKind.Object
                && ScreenSlotLookup.TextOf(entry, RecordFields.Name) is { Length: > 0 } name)
            {
                views.Add(new ScreenSlotLookup.SlotView(ScreenSlotLookup.ToCamel(Naming.Kebab(name))));
            }
            else if (entry.ValueKind == System.Text.Json.JsonValueKind.String
                && entry.GetString() is { Length: > 0 } plain)
            {
                views.Add(new ScreenSlotLookup.SlotView(ScreenSlotLookup.ToCamel(Naming.Kebab(plain))));
            }
        }

        return views;
    }

    /// <summary>Fails when a filter names a field the query takes no caller input for.</summary>
    /// <param name="screen">The screen record holding the page type slots.</param>
    /// <param name="query">The query use case id the slot names.</param>
    /// <param name="queryRecord">The query use case record, or null when the slot names none the model holds.</param>
    /// <param name="inputs">The caller inputs of the query.</param>
    /// <param name="filters">The slot filters to check.</param>
    static void FailOnUnknownFilterField(
        Record screen,
        string? query,
        Record? queryRecord,
        IReadOnlyList<ScreenSlotLookup.SlotQueryInput> inputs,
        IReadOnlyList<ScreenSlotLookup.SlotFilter> filters)
    {
        if (queryRecord is null)
        {
            return;
        }

        foreach (var filter in filters)
        {
            string[] fields = filter.ToKey is { } toKey ? [filter.Key, toKey] : [filter.Key];

            foreach (var field in fields)
            {
                if (!inputs.Any(input => string.Equals(input.Name, field, StringComparison.Ordinal)))
                {
                    throw new InvalidOperationException(
                        $"Screen '{screen.Id}' filters ListPage on '{field}', which query '{query}' takes no caller input for.");
                }
            }
        }
    }
}
