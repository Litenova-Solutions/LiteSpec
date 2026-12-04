using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync.Screens;

/// <summary>
///     The resolved slot values of one home screen that the route renderer reads: the metrics,
///     work lists, summary chart and onboarding steps with the module and helper names from
///     the queries behind them. A renderer stays pure string templating over this record;
///     every record lookup lives in <see cref="From" />.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal sealed record HomeSlots(
    string Id,
    string ScreenName,
    string Route,
    IReadOnlyList<ScreenSlotLookup.SlotMetric> Metrics,
    IReadOnlyList<ScreenSlotLookup.SlotWorkList> WorkLists,
    ScreenSlotLookup.SlotChart? SummaryChart,
    IReadOnlyList<ScreenSlotLookup.SlotOnboardingStep> OnboardingSteps)
{
    /// <summary>
    ///     Resolves the slot values of one home screen against the built model: the module and
    ///     helper names from each metric, work list and chart query, and the row address from
    ///     the screen each work list opens.
    /// </summary>
    /// <param name="screen">The screen record holding the page type slots.</param>
    /// <param name="model">The built project model holding the use cases and screens the slots name.</param>
    /// <returns>The resolved slot values the renderer reads.</returns>
    public static HomeSlots From(Record screen, ProjectModel model)
    {
        var slots = ScreenSlotLookup.SlotsOf(screen);
        var routeParameters = ScreenRouteRenderers.RouteParameters(screen.Field(RecordFields.Route) ?? "");

        return new HomeSlots(
            screen.Id,
            ScreenSlotLookup.NameOf(screen.Id),
            screen.Field(RecordFields.Route) ?? "",
            MetricsOf(screen, slots, model, routeParameters),
            WorkListsOf(slots, model, screen),
            ChartOf(slots, model),
            OnboardingStepsOf(slots, model, screen));
    }

    /// <summary>The metric tiles of the slots: one metric per entry with the helper names of its query and the inputs the page address supplies.</summary>
    /// <param name="screen">The screen record holding the slots, for the failure message.</param>
    /// <param name="slots">The slots object holding the metrics array.</param>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="routeParameters">The screen route address parameters supplying the metric inputs.</param>
    /// <returns>The metrics in slot order.</returns>
    static List<ScreenSlotLookup.SlotMetric> MetricsOf(
        Record screen,
        JsonElement slots,
        ProjectModel model,
        IReadOnlyList<string> routeParameters)
    {
        var metrics = new List<ScreenSlotLookup.SlotMetric>();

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
                || ScreenSlotLookup.TextOf(entry, "field") is not { Length: > 0 } field)
            {
                continue;
            }

            var queryRecord = ScreenSlotLookup.QueryRecordOf(query, model);
            var (module, options, _, _, _, _, _) =
                ScreenSlotLookup.QueryNamesOf(query, queryRecord);
            var map = ScreenSlotLookup.InputMapOf(entry);

            metrics.Add(new ScreenSlotLookup.SlotMetric(
                module,
                options,
                field,
                ScreenSlotLookup.LabelOf(entry),
                ScreenSlotLookup.IsMoneyOutput(queryRecord, field),
                ScreenSlotLookup.IsListField(queryRecord, field),
                ScreenSlotLookup.CommandInputsOf(
                    queryRecord,
                    new ScreenSlotLookup.CommandInputSources(routeParameters, [], [], ScreenSlotLookup.SessionHeldOf(screen, model), []),
                    screen.Id,
                    query,
                    "metrics",
                    map)));
        }

        return metrics;
    }

    /// <summary>The work lists of the slots: one work list per entry with the list names of its query.</summary>
    /// <param name="slots">The slots object holding the work lists array.</param>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="screen">The screen record holding the work lists, for the failure message.</param>
    /// <returns>The work lists in slot order.</returns>
    static List<ScreenSlotLookup.SlotWorkList> WorkListsOf(JsonElement slots, ProjectModel model, Record screen)
    {
        var lists = new List<ScreenSlotLookup.SlotWorkList>();

        if (slots.ValueKind != JsonValueKind.Object
            || !slots.TryGetProperty("workLists", out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return lists;
        }

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object
                || ScreenSlotLookup.TextOf(entry, "title") is not { Length: > 0 } title
                || ScreenSlotLookup.TextOf(entry, "query") is not { Length: > 0 } query)
            {
                continue;
            }

            var queryRecord = ScreenSlotLookup.QueryRecordOf(query, model);
            var (module, options, rowType, mapper, _, _, items) =
                ScreenSlotLookup.QueryNamesOf(query, queryRecord);
            var rowTarget = ScreenSlotLookup.TextOf(entry, "rowOpens");
            var rowRoute = ScreenSlotLookup.RowOpensRouteOf(entry, model);

            if (rowTarget is null || rowRoute is null)
            {
                throw new InvalidOperationException(
                    $"Screen '{screen.Id}' names target '{rowTarget ?? ""}' in slot 'workLists.rowOpens', which resolves to no routed screen.");
            }

            var rowAddress = ScreenSlotLookup.RowAddressOf(rowRoute, queryRecord);

            lists.Add(new ScreenSlotLookup.SlotWorkList(
                Naming.Kebab(title),
                module,
                options,
                rowType,
                mapper,
                items,
                ScreenSlotLookup.ColumnsOf(entry),
                rowAddress.Href,
                rowAddress.Key));
        }

        return lists;
    }

    /// <summary>The summary chart of the slots, or null when the screen shows none.</summary>
    /// <param name="slots">The slots object holding the summary chart.</param>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <returns>The chart, or null.</returns>
    static ScreenSlotLookup.SlotChart? ChartOf(JsonElement slots, ProjectModel model)
    {
        if (slots.ValueKind != JsonValueKind.Object
            || !slots.TryGetProperty("summaryChart", out var chart)
            || chart.ValueKind != JsonValueKind.Object
            || ScreenSlotLookup.TextOf(chart, "query") is not { Length: > 0 } query)
        {
            return null;
        }

        var queryRecord = ScreenSlotLookup.QueryRecordOf(query, model);
        var series = SeriesOf(chart, queryRecord);
        var (module, options, _, _, _, _, items) =
            ScreenSlotLookup.QueryNamesOf(query, queryRecord);

        return new ScreenSlotLookup.SlotChart(
            module,
            options,
            items,
            ScreenSlotLookup.ChartCategoryOf(
                queryRecord,
                series.Select(entry => entry.Field).ToList()),
            series);
    }

    /// <summary>The series of one chart slot: one series per entry naming a field.</summary>
    /// <param name="chart">The chart slot object holding the series array.</param>
    /// <param name="query">The chart query record, which declares the series field types.</param>
    /// <returns>The series in slot order.</returns>
    static List<ScreenSlotLookup.SlotChartSeries> SeriesOf(JsonElement chart, Record? query)
    {
        var series = new List<ScreenSlotLookup.SlotChartSeries>();

        if (!chart.TryGetProperty("series", out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return series;
        }

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 } name)
            {
                series.Add(new ScreenSlotLookup.SlotChartSeries(name, null, ScreenSlotLookup.IsMoneyOutput(query, name)));
            }
            else if (entry.ValueKind == JsonValueKind.Object
                && ScreenSlotLookup.TextOf(entry, RecordFields.Field) is { Length: > 0 } field)
            {
                series.Add(new ScreenSlotLookup.SlotChartSeries(field, ScreenSlotLookup.LabelOf(entry), ScreenSlotLookup.IsMoneyOutput(query, field)));
            }
        }

        return series;
    }

    /// <summary>The onboarding steps of the slots: one step per entry naming the screen it opens.</summary>
    /// <param name="slots">The slots object holding the onboarding object.</param>
    /// <param name="model">The built project model holding the screen records.</param>
    /// <param name="screen">The screen record holding the onboarding steps, for the failure message.</param>
    /// <returns>The steps in slot order.</returns>
    static List<ScreenSlotLookup.SlotOnboardingStep> OnboardingStepsOf(JsonElement slots, ProjectModel model, Record screen)
    {
        var steps = new List<ScreenSlotLookup.SlotOnboardingStep>();

        if (slots.ValueKind != JsonValueKind.Object
            || !slots.TryGetProperty("onboarding", out var onboarding)
            || onboarding.ValueKind != JsonValueKind.Object
            || !onboarding.TryGetProperty("steps", out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return steps;
        }

        foreach (var entry in listed.EnumerateArray())
        {
            string? target = entry.ValueKind == JsonValueKind.String
                ? entry.GetString()
                : entry.ValueKind == JsonValueKind.Object
                    ? ScreenSlotLookup.TextOf(entry, "screen")
                    : null;

            if (target is not { Length: > 0 })
            {
                continue;
            }

            if (!model.ById.TryGetValue(target, out var record)
                || record.Field(RecordFields.Route) is not { Length: > 0 } route)
            {
                throw new InvalidOperationException(
                    $"Screen '{screen.Id}' names target '{target}' in slot 'onboarding.steps', which resolves to no routed screen.");
            }

            steps.Add(new ScreenSlotLookup.SlotOnboardingStep(
                ScreenSlotLookup.NameOf(target),
                route));
        }

        return steps;
    }
}
