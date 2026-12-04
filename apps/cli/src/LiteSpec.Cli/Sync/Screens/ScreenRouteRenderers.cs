namespace LiteSpec.Cli.Sync.Screens;

/// <summary>
///     The page type route renderers <c>litespec sync</c> reads: one renderer per generated
///     page type, with the route file mapping and the page address expression every screen shares.
///     A page type with no renderer renders nothing; the checks own the missing shape.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal static class ScreenRouteRenderers
{
    /// <summary>The renderers by page type, in page type catalog order.</summary>
    static readonly IReadOnlyList<IScreenRouteRenderer> Renderers =
    [
        new HomePageRouteRenderer(),
        new ListPageRouteRenderer(),
        new RecordPageRouteRenderer(),
        new FormPageRouteRenderer(),
        new SettingsPageRouteRenderer(),
    ];

    /// <summary>Finds the renderer writing one page type.</summary>
    /// <param name="pageType">The page type name, such as ListPage.</param>
    /// <returns>The renderer, or null when no renderer writes the page type.</returns>
    public static IScreenRouteRenderer? For(string pageType) =>
        Renderers.FirstOrDefault(renderer => renderer.PageType == pageType);

    /// <summary>The route file under the frontend for a screen route: the address with each parameter in brackets.</summary>
    /// <param name="route">The screen route, such as /expenses or /expenses/{expenseId}.</param>
    /// <param name="file">The route file name, +page.svelte or +page.ts.</param>
    /// <returns>The frontend-relative path with forward slashes.</returns>
    public static string RouteFile(string route, string file)
    {
        var segments = route.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        var folders = new List<string> { "src", "routes" };

        foreach (var segment in segments)
        {
            folders.Add(ParameterOf(segment) is { } parameter ? $"[{parameter}]" : segment);
        }

        folders.Add(file);

        return string.Join('/', folders);
    }

    /// <summary>The address parameters of a screen route, in address order.</summary>
    /// <param name="route">The screen route, such as /expenses/{expenseId}.</param>
    /// <returns>The parameter names without braces, or an empty list for a fixed address.</returns>
    public static IReadOnlyList<string> RouteParameters(string route)
    {
        var parameters = new List<string>();

        foreach (var segment in route.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (ParameterOf(segment) is { } parameter)
            {
                parameters.Add(parameter);
            }
        }

        return parameters;
    }

    /// <summary>The parameter one address segment names, or null for a fixed segment.</summary>
    /// <param name="segment">The address segment, such as {expenseId}.</param>
    /// <returns>The name without braces, or null.</returns>
    static string? ParameterOf(string segment) =>
        segment.Length > 2 && segment.StartsWith('{') && segment.EndsWith('}')
            ? segment[1..^1]
            : null;

    /// <summary>The distinct product cell components one column list names through cell values, in first-use order.</summary>
    /// <param name="columns">The slot columns in slot order.</param>
    /// <returns>The component names without repeats.</returns>
    internal static IReadOnlyList<string> CellNamesOf(IReadOnlyList<ScreenSlotLookup.SlotColumn> columns)
    {
        var cells = new List<string>();

        foreach (var column in columns)
        {
            if (ScreenSlotLookup.IsCell(column.As))
            {
                var cell = ScreenSlotLookup.CellName(column.As);

                if (!cells.Contains(cell, StringComparer.Ordinal))
                {
                    cells.Add(cell);
                }
            }
        }

        return cells;
    }

    /// <summary>The distinct product cell components one field group list names through cell values, in first-use order.</summary>
    /// <param name="fields">The slot fields in slot order.</param>
    /// <returns>The component names without repeats.</returns>
    internal static IReadOnlyList<string> CellNamesOfFields(IReadOnlyList<ScreenSlotLookup.SlotField> fields)
    {
        var cells = new List<string>();

        foreach (var field in fields)
        {
            if (ScreenSlotLookup.IsCell(field.As))
            {
                var cell = ScreenSlotLookup.CellName(field.As!);

                if (!cells.Contains(cell, StringComparer.Ordinal))
                {
                    cells.Add(cell);
                }
            }
        }

        return cells;
    }

    /// <summary>The snippet lines rendering one product cell component for one table row.</summary>
    /// <param name="cell">The product cell component name.</param>
    /// <param name="rowType">The row type the snippet parameter carries.</param>
    /// <returns>The snippet definition lines.</returns>
    internal static List<string> CellSnippetLines(string cell, string rowType) =>
    [
        $"{{#snippet {cell}Cell(row: {rowType})}}",
        $"  <{cell} row={{row}} />",
        "{/snippet}",
    ];

    /// <summary>The snippet lines rendering one product cell component for one record.</summary>
    /// <param name="cell">The product cell component name.</param>
    /// <returns>The snippet definition lines.</returns>
    internal static List<string> RecordCellSnippetLines(string cell) =>
    [
        $"{{#snippet {cell}Cell()}}",
        $"  <{cell} record={{record}} />",
        "{/snippet}",
    ];

    /// <summary>The page address expression of one generated route: the target address with each parameter reading the current page.</summary>
    /// <param name="screenId">The screen record id, for the failure message.</param>
    /// <param name="currentRoute">The screen route the address is read from.</param>
    /// <param name="targetRoute">The target screen route the address opens.</param>
    /// <returns>The Svelte address expression, quoted for a fixed target and templated for a parameterised one.</returns>
    internal static string PageAddress(string screenId, string currentRoute, string targetRoute)
    {
        if (string.IsNullOrEmpty(targetRoute) || targetRoute == "#")
        {
            throw new InvalidOperationException(
                $"Screen '{screenId}' names target '{targetRoute}' which resolves to no routed screen.");
        }

        var current = new HashSet<string>(RouteParameters(currentRoute), StringComparer.Ordinal);
        var wanted = RouteParameters(targetRoute);

        foreach (var parameter in wanted)
        {
            if (!current.Contains(parameter))
            {
                throw new InvalidOperationException(
                    $"Screen '{screenId}' targets '{targetRoute}' needing parameter '{parameter}' missing from route '{currentRoute}'.");
            }
        }

        if (wanted.Count == 0)
        {
            return $"\"{Sync.SyncNaming.EscapeLiteral(targetRoute)}\"";
        }

        var built = new System.Text.StringBuilder();
        var rest = targetRoute;

        while (rest.Length > 0)
        {
            var open = rest.IndexOf('{');

            if (open < 0)
            {
                built.Append(ScreenSlotLookup.EscapeTemplate(rest));
                break;
            }

            var close = rest.IndexOf('}', open + 1);

            if (close < 0)
            {
                built.Append(ScreenSlotLookup.EscapeTemplate(rest));
                break;
            }

            built.Append(ScreenSlotLookup.EscapeTemplate(rest[..open]));
            built.Append("${page.params.");
            built.Append(rest[(open + 1)..close]);
            built.Append('}');
            rest = rest[(close + 1)..];
        }

        return "`" + built.ToString() + "`";
    }

    /// <summary>The resolved navigation expression of one generated route: the target route id passed to resolve() with each parameter reading the current page, the form SvelteKit navigation takes.</summary>
    /// <param name="screenId">The screen record id, for the failure message.</param>
    /// <param name="currentRoute">The screen route the parameters are read from.</param>
    /// <param name="targetRoute">The target screen route the navigation opens.</param>
    /// <returns>The resolve() call expression.</returns>
    internal static string ResolvedPageAddress(string screenId, string currentRoute, string targetRoute)
    {
        _ = PageAddress(screenId, currentRoute, targetRoute);
        var parameters = RouteParameters(targetRoute);
        var routeId = Sync.SyncNaming.EscapeLiteral(targetRoute.Replace('{', '[').Replace('}', ']'));

        return parameters.Count == 0
            ? $"resolve(\"{routeId}\")"
            : $"resolve(\"{routeId}\", {{ {string.Join(", ", parameters.Select(parameter => $"{parameter}: page.params.{parameter} ?? \"\""))} }})";
    }

    /// <summary>The script lines of one label array that follows the screen dictionary: a derived constant over the row type, so a language change re-reads each label instead of keeping the first one.</summary>
    /// <param name="name">The array name.</param>
    /// <param name="rowType">The row type the array holds.</param>
    /// <param name="entries">The entry lines the array holds.</param>
    /// <returns>The derived array lines.</returns>
    internal static List<string> DerivedColumnArrayLines(string name, string rowType, IEnumerable<string> entries)
    {
        var lines = new List<string> { $"  const {name}: Column<{rowType}>[] = $derived([" };

        lines.AddRange(entries);
        lines.Add("  ]);");

        return lines;
    }

    /// <summary>The value expression of one metric tile: a list field counts its items, a money field passes its amount and currency for the tile to draw, any other field reads as text.</summary>
    /// <param name="result">The query result variable the tile reads.</param>
    /// <param name="metric">The metric slot.</param>
    /// <returns>The value expression.</returns>
    internal static string MetricValue(string result, ScreenSlotLookup.SlotMetric metric) =>
        metric.IsCount
            ? $"String({result}.data?.{metric.Field}?.length ?? 0)"
            : metric.Money
                ? $"{result}.data?.{metric.Field} ?? \"\""
                : $"String({result}.data?.{metric.Field} ?? \"\")";

    /// <summary>The point value expression of one chart series over a row: a money field plots its amount as a number, any other field its value.</summary>
    /// <param name="series">The chart series slot.</param>
    /// <returns>The value expression over <c>row</c>.</returns>
    internal static string SeriesPointValue(ScreenSlotLookup.SlotChartSeries series) =>
        series.Money ? $"Number(row.{series.Field}.amount)" : $"row.{series.Field}";

    /// <summary>The category expression of one chart row: the category field as text, which the chart labels its points with.</summary>
    /// <param name="category">The category output field.</param>
    /// <returns>The category expression over <c>row</c>.</returns>
    internal static string ChartCategory(string category) => $"String(row.{category})";
}
