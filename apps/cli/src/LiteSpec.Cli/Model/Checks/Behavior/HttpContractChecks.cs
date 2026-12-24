using System.Text.Json;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Behavior;

/// <summary>The HTTP contract checks: a use case reached via an api or browser entry point declares its HTTP method and route, a query reads with GET and a command never does, and each route placeholder names a declared input while each created token names a declared output.</summary>
/// <follows>litespec/core/backend-api#bind-route-identity-to-typed-identifiers</follows>
/// <follows>litespec/core/backend-api#keep-each-endpoint-to-one-operation-mapping</follows>
internal static class HttpContractChecks
{
    /// <summary>Reports a web-reached use case with no HTTP method and route or a verb against its kind, and a route or created template whose placeholders disagree with its declared inputs or outputs.</summary>
    /// <param name="model">The loaded project model that holds every use case and entry point record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        foreach (var useCase in model.RecordsOfType(RecordTypes.UseCase))
        {
            if (!ReachedViaWeb(model, useCase))
            {
                continue;
            }

            CheckContract(model, useCase, findings);
            CheckRouteDrift(model, useCase, findings);
        }
    }

    /// <summary>Decides whether a use case is reached via an api or browser entry point.</summary>
    /// <param name="model">The loaded project model that resolves each via identifier.</param>
    /// <param name="useCase">The use case record whose via entries are inspected.</param>
    /// <returns>True when a via entry names an entry point of kind api or browser; otherwise false.</returns>
    private static bool ReachedViaWeb(ProjectModel model, Record useCase) =>
        LinkStrings(useCase.Raw, RecordFields.Via).Any(id =>
            model.ById.TryGetValue(id, out var entryPoint)
            && entryPoint.Type == RecordTypes.EntryPoint
            && entryPoint.Field(RecordFields.Kind) is "api" or "browser");

    /// <summary>Reports a web-reached use case declaring no complete http object, or a method against its kind. A missing method or route is reported only when the use case declares an http block or the project claims the implementation layer, so a behavior-only project with no http block stays silent.</summary>
    /// <param name="model">The loaded project model that holds the layer claims.</param>
    /// <param name="useCase">The use case record whose http object and kind are inspected.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckContract(ProjectModel model, Record useCase, List<Finding> findings)
    {
        var http = HttpObject(useCase);
        var method = http is { } foundHttp ? Str(foundHttp, RecordFields.Method) : null;
        var route = http is { } routedHttp ? Str(routedHttp, RecordFields.Route) : null;
        var kind = useCase.Field(RecordFields.Kind);

        if (method is not { Length: > 0 } || route is not { Length: > 0 })
        {
            if (http is not null || model.Config.Layers.Implementation is not null)
            {
                findings.Add(new Finding("http-contract-missing", $"Use case '{useCase.Id}' is reached via an api or browser entry point and declares no http method and route.", useCase.File, useCase.Line, SubjectOf(useCase)));
            }
        }
        else if (kind == "query" && method != "GET" && !(method == "POST" && HasStructuredCallerInput(useCase)))
        {
            findings.Add(new Finding("http-contract-missing", $"Use case '{useCase.Id}' is a query reached via an api or browser entry point and declares http method '{method}' instead of GET.", useCase.File, useCase.Line, SubjectOf(useCase)));
        }
        else if (kind == "command" && method == "GET")
        {
            findings.Add(new Finding("http-contract-missing", $"Use case '{useCase.Id}' is a command reached via an api or browser entry point and declares http method 'GET'.", useCase.File, useCase.Line, SubjectOf(useCase)));
        }
    }

    /// <summary>Whether the use case declares a caller-supplied structured object or list-of-objects input that cannot bind from a GET query string.</summary>
    /// <param name="useCase">The use case record whose inputs are inspected.</param>
    /// <returns>True when at least one caller input requires a structured JSON request body.</returns>
    private static bool HasStructuredCallerInput(Record useCase)
    {
        foreach (var entry in useCase.Objects(RecordFields.Inputs))
        {
            var origin = Str(entry, RecordFields.Origin);
            if (origin is not null && !string.Equals(origin, "caller", StringComparison.Ordinal))
            {
                continue;
            }

            var type = Str(entry, RecordFields.Type);
            if (string.Equals(type, "object", StringComparison.Ordinal))
            {
                return true;
            }

            if (string.Equals(type, "list", StringComparison.Ordinal))
            {
                if (entry.TryGetProperty(RecordFields.Fields, out var fields) && fields.ValueKind == JsonValueKind.Array && fields.GetArrayLength() > 0)
                {
                    return true;
                }

                if (entry.TryGetProperty("items", out var items)
                    && items.ValueKind == JsonValueKind.Object
                    && (string.Equals(Str(items, RecordFields.Type), "object", StringComparison.Ordinal)
                        || (items.TryGetProperty(RecordFields.Fields, out var itemFields) && itemFields.ValueKind == JsonValueKind.Array && itemFields.GetArrayLength() > 0)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Reports route placeholders no declared input holds, and created tokens no declared output holds. Every route placeholder must name a declared input, but a declared input need not appear in the route, because body and query inputs do not sit in it.</summary>
    /// <param name="model">The loaded project model that holds the tenant term configuration.</param>
    /// <param name="useCase">The use case record whose route, created template, inputs and outputs are inspected.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckRouteDrift(ProjectModel model, Record useCase, List<Finding> findings)
    {
        if (HttpObject(useCase) is not { } http)
        {
            return;
        }

        if (Str(http, RecordFields.Route) is { Length: > 0 } route)
        {
            var inputs = InputNames(useCase);

            if (model.Config.TenancyTenantTerm.Length > 0
                && useCase.Field(RecordFields.Tenant) != "none")
            {
                var stem = Naming.UseCaseStem(model.Config.TenancyTenantTerm);

                if (stem.Length > 0)
                {
                    var camel = Naming.Camel(stem);
                    inputs.Add(stem);
                    inputs.Add(camel);
                    inputs.Add(camel + "Id");
                }
            }

            var unmatched = Placeholders(route).Where(placeholder => !inputs.Contains(placeholder)).Order(StringComparer.Ordinal).ToList();

            if (unmatched.Count > 0)
            {
                findings.Add(new Finding("http-route-param-drift", $"Use case '{useCase.Id}' route '{route}' placeholders [{JoinNames(unmatched)}] name no declared input [{JoinNames(inputs)}].", useCase.File, useCase.Line, SubjectOf(useCase)));
            }
        }

        if (Str(http, RecordFields.Created) is { Length: > 0 } created)
        {
            var outputs = OutputFieldNames(useCase);
            var unmatched = Placeholders(created).Where(token => !outputs.Contains(token)).Order(StringComparer.Ordinal).ToList();

            if (unmatched.Count > 0)
            {
                findings.Add(new Finding("http-route-param-drift", $"Use case '{useCase.Id}' created route '{created}' names [{JoinNames(unmatched)}], which no declared output holds.", useCase.File, useCase.Line, SubjectOf(useCase)));
            }
        }
    }

    /// <summary>The http object of a use case, or null when it declares none.</summary>
    /// <param name="useCase">The use case record whose http field is read.</param>
    /// <returns>The http object, or null when the field is absent or holds no object.</returns>
    private static JsonElement? HttpObject(Record useCase) =>
        useCase.Raw.ValueKind == JsonValueKind.Object
        && useCase.Raw.TryGetProperty(RecordFields.Http, out var http)
        && http.ValueKind == JsonValueKind.Object
            ? http
            : null;

    /// <summary>The placeholder names a route template declares, in declaration order without duplicates.</summary>
    /// <param name="route">The route template whose placeholders are read.</param>
    /// <returns>Each distinct placeholder name in the order it first appears.</returns>
    private static List<string> Placeholders(string route)
    {
        var found = new List<string>();
        var index = 0;

        while (index < route.Length)
        {
            if (route[index] != '{')
            {
                index++;
                continue;
            }

            var end = route.IndexOf('}', index + 1);

            if (end < 0)
            {
                break;
            }

            var name = route[(index + 1)..end];

            if (name.Length > 0 && !found.Contains(name))
            {
                found.Add(name);
            }

            index = end + 1;
        }

        return found;
    }

    /// <summary>The names of the inputs a use case declares.</summary>
    /// <param name="useCase">The use case record whose inputs are read.</param>
    /// <returns>The name of each declared input.</returns>
    private static HashSet<string> InputNames(Record useCase)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        if (useCase.Raw.ValueKind == JsonValueKind.Object
            && useCase.Raw.TryGetProperty(RecordFields.Inputs, out var inputs)
            && inputs.ValueKind == JsonValueKind.Array)
        {
            foreach (var input in inputs.EnumerateArray())
            {
                if (input.ValueKind == JsonValueKind.Object
                    && Str(input, RecordFields.Name) is { Length: > 0 } name)
                {
                    names.Add(name);
                    var camel = Naming.Camel(name);
                    names.Add(camel);

                    if ((input.TryGetProperty(RecordFields.Identifies, out _)
                            || string.Equals(Str(input, RecordFields.Type), "id", StringComparison.Ordinal))
                        && !camel.EndsWith("Id", StringComparison.Ordinal))
                    {
                        names.Add(name + "Id");
                        names.Add(camel + "Id");
                    }
                }
            }
        }

        return names;
    }

    /// <summary>The names of every output field a use case declares, at any depth of its outputs.</summary>
    /// <param name="useCase">The use case record whose outputs are read.</param>
    /// <returns>The name of each declared output field.</returns>
    private static HashSet<string> OutputFieldNames(Record useCase)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        if (useCase.Raw.ValueKind == JsonValueKind.Object
            && useCase.Raw.TryGetProperty(RecordFields.Outputs, out var outputs))
        {
            CollectOutputNames(outputs, names);
        }

        return names;
    }

    /// <summary>Adds the name of each output field an outputs value holds, recursing into groups and nested fields.</summary>
    /// <param name="element">The outputs value being walked.</param>
    /// <param name="names">The set that receives each output field name found.</param>
    private static void CollectOutputNames(JsonElement element, HashSet<string> names)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                if (Str(element, RecordFields.Name) is { Length: > 0 } name
                    && element.TryGetProperty(RecordFields.Type, out _))
                {
                    names.Add(name);
                    var camel = Naming.Camel(name);
                    names.Add(camel);

                    if ((element.TryGetProperty(RecordFields.Identifies, out _)
                            || string.Equals(Str(element, RecordFields.Type), "id", StringComparison.Ordinal))
                        && !camel.EndsWith("Id", StringComparison.Ordinal))
                    {
                        names.Add(name + "Id");
                        names.Add(camel + "Id");
                    }
                }

                foreach (var property in element.EnumerateObject())
                {
                    CollectOutputNames(property.Value, names);
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    CollectOutputNames(item, names);
                }

                break;
        }
    }

    /// <summary>Joins names for a finding message, in ordinal order, or writes none for an empty set.</summary>
    /// <param name="names">The names to join.</param>
    /// <returns>The names joined by comma and space, or none when there are none.</returns>
    private static string JoinNames(IEnumerable<string> names)
    {
        var ordered = names.Order(StringComparer.Ordinal).ToList();

        return ordered.Count > 0 ? string.Join(", ", ordered) : "none";
    }
}
