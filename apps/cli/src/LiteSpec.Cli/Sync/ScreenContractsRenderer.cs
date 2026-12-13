namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders one typed contract per screen as TypeScript: the screen id, route and
///     advisory archetype, the typed href builder of the route, the offered use-case
///     ids, the required permission ids, and the typed href builder of each screen
///     the screen leads to, so a changed route parameter fails svelte-check.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ScreenContractsRenderer
{
    /// <summary>One screen reached in one step: its id with the route its builder opens.</summary>
    /// <param name="Id">The target screen record id.</param>
    /// <param name="Route">The target screen route, or null when the target names no route.</param>
    public sealed record LeadsToTarget(string Id, string? Route);

    /// <summary>One column of a list screen: a field of the list query's rows and the table column kind its record type gives.</summary>
    /// <param name="Name">The output field name.</param>
    /// <param name="Kind">The column kind, one of the kinds the table helper accepts.</param>
    public sealed record ScreenColumn(string Name, string Kind);

    /// <summary>One filter of a list screen: a choice input of its list query and the choices it offers.</summary>
    /// <param name="Name">The input name.</param>
    /// <param name="Choices">The choices in record order.</param>
    public sealed record ScreenFilter(string Name, IReadOnlyList<string> Choices);

    /// <summary>The list facts of a list screen, read from its list query and its paging.</summary>
    /// <param name="Filters">The choice inputs of the query the caller sets, in record order.</param>
    /// <param name="Identity">The output field that names a row, such as the expense identifier.</param>
    /// <param name="RowOpens">The detail screen a row opens, or null when no detail screen takes the identity as its route parameter.</param>
    /// <param name="DefaultLimit">The default page size of the query, or null when the query is not paged and the list shows every row it returns.</param>
    public sealed record ScreenList(IReadOnlyList<ScreenFilter> Filters, string Identity, string? RowOpens, int? DefaultLimit);

    /// <summary>The entry point formats a frontend renders its tables with.</summary>
    /// <param name="Money">The money pattern name the entry point declares.</param>
    /// <param name="Moment">The moment pattern name the entry point declares.</param>
    public sealed record EntryPointFormats(string Money, string Moment);

    /// <summary>One screen the contract file covers, with everything its contract binds.</summary>
    /// <param name="Id">The screen record id.</param>
    /// <param name="Route">The screen route, with {parameter} segments.</param>
    /// <param name="Archetype">The advisory intent family, or empty when the screen names none.</param>
    /// <param name="Offers">The offered use-case ids in identifier order.</param>
    /// <param name="Permissions">The required permission ids in identifier order.</param>
    /// <param name="LeadsTo">The screens reached in one step with their routes, in identifier order.</param>
    /// <param name="States">The display states the screen declares besides its ready state, in record order.</param>
    /// <param name="Columns">The columns of the screen's list query in output order; null for a screen that is not a list.</param>
    /// <param name="List">The list facts of a list screen; null when the screen is not a list or its query names no row identity.</param>
    public sealed record ScreenContract(
        string Id,
        string Route,
        string Archetype,
        IReadOnlyList<string> Offers,
        IReadOnlyList<string> Permissions,
        IReadOnlyList<LeadsToTarget> LeadsTo,
        IReadOnlyList<string> States,
        IReadOnlyList<ScreenColumn>? Columns = null,
        ScreenList? List = null);

    /// <summary>
    ///     Maps the type of one record field to the table column kind a list shows it with. This is the only
    ///     place the mapping lives: money to money; decimal and integer to quantity; date, date-time and id to
    ///     themselves; a boolean and a choice that is the lifecycle state of the aggregate a query reads to
    ///     status; every other type, including duration, to text.
    /// </summary>
    /// <param name="recordType">The record field type, such as money or date-time.</param>
    /// <param name="isLifecycleState">Whether a choice field holds the lifecycle state of the aggregate the query reads.</param>
    /// <returns>The column kind text.</returns>
    public static string ColumnKindOf(string? recordType, bool isLifecycleState) =>
        recordType switch
        {
            "money" => "money",
            "decimal" or "integer" => "quantity",
            "date" => "date",
            "date-time" => "date-time",
            "id" => "id",
            "boolean" => "status",
            "choice" when isLifecycleState => "status",
            _ => "text",
        };

    /// <summary>
    ///     Renders every screen contract as TypeScript: one contract object per screen
    ///     under its record id, with a typed href builder per route, the columns of each
    ///     list screen, and the entry point formats of the frontend.
    /// </summary>
    /// <param name="screens">Every screen contract in route then identifier order.</param>
    /// <param name="formats">The entry point formats of the frontend, or null when its entry point declares none.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderTypeScript(IReadOnlyList<ScreenContract> screens, EntryPointFormats? formats = null)
    {
        var ordered = screens
            .OrderBy(screen => screen.Route, StringComparer.Ordinal)
            .ThenBy(screen => screen.Id, StringComparer.Ordinal)
            .ToList();
        var lines = new List<string> { SyncNaming.HeaderLine };

        if (formats is not null)
        {
            lines.Add("export const entryPointFormats = {");
            lines.Add($"  money: \"{SyncNaming.EscapeLiteral(formats.Money)}\",");
            lines.Add($"  moment: \"{SyncNaming.EscapeLiteral(formats.Moment)}\",");
            lines.Add("} as const;");
        }

        lines.Add("export const screens = {");

        foreach (var screen in ordered)
        {
            lines.Add($"  \"{SyncNaming.EscapeLiteral(screen.Id)}\": {{");
            lines.Add($"    id: \"{SyncNaming.EscapeLiteral(screen.Id)}\",");
            lines.Add($"    route: \"{SyncNaming.EscapeLiteral(screen.Route)}\",");
            lines.Add($"    archetype: \"{SyncNaming.EscapeLiteral(screen.Archetype)}\",");
            lines.Add($"    href: {HrefBuilder(screen.Route)},");
            lines.Add($"    offers: [{OffersList(screen.Offers)}] as const,");
            lines.Add($"    permissions: [{OffersList(screen.Permissions)}] as const,");

            lines.Add($"    states: [{OffersList(screen.States)}] as const,");

            if (screen.Columns is not null)
            {
                lines.AddRange(ColumnsLines(screen.Columns));
            }

            if (screen.List is not null)
            {
                lines.AddRange(ListLines(screen.List));
            }

            if (screen.LeadsTo.Count == 0)
            {
                lines.Add("    leadsTo: {} as const,");
            }
            else
            {
                lines.Add("    leadsTo: {");

                foreach (var target in screen.LeadsTo.OrderBy(entry => entry.Id, StringComparer.Ordinal))
                {
                    lines.Add($"      \"{SyncNaming.EscapeLiteral(target.Id)}\": {HrefBuilder(target.Route)},");
                }

                lines.Add("    } as const,");
            }

            lines.Add("  },");
        }

        lines.Add("} as const;");
        lines.Add("export type ScreenId = keyof typeof screens;");
        lines.Add("export type ScreenContract = (typeof screens)[ScreenId];");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The route parameters one route names: each {name} segment in first-use order.</summary>
    /// <param name="route">The screen route, or null when the target names no route.</param>
    /// <returns>The distinct parameter names in first-use order, or empty for a fixed route.</returns>
    private static List<string> RouteParameters(string? route)
    {
        var parameters = new List<string>();

        if (route is null)
        {
            return parameters;
        }

        foreach (var segment in route.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment.Length > 2 && segment.StartsWith('{') && segment.EndsWith('}'))
            {
                var parameter = segment[1..^1];

                if (!parameters.Contains(parameter, StringComparer.Ordinal))
                {
                    parameters.Add(parameter);
                }
            }
        }

        return parameters;
    }

    /// <summary>The href builder expression of one route: a fixed string, or a params function.</summary>
    /// <param name="route">The route the builder opens, or null for an unresolvable target.</param>
    /// <returns>The TypeScript arrow function text.</returns>
    private static string HrefBuilder(string? route)
    {
        if (route is null)
        {
            return "(): string => \"\"";
        }

        var parameters = RouteParameters(route)
            .Select(ParamName)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (parameters.Count == 0)
        {
            return $"(): string => \"{SyncNaming.EscapeLiteral(route)}\"";
        }

        var signature = string.Join("; ", parameters.Select(parameter => $"{parameter}: string | number"));
        var built = new System.Text.StringBuilder();
        var rest = route;

        while (rest.Length > 0)
        {
            var open = rest.IndexOf('{');

            if (open < 0)
            {
                built.Append(EscapeTemplate(rest));
                break;
            }

            var close = rest.IndexOf('}', open + 1);

            if (close < 0)
            {
                built.Append(EscapeTemplate(rest));
                break;
            }

            built.Append(EscapeTemplate(rest[..open]));
            built.Append("${params.");
            built.Append(ParamName(rest[(open + 1)..close]));
            built.Append('}');
            rest = rest[(close + 1)..];
        }

        return $"(params: {{ {signature} }}): string => `{built}`";
    }

    /// <summary>The columns line block of one list screen: one object per column in output order.</summary>
    /// <param name="columns">The columns in output order.</param>
    /// <returns>The lines of the columns property.</returns>
    private static List<string> ColumnsLines(IReadOnlyList<ScreenColumn> columns)
    {
        if (columns.Count == 0)
        {
            return ["    columns: [] as const,"];
        }

        var lines = new List<string> { "    columns: [" };

        foreach (var column in columns)
        {
            lines.Add($"      {{ name: \"{SyncNaming.EscapeLiteral(column.Name)}\", kind: \"{SyncNaming.EscapeLiteral(column.Kind)}\" }},");
        }

        lines.Add("    ] as const,");
        return lines;
    }

    /// <summary>The list block of one list screen: its filters, row identity, row target and default page size.</summary>
    /// <param name="list">The list facts of the screen.</param>
    /// <returns>The lines of the list property.</returns>
    private static List<string> ListLines(ScreenList list)
    {
        var lines = new List<string> { "    list: {" };

        if (list.Filters.Count == 0)
        {
            lines.Add("      filters: [] as const,");
        }
        else
        {
            lines.Add("      filters: [");

            foreach (var filter in list.Filters)
            {
                lines.Add($"        {{ name: \"{SyncNaming.EscapeLiteral(filter.Name)}\", choices: [{OffersList(filter.Choices)}] as const }},");
            }

            lines.Add("      ] as const,");
        }

        lines.Add($"      identity: \"{SyncNaming.EscapeLiteral(list.Identity)}\",");
        lines.Add(list.RowOpens is null
            ? "      rowOpens: null,"
            : $"      rowOpens: \"{SyncNaming.EscapeLiteral(list.RowOpens)}\",");
        lines.Add($"      defaultLimit: {(list.DefaultLimit is { } limit ? limit.ToString(System.Globalization.CultureInfo.InvariantCulture) : "null")},");
        lines.Add("    } as const,");
        return lines;
    }

    /// <summary>The quoted literal list of one identifier array.</summary>
    /// <param name="ids">The identifiers in order.</param>
    /// <returns>The comma-separated quoted literals.</returns>
    private static string OffersList(IReadOnlyList<string> ids) =>
        string.Join(", ", ids.Select(id => $"\"{SyncNaming.EscapeLiteral(id)}\""));

    /// <summary>The TypeScript parameter name of one route parameter: alphanumerics kept, the rest underscored.</summary>
    /// <param name="parameter">The raw {name} segment body.</param>
    /// <returns>A valid identifier for the params object.</returns>
    private static string ParamName(string parameter)
    {
        var built = new System.Text.StringBuilder(parameter.Length);

        foreach (var character in parameter)
        {
            built.Append(char.IsLetterOrDigit(character) || character is '_' or '$' ? character : '_');
        }

        var name = built.ToString();

        if (name.Length == 0)
        {
            return "param";
        }

        return char.IsDigit(name[0]) ? "_" + name : name;
    }

    /// <summary>Escapes fixed route text for a TypeScript template literal.</summary>
    /// <param name="text">The fixed route text.</param>
    /// <returns>The escaped template body.</returns>
    private static string EscapeTemplate(string text) =>
        text.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("`", "\\`", StringComparison.Ordinal)
            .Replace("${", "\\${", StringComparison.Ordinal);
}
