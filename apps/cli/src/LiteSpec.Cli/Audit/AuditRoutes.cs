using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Audit;

/// <summary>The routes <c>litespec ui audit</c> visits: from the screen records, or from a routes file.</summary>
/// <follows>litespec/core/ui-verification#run-route-health-on-every-route</follows>
static class AuditRoutes
{
    /// <summary>The field that names explicit route parameter values beside a screen or cast record.</summary>
    const string RouteParametersField = "routeParameters";

    /// <summary>Collects the route of every written screen record, resolving parameterized routes from the cast records in the same list and omitting the ones no cast entry resolves.</summary>
    /// <param name="records">Every written record, cast entries included.</param>
    /// <returns>The screen routes in path order, each naming its screen id.</returns>
    internal static IReadOnlyList<AuditRoute> Collect(IReadOnlyList<Record> records) =>
        CollectWithWarnings(records, records).Routes;

    /// <summary>Collects the screen routes and reports each parameterized route no cast value resolves.</summary>
    /// <param name="records">Every written record.</param>
    /// <param name="castRecords">The cast records of the project: the cast page and its party, person, occasion and figure entries.</param>
    /// <param name="verifyValues">The <c>verify.values</c> and <c>verify.valuesFrom</c> values that fill a route parameter after the screen and cast <c>routeParameters</c>, or null for none.</param>
    /// <returns>The routes in path order, and one warning per parameterized route that stays unresolved, in screen id order.</returns>
    internal static (IReadOnlyList<AuditRoute> Routes, IReadOnlyList<string> Warnings) CollectWithWarnings(
        IReadOnlyList<Record> records,
        IReadOnlyList<Record> castRecords,
        IReadOnlyDictionary<string, string>? verifyValues = null)
    {
        var castEntries = castRecords
            .Where(record => !record.Derived && record.Type is RecordTypes.Party or RecordTypes.Person or RecordTypes.Occasion or RecordTypes.Figure)
            .ToList();
        var castRouteParams = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var cast in castRecords.Where(record => record.Type == RecordTypes.Cast))
        {
            foreach (var (name, value) in RouteParamsOf(cast))
            {
                castRouteParams.TryAdd(name, value);
            }
        }

        var aggregateStems = new HashSet<string>(StringComparer.Ordinal);

        foreach (var aggregate in records.Where(record => !record.Derived && record.Type == RecordTypes.Aggregate))
        {
            var local = LocalKey(aggregate.Id);
            var stem = local[(local.LastIndexOf('.') + 1)..];
            aggregateStems.Add(NormalizedKey(stem));
            aggregateStems.Add(NormalizedKey(local));
        }

        var useCaseKinds = new Dictionary<string, string?>(StringComparer.Ordinal);

        foreach (var useCase in records.Where(record => !record.Derived && record.Type == RecordTypes.UseCase))
        {
            useCaseKinds.TryAdd(useCase.Id, useCase.Field(RecordFields.Kind));
        }

        var routes = new List<AuditRoute>();
        var warnings = new List<(string ScreenId, string Route, string Message)>();

        foreach (var record in records.Where(record => !record.Derived && !record.IsEntry && record.Type == RecordTypes.Screen))
        {
            var route = record.Field(RecordFields.Route);

            if (route is not { Length: > 0 })
            {
                continue;
            }

            var modeOffers = ModeOfferIds(record);
            var offers = record.Ids(RecordFields.Offers)
                .Where(id => !modeOffers.Contains(id)
                    && (!useCaseKinds.TryGetValue(id, out var kind) || !string.Equals(kind, "query", StringComparison.Ordinal)))
                .ToList();
            var states = StateNames(record);

            if (!HasParameters(route))
            {
                routes.Add(new AuditRoute(route, record.Id, offers, states));
                continue;
            }

            if (TryResolveRoute(route, record, castEntries, castRouteParams, aggregateStems, verifyValues, out var resolved, out var unresolved))
            {
                routes.Add(new AuditRoute(resolved!, record.Id, offers, states));
            }
            else
            {
                var names = unresolved.Count == 1
                    ? $"parameter '{unresolved[0]}'"
                    : $"parameters {string.Join(", ", unresolved.Select(name => $"'{name}'"))}";
                warnings.Add((
                    record.Id,
                    route,
                    $"Warning: screen '{record.Id}' route '{route}' was not audited: cast.yaml holds no entry for {names} and no routeParameters value names it. Pass --routes with a concrete path to audit this route."));
            }
        }

