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
    internal sealed record TransportField(
        string Name,
        string Meaning,
        string CSharpType,
        string? Identifies = null,
        string? NestedName = null,
        IReadOnlyList<TransportField>? NestedFields = null);

    /// <summary>One top-level part record a transport owner carries: its type name, its summary text, and its fields.</summary>
    /// <param name="TypeName">The part type name, such as RegisterCopyRequestShelfLabel.</param>
    /// <param name="Summary">The part summary text.</param>
    /// <param name="Fields">The fields of the part record.</param>
    private sealed record TransportPart(
        string TypeName,
        string Summary,
        IReadOnlyList<TransportField> Fields);

    /// <summary>
    ///     Collects the generated transport files of every HTTP-reachable use case, in
    ///     identifier order: the request model when the use case has HTTP-bound inputs
    ///     and no hand-written request file stands in its Requests folder, the response
    ///     model when it declares outputs and no hand-written response file stands in
    ///     its Responses folder, and the endpoint contract when no hand-written
    ///     contract file stands in its WebApi folder. An aggregate-scoped use case
    ///     writes under the aggregate plural folder, WebApi/{Aggregates}/{Stem}/, and
    ///     a module-level use case writes under the Module folder,
    ///     WebApi/Module/{Stem}/; the namespace follows the folder,
    ///     {ModuleNamespace}.WebApi.{Aggregates|Module}.{Stem}.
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
            var segment = AggregateSegmentOf(model, record) ?? "Module";
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var webNamespace = $"{moduleNamespace}.WebApi.{segment}.{stem}";
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var webFolder = Path.Combine(moduleFolder, "WebApi", segment, stem);
            var requestsFolder = Path.Combine(webFolder, "Requests");
            var responsesFolder = Path.Combine(webFolder, "Responses");

            var requestFields = FieldsOf(HttpBoundInputs(record), stem + "Request", defaultRequired: false);

            if (requestFields.Count > 0
                && !File.Exists(Path.Combine(requestsFolder, stem + "Request.cs")))
            {
                files.Add(new SyncPlan.SyncedFile(
                    Path.Combine(requestsFolder, stem + "Request.generated.cs"),
                    RenderRequestDotnet(record, stem, webNamespace + ".Requests", target.Namespace)));
            }

            AddPartFiles(record, requestFields, stem + "Request", requestsFolder, webNamespace + ".Requests", target.Namespace, files, "request");
            var responseFields = FieldsOf(OutputNodes(record), stem + "Response", defaultRequired: true);

            if (responseFields.Count > 0
                && !File.Exists(Path.Combine(responsesFolder, stem + "Response.cs")))
            {
                files.Add(new SyncPlan.SyncedFile(
                    Path.Combine(responsesFolder, stem + "Response.generated.cs"),
                    RenderResponseDotnet(record, stem, webNamespace + ".Responses", target.Namespace)));
            }

            AddPartFiles(record, responseFields, stem + "Response", responsesFolder, webNamespace + ".Responses", target.Namespace, files, "response");

            if (!File.Exists(Path.Combine(webFolder, stem + "EndpointContract.cs")))
            {
                files.Add(new SyncPlan.SyncedFile(
                    Path.Combine(webFolder, stem + "EndpointContract.generated.cs"),
                    RenderEndpointContractDotnet(model, record, stem, webNamespace)));
            }

            if (!File.Exists(Path.Combine(webFolder, stem + "Endpoint.cs")))
            {
                var appNamespace = $"{moduleNamespace}.Application.UseCases.{segment}.{stem}";

                files.Add(new SyncPlan.SyncedFile(
                    Path.Combine(webFolder, stem + "Endpoint.generated.cs"),
                    RenderEndpointDotnet(
                        record,
                        stem,
                        webNamespace,
                        appNamespace + ".Inputs",
                        appNamespace + ".Outputs",
                        webNamespace + ".Requests",
                        webNamespace + ".Responses",
                        target.Namespace)));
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
            title + " over HTTP.",
            "request");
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
            title + " answer over HTTP.",
            "response");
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
        lines.Add($"internal static partial class {stem}EndpointContract");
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

    /// <summary>Renders the generated endpoint of one HTTP-reachable use case as C#: an internal sealed partial class implementing the Platform endpoint contract, mapping its route with the PascalCase operation name and handling the call through the mediator.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="webNamespace">The C# namespace of the WebApi use case folder.</param>
    /// <param name="inputsNamespace">The C# namespace holding the message type.</param>
    /// <param name="outputsNamespace">The C# namespace holding the result type.</param>
    /// <param name="requestsNamespace">The C# namespace holding the request type.</param>
    /// <param name="responsesNamespace">The C# namespace holding the response type.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderEndpointDotnet(Record useCase, string stem, string webNamespace, string inputsNamespace, string outputsNamespace, string requestsNamespace, string responsesNamespace, string targetNamespace)
    {
        var kind = useCase.Field(RecordFields.Kind) ?? "query";
        Identifiers.TrySplit(useCase.Id, out _, out var module, out var useCaseName);
        var method = MethodOf(useCase, kind);
        var pattern = PatternOf(useCase, module ?? "", useCaseName);
        var isCommand = kind == "command";
        var title = useCase.Title.Length > 0 ? useCase.Title : useCase.Id;
        var inputs = useCase.Objects(RecordFields.Inputs);
        var routeInputs = RouteInputs(useCase);
        var routeNames = new HashSet<string>(routeInputs.Select(input => TextOf(input, RecordFields.Name) ?? ""), StringComparer.Ordinal);
        var hasRequest = HttpBoundInputs(useCase).Count > 0;
        var hasSession = inputs.Any(input => (TextOf(input, RecordFields.Origin) ?? "caller") == "verified-claim");
        var hasClock = inputs.Any(input => (TextOf(input, RecordFields.Origin) ?? "") == "derived" && (TextOf(input, RecordFields.Type) ?? "") is "date-time" or "date");
        var outputs = OutputNodes(useCase);
        var hasResponse = outputs.Count > 0;
        var creation = isCommand && method == "POST" && !HasLoadInput(useCase);
        var messageName = stem + (isCommand ? "Command" : "Query");
        var mediator = isCommand ? "ICommandMediator" : "IQueryMediator";
        var mediatorName = isCommand ? "commands" : "queries";
        var parameters = new List<string>();
        var parameterDocs = new List<(string Name, string Meaning)>();

        foreach (var routeInput in routeInputs)
        {
            var routeName = TextOf(routeInput, RecordFields.Name) ?? "id";
            parameters.Add($"{ScaffoldNaming.IdType(TextOf(routeInput, RecordFields.Identifies))} {routeName}");
            parameterDocs.Add((routeName, "The route identity."));
        }

        if (hasRequest)
        {
            parameters.Add($"{stem}Request request");
            parameterDocs.Add(("request", "The HTTP request."));
        }

        if (hasSession)
        {
            parameters.Add("VerifiedSession session");
            parameterDocs.Add(("session", "The verified session the shared binder supplies."));
        }

        if (hasClock)
        {
            parameters.Add("TimeProvider timeProvider");
            parameterDocs.Add(("timeProvider", "The clock the endpoint mints derived timestamps through."));
        }

        parameters.Add($"{mediator} {mediatorName}");
        parameterDocs.Add((mediatorName, "The mediator the endpoint sends through."));
        parameters.Add("CancellationToken cancellationToken");
        parameterDocs.Add(("cancellationToken", "The request cancellation token."));
        var namedInputs = inputs.Where(input => TextOf(input, RecordFields.Name) is { Length: > 0 }).ToList();
        var messageTargetFields = FieldsOf(namedInputs, messageName, defaultRequired: false);
        var responseTargetFields = FieldsOf(outputs, stem + "Response", defaultRequired: true);
        var messageValue = MessageValueOf(namedInputs, routeNames, messageName, messageTargetFields);
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "Microsoft.AspNetCore.Builder",
            "Microsoft.AspNetCore.Http.HttpResults",
            "Microsoft.AspNetCore.Routing",
            "System",
            "System.Threading",
            "System.Threading.Tasks",
            webNamespace.Split('.')[0] + ".Platform.Http",
            isCommand ? "LiteBus.Commands.Abstractions" : "LiteBus.Queries.Abstractions",
            inputsNamespace,
            outputsNamespace,
        };

        foreach (var usingName in IdentifierUsingsOf(inputs, webNamespace, targetNamespace))
        {
            usings.Add(usingName);
        }

        if (hasRequest)
        {
            usings.Add(requestsNamespace);
        }

        if (hasResponse)
        {
            usings.Add(responsesNamespace);
        }

        if (ContainsListPart(messageTargetFields) || ContainsListPart(responseTargetFields))
        {
            usings.Add("System.Linq");
        }

        if (DerivedNeedsMoney(inputs))
        {
            usings.Add(webNamespace.Split('.')[0] + ".Kernel.Values");
        }

        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated />",
            "#nullable enable",
            "",
        };

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {webNamespace};");
        lines.Add("");
        lines.AddRange(SyncNaming.XmlDocLines(title + " endpoint.", ""));
        lines.Add(SyncNaming.ImplementsLine(useCase.Id));
        lines.Add($"internal sealed partial class {stem}Endpoint : IEndpoint");
        lines.Add("{");
        lines.Add("    /// <summary>Maps the route the use case answers on.</summary>");
        lines.Add("    /// <param name=\"group\">The route builder the endpoint maps on.</param>");
        lines.Add("    public void Map(IEndpointRouteBuilder group)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(group);");
        lines.Add($"        group.{MapNameOf(method)}(\"{SyncNaming.EscapeLiteral(pattern)}\", HandleAsync).WithName(\"{SyncNaming.EscapeLiteral(stem)}\");");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Handles the HTTP call: converts the request, sends the message, and maps the result back.</summary>");

        foreach (var (docName, docMeaning) in parameterDocs)
        {
            lines.Add($"    /// <param name=\"{docName}\">{SyncNaming.EscapeXml(docMeaning)}</param>");
        }

        lines.Add("    /// <returns>The HTTP response.</returns>");
        var returnType = !hasResponse
            ? "Task<NoContentHttpResult>"
            : creation ? $"Task<Created<{stem}Response>>" : $"Task<Ok<{stem}Response>>";
        lines.Add($"    private static async {returnType} HandleAsync({string.Join(", ", parameters)})");
        lines.Add("    {");
        var send = isCommand ? "SendAsync" : "QueryAsync";

        if (hasResponse)
        {
            lines.Add($"        var result = await {mediatorName}.{send}({messageValue}, cancellationToken).ConfigureAwait(false);");
            var responseValue = ResponseValueOf(stem, responseTargetFields);
            lines.Add(creation
                ? $"        return TypedResults.Created(\"{SyncNaming.EscapeLiteral(pattern)}\", {responseValue});"
                : $"        return TypedResults.Ok({responseValue});");
        }
        else
        {
            lines.Add($"        await {mediatorName}.{send}({messageValue}, cancellationToken).ConfigureAwait(false);");
            lines.Add("        return TypedResults.NoContent();");
        }

        lines.Add("    }");
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The Minimal API mapping method of one HTTP method: MapGet, MapPost, MapPut, MapPatch or MapDelete.</summary>
    /// <param name="method">The HTTP method in upper case.</param>
    /// <returns>The mapping method name.</returns>
    private static string MapNameOf(string method) => method switch
    {
        "GET" => "MapGet",
        "PUT" => "MapPut",
        "PATCH" => "MapPatch",
        "DELETE" => "MapDelete",
        _ => "MapPost",
    };

    /// <summary>The most positional parameters a generated message or response construction writes before it switches to named assignments.</summary>
    private const int MaxEndpointFields = 6;

    /// <summary>The message construction of the generated endpoint: route identities as route parameters, caller values mapped from the request part records onto the message part records, verified claims from the session, and derived values minted beside the handler.</summary>
    /// <param name="inputs">The named input nodes as written.</param>
    /// <param name="routeNames">The route identity input names.</param>
    /// <param name="messageName">The message type name.</param>
    /// <param name="targetFields">The typed message fields aligned with the named inputs.</param>
    /// <returns>The message construction expression.</returns>
    private static string MessageValueOf(IReadOnlyList<JsonElement> inputs, HashSet<string> routeNames, string messageName, IReadOnlyList<TransportField> targetFields)
    {
        var values = inputs.Zip(targetFields, (input, field) =>
        {
            var name = TextOf(input, RecordFields.Name) ?? "value";
            var origin = TextOf(input, RecordFields.Origin) ?? "caller";

            return routeNames.Contains(name)
                ? name
                : origin == "verified-claim"
                    ? "session." + ScaffoldNaming.PropertyName(name)
                    : origin == "derived"
                        ? DerivedValueOf(input)
                        : PartValueOf("request." + ScaffoldNaming.PropertyName(name), field);
        }).ToList();

        if (values.Count > MaxEndpointFields)
        {
            var assignments = string.Join(", ", inputs.Zip(values, (input, value) => $"{ScaffoldNaming.PropertyName(TextOf(input, RecordFields.Name) ?? "value")} = {value}"));

            return $"new {messageName} {{ {assignments} }}";
        }

        return $"new {messageName}({string.Join(", ", values)})";
    }

    /// <summary>The derived value the generated endpoint mints for one derived input: a fresh identity, the clock moment for a timestamp or a day, and the empty value of every remaining scalar type.</summary>
    /// <param name="input">The derived input node as written.</param>
    /// <returns>The value expression.</returns>
    private static string DerivedValueOf(JsonElement input)
    {
        var type = TextOf(input, RecordFields.Type) ?? "text";

        if (type == "id")
        {
            var id = ScaffoldNaming.IdType(TextOf(input, RecordFields.Identifies));

            return id == "Guid" ? "Guid.CreateVersion7()" : id + ".New()";
        }

        if (type == "date-time")
        {
            return "timeProvider.GetUtcNow()";
        }

        if (type == "date")
        {
            return "DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime)";
        }

        return type switch
        {
            "boolean" => "false",
            "integer" => "0",
            "decimal" => "0m",
            "duration" => "TimeSpan.Zero",
            "money" => "new Money(0m, \"XXX\")",
            "file" => "Array.Empty<byte>()",
            "list" => $"Array.Empty<{ItemTypeOf(input)}>()",
            "object" => "default",
            _ => "string.Empty",
        };
    }

    /// <summary>The item type of a derived list input: the scalar type its item node states, or string when it states none.</summary>
    /// <param name="input">The derived list input node as written.</param>
    /// <returns>The item type text.</returns>
    private static string ItemTypeOf(JsonElement input) =>
        ItemNodeOf(input) is { } item ? ScalarTypeOf(item) : "string";

    /// <summary>Whether any derived input mints a money value the generated endpoint writes, directly or as a list item.</summary>
    /// <param name="inputs">The input nodes as written.</param>
    /// <returns>True when a derived money value needs the Kernel money using.</returns>
    private static bool DerivedNeedsMoney(IReadOnlyList<JsonElement> inputs) =>
        inputs.Any(input =>
            (TextOf(input, RecordFields.Origin) ?? "") == "derived"
            && ((TextOf(input, RecordFields.Type) ?? "") == "money"
                || ((TextOf(input, RecordFields.Type) ?? "") == "list" && ItemTypeOf(input) == "Money")));

    /// <summary>Whether any mapped part field at any depth is a list of part rows, so the generated endpoint projects it with LINQ.</summary>
    /// <param name="fields">The typed fields to read.</param>
    /// <returns>True when a list-of-rows part field exists.</returns>
    private static bool ContainsListPart(IReadOnlyList<TransportField> fields) =>
        fields.Any(field => field.NestedFields is not null
            && (field.CSharpType.Contains("IReadOnlyList<", StringComparison.Ordinal) || ContainsListPart(field.NestedFields)));

    /// <summary>The construction that maps one source part value onto the target part record of a field: the source itself for a scalar, a part construction for an object, and a LINQ projection for a list of rows.</summary>
    /// <param name="source">The source value expression, such as request.ShelfLabel or result.Copies.</param>
    /// <param name="field">The target field whose part record the construction builds.</param>
    /// <param name="depth">The list projection depth, naming each projection parameter item0, item1 and so on.</param>
    /// <returns>The mapping expression.</returns>
    private static string PartValueOf(string source, TransportField field, int depth = 0)
    {
        if (field.NestedFields is null || field.NestedName is null)
        {
            return source;
        }

        if (field.CSharpType.Contains("IReadOnlyList<", StringComparison.Ordinal))
        {
            var itemName = "item" + depth;
            var itemValues = field.NestedFields.Select(child => PartValueOf(itemName + "." + ScaffoldNaming.PropertyName(child.Name), child, depth + 1));
            var projection = $"new {field.NestedName}({string.Join(", ", itemValues)})";

            return field.CSharpType.EndsWith('?')
                ? $"{source}?.Select({itemName} => {projection}).ToList()"
                : $"{source}.Select({itemName} => {projection}).ToList()";
        }

        var values = field.NestedFields.Select(child => PartValueOf(source + "." + ScaffoldNaming.PropertyName(child.Name), child, depth));
        var construction = $"new {field.NestedName}({string.Join(", ", values)})";

        return field.CSharpType.EndsWith('?') ? $"{source} is null ? null : {construction}" : construction;
    }

    /// <summary>The response construction of the generated endpoint: one positional value per declared output, mapping each result part record onto its response part record, or named assignments past the positional cap.</summary>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="targetFields">The typed response fields.</param>
    /// <returns>The response construction expression.</returns>
    private static string ResponseValueOf(string stem, IReadOnlyList<TransportField> targetFields)
    {
        var names = targetFields
            .Select(field => ScaffoldNaming.PropertyName(field.Name))
            .ToList();
        var values = targetFields
            .Select(field => PartValueOf("result." + ScaffoldNaming.PropertyName(field.Name), field))
            .ToList();

        if (names.Count > MaxEndpointFields)
        {
            var assignments = string.Join(", ", names.Zip(values, (name, value) => $"{name} = {value}"));

            return $"new {stem}Response {{ {assignments} }}";
        }

        return $"new {stem}Response({string.Join(", ", values)})";
    }

    /// <summary>The identifier folder usings the generated endpoint needs: the folder of each typed identifier its route or derived inputs carry.</summary>
    /// <param name="inputs">The input nodes as written.</param>
    /// <param name="webNamespace">The C# namespace of the WebApi use case folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <returns>The using namespace names.</returns>
    private static SortedSet<string> IdentifierUsingsOf(IEnumerable<JsonElement> inputs, string webNamespace, string targetNamespace)
    {
        var usings = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var input in inputs)
        {
            if (TextOf(input, RecordFields.Identifies) is not { Length: > 0 } identifies
                || ScaffoldNaming.IdType(identifies) == "Guid")
            {
                continue;
            }

            var name = NameOfIdentifies(identifies);

            if (name.Length == 0)
            {
                continue;
            }

            var module = ModuleOf(identifies);
            var moduleNamespace = module.Length > 0
                ? SyncNaming.ResolveModule(targetNamespace, module)
                : ModuleNamespaceOf(webNamespace);
            usings.Add(moduleNamespace + ".Domain." + Naming.PluralPascal(name) + ".Identifiers");
        }

        return usings;
    }

    /// <summary>Renders one transport record as C#: the header, the usings its field types need, and one public sealed partial record with one positional parameter per field, its part records in their own files beside it.</summary>
    /// <param name="useCase">The use case record the model implements.</param>
    /// <param name="typeName">The transport record name, such as ListLoansRequest.</param>
    /// <param name="namespace">The C# namespace of the synced file.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="fields">The typed fields in record order.</param>
    /// <param name="summary">The record summary text.</param>
    /// <param name="facet">The facet the transport mark carries: request or response.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderRecordDotnet(Record useCase, string typeName, string @namespace, string targetNamespace, IReadOnlyList<TransportField> fields, string summary, string facet)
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

        lines.Add(SyncNaming.ImplementsLine(useCase.Id, facet));

        if (fields.Count == 0)
        {
            lines.Add($"public sealed partial record {typeName};");
            return string.Join('\n', lines) + "\n";
        }

        var parameters = new HashSet<string>(StringComparer.Ordinal);
        lines.Add($"public sealed partial record {typeName}(");

        for (var index = 0; index < fields.Count; index++)
        {
            var field = fields[index];
            var comma = index + 1 < fields.Count ? "," : ");";
            lines.Add($"    {field.CSharpType} {ParamNameOf(field, parameters)}{comma}");
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders one top-level part record of a transport model as C#: its own file in the Requests or Responses folder, named for its type.</summary>
    /// <param name="useCase">The use case record the part record implements.</param>
    /// <param name="partTypeName">The part record name, such as RegisterCopyRequestShelfLabel.</param>
    /// <param name="fields">The typed fields of the part record, in record order.</param>
    /// <param name="namespace">The C# namespace of the Requests or Responses folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="summary">The part record summary text.</param>
    /// <param name="facet">The facet the transport mark carries: request or response.</param>
    /// <returns>The file text with LF line endings.</returns>
    internal static string RenderPartDotnet(Record useCase, string partTypeName, IReadOnlyList<TransportField> fields, string @namespace, string targetNamespace, string summary, string facet) =>
        RenderRecordDotnet(useCase, partTypeName, @namespace, targetNamespace, fields, summary, facet);

    /// <summary>Adds one generated file per top-level part record the fields carry, in traversal order, skipping a part a hand-written file already defines.</summary>
    /// <param name="useCase">The use case record the parts implement.</param>
    /// <param name="fields">The typed fields of the owner record.</param>
    /// <param name="ownerTypeName">The owner record name, for the summary fallback.</param>
    /// <param name="folder">The Requests or Responses folder holding the part files.</param>
    /// <param name="namespace">The C# namespace of the folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="facet">The facet the transport marks carry: request or response.</param>
    private static void AddPartFiles(Record useCase, IReadOnlyList<TransportField> fields, string ownerTypeName, string folder, string @namespace, string targetNamespace, List<SyncPlan.SyncedFile> files, string facet)
    {
        foreach (var part in PartsOf(fields, ownerTypeName))
        {
            if (File.Exists(Path.Combine(folder, part.TypeName + ".cs")))
            {
                continue;
            }

            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(folder, part.TypeName + ".generated.cs"),
                RenderPartDotnet(useCase, part.TypeName, part.Fields, @namespace, targetNamespace, part.Summary, facet)));
        }
    }

    /// <summary>Every top-level part record the fields carry, in traversal order: one part per object or list row field, then the parts those parts carry.</summary>
    /// <param name="fields">The typed fields to read.</param>
    /// <param name="ownerName">The simple name of the record holding the fields, for the summary fallback.</param>
    /// <returns>The part records in traversal order.</returns>
    private static List<TransportPart> PartsOf(IReadOnlyList<TransportField> fields, string ownerName)
    {
        var parts = new List<TransportPart>();

        foreach (var field in fields)
        {
            if (field.NestedFields is null || field.NestedName is null)
            {
                continue;
            }

            var summary = field.Meaning.Length > 0 ? field.Meaning : $"{field.NestedName} of {ownerName}.";
            parts.Add(new TransportPart(field.NestedName, summary, field.NestedFields));
            parts.AddRange(PartsOf(field.NestedFields, field.NestedName));
        }

        return parts;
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
    private static List<JsonElement> RouteInputs(Record useCase)
    {
        var inputs = new List<JsonElement>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var input in useCase.Objects(RecordFields.Inputs))
        {
            if ((TextOf(input, RecordFields.Type) ?? "") != "id"
                || ((TextOf(input, RecordFields.Origin) ?? "caller") != "caller")
                || ScaffoldNaming.IdType(TextOf(input, RecordFields.Identifies)) == "Guid")
            {
                continue;
            }

            if (TextOf(input, RecordFields.Name) is { Length: > 0 } name && seen.Add(name))
            {
                inputs.Add(input);
            }
        }

        return inputs;
    }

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
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var routeInput in RouteInputs(useCase))
        {
            if (TextOf(routeInput, RecordFields.Name) is { Length: > 0 } name
                && seen.Add(name)
                && !pattern.Contains("/{" + name + "}", StringComparison.Ordinal)
                && !pattern.Contains("{" + name + "}", StringComparison.Ordinal))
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

        if (!string.IsNullOrWhiteSpace(TextOf(ObjectOf(useCase.Raw, RecordFields.Http), "created")))
        {
            return 201;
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

        foreach (var field in fields)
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
