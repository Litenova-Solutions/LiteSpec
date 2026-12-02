using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync.Screens;

/// <summary>
///     The resolved slot values of one list screen that the route renderer reads: the names
///     every generated import and dictionary key derives from, with the model lookups the
///     renderer would otherwise repeat. A renderer stays pure string templating over this
///     record; every record lookup lives in <see cref="From" />.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal sealed record ListSlots(
    string Id,
    string ScreenName,
    string Route,
    string Locale,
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
    string RowKey)
{
    /// <summary>
    ///     Resolves the slot values of one list screen against the built model: the module and
    ///     helper names from the query use case, the caller inputs its filters read, the primary
    ///     target from the screens the screen leads to, the row address from the screen the row
    ///     opens, and the locale from the screen's entry point. A filter naming a field the query
    ///     takes no caller input for fails loudly, since the route would read a value the query
    ///     never receives.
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

        if (primary is not null && primaryHref is null)
        {
            throw new InvalidOperationException(
                $"Screen '{screen.Id}' names command '{primary}' in slot 'primary', which no screen it leads to offers.");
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

        return new ListSlots(
            screen.Id,
            ScreenSlotLookup.NameOf(screen.Id),
            screen.Field(RecordFields.Route) ?? "",
            ScreenSlotLookup.LocaleOf(screen, model),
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
            ScreenSlotLookup.ColumnsOf(slots),
            ViewsOf(slots),
            rowHref,
            rowKey);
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
