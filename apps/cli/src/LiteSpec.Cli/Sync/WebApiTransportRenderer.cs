using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.OpenApi;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Refusals;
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
    ///     identifier order: the request model when a body operation has HTTP-bound
    ///     inputs, or the route and query string models when a GET or DELETE operation
    ///     has them, each when no hand-written file of the same name stands in its
    ///     Requests folder, the response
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
        var bypassSuppression = SyncPlan.CurrentOptions.BypassSuppression;
        var refusalFieldsByModule = new Dictionary<string, (string ModuleFolder, string ModuleNamespace, Dictionary<string, SortedSet<string>> FieldsByCode)>(StringComparer.Ordinal);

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

            if (!SyncPlan.MatchesRecordFilter(record.Id))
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
            var webApiRoot = Path.Combine(moduleFolder, "WebApi");
            var webFolder = Path.Combine(webApiRoot, segment, stem);
            var requestsFolder = Path.Combine(webFolder, "Requests");
            var responsesFolder = Path.Combine(webFolder, "Responses");

            var typedIdSegment = SyncPlan.TypedIdSegmentOf(SyncPlan.TypedIdsPlacementOf(model, target));
            var requestSuffix = SuffixOf(target.RequestSuffix, "Request");
            var responseSuffix = SuffixOf(target.ResponseSuffix, "Response");
            var requestTypeName = stem + requestSuffix;
            var responseTypeName = stem + responseSuffix;
            var requestFields = FieldsOf(HttpBoundInputs(record), requestTypeName, defaultRequired: false);
            var bodyless = MethodOf(record, kind) is "GET" or "DELETE";

            if (bodyless)
            {
                var routeFields = FieldsOf(RouteInputs(record), stem + "Route", defaultRequired: true);
                var routeHandFile = Path.Combine(requestsFolder, stem + "Route.cs");

                if (routeFields.Count > 0 && (bypassSuppression || !File.Exists(routeHandFile)))
                {
                    files.Add(new SyncPlan.SyncedFile(
                        Path.Combine(requestsFolder, stem + "Route.generated.cs"),
                        RenderRouteDotnet(record, stem, webNamespace + ".Requests", target.Namespace, typedIdSegment)));
                    AddPartFiles(record, routeFields, stem + "Route", requestsFolder, webNamespace + ".Requests", target.Namespace, files, "route", typedIdSegment, bypassSuppression);
                }
                else if (routeFields.Count > 0)
                {
                    RecordSuppressed(model, target.Kind, module, record.Id, Path.Combine(requestsFolder, stem + "Route.generated.cs"), routeHandFile, "file-name");
                }

                var queryFields = FieldsOf(HttpBoundInputs(record), stem + "QueryString", defaultRequired: false);
                var queryHandFile = Path.Combine(requestsFolder, stem + "QueryString.cs");

                if (queryFields.Count > 0 && (bypassSuppression || !File.Exists(queryHandFile)))
                {
                    files.Add(new SyncPlan.SyncedFile(
                        Path.Combine(requestsFolder, stem + "QueryString.generated.cs"),
                        RenderQueryStringDotnet(record, stem, webNamespace + ".Requests", target.Namespace, typedIdSegment)));
                    AddPartFiles(record, queryFields, stem + "QueryString", requestsFolder, webNamespace + ".Requests", target.Namespace, files, "query-string", typedIdSegment, bypassSuppression);
                }
                else if (queryFields.Count > 0)
                {
                    RecordSuppressed(model, target.Kind, module, record.Id, Path.Combine(requestsFolder, stem + "QueryString.generated.cs"), queryHandFile, "file-name");
                }
            }
            else
            {
                var requestHandFile = Path.Combine(requestsFolder, requestTypeName + ".cs");

                if (requestFields.Count > 0 && (bypassSuppression || !File.Exists(requestHandFile)))
                {
                    files.Add(new SyncPlan.SyncedFile(
                        Path.Combine(requestsFolder, requestTypeName + ".generated.cs"),
                        RenderRequestDotnet(record, stem, webNamespace + ".Requests", target.Namespace, typedIdSegment, requestSuffix)));
                    AddPartFiles(record, requestFields, requestTypeName, requestsFolder, webNamespace + ".Requests", target.Namespace, files, "request", typedIdSegment, bypassSuppression);
                }
                else if (requestFields.Count > 0)
                {
                    RecordSuppressed(model, target.Kind, module, record.Id, Path.Combine(requestsFolder, requestTypeName + ".generated.cs"), requestHandFile, "file-name");
                }
            }
            var responseFields = FieldsOf(OutputNodes(record), responseTypeName, defaultRequired: true);
            var responseHandFile = Path.Combine(responsesFolder, responseTypeName + ".cs");

            if (responseFields.Count > 0 && (bypassSuppression || !File.Exists(responseHandFile)))
            {
                files.Add(new SyncPlan.SyncedFile(
                    Path.Combine(responsesFolder, responseTypeName + ".generated.cs"),
                    RenderResponseDotnet(record, stem, webNamespace + ".Responses", target.Namespace, typedIdSegment, responseSuffix)));
                AddPartFiles(record, responseFields, responseTypeName, responsesFolder, webNamespace + ".Responses", target.Namespace, files, "response", typedIdSegment, bypassSuppression);
            }
            else if (responseFields.Count > 0)
            {
                RecordSuppressed(model, target.Kind, module, record.Id, Path.Combine(responsesFolder, responseTypeName + ".generated.cs"), responseHandFile, "file-name");
            }

            var contractHandFile = Path.Combine(webFolder, stem + "EndpointContract.cs");

            if (bypassSuppression || !File.Exists(contractHandFile))
            {
                files.Add(new SyncPlan.SyncedFile(
                    Path.Combine(webFolder, stem + "EndpointContract.generated.cs"),
                    RenderEndpointContractDotnet(model, record, stem, webNamespace)));
            }
            else
            {
                RecordSuppressed(model, target.Kind, module, record.Id, Path.Combine(webFolder, stem + "EndpointContract.generated.cs"), contractHandFile, "file-name");
            }

            var handWrittenEndpoint = FindHandWrittenEndpoint(webApiRoot, stem + "Endpoint.cs");

            if (bypassSuppression || handWrittenEndpoint is null)
            {
                var (inputsNamespace, outputsNamespace) = SyncPlan.MessageNamespacesOf(
                    model,
                    target,
                    record,
                    module,
                    segment,
                    stem);

                files.Add(new SyncPlan.SyncedFile(
                    Path.Combine(webFolder, stem + "Endpoint.generated.cs"),
                    RenderEndpointDotnet(
                        record,
                        stem,
                        webNamespace,
                        inputsNamespace,
                        outputsNamespace,
                        webNamespace + ".Requests",
                        webNamespace + ".Responses",
                        target.Namespace,
                        model,
                        target)));
            }
            else
            {
                RecordSuppressed(model, target.Kind, module, record.Id, Path.Combine(webFolder, stem + "Endpoint.generated.cs"), handWrittenEndpoint, "file-name");
            }

            var refusalCodes = RefusalCodesOf(model, record);

            if (refusalCodes.Count > 0)
            {
                if (!refusalFieldsByModule.TryGetValue(module, out var refusalEntry))
                {
                    refusalEntry = (moduleFolder, moduleNamespace, new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal));
                    refusalFieldsByModule[module] = refusalEntry;
                }

                var fieldNames = new SortedSet<string>(
                    HttpBoundInputs(record)
                        .Concat(RouteInputs(record))
                        .Select(input => TextOf(input, RecordFields.Name))
                        .Where(name => name is { Length: > 0 })
                        .Select(name => ScaffoldNaming.PropertyName(name!)),
                    StringComparer.Ordinal);

                foreach (var code in refusalCodes)
                {
                    if (!refusalEntry.FieldsByCode.TryGetValue(code, out var fields))
                    {
                        fields = new SortedSet<string>(StringComparer.Ordinal);
                        refusalEntry.FieldsByCode[code] = fields;
                    }

                    fields.UnionWith(fieldNames);
                }
            }
        }

        foreach (var (module, refusalEntry) in refusalFieldsByModule.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var modulePascal = SyncNaming.ModulePascal(module);
            var generatedPath = Path.Combine(refusalEntry.ModuleFolder, modulePascal + "RefusalFields.generated.cs");
            var handFile = Path.Combine(refusalEntry.ModuleFolder, modulePascal + "RefusalFields.cs");

            if (!bypassSuppression && File.Exists(handFile))
            {
                RecordSuppressed(model, target.Kind, module, $"module/{module}", generatedPath, handFile, "file-name");
                continue;
            }

            files.Add(new SyncPlan.SyncedFile(
                generatedPath,
                RenderRefusalFieldsDotnet(modulePascal, refusalEntry.ModuleNamespace, refusalEntry.FieldsByCode)));
        }
    }

    /// <summary>Records one suppressed transport file in the active sync audit sink.</summary>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="kind">The sync target kind.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="recordId">The record identifier the file implements.</param>
    /// <param name="targetPath">The generated file path the hand-written file suppresses.</param>
    /// <param name="suppressorPath">The hand-written suppressor file path.</param>
    /// <param name="trigger">The suppression trigger.</param>
    private static void RecordSuppressed(ProjectModel model, string kind, string module, string recordId, string targetPath, string suppressorPath, string trigger)
    {
        var targetRelative = Path.GetRelativePath(model.Config.Root, targetPath).Replace('\\', '/');
        var suppressorRelative = Path.GetRelativePath(model.Config.Root, suppressorPath).Replace('\\', '/');
        SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(kind, module, recordId, targetRelative, "suppressed", suppressorRelative, trigger));
    }

    /// <summary>The path of a hand-written endpoint file of the given name anywhere under the module's <c>WebApi/</c> folder, or null when none exists.</summary>
    /// <param name="webApiRoot">The module's <c>WebApi/</c> directory.</param>
    /// <param name="fileName">The expected hand-written endpoint file name, such as <c>ListLoansEndpoint.cs</c>.</param>
    /// <returns>The hand-written endpoint file path, or null.</returns>
    private static string? FindHandWrittenEndpoint(string webApiRoot, string fileName)
    {
        if (!Directory.Exists(webApiRoot))
        {
            return null;
        }

        try
        {
            foreach (var file in Directory.EnumerateFiles(webApiRoot, "*.cs", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(webApiRoot, file);
                var segments = relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

                if (segments.Any(segment => segment is "bin" or "obj"))
                {
                    continue;
                }

                if (string.Equals(Path.GetFileName(file), fileName, StringComparison.OrdinalIgnoreCase))
                {
                    return file;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        return null;
    }

    /// <summary>Renders the request model of one HTTP-reachable use case from its HTTP-bound inputs: the caller inputs that are not route identities and not server-derived.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="requestNamespace">The C# namespace of the Requests folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers: Contracts or Domain.</param>
    /// <param name="requestSuffix">The configured request model suffix, or null for the default Request suffix.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderRequestDotnet(Record useCase, string stem, string requestNamespace, string targetNamespace, string typedIdSegment = "Domain", string? requestSuffix = null)
    {
        var typeName = stem + SuffixOf(requestSuffix, "Request");
        var title = useCase.Title.Length > 0 ? useCase.Title : useCase.Id;

        return RenderRecordDotnet(
            useCase,
            typeName,
            requestNamespace,
            targetNamespace,
            FieldsOf(HttpBoundInputs(useCase), typeName, defaultRequired: false),
            title + " over HTTP.",
            "request",
            typedIdSegment: typedIdSegment);
    }

    /// <summary>Renders the route model of one bodyless HTTP-reachable use case: its typed route identities, each bound with FromRoute, for the endpoint to bind with AsParameters.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="requestNamespace">The C# namespace of the Requests folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers: Contracts or Domain.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderRouteDotnet(Record useCase, string stem, string requestNamespace, string targetNamespace, string typedIdSegment = "Domain")
    {
        var typeName = stem + "Route";
        var title = useCase.Title.Length > 0 ? useCase.Title : useCase.Id;

        return RenderRecordDotnet(
            useCase,
            typeName,
            requestNamespace,
            targetNamespace,
            FieldsOf(RouteInputs(useCase), typeName, defaultRequired: true),
            title + " route values over HTTP.",
            "route",
            "route",
            typedIdSegment);
    }

    /// <summary>Renders the query string model of one bodyless HTTP-reachable use case: its caller inputs that are not route identities, each bound with FromQuery under its camelCase name, for the endpoint to bind with AsParameters.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="requestNamespace">The C# namespace of the Requests folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers: Contracts or Domain.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderQueryStringDotnet(Record useCase, string stem, string requestNamespace, string targetNamespace, string typedIdSegment = "Domain")
    {
        var typeName = stem + "QueryString";
        var title = useCase.Title.Length > 0 ? useCase.Title : useCase.Id;

        return RenderRecordDotnet(
            useCase,
            typeName,
            requestNamespace,
            targetNamespace,
            FieldsOf(HttpBoundInputs(useCase), typeName, defaultRequired: false),
            title + " query string over HTTP.",
            "query-string",
            "query-string",
            typedIdSegment);
    }

    /// <summary>Renders the response model of one HTTP-reachable use case from its outputs: the command output fields, or every query output group flattened in record order.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="responseNamespace">The C# namespace of the Responses folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers: Contracts or Domain.</param>
    /// <param name="responseSuffix">The configured response model suffix, or null for the default Response suffix.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderResponseDotnet(Record useCase, string stem, string responseNamespace, string targetNamespace, string typedIdSegment = "Domain", string? responseSuffix = null)
    {
        var typeName = stem + SuffixOf(responseSuffix, "Response");
        var title = useCase.Title.Length > 0 ? useCase.Title : useCase.Id;

        return RenderRecordDotnet(
            useCase,
            typeName,
            responseNamespace,
            targetNamespace,
            FieldsOf(OutputNodes(useCase), typeName, defaultRequired: true),
            title + " answer over HTTP.",
            "response",
            typedIdSegment: typedIdSegment);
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

    /// <summary>
    ///     Renders the refusal-fields map of one module as C#: a static partial class
    ///     holding one nested static class per refusal code the module's HTTP-reachable
    ///     use cases declare. Each nested class carries the refusal <c>Code</c> constant
    ///     and the <c>Fields</c> names of the request fields of the operations that
    ///     declare the refusal, so a client maps a refusal back to the fields it sent.
    /// </summary>
    /// <param name="modulePascal">The module name in PascalCase, such as Lending.</param>
    /// <param name="moduleNamespace">The C# namespace of the module.</param>
    /// <param name="fieldsByCode">Each refusal code with the sorted request field names of its declaring operations.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderRefusalFieldsDotnet(string modulePascal, string moduleNamespace, IReadOnlyDictionary<string, SortedSet<string>> fieldsByCode)
    {
        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated />",
            "#nullable enable",
            "",
            $"namespace {moduleNamespace};",
            "",
        };
        lines.AddRange(SyncNaming.XmlDocLines($"The refusal codes of the {modulePascal} module and the request fields of the operations that declare them.", ""));
        lines.Add($"internal static partial class {modulePascal}RefusalFields");
        lines.Add("{");
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var first = true;

        foreach (var (code, fields) in fieldsByCode.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (!first)
            {
                lines.Add("");
            }

            first = false;
            var key = code.Contains('.', StringComparison.Ordinal)
                ? code[(code.IndexOf('.', StringComparison.Ordinal) + 1)..]
                : code;
            var name = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(key), taken);
            lines.Add($"    /// <summary>The {SyncNaming.EscapeXml(code)} refusal and the request fields of its declaring operations.</summary>");
            lines.Add($"    public static class {name}");
            lines.Add("    {");
            lines.Add("        /// <summary>Gets the refusal code.</summary>");
            lines.Add($"        public const string Code = \"{SyncNaming.EscapeLiteral(code)}\";");
            lines.Add("");
            lines.Add("        /// <summary>Gets the request field names the declaring operations accept.</summary>");
            lines.Add($"        public static readonly string[] Fields = {StringArrayOf(fields)};");
            lines.Add("    }");
        }

        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The configured transport suffix, trimmed, or the fallback when the configured value is missing or is not a valid identifier suffix.</summary>
    /// <param name="suffix">The configured suffix, or null.</param>
    /// <param name="fallback">The suffix to use when the configured value is unusable.</param>
    /// <returns>The suffix text.</returns>
    private static string SuffixOf(string? suffix, string fallback)
    {
        var trimmed = suffix?.Trim();

        if (trimmed is not { Length: > 0 }
            || !(char.IsLetter(trimmed[0]) || trimmed[0] == '_')
            || trimmed.Any(character => !(char.IsLetterOrDigit(character) || character == '_')))
        {
            return fallback;
        }

        return trimmed;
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
    /// <param name="model">The built project model holding the result and query records, or null when the caller renders one record alone.</param>
    /// <param name="target">The validated sync target holding the endpoint style and session binder options, or null for the defaults.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderEndpointDotnet(Record useCase, string stem, string webNamespace, string inputsNamespace, string outputsNamespace, string requestsNamespace, string responsesNamespace, string targetNamespace, ProjectModel? model = null, SyncTarget? target = null)
    {
        var kind = useCase.Field(RecordFields.Kind) ?? "query";
        Identifiers.TrySplit(useCase.Id, out _, out var module, out var useCaseName);
        var method = MethodOf(useCase, kind);
        var pattern = PatternOf(useCase, module ?? "", useCaseName);
        var isCommand = kind == "command";
        var title = useCase.Title.Length > 0 ? useCase.Title : useCase.Id;
        var inputs = useCase.Objects(RecordFields.Inputs)
            .Where(input => SyncPlan.IsTopLevelFieldName(TextOf(input, RecordFields.Name)))
            .ToList();
        var routeInputs = RouteInputs(useCase);
        var routeNames = new HashSet<string>(routeInputs.Select(input => TextOf(input, RecordFields.Name) ?? ""), StringComparer.Ordinal);
        var bodyless = method is "GET" or "DELETE";
        var boundInputs = HttpBoundInputs(useCase);
        var queryNames = new HashSet<string>(boundInputs.Select(input => TextOf(input, RecordFields.Name) ?? ""), StringComparer.Ordinal);
        var hasRequest = !bodyless && boundInputs.Count > 0;
        var hasRoute = bodyless && routeInputs.Count > 0;
        var hasQuery = bodyless && boundInputs.Count > 0;
        var hasSession = inputs.Any(input => (TextOf(input, RecordFields.Origin) ?? "caller") == "verified-claim");
        var emitSessionGuard = target?.NullableSession == true && hasSession;
        var hasClock = inputs.Any(input => (TextOf(input, RecordFields.Origin) ?? "") == "derived" && (TextOf(input, RecordFields.Type) ?? "") is "date-time" or "date");
        var outputs = OutputNodes(useCase);
        var hasResponse = outputs.Count > 0;
        var createdTemplate = TextOf(ObjectOf(useCase.Raw, RecordFields.Http), RecordFields.Created);
        var creation = hasResponse && isCommand
            && ((method == "POST" && !HasLoadInput(useCase)) || createdTemplate is { Length: > 0 });
        var refusalCodes = RefusalCodesOf(model, useCase);
        var problemStatuses = RefusalStatusesOf(model, useCase, refusalCodes);
        var permission = UseCaseQueries.GrantedPermission(useCase);
        var sessionBinder = SessionBinderOf(target);
        var requestSuffix = SuffixOf(target?.RequestSuffix, "Request");
        var responseSuffix = SuffixOf(target?.ResponseSuffix, "Response");
        var okOnly = string.Equals(target?.ReturnStyle, "ok-only", StringComparison.Ordinal);
        var sessionConversion = target?.SessionIdConversion;
        var mapEndpointStyle = string.Equals(target?.EndpointStyle, "map-endpoint", StringComparison.Ordinal);
        var messageName = stem + (isCommand ? "Command" : "Query");
        var mediator = isCommand ? "ICommandMediator" : "IQueryMediator";
        var mediatorName = isCommand ? "commands" : "queries";
        var parameters = new List<string>();
        var parameterDocs = new List<(string Name, string Meaning)>();

        if (hasRoute)
        {
            parameters.Add($"[AsParameters] {stem}Route route");
            parameterDocs.Add(("route", "The route values the endpoint binds with AsParameters."));
        }
        else
        {
            foreach (var routeInput in routeInputs)
            {
                var routeName = TextOf(routeInput, RecordFields.Name) ?? "id";
                parameters.Add($"{ScaffoldNaming.IdType(TextOf(routeInput, RecordFields.Identifies))} {routeName}");
                parameterDocs.Add((routeName, "The route identity."));
            }
        }

        if (hasQuery)
        {
            parameters.Add($"[AsParameters] {stem}QueryString query");
            parameterDocs.Add(("query", "The query string the endpoint binds with AsParameters."));
        }

        if (hasRequest)
        {
            parameters.Add($"{stem}{requestSuffix} request");
            parameterDocs.Add(("request", "The HTTP request."));
        }

        if (hasSession)
        {
            parameters.Add(emitSessionGuard ? $"{sessionBinder}? session" : $"{sessionBinder} session");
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
        var namedInputs = inputs.Where(input => SyncPlan.IsTopLevelFieldName(TextOf(input, RecordFields.Name))).ToList();
        var messageTargetFields = FieldsOf(namedInputs, messageName, defaultRequired: false);
        var responseTargetFields = FieldsOf(outputs, stem + responseSuffix, defaultRequired: true);
        var messageValue = MessageValueOf(
            namedInputs,
            routeNames,
            messageName,
            messageTargetFields,
            hasRoute ? "route" : null,
            hasQuery ? queryNames : null,
            sessionConversion);
        var root = webNamespace.Split('.')[0];
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "Microsoft.AspNetCore.Builder",
            "Microsoft.AspNetCore.Http.HttpResults",
            "Microsoft.AspNetCore.Routing",
            "System",
            "System.Threading",
            "System.Threading.Tasks",
            root + ".Platform.Http",
            model is not null
                ? PlatformTypeLocator.ResolveNamespace(model, "IEndpoint", $"{root}.Platform.Http.Endpoints")
                : $"{root}.Platform.Http.Endpoints",
            isCommand ? "LiteBus.Commands.Abstractions" : "LiteBus.Queries.Abstractions",
            inputsNamespace,
            outputsNamespace,
        };

        var endpointTypedIdSegment = model is not null
            ? SyncPlan.TypedIdSegmentOf(SyncPlan.TypedIdsPlacementOf(model, target))
            : "Domain";

        foreach (var usingName in IdentifierUsingsOf(inputs, webNamespace, targetNamespace, endpointTypedIdSegment))
        {
            usings.Add(usingName);
        }

        if (hasRequest || hasRoute || hasQuery)
        {
            usings.Add(requestsNamespace);
        }

        if (hasRoute || hasQuery || emitSessionGuard || (!okOnly && problemStatuses.Count > 0))
        {
            usings.Add("Microsoft.AspNetCore.Http");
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

        var chain = new List<string>
        {
            $"        group.{MapNameOf(method)}(\"{SyncNaming.EscapeLiteral(pattern)}\", HandleAsync)",
            $"            .WithName(\"{SyncNaming.EscapeLiteral(stem)}\")",
            $"            .WithSummary(\"{SyncNaming.EscapeLiteral(SummaryOf(useCase, title))}\")",
            $"            .WithDescription(\"{SyncNaming.EscapeLiteral(DescriptionOf(useCase, title))}\")",
        };

        foreach (var status in okOnly ? [] : problemStatuses)
        {
            chain.Add($"            .ProducesProblem({StatusCodeNameOf(status)})");
        }

        if (permission is { Length: > 0 })
        {
            chain.Add($"            .RequireAuthorization(\"{SyncNaming.EscapeLiteral(permission)}\")");
        }

        var permissions = permission is { Length: > 0 } ? new[] { permission } : [];
        var refusalEntries = RefusalEntriesOf(model, useCase, refusalCodes);
        chain.Add(
            $"            .WithMetadata(new {LiteSpecOpenApiExtensions.EndpointMetadataTypeName}("
            + $"\"{SyncNaming.EscapeLiteral(useCase.Id)}\", \"{SyncNaming.EscapeLiteral(kind)}\", "
            + $"{StringArrayOf(permissions)}, {RefusalArrayOf(refusalEntries)}, {StringArrayOf(InvalidatesOf(model, useCase))}));");

        if (mapEndpointStyle)
        {
            lines.Add("    /// <summary>Maps the route the use case answers on.</summary>");
            lines.Add("    /// <param name=\"group\">The route builder the endpoint maps on.</param>");
            lines.Add("    public void MapEndpoint(IEndpointRouteBuilder group)");
            lines.Add("    {");
            lines.Add("        ArgumentNullException.ThrowIfNull(group);");
            lines.AddRange(chain);
            lines.Add("    }");
            lines.Add("");
            lines.Add("    /// <summary>Maps the route the use case answers on through the endpoint contract.</summary>");
            lines.Add("    /// <param name=\"group\">The route builder the endpoint maps on.</param>");
            lines.Add("    public void Map(IEndpointRouteBuilder group) => MapEndpoint(group);");
        }
        else
        {
            lines.Add("    /// <summary>Maps the route the use case answers on.</summary>");
            lines.Add("    /// <param name=\"group\">The route builder the endpoint maps on.</param>");
            lines.Add("    public void Map(IEndpointRouteBuilder group)");
            lines.Add("    {");
            lines.Add("        ArgumentNullException.ThrowIfNull(group);");
            lines.AddRange(chain);
            lines.Add("    }");
        }
        lines.Add("");
        lines.Add("    /// <summary>Handles the HTTP call: converts the request, sends the message, and maps the result back.</summary>");

        foreach (var (docName, docMeaning) in parameterDocs)
        {
            lines.Add($"    /// <param name=\"{docName}\">{SyncNaming.EscapeXml(docMeaning)}</param>");
        }

        lines.Add("    /// <returns>The HTTP response.</returns>");
        var successType = !hasResponse
            ? "NoContent"
            : creation ? $"Created<{stem}{responseSuffix}>" : $"Ok<{stem}{responseSuffix}>";
        var resultParts = new List<string> { successType };

        if (!okOnly && problemStatuses.Count > 0)
        {
            resultParts.Add("ProblemHttpResult");
        }

        if (emitSessionGuard)
        {
            resultParts.Add("UnauthorizedHttpResult");
        }

        var returnType = resultParts.Count > 1
            ? $"Task<Results<{string.Join(", ", resultParts)}>>"
            : $"Task<{successType}>";
        lines.Add($"    private static async {returnType} HandleAsync({string.Join(", ", parameters)})");
        lines.Add("    {");
        var send = isCommand ? "SendAsync" : "QueryAsync";

        if (emitSessionGuard)
        {
            lines.Add("        if (session is null) return TypedResults.Unauthorized();");
        }

        lines.Add($"        var message = {messageValue};");
        lines.Add("        OnBeforeSend(message);");

        if (hasResponse)
        {
            lines.Add($"        var result = await {mediatorName}.{send}(message, cancellationToken).ConfigureAwait(false);");
            lines.Add("        OnAfterResult(result);");
            var responseValue = ResponseValueOf(stem, responseTargetFields, responseSuffix);
            lines.Add(creation
                ? $"        return TypedResults.Created({CreatedValueOf(createdTemplate, pattern, outputs, inputs, routeInputs, boundInputs, bodyless, hasRoute, sessionConversion)}, {responseValue});"
                : $"        return TypedResults.Ok({responseValue});");
        }
        else
        {
            lines.Add($"        await {mediatorName}.{send}(message, cancellationToken).ConfigureAwait(false);");
            lines.Add("        OnAfterResult(message);");
            lines.Add("        return TypedResults.NoContent();");
        }

        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Allows a hand-written partial part to adjust the message before the endpoint sends it.</summary>");
        lines.Add("    /// <param name=\"message\">The message the endpoint sends.</param>");
        lines.Add($"    static partial void OnBeforeSend({messageName} message);");
        lines.Add("");
        lines.Add("    /// <summary>Allows a hand-written partial part to adjust the outcome after the endpoint sends the message.</summary>");

        if (hasResponse)
        {
            var resultName = UseCaseMessagesRenderer.ResultNameOf(stem, kind);
            lines.Add($"    /// <param name=\"result\">The result the mediator returned.</param>");
            lines.Add($"    static partial void OnAfterResult({resultName} result);");
        }
        else
        {
            lines.Add("    /// <param name=\"message\">The message the endpoint sent.</param>");
            lines.Add($"    static partial void OnAfterResult({messageName} message);");
        }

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
    /// <param name="routeSource">The route parameter name on a bodyless operation, or null when route identities bind as separate parameters.</param>
    /// <param name="queryNames">The query string input names on a bodyless operation, or null when caller values ride the request body.</param>
    /// <param name="sessionConversion">The configured session identifier conversion mode, or null for direct.</param>
    /// <returns>The message construction expression.</returns>
    private static string MessageValueOf(IReadOnlyList<JsonElement> inputs, HashSet<string> routeNames, string messageName, IReadOnlyList<TransportField> targetFields, string? routeSource = null, HashSet<string>? queryNames = null, string? sessionConversion = null)
    {
        var values = inputs.Zip(targetFields, (input, field) =>
        {
            var name = TextOf(input, RecordFields.Name) ?? "value";
            var origin = TextOf(input, RecordFields.Origin) ?? "caller";
            var property = ScaffoldNaming.PropertyName(name);

            return routeNames.Contains(name)
                ? routeSource is not null ? routeSource + "." + property : name
                : origin == "verified-claim"
                    ? SessionValueOf(input, sessionConversion)
                    : origin == "derived"
                        ? DerivedValueOf(input)
                        : PartValueOf((queryNames is not null && queryNames.Contains(name) ? "query." : "request.") + property, field);
        }).ToList();

        if (values.Count > MaxEndpointFields)
        {
            var assignments = string.Join(", ", inputs.Zip(values, (input, value) => $"{ScaffoldNaming.PropertyName(TextOf(input, RecordFields.Name) ?? "value")} = {value}"));

            return $"new {messageName} {{ {assignments} }}";
        }

        return $"new {messageName}({string.Join(", ", values)})";
    }

    /// <summary>The session value of one verified-claim input: the session property itself in direct conversion, or the typed identifier built from it by its <c>From</c> factory in from-method conversion.</summary>
    /// <param name="input">The verified-claim input node as written.</param>
    /// <param name="sessionConversion">The configured conversion mode: direct, from-method, or null for direct.</param>
    /// <returns>The session value expression.</returns>
    private static string SessionValueOf(JsonElement input, string? sessionConversion)
    {
        var property = ScaffoldNaming.PropertyName(TextOf(input, RecordFields.Name) ?? "value");
        var sessionValue = "session." + property;

        if (string.Equals(sessionConversion, "from-method", StringComparison.Ordinal)
            && (TextOf(input, RecordFields.Type) ?? "") == "id")
        {
            var idType = ScaffoldNaming.IdType(TextOf(input, RecordFields.Identifies));

            if (idType != "Guid")
            {
                return $"{idType}.From({sessionValue})";
            }
        }

        return sessionValue;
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
    /// <param name="responseSuffix">The configured response model suffix.</param>
    /// <returns>The response construction expression.</returns>
    private static string ResponseValueOf(string stem, IReadOnlyList<TransportField> targetFields, string responseSuffix = "Response")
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

            return $"new {stem}{responseSuffix} {{ {assignments} }}";
        }

        return $"new {stem}{responseSuffix}({string.Join(", ", values)})";
    }

    /// <summary>The identifier folder usings the generated endpoint needs: the folder of each typed identifier its route or derived inputs carry.</summary>
    /// <param name="inputs">The input nodes as written.</param>
    /// <param name="webNamespace">The C# namespace of the WebApi use case folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers: Contracts or Domain.</param>
    /// <returns>The using namespace names.</returns>
    private static SortedSet<string> IdentifierUsingsOf(IEnumerable<JsonElement> inputs, string webNamespace, string targetNamespace, string typedIdSegment = "Domain")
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
            usings.Add(moduleNamespace + "." + typedIdSegment + "." + Naming.PluralPascal(name) + ".Identifiers");
        }

        return usings;
    }

    /// <summary>Renders one transport record as C#: the header, the usings its field types need, and one sealed partial record (public when typed IDs sit in Contracts, internal otherwise) with one positional parameter per field, its part records in their own files beside it.</summary>
    /// <param name="useCase">The use case record the model implements.</param>
    /// <param name="typeName">The transport record name, such as ListLoansRequest.</param>
    /// <param name="namespace">The C# namespace of the synced file.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="fields">The typed fields in record order.</param>
    /// <param name="summary">The record summary text.</param>
    /// <param name="facet">The facet the transport mark carries: request or response.</param>
    /// <param name="binding">The binding every field carries: route for FromRoute, query-string for FromQuery under its camelCase name, or null for a body or part record.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers: Contracts or Domain.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderRecordDotnet(Record useCase, string typeName, string @namespace, string targetNamespace, IReadOnlyList<TransportField> fields, string summary, string facet, string? binding = null, string typedIdSegment = "Domain")
    {
        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated />",
            "#nullable enable",
            "",
        };
        var usings = UsingsOf(fields, @namespace, targetNamespace, typedIdSegment);

        if (binding is not null && !usings.Contains("Microsoft.AspNetCore.Mvc"))
        {
            usings.Add("Microsoft.AspNetCore.Mvc");
            usings.Sort(StringComparer.Ordinal);
        }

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

        var visibility = string.Equals(typedIdSegment, "Contracts", StringComparison.Ordinal) ? "public" : "internal";

        if (fields.Count == 0)
        {
            lines.Add($"{visibility} sealed partial record {typeName};");
            return string.Join('\n', lines) + "\n";
        }

        var parameters = new HashSet<string>(StringComparer.Ordinal);
        lines.Add($"{visibility} sealed partial record {typeName}(");

        for (var index = 0; index < fields.Count; index++)
        {
            var field = fields[index];
            var comma = index + 1 < fields.Count ? "," : ");";
            var attribute = binding switch
            {
                "route" => "[FromRoute] ",
                "query-string" => $"[FromQuery(Name = \"{SyncNaming.EscapeLiteral(Naming.Camel(field.Name))}\")] ",
                _ => "",
            };
            lines.Add($"    {attribute}{field.CSharpType} {ParamNameOf(field, parameters)}{comma}");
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
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers: Contracts or Domain.</param>
    /// <returns>The file text with LF line endings.</returns>
    internal static string RenderPartDotnet(Record useCase, string partTypeName, IReadOnlyList<TransportField> fields, string @namespace, string targetNamespace, string summary, string facet, string typedIdSegment = "Domain") =>
        RenderRecordDotnet(useCase, partTypeName, @namespace, targetNamespace, fields, summary, facet, typedIdSegment: typedIdSegment);

    /// <summary>Adds one generated file per top-level part record the fields carry, in traversal order, skipping a part a hand-written file already defines.</summary>
    /// <param name="useCase">The use case record the parts implement.</param>
    /// <param name="fields">The typed fields of the owner record.</param>
    /// <param name="ownerTypeName">The owner record name, for the summary fallback.</param>
    /// <param name="folder">The Requests or Responses folder holding the part files.</param>
    /// <param name="namespace">The C# namespace of the folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="facet">The facet the transport marks carry: request or response.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers: Contracts or Domain.</param>
    /// <param name="bypassSuppression">Whether to emit parts even when a hand-written part file exists.</param>
    private static void AddPartFiles(Record useCase, IReadOnlyList<TransportField> fields, string ownerTypeName, string folder, string @namespace, string targetNamespace, List<SyncPlan.SyncedFile> files, string facet, string typedIdSegment = "Domain", bool bypassSuppression = false)
    {
        foreach (var part in PartsOf(fields, ownerTypeName))
        {
            if (!bypassSuppression && File.Exists(Path.Combine(folder, part.TypeName + ".cs")))
            {
                continue;
            }

            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(folder, part.TypeName + ".generated.cs"),
                RenderPartDotnet(useCase, part.TypeName, part.Fields, @namespace, targetNamespace, part.Summary, facet, typedIdSegment)));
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
            if (!SyncPlan.IsTopLevelFieldName(TextOf(node, RecordFields.Name)))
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
                        nodes.AddRange(fields.Where(entry => SyncPlan.IsTopLevelFieldName(TextOf(entry, RecordFields.Name))));
                    }
                }
            }

            return nodes;
        }

        if (outputs.ValueKind == JsonValueKind.Array)
        {
            nodes.AddRange(outputs.EnumerateArray().Where(entry =>
                entry.ValueKind == JsonValueKind.Object
                && SyncPlan.IsTopLevelFieldName(TextOf(entry, RecordFields.Name))));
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
            if (TextOf(input, RecordFields.Name) is not { } name || !SyncPlan.IsTopLevelFieldName(name))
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

            if (TextOf(input, RecordFields.Name) is { } name && SyncPlan.IsTopLevelFieldName(name) && seen.Add(name))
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
        var inputs = useCase.Objects(RecordFields.Inputs)
            .Where(input => SyncPlan.IsTopLevelFieldName(TextOf(input, RecordFields.Name)))
            .ToList();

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
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var placeholders = RoutePlaceholdersOf(pattern);
        var usedPlaceholders = new HashSet<int>();

        foreach (var routeInput in RouteInputs(useCase))
        {
            if (TextOf(routeInput, RecordFields.Name) is not { Length: > 0 } name
                || !seen.Add(Naming.Camel(name)))
            {
                continue;
            }

            var matchIndex = FindPlaceholderIndex(placeholders, usedPlaceholders, name);

            if (matchIndex >= 0)
            {
                usedPlaceholders.Add(matchIndex);
                var placeholder = placeholders[matchIndex];

                if (!placeholder.HasConstraint && !placeholder.IsOptional && !placeholder.HasDefault && !placeholder.IsCatchAll)
                {
                    var replacement = "{" + placeholder.Name + ":guid}";
                    pattern = pattern[..placeholder.Start] + replacement + pattern[placeholder.End..];
                    placeholders = RoutePlaceholdersOf(pattern);
                }

                continue;
            }

            pattern = pattern.TrimEnd('/') + "/{" + name + ":guid}";
            placeholders = RoutePlaceholdersOf(pattern);
        }

        return pattern;
    }

    /// <summary>One parsed route parameter placeholder inside a template string.</summary>
    /// <param name="Start">The inclusive opening brace index.</param>
    /// <param name="End">The exclusive closing brace index.</param>
    /// <param name="Name">The parameter name without catch-all, constraint, optionality, or default markers.</param>
    /// <param name="HasConstraint">Whether the placeholder declares a route constraint after <c>:</c>.</param>
    /// <param name="IsOptional">Whether the placeholder carries a trailing <c>?</c>.</param>
    /// <param name="HasDefault">Whether the placeholder carries a default value after <c>=</c>.</param>
    /// <param name="IsCatchAll">Whether the placeholder opens with <c>*</c>.</param>
    private readonly record struct RoutePlaceholder(
        int Start,
        int End,
        string Name,
        bool HasConstraint,
        bool IsOptional,
        bool HasDefault,
        bool IsCatchAll);

    /// <summary>Parses every <c>{...}</c> placeholder span from <paramref name="pattern"/> in left-to-right order.</summary>
    /// <param name="pattern">The route template text.</param>
    /// <returns>The parsed placeholder spans.</returns>
    private static List<RoutePlaceholder> RoutePlaceholdersOf(string pattern)
    {
        var result = new List<RoutePlaceholder>();
        var index = 0;

        while (index < pattern.Length)
        {
            if (pattern[index] != '{')
            {
                index++;
                continue;
            }

            var end = pattern.IndexOf('}', index + 1);

            if (end < 0)
            {
                break;
            }

            var token = pattern[(index + 1)..end];
            var isCatchAll = token.StartsWith('*');
            var clean = isCatchAll ? token.TrimStart('*') : token;
            var hasConstraint = clean.Contains(':', StringComparison.Ordinal);
            var hasDefault = clean.Contains('=', StringComparison.Ordinal);
            var isOptional = clean.EndsWith('?');
            var splitAt = clean.IndexOfAny([':', '=', '?']);
            var paramName = (splitAt >= 0 ? clean[..splitAt] : clean).Trim();

            if (paramName.Length > 0)
            {
                result.Add(new RoutePlaceholder(index, end + 1, paramName, hasConstraint, isOptional, hasDefault, isCatchAll));
            }

            index = end + 1;
        }

        return result;
    }

    /// <summary>Finds the placeholder index matching <paramref name="inputName"/>, preferring exact/normalized name matches before Id-suffix equivalence.</summary>
    /// <param name="placeholders">The parsed route placeholders.</param>
    /// <param name="used">The placeholder indices already claimed by earlier route inputs.</param>
    /// <param name="inputName">The route input name from the record.</param>
    /// <returns>The matching placeholder index, or <c>-1</c> when none matches.</returns>
    private static int FindPlaceholderIndex(
        IReadOnlyList<RoutePlaceholder> placeholders,
        HashSet<int> used,
        string inputName)
    {
        var camelInput = Naming.Camel(inputName);

        for (var index = 0; index < placeholders.Count; index++)
        {
            if (used.Contains(index))
            {
                continue;
            }

            var placeholderName = placeholders[index].Name;

            if (string.Equals(placeholderName, inputName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(Naming.Camel(placeholderName), camelInput, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        for (var index = 0; index < placeholders.Count; index++)
        {
            if (used.Contains(index))
            {
                continue;
            }

            var camelPlaceholder = Naming.Camel(placeholders[index].Name);

            if (string.Equals(camelPlaceholder + "Id", camelInput, StringComparison.OrdinalIgnoreCase)
                || string.Equals(camelInput + "Id", camelPlaceholder, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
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
    /// <param name="model">The built project model holding the result records, or null when the caller renders one record alone.</param>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The declared refusal codes, deduplicated and sorted.</returns>
    private static List<string> RefusalCodesOf(ProjectModel? model, Record useCase)
    {
        var codes = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var entry in useCase.Objects(RecordFields.Results))
        {
            if (TextOf(entry, RecordFields.Refusal) is { Length: > 0 } refusal
                && RefusalCode.CodeOf(refusal) is { Length: > 0 } direct)
            {
                codes.Add(direct);
            }

            if (model is not null
                && TextOf(entry, RecordFields.Id) is { Length: > 0 } id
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

    /// <summary>The session binder parameter type the target selects, among the verified session, workspace and person binders and the optional session, or the verified session when the target names none or an unknown binder.</summary>
    /// <param name="target">The validated sync target, or null for the defaults.</param>
    /// <returns>The session binder type name.</returns>
    private static string SessionBinderOf(SyncTarget? target)
    {
        var binder = target?.SessionBinder?.Trim();

        return binder is "VerifiedSession" or "VerifiedWorkspace" or "VerifiedPerson" or "OptionalSession"
            ? binder
            : "VerifiedSession";
    }

    /// <summary>The operation summary the endpoint declares: the summary its http block states, else the record summary, else its title.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="title">The use case title, or its identifier when it states none.</param>
    /// <returns>The summary text.</returns>
    private static string SummaryOf(Record useCase, string title) =>
        TextOf(ObjectOf(useCase.Raw, RecordFields.Http), "summary")
        ?? useCase.Field(RecordFields.Summary)
        ?? title;

    /// <summary>The operation description the endpoint declares: the description its http block states, else the record summary, else its title.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="title">The use case title, or its identifier when it states none.</param>
    /// <returns>The description text.</returns>
    private static string DescriptionOf(Record useCase, string title) =>
        TextOf(ObjectOf(useCase.Raw, RecordFields.Http), "description")
        ?? useCase.Field(RecordFields.Summary)
        ?? title;

    /// <summary>One C# collection expression of string literals, such as ["permission/read-loans"] or [] when it holds none.</summary>
    /// <param name="values">The literal values in order.</param>
    /// <returns>The collection expression text.</returns>
    private static string StringArrayOf(IEnumerable<string> values) =>
        "[" + string.Join(", ", values.Select(value => "\"" + SyncNaming.EscapeLiteral(value) + "\"")) + "]";

    /// <summary>One C# collection expression of <c>LiteSpecRefusal</c> entries, or [] when the operation declares no refusals.</summary>
    /// <param name="refusals">The refusal metadata entries in code order.</param>
    /// <returns>The collection expression text.</returns>
    private static string RefusalArrayOf(IEnumerable<(string Code, int Status, string Category)> refusals) =>
        "[" + string.Join(
            ", ",
            refusals.Select(entry =>
                $"new LiteSpecRefusal(\"{SyncNaming.EscapeLiteral(entry.Code)}\", {entry.Status.ToString(System.Globalization.CultureInfo.InvariantCulture)}, \"{SyncNaming.EscapeLiteral(entry.Category)}\")")) + "]";

    /// <summary>The StatusCodes constant of one HTTP status, or the status itself when no constant names it.</summary>
    /// <param name="status">The HTTP status code.</param>
    /// <returns>The status expression text.</returns>
    private static string StatusCodeNameOf(int status) => status switch
    {
        200 => "StatusCodes.Status200OK",
        201 => "StatusCodes.Status201Created",
        204 => "StatusCodes.Status204NoContent",
        400 => "StatusCodes.Status400BadRequest",
        401 => "StatusCodes.Status401Unauthorized",
        403 => "StatusCodes.Status403Forbidden",
        404 => "StatusCodes.Status404NotFound",
        409 => "StatusCodes.Status409Conflict",
        410 => "StatusCodes.Status410Gone",
        422 => "StatusCodes.Status422UnprocessableEntity",
        429 => "StatusCodes.Status429TooManyRequests",
        500 => "StatusCodes.Status500InternalServerError",
        503 => "StatusCodes.Status503ServiceUnavailable",
        _ => status.ToString(System.Globalization.CultureInfo.InvariantCulture),
    };

    /// <summary>The HTTP status one refusal category decides, or null for an unknown category.</summary>
    /// <param name="category">The refusal category as written.</param>
    /// <returns>The status, or null.</returns>
    private static int? CategoryStatusOf(string? category) => category switch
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

    /// <summary>The canonical refusal category one HTTP status decides, or null for an unmapped status.</summary>
    /// <param name="status">The HTTP status code, or null.</param>
    /// <returns>The refusal category, or null.</returns>
    private static string? StatusCategoryOf(int? status) => status switch
    {
        404 => "not-found",
        409 => "conflict",
        403 => "forbidden",
        400 => "invalid-input",
        422 => "precondition",
        410 => "gone",
        429 => "rate-limited",
        503 => "unavailable",
        _ => null,
    };

    /// <summary>The declared refusal metadata entries of the endpoint, in code order, for <c>LiteSpecEndpointMetadata</c>.</summary>
    /// <param name="model">The built project model holding the refusal sets, or null when the caller renders one record alone.</param>
    /// <param name="useCase">The use case record.</param>
    /// <param name="codes">The declared refusal codes, in code order.</param>
    /// <returns>Each refusal's code, HTTP status, and category.</returns>
    private static List<(string Code, int Status, string Category)> RefusalEntriesOf(ProjectModel? model, Record useCase, List<string> codes)
    {
        if (codes.Count == 0)
        {
            return [];
        }

        var categories = model is not null ? RefusalCategoriesOf(model) : new Dictionary<string, string>(StringComparer.Ordinal);
        var entries = new List<(string Code, int Status, string Category)>(codes.Count);

        foreach (var code in codes)
        {
            var (declaredStatus, declaredCategory) = RefusalInfoOf(model, useCase, code, categories);
            var status = declaredStatus ?? 422;
            var category = declaredCategory ?? StatusCategoryOf(status) ?? "precondition";
            entries.Add((code, status, category));
        }

        return entries;
    }

    /// <summary>The problem statuses the endpoint declares, in status order: the status each declared refusal answers with, deduplicated.</summary>
    /// <param name="model">The built project model holding the refusal sets, or null when the caller renders one record alone.</param>
    /// <param name="useCase">The use case record.</param>
    /// <param name="codes">The declared refusal codes, in code order.</param>
    /// <returns>The declared problem statuses, deduplicated and sorted.</returns>
    private static List<int> RefusalStatusesOf(ProjectModel? model, Record useCase, IReadOnlyList<string> codes)
    {
        var categories = model is not null ? RefusalCategoriesOf(model) : new Dictionary<string, string>(StringComparer.Ordinal);
        var statuses = new SortedSet<int>();

        foreach (var code in codes)
        {
            if (RefusalInfoOf(model, useCase, code, categories).Status is { } status)
            {
                statuses.Add(status);
            }
        }

        return [.. statuses];
    }

    /// <summary>The HTTP status and category one declared refusal answers with: read from its result entry, named result record, refusal set entry, or project refusal table.</summary>
    /// <param name="model">The built project model holding the result records and refusal sets, or null for one record alone.</param>
    /// <param name="useCase">The use case record declaring the refusal.</param>
    /// <param name="code">The refusal code.</param>
    /// <param name="categories">The refusal category by refusal code, read from the refusal set files.</param>
    /// <returns>The resolved status and category, each null when no source states one.</returns>
    private static (int? Status, string? Category) RefusalInfoOf(ProjectModel? model, Record useCase, string code, Dictionary<string, string> categories)
    {
        int? status = null;
        string? category = null;

        foreach (var entry in useCase.Objects(RecordFields.Results))
        {
            var direct = TextOf(entry, RecordFields.Refusal) is { Length: > 0 } refusal
                ? RefusalCode.CodeOf(refusal)
                : null;
            var named = model is not null
                && TextOf(entry, RecordFields.Id) is { Length: > 0 } id
                && model.ById.TryGetValue(id, out var result)
                    ? RefusalCode.Of(result)
                    : null;

            if (!string.Equals(direct ?? TextOf(entry, RecordFields.Code), code, StringComparison.Ordinal)
                && !string.Equals(named, code, StringComparison.Ordinal))
            {
                continue;
            }

            category ??= NullIfEmpty(TextOf(entry, RecordFields.Category));
            status ??= NumberOf(entry, RecordFields.Status) ?? CategoryStatusOf(TextOf(entry, RecordFields.Category));

            if (model is not null
                && TextOf(entry, RecordFields.Id) is { Length: > 0 } resultId
                && model.ById.TryGetValue(resultId, out var namedResult))
            {
                category ??= NullIfEmpty(TextOf(namedResult.Raw, RecordFields.Category));
                status ??= NumberOf(namedResult.Raw, RecordFields.Status) ?? CategoryStatusOf(TextOf(namedResult.Raw, RecordFields.Category));
            }
        }

        if (model?.RefusalSets.FirstOrDefault(entry => string.Equals(entry.Code, code, StringComparison.Ordinal))?.Status is { } declared)
        {
            status ??= declared;
        }

        if (model is not null && model.Config.RefusalStatuses.TryGetValue(code, out var mapped))
        {
            status ??= mapped;
        }

        if (categories.TryGetValue(code, out var setCategory))
        {
            category ??= setCategory;
            status ??= CategoryStatusOf(setCategory);
        }

        return (status, category);
    }

    /// <summary>The refusal category each declared refusal states, by refusal code, read from the refusal set files under the behavior modules.</summary>
    /// <param name="model">The built project model holding the behavior folder.</param>
    /// <returns>The category by refusal code.</returns>
    private static Dictionary<string, string> RefusalCategoriesOf(ProjectModel model)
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
                var id = item.TryGetProperty(RecordFields.Id, out var idValue) ? idValue.GetString() : null;
                var category = item.TryGetProperty(RecordFields.Category, out var categoryValue) ? categoryValue.GetString() : null;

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

    /// <summary>The query identifiers a command invalidates, in identifier order: every HTTP query that reads an aggregate the command writes.</summary>
    /// <param name="model">The built project model holding the query records, or null for one record alone.</param>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The invalidated query identifiers, or an empty list for a query or one record alone.</returns>
    private static List<string> InvalidatesOf(ProjectModel? model, Record useCase)
    {
        if (model is null || useCase.Field(RecordFields.Kind) != "command")
        {
            return [];
        }

        var writes = new HashSet<string>(useCase.Ids(RecordFields.Writes), StringComparer.Ordinal);

        if (writes.Count == 0)
        {
            return [];
        }

        return model.Records
            .Where(candidate => candidate.Type == RecordTypes.UseCase
                && !candidate.Derived
                && candidate.Field(RecordFields.Kind) == "query"
                && IsHttpReachable(model, candidate)
                && ReadsOf(model, candidate).Overlaps(writes))
            .Select(candidate => candidate.Id)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>The aggregates one use case reads: its reads field and every reads list its output groups declare, with each read model resolved to the aggregate it is keyed by.</summary>
    /// <param name="model">The built project model holding the read model records.</param>
    /// <param name="record">The use case record.</param>
    /// <returns>The read record identifiers, including every resolved keyed-by aggregate.</returns>
    private static HashSet<string> ReadsOf(ProjectModel model, Record record)
    {
        var reads = new HashSet<string>(record.Ids(RecordFields.Reads), StringComparer.Ordinal);

        if (record.Raw.ValueKind == JsonValueKind.Object)
        {
            CollectReads(record.Raw, reads);
        }

        var pending = new Queue<string>(reads);
        var seen = new HashSet<string>(reads, StringComparer.Ordinal);

        while (pending.Count > 0)
        {
            var id = pending.Dequeue();

            if (model.ById.TryGetValue(id, out var read)
                && read.Type == RecordTypes.ReadModel
                && read.Field(RecordFields.KeyedBy) is { Length: > 0 } keyedBy)
            {
                reads.Add(keyedBy);

                if (seen.Add(keyedBy))
                {
                    pending.Enqueue(keyedBy);
                }
            }
        }

        return reads;
    }

    /// <summary>Adds every string of every reads list under one JSON node to the set.</summary>
    /// <param name="node">The node to walk.</param>
    /// <param name="reads">The read identifiers so far, appended in place.</param>
    private static void CollectReads(JsonElement node, HashSet<string> reads)
    {
        switch (node.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in node.EnumerateObject())
                {
                    if (property.NameEquals(RecordFields.Reads) && property.Value.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var entry in property.Value.EnumerateArray())
                        {
                            if (entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 } id)
                            {
                                reads.Add(id);
                            }
                        }
                    }

                    CollectReads(property.Value, reads);
                }

                break;
            case JsonValueKind.Array:
                foreach (var entry in node.EnumerateArray())
                {
                    CollectReads(entry, reads);
                }

                break;
        }
    }

    /// <summary>The created location expression of a 201 answer: the created template of the http block with each placeholder substituted from the matching response field, route parameter, or input parameter, or the route pattern as a literal when the record states no template.</summary>
    /// <param name="template">The created template as written, or null when the record states none.</param>
    /// <param name="pattern">The route pattern the endpoint answers on.</param>
    /// <param name="outputs">The output field nodes whose result properties substitute the placeholders.</param>
    /// <param name="inputs">All input field nodes, supplying verified-claim properties.</param>
    /// <param name="routeInputs">The route identity input nodes, supplying route properties or parameters.</param>
    /// <param name="boundInputs">The HTTP-bound caller input nodes, supplying request or query properties.</param>
    /// <param name="bodyless">Whether the endpoint answers a bodyless method (GET or DELETE).</param>
    /// <param name="hasRoute">Whether route identities bind through an <c>[AsParameters]</c> route record.</param>
    /// <param name="sessionConversion">The configured session identifier conversion mode, or null for direct.</param>
    /// <returns>The location string expression.</returns>
    private static string CreatedValueOf(
        string? template,
        string pattern,
        IReadOnlyList<JsonElement> outputs,
        IReadOnlyList<JsonElement> inputs,
        IReadOnlyList<JsonElement> routeInputs,
        IReadOnlyList<JsonElement> boundInputs,
        bool bodyless,
        bool hasRoute,
        string? sessionConversion = null)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return "\"" + SyncNaming.EscapeLiteral(pattern) + "\"";
        }

        var byName = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var output in outputs)
        {
            if (TextOf(output, RecordFields.Name) is { Length: > 0 } name)
            {
                var expression = "result." + ScaffoldNaming.PropertyName(name);
                byName.TryAdd(name, expression);
                byName.TryAdd(Naming.Camel(name), expression);
            }
        }

        foreach (var routeInput in routeInputs)
        {
            if (TextOf(routeInput, RecordFields.Name) is { Length: > 0 } name)
            {
                var expression = hasRoute ? "route." + ScaffoldNaming.PropertyName(name) : name;
                byName.TryAdd(name, expression);
                byName.TryAdd(Naming.Camel(name), expression);
            }
        }

        var boundSource = bodyless ? "query." : "request.";

        foreach (var boundInput in boundInputs)
        {
            if (TextOf(boundInput, RecordFields.Name) is { Length: > 0 } name)
            {
                var expression = boundSource + ScaffoldNaming.PropertyName(name);
                byName.TryAdd(name, expression);
                byName.TryAdd(Naming.Camel(name), expression);
            }
        }

        foreach (var input in inputs)
        {
            if ((TextOf(input, RecordFields.Origin) ?? "") == "verified-claim"
                && TextOf(input, RecordFields.Name) is { Length: > 0 } name)
            {
                var expression = SessionValueOf(input, sessionConversion);
                byName.TryAdd(name, expression);
                byName.TryAdd(Naming.Camel(name), expression);
            }
        }

        var placeholders = PlaceholdersOf(template);

        if (placeholders.Count == 0 || placeholders.Any(name => !byName.ContainsKey(name)))
        {
            return "\"" + SyncNaming.EscapeLiteral(template.Trim()) + "\"";
        }

        var body = new System.Text.StringBuilder();
        var text = template.Trim();
        var index = 0;

        while (index < text.Length)
        {
            var character = text[index];

            if (character == '{')
            {
                var end = text.IndexOf('}', index + 1);

                if (end < 0)
                {
                    body.Append("{{");
                    index++;
                    continue;
                }

                var token = text[(index + 1)..end];
                var colon = token.IndexOf(':');
                var name = colon >= 0 ? token[..colon] : token;
                body.Append('{').Append(byName[name]).Append('}');
                index = end + 1;
                continue;
            }

            body.Append(character == '}' ? "}}" : SyncNaming.EscapeLiteral(character.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            index++;
        }

        return "$\"" + body + "\"";
    }

    /// <summary>The placeholder names a route template declares, in declaration order without duplicates, without inline constraints.</summary>
    /// <param name="route">The route template whose placeholders are read.</param>
    /// <returns>Each distinct placeholder name in the order it first appears.</returns>
    private static List<string> PlaceholdersOf(string route)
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

    /// <summary>Reads one integer member of a JSON object, or null when it is missing or not a number.</summary>
    /// <param name="entry">The object to read, or null.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The integer value, or null.</returns>
    private static int? NumberOf(JsonElement? entry, string name)
    {
        if (entry is not JsonElement element
            || element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty(name, out var value)
            || value.ValueKind != JsonValueKind.Number
            || !value.TryGetInt32(out var number))
        {
            return null;
        }

        return number;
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
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers: Contracts or Domain.</param>
    /// <returns>The using namespace names in sorted order.</returns>
    private static List<string> UsingsOf(IReadOnlyList<TransportField> fields, string @namespace, string targetNamespace, string typedIdSegment = "Domain")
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
                    usings.Add(moduleNamespace + "." + typedIdSegment + "." + Naming.PluralPascal(name) + ".Identifiers");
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
