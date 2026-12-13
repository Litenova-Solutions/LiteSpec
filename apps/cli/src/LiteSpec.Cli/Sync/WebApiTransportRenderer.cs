using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Scaffold;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the WebApi transport files of every HTTP-reachable use case: the
///     request model from its HTTP-bound inputs, the response model from its
///     outputs, and the endpoint contract holding its method, route pattern,
///     success status and declared permission and refusal constants. A use case
///     is reachable over HTTP when it declares an <c>http</c> block or a web
///     entry point reaches it, matching the HTTP resolution the scaffold plan
///     uses. Server-derived inputs never travel in the request: an input the
///     endpoint mints from the clock or reads from the verified session stays
///     out, as do the identities the route binds. A hand-written transport file
///     in the same folder suppresses the generated file of the same name, so
///     consumer code never meets two declarations of one type.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class WebApiTransportRenderer
{
    /// <summary>One field of a request or response model: its name as written, its meaning, the C# type it renders as, the identifies value behind a typed identifier, and the nested record it carries when it is an object or a list of rows.</summary>
    /// <param name="Name">The field name as written, such as shelf.</param>
    /// <param name="Meaning">The meaning the record states for the field.</param>
    /// <param name="CSharpType">The C# type the field renders as, such as string or CopyId.</param>
    /// <param name="Identifies">The identifies value behind a typed identifier field, or null when the field identifies nothing.</param>
    /// <param name="NestedName">The simple name of the nested record the field carries, or null when it carries none.</param>
    /// <param name="NestedFields">The fields of the nested record the field carries, or null when it carries none.</param>
    private sealed record TransportField(
        string Name,
        string Meaning,
        string CSharpType,
        string? Identifies = null,
        string? NestedName = null,
        IReadOnlyList<TransportField>? NestedFields = null);

    /// <summary>
    ///     Collects the generated transport files of every HTTP-reachable use case, in
    ///     identifier order: the request model when the use case has HTTP-bound inputs
    ///     and no hand-written request file stands in its Requests folder, the response
    ///     model when it declares outputs and no hand-written response file stands in
    ///     its Responses folder, and the endpoint contract when no hand-written
    ///     contract file stands in its WebApi folder. The folder of each file is the
    ///     WebApi folder of the use case the scaffold renders, under the aggregate
    ///     plural folder when an aggregate holds the use case.
    /// </summary>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="target">The validated webapi-transport sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    public static void Collect(ProjectModel model, SyncTarget target, List<SyncPlan.SyncedFile> files)
    {
        foreach (var record in model.Records
            .Where(candidate => candidate.Type == RecordTypes.UseCase && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            var kind = record.Field(RecordFields.Kind);

            if (kind is not ("command" or "query"))
            {
                continue;
            }

            if (!Identifiers.TrySplit(record.Id, out _, out var module, out var useCaseName)
                || module is null
                || useCaseName.Length == 0)
            {
                continue;
            }

            if (!IsHttpReachable(model, record))
            {
                continue;
            }

            var stem = Naming.Pascal(useCaseName);
            var segment = AggregateSegmentOf(model, record);
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var webNamespace = segment is null
                ? $"{moduleNamespace}.WebApi.{stem}"
                : $"{moduleNamespace}.WebApi.{segment}.{stem}";
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var webFolder = segment is null
                ? Path.Combine(moduleFolder, "WebApi", stem)
                : Path.Combine(moduleFolder, "WebApi", segment, stem);
            var requestsFolder = Path.Combine(webFolder, "Requests");
            var responsesFolder = Path.Combine(webFolder, "Responses");

            if (HttpBoundInputs(record).Count > 0
                && !File.Exists(Path.Combine(requestsFolder, stem + "Request.cs")))
            {
                files.Add(new SyncPlan.SyncedFile(
                    Path.Combine(requestsFolder, stem + "Request.generated.cs"),
                    RenderRequestDotnet(record, stem, webNamespace + ".Requests", target.Namespace)));
            }

            if (OutputNodes(record).Count > 0
                && !File.Exists(Path.Combine(responsesFolder, stem + "Response.cs")))
            {
                files.Add(new SyncPlan.SyncedFile(
                    Path.Combine(responsesFolder, stem + "Response.generated.cs"),
                    RenderResponseDotnet(record, stem, webNamespace + ".Responses", target.Namespace)));
            }

            if (!File.Exists(Path.Combine(webFolder, stem + "EndpointContract.cs")))
            {
                files.Add(new SyncPlan.SyncedFile(
                    Path.Combine(webFolder, stem + "EndpointContract.generated.cs"),
                    RenderEndpointContractDotnet(model, record, stem, webNamespace)));
            }
        }
    }

    /// <summary>Renders the request model of one HTTP-reachable use case from its HTTP-bound inputs: the caller inputs that are not route identities and not server-derived.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="requestNamespace">The C# namespace of the Requests folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderRequestDotnet(Record useCase, string stem, string requestNamespace, string targetNamespace)
    {
        var typeName = stem + "Request";
        var title = useCase.Title.Length > 0 ? useCase.Title : useCase.Id;

        return RenderRecordDotnet(
            useCase,
            typeName,
            requestNamespace,
            targetNamespace,
            FieldsOf(HttpBoundInputs(useCase), typeName, defaultRequired: false),
            title + " over HTTP.");
    }

    /// <summary>Renders the response model of one HTTP-reachable use case from its outputs: the command output fields, or every query output group flattened in record order.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="responseNamespace">The C# namespace of the Responses folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderResponseDotnet(Record useCase, string stem, string responseNamespace, string targetNamespace)
    {
        var typeName = stem + "Response";
        var title = useCase.Title.Length > 0 ? useCase.Title : useCase.Id;

        return RenderRecordDotnet(
            useCase,
            typeName,
            responseNamespace,
            targetNamespace,
            FieldsOf(OutputNodes(useCase), typeName, defaultRequired: true),
            title + " answer over HTTP.");
    }

    /// <summary>
    ///     Renders the endpoint contract of one HTTP-reachable use case as C#: a static
    ///     partial class holding the HTTP method, the route pattern with each route
    ///     identity as a parameter, the success status, and one nested constant class
    ///     per declared permission and refusal, so a Minimal API endpoint binds the
    ///     compiled constants instead of repeating magic strings.
    /// </summary>
    /// <param name="model">The built project model holding the result records.</param>
    /// <param name="useCase">The use case record.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="webNamespace">The C# namespace of the WebApi use case folder.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderEndpointContractDotnet(ProjectModel model, Record useCase, string stem, string webNamespace)
    {
        var kind = useCase.Field(RecordFields.Kind) ?? "query";
        Identifiers.TrySplit(useCase.Id, out _, out var module, out var useCaseName);
        var method = MethodOf(useCase, kind);
        var pattern = PatternOf(useCase, module ?? "", useCaseName);
        var status = SuccessStatusOf(useCase, kind, method);
        var title = useCase.Title.Length > 0 ? useCase.Title : useCase.Id;
        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated />",
            "#nullable enable",
            "",
            $"namespace {webNamespace};",
            "",
        };
        lines.AddRange(SyncNaming.XmlDocLines(title + " endpoint contract.", ""));
        lines.Add($"/// <implements>{SyncNaming.EscapeXml(useCase.Id)}</implements>");
        lines.Add($"public static partial class {stem}EndpointContract");
        lines.Add("{");
        lines.Add("    /// <summary>Gets the HTTP method the endpoint answers on.</summary>");
        lines.Add($"    public const string Method = \"{SyncNaming.EscapeLiteral(method)}\";");
        lines.Add("");
        lines.Add("    /// <summary>Gets the route pattern the endpoint answers on.</summary>");
        lines.Add($"    public const string Pattern = \"{SyncNaming.EscapeLiteral(pattern)}\";");
        lines.Add("");
        lines.Add("    /// <summary>Gets the HTTP status the endpoint returns on success.</summary>");
        lines.Add($"    public const int SuccessStatus = {status};");

        if (UseCaseQueries.GrantedPermission(useCase) is { Length: > 0 } permission)
        {
            var key = permission.StartsWith("permission/", StringComparison.Ordinal)
                ? permission["permission/".Length..]
                : permission;
            lines.Add("");
            lines.Add("    /// <summary>The permission the endpoint requires.</summary>");
            lines.Add("    public static class Permissions");
            lines.Add("    {");
            lines.Add("        /// <summary>Gets the permission identifier the endpoint requires.</summary>");
            lines.Add($"        public const string {SyncNaming.ConstName(key)} = \"{SyncNaming.EscapeLiteral(permission)}\";");
            lines.Add("    }");
        }

        var refusals = RefusalCodesOf(model, useCase);

        if (refusals.Count > 0)
        {
            var taken = new HashSet<string>(StringComparer.Ordinal);
            lines.Add("");
            lines.Add("    /// <summary>The refusal codes the endpoint answers.</summary>");
            lines.Add("    public static class RefusalCodes");
            lines.Add("    {");

            foreach (var code in refusals)
            {
                var key = code.Contains('.', StringComparison.Ordinal)
                    ? code[(code.IndexOf('.', StringComparison.Ordinal) + 1)..]
                    : code;
                var name = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(key), taken);
                lines.Add($"        /// <summary>The {SyncNaming.EscapeXml(code)} refusal code.</summary>");
                lines.Add($"        public const string {name} = \"{SyncNaming.EscapeLiteral(code)}\";");
            }

            lines.Add("    }");
        }

        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders one transport record as C#: the header, the usings its field types need, and one public sealed partial record with one positional parameter per field and its nested records inside it.</summary>
    /// <param name="useCase">The use case record the model implements.</param>
    /// <param name="typeName">The transport record name, such as ListLoansRequest.</param>
    /// <param name="namespace">The C# namespace of the synced file.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="fields">The typed fields in record order.</param>
    /// <param name="summary">The record summary text.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderRecordDotnet(Record useCase, string typeName, string @namespace, string targetNamespace, IReadOnlyList<TransportField> fields, string summary)
    {
        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated />",
            "#nullable enable",
            "",
        };
        var usings = UsingsOf(fields, @namespace, targetNamespace);

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        if (usings.Count > 0)
        {
            lines.Add("");
        }

        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.AddRange(SyncNaming.XmlDocLines(summary, ""));
        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var field in fields)
        {
            lines.Add($"/// <param name=\"{ParamNameOf(field, taken)}\">{SyncNaming.EscapeXml(field.Meaning)}</param>");
        }

        lines.Add($"/// <implements>{SyncNaming.EscapeXml(useCase.Id)}</implements>");

        if (fields.Count == 0)
        {
            lines.Add($"public sealed partial record {typeName};");
            return string.Join('\n', lines) + "\n";
        }

        var hasNested = fields.Any(field => field.NestedFields is not null);
        var parameters = new HashSet<string>(StringComparer.Ordinal);
        lines.Add($"public sealed partial record {typeName}(");

        for (var index = 0; index < fields.Count; index++)
        {
            var field = fields[index];
            var comma = index + 1 < fields.Count ? "," : hasNested ? ")" : ");";
            lines.Add($"    {field.CSharpType} {ParamNameOf(field, parameters)}{comma}");
        }

        if (hasNested)
        {
            lines.Add("{");
            AddNestedRecords(lines, fields, "    ", typeName);
            lines.Add("}");
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Adds the nested record definition of every field that carries one, in field order, separated by one blank line.</summary>
    /// <param name="lines">The output lines to append the nested records to.</param>
    /// <param name="fields">The fields of the record holding the nested records.</param>
    /// <param name="indent">The indentation of the nested record declarations.</param>
    /// <param name="ownerName">The simple name of the record holding the nested records, for the summary fallback.</param>
    private static void AddNestedRecords(List<string> lines, IReadOnlyList<TransportField> fields, string indent, string ownerName)
    {
        var emitted = 0;

        foreach (var field in fields)
        {
            if (field.NestedFields is null || field.NestedName is null)
            {
                continue;
            }

            if (emitted++ > 0)
            {
                lines.Add("");
            }

            AddNestedRecord(lines, field, indent, ownerName);
        }
    }

    /// <summary>Adds one nested record definition: its summary and one positional parameter per nested field, with its own nested records inside it when a field carries one.</summary>
    /// <param name="lines">The output lines to append the nested record to.</param>
    /// <param name="field">The field carrying the nested record.</param>
    /// <param name="indent">The indentation of the nested record declaration.</param>
    /// <param name="ownerName">The simple name of the record holding the nested records, for the summary fallback.</param>
    private static void AddNestedRecord(List<string> lines, TransportField field, string indent, string ownerName)
    {
        var summary = field.Meaning.Length > 0 ? field.Meaning : $"{field.NestedName} of {ownerName}.";
        var children = field.NestedFields ?? [];
        lines.AddRange(SyncNaming.XmlDocLines(summary, indent));
        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var child in children)
        {
            lines.Add($"{indent}/// <param name=\"{ParamNameOf(child, taken)}\">{SyncNaming.EscapeXml(child.Meaning)}</param>");
        }

        if (children.Count == 0)
        {
            lines.Add($"{indent}public sealed partial record {field.NestedName};");
            return;
        }

        var hasNested = children.Any(child => child.NestedFields is not null);
        var parameters = new HashSet<string>(StringComparer.Ordinal);
        lines.Add($"{indent}public sealed partial record {field.NestedName}(");

        for (var index = 0; index < children.Count; index++)
        {
            var child = children[index];
            var comma = index + 1 < children.Count ? "," : hasNested ? ")" : ");";
            lines.Add($"{indent}    {child.CSharpType} {ParamNameOf(child, parameters)}{comma}");
        }

        if (hasNested)
        {
            lines.Add($"{indent}{{");
            AddNestedRecords(lines, children, indent + "    ", field.NestedName ?? ownerName);
            lines.Add($"{indent}}}");
        }
    }

    /// <summary>The positional parameter name of one field: its name in PascalCase, made unique among its siblings.</summary>
    /// <param name="field">The field to name.</param>
    /// <param name="taken">The parameter names already used among the siblings.</param>
    /// <returns>The unique parameter name.</returns>
    private static string ParamNameOf(TransportField field, HashSet<string> taken) =>
        SyncNaming.UniqueName(SyncNaming.SanitizeConstName(field.Name), taken);

    /// <summary>The typed fields of one set of field nodes, in record order, with fields that state no name left out.</summary>
    /// <param name="nodes">The field nodes as written.</param>
    /// <param name="ownerTypeName">The transport record name holding the fields, naming their nested records.</param>
    /// <param name="defaultRequired">Whether a field that states no required flag is required.</param>
    /// <returns>The typed fields, in record order.</returns>
    private static List<TransportField> FieldsOf(IEnumerable<JsonElement> nodes, string ownerTypeName, bool defaultRequired)
    {
        var fields = new List<TransportField>();
        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var node in nodes)
        {
            if (TextOf(node, RecordFields.Name) is not { Length: > 0 })
            {
                continue;
            }

            fields.Add(FieldOf(node, ownerTypeName, defaultRequired, taken));
        }

        return fields;
    }

    /// <summary>One typed field of an input or output node: a nested record for an object or a list of rows, a typed identifier for an identity, and the fixed C# type of every remaining scalar.</summary>
    /// <param name="node">The field node as written.</param>
    /// <param name="ownerTypeName">The record name holding the field, naming its nested record.</param>
    /// <param name="defaultRequired">Whether the field is required when it states no required flag.</param>
    /// <param name="taken">The nested record names already taken among the sibling fields.</param>
    /// <returns>The typed field.</returns>
    private static TransportField FieldOf(JsonElement node, string ownerTypeName, bool defaultRequired, HashSet<string> taken)
    {
        var name = TextOf(node, RecordFields.Name) ?? "value";
        var type = TextOf(node, RecordFields.Type) ?? "text";
        var meaning = TextOf(node, RecordFields.Meaning) ?? "";
        var required = FlagOf(node, defaultRequired);
        var identifies = TextOf(node, RecordFields.Identifies);

        if (type == "object" && RowFieldsOf(node) is { } grouped)
        {
            var nestedName = SyncNaming.UniqueName(ownerTypeName + Naming.Pascal(name), taken);
            var children = FieldsOf(grouped, nestedName, defaultRequired: true);
            var body = required ? nestedName : nestedName + "?";

            return new TransportField(name, meaning, body, NullIfEmpty(identifies), nestedName, children);
        }

        if (type == "list" && ItemNodeOf(node) is { } item && RowFieldsOf(item) is { } rows)
        {
            var nestedName = SyncNaming.UniqueName(ownerTypeName + Naming.Pascal(ScaffoldNaming.Singular(name)) + "Row", taken);
            var children = FieldsOf(rows, nestedName, defaultRequired: true);
            var body = required ? $"IReadOnlyList<{nestedName}>" : $"IReadOnlyList<{nestedName}>?";

            return new TransportField(name, meaning, body, IdentifiesOf(node), nestedName, children);
        }

        if (type == "list")
        {
            var itemType = ItemNodeOf(node) is { } element ? ScalarTypeOf(element) : "string";

            return new TransportField(
                name,
                meaning,
                ScaffoldNaming.FieldType("list", required, itemType),
                IdentifiesOf(node));
        }

        if (type == "id")
        {
            var id = ScaffoldNaming.IdType(identifies);

            return new TransportField(name, meaning, required ? id : id + "?", NullIfEmpty(identifies));
        }

        return new TransportField(name, meaning, ScaffoldNaming.FieldType(type, required), NullIfEmpty(identifies));
    }

    /// <summary>The C# type of a scalar list item node: its typed identifier for an identity, and the fixed type of every other scalar.</summary>
    /// <param name="item">The item node as written.</param>
    /// <returns>The C# type text.</returns>
    private static string ScalarTypeOf(JsonElement item)
    {
        var type = TextOf(item, RecordFields.Type) ?? "text";

        if (type == "id")
        {
            return ScaffoldNaming.IdType(TextOf(item, RecordFields.Identifies));
        }

        if (type == "list")
        {
            var nested = ItemNodeOf(item) is { } element ? ScalarTypeOf(element) : "string";

            return ScaffoldNaming.FieldType("list", required: true, nested);
        }

        return ScaffoldNaming.FieldType(type, required: true);
    }

    /// <summary>The identifies value behind the type of one field node: its own, or for a list the one its item names.</summary>
    /// <param name="node">The field node as written.</param>
    /// <returns>The identifies value, or null when the field identifies nothing.</returns>
    private static string? IdentifiesOf(JsonElement node)
    {
        if (NullIfEmpty(TextOf(node, RecordFields.Identifies)) is { } own)
        {
            return own;
        }

        return TextOf(node, RecordFields.Type) == "list" && ItemNodeOf(node) is { } item
            ? IdentifiesOf(item)
            : null;
    }

    /// <summary>The item node of a list field, or null when the field states none.</summary>
    /// <param name="node">The field node as written.</param>
    /// <returns>The item node, or null.</returns>
    private static JsonElement? ItemNodeOf(JsonElement node) =>
        node.ValueKind == JsonValueKind.Object
        && node.TryGetProperty(RecordFields.Items, out var items)
        && items.ValueKind == JsonValueKind.Object
            ? items
            : null;

    /// <summary>The row field nodes an object node or a list item node states, or null when it states no fields array.</summary>
    /// <param name="node">The field node as written.</param>
    /// <returns>The row field nodes in record order, or null.</returns>
    private static List<JsonElement>? RowFieldsOf(JsonElement node)
    {
        if (node.ValueKind != JsonValueKind.Object
            || !node.TryGetProperty(RecordFields.Fields, out var fields)
            || fields.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        return fields.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object).ToList();
    }

    /// <summary>The output field nodes of a use case: the command output fields, or every query output group flattened in record order.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The output field nodes; empty when the use case declares no outputs.</returns>
    private static List<JsonElement> OutputNodes(Record useCase)
    {
        var nodes = new List<JsonElement>();

        if (useCase.Raw.ValueKind != JsonValueKind.Object
            || !useCase.Raw.TryGetProperty(RecordFields.Outputs, out var outputs))
        {
            return nodes;
        }

        if (useCase.Field(RecordFields.Kind) == "query")
        {
            if (outputs.ValueKind == JsonValueKind.Object
                && outputs.TryGetProperty(RecordFields.Include, out var include)
                && include.ValueKind == JsonValueKind.Object)
            {
                foreach (var group in include.EnumerateObject())
                {
                    if (RowFieldsOf(group.Value) is { } fields)
                    {
                        nodes.AddRange(fields);
                    }
                }
            }

            return nodes;
        }

        if (outputs.ValueKind == JsonValueKind.Array)
        {
            nodes.AddRange(outputs.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object));
        }

        return nodes;
    }

    /// <summary>The inputs the request carries: the caller inputs that are not route identities. A verified claim or a derived value never travels in the request.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The HTTP-bound input nodes, in record order.</returns>
    private static List<JsonElement> HttpBoundInputs(Record useCase)
    {
        var routeNames = new HashSet<string>(StringComparer.Ordinal);

        foreach (var routeInput in RouteInputs(useCase))
        {
            if (TextOf(routeInput, RecordFields.Name) is { Length: > 0 } name)
            {
                routeNames.Add(name);
            }
        }

        var bound = new List<JsonElement>();

        foreach (var input in useCase.Objects(RecordFields.Inputs))
        {
            if (TextOf(input, RecordFields.Name) is not { Length: > 0 } name)
            {
                continue;
            }

            var origin = TextOf(input, RecordFields.Origin) ?? "caller";

            if (origin is "verified-claim" or "derived" || routeNames.Contains(name))
            {
                continue;
            }

            bound.Add(input);
        }

        return bound;
    }

    /// <summary>The caller identity inputs the endpoint binds from the route through parsable typed identifiers.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The route identity input nodes, in record order.</returns>
    private static List<JsonElement> RouteInputs(Record useCase) =>
        useCase.Objects(RecordFields.Inputs)
            .Where(input => (TextOf(input, RecordFields.Type) ?? "") == "id"
                && ((TextOf(input, RecordFields.Origin) ?? "caller") == "caller")
                && ScaffoldNaming.IdType(TextOf(input, RecordFields.Identifies)) != "Guid")
            .ToList();

    /// <summary>Whether the use case loads an aggregate by an identity input: a caller identity first, else any identity.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>True when an input carries an identity; otherwise false.</returns>
    private static bool HasLoadInput(Record useCase)
    {
        var inputs = useCase.Objects(RecordFields.Inputs);

        return inputs.Any(input => (TextOf(input, RecordFields.Type) ?? "") == "id"
                && ((TextOf(input, RecordFields.Origin) ?? "caller") == "caller"))
            || inputs.Any(input => (TextOf(input, RecordFields.Type) ?? "") == "id");
    }

    /// <summary>Whether the use case is reachable over HTTP: it declares an http block, or a web entry point reaches it through its via links.</summary>
    /// <param name="model">The built project model holding the entry point records.</param>
    /// <param name="useCase">The use case record.</param>
    /// <returns>True when an http block or a web entry point reaches the use case.</returns>
    private static bool IsHttpReachable(ProjectModel model, Record useCase)
    {
        if (ObjectOf(useCase.Raw, RecordFields.Http) is not null)
        {
            return true;
        }

        foreach (var target in useCase.Ids(RecordFields.Via))
        {
            if (model.ById.TryGetValue(target, out var point)
                && point.Type == RecordTypes.EntryPoint
                && ScaffoldNaming.WebKinds.Contains(point.Field(RecordFields.Kind) ?? ""))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The HTTP method of the use case: the method its http block states, else POST for a command and GET for a query.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="kind">The use case kind: command or query.</param>
    /// <returns>The HTTP method in upper case.</returns>
    private static string MethodOf(Record useCase, string kind)
    {
        var method = TextOf(ObjectOf(useCase.Raw, RecordFields.Http), RecordFields.Method);

        if (string.IsNullOrWhiteSpace(method))
        {
            method = kind == "command" ? "POST" : "GET";
        }

        return method.Trim().ToUpperInvariant();
    }

    /// <summary>The route pattern of the use case: the route its http block states, else the module route, with each route identity as a parameter.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="module">The record module name.</param>
    /// <param name="useCaseName">The name part of the use case id.</param>
    /// <returns>The route pattern.</returns>
    private static string PatternOf(Record useCase, string module, string useCaseName)
    {
        var route = TextOf(ObjectOf(useCase.Raw, RecordFields.Http), RecordFields.Route);

        if (string.IsNullOrWhiteSpace(route))
        {
            route = $"/api/{module}/{useCaseName}";
        }

        var pattern = route.Trim();

        foreach (var routeInput in RouteInputs(useCase))
        {
            if (TextOf(routeInput, RecordFields.Name) is { Length: > 0 } name)
            {
                pattern += "/{" + name + "}";
            }
        }

        return pattern;
    }

    /// <summary>The HTTP status the endpoint returns on success: 204 when the use case declares no outputs, 201 for a creation command that answers on POST, and 200 otherwise.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="kind">The use case kind: command or query.</param>
    /// <param name="method">The HTTP method in upper case.</param>
    /// <returns>The success status code.</returns>
    private static int SuccessStatusOf(Record useCase, string kind, string method)
    {
        if (OutputNodes(useCase).Count == 0)
        {
            return 204;
        }

        return kind == "command" && method == "POST" && !HasLoadInput(useCase) ? 201 : 200;
    }

    /// <summary>The declared refusal codes of the use case, in code order: the refusal of each written result, reading a result the entry names through the model.</summary>
    /// <param name="model">The built project model holding the result records.</param>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The declared refusal codes, deduplicated and sorted.</returns>
    private static List<string> RefusalCodesOf(ProjectModel model, Record useCase)
    {
        var codes = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var entry in useCase.Objects(RecordFields.Results))
        {
            if (TextOf(entry, RecordFields.Refusal) is { Length: > 0 } refusal
                && RefusalCode.CodeOf(refusal) is { Length: > 0 } direct)
            {
                codes.Add(direct);
            }

            if (TextOf(entry, RecordFields.Id) is { Length: > 0 } id
                && model.ById.TryGetValue(id, out var result)
                && RefusalCode.Of(result) is { Length: > 0 } named)
            {
                codes.Add(named);
            }

            if (TextOf(entry, RecordFields.Code) is { Length: > 0 } code)
            {
                codes.Add(code);
            }
        }

        return [.. codes];
    }

    /// <summary>The folder segment holding the use case: its aggregate plural, or null for a module-level use case.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="record">The use case record.</param>
    /// <returns>The aggregate plural segment, or null when no aggregate holds the use case.</returns>
    private static string? AggregateSegmentOf(ProjectModel model, Record record)
    {
        var aggregate = UseCaseQueries.AggregateOf(model, record);

        return aggregate is not null
            && Identifiers.TrySplit(aggregate.Id, out _, out _, out var holder)
            && holder.Length > 0
                ? Naming.PluralPascal(holder)
                : null;
    }

    /// <summary>The using namespaces one transport record needs, in sorted order: the framework types its fields write, the Kernel money value, and the identifier folder of each typed identifier it carries.</summary>
    /// <param name="fields">The typed fields the record declares.</param>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <returns>The using namespace names in sorted order.</returns>
    private static List<string> UsingsOf(IReadOnlyList<TransportField> fields, string @namespace, string targetNamespace)
    {
        var root = @namespace.Split('.')[0];
        var usings = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var field in AllFieldsOf(fields))
        {
            if (HoldsType(field.CSharpType, "Guid")
                || HoldsType(field.CSharpType, "DateTimeOffset")
                || HoldsType(field.CSharpType, "DateOnly")
                || HoldsType(field.CSharpType, "TimeSpan"))
            {
                usings.Add("System");
            }

            if (field.CSharpType.Contains("IReadOnlyList<", StringComparison.Ordinal))
            {
                usings.Add("System.Collections.Generic");
            }

            if (HoldsType(field.CSharpType, "Money"))
            {
                usings.Add(root + ".Kernel.Values");
            }

            if (field.Identifies is { Length: > 0 } identifies
                && (identifies.StartsWith("aggregate/", StringComparison.Ordinal)
                    || identifies.StartsWith("actor/", StringComparison.Ordinal)))
            {
                var name = NameOfIdentifies(identifies);

                if (name.Length > 0 && HoldsType(field.CSharpType, ScaffoldNaming.IdType(identifies)))
                {
                    var module = ModuleOf(identifies);
                    var moduleNamespace = module.Length > 0
                        ? SyncNaming.ResolveModule(targetNamespace, module)
                        : ModuleNamespaceOf(@namespace);
                    usings.Add(moduleNamespace + ".Domain." + Naming.PluralPascal(name) + ".Identifiers");
                }
            }
        }

        return [.. usings];
    }

    /// <summary>Every field of a record, with the nested fields of each object or list row field following the field that carries them.</summary>
    /// <param name="fields">The typed fields.</param>
    /// <returns>The fields and their nested fields, in record order.</returns>
    private static IEnumerable<TransportField> AllFieldsOf(IReadOnlyList<TransportField> fields)
    {
        foreach (var field in fields)
        {
            yield return field;

            if (field.NestedFields is not null)
            {
                foreach (var nested in AllFieldsOf(field.NestedFields))
                {
                    yield return nested;
                }
            }
        }
    }

    /// <summary>Whether a rendered field type writes the given simple type name.</summary>
    /// <param name="typeText">The rendered C# type text.</param>
    /// <param name="simpleName">The simple type name to find.</param>
    /// <returns>True when the type text holds the name as one word.</returns>
    private static bool HoldsType(string typeText, string simpleName)
    {
        foreach (var part in typeText.Split(['<', '>', '[', ']', ' ', '.', '?'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == simpleName)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The name segment of an identifies value, without its entry fragment and its module segment.</summary>
    /// <param name="identifies">The identifies value, such as aggregate/lending.copy or actor/reader.</param>
    /// <returns>The name in kebab-case, or an empty string when it names none.</returns>
    private static string NameOfIdentifies(string identifies)
    {
        var slash = identifies.LastIndexOf('/');
        var tail = slash >= 0 ? identifies[(slash + 1)..] : identifies;
        var fragment = tail.IndexOf('#');

        if (fragment >= 0)
        {
            tail = tail[..fragment];
        }

        var dot = tail.LastIndexOf('.');

        return dot >= 0 ? tail[(dot + 1)..] : tail;
    }

    /// <summary>The module segment of an identifies value: its home in aggregate/&lt;module&gt;.&lt;name&gt;, or an empty string when it names none.</summary>
    /// <param name="identifies">The identifies value, such as aggregate/spending.expense.</param>
    /// <returns>The module name in kebab-case, or an empty string when it names none.</returns>
    private static string ModuleOf(string identifies)
    {
        var slash = identifies.LastIndexOf('/');
        var tail = slash >= 0 ? identifies[(slash + 1)..] : identifies;
        var dot = tail.IndexOf('.');

        return dot > 0 ? tail[..dot] : "";
    }

    /// <summary>The module namespace above one WebApi namespace: the namespace without its WebApi segments.</summary>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <returns>The module namespace, or the namespace itself when it carries no WebApi segment.</returns>
    private static string ModuleNamespaceOf(string @namespace)
    {
        var marker = ".WebApi";
        var at = @namespace.IndexOf(marker, StringComparison.Ordinal);

        return at > 0 ? @namespace[..at] : @namespace;
    }

    /// <summary>Reads one boolean member of a JSON object, or the default when it is missing or not a boolean.</summary>
    /// <param name="node">The object to read.</param>
    /// <param name="defaultRequired">Whether the member reads as required when absent.</param>
    /// <returns>The flag value, or the default.</returns>
    private static bool FlagOf(JsonElement node, bool defaultRequired)
    {
        if (node.ValueKind == JsonValueKind.Object
            && node.TryGetProperty(RecordFields.Required, out var value)
            && value.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return value.GetBoolean();
        }

        return defaultRequired;
    }

    /// <summary>The value or null when it is empty.</summary>
    /// <param name="value">The value to read.</param>
    /// <returns>The value, or null when null or empty.</returns>
    private static string? NullIfEmpty(string? value) => value is { Length: > 0 } ? value : null;

    /// <summary>Reads one string member of a JSON object, or null when it is missing or not a string.</summary>
    /// <param name="entry">The object to read, or null.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The string value, or null.</returns>
    private static string? TextOf(JsonElement? entry, string name)
    {
        if (entry is not JsonElement element
            || element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty(name, out var value)
            || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return value.GetString();
    }

    /// <summary>Reads one object member of a JSON object, or null when it is missing or not an object.</summary>
    /// <param name="entry">The object to read.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The object value, or null.</returns>
    private static JsonElement? ObjectOf(JsonElement entry, string name) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Object
            ? value
            : null;
}

#pragma warning disable SA1402
/// <summary>Collects generated WebApi transport files when linked.</summary>
static partial class SyncPlan
{
    /// <summary>Collects generated WebApi transport files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectWebApiTransport(ProjectModel model, SyncTarget target, List<SyncedFile> files) =>
        WebApiTransportRenderer.Collect(model, target, files);
}
#pragma warning restore SA1402
