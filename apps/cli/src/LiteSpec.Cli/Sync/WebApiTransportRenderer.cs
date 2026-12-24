using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.OpenApi;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Cli.Scaffold;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SyntaxKind = Microsoft.CodeAnalysis.CSharp.SyntaxKind;
namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the WebApi transport files of every HTTP-reachable use case: the
///     request model from its HTTP-bound inputs, the response model from its
///     outputs, the endpoint contract holding its method, route pattern and
///     success status, the standalone permission and refusal-code constants of
///     the use case, and one refusal-fields file per refusal code of each
///     module. A use case
///     is reachable over HTTP when it declares an <c>http</c> block or a web
///     entry point reaches it, matching the HTTP resolution the scaffold plan
///     uses. Server-derived inputs never travel in the request: an input the
///     endpoint mints from the clock or reads from the verified session stays
///     out, as do the identities the route binds and every input whose source is
///     session, clock or system. A hand-written transport file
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

    /// <summary>One resolved HTTP route binding: the route template placeholder name, any matched YAML input name and node, the C# type, whether it represents an identity, and parameter/property casing.</summary>
    /// <param name="PlaceholderName">The route placeholder name from the route template.</param>
    /// <param name="InputName">The matched input field name, or the placeholder name when implicit.</param>
    /// <param name="CSharpType">The C# type rendered for the route parameter or property.</param>
    /// <param name="Identifies">The identifies target for typed identifiers, or null.</param>
    /// <param name="IsIdType">Whether the parameter represents an identity requiring a guid route constraint.</param>
    /// <param name="InputNode">The matched YAML input element, or null when implicit.</param>
    /// <param name="Meaning">The documentation summary text.</param>
    /// <param name="Required">Whether the input is required.</param>
    private sealed record RouteBinding(
        string PlaceholderName,
        string InputName,
        string CSharpType,
        string? Identifies,
        bool IsIdType,
        JsonElement? InputNode,
        string Meaning,
        bool Required)
    {
        /// <summary>Gets the camelCase parameter name for <c>HandleAsync</c>.</summary>
        public string ParameterName => Naming.Camel(PlaceholderName);

        /// <summary>Gets the PascalCase property name for <c>[AsParameters]</c> route records.</summary>
        public string PropertyName => Naming.Pascal(PlaceholderName);
    }

    /// <summary>One declared constructor parameter or public property discovered on a C# type via Roslyn syntax inspection.</summary>
    /// <param name="Name">The parameter or property identifier.</param>
    /// <param name="TypeName">The declared C# type text.</param>
    /// <param name="IsConstructorParameter">Whether the member is a positional constructor parameter.</param>
    /// <param name="IsRequired">Whether the member is required via constructor or <c>required</c> modifier.</param>
    /// <param name="HasSetter">Whether the property supports init or set assignment.</param>
    private sealed record DeclaredMember(
        string Name,
        string TypeName,
        bool IsConstructorParameter,
        bool IsRequired,
        bool HasSetter);

    /// <summary>The declared constructor/property shape and sibling nested types of a message, result, request, or response type on disk.</summary>
    /// <param name="TypeName">The simple type identifier.</param>
    /// <param name="HasPositionalConstructor">Whether the type declares a positional/public parameterized constructor.</param>
    /// <param name="Members">All declared parameters and public properties.</param>
    /// <param name="NestedTypes">Sibling nested/companion types inspected in the same folder.</param>
    /// <param name="UsingNamespaces">All <c>using</c> namespaces imported by the source files declaring the type.</param>
    private sealed record DeclaredTypeShape(
        string TypeName,
        bool HasPositionalConstructor,
        IReadOnlyList<DeclaredMember> Members,
        IReadOnlyDictionary<string, DeclaredTypeShape> NestedTypes,
        IReadOnlyList<string> UsingNamespaces);

    /// <summary>Per-operation cache of directory scans shared by one <c>Collect</c> pass or one standalone render: each WebApi root scan, folder type shape, parsed file root and refusal category table is built once for the operation and discarded after it, so a later operation on the same model re-reads the disk.</summary>
    private sealed class TransportScanCache
    {
        /// <summary>Gets the first suppressing endpoint file by endpoint type name for each scanned WebApi root, keyed by the normalized root path.</summary>
        internal Dictionary<string, Dictionary<string, string>> SuppressingEndpointsByRoot { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Gets the first suppressing endpoint file by implemented record identifier for each scanned WebApi root, keyed by the normalized root path.</summary>
        internal Dictionary<string, Dictionary<string, string>> SuppressingEndpointsByUseCaseByRoot { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Gets the declared type shape by folder set, type name and generated-file inclusion, including null when the type is not declared.</summary>
        internal Dictionary<string, DeclaredTypeShape?> FolderTypeShapes { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the parsed syntax root by normalized file path, or null for a file that could not be read.</summary>
        internal Dictionary<string, SyntaxNode?> RootsByFile { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Gets or sets the refusal categories read from <see cref="RefusalModulesPath" />, or null when not yet read in this operation.</summary>
        internal Dictionary<string, string>? RefusalCategories { get; set; }

        /// <summary>Gets or sets the behavior modules path the cached refusal categories were read from.</summary>
        internal string? RefusalModulesPath { get; set; }

        /// <summary>Gets or sets the name of the route-mapping method the Platform endpoint contract declares for this operation, or null when not yet resolved.</summary>
        internal string? EndpointMapMethodName { get; set; }
    }

    /// <summary>
    ///     Collects the generated transport files of every HTTP-reachable use case, in
    ///     identifier order: the request model when a body operation has HTTP-bound
    ///     inputs, or the route and query string models when a GET or DELETE operation
    ///     has them, each when no hand-written file of the same name stands in its
    ///     Requests folder, the response
    ///     model when it declares outputs and no hand-written response file stands in
    ///     its Responses folder, the endpoint contract when no hand-written
    ///     contract file stands in its WebApi folder, the standalone permission
    ///     and refusal-code files under the same rule, and one refusal-fields
    ///     file per refusal code of each module. An aggregate-scoped use case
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
        var scanCache = new TransportScanCache();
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

            if (!SyncPlan.MatchesModuleFilter(module) || !SyncPlan.MatchesRecordFilter(record.Id))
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
            var requestTypeName = stem + "Request";
            var responseTypeName = stem + "Response";
            var messageName = stem + (kind == "command" ? "Command" : "Query");
            var messageShape = ReadMessageTypeShape(model, target, module, segment, stem, messageName, scanCache);
            var routeBindings = RouteBindingsOf(record, messageShape);
            var boundInputs = HttpBoundInputs(record, routeBindings);
            var requestFields = ApplyOnDiskIdTypes(FieldsOf(boundInputs, requestTypeName, defaultRequired: false), messageShape);
            var bodyless = MethodOf(record, kind) is "GET" or "DELETE";

            var allowEmptyRouteIds = AllowsEmptyRouteIdentity(model, record);

            if (bodyless)
            {
                var routeFields = RouteTransportFieldsOf(routeBindings, allowEmptyRouteIds);
                var routeHandFile = Path.Combine(requestsFolder, stem + "Route.cs");
                var routeGeneratedPath = Path.Combine(requestsFolder, stem + "Route.generated.cs");

                var routeDisposition = routeFields.Count > 0
                    ? HandDtoDispositionOf(model, scanCache, routeHandFile, stem + "Route", routeFields)
                    : HandDtoDisposition.Generate;

                if (routeDisposition == HandDtoDisposition.ShapeRefused)
                {
                    RecordShapeRefused(model, target.Kind, module, record.Id, routeGeneratedPath, routeHandFile, $"Hand-written '{stem}Route' preserves its custom route wire shape.");
                }
                else if (routeFields.Count > 0 && (bypassSuppression || routeDisposition == HandDtoDisposition.Generate))
                {
                    files.Add(new SyncPlan.SyncedFile(
                        routeGeneratedPath,
                        RenderRouteDotnet(record, stem, webNamespace + ".Requests", target.Namespace, typedIdSegment, model, messageShape, typedIdTarget: target)));
                    AddPartFiles(record, routeFields, stem + "Route", requestsFolder, webNamespace + ".Requests", target.Namespace, files, "route", target.Kind, module, typedIdSegment, bypassSuppression, model, target, scanCache);
                }
                else if (routeFields.Count > 0)
                {
                    RecordSuppressed(model, target.Kind, module, record.Id, routeGeneratedPath, routeHandFile, "file-name");
                }

                var queryFields = ApplyOnDiskIdTypes(QueryStringFieldsOf(record, boundInputs, stem + "QueryString"), messageShape);
                var queryHandFile = Path.Combine(requestsFolder, stem + "QueryString.cs");
                var queryGeneratedPath = Path.Combine(requestsFolder, stem + "QueryString.generated.cs");

                var queryDisposition = queryFields.Count > 0
                    ? HandDtoDispositionOf(model, scanCache, queryHandFile, stem + "QueryString", queryFields)
                    : HandDtoDisposition.Generate;

                if (queryDisposition == HandDtoDisposition.ShapeRefused)
                {
                    RecordShapeRefused(model, target.Kind, module, record.Id, queryGeneratedPath, queryHandFile, $"Hand-written '{stem}QueryString' preserves its custom query-string wire shape.");
                }
                else if (queryFields.Count > 0 && (bypassSuppression || queryDisposition == HandDtoDisposition.Generate))
                {
                    files.Add(new SyncPlan.SyncedFile(
                        queryGeneratedPath,
                        RenderQueryStringDotnet(record, stem, webNamespace + ".Requests", target.Namespace, typedIdSegment, model, messageShape: messageShape, typedIdTarget: target)));
                    AddPartFiles(record, queryFields, stem + "QueryString", requestsFolder, webNamespace + ".Requests", target.Namespace, files, "query-string", target.Kind, module, typedIdSegment, bypassSuppression, model, target, scanCache);
                }
                else if (queryFields.Count > 0)
                {
                    RecordSuppressed(model, target.Kind, module, record.Id, queryGeneratedPath, queryHandFile, "file-name");
                }
            }
            else
            {
                var requestHandFile = Path.Combine(requestsFolder, requestTypeName + ".cs");
                var requestGeneratedPath = Path.Combine(requestsFolder, requestTypeName + ".generated.cs");

                var requestDisposition = requestFields.Count > 0
                    ? HandDtoDispositionOf(model, scanCache, requestHandFile, requestTypeName, requestFields)
                    : HandDtoDisposition.Generate;

                if (requestDisposition == HandDtoDisposition.ShapeRefused)
                {
                    RecordShapeRefused(model, target.Kind, module, record.Id, requestGeneratedPath, requestHandFile, $"Hand-written '{requestTypeName}' preserves its custom request wire shape.");
                }
                else if (requestFields.Count > 0 && (bypassSuppression || requestDisposition == HandDtoDisposition.Generate))
                {
                    files.Add(new SyncPlan.SyncedFile(
                        requestGeneratedPath,
                        RenderRequestDotnet(record, stem, webNamespace + ".Requests", target.Namespace, typedIdSegment, model, messageShape: messageShape, typedIdTarget: target)));
                    AddPartFiles(record, requestFields, requestTypeName, requestsFolder, webNamespace + ".Requests", target.Namespace, files, "request", target.Kind, module, typedIdSegment, bypassSuppression, model, target, scanCache);
                }
                else if (requestFields.Count > 0)
                {
                    RecordSuppressed(model, target.Kind, module, record.Id, requestGeneratedPath, requestHandFile, "file-name");
                }
            }

            var fileDownload = IsFileDownload(record);
            var responseFields = ResponseFieldsOf(record, responseTypeName);
            var responseHandFile = Path.Combine(responsesFolder, responseTypeName + ".cs");
            var responseGeneratedPath = Path.Combine(responsesFolder, responseTypeName + ".generated.cs");

            var responseDisposition = !fileDownload && responseFields.Count > 0
                ? HandDtoDispositionOf(model, scanCache, responseHandFile, responseTypeName, responseFields)
                : HandDtoDisposition.Generate;

            if (responseDisposition == HandDtoDisposition.ShapeRefused)
            {
                RecordShapeRefused(model, target.Kind, module, record.Id, responseGeneratedPath, responseHandFile, $"Hand-written '{responseTypeName}' preserves its custom response wire shape.");
            }
            else if (!fileDownload && responseFields.Count > 0 && (bypassSuppression || responseDisposition == HandDtoDisposition.Generate))
            {
                files.Add(new SyncPlan.SyncedFile(
                    responseGeneratedPath,
                    RenderResponseDotnet(record, stem, webNamespace + ".Responses", target.Namespace, typedIdSegment, model, typedIdTarget: target)));
                AddPartFiles(record, responseFields, responseTypeName, responsesFolder, webNamespace + ".Responses", target.Namespace, files, "response", target.Kind, module, typedIdSegment, bypassSuppression, model, target, scanCache);
            }
            else if (!fileDownload && responseFields.Count > 0)
            {
                RecordSuppressed(model, target.Kind, module, record.Id, responseGeneratedPath, responseHandFile, "file-name");
            }

            var refusalCodes = RefusalCodesOf(model, record);
            var contractHandFile = Path.Combine(webFolder, stem + "EndpointContract.cs");
            var contractGeneratedPath = Path.Combine(webFolder, stem + "EndpointContract.generated.cs");

            if (bypassSuppression || !DeclaresType(model, scanCache, contractHandFile, stem + "EndpointContract"))
            {
                files.Add(new SyncPlan.SyncedFile(
                    contractGeneratedPath,
                    RenderEndpointContractDotnet(record, stem, webNamespace)));
            }
            else
            {
                RecordSuppressed(model, target.Kind, module, record.Id, contractGeneratedPath, contractHandFile, "file-name");
            }

            if (DeclaredPermissionOf(record) is not null)
            {
                var permissionsHandFile = Path.Combine(webFolder, stem + "Permissions.cs");
                var permissionsGeneratedPath = Path.Combine(webFolder, stem + "Permissions.generated.cs");

                if (bypassSuppression || !DeclaresType(model, scanCache, permissionsHandFile, stem + "Permissions"))
                {
                    files.Add(new SyncPlan.SyncedFile(
                        permissionsGeneratedPath,
                        RenderPermissionsDotnet(record, stem, webNamespace)!));
                }
                else
                {
                    RecordSuppressed(model, target.Kind, module, record.Id, permissionsGeneratedPath, permissionsHandFile, "file-name");
                }
            }

            if (refusalCodes.Count > 0)
            {
                var refusalCodesHandFile = Path.Combine(webFolder, stem + "RefusalCodes.cs");
                var refusalCodesGeneratedPath = Path.Combine(webFolder, stem + "RefusalCodes.generated.cs");

                if (bypassSuppression || !DeclaresType(model, scanCache, refusalCodesHandFile, stem + "RefusalCodes"))
                {
                    files.Add(new SyncPlan.SyncedFile(
                        refusalCodesGeneratedPath,
                        RenderRefusalCodesDotnet(model, record, stem, webNamespace)!));
                }
                else
                {
                    RecordSuppressed(model, target.Kind, module, record.Id, refusalCodesGeneratedPath, refusalCodesHandFile, "file-name");
                }
            }

            var suppressingEndpoint = FindSuppressingEndpoint(model, scanCache, webApiRoot, stem, record.Id);
            var endpointPath = Path.Combine(webFolder, stem + "Endpoint.generated.cs");
            var shapeRefusalReason = EndpointShapeRefusalReason(model, record, suppressingEndpoint, scanCache);

            if (shapeRefusalReason is not null)
            {
                RecordShapeRefused(model, target.Kind, module, record.Id, endpointPath, suppressingEndpoint, shapeRefusalReason);
            }
            else if (bypassSuppression || suppressingEndpoint is null)
            {
                var (inputsNamespace, outputsNamespace) = SyncPlan.MessageNamespacesOf(
                    model,
                    target,
                    record,
                    module,
                    segment,
                    stem);

                files.Add(new SyncPlan.SyncedFile(
                    endpointPath,
                    RenderEndpointDotnetCore(
                        record,
                        stem,
                        webNamespace,
                        inputsNamespace,
                        outputsNamespace,
                        webNamespace + ".Requests",
                        webNamespace + ".Responses",
                        target.Namespace,
                        model,
                        target,
                        scanCache)));
            }
            else
            {
                RecordSuppressed(model, target.Kind, module, record.Id, endpointPath, suppressingEndpoint, "file-name");
            }

            if (refusalCodes.Count > 0)
            {
                if (!refusalFieldsByModule.TryGetValue(module, out var refusalEntry))
                {
                    refusalEntry = (moduleFolder, moduleNamespace, new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal));
                    refusalFieldsByModule[module] = refusalEntry;
                }

                var fieldNames = new SortedSet<string>(
                    boundInputs
                        .Concat(routeBindings.Where(binding => binding.InputNode is not null).Select(binding => binding.InputNode!.Value))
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
            var refusalsFolder = Path.Combine(refusalEntry.ModuleFolder, "WebApi", "Refusals");
            var refusalsRelativeFolder = Path.GetRelativePath(model.Config.Root, refusalsFolder).Replace('\\', '/');
            var taken = new HashSet<string>(StringComparer.Ordinal);
            var emittedPaths = new List<string>();

            foreach (var (code, fields) in refusalEntry.FieldsByCode.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                var key = code.Contains('.', StringComparison.Ordinal)
                    ? code[(code.IndexOf('.', StringComparison.Ordinal) + 1)..]
                    : code;
                var typeName = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(key), taken) + "RefusalFields";
                var generatedPath = Path.Combine(refusalsFolder, typeName + ".generated.cs");
                var handFile = Path.Combine(refusalsFolder, typeName + ".cs");
                emittedPaths.Add(generatedPath);

                if (!bypassSuppression && DeclaresType(model, scanCache, handFile, typeName))
                {
                    RecordSuppressed(model, target.Kind, module, $"module/{module}", generatedPath, handFile, "file-name");
                    continue;
                }

                files.Add(new SyncPlan.SyncedFile(
                    generatedPath,
                    RenderRefusalFieldsDotnet(refusalEntry.ModuleNamespace, code, typeName, [.. fields])));
            }

            if (emittedPaths.Count == 0)
            {
                continue;
            }

            var firstGeneratedRelative = Path.GetRelativePath(model.Config.Root, emittedPaths[0]).Replace('\\', '/');
            string[] legacyGeneratedPaths =
            [
                Path.Combine(refusalEntry.ModuleFolder, "Generated", "RefusalFields.generated.cs"),
                Path.Combine(refusalEntry.ModuleFolder, modulePascal + "RefusalFields.generated.cs"),
                Path.Combine(refusalsFolder, modulePascal + "RefusalFields.generated.cs"),
            ];

            foreach (var legacyGeneratedPath in legacyGeneratedPaths)
            {
                if (emittedPaths.Contains(legacyGeneratedPath, StringComparer.OrdinalIgnoreCase)
                    || !File.Exists(legacyGeneratedPath)
                    || SyncPlan.IsDeletedPath(legacyGeneratedPath))
                {
                    continue;
                }

                var legacyRelative = Path.GetRelativePath(model.Config.Root, legacyGeneratedPath).Replace('\\', '/');
                SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
                    target.Kind,
                    module,
                    $"module/{module}",
                    legacyRelative,
                    "deleted",
                    firstGeneratedRelative,
                    "moved",
                    $"The refusal-fields files now render under '{refusalsRelativeFolder}'; the former file at '{legacyRelative}' is stale and is registered for deletion."));
            }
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

    /// <summary>Records one shape-refused endpoint in the active sync audit sink.</summary>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="kind">The sync target kind.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="recordId">The record identifier the endpoint implements.</param>
    /// <param name="targetPath">The generated endpoint path.</param>
    /// <param name="suppressorPath">The optional hand-written endpoint path.</param>
    /// <param name="reason">The refusal reason.</param>
    private static void RecordShapeRefused(ProjectModel model, string kind, string module, string recordId, string targetPath, string? suppressorPath, string reason)
    {
        var targetRelative = Path.GetRelativePath(model.Config.Root, targetPath).Replace('\\', '/');
        var suppressorRelative = suppressorPath is null
            ? null
            : Path.GetRelativePath(model.Config.Root, suppressorPath).Replace('\\', '/');
        SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(kind, module, recordId, targetRelative, "shape-refused", suppressorRelative, "shape-gate", reason));
    }

    /// <summary>Determines whether generating an endpoint for <paramref name="useCase" /> must be shape-refused due to an incompatible session binder claim or a specialized hand-written HTTP endpoint shape.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="useCase">The use case record.</param>
    /// <param name="suppressingEndpoint">The existing non-partial or overriding hand-written endpoint path, if any.</param>
    /// <param name="cache">The per-operation scan cache.</param>
    /// <returns>The human-readable refusal reason, or null when standard endpoint generation applies.</returns>
    private static string? EndpointShapeRefusalReason(ProjectModel model, Record useCase, string? suppressingEndpoint, TransportScanCache cache)
    {
        var sessionBinder = EffectiveSessionBinderOf(model, useCase);

        foreach (var input in useCase.Objects(RecordFields.Inputs))
        {
            if (!SyncPlan.IsTopLevelFieldName(TextOf(input, RecordFields.Name))
                || !BindsFromSession(input))
            {
                continue;
            }

            var inputName = TextOf(input, RecordFields.Name) ?? "";
            var (propName, hasMember) = ResolveSessionMember(model, sessionBinder, input);

            if (hasMember == false)
            {
                return $"Verified claim input '{inputName}' requires member '{propName}', which '{sessionBinder}' does not declare.";
            }

            if (hasMember is null && string.Equals(propName, "Session", StringComparison.Ordinal))
            {
                return $"Verified claim input '{inputName}' requires a session member on '{sessionBinder}' that cannot be resolved.";
            }
        }

        if (suppressingEndpoint is not { Length: > 0 } || !File.Exists(suppressingEndpoint) || SyncPlan.IsDeletedPath(suppressingEndpoint))
        {
            return null;
        }

        var root = FileRootOf(model, cache, suppressingEndpoint);

        if (root is null)
        {
            return null;
        }

        foreach (var parameter in root.DescendantNodes().OfType<ParameterSyntax>())
        {
            foreach (var attribute in parameter.AttributeLists.SelectMany(list => list.Attributes))
            {
                var attributeName = SimpleSyntaxName(attribute.Name);

                if (attributeName is "FromForm" or "FromFormAttribute")
                {
                    return $"Hand-written endpoint binds [FromForm] parameter '{parameter.Identifier.ValueText}'.";
                }
            }

            if (parameter.Type is null)
            {
                continue;
            }

            var typeName = SimpleSyntaxName(parameter.Type);

            if (typeName is "HttpContext" or "HttpRequest" or "HttpResponse" or "IFormFile" or "IFormFileCollection")
            {
                return $"Hand-written endpoint uses specialized HTTP parameter type '{typeName}'.";
            }

            if ((typeName == "OptionalSession"
                    || typeName.StartsWith("Verified", StringComparison.Ordinal)
                    || typeName.EndsWith("Session", StringComparison.Ordinal))
                && !string.Equals(typeName, sessionBinder, StringComparison.Ordinal))
            {
                return $"Hand-written endpoint binds session type '{typeName}' instead of configured '{sessionBinder}'.";
            }
        }

        foreach (var invocation in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (invocation.Expression is not MemberAccessExpressionSyntax access)
            {
                continue;
            }

            var methodName = access.Name.Identifier.ValueText;

            if (methodName == "DisableAntiforgery")
            {
                return "Hand-written endpoint calls DisableAntiforgery for multipart form handling.";
            }

            if (methodName is "Redirect" or "RedirectToRoute" or "File" or "Stream")
            {
                var receiverName = SimpleSyntaxName(access.Expression);

                if (receiverName is "Results" or "TypedResults")
                {
                    return $"Hand-written endpoint returns '{receiverName}.{methodName}'.";
                }
            }
        }

        foreach (var access in root.DescendantNodes().OfType<MemberAccessExpressionSyntax>())
        {
            if (access.Name.Identifier.ValueText == "Cookies")
            {
                return "Hand-written endpoint reads or sets HTTP cookies.";
            }
        }

        foreach (var identifier in root.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (identifier.Identifier.ValueText == "RedirectHttpResult")
            {
                return "Hand-written endpoint returns RedirectHttpResult.";
            }
        }

        return null;
    }

    /// <summary>Extracts the unqualified simple identifier name from a type or member-access syntax node.</summary>
    /// <param name="node">The syntax node to inspect.</param>
    /// <returns>The simple identifier text without generic arguments, nullable markers, or namespace qualifiers.</returns>
    private static string SimpleSyntaxName(SyntaxNode node)
    {
        return node switch
        {
            NullableTypeSyntax nullable => SimpleSyntaxName(nullable.ElementType),
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            AliasQualifiedNameSyntax aliasQualified => aliasQualified.Name.Identifier.ValueText,
            MemberAccessExpressionSyntax memberAccess => memberAccess.Name.Identifier.ValueText,
            GenericNameSyntax generic => generic.Identifier.ValueText,
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            _ => "",
        };
    }

    /// <summary>The path of a non-generated endpoint file that suppresses <c>{Stem}Endpoint.generated.cs</c>: any hand-written <c>{Stem}Endpoint</c> class declaration, partial or not, because the generated endpoint is sealed and non-partial, or any hand-written endpoint type anywhere under the module WebApi root whose documentation carries an <c>implements</c> tag naming the use case, so a differently named hand-written endpoint that already maps the same route is never duplicated. The WebApi root scan is built once per operation and reused for every stem asked about under that root.</summary>
    /// <param name="model">The built project model holding the parsed source trees, or null when rendering standalone.</param>
    /// <param name="cache">The per-operation scan cache.</param>
    /// <param name="webApiRoot">The module's <c>WebApi/</c> directory.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="useCaseId">The use case record identifier.</param>
    /// <returns>The suppressing file path, or null when generation should proceed.</returns>
    private static string? FindSuppressingEndpoint(ProjectModel? model, TransportScanCache cache, string webApiRoot, string stem, string useCaseId)
    {
        var rootKey = NormalizeScanKey(webApiRoot);

        cache.SuppressingEndpointsByRoot.TryGetValue(rootKey, out var byName);
        cache.SuppressingEndpointsByUseCaseByRoot.TryGetValue(rootKey, out var byUseCaseId);

        if (byName is null || byUseCaseId is null)
        {
            byName ??= new Dictionary<string, string>(StringComparer.Ordinal);
            byUseCaseId ??= new Dictionary<string, string>(StringComparer.Ordinal);
            cache.SuppressingEndpointsByRoot[rootKey] = byName;
            cache.SuppressingEndpointsByUseCaseByRoot[rootKey] = byUseCaseId;
            ScanSuppressingEndpoints(model, cache, webApiRoot, byName, byUseCaseId);
        }

        if (byName.TryGetValue(stem + "Endpoint", out var suppressor))
        {
            return suppressor;
        }

        return byUseCaseId.TryGetValue(useCaseId, out var implementingSuppressor)
            ? implementingSuppressor
            : null;
    }

    /// <summary>Whether one type declaration counts as a hand-written endpoint: it implements the Platform endpoint contract, or it declares the route-mapping method directly.</summary>
    /// <param name="declaration">The type declaration to inspect.</param>
    /// <returns>True when the declaration is an endpoint type.</returns>
    private static bool IsEndpointDeclaration(TypeDeclarationSyntax declaration)
    {
        if (declaration.BaseList is not null
            && declaration.BaseList.Types.Any(baseType => string.Equals(SimpleSyntaxName(baseType.Type), "IEndpoint", StringComparison.Ordinal)))
        {
            return true;
        }

        return declaration.Members.OfType<MethodDeclarationSyntax>()
            .Any(method => method.Identifier.ValueText is "Map" or "MapEndpoint");
    }

    /// <summary>The record identifiers named by the <c>implements</c> tags in the leading documentation trivia of one declaration, in the order they stand.</summary>
    /// <param name="declaration">The type declaration to inspect.</param>
    /// <returns>The implemented record identifiers.</returns>
    private static IEnumerable<string> ImplementedRecordIdsOf(TypeDeclarationSyntax declaration)
    {
        var trivia = declaration.GetLeadingTrivia().ToString();
        var searchFrom = 0;

        while (searchFrom < trivia.Length)
        {
            var open = trivia.IndexOf("<implements>", searchFrom, StringComparison.Ordinal);

            if (open < 0)
            {
                yield break;
            }

            var valueStart = open + "<implements>".Length;
            var close = trivia.IndexOf("</implements>", valueStart, StringComparison.Ordinal);

            if (close < 0)
            {
                yield break;
            }

            var recordId = trivia[valueStart..close].Trim();

            if (recordId.Length > 0)
            {
                yield return recordId;
            }

            searchFrom = close + "</implements>".Length;
        }
    }

    /// <summary>Scans one WebApi root once, recording the first file declaring each top-level type name and the first hand-written endpoint file implementing each record identifier, in enumeration order.</summary>
    /// <param name="model">The built project model holding the parsed source trees, or null when rendering standalone.</param>
    /// <param name="cache">The per-operation scan cache.</param>
    /// <param name="webApiRoot">The module's <c>WebApi/</c> directory.</param>
    /// <param name="byName">Receives each declared type name with the first file that declares it.</param>
    /// <param name="byUseCaseId">Receives each implemented record identifier with the first hand-written endpoint file that implements it.</param>
    private static void ScanSuppressingEndpoints(ProjectModel? model, TransportScanCache cache, string webApiRoot, Dictionary<string, string> byName, Dictionary<string, string> byUseCaseId)
    {
        if (!Directory.Exists(webApiRoot))
        {
            return;
        }

        try
        {
            foreach (var file in Directory.EnumerateFiles(webApiRoot, "*.cs", SearchOption.AllDirectories))
            {
                if (Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                    || SyncPlan.IsDeletedPath(file))
                {
                    continue;
                }

                var relative = Path.GetRelativePath(webApiRoot, file);
                var segments = relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

                if (segments.Any(segment => segment is "bin" or "obj"))
                {
                    continue;
                }

                var root = FileRootOf(model, cache, file);

                if (root is null)
                {
                    continue;
                }

                foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    if (declaration.Parent is TypeDeclarationSyntax)
                    {
                        continue;
                    }

                    byName.TryAdd(declaration.Identifier.ValueText, file);

                    if (IsEndpointDeclaration(declaration))
                    {
                        foreach (var implementedId in ImplementedRecordIdsOf(declaration))
                        {
                            byUseCaseId.TryAdd(implementedId, file);
                        }
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Keep the endpoint files found before the enumeration failed.
        }
    }

    /// <summary>Renders the request model of one HTTP-reachable use case from its HTTP-bound inputs: the caller inputs that are not route identities and not server-derived.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="requestNamespace">The C# namespace of the Requests folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers: Contracts or Domain.</param>
    /// <param name="model">Optional built project model resolving Kernel-hosted identifiers.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderRequestDotnet(Record useCase, string stem, string requestNamespace, string targetNamespace, string typedIdSegment = "Domain", ProjectModel? model = null, SyncTarget? typedIdTarget = null) =>
        RenderRequestDotnet(useCase, stem, requestNamespace, targetNamespace, typedIdSegment, model, messageShape: null, typedIdTarget: typedIdTarget);

    /// <summary>Renders the request model using an optional inspected message shape for child identifier fields the message declares.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="requestNamespace">The C# namespace of the Requests folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers: Contracts or Domain.</param>
    /// <param name="model">Optional built project model resolving Kernel-hosted identifiers.</param>
    /// <param name="messageShape">Optional inspected message shape resolving child identifier types.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderRequestDotnet(Record useCase, string stem, string requestNamespace, string targetNamespace, string typedIdSegment, ProjectModel? model, DeclaredTypeShape? messageShape, SyncTarget? typedIdTarget = null)
    {
        var typeName = stem + "Request";
        var title = useCase.Title.Length > 0 ? useCase.Title : useCase.Id;
        var routeBindings = RouteBindingsOf(useCase, messageShape);

        return RenderRecordDotnet(
            useCase,
            typeName,
            requestNamespace,
            targetNamespace,
            ApplyOnDiskIdTypes(FieldsOf(HttpBoundInputs(useCase, routeBindings), typeName, defaultRequired: false), messageShape),
            title + " over HTTP.",
            "request",
            typedIdSegment: typedIdSegment,
            model: model,
            typedIdTarget: typedIdTarget);
    }

    /// <summary>Renders the route model of one bodyless HTTP-reachable use case: its typed route identities, each bound with FromRoute, for the endpoint to bind with AsParameters.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="requestNamespace">The C# namespace of the Requests folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers: Contracts or Domain.</param>
    /// <param name="model">Optional built project model resolving Kernel-hosted identifiers.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderRouteDotnet(Record useCase, string stem, string requestNamespace, string targetNamespace, string typedIdSegment = "Domain", ProjectModel? model = null, SyncTarget? typedIdTarget = null) =>
        RenderRouteDotnet(useCase, stem, requestNamespace, targetNamespace, typedIdSegment, model, messageShape: null, typedIdTarget: typedIdTarget);

    /// <summary>Renders the route model of one bodyless HTTP-reachable use case using an optional inspected message shape for implicit placeholders.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="requestNamespace">The C# namespace of the Requests folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers: Contracts or Domain.</param>
    /// <param name="model">Optional built project model resolving Kernel-hosted identifiers.</param>
    /// <param name="messageShape">Optional inspected message shape resolving implicit route placeholders.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderRouteDotnet(Record useCase, string stem, string requestNamespace, string targetNamespace, string typedIdSegment, ProjectModel? model, DeclaredTypeShape? messageShape, SyncTarget? typedIdTarget = null)
    {
        var typeName = stem + "Route";
        var title = useCase.Title.Length > 0 ? useCase.Title : useCase.Id;

        return RenderRecordDotnet(
            useCase,
            typeName,
            requestNamespace,
            targetNamespace,
            RouteTransportFieldsOf(RouteBindingsOf(useCase, messageShape), AllowsEmptyRouteIdentity(model, useCase)),
            title + " route values over HTTP.",
            "route",
            "route",
            typedIdSegment,
            model,
            typedIdTarget);
    }

    /// <summary>Renders the query string model of one bodyless HTTP-reachable use case: its caller inputs that are not route identities, each bound with FromQuery under its camelCase name, for the endpoint to bind with AsParameters.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="requestNamespace">The C# namespace of the Requests folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers: Contracts or Domain.</param>
    /// <param name="model">Optional built project model resolving Kernel-hosted identifiers.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderQueryStringDotnet(Record useCase, string stem, string requestNamespace, string targetNamespace, string typedIdSegment = "Domain", ProjectModel? model = null, SyncTarget? typedIdTarget = null) =>
        RenderQueryStringDotnet(useCase, stem, requestNamespace, targetNamespace, typedIdSegment, model, messageShape: null, typedIdTarget: typedIdTarget);

    /// <summary>Renders the query string model using an optional inspected message shape for child identifier fields the message declares.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="requestNamespace">The C# namespace of the Requests folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers: Contracts or Domain.</param>
    /// <param name="model">Optional built project model resolving Kernel-hosted identifiers.</param>
    /// <param name="messageShape">Optional inspected message shape resolving child identifier types.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderQueryStringDotnet(Record useCase, string stem, string requestNamespace, string targetNamespace, string typedIdSegment, ProjectModel? model, DeclaredTypeShape? messageShape, SyncTarget? typedIdTarget = null)
    {
        var typeName = stem + "QueryString";
        var title = useCase.Title.Length > 0 ? useCase.Title : useCase.Id;
        var boundInputs = HttpBoundInputs(useCase, RouteBindingsOf(useCase, messageShape));

        return RenderRecordDotnet(
            useCase,
            typeName,
            requestNamespace,
            targetNamespace,
            ApplyOnDiskIdTypes(QueryStringFieldsOf(useCase, boundInputs, typeName), messageShape),
            title + " query string over HTTP.",
            "query-string",
            "query-string",
            typedIdSegment,
            model,
            typedIdTarget);
    }

    /// <summary>Renders the response model of one HTTP-reachable use case from its outputs: the command output fields, or every query output group flattened in record order.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="responseNamespace">The C# namespace of the Responses folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers: Contracts or Domain.</param>
    /// <param name="model">Optional built project model resolving Kernel-hosted identifiers.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderResponseDotnet(Record useCase, string stem, string responseNamespace, string targetNamespace, string typedIdSegment = "Domain", ProjectModel? model = null, SyncTarget? typedIdTarget = null)
    {
        var typeName = stem + "Response";
        var title = useCase.Title.Length > 0 ? useCase.Title : useCase.Id;

        return RenderRecordDotnet(
            useCase,
            typeName,
            responseNamespace,
            targetNamespace,
            ResponseFieldsOf(useCase, typeName),
            title + " answer over HTTP.",
            "response",
            typedIdSegment: typedIdSegment,
            model: model,
            typedIdTarget: typedIdTarget);
    }

    /// <summary>
    ///     Renders the endpoint contract of one HTTP-reachable use case as C#: a static class
    ///     holding the HTTP method, the route pattern with each route
    ///     identity as a parameter, and the success status, so a Minimal API endpoint binds the
    ///     compiled constants instead of repeating magic strings. The declared permission and
    ///     refusal-code constants render as standalone sibling files beside this contract.
    /// </summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="webNamespace">The C# namespace of the WebApi use case folder.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderEndpointContractDotnet(Record useCase, string stem, string webNamespace)
    {
        var kind = useCase.Field(RecordFields.Kind) ?? "query";
        Identifiers.TrySplit(useCase.Id, out _, out var module, out var useCaseName);
        var method = MethodOf(useCase, kind);
        var pattern = PatternOf(useCase, module ?? "", useCaseName);
        var status = SuccessStatusOf(useCase, kind, method);
        var title = useCase.Title.Length > 0 ? useCase.Title : useCase.Id;
        var lines = new List<string>(SyncNaming.FileHeaderLines())
        {
            $"namespace {webNamespace};",
            "",
        };
        lines.AddRange(SyncNaming.XmlDocLines(title + " endpoint contract.", ""));
        lines.Add(SyncNaming.ImplementsLine(useCase.Id, "contract"));
        lines.Add($"public static class {stem}EndpointContract");
        lines.Add("{");
        lines.Add("    /// <summary>Gets the HTTP method the endpoint answers on.</summary>");
        lines.Add($"    public const string Method = \"{SyncNaming.EscapeLiteral(method)}\";");
        lines.Add("");
        lines.Add("    /// <summary>Gets the route pattern the endpoint answers on.</summary>");
        lines.Add($"    public const string Pattern = \"{SyncNaming.EscapeLiteral(pattern)}\";");
        lines.Add("");
        lines.Add("    /// <summary>Gets the HTTP status the endpoint returns on success.</summary>");
        lines.Add($"    public const int SuccessStatus = {status};");

        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    ///     Renders the standalone permission constants of one HTTP-reachable use case as C#:
    ///     a static class holding the one permission the endpoint requires, or null when the
    ///     use case declares no granted permission and no file renders.
    /// </summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="webNamespace">The C# namespace of the WebApi use case folder.</param>
    /// <returns>The file text with LF line endings, or null when the use case declares no permission.</returns>
    public static string? RenderPermissionsDotnet(Record useCase, string stem, string webNamespace)
    {
        if (DeclaredPermissionOf(useCase) is not { } permission)
        {
            return null;
        }

        var key = permission.StartsWith("permission/", StringComparison.Ordinal)
            ? permission["permission/".Length..]
            : permission;
        var title = useCase.Title.Length > 0 ? useCase.Title : useCase.Id;
        var lines = new List<string>(SyncNaming.FileHeaderLines())
        {
            $"namespace {webNamespace};",
            "",
        };
        lines.AddRange(SyncNaming.XmlDocLines(title + " permissions.", ""));
        lines.Add(SyncNaming.ImplementsLine(useCase.Id, "permissions"));
        lines.Add($"public static class {stem}Permissions");
        lines.Add("{");
        lines.Add("    /// <summary>Gets the permission identifier the endpoint requires.</summary>");
        lines.Add($"    public const string {SyncNaming.ConstName(key)} = \"{SyncNaming.EscapeLiteral(permission)}\";");
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    ///     Renders the standalone refusal-code constants of one HTTP-reachable use case as C#:
    ///     a static class holding one constant per declared refusal code, or null when the
    ///     use case declares no refusal code and no file renders.
    /// </summary>
    /// <param name="model">The built project model holding the result records, or null when the caller renders one record alone.</param>
    /// <param name="useCase">The use case record.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="webNamespace">The C# namespace of the WebApi use case folder.</param>
    /// <returns>The file text with LF line endings, or null when the use case declares no refusal code.</returns>
    public static string? RenderRefusalCodesDotnet(ProjectModel? model, Record useCase, string stem, string webNamespace)
    {
        var refusals = RefusalCodesOf(model, useCase);

        if (refusals.Count == 0)
        {
            return null;
        }

        var title = useCase.Title.Length > 0 ? useCase.Title : useCase.Id;
        var lines = new List<string>(SyncNaming.FileHeaderLines())
        {
            $"namespace {webNamespace};",
            "",
        };
        lines.AddRange(SyncNaming.XmlDocLines(title + " refusal codes.", ""));
        lines.Add(SyncNaming.ImplementsLine(useCase.Id, "refusals"));
        lines.Add($"public static class {stem}RefusalCodes");
        lines.Add("{");
        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var code in refusals)
        {
            var key = code.Contains('.', StringComparison.Ordinal)
                ? code[(code.IndexOf('.', StringComparison.Ordinal) + 1)..]
                : code;
            var name = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(key), taken);
            lines.Add($"    /// <summary>The {SyncNaming.EscapeXml(code)} refusal code.</summary>");
            lines.Add($"    public const string {name} = \"{SyncNaming.EscapeLiteral(code)}\";");
        }

        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The permission the use case grants, or null when it declares none or an empty grant.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The granted permission identifier, or null.</returns>
    private static string? DeclaredPermissionOf(Record useCase) =>
        UseCaseQueries.GrantedPermission(useCase) is { Length: > 0 } permission ? permission : null;

    /// <summary>
    ///     Renders the refusal-fields file of one refusal code of one module as C#: a standalone
    ///     static class, named for the code, holding the refusal <c>Code</c> constant and the
    ///     <c>Fields</c> names of the request fields of the operations that declare the refusal,
    ///     so a client maps a refusal back to the fields it sent. One file renders per code;
    ///     the type name matches the file stem, and the class carries the refusal code as the
    ///     rule record identifier in its <c>refusal-fields</c> trace mark.
    /// </summary>
    /// <param name="moduleNamespace">The C# namespace of the module.</param>
    /// <param name="code">The refusal code, such as lending.not-found.</param>
    /// <param name="typeName">The standalone type name, which is also the file stem, such as NotFoundRefusalFields.</param>
    /// <param name="fields">The sorted request field names of the declaring operations.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderRefusalFieldsDotnet(string moduleNamespace, string code, string typeName, IReadOnlyList<string> fields)
    {
        var lines = new List<string>(SyncNaming.FileHeaderLines())
        {
            $"namespace {moduleNamespace};",
            "",
        };
        lines.AddRange(SyncNaming.XmlDocLines($"The {code} refusal and the request fields of its declaring operations.", ""));
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add($"public static class {typeName}");
        lines.Add("{");
        lines.Add("    /// <summary>Gets the refusal code.</summary>");
        lines.Add($"    public const string Code = \"{SyncNaming.EscapeLiteral(code)}\";");
        lines.Add("");
        lines.Add("    /// <summary>Gets the request field names the declaring operations accept.</summary>");
        lines.Add($"    public static readonly string[] Fields = {StringArrayOf(fields)};");
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the generated endpoint of one HTTP-reachable use case as C#: a public sealed class implementing the Platform endpoint contract, mapping its route with the PascalCase operation name and handling the call through the mediator. A use case whose result carries a file, stream or binary download returns the bytes directly as an <c>IResult</c> instead of a JSON response model, and a use case whose serving audience admits no signed-in session binds a nullable session.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="webNamespace">The C# namespace of the WebApi use case folder.</param>
    /// <param name="inputsNamespace">The C# namespace holding the message type.</param>
    /// <param name="outputsNamespace">The C# namespace holding the result type.</param>
    /// <param name="requestsNamespace">The C# namespace holding the request type.</param>
    /// <param name="responsesNamespace">The C# namespace holding the response type.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="model">The built project model holding the result and query records, or null when the caller renders one record alone.</param>
    /// <param name="target">The validated sync target used to resolve the module folder and message shapes, or null for the defaults.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderEndpointDotnet(Record useCase, string stem, string webNamespace, string inputsNamespace, string outputsNamespace, string requestsNamespace, string responsesNamespace, string targetNamespace, ProjectModel? model = null, SyncTarget? target = null) =>
        RenderEndpointDotnetCore(useCase, stem, webNamespace, inputsNamespace, outputsNamespace, requestsNamespace, responsesNamespace, targetNamespace, model, target, new TransportScanCache());

    /// <summary>Renders the generated endpoint of one HTTP-reachable use case sharing the per-operation scan cache of the caller.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="webNamespace">The C# namespace of the WebApi use case folder.</param>
    /// <param name="inputsNamespace">The C# namespace holding the message type.</param>
    /// <param name="outputsNamespace">The C# namespace holding the result type.</param>
    /// <param name="requestsNamespace">The C# namespace holding the request type.</param>
    /// <param name="responsesNamespace">The C# namespace holding the response type.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="model">The built project model holding the result and query records, or null when the caller renders one record alone.</param>
    /// <param name="target">The validated sync target used to resolve the module folder and message shapes, or null for the defaults.</param>
    /// <param name="cache">The per-operation scan cache.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderEndpointDotnetCore(Record useCase, string stem, string webNamespace, string inputsNamespace, string outputsNamespace, string requestsNamespace, string responsesNamespace, string targetNamespace, ProjectModel? model, SyncTarget? target, TransportScanCache cache)
    {
        var kind = useCase.Field(RecordFields.Kind) ?? "query";
        Identifiers.TrySplit(useCase.Id, out _, out var module, out var useCaseName);
        var isCommand = kind == "command";
        var segment = model is not null ? AggregateSegmentOf(model, useCase) ?? "Module" : "Module";
        var messageName = stem + (isCommand ? "Command" : "Query");
        var resultName = UseCaseMessagesRenderer.ResultNameOf(stem, kind);
        var messageShape = ReadMessageTypeShape(model, target, module, segment, stem, messageName, cache);
        var resultShape = ReadResultTypeShape(model, target, module, segment, stem, resultName, cache);
        var method = MethodOf(useCase, kind);
        var pattern = PatternOf(useCase, module ?? "", useCaseName, messageShape);
        var title = useCase.Title.Length > 0 ? useCase.Title : useCase.Id;
        var inputs = useCase.Objects(RecordFields.Inputs)
            .Where(input => SyncPlan.IsTopLevelFieldName(TextOf(input, RecordFields.Name)))
            .ToList();
        var routeBindings = RouteBindingsOf(useCase, messageShape);
        var routeNames = new HashSet<string>(
            routeBindings.Where(binding => binding.InputNode is not null).Select(binding => binding.InputName),
            StringComparer.Ordinal);
        var bodyless = method is "GET" or "DELETE";
        var boundInputs = HttpBoundInputs(useCase, routeBindings);
        string? requestsFolder = null;
        string? responsesFolder = null;

        if (model is not null && target is not null && module is { Length: > 0 })
        {
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var webFolder = Path.Combine(moduleFolder, "WebApi", segment, stem);
            requestsFolder = Path.Combine(webFolder, "Requests");
            responsesFolder = Path.Combine(webFolder, "Responses");
        }

        var requestShape = !bodyless && requestsFolder is not null
            ? ReadFolderTypeShape(model, cache, [requestsFolder], stem + "Request", includeGenerated: false)
            : null;
        var queryShape = bodyless && requestsFolder is not null
            ? ReadFolderTypeShape(model, cache, [requestsFolder], stem + "QueryString", includeGenerated: false)
            : null;
        var routeShape = bodyless && requestsFolder is not null
            ? ReadFolderTypeShape(model, cache, [requestsFolder], stem + "Route", includeGenerated: false)
            : null;
        var responseShape = responsesFolder is not null
            ? ReadFolderTypeShape(model, cache, [responsesFolder], stem + "Response", includeGenerated: false)
            : null;

        var queryFields = bodyless ? QueryStringFieldsOf(useCase, boundInputs, stem + "QueryString") : [];
        var queryNames = new HashSet<string>(boundInputs.Select(input => TextOf(input, RecordFields.Name) ?? ""), StringComparer.Ordinal);
        var hasRequest = !bodyless && (boundInputs.Count > 0 || requestShape is { Members.Count: > 0 });
        var hasRoute = bodyless && (routeBindings.Count > 0 || routeShape is { Members.Count: > 0 });
        var hasQuery = bodyless && (queryFields.Count > 0 || queryShape is { Members.Count: > 0 });
        var messageInputs = MessageInputsOf(model, target, module, segment, stem, messageName, inputs, cache);
        var hasClock = messageInputs.Any(input =>
            !routeNames.Contains(TextOf(input, RecordFields.Name) ?? "")
            && IsServerMinted(input)
            && (TextOf(input, RecordFields.Type) ?? "") is "date-time" or "date");
        var outputs = OutputNodes(useCase);
        var downloadField = FileDownloadFieldOf(useCase);
        var hasResponse = downloadField is null && (outputs.Count > 0 || responseShape is not null);
        var createdTemplate = TextOf(ObjectOf(useCase.Raw, RecordFields.Http), RecordFields.Created);
        var creation = hasResponse && isCommand
            && ((method == "POST" && !HasLoadInput(useCase)) || createdTemplate is { Length: > 0 });
        var refusalCodes = RefusalCodesOf(model, useCase);
        var problemStatuses = RefusalStatusesOf(model, useCase, refusalCodes, cache);
        var permission = UseCaseQueries.GrantedPermission(useCase);
        var sessionBinder = EffectiveSessionBinderOf(model, useCase);
        var nullableSession = IsNullableSession(model, useCase);
        var root = webNamespace.Split('.')[0];
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "Microsoft.AspNetCore.Builder",
            "Microsoft.AspNetCore.Http",
            "Microsoft.AspNetCore.Http.HttpResults",
            "Microsoft.AspNetCore.Routing",
            "System",
            "System.Threading",
            "System.Threading.Tasks",
            root + ".Platform.Http",
            model is not null
                ? PlatformTypeLocator.ResolveNamespace(model, "LiteSpecEndpointMetadata", $"{root}.Platform.Http")
                : $"{root}.Platform.Http",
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
        var namedInputs = messageInputs.Where(input => SyncPlan.IsTopLevelFieldName(TextOf(input, RecordFields.Name))).ToList();
        var messageTargetFields = ApplyOnDiskIdTypes(FieldsOf(namedInputs, messageName, defaultRequired: false), messageShape);
        var responseTargetFields = ResponseFieldsOf(useCase, stem + "Response");
        var messageInitProperties = IsMessageInitProperties(model, target, module, segment, stem, messageName, cache);
        var hasSession = inputs.Any(input =>
            BindsFromSession(input)
            && !routeNames.Contains(TextOf(input, RecordFields.Name) ?? ""));
        var allowEmptyRouteIds = AllowsEmptyRouteIdentity(model, useCase);
        var extraUsingsFromTypes = new SortedSet<string>(StringComparer.Ordinal);
        var messageValue = BuildMessageValue(
            model,
            useCase,
            namedInputs,
            routeBindings,
            routeNames,
            messageName,
            messageTargetFields,
            messageShape,
            requestShape,
            queryShape,
            routeShape,
            hasRoute,
            hasQuery,
            queryNames,
            sessionBinder,
            nullableSession,
            messageInitProperties,
            allowEmptyRouteIds,
            ref hasSession,
            extraUsingsFromTypes);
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
            foreach (var binding in routeBindings)
            {
                var routeParam = binding.ParameterName;
                var needsExplicitRouteName = !string.Equals(routeParam, binding.PlaceholderName, StringComparison.OrdinalIgnoreCase);
                var routeParamType = RouteParameterTypeOf(binding, allowEmptyRouteIds);

                if (needsExplicitRouteName)
                {
                    usings.Add("Microsoft.AspNetCore.Mvc");
                    parameters.Add($"[FromRoute(Name = \"{SyncNaming.EscapeLiteral(binding.PlaceholderName)}\")] {routeParamType} {routeParam}");
                }
                else
                {
                    parameters.Add($"{routeParamType} {routeParam}");
                }

                parameterDocs.Add((routeParam, binding.IsIdType ? "The route identity." : "The route parameter."));

                if (model is not null && binding.CSharpType != "Guid")
                {
                    var bindingSimple = SimpleTypeNameText(binding.CSharpType);
                    var bindingYamlId = binding.Identifies is { Length: > 0 } bindingIdentifies
                        ? ScaffoldNaming.IdType(bindingIdentifies)
                        : null;

                    if (bindingSimple.EndsWith("Id", StringComparison.Ordinal)
                        && (bindingYamlId is null || !string.Equals(bindingSimple, bindingYamlId, StringComparison.Ordinal))
                        && PlatformTypeLocator.ResolveAnyTypeNamespace(model, bindingSimple) is { Length: > 0 } resolvedRouteNs)
                    {
                        usings.Add(resolvedRouteNs);
                    }
                }
            }
        }

        if (hasQuery)
        {
            parameters.Add($"[AsParameters] {stem}QueryString query");
            parameterDocs.Add(("query", "The query string the endpoint binds with AsParameters."));
        }

        if (hasRequest)
        {
            parameters.Add($"{stem}Request request");
            parameterDocs.Add(("request", "The HTTP request."));
        }

        if (hasSession)
        {
            parameters.Add($"{sessionBinder}{(nullableSession ? "?" : "")} session");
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

        if (hasSession)
        {
            usings.Add(model is not null
                ? PlatformTypeLocator.ResolveNamespace(model, sessionBinder, $"{root}.Platform.Http")
                : $"{root}.Platform.Http");
        }

        foreach (var usingName in IdentifierUsingsOf(messageInputs, webNamespace, targetNamespace, endpointTypedIdSegment, model, messageShape, target))
        {
            usings.Add(usingName);
        }

        foreach (var extraUsing in extraUsingsFromTypes)
        {
            usings.Add(extraUsing);
        }

        if (hasRequest || hasRoute || hasQuery)
        {
            usings.Add(requestsNamespace);
        }

        if (hasRoute || hasQuery || problemStatuses.Count > 0)
        {
            usings.Add("Microsoft.AspNetCore.Http");
        }

        if (hasResponse)
        {
            usings.Add(responsesNamespace);

            if (responseShape is not null)
            {
                foreach (var responseUsing in responseShape.UsingNamespaces)
                {
                    usings.Add(responseUsing);
                }
            }
        }

        var responseValue = hasResponse
            ? BuildResponseValue(useCase, stem, responseTargetFields, responseShape, resultShape, hasQuery, queryShape, model, target, webNamespace, targetNamespace, endpointTypedIdSegment, usings)
            : "";

        if (ContainsListPart(messageTargetFields)
            || ContainsListPart(responseTargetFields)
            || messageValue.Contains(".Select(", StringComparison.Ordinal)
            || responseValue.Contains(".Select(", StringComparison.Ordinal))
        {
            usings.Add("System.Linq");
        }

        if (DerivedNeedsMoney(messageInputs))
        {
            usings.Add(webNamespace.Split('.')[0] + ".Kernel.Values");
        }

        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {webNamespace};");
        lines.Add("");
        lines.AddRange(SyncNaming.XmlDocLines(title + " endpoint.", ""));
        lines.Add(SyncNaming.ImplementsLine(useCase.Id));
        lines.Add($"public sealed class {stem}Endpoint : IEndpoint");
        lines.Add("{");

        var chain = new List<string>();
        chain.AddRange(SyncNaming.WrapArguments(
            $"group.{MapNameOf(method)}(",
            [$"\"{SyncNaming.EscapeLiteral(pattern)}\"", "HandleAsync"],
            ")",
            "        "));
        chain.Add($"            .WithName(\"{SyncNaming.EscapeLiteral(stem)}\")");
        chain.Add($"            .WithSummary(\"{SyncNaming.EscapeLiteral(SummaryOf(useCase, title))}\")");
        chain.Add($"            .WithDescription(\"{SyncNaming.EscapeLiteral(DescriptionOf(useCase, title))}\")");

        foreach (var status in problemStatuses)
        {
            chain.Add($"            .ProducesProblem({StatusCodeNameOf(status)})");
        }

        if (UseCaseQueries.Anonymous(useCase))
        {
            chain.Add("            .AllowAnonymous()");
        }
        else if (permission is { Length: > 0 })
        {
            chain.Add($"            .RequireAuthorization(\"{SyncNaming.EscapeLiteral(permission)}\")");
        }

        var permissions = permission is { Length: > 0 } ? new[] { permission } : [];
        var metadataRefusalCodes = MetadataRefusalCodesOf(model, useCase);
        var refusalEntries = RefusalEntriesOf(model, useCase, metadataRefusalCodes, cache);
        chain.AddRange(SyncNaming.WrapArguments(
            $".WithMetadata(new {LiteSpecOpenApiExtensions.EndpointMetadataTypeName}(",
            [
                $"\"{SyncNaming.EscapeLiteral(useCase.Id)}\"",
                $"\"{SyncNaming.EscapeLiteral(kind)}\"",
                StringArrayOf(permissions),
                RefusalArrayOf(refusalEntries),
                StringArrayOf(InvalidatesOf(model, useCase)),
            ],
            "));",
            "            "));

        var mapMethodName = EndpointMapMethodNameOf(model, cache);
        lines.Add("    /// <summary>Maps the route the use case answers on.</summary>");
        lines.Add("    /// <param name=\"group\">The route builder the endpoint maps on.</param>");
        lines.Add($"    public void {mapMethodName}(IEndpointRouteBuilder group)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(group);");
        lines.AddRange(chain);
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Handles the HTTP call: converts the request, sends the message, and maps the result back.</summary>");

        foreach (var (docName, docMeaning) in parameterDocs)
        {
            lines.Add($"    /// <param name=\"{docName}\">{SyncNaming.EscapeXml(docMeaning)}</param>");
        }

        lines.Add("    /// <returns>The HTTP response.</returns>");
        var successType = downloadField is not null
            ? "IResult"
            : !hasResponse
                ? "NoContent"
                : creation ? $"Created<{stem}Response>" : $"Ok<{stem}Response>";
        var resultParts = new List<string> { successType };

        if (downloadField is null && problemStatuses.Count > 0)
        {
            resultParts.Add("ProblemHttpResult");
        }

        var returnType = resultParts.Count > 1
            ? $"Task<Results<{string.Join(", ", resultParts)}>>"
            : $"Task<{successType}>";
        lines.Add($"    private static async {returnType} HandleAsync({string.Join(", ", parameters)})");
        lines.Add("    {");
        var send = isCommand ? "SendAsync" : "QueryAsync";

        lines.Add($"        var message = {messageValue};");

        if (downloadField is { } declaredDownload)
        {
            lines.Add($"        var result = await {mediatorName}.{send}(message, cancellationToken).ConfigureAwait(false);");
            lines.Add($"        return {FileDownloadReturnOf(useCase, declaredDownload, resultShape)};");
        }
        else if (hasResponse)
        {
            lines.Add($"        var result = await {mediatorName}.{send}(message, cancellationToken).ConfigureAwait(false);");
            lines.Add(creation
                ? $"        return TypedResults.Created({CreatedValueOf(createdTemplate, pattern, outputs, inputs, routeBindings, boundInputs, bodyless, hasRoute, queryShape, requestShape, routeShape, model, sessionBinder, nullableSession)}, {responseValue});"
                : $"        return TypedResults.Ok({responseValue});");
        }
        else
        {
            lines.Add($"        await {mediatorName}.{send}(message, cancellationToken).ConfigureAwait(false);");
            lines.Add("        return TypedResults.NoContent();");
        }

        lines.Add("    }");
        lines.Add("");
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

    /// <summary>Resolves the name of the route-mapping method the Platform endpoint contract declares: <c>MapEndpoint</c> when the contract declares that method and not <c>Map</c>, otherwise <c>Map</c>. The resolved name is cached on the per-operation scan cache, so one <c>Collect</c> pass inspects the contract once instead of once per endpoint.</summary>
    /// <param name="model">The built project model holding the parsed source trees, or null when rendering standalone without a model.</param>
    /// <param name="cache">The per-operation scan cache holding the resolved name.</param>
    /// <returns>The route-mapping method name the generated endpoint declares.</returns>
    private static string EndpointMapMethodNameOf(ProjectModel? model, TransportScanCache cache)
    {
        if (cache.EndpointMapMethodName is { } cachedName)
        {
            return cachedName;
        }

        var resolvedName = "Map";

        if (model is not null)
        {
            var foundType = false;
            var hasMap = false;
            var hasMapEndpoint = false;

            foreach (var (_, tree) in SyncPlan.GetNormalizedSourceTrees(model).SortedEntries)
            {
                var facts = EndpointMethodFactsOf(tree.GetRoot());
                foundType |= facts.FoundType;
                hasMap |= facts.HasMap;
                hasMapEndpoint |= facts.HasMapEndpoint;
            }

            if (!foundType)
            {
                foreach (var contractRoot in EndpointContractRootsOf(model.Config))
                {
                    IEnumerable<string> files;

                    try
                    {
                        files = Directory.EnumerateFiles(contractRoot, "*.cs", SearchOption.AllDirectories)
                            .OrderBy(path => path, StringComparer.Ordinal)
                            .ToList();
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        continue;
                    }

                    foreach (var file in files)
                    {
                        if (SyncPlan.IsDeletedPath(file))
                        {
                            continue;
                        }

                        var relative = Path.GetRelativePath(contractRoot, file);

                        if (relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                            .Any(segment => string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase)
                                || string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase)))
                        {
                            continue;
                        }

                        string text;

                        try
                        {
                            text = File.ReadAllText(file);
                        }
                        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                        {
                            continue;
                        }

                        if (!text.Contains("IEndpoint", StringComparison.Ordinal))
                        {
                            continue;
                        }

                        var root = CSharpSyntaxTree.ParseText(text, path: file).GetRoot();
                        cache.RootsByFile[NormalizeScanKey(file)] = root;
                        var facts = EndpointMethodFactsOf(root);
                        foundType |= facts.FoundType;
                        hasMap |= facts.HasMap;
                        hasMapEndpoint |= facts.HasMapEndpoint;
                    }

                    if (foundType)
                    {
                        break;
                    }
                }
            }

            if (!foundType)
            {
                var mapLookup = PlatformTypeLocator.InspectTypeMember(model, "IEndpoint", "Map");
                var mapEndpointLookup = PlatformTypeLocator.InspectTypeMember(model, "IEndpoint", "MapEndpoint");
                hasMap |= mapLookup.MemberName is not null;
                hasMapEndpoint |= mapEndpointLookup.MemberName is not null;
            }

            if (hasMapEndpoint && !hasMap)
            {
                resolvedName = "MapEndpoint";
            }
        }

        cache.EndpointMapMethodName = resolvedName;
        return resolvedName;
    }

    /// <summary>Reads whether one syntax tree declares the endpoint contract type and whether that declaration declares a <c>Map</c> or <c>MapEndpoint</c> method.</summary>
    /// <param name="root">The syntax root to inspect.</param>
    /// <returns>Whether the contract type was found, and whether it declares each candidate method name.</returns>
    private static (bool FoundType, bool HasMap, bool HasMapEndpoint) EndpointMethodFactsOf(SyntaxNode root)
    {
        var foundType = false;
        var hasMap = false;
        var hasMapEndpoint = false;

        foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (declaration.Parent is TypeDeclarationSyntax
                || !string.Equals(declaration.Identifier.ValueText, "IEndpoint", StringComparison.Ordinal))
            {
                continue;
            }

            foundType = true;

            foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
            {
                if (string.Equals(method.Identifier.ValueText, "Map", StringComparison.Ordinal))
                {
                    hasMap = true;
                }
                else if (string.Equals(method.Identifier.ValueText, "MapEndpoint", StringComparison.Ordinal))
                {
                    hasMapEndpoint = true;
                }
            }
        }

        return (foundType, hasMap, hasMapEndpoint);
    }

    /// <summary>Lists the existing Platform and Kernel project directories to search on disk for the endpoint contract, in deterministic order.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <returns>The existing Platform and Kernel directories.</returns>
    private static List<string> EndpointContractRootsOf(ConsumerConfig config)
    {
        var roots = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddIfExists(string candidate)
        {
            if (candidate.Length == 0 || !Directory.Exists(candidate))
            {
                return;
            }

            var full = Path.GetFullPath(candidate);

            if (seen.Add(full))
            {
                roots.Add(full);
            }
        }

        AddIfExists(config.PlatformRoot);
        AddIfExists(config.KernelRoot);

        if (config.Root.Length > 0)
        {
            var apiSrc = SyncPlan.ResolveCaseInsensitivePath(config.Root, "apps", "api", "src");

            if (Directory.Exists(apiSrc))
            {
                try
                {
                    foreach (var dir in Directory.EnumerateDirectories(apiSrc, "*.Platform")
                        .OrderBy(path => path, StringComparer.Ordinal))
                    {
                        AddIfExists(dir);
                    }

                    AddIfExists(Path.Combine(apiSrc, "Platform"));

                    foreach (var dir in Directory.EnumerateDirectories(apiSrc, "*.Kernel")
                        .OrderBy(path => path, StringComparer.Ordinal))
                    {
                        AddIfExists(dir);
                    }

                    AddIfExists(Path.Combine(apiSrc, "Kernel"));
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // Ignore unreadable source directories.
                }
            }
        }

        return roots;
    }

    /// <summary>The most positional parameters a generated message construction writes before it switches to named assignments.</summary>
    private const int MaxEndpointFields = 6;

    /// <summary>The message construction of the generated endpoint: route identities as route parameters, caller values mapped from the request part records onto the message part records, verified claims from the session, and derived values minted beside the handler.</summary>
    /// <param name="inputs">The named input nodes as written.</param>
    /// <param name="routeNames">The route identity input names.</param>
    /// <param name="messageName">The message type name.</param>
    /// <param name="targetFields">The typed message fields aligned with the named inputs.</param>
    /// <param name="routeSource">The route parameter name on a bodyless operation, or null when route identities bind as separate parameters.</param>
    /// <param name="queryNames">The query string input names on a bodyless operation, or null when caller values ride the request body.</param>
    /// <param name="useInitProperties">Whether the target message uses init-property object-initializer construction.</param>
    /// <returns>The message construction expression.</returns>
    private static string MessageValueOf(IReadOnlyList<JsonElement> inputs, HashSet<string> routeNames, string messageName, IReadOnlyList<TransportField> targetFields, string? routeSource = null, HashSet<string>? queryNames = null, bool useInitProperties = false)
    {
        var values = inputs.Zip(targetFields, (input, field) =>
        {
            var name = TextOf(input, RecordFields.Name) ?? "value";
            var property = ScaffoldNaming.PropertyName(name);

            return routeNames.Contains(name)
                ? routeSource is not null ? routeSource + "." + property : name
                : BindsFromSession(input)
                    ? SessionValueOf(input)
                    : IsServerMinted(input)
                        ? DerivedValueOf(input)
                        : PartValueOf((queryNames is not null && queryNames.Contains(name) ? "query." : "request.") + property, field, useInitProperties: useInitProperties, isMessageTarget: true);
        }).ToList();

        if (values.Count == 0)
        {
            return $"new {messageName}()";
        }

        if (useInitProperties)
        {
            var assignments = string.Join(", ", inputs.Zip(values, (input, value) => $"{ScaffoldNaming.PropertyName(TextOf(input, RecordFields.Name) ?? "value")} = {value}"));

            return $"new {messageName} {{ {assignments} }}";
        }

        return $"new {messageName}({string.Join(", ", values)})";
    }

    /// <summary>Whether the command or query message uses init-property construction rather than a positional constructor.</summary>
    /// <param name="model">The built project model, or null when rendering standalone.</param>
    /// <param name="target">The active sync target, or null.</param>
    /// <param name="module">The owning module name, or null.</param>
    /// <param name="segment">The aggregate plural folder segment or <c>Module</c>.</param>
    /// <param name="stem">The PascalCase use case stem.</param>
    /// <param name="messageName">The message type name.</param>
    /// <param name="cache">The per-operation scan cache.</param>
    /// <returns>True when the message constructs via init properties; otherwise false.</returns>
    private static bool IsMessageInitProperties(
        ProjectModel? model,
        SyncTarget? target,
        string? module,
        string segment,
        string stem,
        string messageName,
        TransportScanCache cache)
    {
        if (model is null)
        {
            return false;
        }

        if (target is not null && module is { Length: > 0 })
        {
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var contractsFolder = SyncPlan.ResolveContractsFolder(moduleFolder);
            string[] candidates =
            [
                Path.Combine(moduleFolder, "Application", "UseCases", segment, stem, "Inputs", messageName + ".cs"),
                Path.Combine(contractsFolder, segment, stem, "Inputs", messageName + ".cs"),
                Path.Combine(moduleFolder, "Contracts", segment, stem, "Inputs", messageName + ".cs"),
            ];

            foreach (var candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!File.Exists(candidate) || SyncPlan.IsDeletedPath(candidate))
                {
                    continue;
                }

                var root = FileRootOf(model, cache, candidate);

                if (root is null)
                {
                    continue;
                }

                var declaration = root.DescendantNodes()
                    .OfType<TypeDeclarationSyntax>()
                    .FirstOrDefault(type => string.Equals(type.Identifier.ValueText, messageName, StringComparison.OrdinalIgnoreCase));

                if (declaration is null)
                {
                    continue;
                }

                if (declaration.ParameterList is { Parameters.Count: > 0 })
                {
                    return false;
                }

                if (declaration.Members.OfType<ConstructorDeclarationSyntax>().Any(ctor => ctor.ParameterList.Parameters.Count > 0))
                {
                    return false;
                }

                if (declaration.Members.OfType<PropertyDeclarationSyntax>().Any(property =>
                    property.AccessorList is { Accessors: var accessors }
                    && accessors.Any(accessor => accessor.IsKind(SyntaxKind.InitAccessorDeclaration) || accessor.IsKind(SyntaxKind.SetAccessorDeclaration))))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    ///     Filters message inputs to match what the target command or query type actually declares:
    ///     when <c>use-case-messages</c> sync is active (or a generated message file exists on disk),
    ///     <c>origin: derived</c> inputs are excluded unless an existing hand-written or partial
    ///     declaration on disk explicitly declares the matching property.
    /// </summary>
    /// <param name="model">The built project model, or null when rendering standalone.</param>
    /// <param name="target">The active sync target, or null.</param>
    /// <param name="module">The owning module name, or null.</param>
    /// <param name="segment">The aggregate plural folder segment or <c>Module</c>.</param>
    /// <param name="stem">The PascalCase use case stem.</param>
    /// <param name="messageName">The message type name.</param>
    /// <param name="inputs">All named top-level inputs declared by the use case.</param>
    /// <param name="cache">The per-operation scan cache.</param>
    /// <returns>The inputs aligned with the command or query type.</returns>
    private static List<JsonElement> MessageInputsOf(
        ProjectModel? model,
        SyncTarget? target,
        string? module,
        string segment,
        string stem,
        string messageName,
        List<JsonElement> inputs,
        TransportScanCache cache)
    {
        if (model is null)
        {
            return inputs;
        }

        var hasMessagesTarget = model.Config.Sync.Any(item => item.Kind == "use-case-messages" && item.Stack == "dotnet");
        var hasGeneratedMessage = false;
        var declaredProperties = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (target is not null && module is { Length: > 0 })
        {
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var contractsFolder = SyncPlan.ResolveContractsFolder(moduleFolder);
            string[] folders =
            [
                Path.Combine(moduleFolder, "Application", "UseCases", segment, stem, "Inputs"),
                Path.Combine(contractsFolder, segment, stem, "Inputs"),
                Path.Combine(moduleFolder, "Contracts", segment, stem, "Inputs"),
            ];

            foreach (var folder in folders.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!Directory.Exists(folder))
                {
                    continue;
                }

                var generatedCandidate = Path.Combine(folder, messageName + ".generated.cs");
                if (File.Exists(generatedCandidate) && !SyncPlan.IsDeletedPath(generatedCandidate))
                {
                    hasGeneratedMessage = true;
                }

                try
                {
                    foreach (var file in Directory.EnumerateFiles(folder, messageName + "*.cs", SearchOption.TopDirectoryOnly))
                    {
                        if (file.Contains(".generated.", StringComparison.OrdinalIgnoreCase)
                            || SyncPlan.IsDeletedPath(file))
                        {
                            continue;
                        }

                        var root = FileRootOf(model, cache, file);

                        if (root is null)
                        {
                            break;
                        }

                        foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
                        {
                            if (!string.Equals(declaration.Identifier.ValueText, messageName, StringComparison.OrdinalIgnoreCase))
                            {
                                continue;
                            }

                            foreach (var property in MessageProperties.Of(declaration))
                            {
                                declaredProperties.Add(property.Name);
                            }
                        }
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // Ignore unreadable candidate files.
                }
            }
        }

        if (!hasMessagesTarget && !hasGeneratedMessage)
        {
            return inputs;
        }

        return inputs
            .Where(input =>
                !string.Equals(TextOf(input, RecordFields.Origin), "derived", StringComparison.Ordinal)
                || DerivedInputDeclared(input, declaredProperties))
            .ToList();
    }

    /// <summary>Whether an existing declaration on disk carries one derived input, matching the input name, its Id-suffix variant, or the typed identifier name of the aggregate it identifies.</summary>
    /// <param name="input">The derived input node as written.</param>
    /// <param name="declaredProperties">The property names the on-disk message declarations carry.</param>
    /// <returns>True when a declared property carries the derived input.</returns>
    private static bool DerivedInputDeclared(JsonElement input, HashSet<string> declaredProperties)
    {
        var name = TextOf(input, RecordFields.Name);

        if (name is not { Length: > 0 })
        {
            return false;
        }

        var property = ScaffoldNaming.PropertyName(name);

        if (declaredProperties.Contains(property))
        {
            return true;
        }

        var idVariant = property.EndsWith("Id", StringComparison.Ordinal) ? property[..^2] : property + "Id";

        if (declaredProperties.Contains(idVariant))
        {
            return true;
        }

        if (!string.Equals(TextOf(input, RecordFields.Type), "id", StringComparison.Ordinal))
        {
            return false;
        }

        var idType = ScaffoldNaming.IdType(TextOf(input, RecordFields.Identifies));

        return idType != "Guid" && declaredProperties.Contains(idType);
    }

    /// <summary>The session value of one verified-claim input: the resolved member of the session binder, converted to a typed identifier when the session exposes a raw <c>Guid</c> and the target message expects a typed identifier.</summary>
    /// <param name="input">The verified-claim input node as written.</param>
    /// <param name="model">Optional built project model resolving fallback aggregate-identified members on the session binder.</param>
    /// <param name="sessionBinder">Optional session binder type name.</param>
    /// <param name="nullableSession">Whether the endpoint binds a nullable session.</param>
    /// <param name="targetTypeName">Optional target message member C# type text.</param>
    /// <param name="extraUsings">Optional set receiving extra namespaces for converted typed identifiers.</param>
    /// <returns>The session value expression.</returns>
    private static string SessionValueOf(
        JsonElement input,
        ProjectModel? model = null,
        string? sessionBinder = null,
        bool nullableSession = false,
        string? targetTypeName = null,
        SortedSet<string>? extraUsings = null)
    {
        var (property, _) = ResolveSessionMember(model, sessionBinder, input);
        var targetTrimmed = string.IsNullOrWhiteSpace(targetTypeName) ? "" : WithoutDefaultClause(targetTypeName).Trim();
        var targetNullable = targetTrimmed.EndsWith('?');
        var inputOptional = input.TryGetProperty(RecordFields.Required, out var reqNode)
            && reqNode.ValueKind == JsonValueKind.False;
        var guardNullSession = nullableSession && (targetNullable || inputOptional);
        var rawExpr = (nullableSession ? "session!." : "session.") + property;

        if (model is null || string.IsNullOrWhiteSpace(sessionBinder) || string.IsNullOrWhiteSpace(targetTypeName))
        {
            return guardNullSession ? $"session?.{property}" : rawExpr;
        }

        var (_, _, memberTypeText) = PlatformTypeLocator.InspectTypeMember(model, sessionBinder, property);

        if (string.IsNullOrWhiteSpace(memberTypeText))
        {
            return guardNullSession ? $"session?.{property}" : rawExpr;
        }

        var sourceTrimmed = memberTypeText.Trim();
        var sourceNullable = sourceTrimmed.EndsWith('?');
        var sourceBase = SimpleTypeNameText(sourceTrimmed);
        var targetBase = SimpleTypeNameText(targetTrimmed);

        if (string.Equals(sourceBase, targetBase, StringComparison.Ordinal))
        {
            if (guardNullSession)
            {
                return $"session?.{property}";
            }

            return sourceNullable && !targetNullable ? rawExpr + ".Value" : rawExpr;
        }

        if (string.Equals(sourceBase, "Guid", StringComparison.Ordinal)
            && !string.Equals(targetBase, "Guid", StringComparison.Ordinal)
            && targetBase.EndsWith("Id", StringComparison.Ordinal))
        {
            if (extraUsings is not null
                && PlatformTypeLocator.ResolveAnyTypeNamespace(model, targetBase) is { Length: > 0 } targetNs)
            {
                extraUsings.Add(targetNs);
            }

            if (sourceNullable)
            {
                if (guardNullSession)
                {
                    return $"session?.{property} is {{ }} {Naming.Camel(property)} ? {targetBase}.From({Naming.Camel(property)}) : null";
                }

                return targetNullable
                    ? $"{rawExpr} is {{ }} {Naming.Camel(property)} ? {targetBase}.From({Naming.Camel(property)}) : null"
                    : $"{targetBase}.From({rawExpr}!.Value)";
            }

            return guardNullSession
                ? $"session is null ? null : {targetBase}.From(session.{property})"
                : $"{targetBase}.From({rawExpr})";
        }

        if (sourceBase.EndsWith("Id", StringComparison.Ordinal)
            && string.Equals(targetBase, "Guid", StringComparison.Ordinal))
        {
            if (guardNullSession)
            {
                return sourceNullable ? $"session?.{property}?.Value" : $"session?.{property}.Value";
            }

            return sourceNullable
                ? (targetNullable ? $"{rawExpr}?.Value" : $"{rawExpr}!.Value.Value")
                : $"{rawExpr}.Value";
        }

        return guardNullSession ? $"session?.{property}" : rawExpr;
    }

    /// <summary>Resolves the member name on <paramref name="sessionBinder" /> supplying a verified-claim input, falling back to the identified aggregate's PascalCase name or <c>{Aggregate}Id</c> when no member matches the input name directly.</summary>
    /// <param name="model">The built project model, or null when rendering standalone.</param>
    /// <param name="sessionBinder">The configured session binder type name, or null.</param>
    /// <param name="input">The verified-claim input node.</param>
    /// <returns>The resolved member name and whether it exists on the session binder (or null when unverified).</returns>
    private static (string MemberName, bool? Exists) ResolveSessionMember(ProjectModel? model, string? sessionBinder, JsonElement input)
    {
        var inputName = TextOf(input, RecordFields.Name) ?? "value";
        var propName = ScaffoldNaming.PropertyName(inputName);

        if (model is null || string.IsNullOrWhiteSpace(sessionBinder))
        {
            return (propName, null);
        }

        var hasDirect = PlatformTypeLocator.HasTypeMember(model, sessionBinder, propName);

        if (hasDirect != false)
        {
            return (propName, hasDirect);
        }

        if (SyncNaming.TrySplitAggregateIdentifies(TextOf(input, RecordFields.Identifies), out _, out var identifiedAggregate)
            && identifiedAggregate is { Length: > 0 })
        {
            var aggProp = Naming.Pascal(identifiedAggregate);

            if (PlatformTypeLocator.HasTypeMember(model, sessionBinder, aggProp) == true)
            {
                return (aggProp, true);
            }

            var aggIdProp = aggProp + "Id";

            if (PlatformTypeLocator.HasTypeMember(model, sessionBinder, aggIdProp) == true)
            {
                return (aggIdProp, true);
            }
        }

        return (propName, false);
    }

    /// <summary>The derived value the generated endpoint mints for one derived input: a fresh identity, the clock moment for a timestamp or a day, and the empty value of every remaining scalar type.</summary>
    /// <param name="input">The derived input node as written.</param>
    /// <returns>The value expression.</returns>
    private static string DerivedValueOf(JsonElement input)
    {
        var type = TextOf(input, RecordFields.Type) ?? "text";

        if (type == "id")
        {
            var id = IsHeldOpaque(input) ? "Guid" : ScaffoldNaming.IdType(TextOf(input, RecordFields.Identifies));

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
            IsServerMinted(input)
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
    /// <param name="useInitProperties">Whether nested part records use init-property object initializers when no on-disk nested type states its shape.</param>
    /// <param name="messageShape">The optional on-disk message shape holding the nested input types in its Inputs folder.</param>
    /// <param name="isMessageTarget">Whether this projection maps an HTTP DTO field onto a Command/Query message field whose scalar identity lists hold <see cref="Guid" />.</param>
    /// <param name="isResponseTarget">Whether this projection maps a Command/Query result field onto an HTTP Response field whose scalar identity lists hold typed identifiers.</param>
    /// <returns>The mapping expression.</returns>
    private static string PartValueOf(
        string source,
        TransportField field,
        int depth = 0,
        bool useInitProperties = false,
        DeclaredTypeShape? messageShape = null,
        bool isMessageTarget = false,
        bool isResponseTarget = false)
    {
        if (field.NestedFields is null || field.NestedName is null)
        {
            if (ExtractTypedIdListElement(field.CSharpType) is { } listIdType)
            {
                var isNullable = field.CSharpType.EndsWith('?');
                var memberType = FindDeclaredMemberForName(messageShape, field.Name)?.TypeName;
                var memberElement = memberType is not null ? ExtractGenericTypeArgument(memberType) : null;
                var memberUsesTypedId = memberElement is not null
                    && string.Equals(SimpleTypeNameText(memberElement), listIdType, StringComparison.Ordinal);

                if (isMessageTarget && !memberUsesTypedId)
                {
                    return isNullable
                        ? $"{source}?.Select(id => id.Value).ToList()"
                        : $"{source}.Select(id => id.Value).ToList()";
                }

                if (isResponseTarget && !memberUsesTypedId)
                {
                    return isNullable
                        ? $"{source}?.Select({listIdType}.From).ToList()"
                        : $"{source}.Select({listIdType}.From).ToList()";
                }
            }

            return source;
        }

        var nestedShape = FindNestedPartShape(messageShape, field.NestedName);
        var partInit = field.NestedFields.Count > 0 && NestedPartUsesInitProperties(nestedShape, useInitProperties);

        string TargetName(TransportField child) =>
            nestedShape is not null && FindDeclaredMemberForName(nestedShape, child.Name) is { } member
                ? member.Name
                : ScaffoldNaming.PropertyName(child.Name);

        if (field.CSharpType.Contains("IReadOnlyList<", StringComparison.Ordinal))
        {
            var itemName = "item" + depth;
            var projection = partInit
                ? $"new {field.NestedName} {{ {string.Join(", ", field.NestedFields.Select(child => $"{TargetName(child)} = {PartValueOf(itemName + "." + ScaffoldNaming.PropertyName(child.Name), child, depth + 1, useInitProperties, nestedShape, isMessageTarget, isResponseTarget)}"))} }}"
                : $"new {field.NestedName}({string.Join(", ", field.NestedFields.Select(child => PartValueOf(itemName + "." + ScaffoldNaming.PropertyName(child.Name), child, depth + 1, useInitProperties, nestedShape, isMessageTarget, isResponseTarget)))})";

            return field.CSharpType.EndsWith('?')
                ? $"{source}?.Select({itemName} => {projection}).ToList()"
                : $"{source}.Select({itemName} => {projection}).ToList()";
        }

        var construction = partInit
            ? $"new {field.NestedName} {{ {string.Join(", ", field.NestedFields.Select(child => $"{TargetName(child)} = {PartValueOf(source + "." + ScaffoldNaming.PropertyName(child.Name), child, depth, useInitProperties, nestedShape, isMessageTarget, isResponseTarget)}"))} }}"
            : $"new {field.NestedName}({string.Join(", ", field.NestedFields.Select(child => PartValueOf(source + "." + ScaffoldNaming.PropertyName(child.Name), child, depth, useInitProperties, nestedShape, isMessageTarget, isResponseTarget)))})";

        return field.CSharpType.EndsWith('?') ? $"{source} is null ? null : {construction}" : construction;
    }

    /// <summary>Extracts the typed identifier element name from a list C# type such as <c>IReadOnlyList&lt;ProductId&gt;</c>, or returns null when the type is not a typed-ID list.</summary>
    /// <param name="csharpType">The C# type text to inspect.</param>
    /// <returns>The typed identifier name (for example <c>ProductId</c>), or null.</returns>
    private static string? ExtractTypedIdListElement(string csharpType)
    {
        if (!csharpType.Contains("IReadOnlyList<", StringComparison.Ordinal))
        {
            return null;
        }

        var element = ExtractGenericTypeArgument(csharpType);

        if (element is null)
        {
            return null;
        }

        var simple = SimpleTypeNameText(element);

        return simple.EndsWith("Id", StringComparison.Ordinal)
            && !string.Equals(simple, "Guid", StringComparison.Ordinal)
            && !simple.Contains('<', StringComparison.Ordinal)
            ? simple
            : null;
    }

    /// <summary>Finds the on-disk nested part type named <paramref name="nestedName" /> among the sibling types of <paramref name="messageShape" />.</summary>
    /// <param name="messageShape">The optional inspected message shape, or null when no message stands on disk.</param>
    /// <param name="nestedName">The simple name of the nested part record.</param>
    /// <returns>The nested type shape, or null when the folder declares no such sibling type.</returns>
    private static DeclaredTypeShape? FindNestedPartShape(DeclaredTypeShape? messageShape, string nestedName)
    {
        if (messageShape is null)
        {
            return null;
        }

        if (messageShape.NestedTypes.TryGetValue(nestedName, out var exact))
        {
            return exact;
        }

        foreach (var (name, shape) in messageShape.NestedTypes)
        {
            if (string.Equals(name, nestedName, StringComparison.OrdinalIgnoreCase))
            {
                return shape;
            }
        }

        return null;
    }

    /// <summary>Whether one nested part record constructs through init properties: an on-disk nested type with no positional constructor and at least one settable property does, an on-disk positional type does not, and any other case takes the fallback.</summary>
    /// <param name="nestedShape">The optional inspected nested type shape.</param>
    /// <param name="fallback">Whether the target message constructs with init properties when no on-disk nested type states its shape.</param>
    /// <returns>True when the nested part record constructs through an object initializer.</returns>
    private static bool NestedPartUsesInitProperties(DeclaredTypeShape? nestedShape, bool fallback)
    {
        if (nestedShape is null)
        {
            return fallback;
        }

        if (nestedShape.HasPositionalConstructor)
        {
            return false;
        }

        return nestedShape.Members.Any(member => member.HasSetter) || fallback;
    }

    /// <summary>The response construction of the generated endpoint: one positional value per declared output, mapping each result part record onto its response part record. The generated response record declares one positional parameter per field, so the construction always passes its values positionally in declaration order, whatever the field count.</summary>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="targetFields">The typed response fields.</param>
    /// <param name="resultShape">The optional inspected on-disk query or command result shape.</param>
    /// <returns>The response construction expression.</returns>
    private static string ResponseValueOf(string stem, IReadOnlyList<TransportField> targetFields, DeclaredTypeShape? resultShape = null)
    {
        var values = targetFields
            .Select(field => PartValueOf("result." + ScaffoldNaming.PropertyName(field.Name), field, messageShape: resultShape, isResponseTarget: true))
            .ToList();

        return $"new {stem}Response({string.Join(", ", values)})";
    }

    /// <summary>The identifier folder usings the generated endpoint needs: the folder of each typed identifier its route or derived inputs carry.</summary>
    /// <param name="inputs">The input nodes as written.</param>
    /// <param name="webNamespace">The C# namespace of the WebApi use case folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers: Contracts or Domain.</param>
    /// <param name="model">Optional built project model resolving Kernel-hosted identifiers.</param>
    /// <param name="messageShape">Optional inspected on-disk message shape resolving child identifier types.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    /// <returns>The using namespace names.</returns>
    private static SortedSet<string> IdentifierUsingsOf(IEnumerable<JsonElement> inputs, string webNamespace, string targetNamespace, string typedIdSegment = "Domain", ProjectModel? model = null, DeclaredTypeShape? messageShape = null, SyncTarget? typedIdTarget = null)
    {
        var usings = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var input in inputs)
        {
            if (IsHeldOpaque(input)
                || TextOf(input, RecordFields.Identifies) is not { Length: > 0 } identifies
                || ScaffoldNaming.IdType(identifies) == "Guid")
            {
                continue;
            }

            var idType = ScaffoldNaming.IdType(identifies);

            if (OnDiskIdTypeOf(messageShape, idType, TextOf(input, RecordFields.Name) ?? "") is { } onDiskIdType)
            {
                if (model is not null
                    && PlatformTypeLocator.ResolveAnyTypeNamespace(model, SimpleTypeNameText(onDiskIdType)) is { Length: > 0 } resolvedNamespace)
                {
                    usings.Add(resolvedNamespace);
                }

                continue;
            }

            if (model is not null
                && PlatformTypeLocator.ResolveKernelTypeNamespace(model, idType) is { Length: > 0 } kernelNamespace)
            {
                usings.Add(kernelNamespace);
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
            var homeModule = module.Length > 0
                ? module
                : Naming.Kebab(moduleNamespace.Split('.')[^1]);
            usings.Add(SyncPlan.TypedIdUsingNamespaceOf(model, typedIdTarget, homeModule, name, typedIdSegment, moduleNamespace));
        }

        return usings;
    }

    /// <summary>Renders one transport DTO as C#: the header, the usings its field types need, and one public sealed class with an explicit constructor holding one documented parameter per field and one documented <c>{ get; init; }</c> property per field, its part DTOs in their own files beside it. A route or query-string DTO additionally carries a parameterless constructor: ASP.NET model binding creates it through that constructor and sets its init properties, so the <c>[FromRoute]</c> and <c>[FromQuery]</c> attributes stand on the properties, never on constructor parameters, and the explicit constructor stays for callers that construct the DTO with values. A query-string part DTO carries the parameterless constructor too, so the binder can create the nested query object it binds. A body request, a response and a body part carry the explicit constructor only: JSON binding matches its parameters to the properties by name, and the generated endpoint constructs responses and response parts positionally through it.</summary>
    /// <param name="useCase">The use case record the model implements.</param>
    /// <param name="typeName">The transport DTO name, such as ListLoansRequest.</param>
    /// <param name="namespace">The C# namespace of the synced file.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="fields">The typed fields in record order.</param>
    /// <param name="summary">The record summary text.</param>
    /// <param name="facet">The facet the transport mark carries: request or response.</param>
    /// <param name="binding">The binding every field carries: route for FromRoute, query-string for FromQuery under its camelCase name, or null for a body or part record.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers: Contracts or Domain.</param>
    /// <param name="model">Optional built project model resolving Kernel-hosted identifiers.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderRecordDotnet(Record useCase, string typeName, string @namespace, string targetNamespace, IReadOnlyList<TransportField> fields, string summary, string facet, string? binding = null, string typedIdSegment = "Domain", ProjectModel? model = null, SyncTarget? typedIdTarget = null)
    {
        if (string.Equals(facet, "query-string", StringComparison.Ordinal)
            || string.Equals(binding, "query-string", StringComparison.Ordinal))
        {
            fields = fields.Select(WithArrayTypes).ToList();
        }

        var taken = new HashSet<string>(StringComparer.Ordinal);
        var properties = new List<SyncNaming.DataClassProperty>(fields.Count);

        foreach (var field in fields)
        {
            var propertyName = ParamNameOf(field, taken);
            var parameterName = SyncNaming.Camel(propertyName);

            if (parameterName.Length == 0 || char.IsDigit(parameterName[0]))
            {
                parameterName = "_" + parameterName;
            }

            parameterName = SyncNaming.EscapeIdentifier(parameterName);
            var meaning = PropertyMeaningOf(field.Meaning, field.Name, propertyName);
            var attribute = binding switch
            {
                "route" => string.Equals(propertyName, field.Name, StringComparison.OrdinalIgnoreCase)
                    ? "[FromRoute]"
                    : $"[FromRoute(Name = \"{SyncNaming.EscapeLiteral(field.Name)}\")]",
                "query-string" => $"[FromQuery(Name = \"{SyncNaming.EscapeLiteral(Naming.Camel(field.Name))}\")]",
                _ => null,
            };
            properties.Add(new SyncNaming.DataClassProperty(
                propertyName,
                parameterName,
                WithoutDefaultClause(field.CSharpType),
                meaning,
                attribute is null ? null : [attribute]));
        }

        var bindingDto = binding is not null
            || string.Equals(facet, "query-string", StringComparison.Ordinal);
        var classLines = SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            "public",
            typeName,
            summary,
            [SyncNaming.ImplementsLine(useCase.Id, facet)],
            properties,
            EmitParameterlessConstructor: bindingDto));

        var candidates = UsingsOf(fields, @namespace, targetNamespace, typedIdSegment, model, typedIdTarget);

        if (binding is not null && !candidates.Contains("Microsoft.AspNetCore.Mvc"))
        {
            candidates.Add("Microsoft.AspNetCore.Mvc");
        }

        var usings = SyncNaming.TrimUsings(candidates, string.Join('\n', classLines), @namespace);
        var lines = new List<string>(SyncNaming.FileHeaderLines());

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
        lines.AddRange(classLines);

        return SyncNaming.JoinLines(lines);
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
    /// <param name="model">Optional built project model resolving Kernel-hosted identifiers.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    /// <returns>The file text with LF line endings.</returns>
    internal static string RenderPartDotnet(Record useCase, string partTypeName, IReadOnlyList<TransportField> fields, string @namespace, string targetNamespace, string summary, string facet, string typedIdSegment = "Domain", ProjectModel? model = null, SyncTarget? typedIdTarget = null) =>
        RenderRecordDotnet(useCase, partTypeName, @namespace, targetNamespace, fields, summary, facet, typedIdSegment: typedIdSegment, model: model, typedIdTarget: typedIdTarget);

    /// <summary>Adds one generated file per top-level part record the fields carry, in traversal order, skipping a part a hand-written file already defines and recording one suppressed audit entry per skipped part.</summary>
    /// <param name="useCase">The use case record the parts implement.</param>
    /// <param name="fields">The typed fields of the owner record.</param>
    /// <param name="ownerTypeName">The owner record name, for the summary fallback.</param>
    /// <param name="folder">The Requests or Responses folder holding the part files.</param>
    /// <param name="namespace">The C# namespace of the folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="facet">The facet the transport marks carry: request or response.</param>
    /// <param name="kind">The sync target kind recorded in the audit entry of a suppressed part file.</param>
    /// <param name="module">The owning module name recorded in the audit entry of a suppressed part file.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers: Contracts or Domain.</param>
    /// <param name="bypassSuppression">Whether to emit parts even when a hand-written part file exists.</param>
    /// <param name="model">Optional built project model resolving Kernel-hosted identifiers.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    /// <param name="scanCache">Optional per-operation scan cache.</param>
    private static void AddPartFiles(Record useCase, IReadOnlyList<TransportField> fields, string ownerTypeName, string folder, string @namespace, string targetNamespace, List<SyncPlan.SyncedFile> files, string facet, string kind, string module, string typedIdSegment = "Domain", bool bypassSuppression = false, ProjectModel? model = null, SyncTarget? typedIdTarget = null, TransportScanCache? scanCache = null)
    {
        foreach (var part in PartsOf(fields, ownerTypeName))
        {
            var handFile = Path.Combine(folder, part.TypeName + ".cs");

            if (!bypassSuppression && DeclaresType(model, scanCache, handFile, part.TypeName))
            {
                if (model is not null)
                {
                    RecordSuppressed(model, kind, module, useCase.Id, Path.Combine(folder, part.TypeName + ".generated.cs"), handFile, "file-name");
                }

                continue;
            }

            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(folder, part.TypeName + ".generated.cs"),
                RenderPartDotnet(useCase, part.TypeName, part.Fields, @namespace, targetNamespace, part.Summary, facet, typedIdSegment, model, typedIdTarget)));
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

            var summary = field.Meaning.Length > 0 && !IsBareNameMeaning(field.Meaning.Trim(), field.NestedName) ? field.Meaning : $"{field.NestedName} of {ownerName}.";
            parts.Add(new TransportPart(field.NestedName, summary, field.NestedFields));
            parts.AddRange(PartsOf(field.NestedFields, field.NestedName));
        }

        return parts;
    }

    /// <summary>The property name of one field: its name in PascalCase, made unique among its siblings.</summary>
    /// <param name="field">The field to name.</param>
    /// <param name="taken">The property names already used among the siblings.</param>
    /// <returns>The unique property name.</returns>
    private static string ParamNameOf(TransportField field, HashSet<string> taken) =>
        SyncNaming.UniqueName(SyncNaming.SanitizeConstName(field.Name), taken);

    /// <summary>The field name as spaced lowercase words, such as loan id for loanId, or value when no word survives.</summary>
    /// <param name="name">The field name as written.</param>
    /// <returns>The humanized name text.</returns>
    private static string Humanized(string name)
    {
        var humanized = SyncNaming.Kebab(name).Replace('-', ' ');
        return humanized.Length > 0 ? humanized : "value";
    }

    /// <summary>The property summary of one field: its stated meaning, or a fallback that never repeats the property name alone, so a real property such as <c>Summary</c> never reads as the placeholder summary the self-check refuses.</summary>
    /// <param name="meaning">The meaning the record states for the field.</param>
    /// <param name="fieldName">The field name as written.</param>
    /// <param name="propertyName">The rendered PascalCase property name.</param>
    /// <returns>The summary text for the property and its constructor parameter.</returns>
    private static string PropertyMeaningOf(string meaning, string fieldName, string propertyName)
    {
        var trimmed = meaning.Trim();

        if (trimmed.Length == 0)
        {
            var humanized = Humanized(fieldName);
            return humanized.Contains(' ') ? $"The {humanized}." : $"Gets the {humanized} value.";
        }

        return IsBareNameMeaning(trimmed, propertyName) || IsBareNameMeaning(trimmed, fieldName)
            ? $"Gets the {Humanized(fieldName)} value."
            : meaning;
    }

    /// <summary>Whether one meaning is nothing but the given name as a single word, with or without its closing period.</summary>
    /// <param name="meaning">The trimmed meaning text.</param>
    /// <param name="name">The candidate bare name.</param>
    /// <returns>True when the meaning is the bare name alone.</returns>
    private static bool IsBareNameMeaning(string meaning, string name)
    {
        if (name.Length == 0)
        {
            return false;
        }

        var bare = meaning.EndsWith('.') ? meaning[..^1].TrimEnd() : meaning;
        return bare.Length > 0 && !bare.Contains(' ') && string.Equals(bare, name, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The parameter type text with any default clause removed: a generated DTO or endpoint parameter never carries <c>= default</c>, because build-time OpenAPI generation throws on a default value declared on a non-nullable struct parameter.</summary>
    /// <param name="csharpType">The rendered C# type text.</param>
    /// <returns>The type text without a default clause.</returns>
    private static string WithoutDefaultClause(string csharpType)
    {
        var at = csharpType.IndexOf(" = default", StringComparison.Ordinal);

        return at >= 0 ? csharpType[..at].TrimEnd() : csharpType;
    }

    /// <summary>The array type text of one collection type: <c>T[]</c> for <c>IReadOnlyList&lt;T&gt;</c>, keeping the nullability marker, and the type unchanged when it is no read-only list.</summary>
    /// <param name="csharpType">The rendered C# type text.</param>
    /// <returns>The array type text.</returns>
    private static string AsArrayType(string csharpType)
    {
        const string prefix = "IReadOnlyList<";

        if (!csharpType.StartsWith(prefix, StringComparison.Ordinal))
        {
            return csharpType;
        }

        var close = csharpType.LastIndexOf('>');

        if (close < 0)
        {
            return csharpType;
        }

        var nullable = close == csharpType.Length - 2 && csharpType.EndsWith('?');
        var inner = csharpType[prefix.Length..close];

        return AsArrayType(inner) + "[]" + (nullable ? "?" : "");
    }

    /// <summary>The field with every collection type in its tree rewritten as an array: its own type and the types of its nested part fields at any depth, so a query-string part record never renders a read-only list.</summary>
    /// <param name="field">The field to rewrite.</param>
    /// <returns>The rewritten field.</returns>
    private static TransportField WithArrayTypes(TransportField field) =>
        field with
        {
            CSharpType = AsArrayType(field.CSharpType),
            NestedFields = field.NestedFields?.Select(WithArrayTypes).ToList(),
        };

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
        var opaque = IsHeldOpaque(node);
        var identifies = opaque ? "" : TextOf(node, RecordFields.Identifies);

        if (type == "object" && RowFieldsOf(node) is { } grouped)
        {
            var nestedName = SyncNaming.UniqueName(SyncNaming.JoinPascalNames(ownerTypeName, Naming.Pascal(name)), taken);
            var children = FieldsOf(grouped, nestedName, defaultRequired: true);
            var body = required ? nestedName : nestedName + "?";

            return new TransportField(name, meaning, body, NullIfEmpty(identifies), nestedName, children);
        }

        if (type == "list" && ItemNodeOf(node) is { } item && RowFieldsOf(item) is { } rows)
        {
            var nestedName = SyncNaming.UniqueName(
                SyncNaming.AppendSuffixOnce(
                    SyncNaming.JoinPascalNames(ownerTypeName, Naming.Pascal(ScaffoldNaming.Singular(name))),
                    "Row"),
                taken);
            var children = FieldsOf(rows, nestedName, defaultRequired: true);
            var body = required ? $"IReadOnlyList<{nestedName}>" : $"IReadOnlyList<{nestedName}>?";

            return new TransportField(name, meaning, body, opaque ? null : IdentifiesOf(node), nestedName, children);
        }

        if (type == "list")
        {
            var itemType = ItemNodeOf(node) is { } element ? ScalarTypeOf(element) : "string";

            return new TransportField(
                name,
                meaning,
                ScaffoldNaming.FieldType("list", required, itemType),
                opaque || (ItemNodeOf(node) is { } elementNode && IsHeldOpaque(elementNode)) ? null : IdentifiesOf(node));
        }

        if (type == "id")
        {
            var id = opaque ? "Guid" : ScaffoldNaming.IdType(identifies);

            return new TransportField(name, meaning, required ? id : id + "?", NullIfEmpty(identifies));
        }

        return new TransportField(name, meaning, ScaffoldNaming.FieldType(type, required), NullIfEmpty(identifies));
    }

    /// <summary>Whether a field node states <c>held: opaque</c>, keeping its identifier as a raw <see cref="Guid" /> without cross-module typed identifier references.</summary>
    /// <param name="node">The field node as written.</param>
    /// <returns>True when the field declares <c>held: opaque</c>.</returns>
    private static bool IsHeldOpaque(JsonElement node) =>
        string.Equals(TextOf(node, "held"), "opaque", StringComparison.Ordinal);

    /// <summary>The C# type of a scalar list item node: its typed identifier for an identity, and the fixed type of every other scalar.</summary>
    /// <param name="item">The item node as written.</param>
    /// <returns>The C# type text.</returns>
    private static string ScalarTypeOf(JsonElement item)
    {
        var type = TextOf(item, RecordFields.Type) ?? "text";

        if (type == "id")
        {
            return IsHeldOpaque(item) ? "Guid" : ScaffoldNaming.IdType(TextOf(item, RecordFields.Identifies));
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

    /// <summary>The inputs the request carries: the caller inputs that are not route bindings. A verified claim, a derived value, and every server-bound input (source session, clock or system) never travels in the request.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="routeBindings">Optional resolved route bindings to exclude from the request/query payload.</param>
    /// <returns>The HTTP-bound input nodes, in record order.</returns>
    private static List<JsonElement> HttpBoundInputs(Record useCase, IReadOnlyList<RouteBinding>? routeBindings = null)
    {
        var routeNames = new HashSet<string>(StringComparer.Ordinal);

        foreach (var binding in routeBindings ?? RouteBindingsOf(useCase))
        {
            if (binding.InputNode is not null)
            {
                routeNames.Add(binding.InputName);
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

            if (origin is "verified-claim" or "derived" || IsServerBoundSource(input) || routeNames.Contains(name))
            {
                continue;
            }

            bound.Add(input);
        }

        return bound;
    }

    /// <summary>Whether one input is server-bound: its source is session, clock or system, so it never stands on a client DTO and the endpoint binds it from the verified session or server context instead.</summary>
    /// <param name="input">The input node as written.</param>
    /// <returns>True when the input states a server-bound source.</returns>
    private static bool IsServerBoundSource(JsonElement input) =>
        TextOf(input, RecordFields.Source) is "session" or "clock" or "system";

    /// <summary>Whether one input binds from the verified session: a verified-claim origin, or a session source such as the claim-bound acting account.</summary>
    /// <param name="input">The input node as written.</param>
    /// <returns>True when the endpoint reads the value from the session binder.</returns>
    private static bool BindsFromSession(JsonElement input) =>
        (TextOf(input, RecordFields.Origin) ?? "caller") == "verified-claim"
        || string.Equals(TextOf(input, RecordFields.Source), "session", StringComparison.Ordinal);

    /// <summary>Whether one input is minted by the server inside the endpoint instead of travelling on a DTO: a derived origin, or a clock or system source.</summary>
    /// <param name="input">The input node as written.</param>
    /// <returns>True when the endpoint mints the value beside the handler.</returns>
    private static bool IsServerMinted(JsonElement input) =>
        (TextOf(input, RecordFields.Origin) ?? "") == "derived"
        || TextOf(input, RecordFields.Source) is "clock" or "system";

    /// <summary>The first downloadable output field of a use case: an output whose type is <c>file</c>, <c>stream</c> or <c>binary</c>, read in record order, or null when the use case returns no downloadable result. A use case that sets <c>customHandler: true</c> with such a response takes the same path, because the detection reads its outputs.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The downloadable output node, or null.</returns>
    private static JsonElement? FileDownloadFieldOf(Record useCase)
    {
        var field = OutputNodes(useCase).FirstOrDefault(IsFileDownloadOutput);

        return field.ValueKind == JsonValueKind.Undefined ? null : field;
    }

    /// <summary>Whether one output node carries downloadable bytes: its type is <c>file</c>, <c>stream</c> or <c>binary</c>.</summary>
    /// <param name="node">The output field node as written.</param>
    /// <returns>True when the output is a file, stream or binary download.</returns>
    private static bool IsFileDownloadOutput(JsonElement node)
    {
        var type = TextOf(node, RecordFields.Type) ?? "";

        return string.Equals(type, "file", StringComparison.OrdinalIgnoreCase)
            || string.Equals(type, "stream", StringComparison.OrdinalIgnoreCase)
            || string.Equals(type, "binary", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether the use case returns a file, stream or binary download result instead of a JSON response model.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>True when any output declares a downloadable result.</returns>
    private static bool IsFileDownload(Record useCase) => FileDownloadFieldOf(useCase) is not null;

    /// <summary>The direct file result expression of a download endpoint: <c>TypedResults.File</c> for file and binary bytes, <c>TypedResults.Stream</c> for a stream, carrying the content type and file name result fields when the record declares them.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="downloadField">The downloadable output node.</param>
    /// <param name="resultShape">The optional inspected on-disk result shape holding the result member names.</param>
    /// <returns>The file result expression.</returns>
    private static string FileDownloadReturnOf(Record useCase, JsonElement downloadField, DeclaredTypeShape? resultShape)
    {
        var type = TextOf(downloadField, RecordFields.Type) ?? "file";
        var method = string.Equals(type, "stream", StringComparison.OrdinalIgnoreCase) ? "Stream" : "File";

        string ResultPropertyOf(JsonElement field) =>
            FindDeclaredMemberForName(resultShape, TextOf(field, RecordFields.Name) ?? "")?.Name
            ?? ScaffoldNaming.PropertyName(TextOf(field, RecordFields.Name) ?? "value");

        var args = new List<string> { "result." + ResultPropertyOf(downloadField) };
        JsonElement? contentType = null;
        JsonElement? fileName = null;

        foreach (var output in OutputNodes(useCase))
        {
            var property = ScaffoldNaming.PropertyName(TextOf(output, RecordFields.Name) ?? "");

            if (string.Equals(property, "ContentType", StringComparison.Ordinal))
            {
                contentType ??= output;
            }
            else if (string.Equals(property, "FileName", StringComparison.Ordinal))
            {
                fileName ??= output;
            }
        }

        if (contentType is { } declaredContentType)
        {
            args.Add("result." + ResultPropertyOf(declaredContentType));
        }
        else if (fileName is not null)
        {
            args.Add("null");
        }

        if (fileName is { } declaredFileName)
        {
            args.Add("result." + ResultPropertyOf(declaredFileName));
        }

        return $"TypedResults.{method}({string.Join(", ", args)})";
    }

    /// <summary>Whether the use case is a paged query (<c>paging.mode != "none"</c>).</summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>True when the use case is a paged query.</returns>
    private static bool IsPagedQuery(Record useCase) =>
        string.Equals(useCase.Field(RecordFields.Kind), "query", StringComparison.Ordinal)
        && ObjectOf(useCase.Raw, RecordFields.Paging) is { } paging
        && TextOf(paging, RecordFields.Mode) is { Length: > 0 } mode
        && !string.Equals(mode, "none", StringComparison.Ordinal);

    /// <summary>Builds the typed query-string fields for a bodyless use case, adding optional <c>Limit</c> and <c>Cursor</c> inputs when a paged query omits them. Collection fields render as arrays (<c>T[]</c>) so Minimal API query binding on the <c>[AsParameters]</c> record succeeds.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="boundInputs">The HTTP-bound non-route caller input nodes.</param>
    /// <param name="queryTypeName">The query-string record name.</param>
    /// <returns>The typed query-string fields.</returns>
    private static List<TransportField> QueryStringFieldsOf(Record useCase, IReadOnlyList<JsonElement> boundInputs, string queryTypeName)
    {
        var fields = FieldsOf(boundInputs, queryTypeName, defaultRequired: false)
            .Select(WithArrayTypes)
            .ToList();

        if (!IsPagedQuery(useCase))
        {
            return fields;
        }

        if (!fields.Any(field => string.Equals(Naming.Pascal(field.Name), "Limit", StringComparison.OrdinalIgnoreCase)
            || string.Equals(Naming.Pascal(field.Name), "PageSize", StringComparison.OrdinalIgnoreCase)))
        {
            fields.Add(new TransportField("limit", "Maximum number of items per page.", "int?"));
        }

        if (!fields.Any(field => string.Equals(Naming.Pascal(field.Name), "Cursor", StringComparison.OrdinalIgnoreCase)
            || string.Equals(Naming.Pascal(field.Name), "After", StringComparison.OrdinalIgnoreCase)))
        {
            fields.Add(new TransportField("cursor", "Opaque pagination cursor.", "string?"));
        }

        return fields;
    }

    /// <summary>Builds the typed response fields for a use case, wrapping a paged query's primary row list into <c>Items</c> + <c>Page</c> (<c>Limit</c>, <c>NextCursor</c>, <c>HasMore</c>).</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="responseTypeName">The response record name.</param>
    /// <returns>The typed response fields.</returns>
    private static List<TransportField> ResponseFieldsOf(Record useCase, string responseTypeName)
    {
        var raw = FieldsOf(OutputNodes(useCase), responseTypeName, defaultRequired: true);

        if (!IsPagedQuery(useCase) || raw.Count == 0)
        {
            return raw;
        }

        var listIndex = raw.FindIndex(field =>
            field.CSharpType.StartsWith("IReadOnlyList<", StringComparison.Ordinal)
            && field.NestedFields is not null);

        if (listIndex < 0)
        {
            return raw;
        }

        var primaryList = raw[listIndex];
        var result = new List<TransportField>();

        for (var index = 0; index < raw.Count; index++)
        {
            if (index == listIndex)
            {
                result.Add(primaryList with { Name = "items" });
            }
            else
            {
                result.Add(raw[index]);
            }
        }

        var pageTypeName = responseTypeName + "Page";
        var pageFields = new List<TransportField>
        {
            new("limit", "Maximum items requested per page.", "int"),
            new("nextCursor", "Opaque cursor for the next page, or null when no further page exists.", "string?"),
            new("hasMore", "Whether more items remain after this page.", "bool"),
        };
        result.Add(new TransportField("page", "Pagination metadata for this response.", pageTypeName, NestedName: pageTypeName, NestedFields: pageFields));
        return result;
    }

    /// <summary>Whether the use case declares an identity-required refusal so empty route GUIDs should reach the handler instead of failing route binding.</summary>
    /// <param name="model">Optional built project model.</param>
    /// <param name="useCase">The use case record.</param>
    /// <returns>True when route identity parameters should bind as <c>Guid</c>.</returns>
    private static bool AllowsEmptyRouteIdentity(ProjectModel? model, Record useCase) =>
        MetadataRefusalCodesOf(model, useCase).Any(static code =>
            code.EndsWith("-identity-required", StringComparison.OrdinalIgnoreCase));

    /// <summary>The C# parameter type rendered on <c>HandleAsync</c> for one route binding.</summary>
    /// <param name="binding">The resolved route binding.</param>
    /// <param name="allowEmptyRouteIds">Whether identity route parameters bind as <c>Guid</c>.</param>
    /// <returns>The parameter type name.</returns>
    private static string RouteParameterTypeOf(RouteBinding binding, bool allowEmptyRouteIds) =>
        allowEmptyRouteIds && binding.IsIdType && SimpleTypeNameText(binding.CSharpType) != "Guid"
            ? "Guid"
            : WithoutDefaultClause(binding.CSharpType);

    /// <summary>Converts resolved route bindings into typed <c>TransportField</c> entries keyed by each placeholder name.</summary>
    /// <param name="routeBindings">The resolved route bindings.</param>
    /// <param name="allowEmptyRouteIds">Whether identity route fields bind as <c>Guid</c>.</param>
    /// <returns>The route transport fields.</returns>
    private static List<TransportField> RouteTransportFieldsOf(IReadOnlyList<RouteBinding> routeBindings, bool allowEmptyRouteIds = false) =>
        routeBindings
            .Where(binding => binding.InputNode is not { } matched || !IsServerBoundSource(matched))
            .Select(binding =>
            {
                var bindAsGuid = allowEmptyRouteIds && binding.IsIdType && SimpleTypeNameText(binding.CSharpType) != "Guid";
                return new TransportField(
                    binding.PlaceholderName,
                    binding.Meaning,
                    bindAsGuid ? "Guid" : binding.CSharpType,
                    bindAsGuid ? null : binding.Identifies);
            })
            .ToList();

    /// <summary>Resolves every route parameter binding of <paramref name="useCase" />: inputs matched to explicit placeholders bind on the route unless the input states a server-bound source (session, clock or system), which the endpoint binds from the verified session or server context instead; a legacy derived or verified-claim origin without a stated source still binds when an explicit placeholder matches it, or falling back to caller identities when no explicit route is declared.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="messageShape">Optional on-disk message type shape resolving implicit placeholder types.</param>
    /// <returns>The ordered route bindings.</returns>
    private static List<RouteBinding> RouteBindingsOf(Record useCase, DeclaredTypeShape? messageShape = null)
    {
        var declaredRoute = TextOf(ObjectOf(useCase.Raw, RecordFields.Http), RecordFields.Route)?.Trim();
        var hasExplicitRoute = !string.IsNullOrWhiteSpace(declaredRoute);
        var placeholders = hasExplicitRoute ? RoutePlaceholdersOf(declaredRoute!) : [];

        if (hasExplicitRoute && placeholders.Count == 0)
        {
            return [];
        }

        var allInputs = useCase.Objects(RecordFields.Inputs)
            .Where(input => SyncPlan.IsTopLevelFieldName(TextOf(input, RecordFields.Name)))
            .ToList();
        var bindings = new List<RouteBinding>();

        if (hasExplicitRoute)
        {
            var usedInputIndices = new HashSet<int>();

            foreach (var placeholder in placeholders)
            {
                var inputIndex = FindInputForPlaceholder(allInputs, usedInputIndices, placeholder.Name);

                if (inputIndex >= 0)
                {
                    usedInputIndices.Add(inputIndex);
                    var input = allInputs[inputIndex];

                    if (IsServerBoundSource(input))
                    {
                        continue;
                    }

                    var name = TextOf(input, RecordFields.Name)!;
                    var type = TextOf(input, RecordFields.Type) ?? "text";
                    var opaque = IsHeldOpaque(input);
                    var identifies = type == "id" && !opaque ? NullIfEmpty(TextOf(input, RecordFields.Identifies)) : null;
                    var csharpType = type == "id"
                        ? (opaque ? "Guid" : ScaffoldNaming.IdType(identifies))
                        : ScaffoldNaming.FieldType(type, required: true);
                    var onDiskIdType = OnDiskIdTypeOf(messageShape, csharpType, name, placeholder.Name);

                    if (onDiskIdType is not null)
                    {
                        csharpType = onDiskIdType;
                    }

                    var meaning = TextOf(input, RecordFields.Meaning) ?? "The route parameter.";
                    bindings.Add(new RouteBinding(
                        placeholder.Name,
                        name,
                        csharpType,
                        identifies,
                        type == "id" || onDiskIdType is not null,
                        input,
                        meaning,
                        FlagOf(input, defaultRequired: true)));
                }
                else
                {
                    var matchedMember = FindDeclaredMemberForName(messageShape, placeholder.Name);
                    var isIdLike = matchedMember is not null
                        ? SimpleTypeNameText(matchedMember.TypeName) == "Guid" || SimpleTypeNameText(matchedMember.TypeName).EndsWith("Id", StringComparison.Ordinal)
                        : placeholder.HasConstraint || placeholder.Name.EndsWith("Id", StringComparison.OrdinalIgnoreCase);
                    var csharpType = matchedMember is not null
                        ? matchedMember.TypeName.TrimEnd('?')
                        : (isIdLike ? "Guid" : "string");

                    bindings.Add(new RouteBinding(
                        placeholder.Name,
                        matchedMember?.Name ?? placeholder.Name,
                        csharpType,
                        null,
                        isIdLike,
                        null,
                        "The route parameter.",
                        true));
                }
            }

            return bindings;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var input in allInputs)
        {
            if ((TextOf(input, RecordFields.Type) ?? "") != "id"
                || ((TextOf(input, RecordFields.Origin) ?? "caller") != "caller")
                || IsServerBoundSource(input)
                || IsHeldOpaque(input)
                || ScaffoldNaming.IdType(TextOf(input, RecordFields.Identifies)) == "Guid")
            {
                continue;
            }

            var name = TextOf(input, RecordFields.Name)!;

            if (!seen.Add(name))
            {
                continue;
            }

            var identifies = NullIfEmpty(TextOf(input, RecordFields.Identifies));
            var csharpType = ScaffoldNaming.IdType(identifies);

            if (OnDiskIdTypeOf(messageShape, csharpType, name) is { } onDiskIdType)
            {
                csharpType = onDiskIdType;
            }

            var meaning = TextOf(input, RecordFields.Meaning) ?? "The route identity.";
            bindings.Add(new RouteBinding(name, name, csharpType, identifies, true, input, meaning, FlagOf(input, defaultRequired: true)));
        }

        return bindings;
    }

    /// <summary>Finds the best-matching input index in <paramref name="inputs" /> for a route placeholder name.</summary>
    /// <param name="inputs">The named top-level inputs of the use case.</param>
    /// <param name="used">Indices already bound to earlier route placeholders.</param>
    /// <param name="placeholderName">The route placeholder name without constraint or optional markers.</param>
    /// <returns>The matched index, or -1.</returns>
    private static int FindInputForPlaceholder(List<JsonElement> inputs, HashSet<int> used, string placeholderName)
    {
        var camelPlaceholder = Naming.Camel(placeholderName);

        for (var index = 0; index < inputs.Count; index++)
        {
            if (used.Contains(index))
            {
                continue;
            }

            var inputName = TextOf(inputs[index], RecordFields.Name) ?? "";

            if (string.Equals(inputName, placeholderName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(Naming.Camel(inputName), camelPlaceholder, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        for (var index = 0; index < inputs.Count; index++)
        {
            if (used.Contains(index))
            {
                continue;
            }

            var inputName = TextOf(inputs[index], RecordFields.Name) ?? "";
            var camelInput = Naming.Camel(inputName);

            if (string.Equals(camelPlaceholder + "Id", camelInput, StringComparison.OrdinalIgnoreCase)
                || string.Equals(camelInput + "Id", camelPlaceholder, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>How sync treats one hand-written transport DTO standing at its generated target path.</summary>
    private enum HandDtoDisposition
    {
        /// <summary>Generate the DTO: no hand-written file on disk declares the type.</summary>
        Generate,

        /// <summary>The hand-written DTO is a plain suppressor: it declares the generated shape, so generation is suppressed and audited as suppressed.</summary>
        Suppressed,

        /// <summary>The hand-written DTO keeps a custom shape generation cannot reproduce, so generation is refused under the shape gate.</summary>
        ShapeRefused,
    }

    /// <summary>The disposition of one hand-written request, query-string, route, or response DTO file: generation when no file on disk declares the type, suppression when the declaring class carries exactly the generated members and types, and shape refusal when the declaration uses a specialized transport shape or diverges from the generated form or members.</summary>
    /// <param name="model">The built project model holding the parsed source trees, or null when rendering standalone.</param>
    /// <param name="cache">The per-operation scan cache.</param>
    /// <param name="handFile">The non-generated DTO file path on disk.</param>
    /// <param name="typeName">The expected DTO simple type name.</param>
    /// <param name="expectedFields">The fields the generator would emit.</param>
    /// <returns>The disposition of the hand-written file.</returns>
    private static HandDtoDisposition HandDtoDispositionOf(ProjectModel? model, TransportScanCache cache, string handFile, string typeName, List<TransportField> expectedFields)
    {
        if (!File.Exists(handFile) || SyncPlan.IsDeletedPath(handFile))
        {
            return HandDtoDisposition.Generate;
        }

        var root = FileRootOf(model, cache, handFile);

        if (root is null)
        {
            return HandDtoDisposition.Suppressed;
        }

        var declaration = TopLevelDeclarationOf(root, typeName);

        if (declaration is null)
        {
            return HandDtoDisposition.Generate;
        }

        if (HasSpecializedTransportShape(declaration) || declaration is not ClassDeclarationSyntax)
        {
            return HandDtoDisposition.ShapeRefused;
        }

        var actual = MessageProperties.Of(declaration);

        if (actual.Count != expectedFields.Count)
        {
            return HandDtoDisposition.ShapeRefused;
        }

        var taken = new HashSet<string>(StringComparer.Ordinal);

        for (var index = 0; index < expectedFields.Count; index++)
        {
            var expectedProp = ParamNameOf(expectedFields[index], taken);

            if (!string.Equals(actual[index].Name, expectedProp, StringComparison.Ordinal)
                || !string.Equals(NormalizeDeclaredType(actual[index].Type), NormalizeDeclaredType(expectedFields[index].CSharpType), StringComparison.Ordinal))
            {
                return HandDtoDisposition.ShapeRefused;
            }
        }

        return HandDtoDisposition.Suppressed;
    }

    /// <summary>Whether a hand-written file standing at a generated target path declares the expected top-level type, honoring deleted paths: a missing file, a deleted file, and a file declaring no such type never suppress generation.</summary>
    /// <param name="model">The built project model holding the parsed source trees, or null when rendering standalone.</param>
    /// <param name="cache">The per-operation scan cache, or null to parse the file directly.</param>
    /// <param name="handFile">The non-generated file path on disk.</param>
    /// <param name="typeName">The expected simple type name.</param>
    /// <returns>True when the file exists, is not deleted, and declares the type; a file that exists but cannot be read still suppresses.</returns>
    private static bool DeclaresType(ProjectModel? model, TransportScanCache? cache, string handFile, string typeName)
    {
        if (!File.Exists(handFile) || SyncPlan.IsDeletedPath(handFile))
        {
            return false;
        }

        SyntaxNode? root;

        if (cache is not null)
        {
            root = FileRootOf(model, cache, handFile);
        }
        else
        {
            try
            {
                root = CSharpSyntaxTree.ParseText(File.ReadAllText(handFile), path: handFile).GetRoot();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                root = null;
            }
        }

        if (root is null)
        {
            return true;
        }

        return TopLevelDeclarationOf(root, typeName) is not null;
    }

    /// <summary>The top-level type declaration of one simple name in a parsed file root, or null when the file declares no such type.</summary>
    /// <param name="root">The parsed file root.</param>
    /// <param name="typeName">The simple type name.</param>
    /// <returns>The declaration, or null.</returns>
    private static TypeDeclarationSyntax? TopLevelDeclarationOf(SyntaxNode root, string typeName) =>
        root.DescendantNodes()
            .OfType<TypeDeclarationSyntax>()
            .FirstOrDefault(candidate => candidate.Parent is not TypeDeclarationSyntax
                && string.Equals(candidate.Identifier.ValueText, typeName, StringComparison.Ordinal));

    /// <summary>Whether one DTO declaration uses a specialized transport shape generation cannot emit: a form binding, or an HTTP context, request, response, or uploaded-file type on a parameter or property.</summary>
    /// <param name="declaration">The DTO declaration to inspect.</param>
    /// <returns>True when the declaration carries a specialized transport shape.</returns>
    private static bool HasSpecializedTransportShape(TypeDeclarationSyntax declaration)
    {
        foreach (var parameter in declaration.DescendantNodes().OfType<ParameterSyntax>())
        {
            if (parameter.AttributeLists.SelectMany(list => list.Attributes)
                    .Any(attribute => SimpleSyntaxName(attribute.Name) is "FromForm" or "FromFormAttribute")
                || (parameter.Type is not null && SimpleSyntaxName(parameter.Type) is "HttpContext" or "HttpRequest" or "HttpResponse" or "IFormFile" or "IFormFileCollection"))
            {
                return true;
            }
        }

        foreach (var property in declaration.DescendantNodes().OfType<PropertyDeclarationSyntax>())
        {
            if (property.AttributeLists.SelectMany(list => list.Attributes)
                    .Any(attribute => SimpleSyntaxName(attribute.Name) is "FromForm" or "FromFormAttribute")
                || SimpleSyntaxName(property.Type) is "HttpContext" or "HttpRequest" or "HttpResponse" or "IFormFile" or "IFormFileCollection")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The declared type text normalized for comparison with the generated type: default clauses, whitespace, and global qualification removed.</summary>
    /// <param name="type">The declared or generated type text.</param>
    /// <returns>The normalized type text.</returns>
    private static string NormalizeDeclaredType(string type)
    {
        var text = WithoutDefaultClause(type);
        var at = text.IndexOf(" = ", StringComparison.Ordinal);

        if (at >= 0)
        {
            text = text[..at];
        }

        return string.Concat(text.Where(character => !char.IsWhiteSpace(character)))
            .Replace("global::", "", StringComparison.Ordinal);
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
    /// <param name="messageShape">Optional on-disk message type shape resolving implicit placeholder types.</param>
    /// <returns>The route pattern.</returns>
    private static string PatternOf(Record useCase, string module, string useCaseName, DeclaredTypeShape? messageShape = null)
    {
        var declaredRoute = TextOf(ObjectOf(useCase.Raw, RecordFields.Http), RecordFields.Route);
        var hasExplicitRoute = !string.IsNullOrWhiteSpace(declaredRoute);
        var route = hasExplicitRoute
            ? declaredRoute!
            : $"/api/{module}/{useCaseName}";

        var pattern = route.Trim();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var placeholders = RoutePlaceholdersOf(pattern);
        var hadExplicitPlaceholders = placeholders.Count > 0;
        var usedPlaceholders = new HashSet<int>();

        foreach (var binding in RouteBindingsOf(useCase, messageShape))
        {
            if (!seen.Add(binding.ParameterName))
            {
                continue;
            }

            var matchIndex = FindPlaceholderIndex(placeholders, usedPlaceholders, binding.PlaceholderName);

            if (matchIndex >= 0)
            {
                usedPlaceholders.Add(matchIndex);
                var placeholder = placeholders[matchIndex];

                if (binding.IsIdType
                    && !placeholder.HasConstraint
                    && !placeholder.IsOptional
                    && !placeholder.HasDefault
                    && !placeholder.IsCatchAll)
                {
                    var replacement = "{" + placeholder.Name + ":guid}";
                    pattern = pattern[..placeholder.Start] + replacement + pattern[placeholder.End..];
                    placeholders = RoutePlaceholdersOf(pattern);
                }

                continue;
            }

            if (hasExplicitRoute || hadExplicitPlaceholders)
            {
                continue;
            }

            pattern = pattern.TrimEnd('/') + "/{" + binding.PlaceholderName + ":guid}";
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

    /// <summary>The full refusal codes an endpoint's <c>LiteSpecEndpointMetadata</c> declares: written refusals plus derived generic refusals, matching <c>ApiOperationChecks</c>.</summary>
    /// <param name="model">The built project model holding the result records, or null when the caller renders one record alone.</param>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The declared refusal codes, deduplicated and sorted.</returns>
    private static List<string> MetadataRefusalCodesOf(ProjectModel? model, Record useCase)
    {
        var codes = new SortedSet<string>(RefusalCodesOf(model, useCase), StringComparer.Ordinal);
        if (model is null)
        {
            return [.. codes];
        }

        var named = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in useCase.Objects(RecordFields.Results))
        {
            if (TextOf(entry, RecordFields.Id) is { Length: > 0 } resultId)
            {
                named.Add(resultId);
            }
        }

        foreach (var result in model.Records.Where(candidate =>
            candidate.Type == RecordTypes.Result
            && candidate.Field(RecordFields.Outcome) == "refusal"
            && (string.Equals(candidate.PageId, useCase.Id, StringComparison.Ordinal) || named.Contains(candidate.Id))))
        {
            if (RefusalCode.Of(result) is { Length: > 0 } code)
            {
                codes.Add(code);
            }
        }

        return [.. codes];
    }

    /// <summary>
    ///     Whether the session a generated endpoint binds may be absent, derived per endpoint
    ///     from the records: an anonymous grant, a public access tenant, or a serving entry
    ///     point that admits no signed-in session (a public anonymous entry point, a
    ///     capability-token or device-key authentication kind or frontend audience, or no
    ///     authentication at all). No sync target option states it; the records decide.
    /// </summary>
    /// <param name="model">The built project model, or null when rendering one record alone.</param>
    /// <param name="useCase">The use case record.</param>
    /// <returns>True when the endpoint binds a nullable session; otherwise false.</returns>
    private static bool IsNullableSession(ProjectModel? model, Record useCase)
    {
        if (UseCaseQueries.Anonymous(useCase))
        {
            return true;
        }

        var access = ObjectOf(useCase.Raw, RecordFields.Access);

        if (string.Equals(TextOf(access, RecordFields.Tenant), "public", StringComparison.Ordinal))
        {
            return true;
        }

        if (model is null)
        {
            return false;
        }

        foreach (var target in useCase.Ids(RecordFields.Via))
        {
            if (model.ById.TryGetValue(target, out var point) && point.Type == RecordTypes.EntryPoint)
            {
                if (string.Equals(point.Field("anonymous"), "public", StringComparison.Ordinal)
                    || string.Equals(point.Field(RecordFields.Kind), "device", StringComparison.Ordinal)
                    || point.Ids("authentication").Any(kind => kind is "token" or "device" or "none"))
                {
                    return true;
                }
            }

            foreach (var frontend in model.Config.Frontends)
            {
                if (string.Equals(frontend.EntryPoint, target, StringComparison.OrdinalIgnoreCase)
                    && frontend.Audience is "capability-token" or "device-key" or "static")
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Resolves the effective session binder for one use case: the verified session by convention, with non-tenant operations selecting <c>VerifiedPerson</c> or <c>VerifiedSession</c> and any declared Platform binder matching every verified-claim input.</summary>
    /// <param name="model">The built project model, or null in unit tests.</param>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The effective session binder type name.</returns>
    private static string EffectiveSessionBinderOf(ProjectModel? model, Record useCase)
    {
        const string configured = "VerifiedSession";
        if (model is null)
        {
            return configured;
        }

        var claimInputs = useCase.Objects(RecordFields.Inputs)
            .Where(input => SyncPlan.IsTopLevelFieldName(TextOf(input, RecordFields.Name))
                && BindsFromSession(input))
            .ToList();

        bool BinderSatisfiesClaims(string candidate, bool requireExplicitDeclaration)
        {
            if (requireExplicitDeclaration && PlatformTypeLocator.ResolveAnyTypeNamespace(model, candidate) is null)
            {
                return false;
            }

            foreach (var input in claimInputs)
            {
                var (propName, hasMember) = ResolveSessionMember(model, candidate, input);
                if (hasMember == false || (hasMember is null && string.Equals(propName, "Session", StringComparison.Ordinal)))
                {
                    return false;
                }
            }

            return true;
        }

        var access = ObjectOf(useCase.Raw, RecordFields.Access);
        var tenant = TextOf(access, RecordFields.Tenant);
        if (string.Equals(tenant, "none", StringComparison.Ordinal))
        {
            foreach (var nonTenantCandidate in new[] { "VerifiedPerson", "VerifiedSession" })
            {
                if (BinderSatisfiesClaims(nonTenantCandidate, requireExplicitDeclaration: true))
                {
                    return nonTenantCandidate;
                }
            }
        }

        if (BinderSatisfiesClaims(configured, requireExplicitDeclaration: false))
        {
            return configured;
        }

        foreach (var fallback in new[] { "VerifiedSession", "VerifiedWorkspace", "VerifiedPerson", "OptionalSession" })
        {
            if (!string.Equals(fallback, configured, StringComparison.Ordinal)
                && BinderSatisfiesClaims(fallback, requireExplicitDeclaration: true))
            {
                return fallback;
            }
        }

        return configured;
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
    /// <param name="cache">The per-operation scan cache.</param>
    /// <returns>Each refusal's code, HTTP status, and category.</returns>
    private static List<(string Code, int Status, string Category)> RefusalEntriesOf(ProjectModel? model, Record useCase, List<string> codes, TransportScanCache cache)
    {
        if (codes.Count == 0)
        {
            return [];
        }

        var categories = model is not null ? RefusalCategoriesOf(model, cache) : new Dictionary<string, string>(StringComparer.Ordinal);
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
    /// <param name="cache">The per-operation scan cache.</param>
    /// <returns>The declared problem statuses, deduplicated and sorted.</returns>
    private static List<int> RefusalStatusesOf(ProjectModel? model, Record useCase, IReadOnlyList<string> codes, TransportScanCache cache)
    {
        var categories = model is not null ? RefusalCategoriesOf(model, cache) : new Dictionary<string, string>(StringComparer.Ordinal);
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

        var (fallbackStatus, fallbackCategory) = code switch
        {
            "authorization.forbidden" or "sign-in-too-old" => ((int?)403, (string?)"forbidden"),
            "not-found" => (404, "not-found"),
            "request.validation-failed" => (400, "invalid-input"),
            _ => ((int?)null, (string?)null),
        };
        status ??= fallbackStatus;
        category ??= fallbackCategory;

        return (status, category);
    }

    /// <summary>The refusal category each declared refusal states, by refusal code, read from the refusal set files under the behavior modules. The table is read once per operation and reused for every use case.</summary>
    /// <param name="model">The built project model holding the behavior folder.</param>
    /// <param name="cache">The per-operation scan cache.</param>
    /// <returns>The category by refusal code.</returns>
    private static Dictionary<string, string> RefusalCategoriesOf(ProjectModel model, TransportScanCache cache)
    {
        var modules = Path.Combine(model.Config.BehaviorDocs, "modules");

        if (cache.RefusalCategories is not null
            && string.Equals(cache.RefusalModulesPath, modules, StringComparison.Ordinal))
        {
            return cache.RefusalCategories;
        }

        var categories = new Dictionary<string, string>(StringComparer.Ordinal);

        if (!Directory.Exists(modules))
        {
            cache.RefusalCategories = categories;
            cache.RefusalModulesPath = modules;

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
            cache.RefusalCategories = categories;
            cache.RefusalModulesPath = modules;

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

        cache.RefusalCategories = categories;
        cache.RefusalModulesPath = modules;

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
    /// <param name="routeBindings">The resolved route bindings, supplying route properties or parameters.</param>
    /// <param name="boundInputs">The HTTP-bound caller input nodes, supplying request or query properties.</param>
    /// <param name="bodyless">Whether the endpoint answers a bodyless method (GET or DELETE).</param>
    /// <param name="hasRoute">Whether route identities bind through an <c>[AsParameters]</c> route record.</param>
    /// <param name="queryShape">Optional on-disk query-string shape overriding property names.</param>
    /// <param name="requestShape">Optional on-disk request shape overriding property names.</param>
    /// <param name="routeShape">Optional on-disk route shape overriding property names.</param>
    /// <param name="model">Optional built project model used to resolve session binder members.</param>
    /// <param name="sessionBinder">Optional configured session binder type name.</param>
    /// <param name="nullableSession">Whether the endpoint binds a nullable session.</param>
    /// <returns>The location string expression.</returns>
    private static string CreatedValueOf(
        string? template,
        string pattern,
        IReadOnlyList<JsonElement> outputs,
        IReadOnlyList<JsonElement> inputs,
        IReadOnlyList<RouteBinding> routeBindings,
        IReadOnlyList<JsonElement> boundInputs,
        bool bodyless,
        bool hasRoute,
        DeclaredTypeShape? queryShape = null,
        DeclaredTypeShape? requestShape = null,
        DeclaredTypeShape? routeShape = null,
        ProjectModel? model = null,
        string? sessionBinder = null,
        bool nullableSession = false)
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

        foreach (var binding in routeBindings)
        {
            var routeProp = FindDtoPropertyName(routeShape, binding.PlaceholderName, binding.PropertyName);
            var expression = hasRoute ? "route." + routeProp : binding.ParameterName;
            byName.TryAdd(binding.PlaceholderName, expression);
            byName.TryAdd(Naming.Camel(binding.PlaceholderName), expression);

            if (!string.Equals(binding.InputName, binding.PlaceholderName, StringComparison.Ordinal))
            {
                byName.TryAdd(binding.InputName, expression);
                byName.TryAdd(Naming.Camel(binding.InputName), expression);
            }
        }

        var boundSource = bodyless ? "query." : "request.";
        var boundShape = bodyless ? queryShape : requestShape;

        foreach (var boundInput in boundInputs)
        {
            if (TextOf(boundInput, RecordFields.Name) is { Length: > 0 } name)
            {
                var dtoProp = FindDtoPropertyName(boundShape, name, ScaffoldNaming.PropertyName(name));
                var expression = boundSource + dtoProp;
                byName.TryAdd(name, expression);
                byName.TryAdd(Naming.Camel(name), expression);
            }
        }

        foreach (var input in inputs)
        {
            if (BindsFromSession(input)
                && TextOf(input, RecordFields.Name) is { Length: > 0 } name
                && !byName.ContainsKey(name))
            {
                var expression = SessionValueOf(input, model, sessionBinder, nullableSession);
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

    /// <summary>The normalized key of one file path for source-tree lookup and the per-operation root cache: the full path when qualified, else the path with directory separators.</summary>
    /// <param name="file">The file or folder path as written.</param>
    /// <returns>The normalized path.</returns>
    private static string NormalizeScanKey(string file) =>
        Path.IsPathFullyQualified(file)
            ? Path.GetFullPath(file)
            : file.Replace('/', Path.DirectorySeparatorChar);

    /// <summary>The parsed syntax root of one C# file: the root already parsed for the operation, else the tree the model holds for the file, else a fresh parse of the file text, cached for the operation; null when the file cannot be read.</summary>
    /// <param name="model">The built project model holding the parsed source trees, or null when rendering standalone.</param>
    /// <param name="cache">The per-operation scan cache.</param>
    /// <param name="file">The absolute path of the C# file.</param>
    /// <returns>The syntax root of the file, or null when it cannot be read.</returns>
    private static SyntaxNode? FileRootOf(ProjectModel? model, TransportScanCache cache, string file)
    {
        var key = NormalizeScanKey(file);

        if (cache.RootsByFile.TryGetValue(key, out var cachedRoot))
        {
            return cachedRoot;
        }

        SyntaxNode? root = null;

        if (model is not null && SyncPlan.GetNormalizedSourceTrees(model).Lookup.TryGetValue(key, out var tree))
        {
            root = tree.GetRoot();
        }
        else
        {
            try
            {
                root = CSharpSyntaxTree.ParseText(File.ReadAllText(file), path: file).GetRoot();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                root = null;
            }
        }

        cache.RootsByFile[key] = root;

        return root;
    }

    /// <summary>Reads the declared Roslyn shape of a use-case message type from its <c>Inputs/</c> folders on disk.</summary>
    /// <param name="model">The built project model, or null when rendering standalone.</param>
    /// <param name="target">The active sync target, or null.</param>
    /// <param name="module">The owning module name, or null.</param>
    /// <param name="segment">The aggregate plural folder segment or <c>Module</c>.</param>
    /// <param name="stem">The PascalCase use case stem.</param>
    /// <param name="messageName">The message type name.</param>
    /// <param name="cache">The per-operation scan cache.</param>
    /// <returns>The resolved <see cref="DeclaredTypeShape" />, or null when absent on disk.</returns>
    private static DeclaredTypeShape? ReadMessageTypeShape(
        ProjectModel? model,
        SyncTarget? target,
        string? module,
        string segment,
        string stem,
        string messageName,
        TransportScanCache cache)
    {
        if (model is null || target is null || module is not { Length: > 0 })
        {
            return null;
        }

        var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
        var contractsFolder = SyncPlan.ResolveContractsFolder(moduleFolder);
        string[] folders =
        [
            Path.Combine(moduleFolder, "Application", "UseCases", segment, stem, "Inputs"),
            Path.Combine(contractsFolder, segment, stem, "Inputs"),
            Path.Combine(moduleFolder, "Contracts", segment, stem, "Inputs"),
        ];

        return ReadFolderTypeShape(model, cache, folders, messageName, includeGenerated: true);
    }

    /// <summary>Reads the declared Roslyn shape of a use-case result type from its <c>Outputs/</c> folders on disk.</summary>
    /// <param name="model">The built project model, or null when rendering standalone.</param>
    /// <param name="target">The active sync target, or null.</param>
    /// <param name="module">The owning module name, or null.</param>
    /// <param name="segment">The aggregate plural folder segment or <c>Module</c>.</param>
    /// <param name="stem">The PascalCase use case stem.</param>
    /// <param name="resultName">The result type name.</param>
    /// <param name="cache">The per-operation scan cache.</param>
    /// <returns>The resolved <see cref="DeclaredTypeShape" />, or null when absent on disk.</returns>
    private static DeclaredTypeShape? ReadResultTypeShape(
        ProjectModel? model,
        SyncTarget? target,
        string? module,
        string segment,
        string stem,
        string resultName,
        TransportScanCache cache)
    {
        if (model is null || target is null || module is not { Length: > 0 })
        {
            return null;
        }

        var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
        var contractsFolder = SyncPlan.ResolveContractsFolder(moduleFolder);
        string[] folders =
        [
            Path.Combine(moduleFolder, "Application", "UseCases", segment, stem, "Outputs"),
            Path.Combine(contractsFolder, segment, stem, "Outputs"),
            Path.Combine(moduleFolder, "Contracts", segment, stem, "Outputs"),
        ];

        return ReadFolderTypeShape(model, cache, folders, resultName, includeGenerated: true);
    }

    /// <summary>Inspects C# files across <paramref name="folders" /> to build a <see cref="DeclaredTypeShape" /> for <paramref name="typeName" /> and sibling nested types in those folders. The inspected shape is cached per folder set, type name and generated-file inclusion for the operation.</summary>
    /// <param name="model">The built project model holding the parsed source trees, or null when rendering standalone.</param>
    /// <param name="cache">The per-operation scan cache.</param>
    /// <param name="folders">Candidate folders on disk.</param>
    /// <param name="typeName">The target simple type name.</param>
    /// <param name="includeGenerated">Whether <c>*.generated.cs</c> files should be inspected alongside hand-written <c>*.cs</c> files.</param>
    /// <returns>The inspected <see cref="DeclaredTypeShape" />, or null when <paramref name="typeName" /> is not declared.</returns>
    private static DeclaredTypeShape? ReadFolderTypeShape(
        ProjectModel? model,
        TransportScanCache cache,
        IEnumerable<string> folders,
        string typeName,
        bool includeGenerated)
    {
        var folderList = folders.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var cacheKey = string.Join('\u001f', folderList) + '\u001f' + typeName + '\u001f' + (includeGenerated ? "generated" : "hand-written");

        if (cache.FolderTypeShapes.TryGetValue(cacheKey, out var cachedShape))
        {
            return cachedShape;
        }

        var allMembers = new Dictionary<string, List<DeclaredMember>>(StringComparer.Ordinal);
        var hasCtor = new Dictionary<string, bool>(StringComparer.Ordinal);
        var usings = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var folder in folderList)
        {
            if (!Directory.Exists(folder))
            {
                continue;
            }

            IEnumerable<string> files;

            try
            {
                files = Directory.EnumerateFiles(folder, "*.cs", SearchOption.TopDirectoryOnly)
                    .OrderBy(path => path, StringComparer.Ordinal);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var file in files)
            {
                if (SyncPlan.IsDeletedPath(file)
                    || (!includeGenerated && file.Contains(".generated.", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                var root = FileRootOf(model, cache, file);

                if (root is null)
                {
                    continue;
                }

                foreach (var directive in root.DescendantNodes().OfType<UsingDirectiveSyntax>())
                {
                    if (directive.Alias is null && directive.StaticKeyword.IsKind(SyntaxKind.None) && directive.Name is { } nameNode)
                    {
                        usings.Add(nameNode.ToString());
                    }
                }

                foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    if (declaration.Parent is TypeDeclarationSyntax)
                    {
                        continue;
                    }

                    var declName = declaration.Identifier.ValueText;

                    if (!allMembers.TryGetValue(declName, out var list))
                    {
                        list = [];
                        allMembers[declName] = list;
                        hasCtor[declName] = false;
                    }

                    if (declaration.ParameterList is { Parameters.Count: > 0 } primaryParams)
                    {
                        hasCtor[declName] = true;

                        foreach (var parameter in primaryParams.Parameters)
                        {
                            if (parameter.Type is null || parameter.Identifier.IsMissing)
                            {
                                continue;
                            }

                            AddOrMergeMember(list, new DeclaredMember(
                                parameter.Identifier.ValueText,
                                parameter.Type.ToString(),
                                IsConstructorParameter: true,
                                IsRequired: true,
                                HasSetter: true));
                        }
                    }

                    foreach (var ctor in declaration.Members.OfType<ConstructorDeclarationSyntax>())
                    {
                        if (ctor.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PublicKeyword))
                            && ctor.ParameterList.Parameters.Count > 0
                            && !hasCtor[declName])
                        {
                            hasCtor[declName] = true;

                            foreach (var parameter in ctor.ParameterList.Parameters)
                            {
                                if (parameter.Type is null || parameter.Identifier.IsMissing)
                                {
                                    continue;
                                }

                                AddOrMergeMember(list, new DeclaredMember(
                                    parameter.Identifier.ValueText,
                                    parameter.Type.ToString(),
                                    IsConstructorParameter: true,
                                    IsRequired: true,
                                    HasSetter: true));
                            }
                        }
                    }

                    foreach (var property in declaration.Members.OfType<PropertyDeclarationSyntax>())
                    {
                        if (property.ExplicitInterfaceSpecifier is not null
                            || property.Identifier.IsMissing
                            || property.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword))
                            || !property.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PublicKeyword)))
                        {
                            continue;
                        }

                        var isRequired = property.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.RequiredKeyword));
                        var hasSetter = property.AccessorList is { Accessors: var accessors }
                            && accessors.Any(accessor => accessor.IsKind(SyntaxKind.InitAccessorDeclaration) || accessor.IsKind(SyntaxKind.SetAccessorDeclaration));

                        AddOrMergeMember(list, new DeclaredMember(
                            property.Identifier.ValueText,
                            property.Type.ToString(),
                            IsConstructorParameter: false,
                            IsRequired: isRequired,
                            HasSetter: hasSetter));
                    }
                }
            }
        }

        if (!allMembers.TryGetValue(typeName, out var mainMembers))
        {
            cache.FolderTypeShapes[cacheKey] = null;
            return null;
        }

        var nested = new Dictionary<string, DeclaredTypeShape>(StringComparer.Ordinal);

        foreach (var (nestedName, nestedMembers) in allMembers)
        {
            if (string.Equals(nestedName, typeName, StringComparison.Ordinal))
            {
                continue;
            }

            nested[nestedName] = new DeclaredTypeShape(nestedName, hasCtor[nestedName], nestedMembers, new Dictionary<string, DeclaredTypeShape>(StringComparer.Ordinal), []);
        }

        var shape = new DeclaredTypeShape(typeName, hasCtor[typeName], mainMembers, nested, [.. usings]);
        cache.FolderTypeShapes[cacheKey] = shape;

        return shape;
    }

    /// <summary>Merges one member into a partial member list without duplicating positional parameter names.</summary>
    /// <param name="list">The collected member list.</param>
    /// <param name="candidate">The candidate member to add or merge.</param>
    private static void AddOrMergeMember(List<DeclaredMember> list, DeclaredMember candidate)
    {
        var existingIndex = list.FindIndex(existing => string.Equals(existing.Name, candidate.Name, StringComparison.OrdinalIgnoreCase));

        if (existingIndex < 0)
        {
            list.Add(candidate);
            return;
        }

        var existing = list[existingIndex];
        var preferredName = !candidate.IsConstructorParameter && existing.IsConstructorParameter
            ? candidate.Name
            : existing.Name;
        list[existingIndex] = new DeclaredMember(
            preferredName,
            existing.TypeName.Length > 0 ? existing.TypeName : candidate.TypeName,
            existing.IsConstructorParameter || candidate.IsConstructorParameter,
            existing.IsRequired || candidate.IsRequired,
            existing.HasSetter || candidate.HasSetter);
    }

    /// <summary>Finds a declared member on <paramref name="shape" /> matching <paramref name="name" /> (exact case-insensitive or Id-suffix equivalence).</summary>
    /// <param name="shape">The optional declared type shape.</param>
    /// <param name="name">The YAML input or placeholder name.</param>
    /// <returns>The matched <see cref="DeclaredMember" />, or null.</returns>
    private static DeclaredMember? FindDeclaredMemberForName(DeclaredTypeShape? shape, string name)
    {
        if (shape is null || string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var pascal = Naming.Pascal(name);

        foreach (var member in shape.Members)
        {
            if (string.Equals(member.Name, pascal, StringComparison.OrdinalIgnoreCase)
                || string.Equals(member.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return member;
            }
        }

        var trimmed = pascal.EndsWith("Id", StringComparison.Ordinal) ? pascal[..^2] : pascal + "Id";

        foreach (var member in shape.Members)
        {
            if (string.Equals(member.Name, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return member;
            }
        }

        return null;
    }

    /// <summary>The on-disk identifier type of a message member matching one of <paramref name="names" /> when that member declares a strongly-typed identifier different from <paramref name="currentType" />, keeping the member's <c>?</c> nullability.</summary>
    /// <param name="shape">The optional inspected message shape.</param>
    /// <param name="currentType">The type the records derive for the input.</param>
    /// <param name="names">The input and route placeholder names to match against the message members.</param>
    /// <returns>The exact on-disk identifier type text, or null when no differing identifier member matches.</returns>
    private static string? OnDiskIdTypeOf(DeclaredTypeShape? shape, string currentType, params string[] names)
    {
        if (shape is null)
        {
            return null;
        }

        var currentSimple = SimpleTypeNameText(currentType);

        foreach (var name in names)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            var member = FindDeclaredMemberForName(shape, name);

            if (member is null)
            {
                continue;
            }

            var memberSimple = SimpleTypeNameText(member.TypeName);

            if (!memberSimple.EndsWith("Id", StringComparison.Ordinal)
                || string.Equals(memberSimple, "Guid", StringComparison.Ordinal)
                || string.Equals(memberSimple, currentSimple, StringComparison.Ordinal))
            {
                continue;
            }

            return member.TypeName.TrimEnd().EndsWith('?') ? memberSimple + "?" : memberSimple;
        }

        return null;
    }

    /// <summary>Rewrites the scalar identifier fields of one top-level field list to the identifier types the on-disk message declares for them, when those differ from the types the records derive.</summary>
    /// <param name="fields">The typed fields to rewrite in place.</param>
    /// <param name="messageShape">The optional inspected on-disk message shape.</param>
    /// <returns>The same field list, with differing identifier types replaced.</returns>
    private static List<TransportField> ApplyOnDiskIdTypes(List<TransportField> fields, DeclaredTypeShape? messageShape)
    {
        if (messageShape is null)
        {
            return fields;
        }

        for (var index = 0; index < fields.Count; index++)
        {
            var field = fields[index];

            if (field.NestedFields is not null
                || field.CSharpType.Contains('<', StringComparison.Ordinal)
                || field.CSharpType.EndsWith(']')
                || field.CSharpType.EndsWith("[]?", StringComparison.Ordinal))
            {
                continue;
            }

            if (OnDiskIdTypeOf(messageShape, field.CSharpType, field.Name) is { } onDiskIdType)
            {
                fields[index] = field with { CSharpType = onDiskIdType };
            }
        }

        return fields;
    }

    /// <summary>Resolves the property name on an on-disk request/query/route DTO matching <paramref name="inputName" />, falling back to <paramref name="defaultProperty" />.</summary>
    /// <param name="dtoShape">The optional inspected DTO shape.</param>
    /// <param name="inputName">The YAML input or route placeholder name.</param>
    /// <param name="defaultProperty">The fallback PascalCase property name.</param>
    /// <returns>The matched property name on the DTO.</returns>
    private static string FindDtoPropertyName(DeclaredTypeShape? dtoShape, string inputName, string defaultProperty)
    {
        if (FindDeclaredMemberForName(dtoShape, inputName) is { } matched)
        {
            return matched.Name;
        }

        if (dtoShape is not null)
        {
            if (string.Equals(defaultProperty, "Limit", StringComparison.OrdinalIgnoreCase)
                && FindDeclaredMemberForName(dtoShape, "PageSize") is { } pageSize)
            {
                return pageSize.Name;
            }

            if (string.Equals(defaultProperty, "Cursor", StringComparison.OrdinalIgnoreCase)
                && FindDeclaredMemberForName(dtoShape, "After") is { } after)
            {
                return after.Name;
            }
        }

        return defaultProperty;
    }

    /// <summary>The unqualified simple type name of a C# type expression (stripping nullability, qualifiers, and generic arguments).</summary>
    /// <param name="typeText">The C# type text.</param>
    /// <returns>The simple type name.</returns>
    private static string SimpleTypeNameText(string typeText)
    {
        var trimmed = typeText.Trim().TrimEnd('?', '!');

        if (trimmed.StartsWith("global::", StringComparison.Ordinal))
        {
            trimmed = trimmed["global::".Length..];
        }

        var genericAt = trimmed.IndexOf('<');

        if (genericAt >= 0)
        {
            trimmed = trimmed[..genericAt];
        }

        var dotAt = trimmed.LastIndexOf('.');
        return dotAt >= 0 ? trimmed[(dotAt + 1)..] : trimmed;
    }

    /// <summary>Builds the command/query instantiation expression, binding route, query/request, session claims (including required on-disk Workspace/Person properties), and derived values.</summary>
    /// <param name="model">The optional built project model.</param>
    /// <param name="useCase">The use case record.</param>
    /// <param name="namedInputs">The named top-level message inputs.</param>
    /// <param name="routeBindings">The resolved route bindings.</param>
    /// <param name="routeNames">The input names bound from the route.</param>
    /// <param name="messageName">The message type name.</param>
    /// <param name="targetFields">The typed message fields aligned with <paramref name="namedInputs" />.</param>
    /// <param name="messageShape">The optional inspected on-disk message shape.</param>
    /// <param name="requestShape">The optional inspected on-disk request DTO shape.</param>
    /// <param name="queryShape">The optional inspected on-disk query-string DTO shape.</param>
    /// <param name="routeShape">The optional inspected on-disk route DTO shape.</param>
    /// <param name="hasRoute">Whether route inputs bind via <c>[AsParameters]</c> route model.</param>
    /// <param name="hasQuery">Whether caller inputs bind via <c>[AsParameters]</c> query-string model.</param>
    /// <param name="queryNames">The input names bound from query string.</param>
    /// <param name="sessionBinder">The configured session binder type name.</param>
    /// <param name="nullableSession">Whether the endpoint binds a nullable session, read through null-forgiving accesses.</param>
    /// <param name="useInitProperties">Whether the target message constructs with init properties.</param>
    /// <param name="allowEmptyRouteIds">Whether identity route parameters bind as <c>Guid</c> and convert <c>Guid.Empty</c> to <c>default</c>.</param>
    /// <param name="hasSession">Set to true when an unmapped required on-disk claim property binds via session.</param>
    /// <param name="extraUsings">Receives extra namespaces needed for bound claim types.</param>
    /// <returns>The C# object construction expression.</returns>
    private static string BuildMessageValue(
        ProjectModel? model,
        Record useCase,
        List<JsonElement> namedInputs,
        List<RouteBinding> routeBindings,
        HashSet<string> routeNames,
        string messageName,
        List<TransportField> targetFields,
        DeclaredTypeShape? messageShape,
        DeclaredTypeShape? requestShape,
        DeclaredTypeShape? queryShape,
        DeclaredTypeShape? routeShape,
        bool hasRoute,
        bool hasQuery,
        HashSet<string> queryNames,
        string sessionBinder,
        bool nullableSession,
        bool useInitProperties,
        bool allowEmptyRouteIds,
        ref bool hasSession,
        SortedSet<string> extraUsings)
    {
        var exprByProp = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var values = new List<string>(namedInputs.Count);
        var targetPropNames = new List<string>(namedInputs.Count);
        var routeBindingByInputName = routeBindings
            .Where(binding => binding.InputNode is not null)
            .GroupBy(binding => binding.InputName, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        for (var index = 0; index < namedInputs.Count; index++)
        {
            var input = namedInputs[index];
            var field = targetFields[index];
            var name = TextOf(input, RecordFields.Name) ?? "value";
            var property = ScaffoldNaming.PropertyName(name);
            string value;

            if (routeNames.Contains(name) && routeBindingByInputName.TryGetValue(name, out var binding))
            {
                var routeProp = FindDtoPropertyName(routeShape, binding.PlaceholderName, binding.PropertyName);
                var routeExpr = hasRoute ? "route." + routeProp : binding.ParameterName;
                var boundAsGuid = allowEmptyRouteIds
                    && binding.IsIdType
                    && SimpleTypeNameText(binding.CSharpType) != "Guid"
                    && (!hasRoute || routeShape is null || SimpleTypeNameText(FindDeclaredMemberForName(routeShape, binding.PlaceholderName)?.TypeName ?? "Guid") == "Guid");

                if (boundAsGuid)
                {
                    var targetMemberType = messageShape is not null && FindDeclaredMemberForName(messageShape, name) is { } onDiskRouteMember
                        ? onDiskRouteMember.TypeName
                        : field.CSharpType;
                    var isNullableTarget = targetMemberType.EndsWith('?');
                    var targetBase = SimpleTypeNameText(targetMemberType);
                    value = targetBase != "Guid" && targetBase.EndsWith("Id", StringComparison.Ordinal)
                        ? (isNullableTarget
                            ? $"{routeExpr} == Guid.Empty ? ({targetBase}?)null : {targetBase}.From({routeExpr})"
                            : $"{routeExpr} == Guid.Empty ? default : {targetBase}.From({routeExpr})")
                        : routeExpr;
                }
                else
                {
                    value = routeExpr;
                }
            }
            else if (BindsFromSession(input))
            {
                var targetMemberType = messageShape is not null && FindDeclaredMemberForName(messageShape, name) is { } onDiskSessionMember
                    ? onDiskSessionMember.TypeName
                    : field.CSharpType;
                value = SessionValueOf(input, model, sessionBinder, nullableSession, targetMemberType, extraUsings);
                hasSession = true;
            }
            else if (IsServerMinted(input))
            {
                value = DerivedValueOf(input);
            }
            else
            {
                var isQueryInput = hasQuery && queryNames.Contains(name);
                var dtoShape = isQueryInput ? queryShape : requestShape;
                var dtoProp = FindDtoPropertyName(dtoShape, name, property);
                var sourceExpr = (isQueryInput ? "query." : "request.") + dtoProp;
                value = MapDtoInputValue(sourceExpr, field, dtoShape, dtoProp, useInitProperties, messageShape);
            }

            var targetProperty = messageShape is not null && FindDeclaredMemberForName(messageShape, name) is { } onDiskMember
                ? onDiskMember.Name
                : property;
            values.Add(value);
            targetPropNames.Add(targetProperty);
            exprByProp.TryAdd(targetProperty, value);
        }

        // Bind any implicit route placeholder (not declared in YAML inputs) that matches a member on the message.
        foreach (var binding in routeBindings)
        {
            if (binding.InputNode is not null)
            {
                continue;
            }

            var routeProp = FindDtoPropertyName(routeShape, binding.PlaceholderName, binding.PropertyName);
            var routeExpr = hasRoute ? "route." + routeProp : binding.ParameterName;

            if (FindDeclaredMemberForName(messageShape, binding.PlaceholderName) is { } messageMember
                && !exprByProp.ContainsKey(messageMember.Name))
            {
                var targetBase = SimpleTypeNameText(messageMember.TypeName);
                var boundAsGuid = binding.CSharpType == "Guid"
                    || (allowEmptyRouteIds && binding.IsIdType && SimpleTypeNameText(binding.CSharpType) != "Guid"
                        && (!hasRoute || routeShape is null || SimpleTypeNameText(FindDeclaredMemberForName(routeShape, binding.PlaceholderName)?.TypeName ?? "Guid") == "Guid"));
                var converted = boundAsGuid && targetBase != "Guid" && targetBase.EndsWith("Id", StringComparison.Ordinal)
                    ? (allowEmptyRouteIds
                        ? $"{routeExpr} == Guid.Empty ? default : {targetBase}.From({routeExpr})"
                        : $"{targetBase}.From({routeExpr})")
                    : routeExpr;
                exprByProp[messageMember.Name] = converted;

                if (model is not null && targetBase != "Guid" && targetBase.EndsWith("Id", StringComparison.Ordinal))
                {
                    AddResolvedTypeUsing(model, messageShape, targetBase, extraUsings);
                }
            }
        }

        // Bind paging Limit/Cursor/Offset when query declares paging and on-disk query expects them.
        if (IsPagedQuery(useCase) && hasQuery)
        {
            if (!exprByProp.ContainsKey("Limit"))
            {
                var limitProp = FindDtoPropertyName(queryShape, "limit", "Limit");
                exprByProp["Limit"] = "query." + limitProp;
            }

            if (!exprByProp.ContainsKey("Cursor"))
            {
                var cursorProp = FindDtoPropertyName(queryShape, "cursor", "Cursor");
                exprByProp["Cursor"] = "query." + cursorProp;
            }

            if (!exprByProp.ContainsKey("Offset") && FindDeclaredMemberForName(queryShape, "offset") is { } offsetMember)
            {
                exprByProp["Offset"] = "query." + offsetMember.Name;
            }
        }

        // Bind any remaining required/constructor Workspace/Person/AccountId claim property on the on-disk message.
        var extraMessageProps = new List<(string Name, string Expr)>();

        if (messageShape is not null)
        {
            foreach (var member in messageShape.Members)
            {
                if ((!member.IsRequired && !member.IsConstructorParameter) || exprByProp.ContainsKey(member.Name))
                {
                    continue;
                }

                if (TrySessionClaimExpression(model, sessionBinder, member, nullableSession, out var sessionExpr, out var targetType))
                {
                    hasSession = true;
                    exprByProp[member.Name] = sessionExpr;
                    extraMessageProps.Add((member.Name, sessionExpr));

                    if (model is not null && targetType is { Length: > 0 })
                    {
                        AddResolvedTypeUsing(model, messageShape, targetType, extraUsings);
                    }
                }
            }

            var ctorMembers = messageShape.Members.Where(member => member.IsConstructorParameter).ToList();
            var ctorMemberNames = new HashSet<string>(ctorMembers.Select(member => member.Name), StringComparer.OrdinalIgnoreCase);
            var ctorCoversAllNamedInputs = targetPropNames.All(prop => ctorMemberNames.Contains(prop));

            if (!useInitProperties && messageShape.HasPositionalConstructor && ctorMembers.Count > 0 && ctorCoversAllNamedInputs)
            {
                var ctorArgs = new List<string>();
                var passedInCtor = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var ctorMember in ctorMembers)
                {
                    if (exprByProp.TryGetValue(ctorMember.Name, out var argExpr))
                    {
                        ctorArgs.Add(argExpr);
                        passedInCtor.Add(ctorMember.Name);
                    }
                }

                if (passedInCtor.Count == ctorMembers.Count)
                {
                    var requiredRemaining = messageShape.Members
                        .Where(member => member.IsRequired && !passedInCtor.Contains(member.Name) && exprByProp.ContainsKey(member.Name))
                        .Select(member => $"{member.Name} = {exprByProp[member.Name]}")
                        .ToList();

                    var ctorCall = $"new {messageName}({string.Join(", ", ctorArgs)})";
                    return requiredRemaining.Count > 0
                        ? $"{ctorCall} {{ {string.Join(", ", requiredRemaining)} }}"
                        : ctorCall;
                }
            }

            if (useInitProperties)
            {
                var orderedAssignments = new List<string>();
                var emitted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                for (var index = 0; index < targetPropNames.Count; index++)
                {
                    var prop = targetPropNames[index];

                    if (emitted.Add(prop))
                    {
                        orderedAssignments.Add($"{prop} = {values[index]}");
                    }
                }

                foreach (var member in messageShape.Members)
                {
                    if (exprByProp.TryGetValue(member.Name, out var extraExpr) && emitted.Add(member.Name))
                    {
                        orderedAssignments.Add($"{member.Name} = {extraExpr}");
                    }
                }

                return orderedAssignments.Count == 0
                    ? $"new {messageName}()"
                    : $"new {messageName} {{ {string.Join(", ", orderedAssignments)} }}";
            }
        }

        if (values.Count == 0 && extraMessageProps.Count == 0)
        {
            return $"new {messageName}()";
        }

        if (useInitProperties)
        {
            var assignments = new List<string>();

            for (var index = 0; index < targetPropNames.Count; index++)
            {
                assignments.Add($"{targetPropNames[index]} = {values[index]}");
            }

            foreach (var (extraName, extraExpr) in extraMessageProps)
            {
                assignments.Add($"{extraName} = {extraExpr}");
            }

            return $"new {messageName} {{ {string.Join(", ", assignments)} }}";
        }

        return $"new {messageName}({string.Join(", ", values)})";
    }

    /// <summary>Maps an HTTP DTO input expression onto a message input field, preserving direct collections when an on-disk DTO shares the exact element row type.</summary>
    /// <param name="sourceExpr">The source property access expression.</param>
    /// <param name="targetField">The target message field descriptor.</param>
    /// <param name="dtoShape">The optional inspected DTO shape.</param>
    /// <param name="dtoProp">The matched DTO property name.</param>
    /// <param name="useInitProperties">Whether nested part records use init properties when no on-disk nested type states its shape.</param>
    /// <param name="messageShape">The optional inspected on-disk message shape holding the nested input types.</param>
    /// <returns>The mapped C# argument expression.</returns>
    private static string MapDtoInputValue(
        string sourceExpr,
        TransportField targetField,
        DeclaredTypeShape? dtoShape,
        string dtoProp,
        bool useInitProperties,
        DeclaredTypeShape? messageShape = null)
    {
        if (targetField.NestedFields is not null
            && dtoShape is not null
            && FindDeclaredMemberForName(dtoShape, dtoProp) is { } dtoMember)
        {
            var sourceType = SimpleTypeNameText(dtoMember.TypeName);
            var targetType = SimpleTypeNameText(targetField.CSharpType);

            if (string.Equals(sourceType, targetType, StringComparison.Ordinal))
            {
                if (dtoMember.TypeName.Contains('<', StringComparison.Ordinal)
                    && ExtractGenericTypeArgument(dtoMember.TypeName) is { } srcArg
                    && ExtractGenericTypeArgument(targetField.CSharpType) is { } dstArg
                    && string.Equals(SimpleTypeNameText(srcArg), SimpleTypeNameText(dstArg), StringComparison.Ordinal))
                {
                    return sourceExpr;
                }
            }
        }

        return PartValueOf(sourceExpr, targetField, useInitProperties: useInitProperties, messageShape: messageShape, isMessageTarget: true);
    }

    /// <summary>Resolves a session-binder expression for an unmapped on-disk message claim property such as <c>Workspace</c>, <c>WorkspaceId</c>, <c>Person</c>, <c>PersonId</c>, <c>AccountId</c>, or <c>ActingAccountId</c>.</summary>
    /// <param name="model">The optional built project model.</param>
    /// <param name="sessionBinder">The configured session binder type name.</param>
    /// <param name="member">The unmapped declared message member.</param>
    /// <param name="nullableSession">Whether the endpoint binds a nullable session, read through a null-forgiving access.</param>
    /// <param name="expression">The resolved session expression when matched.</param>
    /// <param name="requiredTypeName">The optional typed-ID type name needing a namespace import.</param>
    /// <returns>True when the member maps cleanly from the session binder.</returns>
    private static bool TrySessionClaimExpression(
        ProjectModel? model,
        string sessionBinder,
        DeclaredMember member,
        bool nullableSession,
        out string expression,
        out string? requiredTypeName)
    {
        expression = "";
        requiredTypeName = null;

        string[]? candidates = member.Name switch
        {
            "Workspace" or "WorkspaceId" => [member.Name, "Workspace", "WorkspaceId"],
            "Person" or "PersonId" => [member.Name, "PersonId", "Person"],
            "AccountId" or "ActingAccountId" => [member.Name, "ActingAccountId", "AccountId", "PersonId", "Person"],
            _ => null,
        };

        if (candidates is null)
        {
            return false;
        }

        string? matchedSessionMember = null;
        string? matchedSessionType = null;
        var foundBinderType = false;

        if (model is not null)
        {
            foreach (var candidate in candidates.Distinct(StringComparer.Ordinal))
            {
                var lookup = PlatformTypeLocator.InspectTypeMember(model, sessionBinder, candidate);

                if (lookup.FoundType)
                {
                    foundBinderType = true;
                }

                if (lookup.MemberName is { Length: > 0 } foundName)
                {
                    matchedSessionMember = foundName;
                    matchedSessionType = lookup.MemberType;
                    break;
                }
            }

            if (foundBinderType && matchedSessionMember is null)
            {
                return false;
            }
        }

        var sessionProp = matchedSessionMember ?? member.Name;
        var targetNullable = WithoutDefaultClause(member.TypeName).Trim().EndsWith('?');
        var targetBase = SimpleTypeNameText(member.TypeName);
        var sourceNullable = matchedSessionType is not null && matchedSessionType.Trim().EndsWith('?');
        var sourceBase = matchedSessionType is not null ? SimpleTypeNameText(matchedSessionType) : null;

        if (targetBase != "Guid" && targetBase.EndsWith("Id", StringComparison.Ordinal))
        {
            requiredTypeName = targetBase;
        }

        var guardNullSession = nullableSession && targetNullable;
        var sessionAccess = nullableSession ? "session!." : "session.";

        if (sourceBase is not null && string.Equals(sourceBase, targetBase, StringComparison.Ordinal))
        {
            expression = guardNullSession ? $"session?.{sessionProp}" : $"{sessionAccess}{sessionProp}";
            return true;
        }

        if (targetBase == "Guid" && sourceBase is not null && sourceBase != "Guid")
        {
            expression = guardNullSession
                ? (sourceNullable ? $"session?.{sessionProp}?.Value" : $"session?.{sessionProp}.Value")
                : $"{sessionAccess}{sessionProp}.Value";
            return true;
        }

        if (targetBase != "Guid" && (sourceBase == "Guid" || targetBase.EndsWith("Id", StringComparison.Ordinal)))
        {
            if (guardNullSession)
            {
                expression = sourceNullable
                    ? $"session?.{sessionProp} is {{ }} {Naming.Camel(sessionProp)} ? {targetBase}.From({Naming.Camel(sessionProp)}) : null"
                    : $"session is null ? null : {targetBase}.From(session.{sessionProp})";
            }
            else
            {
                expression = $"{targetBase}.From({sessionAccess}{sessionProp})";
            }

            return true;
        }

        expression = guardNullSession ? $"session?.{sessionProp}" : $"{sessionAccess}{sessionProp}";
        return true;
    }

    /// <summary>Adds the resolved namespace of <paramref name="typeName" /> to <paramref name="usings" />, preferring Kernel/model resolution and falling back to imports already present on <paramref name="sourceShape" />.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="sourceShape">The optional inspected type shape holding existing imports.</param>
    /// <param name="typeName">The simple type identifier to resolve.</param>
    /// <param name="usings">The target using set.</param>
    private static void AddResolvedTypeUsing(
        ProjectModel model,
        DeclaredTypeShape? sourceShape,
        string typeName,
        SortedSet<string> usings)
    {
        if (PlatformTypeLocator.ResolveAnyTypeNamespace(model, typeName) is { Length: > 0 } resolved)
        {
            usings.Add(resolved);
            return;
        }

        if (sourceShape is not null)
        {
            foreach (var candidateUsing in sourceShape.UsingNamespaces)
            {
                if (candidateUsing.Contains(".Identifiers", StringComparison.Ordinal)
                    || candidateUsing.EndsWith(".Values", StringComparison.Ordinal))
                {
                    usings.Add(candidateUsing);
                }
            }
        }
    }

    /// <summary>Constructs the endpoint's response instantiation expression, honoring preserved hand-written <c>Responses/*</c> DTO shapes and paged <c>Items</c> + <c>Page</c> contracts.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="stem">The PascalCase use case stem.</param>
    /// <param name="responseTargetFields">The typed response fields.</param>
    /// <param name="responseShape">The optional inspected hand-written response DTO shape.</param>
    /// <param name="resultShape">The optional inspected on-disk query/command result shape.</param>
    /// <param name="hasQuery">Whether a query-string parameter is bound.</param>
    /// <param name="queryShape">The optional inspected hand-written query-string DTO shape.</param>
    /// <param name="model">Optional built project model resolving typed identifier namespaces.</param>
    /// <param name="target">Optional active sync target resolving typed identifier placement.</param>
    /// <param name="webNamespace">Optional WebApi namespace of the endpoint.</param>
    /// <param name="targetNamespace">Optional sync target namespace pattern.</param>
    /// <param name="typedIdSegment">Optional typed identifier namespace segment.</param>
    /// <param name="extraUsings">Optional set receiving typed identifier namespaces used by response list conversions.</param>
    /// <returns>The response construction expression.</returns>
    private static string BuildResponseValue(
        Record useCase,
        string stem,
        List<TransportField> responseTargetFields,
        DeclaredTypeShape? responseShape,
        DeclaredTypeShape? resultShape,
        bool hasQuery,
        DeclaredTypeShape? queryShape,
        ProjectModel? model = null,
        SyncTarget? target = null,
        string? webNamespace = null,
        string? targetNamespace = null,
        string typedIdSegment = "Domain",
        SortedSet<string>? extraUsings = null)
    {
        var responseTypeName = stem + "Response";

        if (extraUsings is not null && webNamespace is not null && targetNamespace is not null)
        {
            foreach (var usingName in CollectResponseListIdUsings(responseTargetFields, webNamespace, targetNamespace, typedIdSegment, model, target))
            {
                extraUsings.Add(usingName);
            }
        }

        if (responseShape is not null)
        {
            var membersToPopulate = responseShape.HasPositionalConstructor
                ? responseShape.Members.Where(member => member.IsConstructorParameter).ToList()
                : responseShape.Members.Where(member => member.HasSetter).ToList();

            var mapped = new List<(string Name, string Expr)>();
            var resultListMember = resultShape?.Members.FirstOrDefault(member => member.TypeName.Contains("IReadOnlyList<", StringComparison.Ordinal));
            var defaultLimit = NumberOf(ObjectOf(useCase.Raw, RecordFields.Paging), RecordFields.DefaultLimit) ?? 50;

            foreach (var member in membersToPopulate)
            {
                var expr = MapResponseMemberExpression(
                    useCase,
                    member,
                    responseShape,
                    resultShape,
                    resultListMember,
                    hasQuery,
                    queryShape,
                    defaultLimit);

                if (expr is not null)
                {
                    mapped.Add((member.Name, expr));
                }
            }

            if (mapped.Count == membersToPopulate.Count && mapped.Count > 0)
            {
                return responseShape.HasPositionalConstructor
                    ? $"new {responseTypeName}({string.Join(", ", mapped.Select(item => item.Expr))})"
                    : $"new {responseTypeName} {{ {string.Join(", ", mapped.Select(item => $"{item.Name} = {item.Expr}"))} }}";
            }

            if (!responseShape.HasPositionalConstructor && mapped.Count > 0)
            {
                return $"new {responseTypeName} {{ {string.Join(", ", mapped.Select(item => $"{item.Name} = {item.Expr}"))} }}";
            }
        }

        if (IsPagedQuery(useCase))
        {
            var defaultLimit = NumberOf(ObjectOf(useCase.Raw, RecordFields.Paging), RecordFields.DefaultLimit) ?? 50;
            var values = new List<string>(responseTargetFields.Count);
            var resultListMember = resultShape?.Members.FirstOrDefault(member => member.TypeName.Contains("IReadOnlyList<", StringComparison.Ordinal));
            var rawOutputListField = FieldsOf(OutputNodes(useCase), responseTypeName, defaultRequired: true)
                .FirstOrDefault(field => field.CSharpType.StartsWith("IReadOnlyList<", StringComparison.Ordinal));

            foreach (var field in responseTargetFields)
            {
                var propName = ScaffoldNaming.PropertyName(field.Name);

                if (string.Equals(propName, "Items", StringComparison.Ordinal))
                {
                    var resultListProp = resultListMember?.Name
                        ?? (rawOutputListField is not null ? ScaffoldNaming.PropertyName(rawOutputListField.Name) : "Items");
                    values.Add(PartValueOf("result." + resultListProp, field, messageShape: resultShape, isResponseTarget: true));
                }
                else if (string.Equals(propName, "Page", StringComparison.Ordinal) && field.NestedName is { } pageTypeName)
                {
                    var pageArgs = PagedEnvelopeArgumentsOf(resultShape, hasQuery, queryShape, defaultLimit);
                    values.Add($"new {pageTypeName}({string.Join(", ", pageArgs)})");
                }
                else
                {
                    values.Add(PartValueOf("result." + propName, field, messageShape: resultShape, isResponseTarget: true));
                }
            }

            return $"new {responseTypeName}({string.Join(", ", values)})";
        }

        return ResponseValueOf(stem, responseTargetFields, resultShape);
    }

    /// <summary>Collects typed identifier namespaces needed when a response expression converts <c>IReadOnlyList&lt;Guid&gt;</c> into a list of typed identifiers via <c>{IdType}.From</c>.</summary>
    /// <param name="fields">The response transport fields to inspect recursively.</param>
    /// <param name="webNamespace">The WebApi namespace of the endpoint.</param>
    /// <param name="targetNamespace">The sync target namespace pattern.</param>
    /// <param name="typedIdSegment">The typed identifier namespace segment.</param>
    /// <param name="model">Optional built project model.</param>
    /// <param name="target">Optional active sync target.</param>
    /// <returns>The required using namespaces.</returns>
    private static SortedSet<string> CollectResponseListIdUsings(
        IReadOnlyList<TransportField> fields,
        string webNamespace,
        string targetNamespace,
        string typedIdSegment,
        ProjectModel? model,
        SyncTarget? target)
    {
        var usings = new SortedSet<string>(StringComparer.Ordinal);

        void Visit(IReadOnlyList<TransportField> list)
        {
            foreach (var field in list)
            {
                if (field.NestedFields is not null)
                {
                    Visit(field.NestedFields);
                    continue;
                }

                if (ExtractTypedIdListElement(field.CSharpType) is not { } idType)
                {
                    continue;
                }

                if (model is not null
                    && PlatformTypeLocator.ResolveKernelTypeNamespace(model, idType) is { Length: > 0 } kernelNamespace)
                {
                    usings.Add(kernelNamespace);
                    continue;
                }

                if (field.Identifies is { Length: > 0 } identifies)
                {
                    var name = NameOfIdentifies(identifies);
                    if (name.Length > 0)
                    {
                        var module = ModuleOf(identifies);
                        var moduleNamespace = module.Length > 0
                            ? SyncNaming.ResolveModule(targetNamespace, module)
                            : ModuleNamespaceOf(webNamespace);
                        var homeModule = module.Length > 0
                            ? module
                            : Naming.Kebab(moduleNamespace.Split('.')[^1]);
                        usings.Add(SyncPlan.TypedIdUsingNamespaceOf(model, target, homeModule, name, typedIdSegment, moduleNamespace));
                        continue;
                    }
                }

                if (model is not null
                    && PlatformTypeLocator.ResolveAnyTypeNamespace(model, idType) is { Length: > 0 } resolvedNs)
                {
                    usings.Add(resolvedNs);
                }
            }
        }

        Visit(fields);
        return usings;
    }

    /// <summary>Maps one member of an existing on-disk response type from <paramref name="resultShape" /> and paging context.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="member">The response member to populate.</param>
    /// <param name="responseShape">The inspected hand-written response shape.</param>
    /// <param name="resultShape">The optional inspected result shape.</param>
    /// <param name="resultListMember">The primary list member on <paramref name="resultShape" />, if any.</param>
    /// <param name="hasQuery">Whether a query-string parameter is bound.</param>
    /// <param name="queryShape">The optional inspected query-string shape.</param>
    /// <param name="defaultLimit">The configured default page limit.</param>
    /// <returns>The mapped C# expression, or null when unmapped.</returns>
    private static string? MapResponseMemberExpression(
        Record useCase,
        DeclaredMember member,
        DeclaredTypeShape responseShape,
        DeclaredTypeShape? resultShape,
        DeclaredMember? resultListMember,
        bool hasQuery,
        DeclaredTypeShape? queryShape,
        int defaultLimit)
    {
        if (string.Equals(member.Name, "Page", StringComparison.Ordinal))
        {
            var pageTypeName = SimpleTypeNameText(member.TypeName);

            if (resultShape is not null
                && FindDeclaredMemberForName(resultShape, "Page") is { } resultPageMember)
            {
                if (string.Equals(SimpleTypeNameText(resultPageMember.TypeName), pageTypeName, StringComparison.Ordinal))
                {
                    return "result." + resultPageMember.Name;
                }

                if (responseShape.NestedTypes.TryGetValue(pageTypeName, out var pageShape))
                {
                    var pageExprs = new List<string>();
                    var pageMembers = pageShape.HasPositionalConstructor
                        ? pageShape.Members.Where(m => m.IsConstructorParameter).ToList()
                        : pageShape.Members.Where(m => m.HasSetter).ToList();

                    foreach (var pm in pageMembers)
                    {
                        var val = pm.Name switch
                        {
                            "Limit" => $"result.{resultPageMember.Name}.Limit",
                            "NextCursor" => $"result.{resultPageMember.Name}.NextCursor",
                            "HasMore" => $"result.{resultPageMember.Name}.HasMore",
                            _ => $"result.{resultPageMember.Name}.{pm.Name}",
                        };
                        pageExprs.Add(pageShape.HasPositionalConstructor ? val : $"{pm.Name} = {val}");
                    }

                    return pageShape.HasPositionalConstructor
                        ? $"new {pageTypeName}({string.Join(", ", pageExprs)})"
                        : $"new {pageTypeName} {{ {string.Join(", ", pageExprs)} }}";
                }
            }

            if (responseShape.NestedTypes.TryGetValue(pageTypeName, out var fallbackPageShape))
            {
                var args = PagedEnvelopeArgumentsOf(resultShape, hasQuery, queryShape, defaultLimit);

                if (fallbackPageShape.HasPositionalConstructor && fallbackPageShape.Members.Count(m => m.IsConstructorParameter) == 3)
                {
                    return $"new {pageTypeName}({string.Join(", ", args)})";
                }

                return $"new {pageTypeName} {{ Limit = {args[0]}, NextCursor = {args[1]}, HasMore = {args[2]} }}";
            }

            if (resultShape is not null && FindDeclaredMemberForName(resultShape, "Page") is { } directPage)
            {
                return "result." + directPage.Name;
            }

            var defaultArgs = PagedEnvelopeArgumentsOf(resultShape, hasQuery, queryShape, defaultLimit);
            return $"new {pageTypeName}({string.Join(", ", defaultArgs)})";
        }

        if (member.TypeName.Contains("IReadOnlyList<", StringComparison.Ordinal))
        {
            var sourceListName = FindDeclaredMemberForName(resultShape, member.Name)?.Name
                ?? resultListMember?.Name;

            if (sourceListName is null)
            {
                var firstListOutput = OutputNodes(useCase)
                    .FirstOrDefault(node => (TextOf(node, RecordFields.Type) ?? "") == "list");
                sourceListName = firstListOutput.ValueKind == JsonValueKind.Object && TextOf(firstListOutput, RecordFields.Name) is { Length: > 0 } rawListName
                    ? ScaffoldNaming.PropertyName(rawListName)
                    : null;
            }

            if (sourceListName is null)
            {
                return null;
            }

            var targetElem = ExtractGenericTypeArgument(member.TypeName);
            var targetElemSimple = targetElem is not null ? SimpleTypeNameText(targetElem) : null;
            var sourceElem = resultListMember is not null ? ExtractGenericTypeArgument(resultListMember.TypeName) : null;
            var sourceElemSimple = sourceElem is not null ? SimpleTypeNameText(sourceElem) : null;

            if (targetElemSimple is not null
                && sourceElemSimple is not null
                && string.Equals(targetElemSimple, sourceElemSimple, StringComparison.Ordinal))
            {
                return "result." + sourceListName;
            }

            if (targetElemSimple is not null && responseShape.NestedTypes.TryGetValue(targetElemSimple, out var rowShape))
            {
                var rowMembers = rowShape.HasPositionalConstructor
                    ? rowShape.Members.Where(m => m.IsConstructorParameter).ToList()
                    : rowShape.Members.Where(m => m.HasSetter).ToList();
                var rowExprs = rowMembers.Select(rm =>
                    rowShape.HasPositionalConstructor
                        ? "item0." + rm.Name
                        : $"{rm.Name} = item0.{rm.Name}");
                var ctor = rowShape.HasPositionalConstructor
                    ? $"new {targetElemSimple}({string.Join(", ", rowExprs)})"
                    : $"new {targetElemSimple} {{ {string.Join(", ", rowExprs)} }}";

                return $"result.{sourceListName}.Select(item0 => {ctor}).ToList()";
            }

            return "result." + sourceListName;
        }

        if (FindDeclaredMemberForName(resultShape, member.Name) is { } directMatch)
        {
            return "result." + directMatch.Name;
        }

        return "result." + member.Name;
    }

    /// <summary>Computes the <c>(Limit, NextCursor, HasMore)</c> constructor argument expressions for a paged envelope.</summary>
    /// <param name="resultShape">The optional inspected result shape.</param>
    /// <param name="hasQuery">Whether a query-string parameter is bound.</param>
    /// <param name="queryShape">The optional inspected query-string shape.</param>
    /// <param name="defaultLimit">The configured default page limit.</param>
    /// <returns>The three argument expressions in <c>(Limit, NextCursor, HasMore)</c> order.</returns>
    private static string[] PagedEnvelopeArgumentsOf(
        DeclaredTypeShape? resultShape,
        bool hasQuery,
        DeclaredTypeShape? queryShape,
        int defaultLimit)
    {
        if (resultShape is not null && FindDeclaredMemberForName(resultShape, "Page") is { } pageMember)
        {
            return
            [
                $"result.{pageMember.Name}.Limit",
                $"result.{pageMember.Name}.NextCursor",
                $"result.{pageMember.Name}.HasMore",
            ];
        }

        var limitExpr = hasQuery
            ? $"query.{FindDtoPropertyName(queryShape, "limit", "Limit")} ?? {defaultLimit}"
            : defaultLimit.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var hasNextCursor = resultShape is not null && FindDeclaredMemberForName(resultShape, "NextCursor") is not null;
        var hasMore = resultShape is not null && FindDeclaredMemberForName(resultShape, "HasMore") is not null;
        var nextCursorExpr = hasNextCursor ? "result.NextCursor" : "null";
        var hasMoreExpr = hasMore ? "result.HasMore" : (hasNextCursor ? "result.NextCursor is not null" : "false");

        return [limitExpr, nextCursorExpr, hasMoreExpr];
    }

    /// <summary>Extracts the first generic type argument text from a generic type syntax string.</summary>
    /// <param name="typeText">The generic type expression text.</param>
    /// <returns>The first type argument text, or null.</returns>
    private static string? ExtractGenericTypeArgument(string typeText)
    {
        var open = typeText.IndexOf('<');
        var close = typeText.LastIndexOf('>');

        return open >= 0 && close > open
            ? typeText[(open + 1)..close].Trim()
            : null;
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
    /// <param name="model">Optional built project model resolving Kernel-hosted identifiers.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    /// <returns>The using namespace names in sorted order.</returns>
    private static List<string> UsingsOf(IReadOnlyList<TransportField> fields, string @namespace, string targetNamespace, string typedIdSegment = "Domain", ProjectModel? model = null, SyncTarget? typedIdTarget = null)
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
                var idType = ScaffoldNaming.IdType(identifies);

                if (name.Length > 0 && HoldsType(field.CSharpType, idType))
                {
                    if (model is not null
                        && PlatformTypeLocator.ResolveKernelTypeNamespace(model, idType) is { Length: > 0 } kernelNamespace)
                    {
                        usings.Add(kernelNamespace);
                    }
                    else
                    {
                        var module = ModuleOf(identifies);
                        var moduleNamespace = module.Length > 0
                            ? SyncNaming.ResolveModule(targetNamespace, module)
                            : ModuleNamespaceOf(@namespace);
                        var homeModule = module.Length > 0
                            ? module
                            : Naming.Kebab(moduleNamespace.Split('.')[^1]);
                        usings.Add(SyncPlan.TypedIdUsingNamespaceOf(model, typedIdTarget, homeModule, name, typedIdSegment, moduleNamespace));
                    }
                }
            }

            if (model is not null && !field.CSharpType.Contains('<', StringComparison.Ordinal))
            {
                var fieldSimple = SimpleTypeNameText(field.CSharpType);
                var fieldYamlId = field.Identifies is { Length: > 0 } fieldIdentifies
                    ? ScaffoldNaming.IdType(fieldIdentifies)
                    : null;

                if (fieldSimple.EndsWith("Id", StringComparison.Ordinal)
                    && !string.Equals(fieldSimple, "Guid", StringComparison.Ordinal)
                    && (fieldYamlId is null || !string.Equals(fieldSimple, fieldYamlId, StringComparison.Ordinal))
                    && PlatformTypeLocator.ResolveAnyTypeNamespace(model, fieldSimple) is { Length: > 0 } resolvedFieldNamespace)
                {
                    usings.Add(resolvedFieldNamespace);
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
