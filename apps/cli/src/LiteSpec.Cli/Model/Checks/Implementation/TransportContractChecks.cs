using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Checks.Implementation.Handlers;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Readers.Dotnet.Backend;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>The transport contract checks: WebApi request, query string, route and response types carry the fields their use case declares over HTTP, a paged query answers with the paging envelope and reads bounded limit and cursor inputs, a module refusal problem catalog maps every declared refusal to its declared status, and an anonymous use case declares AllowAnonymous when the host fallback policy requires authentication.</summary>
/// <follows>litespec/core/backend-api#name-the-use-case-on-every-published-operation</follows>
/// <follows>litespec/core/backend-api#bind-route-identity-to-typed-identifiers</follows>
internal static class TransportContractChecks
{
    /// <summary>A FallbackPolicy property assignment: the name, then a single equals sign.</summary>
    private static readonly Regex FallbackAssignment = new("FallbackPolicy\\s*=(?!=)", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Runs the transport contract checks.</summary>
    /// <param name="model">The loaded project model that holds every record and the scanned code.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var source = new MessageFieldChecks.MessageSource(model);
        var endpointFiles = EndpointFiles(model);

        foreach (var useCase in HttpUseCases(model))
        {
            var hint = endpointFiles.TryGetValue(useCase.Id, out var files) && files.Count > 0 ? files[0] : useCase.File;
            CheckTransportFields(source, useCase, hint, findings);
            CheckPagingEnvelope(source, useCase, hint, findings);
        }

        CheckRefusalStatusDrift(model, findings);
        CheckAnonymousParity(model, findings);
    }

    /// <summary>The endpoint files that implement each use case, by use case identifier.</summary>
    /// <param name="model">The loaded project model that holds each scanned endpoint.</param>
    /// <returns>The distinct endpoint files per use case.</returns>
    private static Dictionary<string, List<string>> EndpointFiles(ProjectModel model)
    {
        var byUseCase = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var endpoint in model.Code.Endpoints
            .Where(endpoint => endpoint.UseCaseId.Length > 0)
            .OrderBy(endpoint => endpoint.File, StringComparer.Ordinal)
            .ThenBy(endpoint => endpoint.Line))
        {
            if (!byUseCase.TryGetValue(endpoint.UseCaseId, out var files))
            {
                files = [];
                byUseCase[endpoint.UseCaseId] = files;
            }

            if (!files.Contains(endpoint.File, StringComparer.Ordinal))
            {
                files.Add(endpoint.File);
            }
        }

