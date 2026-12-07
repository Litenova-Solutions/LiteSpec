using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Sync.Screens;
using LiteSpec.Model;

namespace LiteSpec.Cli.Scaffold.Screens;

/// <summary>
///     The ReportPage starting route: the page file and the load file of one report
///     screen. The page reads its rows through the module entry point behind the
///     query, names each label through the dictionary, and passes one report region
///     per ReportPage prop: the period bounds, the metric row, the body table with
///     its drill target, the chart and the export action.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ReportPageStartingRoute
{
    /// <summary>
    ///     The resolved slot values of one report screen that the starting route
    ///     reads: the names the generated import and dictionary key derive from,
    ///     with the model lookups the renderer would otherwise repeat. The renderer
    ///     stays pure string templating over this record; every record lookup lives
    ///     in <see cref="From" />.
    /// </summary>
    /// <param name="Id">The screen record id.</param>
    /// <param name="ScreenName">The screen name, which the dictionary keys carry.</param>
    /// <param name="Route">The screen route.</param>
    /// <param name="QueryModule">The module the body query lives in.</param>
    /// <param name="QueryOptions">The body query options helper name.</param>
    /// <param name="Result">The body query result name.</param>
    /// <param name="Items">The PascalCase collection field of the body query result.</param>
    /// <param name="RowKey">The stable row key field.</param>
    /// <param name="Period">The period bounds in slot order.</param>
    /// <param name="Metrics">The metric tiles in slot order.</param>
    /// <param name="Body">The body columns in slot order.</param>
    /// <param name="Chart">The chart, or null when the screen draws none.</param>
    /// <param name="DrillHref">The row address expression, or null when no row opens another screen.</param>
    /// <param name="Export">The export command use case id, or null when the screen states none.</param>
    /// <param name="ExportHref">The export target address, or null when no screen offers the export command.</param>
    /// <param name="Queries">The distinct queries the page and its metrics and chart read, in first-use order.</param>
    internal sealed record ReportStartingSlots(
        string Id,
        string ScreenName,
        string Route,
        string QueryModule,
        string QueryOptions,
        string Result,
        string Items,
        string RowKey,
        IReadOnlyList<ScreenSlotLookup.SlotFilter> Period,
        IReadOnlyList<ScreenSlotLookup.SlotMetric> Metrics,
        IReadOnlyList<ScreenSlotLookup.SlotColumn> Body,
        ScreenSlotLookup.SlotChart? Chart,
        string? DrillHref,
        string? Export,
        string? ExportHref,
        IReadOnlyList<ReportStartingSlots.SlotQuery> Queries)
    {
        /// <summary>One distinct query the report reads: the module and helper names with the query base.</summary>
        /// <param name="Module">The module the query lives in.</param>
        /// <param name="Options">The query options helper name.</param>
        /// <param name="Base">The query base name, which the result name derives from.</param>
        public sealed record SlotQuery(string Module, string Options, string Base);

        /// <summary>
        ///     Resolves the slot values of one report screen against the built model:
        ///     the module and helper names from the body, metric and chart queries,
        ///     the body columns from the slots, and the drill and export addresses
        ///     from the screens the screen leads to.
        /// </summary>
        /// <param name="screen">The screen record holding the page type slots.</param>
        /// <param name="model">The built project model holding the use cases and screens the slots name.</param>
        /// <returns>The resolved slot values the renderer reads.</returns>
        public static ReportStartingSlots From(Record screen, ProjectModel model)
        {
            var slots = ScreenSlotLookup.SlotsOf(screen);
            var query = ScreenSlotLookup.TextOf(slots, "query");
            var queryRecord = ScreenSlotLookup.QueryRecordOf(query, model);
            var (queryModule, queryOptions, _, _, _, aggregate, items) =
                ScreenSlotLookup.QueryNamesOf(query, queryRecord);
            var metrics = MetricsOf(slots, model);
            var chart = ChartOf(slots, model);
            var queries = QueriesOf(queryModule, queryOptions, metrics, chart);

            var export = ScreenSlotLookup.TextOf(slots, "export");

            return new ReportStartingSlots(
                screen.Id,
                ScreenSlotLookup.NameOf(screen.Id),
                screen.Field(RecordFields.Route) ?? "",
                queryModule,
                queryOptions,
                ScreenSlotLookup.Camel(QueryBase(queryOptions, aggregate)),
                items,
                ScreenSlotLookup.RowKeyOf(queryRecord),
                ScreenSlotLookup.FiltersOf(slots, "period"),
                metrics,
                BodyOf(slots),
                chart,
                DrillHrefOf(slots, screen, model, queryRecord),
                export,
                export is { Length: > 0 } command ? ScreenSlotLookup.CommandHrefOf(screen, command, model) : null,
                queries);
        }

        /// <summary>The metric tiles of the slots: one metric per entry with the helper names of its query.</summary>
        /// <param name="slots">The slots object holding the metrics array.</param>
        /// <param name="model">The built project model holding the use case records.</param>
        /// <returns>The metrics in slot order.</returns>
        static List<ScreenSlotLookup.SlotMetric> MetricsOf(JsonElement slots, ProjectModel model)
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

                metrics.Add(new ScreenSlotLookup.SlotMetric(
                    module,
                    options,
                    field,
                    ScreenSlotLookup.LabelOf(entry),
                    ScreenSlotLookup.IsMoneyOutput(queryRecord, field)));
            }

            return metrics;
        }

        /// <summary>The body columns of the slots: a plain name reads as text, an entry carries its field, kind and label.</summary>
        /// <param name="slots">The slots object holding the body array.</param>
        /// <returns>The columns in slot order.</returns>
        static List<ScreenSlotLookup.SlotColumn> BodyOf(JsonElement slots)
        {
            var columns = new List<ScreenSlotLookup.SlotColumn>();

            if (slots.ValueKind != JsonValueKind.Object
                || !slots.TryGetProperty("body", out var listed)
                || listed.ValueKind != JsonValueKind.Array)
            {
                return columns;
            }

            foreach (var entry in listed.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 } name)
                {
                    columns.Add(new ScreenSlotLookup.SlotColumn(name, "text", null));
                }
                else if (entry.ValueKind == JsonValueKind.Object
                    && ScreenSlotLookup.TextOf(entry, RecordFields.Field) is { Length: > 0 } field)
                {
                    var kind = ScreenSlotLookup.TextOf(entry, "as") is { Length: > 0 } named ? named : "text";

                    columns.Add(new ScreenSlotLookup.SlotColumn(field, kind, ScreenSlotLookup.LabelOf(entry)));
                }
            }

            return columns;
        }

        /// <summary>The chart of the slots, or null when the screen draws none.</summary>
        /// <param name="slots">The slots object holding the chart.</param>
        /// <param name="model">The built project model holding the use case records.</param>
        /// <returns>The chart, or null.</returns>
        static ScreenSlotLookup.SlotChart? ChartOf(JsonElement slots, ProjectModel model)
        {
            if (slots.ValueKind != JsonValueKind.Object
                || !slots.TryGetProperty("chart", out var chart)
                || chart.ValueKind != JsonValueKind.Object
                || ScreenSlotLookup.TextOf(chart, "query") is not { Length: > 0 } query)
            {
                return null;
            }

            var queryRecord = ScreenSlotLookup.QueryRecordOf(query, model);
            var series = new List<ScreenSlotLookup.SlotChartSeries>();

            if (chart.TryGetProperty("series", out var listed) && listed.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in listed.EnumerateArray())
                {
                    if (entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 } name)
                    {
                        series.Add(new ScreenSlotLookup.SlotChartSeries(name, null, ScreenSlotLookup.IsMoneyOutput(queryRecord, name)));
                    }
                    else if (entry.ValueKind == JsonValueKind.Object
                        && ScreenSlotLookup.TextOf(entry, RecordFields.Field) is { Length: > 0 } field)
                    {
                        series.Add(new ScreenSlotLookup.SlotChartSeries(field, ScreenSlotLookup.LabelOf(entry), ScreenSlotLookup.IsMoneyOutput(queryRecord, field)));
                    }
                }
            }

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

        /// <summary>The row address of the report: the drill target route with each parameter reading its row field.</summary>
        /// <param name="slots">The slots object holding the drill target screen.</param>
        /// <param name="screen">The screen record holding the slots.</param>
        /// <param name="model">The built project model holding the screen records.</param>
        /// <param name="query">The body query use case record, or null.</param>
        /// <returns>The address expression, or null when the slot names no drill target.</returns>
        static string? DrillHrefOf(JsonElement slots, Record screen, ProjectModel model, Record? query)
        {
            if (ScreenSlotLookup.TextOf(slots, "drill") is not { Length: > 0 } target)
            {
                return null;
            }

            if (!model.ById.TryGetValue(target, out var record)
                || record.Field(RecordFields.Route) is not { Length: > 0 } route)
            {
                throw new InvalidOperationException(
                    $"Screen '{screen.Id}' names target '{target}' in slot 'drill', which resolves to no routed screen.");
            }

            return ScreenSlotLookup.RowAddressOf(route, query).Href;
        }

        /// <summary>The distinct queries the report reads in first-use order: the body query, then each metric query, then the chart query.</summary>
        /// <param name="module">The body query module.</param>
        /// <param name="options">The body query options helper.</param>
        /// <param name="metrics">The slot metrics.</param>
        /// <param name="chart">The slot chart, or null.</param>
        /// <returns>The queries with their module, options and base names.</returns>
        static List<SlotQuery> QueriesOf(
            string module,
            string options,
            IReadOnlyList<ScreenSlotLookup.SlotMetric> metrics,
            ScreenSlotLookup.SlotChart? chart)
        {
            var queries = new List<SlotQuery>();

            void Add(string queryModule, string queryOptions)
            {
                if (queries.All(candidate => candidate.Options != queryOptions))
                {
                    queries.Add(new SlotQuery(queryModule, queryOptions, QueryBase(queryOptions, "")));
                }
            }

            Add(module, options);

            foreach (var metric in metrics)
            {
                Add(metric.QueryModule, metric.QueryOptions);
            }

            if (chart is not null)
            {
                Add(chart.QueryModule, chart.QueryOptions);
            }

            return queries;
        }

        /// <summary>The query base name behind query options: the options name without its QueryOptions suffix, or the aggregate.</summary>
        /// <param name="options">The query options helper name.</param>
        /// <param name="aggregate">The PascalCase aggregate name.</param>
        /// <returns>The base name.</returns>
        static string QueryBase(string options, string aggregate) =>
            options.EndsWith("QueryOptions", StringComparison.Ordinal)
                ? options.Substring(0, options.Length - "QueryOptions".Length)
                : aggregate;
    }

    /// <summary>Renders the starting page file of one report screen.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The page file text with LF line endings.</returns>
    internal static string RenderPage(ReportStartingSlots screen)
    {
        if (screen.QueryModule.Length == 0)
        {
            throw new InvalidOperationException(
                $"Screen '{screen.Id}' fills ReportPage without a query use case in its slots.");
        }

        if (screen.Body.Count == 0)
        {
            throw new InvalidOperationException(
                $"Screen '{screen.Id}' fills ReportPage without a body column in its slots.");
        }

        var parameters = ScreenRouteRenderers.RouteParameters(screen.Route);
        var lines = new List<string>();
        lines.AddRange(ScreenRouteMark.Lines(screen.Id));
        lines.Add("<script lang=\"ts\">");
        lines.Add("  import { createQuery } from \"@tanstack/svelte-query\";");
        lines.Add("  import { ReportPage } from \"@litespec/ui-svelte\";");

        if (parameters.Count > 0)
        {
            lines.Add("  import { page } from \"$app/state\";");
        }

        foreach (var group in screen.Queries.GroupBy(query => query.Module).OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            lines.Add("  import {");

            foreach (var query in group.OrderBy(query => query.Options, StringComparer.Ordinal))
            {
                lines.Add($"    {query.Options},");
            }

            lines.Add($"  }} from \"#lib/modules/{group.Key}/index.ts\";");
        }

        lines.Add("  import { readerWords } from \"#lib/app/i18n/reader-words.svelte.ts\";");
        lines.Add("");
        lines.Add("  const words = readerWords();");
        lines.Add($"  const screen = $derived(words.current.screens[\"{screen.ScreenName}\"]);");
        lines.Add("");

        foreach (var key in ValueKeys(screen))
        {
            lines.Add($"  let {key}Filter = $state<string | null>(null);");
        }

        if (ValueKeys(screen).Count > 0)
        {
            lines.Add("");
        }

        foreach (var query in screen.Queries)
        {
            lines.Add($"  const {ResultVar(query.Base)} = createQuery(() => {query.Options}());");
        }

        if (screen.Chart is not null)
        {
            lines.Add($"  const chartRows = $derived({ResultVar(QueryBaseOf(screen.Chart.QueryOptions))}.data?.{Camel(screen.Chart.Items)} ?? []);");
        }

        lines.Add("</script>");
        lines.Add("");
        lines.Add("<svelte:head>");
        lines.Add("  <title>{screen.title}</title>");
        lines.Add("  <meta name=\"robots\" content=\"noindex\" />");
        lines.Add("</svelte:head>");
        lines.Add("");
        lines.Add("<ReportPage");
        lines.Add("  title={screen.title}");

        if (screen.Period.Count > 0)
        {
            lines.Add("  period={[");
            lines.AddRange(PeriodLines(screen));
            lines.Add("  ]}");
        }

        lines.Add(FilterValuesLine(screen));
        lines.AddRange(OnFilterLines(screen));

        if (screen.Metrics.Count > 0)
        {
            lines.Add("  metrics={[");
            lines.AddRange(MetricLines(screen));
            lines.Add("  ]}");
        }

        lines.Add("  bodyTitle={screen.bodyTitle}");
        lines.Add("  columns={[");
        lines.AddRange(ColumnLines(screen));
        lines.Add("  ]}");
        lines.Add($"  rows={{{screen.Result}.data?.{Camel(screen.Items)} ?? []}}");
        lines.Add($"  rowKey={{(row) => {ScreenSlotLookup.RowKeyAccessor(screen.RowKey)}}}");

        if (screen.DrillHref is { Length: > 0 } drill)
        {
            lines.Add($"  rowHref={{(row) => {drill}}}");
        }

        if (screen.Chart is { } chart)
        {
            lines.Add("  chart={{");
            lines.Add("    title: screen.chart.title,");
            lines.Add($"    categories: chartRows.map((row) => {ScreenRouteRenderers.ChartCategory(chart.Category)}),");
            lines.Add("    series: [");

            foreach (var series in chart.Series)
            {
                lines.Add($"      {{ key: \"{SyncNaming.EscapeLiteral(series.Field)}\", label: {SeriesLabel(series)}, values: chartRows.map((row) => {ScreenRouteRenderers.SeriesPointValue(series)}) }},");
            }

            lines.Add("    ],");
            lines.Add("    formatValue: (value) => String(value),");
            lines.Add($"    state={{{ResultVar(QueryBaseOf(chart.QueryOptions))}.isPending ? \"loading\" : {ResultVar(QueryBaseOf(chart.QueryOptions))}.isError ? \"error\" : \"ready\"}}");
            lines.Add("    empty={screen.chart.empty}");
            lines.Add("    errorText={screen.chart.failed}");
            lines.Add($"    onRetry={{() => void {ResultVar(QueryBaseOf(chart.QueryOptions))}.refetch()}}");
            lines.Add("  }}");
        }

        if (screen.Export is { Length: > 0 })
        {
            lines.Add(screen.ExportHref is { Length: > 0 } export
                ? $"  export={{{{ label: screen.export, href: {ScreenRouteRenderers.PageAddress(screen.Id, screen.Route, export)} }}}}"
                : "  export={{ label: screen.export }}");
        }

        lines.Add($"  state={{{screen.Result}.isPending ? \"loading\" : {screen.Result}.isError ? \"error\" : \"ready\"}}");
        lines.Add("  empty={screen.empty}");
        lines.Add("  errorText={screen.failed}");
        lines.Add($"  onRetry={{() => void {screen.Result}.refetch()}}");
        lines.Add("/>");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the starting load file of one report screen: one prefetch per distinct query through the parent cache.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The load file text with LF line endings.</returns>
    internal static string RenderLoad(ReportStartingSlots screen)
    {
        var lines = new List<string>
        {
            "import { noop } from \"@tanstack/svelte-query\";",
        };

        foreach (var group in screen.Queries.GroupBy(query => query.Module).OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            var helpers = group
                .Select(query => query.Options)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(name => name, StringComparer.Ordinal);
            lines.Add($"import {{ {string.Join(", ", helpers)} }} from \"#lib/modules/{group.Key}/index.ts\";");
        }

        lines.Add("import type { PageLoad } from \"./$types\";");
        lines.Add("");
        lines.Add("export const load: PageLoad = async ({ parent }) => {");
        lines.Add("  const { queryClient } = await parent();");

        foreach (var query in screen.Queries)
        {
            lines.Add($"  const {PrefetchVar(query.Base)} = {query.Options}();");
            lines.Add($"  await queryClient.query({{ queryKey: {PrefetchVar(query.Base)}.queryKey, queryFn: {PrefetchVar(query.Base)}.queryFn }}).catch(noop);");
        }

        lines.Add("  return {};");
        lines.Add("};");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The filter value keys of a report screen: the plain and range keys of its period bounds.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The value keys.</returns>
    static List<string> ValueKeys(ReportStartingSlots screen)
    {
        var keys = new List<string>();

        foreach (var filter in screen.Period)
        {
            keys.Add(filter.Key);

            if (filter.ToKey is { } toKey)
            {
                keys.Add(toKey);
            }
        }

        return keys;
    }

    /// <summary>The period entry lines of one report screen: a search over one plain input, a date range over two values.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The entry lines.</returns>
    static List<string> PeriodLines(ReportStartingSlots screen)
    {
        var lines = new List<string>();

        foreach (var filter in screen.Period)
        {
            lines.Add("    {");

            if (filter.ToKey is null)
            {
                lines.Add($"      key: \"{filter.Key}\",");
                lines.Add($"      label: screen.period.{filter.Key},");
                lines.Add("      kind: \"search\",");
            }
            else
            {
                lines.Add($"      key: \"{filter.Key}\",");
                lines.Add($"      label: screen.period.{filter.Key},");
                lines.Add("      kind: \"dateRange\",");
                lines.Add($"      toKey: \"{filter.ToKey}\",");
                lines.Add($"      toLabel: screen.period.{filter.ToKey},");
            }

            lines.Add("    },");
        }

        return lines;
    }

    /// <summary>The metric entry lines of one report screen.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The entry lines.</returns>
    static List<string> MetricLines(ReportStartingSlots screen)
    {
        var lines = new List<string>();

        foreach (var metric in screen.Metrics)
        {
            var result = ResultVar(QueryBaseOf(metric.QueryOptions));

            lines.Add($"    {{ key: \"{metric.Field}\", label: {MetricLabel(metric)}, value: {ScreenRouteRenderers.MetricValue(result, metric)} }},");
        }

        return lines;
    }

    /// <summary>The body column lines of one report screen.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The entry lines.</returns>
    static List<string> ColumnLines(ReportStartingSlots screen)
    {
        var lines = new List<string>();

        foreach (var column in screen.Body)
        {
            lines.Add($"    {{ key: \"{column.Field}\", label: {ColumnLabel(column)}, as: \"{column.As}\" }},");
        }

        return lines;
    }

    /// <summary>The filter values prop line of one report screen.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The prop line.</returns>
    static string FilterValuesLine(ReportStartingSlots screen)
    {
        var keys = ValueKeys(screen);

        if (keys.Count == 0)
        {
            return "  filterValues={{}}";
        }

        if (keys.Count == 1)
        {
            return $"  filterValues={{{{ {keys[0]}: {keys[0]}Filter }}}}";
        }

        var lines = new List<string> { "  filterValues={{" };

        foreach (var key in keys)
        {
            lines.Add($"    {key}: {key}Filter,");
        }

        lines.Add("  }}");

        return string.Join('\n', lines);
    }

    /// <summary>The filter handler lines of one report screen.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The prop lines.</returns>
    static List<string> OnFilterLines(ReportStartingSlots screen)
    {
        var keys = ValueKeys(screen);

        if (keys.Count == 0)
        {
            return ["  onFilter={() => {}}"];
        }

        var lines = new List<string> { "  onFilter={(key, value) => {" };

        foreach (var key in keys)
        {
            lines.Add($"    if (key === \"{key}\") {key}Filter = value;");
        }

        lines.Add("  }}");

        return lines;
    }

    /// <summary>The label expression of one metric tile: the dictionary key of the field.</summary>
    /// <param name="metric">The slot metric.</param>
    /// <returns>The Svelte expression.</returns>
    static string MetricLabel(ScreenSlotLookup.SlotMetric metric) =>
        $"screen.metrics.{metric.Field}";

    /// <summary>The label expression of one body column: the dictionary key of the field.</summary>
    /// <param name="column">The slot column.</param>
    /// <returns>The Svelte expression.</returns>
    static string ColumnLabel(ScreenSlotLookup.SlotColumn column) =>
        $"screen.body.{column.Field}";

    /// <summary>The label expression of one chart series: the dictionary key of the field.</summary>
    /// <param name="series">The slot chart series.</param>
    /// <returns>The Svelte expression.</returns>
    static string SeriesLabel(ScreenSlotLookup.SlotChartSeries series) =>
        $"screen.chart.series.{series.Field}";

    /// <summary>The query base behind query options: the options name without its QueryOptions suffix.</summary>
    /// <param name="options">The query options helper name.</param>
    /// <returns>The base name.</returns>
    static string QueryBaseOf(string options) =>
        options.EndsWith("QueryOptions", StringComparison.Ordinal)
            ? options.Substring(0, options.Length - "QueryOptions".Length)
            : options;

    /// <summary>The query result name: the camelCase base of one distinct query.</summary>
    /// <param name="queryBase">The query base name.</param>
    /// <returns>The result name.</returns>
    static string ResultVar(string queryBase) =>
        ScreenSlotLookup.Camel(queryBase);

    /// <summary>The prefetch name of one distinct query in the load file.</summary>
    /// <param name="queryBase">The query base name.</param>
    /// <returns>The prefetch name.</returns>
    static string PrefetchVar(string queryBase) => "prefetch" + queryBase;

    /// <summary>The lower-first form of a PascalCase, camelCase or kebab-case name, for the camelCase route names.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The name with its first letter lowered.</returns>
    static string Camel(string name) =>
        name.Length == 0 ? name : char.ToLowerInvariant(name[0]) + name.Substring(1);
}