        routes.Sort((left, right) =>
        {
            var byPath = string.CompareOrdinal(left.Path, right.Path);
            return byPath != 0 ? byPath : string.CompareOrdinal(left.Subject, right.Subject);
        });
        warnings.Sort((left, right) =>
        {
            var byScreen = string.CompareOrdinal(left.ScreenId, right.ScreenId);
            return byScreen != 0 ? byScreen : string.CompareOrdinal(left.Route, right.Route);
        });

        return (routes, warnings.Select(warning => warning.Message).ToList());
    }

    /// <summary>Reads the command use-case ids scoped to individual modes on a screen record, so a single rendered mode is not expected to draw every other mode's controls at once.</summary>
    /// <param name="record">The screen record.</param>
    /// <returns>The mode-scoped offered ids; empty when the screen declares no modes.</returns>
    internal static HashSet<string> ModeOfferIds(Record record)
    {
        var scoped = new HashSet<string>(StringComparer.Ordinal);

        if (record.Raw.ValueKind != System.Text.Json.JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Modes, out var modes)
            || modes.ValueKind != System.Text.Json.JsonValueKind.Array)
        {
            return scoped;
        }

        foreach (var mode in modes.EnumerateArray())
        {
            if (mode.ValueKind != System.Text.Json.JsonValueKind.Object
                || !mode.TryGetProperty(RecordFields.Offers, out var offers)
                || offers.ValueKind != System.Text.Json.JsonValueKind.Array)
            {
                continue;
            }

            foreach (var offer in offers.EnumerateArray())
            {
                if (offer.ValueKind == System.Text.Json.JsonValueKind.String && offer.GetString() is { Length: > 0 } id)
                {
                    scoped.Add(id);
                }
            }
        }

        return scoped;
    }

    /// <summary>Reads the names of the states a screen record declares, in record order.</summary>
    /// <param name="record">The screen record.</param>
    /// <returns>The declared state names; empty when the record declares none.</returns>
    internal static IReadOnlyList<string> StateNames(Record record) =>
        record.Raw.ValueKind == System.Text.Json.JsonValueKind.Object
        && record.Raw.TryGetProperty(RecordFields.States, out var states)
        && states.ValueKind == System.Text.Json.JsonValueKind.Array
            ? [.. states.EnumerateArray()
                .Where(state => state.ValueKind == System.Text.Json.JsonValueKind.Object && state.TryGetProperty("name", out var name) && name.ValueKind == System.Text.Json.JsonValueKind.String)
                .Select(state => state.GetProperty("name").GetString()!)]
            : [];

    /// <summary>Whether the route holds a parameter the audit cannot fill: braces, brackets, a colon, or a star.</summary>
    /// <param name="path">The route path.</param>
    /// <returns>True when the path holds a parameter marker.</returns>
    internal static bool HasParameters(string path) =>
        path.Contains('{', StringComparison.Ordinal)
        || path.Contains('}', StringComparison.Ordinal)
        || path.Contains('[', StringComparison.Ordinal)
        || path.Contains(']', StringComparison.Ordinal)
        || path.Contains(':', StringComparison.Ordinal)
        || path.Contains('*', StringComparison.Ordinal);

    /// <summary>Reads a routes file: a YAML or JSON list of entries with a path and an optional name.</summary>
    /// <param name="file">The absolute routes file path.</param>
    /// <returns>The routes in file order, each naming its name or its path, or the reason the file cannot be read.</returns>
    internal static (IReadOnlyList<AuditRoute>? Routes, string? Error) ReadFile(string file)
    {
        JsonNode? root;

        try
        {
            root = RecordText.Read(file);
        }
        catch (JsonTextException exception)
        {
            return (null, $"Routes file '{file}' is not valid YAML or JSON: {exception.Message}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return (null, $"Cannot read routes file '{file}': {exception.Message}");
        }

        if (root is not JsonArray entries)
        {
            return (null, $"Routes file '{file}' holds no list of routes: write a list of entries with a path.");
        }

        var routes = new List<AuditRoute>();
        var index = 0;

        foreach (var entry in entries)
        {
            index++;

            if (entry is not JsonObject route || TextOf(route, "path") is not { Length: > 0 } path)
            {
                return (null, $"Routes file '{file}' entry {index} needs a path.");
            }

            var name = TextOf(route, "name");
            routes.Add(new AuditRoute(path, string.IsNullOrEmpty(name) ? path : name));
        }

        return (routes, null);
    }

    /// <summary>Reads one optional string member of a routes file entry.</summary>
    /// <param name="entry">The entry object.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The string value, or null when the member is missing or not a string.</returns>
    static string? TextOf(JsonObject entry, string name) =>
        entry[name] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    /// <summary>Fills every parameter of one route from the cast values, or names the parameters no value fills.</summary>
    /// <param name="route">The route template.</param>
    /// <param name="screen">The screen record holding the route.</param>
    /// <param name="castEntries">The cast entries in cast order.</param>
    /// <param name="castRouteParams">The explicit route parameter values of the cast page.</param>
    /// <param name="aggregateStems">The normalized aggregate name segments of the project.</param>
    /// <param name="verifyValues">The <c>verify.values</c> and <c>verify.valuesFrom</c> values, or null for none.</param>
    /// <param name="resolved">The route with every parameter filled, or null when a parameter stays unresolved.</param>
    /// <param name="unresolved">The labels of the parameters no value fills, in route order.</param>
    /// <returns>True when every parameter resolved.</returns>
    static bool TryResolveRoute(
        string route,
        Record screen,
        IReadOnlyList<Record> castEntries,
        IReadOnlyDictionary<string, string> castRouteParams,
        IReadOnlySet<string> aggregateStems,
        IReadOnlyDictionary<string, string>? verifyValues,
        out string? resolved,
        out IReadOnlyList<string> unresolved)
    {
        var screenRouteParams = RouteParamsOf(screen);
        var tokens = RouteParameters(route);
        var missing = new List<string>();
        var builder = new StringBuilder();
        var at = 0;

        foreach (var (start, length, name, label) in tokens)
        {
            builder.Append(route, at, start - at);

            var value = name is null
                ? null
                : ResolveParameter(name, screenRouteParams, castEntries, castRouteParams, aggregateStems, verifyValues);

            if (value is null)
            {
                missing.Add(label);
                builder.Append(route, start, length);
            }
            else
            {
                builder.Append(Uri.EscapeDataString(value.Trim()));
            }

            at = start + length;
        }

        builder.Append(route, at, route.Length - at);
        resolved = missing.Count == 0 ? builder.ToString() : null;
        unresolved = missing;
        return missing.Count == 0;
    }

    /// <summary>Reads the parameter markers of a route: braces, brackets, double brackets, a colon name, or a star.</summary>
    /// <param name="route">The route template.</param>
    /// <returns>Each marker with its span, its parameter name or null for a marker with no name, and the label a warning names for it.</returns>
    static List<(int Start, int Length, string? Name, string Label)> RouteParameters(string route)
    {
        var tokens = new List<(int Start, int Length, string? Name, string Label)>();

        for (var i = 0; i < route.Length; i++)
        {
            if (route[i] == '{')
            {
                var end = route.IndexOf('}', i + 1, StringComparison.Ordinal);

                if (end < 0)
                {
                    tokens.Add((i, route.Length - i, null, route[i..]));
                    break;
                }

                var name = route[(i + 1)..end].Trim();
                tokens.Add((i, end - i + 1, ValidName(name) ? name : null, name.Length > 0 ? name : route[i..(end + 1)]));
                i = end;
            }
            else if (route[i] == '[')
            {
                var optional = i + 1 < route.Length && route[i + 1] == '[';
                var nameStart = i + (optional ? 2 : 1);
                var end = optional
                    ? route.IndexOf("]]", nameStart, StringComparison.Ordinal)
                    : route.IndexOf(']', nameStart);

                if (end < 0)
                {
                    tokens.Add((i, route.Length - i, null, route[i..]));
                    break;
                }

                var name = route[nameStart..end].Trim();

                if (name.StartsWith("...", StringComparison.Ordinal))
                {
                    name = name[3..];
                }

                var length = end - i + (optional ? 2 : 1);
                tokens.Add((i, length, ValidName(name) ? name : null, name.Length > 0 ? name : route[i..(i + length)]));
                i = end + (optional ? 1 : 0);
            }
            else if (route[i] == ':')
            {
                var end = i + 1;

                while (end < route.Length && IsNameChar(route[end]))
                {
                    end++;
                }

                tokens.Add(end == i + 1
                    ? (i, 1, null, ":")
                    : (i, end - i, route[(i + 1)..end], route[(i + 1)..end]));
                i = end - 1;
            }
            else if (route[i] == '*')
            {
                tokens.Add((i, 1, null, "*"));
            }
            else if (route[i] is '}' or ']')
            {
                tokens.Add((i, 1, null, route[i].ToString()));
            }
        }

        return tokens;
    }

    /// <summary>Whether the text can name a route parameter: non-empty, with no marker or separator in it.</summary>
    /// <param name="name">The candidate parameter name.</param>
    /// <returns>True when the text is a usable parameter name.</returns>
    static bool ValidName(string name) =>
        name.Length > 0 && name.All(character => IsNameChar(character) || character == '-');

    /// <summary>Whether the character can stand in a colon parameter name.</summary>
    /// <param name="character">The character to test.</param>
    /// <returns>True for a letter, a digit or an underscore.</returns>
    static bool IsNameChar(char character) =>
        char.IsLetterOrDigit(character) || character == '_';

    /// <summary>Resolves one parameter name to its cast fixture value.</summary>
    /// <param name="name">The parameter name, such as expenseId.</param>
    /// <param name="screenRouteParams">The explicit route parameter values of the screen record.</param>
    /// <param name="castEntries">The cast entries in cast order.</param>
    /// <param name="castRouteParams">The explicit route parameter values of the cast page.</param>
    /// <param name="aggregateStems">The normalized aggregate name segments of the project.</param>
    /// <param name="verifyValues">The <c>verify.values</c> and <c>verify.valuesFrom</c> values, or null for none.</param>
    /// <returns>The fixture value, or null when no source names the parameter.</returns>
    static string? ResolveParameter(
        string name,
        Dictionary<string, string> screenRouteParams,
        IReadOnlyList<Record> castEntries,
        IReadOnlyDictionary<string, string> castRouteParams,
        IReadOnlySet<string> aggregateStems,
        IReadOnlyDictionary<string, string>? verifyValues)
    {
        if (screenRouteParams.TryGetValue(name, out var screened) && screened.Trim().Length > 0)
        {
            return screened;
        }

        if (castRouteParams.TryGetValue(name, out var filed) && filed.Trim().Length > 0)
        {
            return filed;
        }

        if (VerifyValueFor(name, verifyValues) is { } verified)
        {
            return verified;
        }

        var stem = name.Length > 2 && name.EndsWith("Id", StringComparison.OrdinalIgnoreCase)
            ? name[..^2]
            : name;
        var fullKey = NormalizedKey(name);
        var stemKey = NormalizedKey(stem);

        foreach (var entry in castEntries)
        {
            var localKey = NormalizedKey(LocalKey(entry.Id));

            if (localKey == fullKey || localKey == stemKey)
            {
                return LocalKey(entry.Id);
            }
        }

        if (aggregateStems.Contains(stemKey) || aggregateStems.Contains(fullKey))
        {
            foreach (var entry in castEntries)
            {
                if (LocalKey(entry.Id).StartsWith(stem + "-", StringComparison.OrdinalIgnoreCase))
                {
                    return LocalKey(entry.Id);
                }
            }
        }

        foreach (var entry in castEntries)
        {
            if (LocalKey(entry.Id).StartsWith(stem + "-", StringComparison.OrdinalIgnoreCase))
            {
                return LocalKey(entry.Id);
            }
        }

        foreach (var entry in castEntries)
        {
            if (NormalizedKey(entry.Type) == stemKey)
            {
                return LocalKey(entry.Id);
            }
        }

        return null;
    }

    /// <summary>Reads the verify value that fills one route parameter, or null when no verify value names it.</summary>
    /// <param name="name">The parameter name, such as sourceDocumentId.</param>
    /// <param name="verifyValues">The <c>verify.values</c> and <c>verify.valuesFrom</c> values, or null for none.</param>
    /// <returns>The verify value for the parameter: an exact name match first, then a case-insensitive or normalized match, then the stem without a trailing <c>Id</c>.</returns>
    static string? VerifyValueFor(string name, IReadOnlyDictionary<string, string>? verifyValues)
    {
        if (verifyValues is null || verifyValues.Count == 0)
        {
            return null;
        }

        if (TryVerifyValue(name, verifyValues, out var value))
        {
            return value;
        }

        if (name.Length > 2 && name.EndsWith("Id", StringComparison.OrdinalIgnoreCase))
        {
            if (TryVerifyValue(name[..^2], verifyValues, out value))
            {
                return value;
            }
        }

        var nameKey = NormalizedKey(name);

        foreach (var (key, candidate) in verifyValues)
        {
            if (candidate.Trim().Length == 0
                || key.Length <= 2
                || !key.EndsWith("Id", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (NormalizedKey(key[..^2]) == nameKey)
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>Reads the verify value a target name matches exactly, case-insensitively, or normalized without hyphens and underscores.</summary>
    /// <param name="target">The parameter name or its stem to match.</param>
    /// <param name="verifyValues">The <c>verify.values</c> and <c>verify.valuesFrom</c> values.</param>
    /// <param name="value">The matching value, or null when no key matches with a non-empty value.</param>
    /// <returns>True when a key matches the target.</returns>
    static bool TryVerifyValue(
        string target,
        IReadOnlyDictionary<string, string> verifyValues,
        out string? value)
    {
        foreach (var (key, candidate) in verifyValues)
        {
            if (string.Equals(key, target, StringComparison.Ordinal) && candidate.Trim().Length > 0)
            {
                value = candidate;
                return true;
            }
        }

        foreach (var (key, candidate) in verifyValues)
        {
            if (string.Equals(key, target, StringComparison.OrdinalIgnoreCase) && candidate.Trim().Length > 0)
            {
                value = candidate;
                return true;
            }
        }

        var targetKey = NormalizedKey(target);

        foreach (var (key, candidate) in verifyValues)
        {
            if (NormalizedKey(key) == targetKey && candidate.Trim().Length > 0)
            {
                value = candidate;
                return true;
            }
        }

        value = null;
        return false;
    }

    /// <summary>Reads the explicit route parameter values a record declares in its <c>routeParameters</c> field.</summary>
    /// <param name="record">The screen or cast record.</param>
    /// <returns>The parameter values by name; an object form {name: value} and an array form of {name, value} entries both read.</returns>
    static Dictionary<string, string> RouteParamsOf(Record record)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RouteParametersField, out var declared))
        {
            return values;
        }

        if (declared.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in declared.EnumerateObject())
            {
                if (ValueOf(property.Value) is { } value)
                {
                    values.TryAdd(property.Name, value);
                }
            }
        }
        else if (declared.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in declared.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.Object
                    && entry.TryGetProperty("name", out var name)
                    && name.ValueKind == JsonValueKind.String
                    && entry.TryGetProperty("value", out var value)
                    && ValueOf(value) is { } text)
                {
                    values.TryAdd(name.GetString()!, text);
                }
            }
        }

        return values;
    }

    /// <summary>Reads one route parameter value: its text, or a number as written.</summary>
    /// <param name="value">The declared value.</param>
    /// <returns>The value text, or null when the value holds no usable text.</returns>
    static string? ValueOf(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number => value.GetRawText(),
        _ => null,
    };

    /// <summary>Reads the local key of a record id: the part after the first slash, or the whole id.</summary>
    /// <param name="id">The record id.</param>
    /// <returns>The local key of the id.</returns>
    static string LocalKey(string id)
    {
        var slash = id.IndexOf('/', StringComparison.Ordinal);
        return slash >= 0 ? id[(slash + 1)..] : id;
    }

    /// <summary>Normalizes a name for cast matching: lowercase, with hyphens and underscores removed.</summary>
    /// <param name="value">The name or key to normalize.</param>
    /// <returns>The normalized key.</returns>
    static string NormalizedKey(string value)
    {
        var builder = new StringBuilder(value.Length);

        foreach (var character in value)
        {
            if (character is not ('-' or '_'))
            {
                builder.Append(char.ToLowerInvariant(character));
            }
        }

        return builder.ToString();
    }
}