        return byUseCase;
    }

    /// <summary>Every command or query use case reachable over HTTP: it declares an http block, an endpoint implements it, or a web entry point reaches it.</summary>
    /// <param name="model">The loaded project model that holds every record and entry point.</param>
    /// <returns>The HTTP-reachable use cases in identifier order.</returns>
    private static List<Record> HttpUseCases(ProjectModel model)
    {
        var endpointUseCases = new HashSet<string>(
            model.Code.Endpoints.Where(endpoint => endpoint.UseCaseId.Length > 0).Select(endpoint => endpoint.UseCaseId),
            StringComparer.Ordinal);
        var found = new List<Record>();

        foreach (var useCase in model.RecordsOfType(RecordTypes.UseCase)
            .Where(record => !record.Derived && record.Field(RecordFields.Kind) is "command" or "query")
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (HttpObject(useCase) is not null
                || endpointUseCases.Contains(useCase.Id)
                || ReachedViaWeb(model, useCase))
            {
                found.Add(useCase);
            }
        }

        return found;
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

    /// <summary>Reports each transport type that omits a declared HTTP input or output field.</summary>
    /// <param name="source">The backend source each transport type is read from.</param>
    /// <param name="useCase">The use case record holding the declared inputs and outputs.</param>
    /// <param name="hint">A file in the folder the transport types usually sit in.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckTransportFields(MessageFieldChecks.MessageSource source, Record useCase, string hint, List<Finding> findings)
    {
        var stem = Naming.Pascal(Naming.UseCaseStem(useCase.Id));
        var inputs = BodyInputs(useCase);

        CheckTransportType(source, useCase, hint, stem + "Request", inputs, "input", findings);
        CheckTransportType(source, useCase, hint, stem + "QueryString", inputs, "input", findings);
        CheckTransportType(source, useCase, hint, stem + "Route", RouteInputs(useCase), "input", findings);

        if (Paged(useCase))
        {
            CheckPagedResponseFields(source, useCase, hint, stem + "Response", findings);
        }
        else
        {
            CheckTransportType(source, useCase, hint, stem + "Response", OutputFields(useCase), "output", findings);
        }
    }

    /// <summary>Reports a paged query response whose item rows omit a declared row field, or which omits a declared list or direct output.</summary>
    /// <param name="source">The backend source the transport types are read from.</param>
    /// <param name="useCase">The use case record holding the declared outputs.</param>
    /// <param name="hint">A file in the folder the transport types usually sit in.</param>
    /// <param name="typeName">The response type name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPagedResponseFields(
        MessageFieldChecks.MessageSource source,
        Record useCase,
        string hint,
        string typeName,
        List<Finding> findings)
    {
        if (TransportOf(source, typeName, hint) is not { } response)
        {
            return;
        }

        var (direct, lists, rowFields) = PagedOutputFields(useCase);

        if (direct.Count == 0 && lists.Count == 0)
        {
            return;
        }

        var candidates = new List<Dictionary<string, string>> { response.Properties };

        foreach (var propertyType in response.Properties.Values)
        {
            if (GenericArgumentName(propertyType) is { } rowName
                && TransportOf(source, rowName, response.File) is { } row)
            {
                candidates.Add(row.Properties);
            }
        }

        var missing = new List<string>();

        void Require(string name, string type)
        {
            if (!candidates.Any(candidate => Carries(candidate, name, type))
                && !missing.Contains(name, StringComparer.Ordinal))
            {
                missing.Add(name);
            }
        }

        foreach (var (name, type) in direct)
        {
            Require(name, type);
        }

        foreach (var (name, type) in rowFields)
        {
            Require(name, type);
        }

        foreach (var list in lists)
        {
            if (!Carries(response.Properties, list, "list")
                && !response.Properties.ContainsKey("Items")
                && !missing.Contains(list, StringComparer.Ordinal))
            {
                missing.Add(list);
            }
        }

        if (missing.Count > 0)
        {
            findings.Add(new Finding(
                "transport-field-drift",
                $"Use case '{useCase.Id}' transport type '{typeName}' omits declared output field(s) {string.Join(", ", missing)}.",
                response.File,
                response.Line,
                SubjectOf(useCase)));
        }
    }

    /// <summary>The declared outputs of a paged query, split into direct fields, list fields, and the row fields nested in each list.</summary>
    /// <param name="useCase">The use case record holding the outputs.</param>
    /// <returns>The direct fields, the list field names, and the nested row fields, each in record order.</returns>
    private static (List<(string Name, string Type)> Direct, List<string> Lists, List<(string Name, string Type)> Rows) PagedOutputFields(Record useCase)
    {
        var direct = new List<(string Name, string Type)>();
        var lists = new List<string>();
        var rows = new List<(string Name, string Type)>();

        if (useCase.Raw.ValueKind != JsonValueKind.Object
            || !useCase.Raw.TryGetProperty(RecordFields.Outputs, out var outputs)
            || outputs.ValueKind != JsonValueKind.Object
            || !outputs.TryGetProperty(RecordFields.Include, out var include)
            || include.ValueKind != JsonValueKind.Object)
        {
            return (direct, lists, rows);
        }

        foreach (var group in include.EnumerateObject())
        {
            foreach (var (name, type) in FieldsIn(group.Value))
            {
                if (type == "list")
                {
                    lists.Add(name);
                }
                else
                {
                    direct.Add((name, type));
                }
            }

            foreach (var entry in GroupFieldEntries(group.Value))
            {
                if (Str(entry, RecordFields.Type) == "list"
                    && entry.TryGetProperty(RecordFields.Items, out var items)
                    && items.ValueKind == JsonValueKind.Object)
                {
                    rows.AddRange(FieldsIn(items));
                }
            }
        }

        return (direct, lists, rows);
    }

    /// <summary>The field entries of one output group, each with a name.</summary>
    /// <param name="group">The output group object.</param>
    /// <returns>The declared field entries in written order.</returns>
    private static List<JsonElement> GroupFieldEntries(JsonElement group) =>
        group.ValueKind == JsonValueKind.Object
        && group.TryGetProperty(RecordFields.Fields, out var array)
        && array.ValueKind == JsonValueKind.Array
            ? array.EnumerateArray()
                .Where(entry => entry.ValueKind == JsonValueKind.Object && Str(entry, RecordFields.Name) is { Length: > 0 })
                .ToList()
            : [];

    /// <summary>The simple name of a generic type argument as written, such as the row type of a list property, or null when the type carries none.</summary>
    /// <param name="type">The type as written.</param>
    /// <returns>The simple argument name, or null.</returns>
    private static string? GenericArgumentName(string type)
    {
        var open = type.IndexOf('<');
        var close = type.LastIndexOf('>');

        if (open < 0 || close <= open)
        {
            return null;
        }

        return SimpleTypeName(type[(open + 1)..close]);
    }

    /// <summary>Reports one transport type when it omits a declared field, or reports nothing while the type does not exist.</summary>
    /// <param name="source">The backend source the transport type is read from.</param>
    /// <param name="useCase">The use case record holding the declared fields.</param>
    /// <param name="hint">A file in the folder the transport type usually sits in.</param>
    /// <param name="typeName">The transport type name.</param>
    /// <param name="expected">The declared fields with their record types, in record order.</param>
    /// <param name="label">The field label the finding names: input or output.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckTransportType(
        MessageFieldChecks.MessageSource source,
        Record useCase,
        string hint,
        string typeName,
        List<(string Name, string Type)> expected,
        string label,
        List<Finding> findings)
    {
        if (expected.Count == 0 || TransportOf(source, typeName, hint) is not { } transport)
        {
            return;
        }

        var missing = new List<string>();

        foreach (var (name, type) in expected)
        {
            if (!Carries(transport.Properties, name, type) && !missing.Contains(name, StringComparer.Ordinal))
            {
                missing.Add(name);
            }
        }

        if (missing.Count > 0)
        {
            findings.Add(new Finding(
                "transport-field-drift",
                $"Use case '{useCase.Id}' transport type '{typeName}' omits declared {label} field(s) {string.Join(", ", missing)}.",
                transport.File,
                transport.Line,
                SubjectOf(useCase)));
        }
    }

    /// <summary>Decides whether a property set carries the field a record declares, under its PascalCase name or its identity name.</summary>
    /// <param name="properties">The carried properties by name.</param>
    /// <param name="name">The declared field name as written.</param>
    /// <param name="type">The declared record type.</param>
    /// <returns>True when a property carries the field; otherwise false.</returns>
    private static bool Carries(Dictionary<string, string> properties, string name, string type)
    {
        var expected = Naming.Pascal(name);

        if (properties.ContainsKey(expected))
        {
            return true;
        }

        return type == "id"
            && !expected.EndsWith("Id", StringComparison.Ordinal)
            && properties.ContainsKey(expected + "Id");
    }

    /// <summary>Reports a paged query whose response lacks the paging envelope or whose query string omits bounded limit and cursor inputs.</summary>
    /// <param name="source">The backend source each transport type is read from.</param>
    /// <param name="useCase">The use case record holding the paging declaration.</param>
    /// <param name="hint">A file in the folder the transport types usually sit in.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPagingEnvelope(MessageFieldChecks.MessageSource source, Record useCase, string hint, List<Finding> findings)
    {
        if (useCase.Field(RecordFields.Kind) != "query" || !Paged(useCase))
        {
            return;
        }

        var stem = Naming.Pascal(Naming.UseCaseStem(useCase.Id));

        if (TransportOf(source, stem + "Response", hint) is { } response && !HasPagingEnvelope(source, response))
        {
            findings.Add(new Finding(
                "paging-envelope-missing",
                $"Use case '{useCase.Id}' response type '{stem}Response' lacks the paging envelope: it must carry 'items' and a 'page' with 'limit', 'nextCursor' and 'hasMore'.",
                response.File,
                response.Line,
                SubjectOf(useCase)));
        }

        if (TransportOf(source, stem + "QueryString", hint) is { } queryString)
        {
            var missing = new List<string>();

            if (!queryString.Properties.ContainsKey("Limit"))
            {
                missing.Add("limit");
            }

            if (!queryString.Properties.ContainsKey("Cursor") && !queryString.Properties.ContainsKey("After"))
            {
                missing.Add("cursor");
            }

            if (missing.Count > 0)
            {
                findings.Add(new Finding(
                    "paging-envelope-missing",
                    $"Use case '{useCase.Id}' query string type '{stem}QueryString' omits bounded paging input(s) {string.Join(", ", missing)}.",
                    queryString.File,
                    queryString.Line,
                    SubjectOf(useCase)));
            }
        }
    }

    /// <summary>Decides whether a response type carries items and a nested page object holding limit, nextCursor and hasMore. Flat page members on the response do not satisfy the envelope.</summary>
    /// <param name="source">The backend source the page type is read from.</param>
    /// <param name="response">The response type with its properties.</param>
    /// <returns>True when the response carries the paging envelope; otherwise false.</returns>
    private static bool HasPagingEnvelope(
        MessageFieldChecks.MessageSource source,
        TransportType response)
    {
        if (!response.Properties.ContainsKey("Items"))
        {
            return false;
        }

        return response.Properties.TryGetValue("Page", out var pageType)
            && SimpleTypeName(pageType) is { } pageName
            && TransportOf(source, pageName, response.File) is { } page
            && page.Properties.ContainsKey("Limit")
            && page.Properties.ContainsKey("NextCursor")
            && page.Properties.ContainsKey("HasMore");
    }

    /// <summary>One transport type as read from the backend source: its file, its declaration line and its properties by name with their types as written.</summary>
    /// <param name="File">The file declaring the type.</param>
    /// <param name="Line">The 1-based declaration line.</param>
    /// <param name="Properties">The carried properties by name with their types as written.</param>
    private sealed record TransportType(string File, int Line, Dictionary<string, string> Properties);

    /// <summary>Reads one transport type from the backend source, or null while no file declares it.</summary>
    /// <param name="source">The backend source the type is read from.</param>
    /// <param name="typeName">The simple type name.</param>
    /// <param name="hint">A file in the folder the type usually sits in.</param>
    /// <returns>The transport type, or null when it does not exist or declares no properties to judge.</returns>
    private static TransportType? TransportOf(MessageFieldChecks.MessageSource source, string typeName, string hint)
    {
        var files = source.FilesOf(typeName, hint);

        if (files.Count == 0)
        {
            return null;
        }

        var parts = files.SelectMany(file => source.TypesIn(file, typeName)).ToList();

        if (parts.Count == 0)
        {
            return null;
        }

        var properties = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (_, declared) in parts)
        {
            foreach (var property in MessageProperties.Of(declared))
            {
                properties.TryAdd(property.Name, property.Type);
            }
        }

        var first = parts[0];
        var line = first.Tree.GetLineSpan(first.Declared.Span).StartLinePosition.Line + 1;

        return new TransportType(files[0], line, properties);
    }

    /// <summary>The simple name of a type as written, without qualification, generic arguments or nullability, or null for a primitive.</summary>
    /// <param name="type">The type as written.</param>
    /// <returns>The simple type name, or null when none can be read.</returns>
    private static string? SimpleTypeName(string type)
    {
        var name = type.Trim().TrimEnd('?', '!');

        if (name.StartsWith("global::", StringComparison.Ordinal))
        {
            name = name["global::".Length..];
        }

        var generic = name.IndexOf('<');

        if (generic >= 0)
        {
            name = name[..generic];
        }

        var dot = name.LastIndexOf('.');
        var simple = dot >= 0 ? name[(dot + 1)..] : name;

        return simple.Length > 0 && simple != "string" && simple != "object" ? simple : null;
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

    /// <summary>Whether the use case pages its rows: it declares paging with a mode other than none.</summary>
    /// <param name="useCase">The use case record holding the paging.</param>
    /// <returns>True when the use case pages its rows.</returns>
    private static bool Paged(Record useCase) =>
        useCase.Raw.ValueKind == JsonValueKind.Object
        && useCase.Raw.TryGetProperty(RecordFields.Paging, out var paging)
        && paging.ValueKind == JsonValueKind.Object
        && Str(paging, RecordFields.Mode) is { Length: > 0 } mode
        && mode != "none";

    /// <summary>The placeholder names a route template declares, in declaration order without duplicates, without inline constraints.</summary>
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

            var token = route[(index + 1)..end];
            var colon = token.IndexOf(':');
            var name = colon >= 0 ? token[..colon] : token;

            if (name.Length > 0 && !found.Contains(name, StringComparer.Ordinal))
            {
                found.Add(name);
            }

            index = end + 1;
        }

        return found;
    }

    /// <summary>The declared fields of one input or output array: each entry with a name, with its type.</summary>
    /// <param name="array">The contract array.</param>
    /// <returns>The declared fields with their record types, in written order.</returns>
    private static List<(string Name, string Type)> FieldsOf(JsonElement array)
    {
        var fields = new List<(string Name, string Type)>();

        foreach (var entry in array.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.Object && Str(entry, RecordFields.Name) is { Length: > 0 } name)
            {
                fields.Add((name, Str(entry, RecordFields.Type) ?? ""));
            }
        }

        return fields;
    }

    /// <summary>The declared fields of one output group, or an empty list while the group states no fields array.</summary>
    /// <param name="group">The output group object.</param>
    /// <returns>The declared fields with their record types, in written order.</returns>
    private static List<(string Name, string Type)> FieldsIn(JsonElement group) =>
        group.ValueKind == JsonValueKind.Object
        && group.TryGetProperty(RecordFields.Fields, out var array)
        && array.ValueKind == JsonValueKind.Array
            ? FieldsOf(array)
            : [];

    /// <summary>The names the route binds: each route placeholder, and each caller identity input that names the aggregate it identifies.</summary>
    /// <param name="useCase">The use case record holding the route and inputs.</param>
    /// <returns>The route-bound input names.</returns>
    private static HashSet<string> RouteBoundNames(Record useCase)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        if (HttpObject(useCase) is { } http && Str(http, RecordFields.Route) is { Length: > 0 } route)
        {
            foreach (var placeholder in Placeholders(route))
            {
                names.Add(placeholder);
            }
        }

        foreach (var input in useCase.Objects(RecordFields.Inputs))
        {
            if (Str(input, RecordFields.Name) is { Length: > 0 } name
                && Str(input, RecordFields.Type) == "id"
                && (Str(input, RecordFields.Origin) ?? "caller") == "caller"
                && Str(input, RecordFields.Identifies) is { Length: > 0 })
            {
                names.Add(name);
            }
        }

        return names;
    }

    /// <summary>The inputs the request body or query string carries: caller inputs that are not route identities and never server-derived.</summary>
    /// <param name="useCase">The use case record holding the inputs.</param>
    /// <returns>The HTTP-bound input fields, in record order.</returns>
    private static List<(string Name, string Type)> BodyInputs(Record useCase)
    {
        var routeBound = RouteBoundNames(useCase);
        var bound = new List<(string Name, string Type)>();

        foreach (var input in useCase.Objects(RecordFields.Inputs))
        {
            if (Str(input, RecordFields.Name) is not { Length: > 0 } name)
            {
                continue;
            }

            var origin = Str(input, RecordFields.Origin) ?? "caller";

            if (origin is "verified-claim" or "derived" || routeBound.Contains(name))
            {
                continue;
            }

            bound.Add((name, Str(input, RecordFields.Type) ?? ""));
        }

        return bound;
    }

    /// <summary>The inputs the route carries: each route placeholder with the input that declares it, or as an identity while none does.</summary>
    /// <param name="useCase">The use case record holding the route and inputs.</param>
    /// <returns>The route-bound input fields, in route order.</returns>
    private static List<(string Name, string Type)> RouteInputs(Record useCase)
    {
        var bound = new List<(string Name, string Type)>();

        if (HttpObject(useCase) is not { } http || Str(http, RecordFields.Route) is not { Length: > 0 } route)
        {
            return bound;
        }

        var inputs = useCase.Objects(RecordFields.Inputs);

        foreach (var placeholder in Placeholders(route))
        {
            var declared = inputs.FirstOrDefault(input => Str(input, RecordFields.Name) == placeholder);
            bound.Add((placeholder, declared.ValueKind == JsonValueKind.Object ? Str(declared, RecordFields.Type) ?? "id" : "id"));
        }

        return bound;
    }

    /// <summary>The output fields of a use case: the command output fields, or every query output group flattened in record order.</summary>
    /// <param name="useCase">The use case record holding the outputs.</param>
    /// <returns>The declared output fields, in record order.</returns>
    private static List<(string Name, string Type)> OutputFields(Record useCase)
    {
        var fields = new List<(string Name, string Type)>();

        if (useCase.Raw.ValueKind != JsonValueKind.Object
            || !useCase.Raw.TryGetProperty(RecordFields.Outputs, out var outputs))
        {
            return fields;
        }

        if (useCase.Field(RecordFields.Kind) == "query")
        {
            if (outputs.ValueKind == JsonValueKind.Object
                && outputs.TryGetProperty(RecordFields.Include, out var include)
                && include.ValueKind == JsonValueKind.Object)
            {
                foreach (var group in include.EnumerateObject())
                {
                    fields.AddRange(FieldsIn(group.Value));
                }
            }

            return fields;
        }

        return outputs.ValueKind == JsonValueKind.Array ? FieldsOf(outputs) : fields;
    }

    /// <summary>Every backend C# file the model read, in file order.</summary>
    /// <param name="model">The loaded project model that holds the backend trees and roots.</param>
    /// <returns>The backend files.</returns>
    private static List<string> BackendFiles(ProjectModel model)
    {
        if (model.SourceTrees.Count > 0)
        {
            return model.SourceTrees.Keys
                .Where(file => file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                .OrderBy(file => file, StringComparer.Ordinal)
                .ToList();
        }

        var files = new List<string>();

        foreach (var root in SourceRoots.BackendRoots(model.Config))
        {
            foreach (var file in SourceTree.Files(root, ".cs"))
            {
                if (!files.Contains(file, StringComparer.Ordinal))
                {
                    files.Add(file);
                }
            }
        }

        files.Sort(StringComparer.Ordinal);

        return files;
    }

    /// <summary>The full text of one backend file, or an empty string while it does not read.</summary>
    /// <param name="model">The loaded project model that holds the backend trees.</param>
    /// <param name="cache">The texts read so far, by file.</param>
    /// <param name="file">The file to read.</param>
    /// <returns>The file text.</returns>
    private static string TextOf(ProjectModel model, Dictionary<string, string> cache, string file)
    {
        if (!cache.TryGetValue(file, out var text))
        {
            text = SyntaxTreeCache.GetOrParse(model, file)?.GetText().ToString() ?? "";
            cache[file] = text;
        }

        return text;
    }

    /// <summary>Reports each declared refusal a contributing module catalog omits, and each catalog status that disagrees with the refusal declaration.</summary>
    /// <param name="model">The loaded project model that holds every refusal set and the scanned code.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckRefusalStatusDrift(ProjectModel model, List<Finding> findings)
    {
        if (model.RefusalSets.Count == 0)
        {
            return;
        }

        var categories = RefusalCategories(model);
        var declaredByCode = new Dictionary<string, LiteSpec.Cli.Model.Refusals.RefusalEntry>(StringComparer.Ordinal);

        foreach (var entry in model.RefusalSets)
        {
            declaredByCode.TryAdd(entry.Code, entry);
        }

        var (contributing, catalog) = RefusalProblemCatalog(model);

        if (contributing.Count == 0)
        {
            return;
        }

        // The per-module loop and the catalog-wide loop below judge the same mapped
        // entry; a conflict is reported once, never twice.
        var reported = new HashSet<string>(StringComparer.Ordinal);

        string ConflictKey(Finding finding) =>
            $"{finding.Code}|{finding.Path}|{finding.Line}|{finding.Message}";

        foreach (var moduleFolder in contributing.Keys.Order(StringComparer.Ordinal))
        {
            var (file, line) = contributing[moduleFolder];
            var declared = model.RefusalSets
                .Where(entry => SameName(entry.Module, moduleFolder))
                .OrderBy(entry => entry.Code, StringComparer.Ordinal)
                .ToList();

            if (declared.Count == 0)
            {
                continue;
            }

            var mapped = new Dictionary<string, CatalogEntry>(StringComparer.Ordinal);

            foreach (var entry in catalog)
            {
                var owner = entry.Module ?? CodeHome(entry.Code);

                if (SameName(owner, declared[0].Module))
                {
                    mapped.TryAdd(entry.Code, entry);
                }
            }

            foreach (var entry in declared)
            {
                if (!mapped.TryGetValue(entry.Code, out var mappedEntry))
                {
                    findings.Add(new Finding(
                        "refusal-status-drift",
                        $"Module '{entry.Module}' refusal problem catalog omits declared refusal '{entry.Code}'.",
                        file,
                        line,
                        null));
                }
                else if (StatusConflict(entry, mappedEntry, categories) is { } conflict
                    && reported.Add(ConflictKey(conflict)))
                {
                    findings.Add(conflict);
                }
            }
        }

        foreach (var entry in catalog)
        {
            if (entry.Status is { } actual
                && declaredByCode.TryGetValue(entry.Code, out var declaredEntry)
                && ExpectedStatus(declaredEntry, categories) is { } expected
                && actual != expected)
            {
                var conflict = new Finding(
                    "refusal-status-drift",
                    $"Module '{declaredEntry.Module}' refusal problem catalog maps refusal '{entry.Code}' to status {actual}, but the refusal declares status {expected}.",
                    entry.File,
                    entry.Line,
                    null);

                if (reported.Add(ConflictKey(conflict)))
                {
                    findings.Add(conflict);
                }
            }
        }
    }

    /// <summary>The status conflict one mapped refusal raises, or null when its catalog status matches the declaration.</summary>
    /// <param name="declared">The declared refusal.</param>
    /// <param name="mapped">The catalog entry for the refusal.</param>
    /// <param name="categories">The refusal category by code.</param>
    /// <returns>The drift finding, or null when no conflict can be judged.</returns>
    private static Finding? StatusConflict(
        LiteSpec.Cli.Model.Refusals.RefusalEntry declared,
        CatalogEntry mapped,
        Dictionary<string, string> categories) =>
        mapped.Status is { } actual && ExpectedStatus(declared, categories) is { } expected && actual != expected
            ? new Finding(
                "refusal-status-drift",
                $"Module '{declared.Module}' refusal problem catalog maps refusal '{declared.Code}' to status {actual}, but the refusal declares status {expected}.",
                mapped.File,
                mapped.Line,
                null)
            : null;

    /// <summary>The HTTP status a declared refusal requires: its stated status, else the status its category decides.</summary>
    /// <param name="entry">The declared refusal.</param>
    /// <param name="categories">The refusal category by code.</param>
    /// <returns>The required status, or null when the refusal states neither.</returns>
    private static int? ExpectedStatus(LiteSpec.Cli.Model.Refusals.RefusalEntry entry, Dictionary<string, string> categories) =>
        entry.Status ?? (categories.TryGetValue(entry.Code, out var category) ? CategoryStatusOf(category) : null);

    /// <summary>The HTTP status a refusal category decides.</summary>
    /// <param name="category">The refusal category as written.</param>
    /// <returns>The status, or null for an unknown category.</returns>
    private static int? CategoryStatusOf(string category) => category switch
    {
        "not-found" => 404,
        "conflict" => 409,
        "forbidden" => 403,
        "invalid-input" => 400,
        "precondition" => 422,
        "gone" => 410,
        "rate-limited" => 429,
        "unavailable" => 503,
        _ => null,
    };

    /// <summary>The refusal category each declared refusal states, by refusal code, read from the refusal set files.</summary>
    /// <param name="model">The loaded project model that holds the behavior folder.</param>
    /// <returns>The category by refusal code.</returns>
    private static Dictionary<string, string> RefusalCategories(ProjectModel model)
    {
        var categories = new Dictionary<string, string>(StringComparer.Ordinal);
        var modules = Path.Combine(model.Config.BehaviorDocs, "modules");

        if (!Directory.Exists(modules))
        {
            return categories;
        }

        List<string> files;

        try
        {
            files = Directory.EnumerateFiles(modules, "refusals.yaml", SearchOption.AllDirectories)
                .OrderBy(file => file, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return categories;
        }

        foreach (var file in files)
        {
            JsonText root;

            try
            {
                root = YamlText.Parse(File.ReadAllText(file));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonTextException)
            {
                continue;
            }

            if (root.Kind != JsonKind.Object
                || !root.TryGetProperty(RecordFields.Refusals, out var list)
                || list.Kind != JsonKind.Array)
            {
                continue;
            }

            foreach (var item in list.Items)
            {
                var id = TextOf(item, RecordFields.Id);
                var category = TextOf(item, RecordFields.Category);

                if (id is { Length: > 0 } refusal && category is { Length: > 0 }
                    && Identifiers.TrySplit(refusal, out _, out var home, out var name)
                    && home is { Length: > 0 } && name.Length > 0)
                {
                    categories.TryAdd(home + "." + name, category);
                }
            }
        }

        return categories;
    }

    /// <summary>The string value of one property on a refusal set entry, or null when it holds none.</summary>
    /// <param name="item">The refusal set entry being read.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The property string, or null.</returns>
    private static string? TextOf(JsonText item, string name) =>
        item.TryGetProperty(name, out var value) ? value.GetString() : null;

    /// <summary>One refusal problem catalog entry as written: its module folder, its refusal code, its mapped status and its place.</summary>
    /// <param name="Module">The module folder holding the entry, or null outside the module layout.</param>
    /// <param name="Code">The refusal code the entry maps.</param>
    /// <param name="Status">The HTTP status the entry maps, or null when none can be read.</param>
    /// <param name="File">The file holding the entry.</param>
    /// <param name="Line">The 1-based line of the entry.</param>
    private sealed record CatalogEntry(string? Module, string Code, int? Status, string File, int Line);

    /// <summary>Reads every refusal problem catalog contribution: the modules that contribute one, with their method place, and each mapped refusal.</summary>
    /// <param name="model">The loaded project model that holds the backend trees and roots.</param>
    /// <returns>The contributing modules by folder with their method place, and each catalog entry in file order.</returns>
    private static (Dictionary<string, (string File, int Line)> Contributing, List<CatalogEntry> Entries) RefusalProblemCatalog(ProjectModel model)
    {
        var contributing = new Dictionary<string, (string File, int Line)>(StringComparer.Ordinal);
        var entries = new List<CatalogEntry>();
        var files = BackendFiles(model);
        var trees = new Dictionary<string, SyntaxTree>(StringComparer.Ordinal);

        foreach (var file in files)
        {
            if (SyntaxTreeCache.GetOrParse(model, file) is { } tree)
            {
                trees[file] = tree;
            }
        }

        var (byMember, byField) = StringConstants(trees);

        foreach (var file in files)
        {
            if (!trees.TryGetValue(file, out var tree))
            {
                continue;
            }

            var module = SourceRoots.ModulePath(model.Config, file) is { Length: > 0 } segments ? segments[0] : null;
            var root = tree.GetRoot();

            foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>()
                .Where(candidate => candidate.Identifier.ValueText == "ContributeRefusalProblems"))
            {
                if (module is not null)
                {
                    var line = tree.GetLineSpan(method.Span).StartLinePosition.Line + 1;
                    contributing.TryAdd(module, (file, line));
                }

                foreach (var invocation in method.DescendantNodes().OfType<InvocationExpressionSyntax>())
                {
                    var called = CalledName(invocation);

                    if (called is not ("Replace" or "Map" or "Add") || invocation.ArgumentList.Arguments.Count < 2)
                    {
                        continue;
                    }

                    if (ResolveCode(invocation.ArgumentList.Arguments[0].Expression, byMember, byField) is not { } code)
                    {
                        continue;
                    }

                    var status = ResolveStatus(invocation.ArgumentList.Arguments[1].Expression);
                    var line = tree.GetLineSpan(invocation.Span).StartLinePosition.Line + 1;
                    entries.Add(new CatalogEntry(module, code, status, file, line));
                }
            }
        }

        return (contributing, entries);
    }

    /// <summary>The string constants the backend source declares: by owning type and member, and by member name while one value holds the name.</summary>
    /// <param name="trees">The parsed backend trees by file.</param>
    /// <returns>The constants by member and by field name.</returns>
    private static (Dictionary<string, string> ByMember, Dictionary<string, string> ByField) StringConstants(Dictionary<string, SyntaxTree> trees)
    {
        var byMember = new Dictionary<string, string>(StringComparer.Ordinal);
        var byField = new Dictionary<string, string>(StringComparer.Ordinal);
        var ambiguous = new HashSet<string>(StringComparer.Ordinal);

        foreach (var tree in trees.Values)
        {
            foreach (var declared in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                foreach (var field in declared.Members.OfType<FieldDeclarationSyntax>())
                {
                    if (!field.Modifiers.Any(SyntaxKind.ConstKeyword))
                    {
                        continue;
                    }

                    foreach (var variable in field.Declaration.Variables)
                    {
                        if (variable.Initializer?.Value is not LiteralExpressionSyntax literal
                            || literal.Token.Value is not string value)
                        {
                            continue;
                        }

                        byMember.TryAdd(declared.Identifier.ValueText + "." + variable.Identifier.ValueText, value);

                        if (ambiguous.Contains(variable.Identifier.ValueText))
                        {
                            continue;
                        }

                        if (byField.TryGetValue(variable.Identifier.ValueText, out var held)
                            && !string.Equals(held, value, StringComparison.Ordinal))
                        {
                            byField.Remove(variable.Identifier.ValueText);
                            ambiguous.Add(variable.Identifier.ValueText);
                        }
                        else
                        {
                            byField.TryAdd(variable.Identifier.ValueText, value);
                        }
                    }
                }
            }
        }

        return (byMember, byField);
    }

    /// <summary>The name an invocation calls, or null when it calls no name.</summary>
    /// <param name="invocation">The invocation to read.</param>
    /// <returns>The called name, or null.</returns>
    private static string? CalledName(InvocationExpressionSyntax invocation) =>
        invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
            IdentifierNameSyntax plain => plain.Identifier.ValueText,
            _ => null,
        };

    /// <summary>Resolves the refusal code an expression states: a literal, or a constant member that carries the code.</summary>
    /// <param name="expression">The code argument as written.</param>
    /// <param name="byMember">The string constants by owning type and member.</param>
    /// <param name="byField">The string constants by member name.</param>
    /// <returns>The refusal code, or null when none can be read.</returns>
    private static string? ResolveCode(ExpressionSyntax expression, Dictionary<string, string> byMember, Dictionary<string, string> byField)
    {
        var current = expression;

        while (current is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized.Expression;
        }

        if (current is LiteralExpressionSyntax literal && literal.Token.Value is string text)
        {
            return text;
        }

        if (current is MemberAccessExpressionSyntax member)
        {
            var memberName = member.Name.Identifier.ValueText;
            var owner = member.Expression.ToString().Trim();

            if (byMember.TryGetValue(owner + "." + memberName, out var owned))
            {
                return owned;
            }

            if (byMember.TryGetValue(member.ToString().Trim(), out var written))
            {
                return written;
            }

            return byField.TryGetValue(memberName, out var carried) ? carried : null;
        }

        return current is IdentifierNameSyntax plain && byField.TryGetValue(plain.Identifier.ValueText, out var field)
            ? field
            : null;
    }

    /// <summary>Resolves the HTTP status an expression states: a StatusCodes member or a numeric literal.</summary>
    /// <param name="expression">The status argument as written.</param>
    /// <returns>The status, or null when none can be read.</returns>
    private static int? ResolveStatus(ExpressionSyntax expression)
    {
        var current = expression;

        while (current is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized.Expression;
        }

        if (current is LiteralExpressionSyntax literal
            && int.TryParse(literal.Token.ValueText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
        {
            return number;
        }

        if (current is MemberAccessExpressionSyntax member)
        {
            var name = member.Name.Identifier.ValueText;

            if (name.StartsWith("Status", StringComparison.Ordinal) && name.Length > "Status".Length)
            {
                var digits = name["Status".Length..];
                var count = 0;

                while (count < digits.Length && char.IsDigit(digits[count]))
                {
                    count++;
                }

                if (count > 0
                    && int.TryParse(digits[..count], NumberStyles.Integer, CultureInfo.InvariantCulture, out var status))
                {
                    return status;
                }
            }
        }

        return null;
    }

    /// <summary>The home part of a refusal code: the text before its first dot, or the code itself.</summary>
    /// <param name="code">The refusal code.</param>
    /// <returns>The code home.</returns>
    private static string CodeHome(string code)
    {
        var dot = code.IndexOf('.');

        return dot > 0 ? code[..dot] : code;
    }

    /// <summary>Whether two module names spell one name: case, hyphens and underscores ignored.</summary>
    /// <param name="left">The first name.</param>
    /// <param name="right">The second name.</param>
    /// <returns>True when the names match under that spelling rule.</returns>
    private static bool SameName(string left, string right) =>
        string.Equals(NormalizedName(left), NormalizedName(right), StringComparison.Ordinal);

    /// <summary>Normalizes a module name for comparison: lowered, with hyphens and underscores removed.</summary>
    /// <param name="name">The name to normalize.</param>
    /// <returns>The normalized name.</returns>
    private static string NormalizedName(string name) =>
        name.Replace("-", "", StringComparison.Ordinal).Replace("_", "", StringComparison.Ordinal).ToLowerInvariant();

    /// <summary>Reports each anonymous use case whose endpoint declares no AllowAnonymous while the host fallback policy requires authentication.</summary>
    /// <param name="model">The loaded project model that holds every record and the scanned code.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckAnonymousParity(ProjectModel model, List<Finding> findings)
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        var backendTexts = BackendFiles(model)
            .Select(file => TextOf(model, texts, file))
            .ToList();

        // The fallback may be set through SetFallbackPolicy or assigned through the
        // FallbackPolicy property, and the authenticated requirement may stand in
        // another host file, so the two halves are judged across every backend file.
        var fallback = backendTexts.Any(text => text.Contains("RequireAuthenticatedUser", StringComparison.Ordinal))
            && backendTexts.Any(text => text.Contains("SetFallbackPolicy", StringComparison.Ordinal)
                || FallbackAssignment.IsMatch(text));

        if (!fallback)
        {
            return;
        }

        foreach (var useCase in model.RecordsOfType(RecordTypes.UseCase)
            .Where(record => !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (useCase.Raw.ValueKind != JsonValueKind.Object
                || !useCase.Raw.TryGetProperty(RecordFields.Access, out var access)
                || access.ValueKind != JsonValueKind.Object
                || Str(access, RecordFields.Grant) != "anonymous")
            {
                continue;
            }

            var endpoints = model.Code.Endpoints
                .Where(endpoint => endpoint.UseCaseId == useCase.Id)
                .OrderBy(endpoint => endpoint.File, StringComparer.Ordinal)
                .ThenBy(endpoint => endpoint.Line)
                .ToList();

            foreach (var file in endpoints.Select(endpoint => endpoint.File).Distinct(StringComparer.Ordinal))
            {
                if (TextOf(model, texts, file).Contains("AllowAnonymous", StringComparison.Ordinal))
                {
                    continue;
                }

                var endpoint = endpoints.First(candidate => candidate.File == file);
                findings.Add(new Finding(
                    "operation-use-case-drift",
                    $"Use case '{useCase.Id}' declares access anonymous, but its endpoint in '{file}' declares no AllowAnonymous while the host fallback policy requires authentication.",
                    endpoint.File,
                    endpoint.Line,
                    useCase.Id));
            }
        }
    }
}
