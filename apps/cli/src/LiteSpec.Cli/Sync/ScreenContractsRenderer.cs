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

    /// <summary>One screen the contract file covers, with everything its contract binds.</summary>
    /// <param name="Id">The screen record id.</param>
    /// <param name="Route">The screen route, with {parameter} segments.</param>
    /// <param name="Archetype">The advisory intent family, or empty when the screen names none.</param>
    /// <param name="Offers">The offered use-case ids in identifier order.</param>
    /// <param name="Permissions">The required permission ids in identifier order.</param>
    /// <param name="LeadsTo">The screens reached in one step with their routes, in identifier order.</param>
    public sealed record ScreenContract(
        string Id,
        string Route,
        string Archetype,
        IReadOnlyList<string> Offers,
        IReadOnlyList<string> Permissions,
        IReadOnlyList<LeadsToTarget> LeadsTo);

    /// <summary>
    ///     Renders every screen contract as TypeScript: one contract object per screen
    ///     under its record id, with a typed href builder per route.
    /// </summary>
    /// <param name="screens">Every screen contract in route then identifier order.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderTypeScript(IReadOnlyList<ScreenContract> screens)
    {
        var ordered = screens
            .OrderBy(screen => screen.Route, StringComparer.Ordinal)
            .ThenBy(screen => screen.Id, StringComparer.Ordinal)
            .ToList();
        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "export const screens = {",
        };

        foreach (var screen in ordered)
        {
            lines.Add($"  \"{SyncNaming.EscapeLiteral(screen.Id)}\": {{");
            lines.Add($"    id: \"{SyncNaming.EscapeLiteral(screen.Id)}\",");
            lines.Add($"    route: \"{SyncNaming.EscapeLiteral(screen.Route)}\",");
            lines.Add($"    archetype: \"{SyncNaming.EscapeLiteral(screen.Archetype)}\",");
            lines.Add($"    href: {HrefBuilder(screen.Route)},");
            lines.Add($"    offers: [{OffersList(screen.Offers)}] as const,");
            lines.Add($"    permissions: [{OffersList(screen.Permissions)}] as const,");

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
