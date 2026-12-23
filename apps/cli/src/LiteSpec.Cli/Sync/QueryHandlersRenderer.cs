using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Cli.Scaffold;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SyntaxKind = Microsoft.CodeAnalysis.CSharp.SyntaxKind;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the query handlers the records determine: one deterministic
///     <c>internal sealed class {Message}Handler</c> implementing
///     <c>IQueryHandler&lt;{Message}, {Result}&gt;</c> per supported query use case under
///     <c>Application/UseCases/{Aggregates|Module}/{Stem}/</c>. Two shapes render: ReadById
///     (<c>paging.mode == "none"</c>, one identifying input, scalar output fields mapped to the
///     single aggregate or read-model source) and ListPaged (<c>paging.mode == "pages"</c>, one
///     row-list output field, limits validated, order member resolved from the paging order text
///     with the source identity as tie-breaker). A read-by-id query may declare one to three
///     include groups whose fields all read from the single loaded aggregate or read-model
///     source, scalar fields beside nested object projections and child-collection list
///     fields; a list query whose row fields name members of one child collection flattens its
///     children into rows with <c>SelectMany</c> after the parent page loads. A text filter
///     against a closed-set member converts through its <c>FromCode</c> factory. The not-found
///     exception of a read-by-id query is the query-handlers target
///     <c>notFoundException</c> when the declaration names one, else the exception of the
///     source aggregate refusal set. The two closed persistence dialects render: <c>efcore</c>
///     through <c>IReadDbContext</c> and <c>marten</c> through <c>IQuerySession</c>. Marten
///     closed-set state filters emit <c>MatchesSql(DocumentSql.StateIs*)</c>. Empty
///     <c>in</c>-lists short-circuit before any query on either dialect, so no database
///     round trip runs for a filter that can match no row. On an EF Core aggregate source,
///     filters and paging order may read only mapped columns (<c>Id</c>, <c>State</c>, the
///     tenant property and indexed fields); any other member lives in the payload, so
///     generation refuses. A simple declarative handler is sealed and non-partial; only a use
///     case whose record sets <c>customHandler: true</c> generates a partial handler declaring
///     <c>private partial Task&lt;{Result}&gt; ExecuteAsync(...)</c>, implemented in the hand-written companion.
///     A hand-written handler anywhere under the Application UseCases subtree suppresses generation unless the build bypasses suppression; every
///     outcome records an audit entry when an audit sink is attached. Unsupported shapes
///     refuse with a sync error and write no file for that query.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class QueryHandlersRenderer
{
    /// <summary>Supported persistence dialects for query-handler targets: the closed <c>efcore</c> and <c>marten</c> pair.</summary>
    private static readonly HashSet<string> SupportedDialects = new(StringComparer.Ordinal)
    {
        "efcore",
        "marten",
    };

    /// <summary>The top-level record field opting one use case into the hand-written handler hook: <c>customHandler: true</c>.</summary>
    private const string CustomHandlerField = "customHandler";

    /// <summary>Per-model cache of parsed folder syntax entries keyed by folder and scan flags, so each folder is walked and parsed once per model.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, FolderEntriesCache> FolderEntriesByModel = new();

    /// <summary>The model of the active collection pass whose folder scan cache the folder helpers read, or null outside a collection pass.</summary>
    [ThreadStatic]
    private static ProjectModel? s_activeFolderScanModel;

    /// <summary>Holds the parsed folder syntax entries of one <see cref="ProjectModel" />.</summary>
    private sealed class FolderEntriesCache
    {
        /// <summary>Gets or sets the source-tree set the cached entries were built from.</summary>
        internal IReadOnlyDictionary<string, SyntaxTree>? SourceTrees { get; set; }

        /// <summary>Gets or sets the count of the source-tree set when the cached entries were built.</summary>
        internal int SourceCount { get; set; } = -1;

        /// <summary>Gets the parsed entries by folder key, matching folder paths case-insensitively.</summary>
        internal ConcurrentDictionary<string, List<(string FilePath, SyntaxNode Root)>> Entries { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>One member of the aggregate or read-model source a query maps its fields and filters to.</summary>
    /// <param name="Name">The member name as the source record writes it, in kebab-case.</param>
    /// <param name="Property">The PascalCase C# property name of the member.</param>
    /// <param name="CSharpType">The C# type of the member.</param>
    /// <param name="Identifies">The record the member identifies, or null when it identifies nothing.</param>
    /// <param name="Classification">The classification the source record states for the member, or null when it states none.</param>
    /// <param name="IsIdentity">Whether the member is the identity of the source.</param>
    /// <param name="IsState">Whether the member is the closed-set state hierarchy of an aggregate.</param>
    /// <param name="ChildMembers">The members of an object member, or the row members of a child-collection member, in record order; null for a scalar member.</param>
    /// <param name="IsCollection">Whether the member is a child collection a list projection flattens or selects over.</param>
    /// <param name="ClosedSetType">The closed-set value type of the member when it declares choices under a record type, so a text filter converts through its <c>FromCode</c> factory; null otherwise.</param>
    public sealed record SourceMember(
        string Name,
        string Property,
        string CSharpType,
        string? Identifies = null,
        string? Classification = null,
        bool IsIdentity = false,
        bool IsState = false,
        IReadOnlyList<SourceMember>? ChildMembers = null,
        bool IsCollection = false,
        string? ClosedSetType = null);

    /// <summary>One output field mapped to a source member: the access appends <paramref name="Suffix" /> to the member on the loaded row.</summary>
    /// <param name="FieldName">The output field name as the query record writes it.</param>
    /// <param name="MemberProperty">The PascalCase source member the field reads.</param>
    /// <param name="Suffix">The member access suffix, such as <c>.Code</c> for a choice field reading a state hierarchy, or empty for a direct read.</param>
    /// <param name="Kind">The field kind: <c>scalar</c>, <c>nested</c> for an object projection, or <c>child-list</c> for a child-collection projection.</param>
    /// <param name="NestedTypeName">The result part record type a nested or child-list field constructs, or null for a scalar field.</param>
    /// <param name="Children">The mapped child fields of a nested or child-list field, in record order; null for a scalar field.</param>
    /// <param name="AccessRoot">The lambda root the field reads from in a flattened row: <c>candidate</c> for a parent member, <c>child</c> for a child member.</param>
    /// <param name="Required">Whether the record requires the field, so a nested projection reads its member without a null guard.</param>
    public sealed record OutputFieldMap(
        string FieldName,
        string MemberProperty,
        string Suffix,
        string Kind = "scalar",
        string? NestedTypeName = null,
        IReadOnlyList<OutputFieldMap>? Children = null,
        string AccessRoot = "candidate",
        bool Required = true);

    /// <summary>One query input mapped to a source member as an equality or <c>in</c>-list filter.</summary>
    /// <param name="InputProperty">The PascalCase C# property name of the input on the query message.</param>
    /// <param name="MemberProperty">The PascalCase source member the filter compares against.</param>
    /// <param name="InputScalarType">The C# scalar type of the input, or of its items for a list input.</param>
    /// <param name="IsList">Whether the input is a list, so the filter reads as an <c>in</c>-list comparison.</param>
    /// <param name="Required">Whether the record marks the input required, so the filter applies unconditionally.</param>
    /// <param name="IsState">Whether the member is the closed-set state hierarchy of the source.</param>
    /// <param name="IsTenant">Whether the input is the matched tenant filter input.</param>
    /// <param name="FromCodeType">The closed-set value type a text filter converts through <c>FromCode</c> before it compares, or null when the filter compares directly.</param>
    public sealed record FilterMap(
        string InputProperty,
        string MemberProperty,
        string InputScalarType,
        bool IsList,
        bool Required,
        bool IsState,
        bool IsTenant,
        string? FromCodeType = null);

    /// <summary>The resolved context-backed query handler specification for a query whose data is loaded in <c>PreStage.ContextLoad</c>.</summary>
    /// <param name="RecordId">The use-case identifier the handler implements.</param>
    /// <param name="Summary">The handler summary text.</param>
    /// <param name="MessageName">The query message type name.</param>
    /// <param name="ResultName">The query result type name.</param>
    /// <param name="HandlerName">The handler class name.</param>
    /// <param name="AppNamespace">The Application use-case namespace of the handler.</param>
    /// <param name="InputsNamespace">The namespace holding the query message type.</param>
    /// <param name="OutputsNamespace">The namespace holding the query result type.</param>
    /// <param name="ContextType">The message context simple type name.</param>
    /// <param name="ContextNamespace">The namespace declaring the message context type.</param>
    /// <param name="ResultExpression">The expression producing the query result.</param>
    /// <param name="ResultIsAsync">Whether <paramref name="ResultExpression" /> returns a task to await.</param>
    /// <param name="ParsedType">The optional parsed message type injected as <c>IParsedMessage&lt;T&gt;</c>.</param>
    /// <param name="ParsedNamespace">The namespace declaring <paramref name="ParsedType" />.</param>
    /// <param name="MappingsNamespace">The namespace declaring the mappings companion, when external to <paramref name="AppNamespace" />.</param>
    /// <param name="ClockType">The optional injected clock type name.</param>
    /// <param name="ClockField">The optional injected clock field name.</param>
    /// <param name="ClockUsing">The optional namespace for <paramref name="ClockType" />.</param>
    /// <param name="CustomHandler">Whether the use-case record sets <c>customHandler: true</c>, so the generated handler is partial and declares only the <c>ExecuteAsync</c> hook.</param>
    public sealed record ContextQueryHandlerSpec(
        string RecordId,
        string Summary,
        string MessageName,
        string ResultName,
        string HandlerName,
        string AppNamespace,
        string InputsNamespace,
        string OutputsNamespace,
        string ContextType,
        string ContextNamespace,
        string ResultExpression,
        bool ResultIsAsync,
        string? ParsedType = null,
        string? ParsedNamespace = null,
        string? MappingsNamespace = null,
        string? ClockType = null,
        string? ClockField = null,
        string? ClockUsing = null,
        bool CustomHandler = false);

    /// <summary>The resolved query handler specification for one query use case.</summary>
    /// <param name="RecordId">The use-case identifier the handler implements.</param>
    /// <param name="Summary">The handler summary text: the record summary, or its title when it states none.</param>
    /// <param name="Module">The owning module name in kebab-case.</param>
    /// <param name="MessageName">The query message type name, such as ListLoansQuery.</param>
    /// <param name="ResultName">The query result type name, such as ListLoansQueryResult.</param>
    /// <param name="HandlerName">The handler class name, the message name with the Handler suffix.</param>
    /// <param name="AppNamespace">The Application use-case namespace of the handler.</param>
    /// <param name="InputsNamespace">The namespace holding the query message type.</param>
    /// <param name="OutputsNamespace">The namespace holding the query result type.</param>
    /// <param name="Shape">The supported shape: <c>read-by-id</c> or <c>list-paged</c>.</param>
    /// <param name="Dialect">The persistence dialect: <c>efcore</c> or <c>marten</c>.</param>
    /// <param name="SourceType">The aggregate or read-model document type the handler reads.</param>
    /// <param name="SourceNamespace">The namespace holding the source type.</param>
    /// <param name="NotFoundException">The not-found domain exception of the source aggregate or its keyed-by aggregate, for ReadById.</param>
    /// <param name="NotFoundNamespace">The namespace holding the not-found exception, or null when the shape names none.</param>
    /// <param name="IdentityMember">The identity member of the source.</param>
    /// <param name="IdentifyingInputProperty">The PascalCase input property carrying the identity for ReadById, or null for ListPaged.</param>
    /// <param name="Outputs">The mapped output fields, in record order; the row fields for ListPaged.</param>
    /// <param name="RowTypeName">The row record type name for ListPaged, or null for ReadById.</param>
    /// <param name="Filters">The mapped equality and in-list filters, in input declaration order.</param>
    /// <param name="IndexedProperties">The PascalCase source members an efcore-configurations index covers.</param>
    /// <param name="OrderMember">The order member resolved from the paging order text, for ListPaged.</param>
    /// <param name="OrderDescending">Whether the paging order reads latest first.</param>
    /// <param name="DefaultLimit">The paging default limit, for ListPaged.</param>
    /// <param name="MaxLimit">The paging maximum limit, for ListPaged.</param>
    /// <param name="LimitInputProperty">The PascalCase limit input property, or null when the query declares none.</param>
    /// <param name="LimitInputRequired">Whether the record marks the limit input required.</param>
    /// <param name="CursorInputProperty">The PascalCase cursor input property, or null when the query declares none.</param>
    /// <param name="OffsetInputProperty">The PascalCase offset input property, or null when the query declares none.</param>
    /// <param name="OffsetInputRequired">Whether the record marks the offset input required.</param>
    /// <param name="PagingStyle">The paging style: offset or opaque-cursor.</param>
    /// <param name="ModulePascal">The PascalCase module name.</param>
    /// <param name="ExtraUsings">Additional namespaces the mapped member types need.</param>
    /// <param name="RecordStyle">The declared <c>use-case-messages</c> record style (<c>positional</c> or <c>init-properties</c>), or null when the record states none, which constructs positionally.</param>
    /// <param name="ListFieldProperty">The PascalCase result property name holding the row list for list queries, or null for ReadById.</param>
    /// <param name="UseReadQuery">Whether <c>IReadDbContext</c> declares <c>Query&lt;T&gt;()</c> instead of <c>Set&lt;T&gt;()</c>.</param>
    /// <param name="UseLoadFirstOrDefault">Whether <c>LoadFirstOrDefaultAsync</c> is used instead of EF Core's <c>FirstOrDefaultAsync</c>.</param>
    /// <param name="UseLoadList">Whether <c>LoadListAsync</c> is used instead of EF Core's <c>ToListAsync</c>.</param>
    /// <param name="ReadContextNamespace">The resolved namespace of <c>IReadDbContext</c>, or null for the default persistence namespace.</param>
    /// <param name="ReadHelperUsings">Additional namespaces declaring <c>LoadFirstOrDefaultAsync</c> or <c>LoadListAsync</c>.</param>
    /// <param name="FlattenCollectionProperty">The child-collection member a list projection flattens with <c>SelectMany</c>, or null for one row per parent.</param>
    /// <param name="CustomHandler">Whether the use-case record sets <c>customHandler: true</c>, so the generated handler is partial and declares only the <c>ExecuteAsync</c> hook.</param>
    public sealed record QueryHandlerSpec(
        string RecordId,
        string Summary,
        string Module,
        string MessageName,
        string ResultName,
        string HandlerName,
        string AppNamespace,
        string InputsNamespace,
        string OutputsNamespace,
        string Shape,
        string Dialect,
        string SourceType,
        string SourceNamespace,
        string? NotFoundException,
        string? NotFoundNamespace,
        SourceMember IdentityMember,
        string? IdentifyingInputProperty,
        IReadOnlyList<OutputFieldMap> Outputs,
        string? RowTypeName,
        IReadOnlyList<FilterMap> Filters,
        IReadOnlySet<string> IndexedProperties,
        SourceMember? OrderMember,
        bool OrderDescending,
        int DefaultLimit,
        int MaxLimit,
        string? LimitInputProperty,
        bool LimitInputRequired,
        string? CursorInputProperty,
        string? OffsetInputProperty,
        bool OffsetInputRequired,
        string PagingStyle,
        string ModulePascal,
        IReadOnlyList<string> ExtraUsings,
        string? RecordStyle = null,
        string? ListFieldProperty = null,
        bool UseReadQuery = false,
        bool UseLoadFirstOrDefault = false,
        bool UseLoadList = false,
        string? ReadContextNamespace = null,
        IReadOnlyList<string>? ReadHelperUsings = null,
        string? FlattenCollectionProperty = null,
        bool CustomHandler = false);

    /// <summary>
    ///     Collects one generated handler file per supported query use case under
    ///     <c>Application/UseCases/{Aggregates|Module}/{Stem}/{Message}Handler.generated.cs</c>.
    ///     A hand-written handler for the query message anywhere under the Application UseCases
    ///     subtree suppresses generation silently, and a hand-written custom handler companion
    ///     absorbs an unmapped filter input as a non-blocking warning. An unsupported shape,
    ///     dialect, source or mapping otherwise refuses with a sync error and writes no file
    ///     for that query; sibling queries still render.
    /// </summary>
    /// <param name="model">The built project model holding the use-case records.</param>
    /// <param name="target">The validated <c>query-handlers</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list to append sync-time contract errors to.</param>
    /// <param name="warnings">The optional warning list for non-blocking Tier A/B shape-gate skips; defaults to <paramref name="errors" /> when null.</param>
    internal static void Collect(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        List<string> errors,
        List<string>? warnings = null)
    {
        var previous = s_activeFolderScanModel;
        s_activeFolderScanModel = model;
        try
        {
            CollectCore(model, target, files, errors, warnings);
        }
        finally
        {
            s_activeFolderScanModel = previous;
        }
    }

    /// <summary>Collects generated query handler files with the folder scan cache of <paramref name="model" /> active.</summary>
    /// <param name="model">The built project model holding the use-case records.</param>
    /// <param name="target">The validated <c>query-handlers</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list to append sync-time contract errors to.</param>
    /// <param name="warnings">The optional warning list for non-blocking Tier A/B shape-gate skips; defaults to <paramref name="errors" /> when null.</param>
    private static void CollectCore(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        List<string> errors,
        List<string>? warnings = null)
    {
        var shapeWarnings = warnings ?? errors;
        string dialect;

        try
        {
            dialect = PersistenceResolution.Resolve(model, target).Dialect;
        }
        catch (InvalidOperationException exception)
        {
            errors.Add(target.PersistenceDialect is { Length: > 0 } declared
                && !SupportedDialects.Contains(declared)
                ? $"Sync target 'query-handlers' does not support persistenceDialect '{declared}'; use efcore or marten."
                : exception.Message);
            return;
        }

        foreach (var record in model.Records
            .Where(candidate => candidate.Type == RecordTypes.UseCase && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (record.Field(RecordFields.Kind) != "query")
            {
                continue;
            }

            if (!Identifiers.TrySplit(record.Id, out _, out var module, out var useCaseName)
                || module is null
                || useCaseName.Length == 0)
            {
                continue;
            }

            if (!SyncPlan.MatchesRecordFilter(record.Id) || !SyncPlan.MatchesModuleFilter(module))
            {
                continue;
            }

            var stem = Naming.Pascal(useCaseName);
            var messageName = UseCaseMessagesRenderer.MessageNameOf(stem, "query");
            var resultName = UseCaseMessagesRenderer.ResultNameOf(stem, "query");
            var handlerName = SyncNaming.AppendSuffixOnce(messageName, "Handler");
            var segment = AggregateSegmentOf(model, record);
            var layerSegment = segment ?? "Module";
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var appNamespace = $"{moduleNamespace}.Application.UseCases.{layerSegment}.{stem}";
            var (inputsNamespace, outputsNamespace) = SyncPlan.MessageNamespacesOf(model, target, record, module, segment, stem);
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var contractsFolder = SyncPlan.ResolveContractsFolder(moduleFolder);
            var useCaseFolder = SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Application", "UseCases", layerSegment, stem);
            var useCasesFolder = SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Application", "UseCases");
            var modulePascal = SyncNaming.ModulePascal(module);

            // A hand-written handler may stand anywhere under the Application UseCases
            // subtree, including a shared handler file at its root, so the inspection
            // scans that subtree and matches by handler and message name.
            var inspection = InspectUseCaseFolder(useCasesFolder, handlerName, messageName, modulePascal);
            var targetPath = Path.Combine(useCaseFolder, handlerName + ".generated.cs");
            var targetRelative = RelativePathOf(model.Config.Root, targetPath);

            var customHandler = record.Flag(CustomHandlerField);

            // When a query opts into customHandler: true with a full hand-written handler
            // (owning its own constructor for Port/Reader dependencies and HandleAsync, rather
            // than the partial ExecuteAsync companion), skip generation without recording a
            // suppressed audit entry, even under suppression bypass — matching CommandHandlersRenderer.
            if (customHandler
                && inspection.Suppressed
                && !inspection.HasCustomExecute
                && !string.Equals(inspection.SuppressorTrigger, "partial-companion", StringComparison.Ordinal))
            {
                continue;
            }

            if (inspection.Suppressed
                && !(customHandler && inspection.HasCustomExecute && !inspection.HasHardSuppressor)
                && !SyncPlan.CurrentOptions.BypassSuppression)
            {
                SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
                    "query-handlers",
                    module,
                    record.Id,
                    targetRelative,
                    "suppressed",
                    inspection.SuppressorPath is { } suppressor ? RelativePathOf(model.Config.Root, suppressor) : null,
                    inspection.SuppressorTrigger,
                    "A hand-written handler stands in the use-case subtree."));
                continue;
            }

            if (SyncPlan.FindDeclaredType(model, moduleFolder, contractsFolder, messageName, ignoreCase: true) is { } declaredMessage)
            {
                messageName = declaredMessage.TypeName;
                inputsNamespace = declaredMessage.Namespace;
            }

            if (SyncPlan.FindDeclaredType(model, moduleFolder, contractsFolder, resultName, ignoreCase: true) is { } declaredResult)
            {
                resultName = declaredResult.TypeName;
                outputsNamespace = declaredResult.Namespace;
            }

            if (inspection.PreservationReason is { Length: > 0 } preserveReason
                && !(customHandler && inspection.HasCustomExecute && !inspection.HasHardSuppressor))
            {
                SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
                    "query-handlers",
                    module,
                    record.Id,
                    targetRelative,
                    "shape-refused",
                    inspection.SuppressorPath is { } preserveSuppressor ? RelativePathOf(model.Config.Root, preserveSuppressor) : null,
                    "shape-gate",
                    preserveReason));
                shapeWarnings.Add(preserveReason);
                continue;
            }

            if (TryBuildContextQuerySpec(
                    model,
                    target,
                    record,
                    moduleFolder,
                    contractsFolder,
                    useCaseFolder,
                    layerSegment,
                    stem,
                    moduleNamespace,
                    messageName,
                    resultName,
                    handlerName,
                    appNamespace,
                    inputsNamespace,
                    outputsNamespace,
                    inspection,
                    out var contextSpec))
            {
                files.Add(new SyncPlan.SyncedFile(targetPath, RenderContextDotnet(contextSpec!)));
                SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
                    "query-handlers",
                    module,
                    record.Id,
                    targetRelative,
                    "generated"));
                continue;
            }

            if (inspection.PreservesNonContextReason is { Length: > 0 } nonContextReason)
            {
                SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
                    "query-handlers",
                    module,
                    record.Id,
                    targetRelative,
                    "shape-refused",
                    inspection.SuppressorPath is { } nonCtxSuppressor ? RelativePathOf(model.Config.Root, nonCtxSuppressor) : null,
                    "shape-gate",
                    nonContextReason));
                shapeWarnings.Add(nonContextReason);
                continue;
            }

            if (!TryBuildSpec(
                    model,
                    target,
                    record,
                    module,
                    moduleNamespace,
                    messageName,
                    resultName,
                    handlerName,
                    appNamespace,
                    inputsNamespace,
                    outputsNamespace,
                    dialect,
                    customHandler,
                    out var spec,
                    out var error,
                    out var isWarning))
            {
                var absorbedByHandWrittenHandler = !isWarning
                    && customHandler
                    && inspection.HasCustomExecute
                    && !inspection.HasHardSuppressor
                    && !SyncPlan.CurrentOptions.BypassSuppression
                    && error is not null
                    && error.Contains("input '", StringComparison.Ordinal)
                    && error.Contains("maps to no member of its source", StringComparison.Ordinal);

                if (customHandler && !absorbedByHandWrittenHandler && (!inspection.HasHardSuppressor || SyncPlan.CurrentOptions.BypassSuppression))
                {
                    var summary = record.Field(RecordFields.Summary) ?? record.Title ?? record.Id;
                    files.Add(new SyncPlan.SyncedFile(
                        targetPath,
                        RenderCustomShellDotnet(record.Id, summary, appNamespace, inputsNamespace, outputsNamespace, handlerName, messageName, resultName)));
                    SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
                        "query-handlers",
                        module,
                        record.Id,
                        targetRelative,
                        "generated"));
                    continue;
                }

                SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
                    "query-handlers",
                    module,
                    record.Id,
                    targetRelative,
                    "shape-refused",
                    null,
                    "shape-gate",
                    error));

                (isWarning || absorbedByHandWrittenHandler ? shapeWarnings : errors).Add(error!);
                continue;
            }

            files.Add(new SyncPlan.SyncedFile(targetPath, RenderDotnet(spec!)));
            SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
                "query-handlers",
                module,
                record.Id,
                targetRelative,
                "generated"));
        }
    }

    /// <summary>The consumer-relative path of one absolute path with forward slashes, for audit entries.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="absolutePath">The absolute path to relativize.</param>
    /// <returns>The relative path with forward slashes.</returns>
    private static string RelativePathOf(string root, string absolutePath) =>
        Path.GetRelativePath(root, absolutePath).Replace('\\', '/');

    /// <summary>Whether the dialect reads through EF Core.</summary>
    /// <param name="dialect">The resolved persistence dialect.</param>
    /// <returns>True for the <c>efcore</c> dialect; otherwise false.</returns>
    private static bool IsEfCore(string dialect) => dialect == "efcore";

    /// <summary>Whether a C# type name is a primitive scalar used for value-object unwrapping.</summary>
    /// <param name="type">The C# type name.</param>
    /// <returns>True for a primitive scalar; otherwise false.</returns>
    private static bool IsPrimitiveScalar(string type)
    {
        var trimmed = type.TrimEnd('?').Trim();
        return trimmed is "bool" or "byte" or "sbyte" or "short" or "ushort" or "int" or "uint"
            or "long" or "ulong" or "float" or "double" or "decimal" or "char" or "string"
            or "Guid" or "DateTime" or "DateOnly" or "TimeOnly" or "DateTimeOffset" or "TimeSpan";
    }

    /// <summary>Whether the dialect reads through Marten.</summary>
    /// <param name="dialect">The resolved persistence dialect.</param>
    /// <returns>True for the <c>marten</c> dialect; otherwise false.</returns>
    private static bool IsMarten(string dialect) => dialect == "marten";

    /// <summary>
    ///     Resolves the handler specification of one query record: its shape from the paging
    ///     mode, its single aggregate or read-model source, the member table of that source,
    ///     the identifying input for ReadById, the mapped output fields, the mapped filters
    ///     with the matched tenant input, and the paging limits, order member and style for
    ///     ListPaged. Every unsupported fact refuses with one error naming the query.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="record">The query use-case record.</param>
    /// <param name="module">The kebab-case module of the query.</param>
    /// <param name="moduleNamespace">The resolved module namespace of the query.</param>
    /// <param name="messageName">The query message type name.</param>
    /// <param name="resultName">The query result type name.</param>
    /// <param name="handlerName">The handler class name.</param>
    /// <param name="appNamespace">The Application use-case namespace of the handler.</param>
    /// <param name="inputsNamespace">The namespace holding the query message type.</param>
    /// <param name="outputsNamespace">The namespace holding the query result type.</param>
    /// <param name="dialect">The resolved persistence dialect.</param>
    /// <param name="customHandler">Whether the use-case record sets <c>customHandler: true</c>.</param>
    /// <param name="spec">The resolved specification when resolution succeeds.</param>
    /// <param name="error">The refusal message when resolution fails.</param>
    /// <param name="isWarning">True when the refusal is a non-blocking shape-gate skip rather than a blocking sync error.</param>
    /// <returns>True when the query has a supported shape; otherwise false.</returns>
    private static bool TryBuildSpec(
        ProjectModel model,
        SyncTarget target,
        Record record,
        string module,
        string moduleNamespace,
        string messageName,
        string resultName,
        string handlerName,
        string appNamespace,
        string inputsNamespace,
        string outputsNamespace,
        string dialect,
        bool customHandler,
        out QueryHandlerSpec? spec,
        out string? error,
        out bool isWarning)
    {
        spec = null;
        error = null;
        isWarning = false;
        var paging = ObjectOf(record.Raw, RecordFields.Paging);
        var mode = paging is { } declaredPaging ? SyncPlan.EntryText(declaredPaging, RecordFields.Mode) : "";

        if (mode is not ("none" or "pages"))
        {
            isWarning = mode.Length == 0;
            error = $"Query '{record.Id}' declares paging mode '{(mode.Length > 0 ? mode : "none declared")}'; query-handlers supports paging mode 'none' (ReadById or unpaged list) or 'pages' (ListPaged).";
            return false;
        }

        var groups = IncludeGroupsOf(record);

        if (groups.Count < 1)
        {
            isWarning = true;
            error = $"Query '{record.Id}' declares {groups.Count} include groups; query-handlers supports at least one include group from a single aggregate or read-model source.";
            return false;
        }

        var group = groups[0];

        foreach (var candidateGroup in groups)
        {
            if (SyncPlan.EntryText(candidateGroup, RecordFields.VisibleWhen).Length > 0)
            {
                error = $"Query '{record.Id}' states visibleWhen on its output group; query-handlers does not support visibleWhen groups.";
                return false;
            }
        }

        var allGroupFields = groups.SelectMany(FieldNodesOf).ToList();
        var shape = mode == "pages"
            ? "list-paged"
            : allGroupFields.Count == 1 && SyncPlan.EntryText(allGroupFields[0], RecordFields.Type) == "list"
                ? "list-unpaged"
                : "read-by-id";

        if (shape == "list-paged" && groups.Count != 1)
        {
            error = $"Query '{record.Id}' declares {groups.Count} include groups with paging mode 'pages'; multi-include reads are supported for unpaged reads, so ListPaged declares exactly one include group.";
            return false;
        }

        var groupsReads = new List<IReadOnlyList<string>>();

        foreach (var candidateGroup in groups)
        {
            var candidateReads = SyncPlan.EntryStrings(candidateGroup, RecordFields.Reads);

            foreach (var read in candidateReads)
            {
                var slash = read.IndexOf('/', StringComparison.Ordinal);
                var readType = slash >= 0 ? read[..slash] : read;

                if (readType is RecordTypes.Setting or RecordTypes.RuleTable)
                {
                    error = $"Query '{record.Id}' reads '{read}', a {readType} source; query-handlers supports one aggregate or read-model source.";
                    return false;
                }
            }

            if (candidateReads.Count != 1)
            {
                error = $"Query '{record.Id}' reads {candidateReads.Count} sources; query-handlers supports exactly one aggregate or read-model source.";
                return false;
            }

            groupsReads.Add(candidateReads);
        }

        var reads = groupsReads[0];

        foreach (var candidateReads in groupsReads.Skip(1))
        {
            if (!string.Equals(candidateReads[0], reads[0], StringComparison.Ordinal))
            {
                error = $"Query '{record.Id}' include groups read '{reads[0]}' and '{candidateReads[0]}', different sources; query-handlers multi-include reads come from a single loaded aggregate or read-model source.";
                return false;
            }
        }

        if (!model.ById.TryGetValue(reads[0], out var source))
        {
            error = $"Query '{record.Id}' reads '{reads[0]}', which the model does not hold.";
            return false;
        }

        if (!Identifiers.TrySplit(source.Id, out _, out var sourceHome, out var sourceName) || sourceName.Length == 0)
        {
            error = $"Query '{record.Id}' source '{source.Id}' has no readable name.";
            return false;
        }

        var sourceModule = source.Module ?? (sourceHome is { Length: > 0 } ? sourceHome : module);
        var sourceModuleNamespace = SyncNaming.ResolveModule(target.Namespace, sourceModule);
        var sourcePascal = SyncNaming.ModulePascal(sourceName);
        List<SourceMember> members;
        string sourceType;
        string sourceNamespace;
        string expectedIdentityId;
        Record keyedAggregate;
        var isReadModel = source.Type == RecordTypes.ReadModel;

        if (source.Type == RecordTypes.Aggregate)
        {
            var sourceModuleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, sourceModule);
            var sourceDomainFolder = SyncPlan.ResolveCaseInsensitivePath(sourceModuleFolder, "Domain", Naming.PluralPascal(sourceName));
            members = MembersOfAggregate(source, sourcePascal, sourceDomainFolder);
            sourceType = sourcePascal;
            sourceNamespace = sourceModuleNamespace + ".Domain." + Naming.PluralPascal(sourceName);
            expectedIdentityId = source.Id;
            keyedAggregate = source;
        }
        else if (isReadModel)
        {
            var (readModelMembers, keyedById, tupleKeyed) = MembersOfReadModel(source);

            if (tupleKeyed || keyedById is null)
            {
                error = $"Query '{record.Id}' reads read model '{source.Id}', which is not keyed by one aggregate identity.";
                return false;
            }

            if (!model.ById.TryGetValue(keyedById, out var keyed))
            {
                error = $"Query '{record.Id}' read model '{source.Id}' is keyed by '{keyedById}', which the model does not hold.";
                return false;
            }

            members = readModelMembers;
            sourceType = sourcePascal;
            sourceNamespace = SyncPlan.ReadModelHomeOf(model, target, sourceModule, sourceName).Namespace;
            expectedIdentityId = keyedById;
            keyedAggregate = keyed;
        }
        else
        {
            error = $"Query '{record.Id}' reads '{source.Id}', a {source.Type} source; query-handlers supports one aggregate or read-model source.";
            return false;
        }

        var identityMember = members.First(member => member.IsIdentity);
        var groupClassification = SyncPlan.EntryText(group, RecordFields.Classification);
        var access = ObjectOf(record.Raw, RecordFields.Access);
        var accessTenant = access is { } accessNode ? SyncPlan.EntryText(accessNode, RecordFields.Tenant) : "";
        var inputs = InputInfosOf(record);
        var tenantTerm = TenantTermNameOf(model.Config.TenancyTenantTerm);
        var tenantInput = FindTenantInput(inputs, tenantTerm);
        var limitInput = shape == "list-paged"
            ? inputs.FirstOrDefault(input => input.Property is "Limit" or "PageSize" && input.Type == "integer")
            : null;
        var cursorInput = shape == "list-paged"
            ? inputs.FirstOrDefault(input => input.Property is "Cursor" or "After" && input.Type == "text")
            : null;
        var offsetInput = shape == "list-paged"
            ? inputs.FirstOrDefault(input => input.Property is "Offset" or "Skip" or "Page" && input.Type == "integer")
            : null;
        var pagingInputs = new HashSet<InputInfo>(
            new[] { limitInput, cursorInput, offsetInput }.Where(input => input is not null).Select(input => input!));

        var hasTenantScopedParentIdentifyingInput = inputs.Any(input =>
            input.Type == "id"
            && input.Identifies is { Length: > 0 } identifies
            && model.ById.TryGetValue(identifies, out var identifiedAggregate)
            && identifiedAggregate.Type == RecordTypes.Aggregate
            && string.Equals(
                LiteSpec.Cli.Model.Checks.Behavior.ErasureParticipantChecks.DataScopeOf(identifiedAggregate),
                "tenant",
                StringComparison.Ordinal));

        if (IsEfCore(dialect)
            && accessTenant is "own" or "cross"
            && tenantInput is null
            && !hasTenantScopedParentIdentifyingInput)
        {
            error = $"Query '{record.Id}' declares access tenant '{accessTenant}' on an EF Core dialect but names no tenant filter input; query-handlers refuses to guess a tenant column.";
            return false;
        }

        InputInfo? identifyingInput = null;
        SourceMember keyMember = identityMember;

        if (shape == "read-by-id")
        {
            var identifying = inputs
                .Where(input => input.Type == "id"
                    && !ReferenceEquals(input, tenantInput)
                    && !pagingInputs.Contains(input)
                    && string.Equals(input.Identifies, expectedIdentityId, StringComparison.Ordinal))
                .ToList();

            if (identifying.Count == 0
                && tenantInput is not null
                && tenantInput.Type == "id"
                && !pagingInputs.Contains(tenantInput)
                && string.Equals(tenantInput.Identifies, expectedIdentityId, StringComparison.Ordinal))
            {
                identifying = [tenantInput];
            }

            if (identifying.Count == 0)
            {
                var keyCandidates = inputs
                    .Where(input => input.Type is not ("list" or "object" or "file")
                        && !ReferenceEquals(input, tenantInput)
                        && !pagingInputs.Contains(input))
                    .Select(input => new { Input = input, Member = MemberNamed(members, input.Name) })
                    .Where(candidate => candidate.Member is not null)
                    .ToList();

                if (keyCandidates.Count == 1)
                {
                    identifying = [keyCandidates[0].Input];
                    keyMember = keyCandidates[0].Member!;
                }
            }

            if (identifying.Count == 0)
            {
                var declaredQueryProperties = DeclaredQueryPropertiesOf(model, target, module, record, messageName);
                if (declaredQueryProperties.Count > 0)
                {
                    var derivedIdentifying = InputInfosOf(record, declaredQueryProperties)
                        .Where(input => SyncPlan.EntryText(input.Node, RecordFields.Origin) == "derived"
                            && input.Type == "id"
                            && string.Equals(input.Identifies, expectedIdentityId, StringComparison.Ordinal))
                        .ToList();
                    if (derivedIdentifying.Count == 1)
                    {
                        identifying = derivedIdentifying;
                    }
                }
            }

            if (identifying.Count != 1)
            {
                isWarning = true;
                error = $"Query '{record.Id}' declares {identifying.Count} identifying inputs for '{expectedIdentityId}'; ReadById requires exactly one.";
                return false;
            }

            identifyingInput = identifying[0];
            if (!string.Equals(identifyingInput.Identifies, expectedIdentityId, StringComparison.Ordinal))
            {
                identityMember = keyMember;
            }
        }

        var filters = new List<FilterMap>();

        foreach (var input in inputs)
        {
            var isTenant = ReferenceEquals(input, tenantInput);

            if (ReferenceEquals(input, identifyingInput) || (!isTenant && pagingInputs.Contains(input)))
            {
                continue;
            }

            var inputOrigin = SyncPlan.EntryText(input.Node, RecordFields.Origin);
            var inputRole = SyncPlan.EntryText(input.Node, RecordFields.Role);

            if (inputOrigin is "claim" or "verified-claim"
                && inputRole is "actor" or "scope"
                && MemberNamed(members, input.Name) is null)
            {
                continue;
            }

            if (!TryMapFilter(record, input, members, isTenant, out var filter, out var filterError))
            {
                error = filterError;
                return false;
            }

            filters.Add(filter);
        }

        List<OutputFieldMap> outputs;
        string? rowTypeName = null;
        string? listFieldProperty = null;
        string? flattenCollectionProperty = null;
        IReadOnlyList<SourceMember>? flattenChildMembers = null;

        if (shape == "read-by-id")
        {
            outputs = [];
            var seenFieldNames = new HashSet<string>(StringComparer.Ordinal);

            foreach (var candidateGroup in groups)
            {
                var candidateClassification = SyncPlan.EntryText(candidateGroup, RecordFields.Classification);

                if (!TryMapOutputs(record, FieldNodesOf(candidateGroup), members, isReadModel, candidateClassification, resultName, null, out var groupOutputs, out error))
                {
                    return false;
                }

                foreach (var groupOutput in groupOutputs)
                {
                    if (!seenFieldNames.Add(groupOutput.FieldName))
                    {
                        error = $"Query '{record.Id}' field '{groupOutput.FieldName}' is declared in more than one include group; each result field reads from one include group.";
                        return false;
                    }

                    outputs.Add(groupOutput);
                }
            }
        }
        else
        {
            var listFields = allGroupFields
                .Where(field => SyncPlan.EntryText(field, RecordFields.Type) == "list")
                .ToList();

            if (listFields.Count != 1)
            {
                error = $"Query '{record.Id}' ListPaged output group must hold exactly one row-list field.";
                return false;
            }

            var listField = listFields[0];
            var listFieldName = SyncPlan.EntryText(listField, RecordFields.Name);
            var rowFields = RowFieldNodesOf(listField);

            if (rowFields is null || rowFields.Count == 0)
            {
                error = $"Query '{record.Id}' row-list field '{listFieldName}' carries no multi-field rows; query-handlers supports row lists only.";
                return false;
            }

            listFieldProperty = ScaffoldNaming.PropertyName(listFieldName);
            rowTypeName = resultName
                + ScaffoldNaming.PropertyName(ScaffoldNaming.Singular(listFieldName))
                + "Row";

            var collections = members
                .Where(member => member.IsCollection && member.ChildMembers is { Count: > 0 })
                .ToList();
            var flattenCandidates = collections
                .Where(collection => rowFields.Any(field =>
                {
                    var fieldName = SyncPlan.EntryText(field, RecordFields.Name);
                    return MemberNamed(collection.ChildMembers!, fieldName) is not null
                        && MemberNamed(members, fieldName) is null;
                }))
                .ToList();

            if (flattenCandidates.Count > 1)
            {
                error = $"Query '{record.Id}' row fields draw children from the {string.Join(", ", flattenCandidates.Select(candidate => $"'{candidate.Property}'"))} collections; query-handlers flattening supports one child collection.";
                return false;
            }

            if (flattenCandidates.Count == 1)
            {
                flattenCollectionProperty = flattenCandidates[0].Property;
                flattenChildMembers = flattenCandidates[0].ChildMembers;
            }

            if (!TryMapOutputs(record, rowFields, members, isReadModel, groupClassification, rowTypeName, flattenChildMembers, out outputs, out error))
            {
                return false;
            }
        }

        var defaultLimit = 0;
        var maxLimit = 0;
        SourceMember? orderMember = null;
        var orderDescending = false;
        var pagingStyle = "offset";

        if (shape == "list-paged")
        {
            var pagingNode = paging!.Value;

            if (!TryIntOf(pagingNode, RecordFields.DefaultLimit, out defaultLimit)
                || !TryIntOf(pagingNode, RecordFields.MaxLimit, out maxLimit))
            {
                error = $"Query '{record.Id}' paging states no integer defaultLimit and maxLimit.";
                return false;
            }

            if (defaultLimit < 1 || defaultLimit > maxLimit)
            {
                error = $"Query '{record.Id}' paging limits defaultLimit {defaultLimit} and maxLimit {maxLimit} break 1 <= defaultLimit <= maxLimit.";
                return false;
            }

            var orderText = SyncPlan.EntryText(pagingNode, RecordFields.Order);
            orderMember = OrderMemberOf(members, orderText, out orderDescending);

            if (orderMember is null)
            {
                error = $"Query '{record.Id}' paging order '{orderText}' names no member of source '{source.Id}'.";
                return false;
            }

            if (!IsOrderableType(orderMember.CSharpType))
            {
                error = $"Query '{record.Id}' paging order member '{orderMember.Property}' of type '{orderMember.CSharpType}' cannot order rows.";
                return false;
            }

            pagingStyle = ResolvePagingStyle(pagingNode);
        }

        string? notFoundException = null;
        string? notFoundNamespace = null;

        if (shape == "read-by-id")
        {
            Identifiers.TrySplit(keyedAggregate.Id, out _, out _, out var aggregateName);
            var aggregateModule = keyedAggregate.Module ?? module;
            var fallbackNamespace = SyncNaming.ResolveModule(target.Namespace, aggregateModule)
                + ".Domain." + Naming.PluralPascal(aggregateName) + ".Exceptions";
            notFoundException = NotFoundExceptionOf(model, keyedAggregate, aggregateName);
            notFoundNamespace = fallbackNamespace;
        }

        var indexedProperties = new HashSet<string>(
            SyncPlan.IndexesOf(source).SelectMany(index => index.Fields).Select(field => SyncNaming.SanitizeConstName(field)),
            StringComparer.Ordinal);
        indexedProperties.Add(identityMember.Property);

        // A hybrid aggregate maps only Id, State, the tenant property and indexed fields
        // to columns; every other property lives in the payload, so an EF Core filter or
        // paging order on one would query a column that does not exist. Refuse loudly
        // instead of emitting that query. Read models map every field, so they never refuse.
        if (IsEfCore(dialect) && !isReadModel)
        {
            var declaredIndexedProperties = new HashSet<string>(
                SyncPlan.IndexesOf(source).SelectMany(index => index.Fields).Select(field => SyncNaming.SanitizeConstName(field)),
                StringComparer.Ordinal);
            var sourceIdentityProperty = members.First(member => member.IsIdentity).Property;
            var tenantProperty = filters.FirstOrDefault(filter => filter.IsTenant)?.MemberProperty
                ?? (tenantInput is null ? null : MemberNamed(members, tenantInput.Name)?.Property)
                ?? members.FirstOrDefault(member =>
                    string.Equals(member.Property, "TenantId", StringComparison.Ordinal)
                    || string.Equals(member.Property, "Tenant", StringComparison.Ordinal)
                    || (tenantTerm.Length > 0
                        && (string.Equals(member.Property, tenantTerm + "Id", StringComparison.Ordinal)
                            || string.Equals(member.Property, tenantTerm, StringComparison.Ordinal))))?.Property;

            bool IsMappedColumn(string property) =>
                string.Equals(property, sourceIdentityProperty, StringComparison.Ordinal)
                || declaredIndexedProperties.Contains(property)
                || members.Any(member => member.IsState && string.Equals(member.Property, property, StringComparison.Ordinal))
                || (tenantProperty is not null && string.Equals(property, tenantProperty, StringComparison.Ordinal));

            string UnindexedRefusal(SourceMember member, string role) =>
                $"Query '{record.Id}' {role} unindexed field '{member.Name}' ('{member.Property}') of aggregate '{source.Id}'; EF Core maps only Id, State, the tenant property and indexed fields to columns and carries every other property in the payload, so generation is refused. Add an index on '{member.Name}' to aggregate '{source.Id}' or read through a read model.";

            foreach (var filter in filters)
            {
                if (!IsMappedColumn(filter.MemberProperty))
                {
                    error = UnindexedRefusal(
                        members.First(member => string.Equals(member.Property, filter.MemberProperty, StringComparison.Ordinal)),
                        "filters on");
                    return false;
                }
            }

            if (shape == "read-by-id" && !IsMappedColumn(identityMember.Property))
            {
                error = UnindexedRefusal(identityMember, "reads by");
                return false;
            }

            if (orderMember is not null && !IsMappedColumn(orderMember.Property))
            {
                error = UnindexedRefusal(orderMember, "orders by");
                return false;
            }
        }

        var usedFields = new List<DomainEventsRenderer.DomainEventField>();
        var usedSeen = new HashSet<string>(StringComparer.Ordinal);

        void AddUsedField(SourceMember member)
        {
            if (usedSeen.Add(member.Property + "|" + member.CSharpType))
            {
                usedFields.Add(new DomainEventsRenderer.DomainEventField(member.Name, member.CSharpType, member.Identifies));
            }
        }

        var outputStack = new Stack<(IReadOnlyList<SourceMember> Members, OutputFieldMap Output)>();

        foreach (var output in outputs)
        {
            var outputMembers = output.AccessRoot == "child" && flattenChildMembers is not null
                ? flattenChildMembers
                : members;
            outputStack.Push((outputMembers, output));
        }

        while (outputStack.Count > 0)
        {
            var (candidateMembers, candidateOutput) = outputStack.Pop();
            var candidateMember = candidateMembers.FirstOrDefault(member => string.Equals(member.Property, candidateOutput.MemberProperty, StringComparison.Ordinal));

            if (candidateMember is null)
            {
                continue;
            }

            AddUsedField(candidateMember);

            if (candidateOutput.Children is { } candidateChildren && candidateMember.ChildMembers is { } candidateChildMembers)
            {
                foreach (var candidateChild in candidateChildren)
                {
                    outputStack.Push((candidateChildMembers, candidateChild));
                }
            }
        }

        foreach (var filter in filters)
        {
            var filterMember = members.FirstOrDefault(member => string.Equals(member.Property, filter.MemberProperty, StringComparison.Ordinal));

            if (filterMember is not null)
            {
                AddUsedField(filterMember);
            }
        }

        AddUsedField(identityMember);
        var extraUsings = SyncPlan.FieldUsingsOf(usedFields, moduleNamespace, model, target);

        if (filters.Any(filter => filter.FromCodeType is { Length: > 0 }))
        {
            Identifiers.TrySplit(keyedAggregate.Id, out _, out _, out var keyedAggregateName);
            var keyedModule = keyedAggregate.Module ?? module;
            var valuesNamespace = SyncNaming.ResolveModule(target.Namespace, keyedModule)
                + ".Domain." + Naming.PluralPascal(keyedAggregateName) + ".Values";

            if (!extraUsings.Contains(valuesNamespace, StringComparer.Ordinal))
            {
                extraUsings.Add(valuesNamespace);
            }
        }

        if (IsMarten(dialect) && filters.Any(filter => filter.IsState))
        {
            var root = appNamespace.Split('.')[0];
            var documentSqlNamespace = PlatformTypeLocator.ResolveNamespace(
                model,
                "DocumentSql",
                $"{root}.Platform.Persistence.Marten");

            if (!extraUsings.Contains(documentSqlNamespace, StringComparer.Ordinal))
            {
                extraUsings.Add(documentSqlNamespace);
            }
        }

        string? recordStyle = null;
        var useReadQuery = false;
        var useLoadFirstOrDefault = false;
        var useLoadList = false;
        string? readContextNamespace = null;
        IReadOnlyList<string>? readHelperUsings = null;

        if (IsEfCore(dialect))
        {
            var root = appNamespace.Split('.')[0];
            var (rcNs, queryMethod, hasLoadFirst, hasLoadList, helperUsings) = PlatformTypeLocator.InspectReadDbContext(
                model,
                root + ".Platform.Persistence");
            readContextNamespace = rcNs;
            useReadQuery = queryMethod;
            useLoadFirstOrDefault = queryMethod && hasLoadFirst;
            useLoadList = queryMethod && hasLoadList;
            readHelperUsings = queryMethod ? helperUsings : null;
        }

        spec = new QueryHandlerSpec(
            record.Id,
            record.Field(RecordFields.Summary) ?? record.Title,
            module,
            messageName,
            resultName,
            handlerName,
            appNamespace,
            inputsNamespace,
            outputsNamespace,
            shape,
            dialect,
            sourceType,
            sourceNamespace,
            notFoundException,
            notFoundNamespace,
            identityMember,
            identifyingInput?.Property,
            outputs,
            rowTypeName,
            filters,
            indexedProperties,
            orderMember,
            orderDescending,
            defaultLimit,
            maxLimit,
            limitInput?.Property,
            limitInput?.Required ?? false,
            cursorInput?.Property,
            offsetInput?.Property,
            offsetInput?.Required ?? false,
            pagingStyle,
            SyncNaming.ModulePascal(module),
            extraUsings,
            recordStyle,
            listFieldProperty,
            useReadQuery,
            useLoadFirstOrDefault,
            useLoadList,
            readContextNamespace,
            readHelperUsings,
            flattenCollectionProperty,
            CustomHandler: customHandler);
        return true;
    }

    /// <summary>Whether a configured type name is one identifier or a dotted chain of identifiers.</summary>
    /// <param name="typeName">The configured type name as written.</param>
    /// <returns>True when every dotted segment is an identifier; otherwise false.</returns>
    private static bool IsQualifiedTypeName(string typeName) =>
        typeName.Length > 0
        && typeName.Split('.').All(segment =>
            segment.Length > 0
            && (char.IsLetter(segment[0]) || segment[0] == '_')
            && segment.All(character => char.IsLetterOrDigit(character) || character == '_'));

    /// <summary>Extracts the PascalCase tenant term name from a configured <c>tenancy.tenant</c> identifier, or an empty string when none is configured.</summary>
    /// <param name="tenancyTenantTerm">The configured <c>tenancy.tenant</c> term id or name.</param>
    /// <returns>The PascalCase term name, or empty.</returns>
    private static string TenantTermNameOf(string tenancyTenantTerm)
    {
        if (string.IsNullOrWhiteSpace(tenancyTenantTerm))
        {
            return "";
        }

        if (Identifiers.TrySplit(tenancyTenantTerm, out _, out _, out var termName) && termName.Length > 0)
        {
            return Naming.Pascal(termName);
        }

        return Naming.Pascal(tenancyTenantTerm.Trim());
    }

    /// <summary>Finds the scalar tenant filter input matching either the configured <c>tenancy.tenant</c> term or <c>Tenant</c>, preferring exact <c>{Term}Id</c>/<c>{Term}</c> and <c>id</c> inputs.</summary>
    /// <param name="inputs">The caller inputs of the query.</param>
    /// <param name="tenantTerm">The PascalCase configured tenant term name, or empty.</param>
    /// <returns>The matched tenant input, or null.</returns>
    private static InputInfo? FindTenantInput(IReadOnlyList<InputInfo> inputs, string tenantTerm)
    {
        var scalarInputs = inputs
            .Where(input => input.Type is not ("list" or "object" or "file"))
            .ToList();

        bool IsExactTenantName(InputInfo input) =>
            string.Equals(input.Property, "TenantId", StringComparison.Ordinal)
            || string.Equals(input.Property, "Tenant", StringComparison.Ordinal)
            || (tenantTerm.Length > 0
                && (string.Equals(input.Property, tenantTerm + "Id", StringComparison.Ordinal)
                    || string.Equals(input.Property, tenantTerm, StringComparison.Ordinal)));

        bool ContainsTenantName(InputInfo input) =>
            input.Property.Contains("Tenant", StringComparison.Ordinal)
            || (tenantTerm.Length > 0 && input.Property.Contains(tenantTerm, StringComparison.Ordinal));

        return scalarInputs.FirstOrDefault(input => input.Type == "id" && IsExactTenantName(input))
            ?? scalarInputs.FirstOrDefault(IsExactTenantName)
            ?? scalarInputs.FirstOrDefault(input => input.Type == "id" && ContainsTenantName(input))
            ?? scalarInputs.FirstOrDefault(ContainsTenantName);
    }

    /// <summary>One declared query input with its resolved message property name.</summary>
    /// <param name="Node">The input entry object as written.</param>
    /// <param name="Name">The input name as written.</param>
    /// <param name="Property">The PascalCase message property name of the input.</param>
    /// <param name="Type">The declared input type.</param>
    /// <param name="Identifies">The record the input identifies, or null.</param>
    /// <param name="Required">Whether the record marks the input required.</param>
    private sealed record InputInfo(
        JsonElement Node,
        string Name,
        string Property,
        string Type,
        string? Identifies,
        bool Required);

    /// <summary>The folder inspection outcome: generation suppressed, a custom handler companion present, or a parser present.</summary>
    /// <param name="Suppressed">Whether a hand-written handler already stands in the use-case subtree.</param>
    /// <param name="HasCustomExecute">Whether a partial companion defines <c>ExecuteAsync</c> with a body.</param>
    /// <param name="HasHardSuppressor">Whether a hand-written handler suppresses generation even when <c>customHandler: true</c> is set.</param>
    /// <param name="HasParser">Whether any hand-written type implements IParsedMessage.</param>
    /// <param name="SuppressorPath">The absolute path of the first hand-written file suppressing generation, or null when none does.</param>
    /// <param name="SuppressorTrigger">The suppression trigger of that file, or null when none suppresses.</param>
    /// <param name="ParserParsedType">The parsed query type produced by the parser, or null when no parser exists.</param>
    /// <param name="ParserNamespace">The namespace declaring the parsed query type, or null.</param>
    /// <param name="PreservationReason">The reason a hand-written handler must be preserved during adoption, or null.</param>
    /// <param name="PreservesNonContextReason">The reason a non-context query handler must be preserved during adoption, or null.</param>
    private sealed record Inspection(
        bool Suppressed,
        bool HasCustomExecute,
        bool HasHardSuppressor,
        bool HasParser,
        string? SuppressorPath = null,
        string? SuppressorTrigger = null,
        string? ParserParsedType = null,
        string? ParserNamespace = null,
        string? PreservationReason = null,
        string? PreservesNonContextReason = null);

    /// <summary>The caller inputs of one query record, in record order: derived inputs left out unless declared on the on-disk query message record.</summary>
    /// <param name="record">The query use-case record.</param>
    /// <param name="declaredQueryProperties">Optional PascalCase properties declared on the C# query message type.</param>
    /// <returns>The input facts with resolved property names.</returns>
    private static List<InputInfo> InputInfosOf(Record record, HashSet<string>? declaredQueryProperties = null)
    {
        var list = new List<InputInfo>();
        foreach (var node in record.Objects(RecordFields.Inputs))
        {
            var rawName = SyncPlan.EntryText(node, RecordFields.Name);
            if (!SyncPlan.IsTopLevelFieldName(rawName))
            {
                continue;
            }

            var prop = ScaffoldNaming.PropertyName(rawName);
            var type = SyncPlan.EntryText(node, RecordFields.Type);
            var origin = SyncPlan.EntryText(node, RecordFields.Origin);

            if (string.Equals(origin, "derived", StringComparison.Ordinal))
            {
                if (declaredQueryProperties is null)
                {
                    continue;
                }

                if (declaredQueryProperties.Contains(prop))
                {
                    // Keep exact property name declared on the query record.
                }
                else if (type == "id" && declaredQueryProperties.Contains(prop + "Id"))
                {
                    prop += "Id";
                }
                else
                {
                    continue;
                }
            }

            list.Add(new InputInfo(
                node,
                rawName,
                prop,
                type,
                SyncPlan.EntryText(node, RecordFields.Identifies) is { Length: > 0 } identifies ? identifies : null,
                SyncPlan.EntryFlag(node, RecordFields.Required)));
        }

        return list;
    }

    /// <summary>Reads the PascalCase property and primary-constructor parameter names declared on the C# query message type when present on disk.</summary>
    /// <param name="model">The loaded project model.</param>
    /// <param name="target">The sync target.</param>
    /// <param name="module">The kebab-case module name.</param>
    /// <param name="record">The query use-case record.</param>
    /// <param name="messageName">The query message type name.</param>
    /// <returns>The declared PascalCase property names.</returns>
    private static HashSet<string> DeclaredQueryPropertiesOf(ProjectModel model, SyncTarget target, string module, Record record, string messageName)
    {
        var props = new HashSet<string>(StringComparer.Ordinal);
        if (!Identifiers.TrySplit(record.Id, out _, out _, out var useCaseName) || useCaseName.Length == 0)
        {
            return props;
        }

        var stem = Naming.Pascal(useCaseName);
        var aggregate = UseCaseQueries.AggregateOf(model, record);
        var layerSegment = aggregate is not null
            && Identifiers.TrySplit(aggregate.Id, out _, out _, out var aggName)
            && aggName.Length > 0
                ? Naming.PluralPascal(aggName)
                : "Module";
        var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
        var contractsFolder = SyncPlan.ResolveContractsFolder(moduleFolder);
        var useCaseFolder = SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Application", "UseCases", layerSegment, stem);
        string[] folders =
        [
            Path.Combine(useCaseFolder, "Inputs"),
            SyncPlan.ResolveCaseInsensitivePath(contractsFolder, layerSegment, stem, "Inputs"),
            SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Contracts", layerSegment, stem, "Inputs"),
        ];

        foreach (var folder in folders.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            foreach (var entry in QueryCSharpEntriesOf(folder, includeGenerated: true))
            {
                if (SyncPlan.IsDeletedPath(entry.FilePath))
                {
                    continue;
                }

                foreach (var declaration in entry.Root.DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    if (declaration.Parent is TypeDeclarationSyntax
                        || !string.Equals(declaration.Identifier.ValueText, messageName, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (declaration.ParameterList is not null)
                    {
                        foreach (var p in declaration.ParameterList.Parameters)
                        {
                            props.Add(Naming.Pascal(p.Identifier.ValueText));
                        }
                    }

                    foreach (var p in declaration.Members.OfType<PropertyDeclarationSyntax>())
                    {
                        if (p.ExplicitInterfaceSpecifier is null)
                        {
                            props.Add(p.Identifier.ValueText);
                        }
                    }
                }
            }
        }

        return props;
    }

    /// <summary>The object value of one field of a record, or null when the field is absent or holds no object.</summary>
    /// <param name="raw">The record raw fields.</param>
    /// <param name="name">The field name to read.</param>
    /// <returns>The object value, or null.</returns>
    private static JsonElement? ObjectOf(JsonElement raw, string name) =>
        raw.ValueKind == JsonValueKind.Object
        && raw.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Object
            ? value
            : null;

    /// <summary>Reads one integer member of a paging object.</summary>
    /// <param name="node">The paging object.</param>
    /// <param name="name">The member name.</param>
    /// <param name="value">The integer value when the member holds one.</param>
    /// <returns>True when the member holds an integer; otherwise false.</returns>
    private static bool TryIntOf(JsonElement node, string name, out int value)
    {
        value = 0;
        return node.ValueKind == JsonValueKind.Object
            && node.TryGetProperty(name, out var member)
            && member.TryGetInt32(out value);
    }

    /// <summary>The include group objects of one query record, in declaration order.</summary>
    /// <param name="record">The query use-case record.</param>
    /// <returns>The group objects, or none when the record declares no include groups.</returns>
    private static List<JsonElement> IncludeGroupsOf(Record record)
    {
        var groups = new List<JsonElement>();
        var outputs = ObjectOf(record.Raw, RecordFields.Outputs);

        if (outputs is { } outputsNode
            && outputsNode.TryGetProperty(RecordFields.Include, out var include)
            && include.ValueKind == JsonValueKind.Object)
        {
            foreach (var group in include.EnumerateObject())
            {
                if (group.Value.ValueKind == JsonValueKind.Object)
                {
                    groups.Add(group.Value);
                }
            }
        }

        return groups;
    }

    /// <summary>The field entry objects of one output group, in declaration order.</summary>
    /// <param name="group">The output group object.</param>
    /// <returns>The field entry objects, or none when the group declares no fields array.</returns>
    private static List<JsonElement> FieldNodesOf(JsonElement group) =>
        group.TryGetProperty(RecordFields.Fields, out var fields) && fields.ValueKind == JsonValueKind.Array
            ? fields.EnumerateArray()
                .Where(entry => entry.ValueKind == JsonValueKind.Object
                    && SyncPlan.IsTopLevelFieldName(SyncPlan.EntryText(entry, RecordFields.Name)))
                .ToList()
            : [];

    /// <summary>The row field entry objects of one row-list output field, or null when the field carries no row fields.</summary>
    /// <param name="listField">The list output field object.</param>
    /// <returns>The row field entry objects, or null for a scalar list.</returns>
    private static List<JsonElement>? RowFieldNodesOf(JsonElement listField)
    {
        if (!listField.TryGetProperty(RecordFields.Items, out var items)
            || items.ValueKind != JsonValueKind.Object
            || !items.TryGetProperty(RecordFields.Fields, out var fields)
            || fields.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        return fields.EnumerateArray()
            .Where(entry => entry.ValueKind == JsonValueKind.Object
                && SyncPlan.IsTopLevelFieldName(SyncPlan.EntryText(entry, RecordFields.Name)))
            .ToList();
    }

    /// <summary>The source member a written field name maps to: by exact kebab name, else by the singular of either side.</summary>
    /// <param name="members">The source members.</param>
    /// <param name="fieldName">The field or input name as written.</param>
    /// <returns>The mapped member, or null when no member answers the name.</returns>
    private static SourceMember? MemberNamed(IReadOnlyList<SourceMember> members, string fieldName)
    {
        var kebab = Naming.Kebab(fieldName);
        var singular = SyncNaming.Singular(kebab);

        return members.FirstOrDefault(member => string.Equals(member.Name, kebab, StringComparison.Ordinal))
            ?? members.FirstOrDefault(member =>
                string.Equals(member.Name, singular, StringComparison.Ordinal)
                || string.Equals(SyncNaming.Singular(member.Name), kebab, StringComparison.Ordinal));
    }

    /// <summary>The scalar C# type of one list input item, or null when the list carries multi-field rows.</summary>
    /// <param name="node">The list input entry object.</param>
    /// <returns>The item scalar type text, or null.</returns>
    private static string? ItemScalarTypeOf(JsonElement node)
    {
        if (!node.TryGetProperty(RecordFields.Items, out var items) || items.ValueKind != JsonValueKind.Object)
        {
            return "string";
        }

        if (items.TryGetProperty(RecordFields.Fields, out var fields) && fields.ValueKind == JsonValueKind.Array)
        {
            return null;
        }

        return DomainEventsRenderer.FieldTypeOf(items);
    }

    /// <summary>The members of one aggregate source: its identity first, then its data and part fields in record order with unique property names, then its state hierarchy when it declares states.</summary>
    /// <param name="record">The aggregate record.</param>
    /// <param name="pascal">The PascalCase aggregate type name.</param>
    /// <param name="domainFolder">The Domain folder containing the aggregate C# declaration, or null.</param>
    /// <returns>The source members in mapping order.</returns>
    private static List<SourceMember> MembersOfAggregate(Record record, string pascal, string? domainFolder = null)
    {
        var hasStates = record.Objects(RecordFields.States).Any(entry => SyncPlan.EntryText(entry, RecordFields.Name).Length > 0);
        var csharpTypes = DeclaredDomainPropertyTypes(pascal, domainFolder);
        var members = new List<SourceMember>
        {
            new("id", "Id", pascal + "Id", record.Id, null, IsIdentity: true),
        };
        var taken = new HashSet<string>(StringComparer.Ordinal) { "Id" };

        foreach (var node in record.Objects(RecordFields.Data).Concat(record.Objects(RecordFields.Parts)))
        {
            var member = MemberOfNode(node, typeAbsentUsesPropertyName: true);

            if (member.Name.Length == 0 || !taken.Add(member.Property))
            {
                continue;
            }

            if (hasStates && string.Equals(member.Property, "State", StringComparison.Ordinal))
            {
                members.Add(new SourceMember("state", "State", pascal + "State", null, null, IsState: true));
                continue;
            }

            if (SyncPlan.EntryText(node, RecordFields.Type).Length == 0
                && csharpTypes.TryGetValue(member.Property, out var declaredCSharpType)
                && declaredCSharpType.Length > 0)
            {
                member = member with { CSharpType = declaredCSharpType };
            }

            members.Add(member);
        }

        if (hasStates && taken.Add("State"))
        {
            members.Add(new SourceMember("state", "State", pascal + "State", null, null, IsState: true));
        }

        return members;
    }

    /// <summary>Reads the declared C# property types of one Domain aggregate type when its folder exists on disk.</summary>
    /// <param name="pascal">The PascalCase aggregate type name.</param>
    /// <param name="domainFolder">The Domain folder containing the aggregate C# declaration, or null.</param>
    /// <returns>The normalized C# property type text keyed by property name.</returns>
    private static Dictionary<string, string> DeclaredDomainPropertyTypes(string pascal, string? domainFolder)
    {
        var types = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(domainFolder) || !Directory.Exists(domainFolder))
        {
            return types;
        }

        foreach (var entry in QueryFolderEntriesOf(domainFolder, includeGenerated: true, sorted: false, stopOnFailure: true))
        {
            var root = entry.Root;
            foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (!string.Equals(declaration.Identifier.ValueText, pascal, StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (var prop in declaration.Members.OfType<PropertyDeclarationSyntax>())
                {
                    var propType = prop.Type.ToString().Trim().TrimEnd('?');
                    var dot = propType.LastIndexOf('.');
                    types.TryAdd(prop.Identifier.ValueText, dot >= 0 ? propType[(dot + 1)..] : propType);
                }
            }
        }

        return types;
    }

    /// <summary>The members of one read-model source: its declared fields in record order, with the keyed aggregate identity marked or synthesized as <c>Id</c> first.</summary>
    /// <param name="record">The read-model record.</param>
    /// <returns>The source members, the keyed-by aggregate identifier, and whether the model is tuple-keyed.</returns>
    private static (List<SourceMember> Members, string? KeyedById, bool TupleKeyed) MembersOfReadModel(Record record)
    {
        var members = new List<SourceMember>();

        foreach (var node in record.Objects(RecordFields.Fields))
        {
            var member = MemberOfNode(node, typeAbsentUsesPropertyName: false);

            if (member.Name.Length == 0)
            {
                continue;
            }

            members.Add(member);
        }

        var keyedBy = record.Field(RecordFields.KeyedBy)?.Trim() ?? "";

        if (keyedBy.Length > 2 && keyedBy.StartsWith('(') && keyedBy.EndsWith(')'))
        {
            return (members, null, true);
        }

        if (keyedBy.StartsWith("aggregate/", StringComparison.Ordinal)
            && Identifiers.TrySplit(keyedBy, out _, out _, out var aggregateName)
            && aggregateName.Length > 0)
        {
            var identityType = SyncNaming.ModulePascal(aggregateName) + "Id";
            var carriedAt = members.FindIndex(member =>
                string.Equals(member.CSharpType, identityType, StringComparison.Ordinal)
                || string.Equals(member.Property, "Id", StringComparison.Ordinal));

            if (carriedAt >= 0)
            {
                members[carriedAt] = members[carriedAt] with { IsIdentity = true };
            }
            else
            {
                members.Insert(0, new SourceMember("id", "Id", identityType, keyedBy, null, IsIdentity: true));
            }

            return (members, keyedBy, false);
        }

        return (members, null, false);
    }

    /// <summary>The source member one data, part or read-model field entry declares: its scalar type, the child members of an object or child-collection field, and its closed-set type when it declares choices under a record type.</summary>
    /// <param name="node">The field entry object as written.</param>
    /// <param name="typeAbsentUsesPropertyName">Whether a field with no stated type takes its property name as its type, as aggregate data and parts do.</param>
    /// <returns>The source member the entry declares.</returns>
    private static SourceMember MemberOfNode(JsonElement node, bool typeAbsentUsesPropertyName)
    {
        var name = SyncPlan.EntryText(node, RecordFields.Name);
        var property = SyncNaming.SanitizeConstName(name);
        var type = SyncPlan.EntryText(node, RecordFields.Type);
        var csharpType = type.Length > 0 || !typeAbsentUsesPropertyName
            ? DomainEventsRenderer.FieldTypeOf(node)
            : property;
        List<SourceMember>? children = null;
        var isCollection = false;

        if (type == "object")
        {
            children = ChildMembersOf(ChildFieldNodesOf(node), typeAbsentUsesPropertyName);
        }
        else if (type == "list" && RowFieldNodesOf(node) is { } rowFields)
        {
            children = ChildMembersOf(rowFields, typeAbsentUsesPropertyName);
            isCollection = children.Count > 0;
        }

        var declaresChoices = node.TryGetProperty(RecordFields.Choices, out var choices)
            && choices.ValueKind == JsonValueKind.Array
            && choices.GetArrayLength() > 0;
        var closedSetType = declaresChoices && !string.Equals(csharpType, "string", StringComparison.Ordinal)
            ? csharpType
            : null;

        return new SourceMember(
            Naming.Kebab(name),
            property,
            csharpType,
            SyncPlan.EntryText(node, RecordFields.Identifies) is { Length: > 0 } identifies ? identifies : null,
            SyncPlan.EntryText(node, RecordFields.Classification) is { Length: > 0 } classification ? classification : null,
            ChildMembers: children is { Count: > 0 } ? children : null,
            IsCollection: isCollection,
            ClosedSetType: closedSetType);
    }

    /// <summary>The child members of one object or row field list, in record order with unique property names.</summary>
    /// <param name="nodes">The child field entry objects as written.</param>
    /// <param name="typeAbsentUsesPropertyName">Whether a field with no stated type takes its property name as its type.</param>
    /// <returns>The child source members.</returns>
    private static List<SourceMember> ChildMembersOf(IReadOnlyList<JsonElement> nodes, bool typeAbsentUsesPropertyName)
    {
        var children = new List<SourceMember>();
        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var node in nodes)
        {
            var member = MemberOfNode(node, typeAbsentUsesPropertyName);

            if (member.Name.Length == 0 || !taken.Add(member.Property))
            {
                continue;
            }

            children.Add(member);
        }

        return children;
    }

    /// <summary>The field entry objects an object field node itself states under its <c>fields</c> array, in record order.</summary>
    /// <param name="node">The object field entry object.</param>
    /// <returns>The child field entry objects, or none when the node states no fields array.</returns>
    private static List<JsonElement> ChildFieldNodesOf(JsonElement node) =>
        node.TryGetProperty(RecordFields.Fields, out var fields) && fields.ValueKind == JsonValueKind.Array
            ? fields.EnumerateArray()
                .Where(entry => entry.ValueKind == JsonValueKind.Object
                    && SyncPlan.IsTopLevelFieldName(SyncPlan.EntryText(entry, RecordFields.Name)))
                .ToList()
            : [];

    /// <summary>Whether an output field node is required: required unless it marks itself optional, as output fields are always present.</summary>
    /// <param name="node">The output field entry object.</param>
    /// <returns>True when required; otherwise false.</returns>
    private static bool OutputRequiredOf(JsonElement node) =>
        !(node.TryGetProperty(RecordFields.Required, out var required) && required.ValueKind == JsonValueKind.False);

    /// <summary>Maps one filter input to its source member, refusing unmapped, object, file or row-list inputs and type or identity drift.</summary>
    /// <param name="record">The query use-case record.</param>
    /// <param name="input">The input fact to map.</param>
    /// <param name="members">The source members.</param>
    /// <param name="isTenant">Whether the input is the matched tenant filter input.</param>
    /// <param name="filter">The mapped filter when mapping succeeds.</param>
    /// <param name="error">The refusal message when mapping fails.</param>
    /// <returns>True when the input maps to a source member; otherwise false.</returns>
    private static bool TryMapFilter(
        Record record,
        InputInfo input,
        IReadOnlyList<SourceMember> members,
        bool isTenant,
        out FilterMap filter,
        out string? error)
    {
        filter = null!;
        error = null;

        if (input.Type is "object" or "file")
        {
            error = $"Query '{record.Id}' input '{input.Name}' is a {input.Type} input; query-handlers supports scalar and scalar-list filters only.";
            return false;
        }

        var member = MemberNamed(members, input.Name);

        if (member is null)
        {
            error = $"Query '{record.Id}' input '{input.Name}' maps to no member of its source.";
            return false;
        }

        var isList = input.Type == "list";
        var scalarType = isList ? ItemScalarTypeOf(input.Node) : DomainEventsRenderer.FieldTypeOf(input.Node);

        if (scalarType is null)
        {
            error = $"Query '{record.Id}' input '{input.Name}' is a row-list input; query-handlers supports scalar-list filters only.";
            return false;
        }

        if (!string.Equals(scalarType, member.CSharpType, StringComparison.Ordinal)
            && !(member.IsState && scalarType == "string")
            && !(member.ClosedSetType is not null && scalarType == "string"))
        {
            error = $"Query '{record.Id}' input '{input.Name}' of type '{scalarType}' does not match source member '{member.Property}' of type '{member.CSharpType}'.";
            return false;
        }

        if (input.Identifies is not null
            && member.Identifies is not null
            && !string.Equals(input.Identifies, member.Identifies, StringComparison.Ordinal))
        {
            error = $"Query '{record.Id}' input '{input.Name}' identifies '{input.Identifies}' but source member '{member.Property}' identifies '{member.Identifies}'.";
            return false;
        }

        filter = new FilterMap(
            input.Property,
            member.Property,
            scalarType,
            isList,
            input.Required,
            member.IsState,
            isTenant,
            member.ClosedSetType is not null && !member.IsState && scalarType == "string"
                ? member.ClosedSetType
                : null);
        return true;
    }

    /// <summary>Maps output field entries to source members: scalars by name and type, object fields to the child members of their object member, and list-of-rows fields to the child members of their collection member. In a flattened row a field naming a child member reads from the child, and any other field reads from the parent. Refuses file fields, unmapped fields, type and identity drift, duplicate fields, and read-model classification drift.</summary>
    /// <param name="record">The query use-case record.</param>
    /// <param name="fields">The output field entry objects, or the row field entries for ListPaged.</param>
    /// <param name="members">The source members.</param>
    /// <param name="isReadModel">Whether the source is a read model, so classification parity applies.</param>
    /// <param name="groupClassification">The classification the output group states.</param>
    /// <param name="ownerTypeName">The result or row record type the part names of nested fields are named under.</param>
    /// <param name="flattenChildMembers">The child members of the collection a flattened row reads its child fields from, or null for parent rows.</param>
    /// <param name="outputs">The mapped output fields when mapping succeeds.</param>
    /// <param name="error">The refusal message when mapping fails.</param>
    /// <returns>True when every field maps; otherwise false.</returns>
    private static bool TryMapOutputs(
        Record record,
        IReadOnlyList<JsonElement> fields,
        IReadOnlyList<SourceMember> members,
        bool isReadModel,
        string groupClassification,
        string ownerTypeName,
        IReadOnlyList<SourceMember>? flattenChildMembers,
        out List<OutputFieldMap> outputs,
        out string? error)
    {
        outputs = [];
        error = null;
        var takenPartNames = new HashSet<string>(StringComparer.Ordinal);
        var seenFieldNames = new HashSet<string>(StringComparer.Ordinal);

        foreach (var node in fields)
        {
            var name = SyncPlan.EntryText(node, RecordFields.Name);

            if (name.Length == 0)
            {
                continue;
            }

            if (!seenFieldNames.Add(name))
            {
                error = $"Query '{record.Id}' field '{name}' is declared more than once; each result field is declared once.";
                return false;
            }

            var type = SyncPlan.EntryText(node, RecordFields.Type);

            if (type == "file")
            {
                error = $"Query '{record.Id}' field '{name}' is a file field; only scalar, object and child-collection fields map to a source member here.";
                return false;
            }

            var identityRef = members.FirstOrDefault(candidate => candidate.IsIdentity);
            var childMember = flattenChildMembers is null ? null : MemberNamed(flattenChildMembers, name);
            var member = childMember
                ?? MemberNamed(members, name)
                ?? ((string.Equals(Naming.Kebab(name), "state-code", StringComparison.Ordinal)
                        || string.Equals(ScaffoldNaming.PropertyName(name), "StateCode", StringComparison.Ordinal))
                    ? members.FirstOrDefault(candidate => candidate.IsState)
                    : null)
                ?? (string.Equals(Naming.Kebab(name), "id", StringComparison.Ordinal)
                    ? identityRef
                    : null)
                ?? (type == "id"
                    && identityRef?.Identifies is { Length: > 0 } sourceIdRef
                    && string.Equals(SyncPlan.EntryText(node, RecordFields.Identifies), sourceIdRef, StringComparison.Ordinal)
                        ? identityRef
                        : null);
            var accessRoot = childMember is not null ? "child" : "candidate";

            if (member is null)
            {
                error = $"Query '{record.Id}' field '{name}' maps to no member of its source.";
                return false;
            }

            if (type == "object")
            {
                if (member.ChildMembers is not { Count: > 0 } || member.IsCollection)
                {
                    error = $"Query '{record.Id}' field '{name}' is an object field; its source member '{member.Property}' holds no object fields to project.";
                    return false;
                }

                var nestedName = SyncNaming.UniqueName(ownerTypeName + ScaffoldNaming.PropertyName(name), takenPartNames);
                var childFields = ChildFieldNodesOf(node);

                if (childFields.Count == 0)
                {
                    error = $"Query '{record.Id}' field '{name}' is an object field with no fields; a nested projection declares the fields it reads.";
                    return false;
                }

                if (!TryMapOutputs(record, childFields, member.ChildMembers, isReadModel: false, "", nestedName, null, out var nestedOutputs, out error))
                {
                    return false;
                }

                outputs.Add(new OutputFieldMap(name, member.Property, "", "nested", nestedName, nestedOutputs, accessRoot, OutputRequiredOf(node)));
                continue;
            }

            if (type == "list")
            {
                var computedList = DomainEventsRenderer.FieldTypeOf(node);

                if (RowFieldNodesOf(node) is not { } rowFields)
                {
                    if (member.IsCollection || !string.Equals(computedList, member.CSharpType, StringComparison.Ordinal))
                    {
                        error = $"Query '{record.Id}' field '{name}' of type '{computedList}' does not match source member '{member.Property}' of type '{member.CSharpType}'.";
                        return false;
                    }

                    outputs.Add(new OutputFieldMap(name, member.Property, "", "scalar", null, null, accessRoot, OutputRequiredOf(node)));
                    continue;
                }

                if (!member.IsCollection || member.ChildMembers is not { Count: > 0 })
                {
                    error = $"Query '{record.Id}' field '{name}' is a list field of rows; its source member '{member.Property}' is no child collection to project.";
                    return false;
                }

                if (rowFields.Count == 0)
                {
                    error = $"Query '{record.Id}' field '{name}' is a list field of rows with no fields; a child projection declares the fields it reads.";
                    return false;
                }

                var rowName = SyncNaming.UniqueName(
                    ownerTypeName + ScaffoldNaming.PropertyName(ScaffoldNaming.Singular(name)) + "Row",
                    takenPartNames);

                if (!TryMapOutputs(record, rowFields, member.ChildMembers, isReadModel: false, "", rowName, null, out var childOutputs, out error))
                {
                    return false;
                }

                outputs.Add(new OutputFieldMap(name, member.Property, "", "child-list", rowName, childOutputs, accessRoot, OutputRequiredOf(node)));
                continue;
            }

            var computed = DomainEventsRenderer.FieldTypeOf(node);
            var suffix = "";
            var required = OutputRequiredOf(node);

            if ((member.IsState || member.ClosedSetType is not null) && (computed == "string" || computed == "string?"))
            {
                var nullable = !required || computed.Contains('?') || member.CSharpType.TrimEnd().EndsWith('?', StringComparison.Ordinal);
                suffix = nullable ? "?.Code" : ".Code";
            }
            else if (string.Equals(computed, member.CSharpType, StringComparison.Ordinal))
            {
                suffix = "";
            }
            else if (IsPrimitiveScalar(computed) && !IsPrimitiveScalar(member.CSharpType))
            {
                var nullable = !required || computed.Contains('?') || member.CSharpType.TrimEnd().EndsWith('?', StringComparison.Ordinal);
                suffix = nullable ? "?.Value" : ".Value";
            }
            else
            {
                error = $"Query '{record.Id}' field '{name}' of type '{computed}' does not match source member '{member.Property}' of type '{member.CSharpType}'.";
                return false;
            }

            var fieldIdentifies = SyncPlan.EntryText(node, RecordFields.Identifies);

            if (fieldIdentifies.Length > 0
                && member.Identifies is not null
                && !string.Equals(fieldIdentifies, member.Identifies, StringComparison.Ordinal))
            {
                error = $"Query '{record.Id}' field '{name}' identifies '{fieldIdentifies}' but source member '{member.Property}' identifies '{member.Identifies}'.";
                return false;
            }

            if (isReadModel
                && member.Classification is not null
                && groupClassification.Length > 0
                && !string.Equals(member.Classification, groupClassification, StringComparison.Ordinal))
            {
                error = $"Query '{record.Id}' field '{name}' reads classification '{member.Classification}' from its read model but the output group states '{groupClassification}'.";
                return false;
            }

            outputs.Add(new OutputFieldMap(name, member.Property, suffix, "scalar", null, null, accessRoot, OutputRequiredOf(node)));
        }

        if (outputs.Count == 0)
        {
            error = $"Query '{record.Id}' declares no mappable output fields.";
            return false;
        }

        return true;
    }

    /// <summary>The order member a paging order text names: the first non-identity member whose kebab words or property name the text states, else the identity member; direction reads descending only when the text says latest first or descending.</summary>
    /// <param name="members">The source members.</param>
    /// <param name="orderText">The paging order text as written.</param>
    /// <param name="descending">Whether the text reads latest first or descending.</param>
    /// <returns>The named order member, or null when the text names none.</returns>
    private static SourceMember? OrderMemberOf(IReadOnlyList<SourceMember> members, string orderText, out bool descending)
    {
        var lowered = orderText.ToLowerInvariant();
        descending = lowered.Contains("descending", StringComparison.Ordinal)
            || lowered.Contains("latest first", StringComparison.Ordinal)
            || lowered.Contains("newest first", StringComparison.Ordinal)
            || lowered.Contains("last first", StringComparison.Ordinal);
        var wordsOnly = new string(lowered.Select(character => char.IsLetterOrDigit(character) ? character : ' ').ToArray());
        var padded = " " + string.Join(" ", wordsOnly.Split(' ', StringSplitOptions.RemoveEmptyEntries)) + " ";

        foreach (var member in members.Where(candidate => !candidate.IsIdentity).Concat(members.Where(candidate => candidate.IsIdentity)))
        {
            var words = Naming.Kebab(member.Name).Replace('-', ' ');

            if (padded.Contains(" " + words + " ", StringComparison.Ordinal)
                || padded.Contains(" " + member.Property.ToLowerInvariant() + " ", StringComparison.Ordinal))
            {
                return member;
            }
        }

        return null;
    }

    /// <summary>Whether a C# type can order rows by comparison.</summary>
    /// <param name="csharpType">The C# type text of the order member.</param>
    /// <returns>True for a comparable scalar type; otherwise false.</returns>
    private static bool IsOrderableType(string csharpType) =>
        csharpType.TrimEnd('?') is "string" or "int" or "decimal" or "bool" or "DateOnly" or "DateTimeOffset" or "Guid";

    /// <summary>The paging style of one query: opaque-cursor when the paging object states a cursor, else offset.</summary>
    /// <param name="pagingNode">The paging object of the query.</param>
    /// <returns>The paging style name as inferred.</returns>
    private static string ResolvePagingStyle(JsonElement pagingNode) =>
        pagingNode.TryGetProperty(RecordFields.Cursor, out _) ? "opaque-cursor" : "offset";

    /// <summary>
    ///     The exception class name of the aggregate's declared not-found refusal: the refusal
    ///     the aggregate's refusal set declares for an unknown identity. An aggregate-specific
    ///     name wins over the generic <c>not-found</c> name; when the aggregate declares
    ///     neither, the name derives from the generic not-found refusal.
    /// </summary>
    /// <param name="model">The built project model holding the refusal sets.</param>
    /// <param name="aggregate">The aggregate record.</param>
    /// <param name="name">The aggregate name in kebab-case.</param>
    /// <returns>The not-found refusal exception class name.</returns>
    private static string NotFoundExceptionOf(ProjectModel model, Record aggregate, string name)
    {
        var kebab = Naming.Kebab(name);
        string? generic = null;
        string? categoryNotFound = null;

        foreach (RefusalEntry entry in model.RefusalSets)
        {
            if (entry.Aggregate is not { Length: > 0 } folder
                || !string.Equals(entry.Module, aggregate.Module, StringComparison.Ordinal)
                || !(string.Equals(folder, name, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(folder, Naming.PluralKebab(name), StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var refusalName = entry.Code.Contains('.', StringComparison.Ordinal)
                ? entry.Code[(entry.Code.IndexOf('.', StringComparison.Ordinal) + 1)..]
                : entry.Code;

            if (refusalName == kebab + "-not-found" || refusalName == kebab + "-unknown")
            {
                return DomainExceptionsRenderer.NameOf(name, refusalName);
            }

            if (refusalName is "not-found" or "unknown")
            {
                generic ??= refusalName;
            }
            else if (entry.Status == 404
                && (refusalName.EndsWith("-not-found", StringComparison.Ordinal)
                    || refusalName.EndsWith("-unknown", StringComparison.Ordinal)))
            {
                categoryNotFound ??= refusalName;
            }
        }

        return DomainExceptionsRenderer.NameOf(name, generic ?? categoryNotFound ?? "not-found");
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

    /// <summary>
    ///     Inspects the non-generated C# files of the Application UseCases subtree with Roslyn: a non-partial
    ///     handler type, a partial handler defining <c>HandleAsync</c>, or any type implementing
    ///     <c>IQueryHandler</c> for this message suppresses generation; a partial companion
    ///     defining <c>ExecuteAsync</c> with a body marks the custom handler companion present;
    ///     any type implementing <c>IParsedMessage</c> marks the query parser-backed.
    /// </summary>
    /// <param name="useCaseFolder">The Application UseCases folder subtree to inspect.</param>
    /// <param name="handlerName">The handler class name.</param>
    /// <param name="messageName">The query message type name.</param>
    /// <param name="modulePascal">The PascalCase module name used to recognize module-scoped query session ports.</param>
    /// <returns>The inspection outcome.</returns>
    private static Inspection InspectUseCaseFolder(string useCaseFolder, string handlerName, string messageName, string modulePascal = "")
    {
        var suppressed = false;
        var hasCustomExecute = false;
        var hasHardSuppressor = false;
        var hasParser = false;
        string? suppressorPath = null;
        string? suppressorTrigger = null;
        string? parserParsedType = null;
        string? parserNamespace = null;
        string? preservationReason = null;
        string? preservesNonContextReason = null;

        if (!Directory.Exists(useCaseFolder))
        {
            return new Inspection(false, false, false, false);
        }

        var allowedDeps = new HashSet<string>(StringComparer.Ordinal)
        {
            "IReadDbContext",
            "IQuerySession",
            "IMessageContext",
            "IParsedMessage",
            "IHandledClock",
            "IClock",
            "TimeProvider",
            "IExecutionContext",
        };
        if (modulePascal.Length > 0)
        {
            allowedDeps.Add("I" + modulePascal + "QuerySession");
        }

        try
        {
            foreach (var (file, root) in QueryFolderEntriesOf(useCaseFolder, includeGenerated: false, sorted: false, stopOnFailure: false))
            {
                var fileNamespace = root.DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault()?.Name.ToString();

                foreach (var declaration in root.DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
                {
                    if (declaration.Parent is TypeDeclarationSyntax)
                    {
                        continue;
                    }

                    var isPartial = declaration is TypeDeclarationSyntax typeDeclaration
                        && typeDeclaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword));
                    var typeName = declaration.Identifier.ValueText;
                    var isThisHandler = string.Equals(typeName, handlerName, StringComparison.OrdinalIgnoreCase);

                    if (!isPartial && isThisHandler)
                    {
                        suppressed = true;
                        hasHardSuppressor = true;
                        suppressorPath ??= file;
                        suppressorTrigger ??= "non-partial-type";
                    }

                    if (isPartial
                        && isThisHandler
                        && declaration is TypeDeclarationSyntax handlerType)
                    {
                        if (HasMethod(handlerType, "HandleAsync"))
                        {
                            suppressed = true;
                            hasHardSuppressor = true;
                            suppressorPath ??= file;
                            suppressorTrigger ??= "method-decl";
                        }

                        if (handlerType.Members.OfType<MethodDeclarationSyntax>().Any(method =>
                                method.Identifier.ValueText == "ExecuteAsync"
                                && (method.Body is not null || method.ExpressionBody is not null)))
                        {
                            hasCustomExecute = true;
                            suppressed = true;
                            suppressorPath ??= file;
                            suppressorTrigger ??= "custom-execute";
                        }
                    }

                    if (declaration.BaseList is not null)
                    {
                        foreach (var baseType in declaration.BaseList.Types)
                        {
                            var simpleName = SimpleNameOf(baseType.Type);

                            if (simpleName is "IParsedMessage" or "IQueryParser" or "IMessageParser")
                            {
                                var unwrappedBase = baseType.Type is QualifiedNameSyntax q ? q.Right : baseType.Type;
                                if (unwrappedBase is GenericNameSyntax parserGeneric)
                                {
                                    if (parserGeneric.TypeArgumentList.Arguments.Count == 2
                                        && string.Equals(SimpleNameOf(parserGeneric.TypeArgumentList.Arguments[0]), messageName, StringComparison.OrdinalIgnoreCase))
                                    {
                                        hasParser = true;
                                        parserParsedType ??= SimpleNameOf(parserGeneric.TypeArgumentList.Arguments[1]);
                                        parserNamespace ??= fileNamespace;
                                    }
                                    else if (parserGeneric.TypeArgumentList.Arguments.Count == 1 && simpleName == "IParsedMessage")
                                    {
                                        hasParser = true;
                                        parserParsedType ??= SimpleNameOf(parserGeneric.TypeArgumentList.Arguments[0]);
                                        parserNamespace ??= fileNamespace;
                                    }
                                }
                            }

                            if (simpleName == "IQueryHandler"
                                && FirstArgumentOf(baseType.Type) is { } argument
                                && (string.Equals(argument, messageName, StringComparison.OrdinalIgnoreCase)
                                    || argument.EndsWith("." + messageName, StringComparison.OrdinalIgnoreCase)))
                            {
                                var isCustomCompanion = isThisHandler
                                    && isPartial
                                    && declaration is TypeDeclarationSyntax companionType
                                    && companionType.Members.OfType<MethodDeclarationSyntax>().Any(method =>
                                        method.Identifier.ValueText == "ExecuteAsync"
                                        && (method.Body is not null || method.ExpressionBody is not null));

                                if (isCustomCompanion)
                                {
                                    hasCustomExecute = true;
                                    suppressed = true;
                                    suppressorPath ??= file;
                                    suppressorTrigger ??= "custom-execute";
                                }
                                else
                                {
                                    suppressed = true;
                                    hasHardSuppressor = true;
                                    suppressorPath ??= file;
                                    suppressorTrigger ??= "interface-impl";
                                }

                                isThisHandler = true;
                            }
                        }
                    }

                    if (!isPartial && isThisHandler && declaration is TypeDeclarationSyntax suppressorType)
                    {
                        InspectHandWrittenQuerySuppressor(suppressorType, allowedDeps, ref preservationReason, ref preservesNonContextReason);
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // An unreadable subtree keeps the facts found so far; the handler still renders.
        }

        return new Inspection(
            suppressed,
            hasCustomExecute,
            hasHardSuppressor,
            hasParser,
            suppressorPath,
            suppressorTrigger,
            parserParsedType,
            parserNamespace,
            preservationReason,
            preservesNonContextReason);
    }

    /// <summary>Inspects a hand-written query handler class to determine whether adoption must preserve custom collaborators, exception handling, or tenant-scoped queries.</summary>
    /// <param name="suppressorType">The hand-written handler type declaration.</param>
    /// <param name="allowedDeps">The standard pipeline dependency simple names.</param>
    /// <param name="preservationReason">Receives a preservation reason that applies to both context and direct query shapes.</param>
    /// <param name="preservesNonContextReason">Receives a preservation reason that applies when no context loader exists.</param>
    private static void InspectHandWrittenQuerySuppressor(
        TypeDeclarationSyntax suppressorType,
        HashSet<string> allowedDeps,
        ref string? preservationReason,
        ref string? preservesNonContextReason)
    {
        var ctorParams = new List<ParameterSyntax>();
        if (suppressorType.ParameterList is not null)
        {
            ctorParams.AddRange(suppressorType.ParameterList.Parameters);
        }

        foreach (var ctor in suppressorType.Members.OfType<ConstructorDeclarationSyntax>())
        {
            ctorParams.AddRange(ctor.ParameterList.Parameters);
        }

        var usesContext = false;
        foreach (var param in ctorParams)
        {
            if (param.Type is null)
            {
                continue;
            }

            var depKind = SimpleNameOf(param.Type);
            if (depKind == "IMessageContext")
            {
                usesContext = true;
            }

            if (depKind.Length > 0 && !allowedDeps.Contains(depKind))
            {
                preservationReason ??= $"Hand-written query handler injects collaborator '{depKind}' outside the generated pipeline shape.";
                return;
            }
        }

        var handleMethod = suppressorType.Members
            .OfType<MethodDeclarationSyntax>()
            .FirstOrDefault(m => m.Identifier.ValueText == "HandleAsync");
        if (handleMethod is null || (handleMethod.Body is null && handleMethod.ExpressionBody is null))
        {
            return;
        }

        var bodyText = ((SyntaxNode?)handleMethod.Body ?? handleMethod.ExpressionBody!).ToString();
        if (IsSoleThrowBody(handleMethod))
        {
            return;
        }

        if (handleMethod.DescendantNodes().OfType<TryStatementSyntax>().Any())
        {
            preservationReason ??= "Hand-written query handler performs custom exception handling in HandleAsync.";
            return;
        }

        if (usesContext)
        {
            if (handleMethod.Body is not null)
            {
                foreach (var statement in handleMethod.Body.Statements)
                {
                    if (statement is LocalDeclarationStatementSyntax or ReturnStatementSyntax)
                    {
                        continue;
                    }

                    if (statement is ExpressionStatementSyntax { Expression: InvocationExpressionSyntax call }
                        && call.Expression.ToString().Contains("ThrowIfNull", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    preservationReason ??= "Hand-written context query handler performs custom statements in HandleAsync.";
                    return;
                }
            }

            return;
        }

        if (bodyText.Contains(".ForTenant(", StringComparison.Ordinal)
            || bodyText.Contains("Mappings.", StringComparison.Ordinal)
            || handleMethod.DescendantNodes().OfType<ForEachStatementSyntax>().Any())
        {
            preservesNonContextReason ??= "Hand-written query handler performs custom tenant scoping or projection logic.";
            return;
        }

        var queryInvocations = handleMethod.DescendantNodes()
            .OfType<GenericNameSyntax>()
            .Count(g => g.Identifier.ValueText is "Query" or "Set" or "LoadAsync");
        if (queryInvocations > 1)
        {
            preservesNonContextReason ??= "Hand-written query handler queries multiple persistence sets.";
        }
    }

    /// <summary>Whether one method body consists of a single throw and nothing else, so it carries no custom behavior to preserve.</summary>
    /// <param name="method">The method declaration to inspect.</param>
    /// <returns>True when the body is one throw statement or one throw expression.</returns>
    private static bool IsSoleThrowBody(MethodDeclarationSyntax method)
    {
        if (method.ExpressionBody is not null)
        {
            return method.ExpressionBody.Expression is ThrowExpressionSyntax;
        }

        return method.Body is not null
            && method.Body.Statements.Count == 1
            && method.Body.Statements[0] is ThrowStatementSyntax;
    }

    /// <summary>Builds a context-backed query handler plan when the use case or module declares an <c>IQueryContextLoader</c> and a compatible result projection.</summary>
    /// <param name="model">The loaded project model.</param>
    /// <param name="target">The sync target.</param>
    /// <param name="record">The query use-case record.</param>
    /// <param name="moduleFolder">The module root folder.</param>
    /// <param name="contractsFolder">The resolved contracts folder.</param>
    /// <param name="useCaseFolder">The query Application use-case folder.</param>
    /// <param name="layerSegment">The plural use-case segment.</param>
    /// <param name="stem">The PascalCase query stem.</param>
    /// <param name="moduleNamespace">The module root namespace.</param>
    /// <param name="messageName">The query message type name.</param>
    /// <param name="resultName">The query result type name.</param>
    /// <param name="handlerName">The query handler type name.</param>
    /// <param name="appNamespace">The query Application namespace.</param>
    /// <param name="inputsNamespace">The query Inputs namespace.</param>
    /// <param name="outputsNamespace">The query Outputs namespace.</param>
    /// <param name="inspection">The use-case folder inspection outcome.</param>
    /// <param name="spec">Receives the context-backed query handler plan when resolved.</param>
    /// <returns>True when a context-backed query handler plan was built; otherwise false.</returns>
    private static bool TryBuildContextQuerySpec(
        ProjectModel model,
        SyncTarget target,
        Record record,
        string moduleFolder,
        string contractsFolder,
        string useCaseFolder,
        string layerSegment,
        string stem,
        string moduleNamespace,
        string messageName,
        string resultName,
        string handlerName,
        string appNamespace,
        string inputsNamespace,
        string outputsNamespace,
        Inspection inspection,
        out ContextQueryHandlerSpec? spec)
    {
        spec = null;
        var context = QueryContextOf(moduleFolder, useCaseFolder, contractsFolder, layerSegment, stem, messageName);
        if (context is null)
        {
            return false;
        }

        var (clockType, clockField, clockExpression, clockUsing) = QueryClockOf(model, target, moduleNamespace);
        var mappings = QueryMappingsOf(useCaseFolder, moduleFolder, layerSegment, stem, resultName);
        if (mappings is not null)
        {
            var args = new List<string>();
            var needsParsed = false;
            var needsClock = false;
            var binds = true;

            foreach (var param in mappings.Parameters)
            {
                if (string.Equals(param.TypeName, "CancellationToken", StringComparison.Ordinal))
                {
                    args.Add("cancellationToken");
                }
                else if (string.Equals(param.TypeName, context.TypeName, StringComparison.Ordinal)
                    || string.Equals(param.Name, "context", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(param.Name, "loaded", StringComparison.OrdinalIgnoreCase))
                {
                    args.Add("_context.Value");
                }
                else if (string.Equals(param.TypeName, messageName, StringComparison.Ordinal)
                    || string.Equals(param.Name, "query", StringComparison.OrdinalIgnoreCase))
                {
                    args.Add("query");
                }
                else if (inspection.HasParser
                    && inspection.ParserParsedType is { Length: > 0 } parsedTypeName
                    && (string.Equals(param.TypeName, parsedTypeName, StringComparison.Ordinal)
                        || string.Equals(param.Name, "parsed", StringComparison.OrdinalIgnoreCase)))
                {
                    args.Add("_parsed.Value");
                    needsParsed = true;
                }
                else if (param.TypeName is "DateTimeOffset" or "DateTime")
                {
                    args.Add(clockExpression);
                    needsClock = true;
                }
                else
                {
                    binds = false;
                    break;
                }
            }

            if (binds)
            {
                spec = new ContextQueryHandlerSpec(
                    record.Id,
                    record.Field(RecordFields.Summary) ?? record.Title,
                    messageName,
                    resultName,
                    handlerName,
                    appNamespace,
                    inputsNamespace,
                    outputsNamespace,
                    context.TypeName,
                    context.NamespaceName,
                    $"{mappings.TypeName}.{mappings.MethodName}({string.Join(", ", args)})",
                    mappings.IsAsync,
                    needsParsed ? inspection.ParserParsedType : null,
                    needsParsed ? inspection.ParserNamespace : null,
                    mappings.NamespaceName.Length > 0 ? mappings.NamespaceName : null,
                    needsClock ? clockType : null,
                    needsClock ? clockField : null,
                    needsClock ? clockUsing : null,
                    CustomHandler: record.Flag(CustomHandlerField));
                return true;
            }
        }

        if (string.Equals(context.TypeName, resultName, StringComparison.Ordinal))
        {
            spec = new ContextQueryHandlerSpec(
                record.Id,
                record.Field(RecordFields.Summary) ?? record.Title,
                messageName,
                resultName,
                handlerName,
                appNamespace,
                inputsNamespace,
                outputsNamespace,
                context.TypeName,
                context.NamespaceName,
                "_context.Value",
                ResultIsAsync: false,
                CustomHandler: record.Flag(CustomHandlerField));
            return true;
        }

        if (context.SingleResultProperty is { Length: > 0 } resultProp
            && string.Equals(context.SingleResultPropertyType, resultName, StringComparison.Ordinal))
        {
            spec = new ContextQueryHandlerSpec(
                record.Id,
                record.Field(RecordFields.Summary) ?? record.Title,
                messageName,
                resultName,
                handlerName,
                appNamespace,
                inputsNamespace,
                outputsNamespace,
                context.TypeName,
                context.NamespaceName,
                $"_context.Value.{resultProp}",
                ResultIsAsync: false,
                CustomHandler: record.Flag(CustomHandlerField));
            return true;
        }

        return false;
    }

    /// <summary>The context type loaded for one query by an <c>IQueryContextLoader</c> or <c>IMessageContextLoader</c>.</summary>
    /// <param name="TypeName">The context type simple name.</param>
    /// <param name="NamespaceName">The namespace declaring the context type.</param>
    /// <param name="SingleResultProperty">The single or <c>Result</c>-named property on the context type, or null.</param>
    /// <param name="SingleResultPropertyType">The simple type name of <paramref name="SingleResultProperty" />, or null.</param>
    private sealed record QueryContextInfo(
        string TypeName,
        string NamespaceName,
        string? SingleResultProperty,
        string? SingleResultPropertyType);

    /// <summary>The static mappings companion method that projects a loaded query context to the query result.</summary>
    /// <param name="TypeName">The mappings companion simple type name.</param>
    /// <param name="NamespaceName">The namespace declaring the mappings companion.</param>
    /// <param name="MethodName">The chosen static projection method name.</param>
    /// <param name="IsAsync">Whether the projection method returns an awaitable task.</param>
    /// <param name="Parameters">The projection method parameter simple type names and identifiers.</param>
    private sealed record QueryMappingsInfo(
        string TypeName,
        string NamespaceName,
        string MethodName,
        bool IsAsync,
        IReadOnlyList<(string TypeName, string Name)> Parameters);

    /// <summary>Resolves the configured clock abstraction type, field, timestamp expression, and optional import namespace for query projections.</summary>
    /// <param name="model">The loaded project model.</param>
    /// <param name="target">The sync target.</param>
    /// <param name="moduleNamespace">The module root namespace.</param>
    /// <returns>The resolved clock binding tuple.</returns>
    private static (string TypeName, string FieldName, string Expression, string? Using) QueryClockOf(
        ProjectModel model,
        SyncTarget target,
        string moduleNamespace)
    {
        var (typeName, fieldName, expression) = SyncPlan.ClockAbstractionOf();
        string? usingName = null;

        return (typeName, fieldName, expression, usingName);
    }

    /// <summary>Finds the context type loaded by the per-slice context loader in the use-case folder, the generated <c>{Stem}ContextLoader.generated.cs</c> or a hand-written loader, for this query or one of its implemented interfaces.</summary>
    /// <param name="moduleFolder">The module root folder.</param>
    /// <param name="useCaseFolder">The query Application use-case folder.</param>
    /// <param name="contractsFolder">The resolved contracts folder.</param>
    /// <param name="layerSegment">The plural use-case segment.</param>
    /// <param name="stem">The PascalCase query stem.</param>
    /// <param name="messageName">The query message type name.</param>
    /// <returns>The resolved query context info, or null when no loader matches.</returns>
    private static QueryContextInfo? QueryContextOf(
        string moduleFolder,
        string useCaseFolder,
        string contractsFolder,
        string layerSegment,
        string stem,
        string messageName)
    {
        var queryInterfaces = QueryInterfacesOf(moduleFolder, useCaseFolder, contractsFolder, layerSegment, stem, messageName);
        var entries = new List<(string FilePath, SyntaxNode Root)>();
        entries.AddRange(QueryCSharpEntriesOf(useCaseFolder, includeGenerated: true));

        string? matchedContextType = null;
        string? fallbackNamespace = null;

        foreach (var entry in entries)
        {
            if (!Path.GetFileName(entry.FilePath).EndsWith("ContextLoader.cs", StringComparison.OrdinalIgnoreCase)
                    && !Path.GetFileName(entry.FilePath).EndsWith("ContextLoader.generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var declaration in entry.Root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declaration.Parent is TypeDeclarationSyntax || declaration.BaseList is null)
                {
                    continue;
                }

                foreach (var baseType in declaration.BaseList.Types)
                {
                    var simple = SimpleNameOf(baseType.Type);
                    var unwrapped = baseType.Type is QualifiedNameSyntax q ? q.Right : baseType.Type;
                    if ((string.Equals(simple, "IQueryContextLoader", StringComparison.Ordinal)
                            || string.Equals(simple, "IMessageContextLoader", StringComparison.Ordinal))
                        && unwrapped is GenericNameSyntax { TypeArgumentList.Arguments.Count: 2 } generic)
                    {
                        var queryOrInterface = SimpleNameOf(generic.TypeArgumentList.Arguments[0]);
                        if (string.Equals(queryOrInterface, messageName, StringComparison.OrdinalIgnoreCase)
                            || queryInterfaces.Contains(queryOrInterface))
                        {
                            var ctxType = SimpleNameOf(generic.TypeArgumentList.Arguments[1]);
                            if (ctxType.Length > 0)
                            {
                                matchedContextType = ctxType;
                                fallbackNamespace = QueryNamespaceOf(entry.Root);
                                break;
                            }
                        }
                    }
                }

                if (matchedContextType is not null)
                {
                    break;
                }
            }

            if (matchedContextType is not null)
            {
                break;
            }
        }

        if (matchedContextType is null)
        {
            return null;
        }

        string? contextNamespace = null;
        var props = new List<(string Name, string Type)>();

        foreach (var entry in entries)
        {
            foreach (var declaration in entry.Root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declaration.Parent is TypeDeclarationSyntax
                    || !string.Equals(declaration.Identifier.ValueText, matchedContextType, StringComparison.Ordinal))
                {
                    continue;
                }

                contextNamespace ??= QueryNamespaceOf(entry.Root);
                if (declaration.ParameterList is not null)
                {
                    foreach (var p in declaration.ParameterList.Parameters)
                    {
                        if (p.Type is not null)
                        {
                            props.Add((Naming.Pascal(p.Identifier.ValueText), SimpleNameOf(p.Type)));
                        }
                    }
                }

                foreach (var p in declaration.Members.OfType<PropertyDeclarationSyntax>())
                {
                    props.Add((p.Identifier.ValueText, SimpleNameOf(p.Type)));
                }
            }
        }

        var singleProp = props.Count == 1 ? props[0].Name : props.FirstOrDefault(p => p.Name == "Result").Name;
        var singlePropType = props.Count == 1 ? props[0].Type : props.FirstOrDefault(p => p.Name == "Result").Type;

        return new QueryContextInfo(
            matchedContextType,
            contextNamespace ?? fallbackNamespace ?? "",
            singleProp,
            singlePropType);
    }

    /// <summary>Reads the marker and shared interfaces declared on the query message record.</summary>
    /// <param name="moduleFolder">The module root folder.</param>
    /// <param name="useCaseFolder">The query Application use-case folder.</param>
    /// <param name="contractsFolder">The resolved contracts folder.</param>
    /// <param name="layerSegment">The plural use-case segment.</param>
    /// <param name="stem">The PascalCase query stem.</param>
    /// <param name="messageName">The query message type name.</param>
    /// <returns>The simple interface names implemented by the query message.</returns>
    private static HashSet<string> QueryInterfacesOf(
        string moduleFolder,
        string useCaseFolder,
        string contractsFolder,
        string layerSegment,
        string stem,
        string messageName)
    {
        var interfaces = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string[] folders =
        [
            Path.Combine(useCaseFolder, "Inputs"),
            SyncPlan.ResolveCaseInsensitivePath(contractsFolder, layerSegment, stem, "Inputs"),
            SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Contracts", layerSegment, stem, "Inputs"),
        ];

        foreach (var folder in folders.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            foreach (var entry in QueryCSharpEntriesOf(folder, includeGenerated: true))
            {
                foreach (var declaration in entry.Root.DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    if (declaration.Parent is TypeDeclarationSyntax
                        || !string.Equals(declaration.Identifier.ValueText, messageName, StringComparison.OrdinalIgnoreCase)
                        || declaration.BaseList is null)
                    {
                        continue;
                    }

                    foreach (var baseType in declaration.BaseList.Types)
                    {
                        var simple = SimpleNameOf(baseType.Type);
                        if (simple.Length > 0 && simple is not ("IQuery" or "ICommand" or "IMessage"))
                        {
                            interfaces.Add(simple);
                        }
                    }
                }
            }
        }

        return interfaces;
    }

    /// <summary>Finds a <c>{Stem}Mappings</c> companion method returning the query result type.</summary>
    /// <param name="useCaseFolder">The query Application use-case folder.</param>
    /// <param name="moduleFolder">The module root folder.</param>
    /// <param name="layerSegment">The plural use-case segment.</param>
    /// <param name="stem">The PascalCase query stem.</param>
    /// <param name="resultName">The query result type name.</param>
    /// <returns>The resolved mappings projection info, or null when no companion matches.</returns>
    private static QueryMappingsInfo? QueryMappingsOf(
        string useCaseFolder,
        string moduleFolder,
        string layerSegment,
        string stem,
        string resultName)
    {
        var typeName = stem + "Mappings";
        string[] candidates =
        [
            Path.Combine(useCaseFolder, typeName + ".cs"),
            Path.Combine(SyncPlan.ResolveCaseInsensitivePath(SyncPlan.ResolveContractsFolder(moduleFolder), layerSegment, stem), typeName + ".cs"),
            Path.Combine(SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Contracts", layerSegment, stem), typeName + ".cs"),
        ];

        foreach (var candidate in candidates)
        {
            if (!File.Exists(candidate) || SyncPlan.IsDeletedPath(candidate))
            {
                continue;
            }

            string text;
            try
            {
                text = File.ReadAllText(candidate);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            var root = CSharpSyntaxTree.ParseText(text).GetRoot();
            var declaration = root.DescendantNodes()
                .OfType<TypeDeclarationSyntax>()
                .FirstOrDefault(type => string.Equals(type.Identifier.ValueText, typeName, StringComparison.OrdinalIgnoreCase));
            if (declaration is null)
            {
                continue;
            }

            var staticMethods = declaration.Members
                .OfType<MethodDeclarationSyntax>()
                .Where(m => m.Modifiers.Any(mod => mod.IsKind(SyntaxKind.StaticKeyword))
                    && !m.Modifiers.Any(mod => mod.IsKind(SyntaxKind.PrivateKeyword)))
                .ToList();

            var chosen = staticMethods.FirstOrDefault(m => string.Equals(m.Identifier.ValueText, "ToResult", StringComparison.Ordinal));
            var isAsync = false;

            if (chosen is not null)
            {
                var unwrapped = UnwrapQueryReturnType(chosen.ReturnType, out isAsync);
                if (!string.Equals(unwrapped, resultName, StringComparison.Ordinal))
                {
                    chosen = null;
                }
            }

            if (chosen is null)
            {
                var matchingReturn = staticMethods
                    .Select(m => (Method: m, Return: UnwrapQueryReturnType(m.ReturnType, out var asyncFlag), IsAsync: asyncFlag))
                    .Where(item => string.Equals(item.Return, resultName, StringComparison.Ordinal))
                    .ToList();
                if (matchingReturn.Count == 1)
                {
                    chosen = matchingReturn[0].Method;
                    isAsync = matchingReturn[0].IsAsync;
                }
            }

            if (chosen is null)
            {
                continue;
            }

            var parameters = chosen.ParameterList.Parameters
                .Select(p => (TypeName: p.Type is null ? "" : SimpleNameOf(p.Type is NullableTypeSyntax n ? n.ElementType : p.Type), Name: p.Identifier.ValueText))
                .ToList();

            return new QueryMappingsInfo(declaration.Identifier.ValueText, QueryNamespaceOf(root), chosen.Identifier.ValueText, isAsync, parameters);
        }

        return null;
    }

    /// <summary>Unwraps <c>Task&lt;T&gt;</c>, <c>ValueTask&lt;T&gt;</c>, and nullable wrappers around a query mappings return type.</summary>
    /// <param name="returnType">The return type syntax.</param>
    /// <param name="isAsync">Receives whether the return type is awaitable.</param>
    /// <returns>The unwrapped simple type name.</returns>
    private static string UnwrapQueryReturnType(TypeSyntax returnType, out bool isAsync)
    {
        var unwrapped = returnType is QualifiedNameSyntax q ? q.Right : returnType;
        if (unwrapped is GenericNameSyntax { TypeArgumentList.Arguments.Count: 1 } generic
            && generic.Identifier.ValueText is "Task" or "ValueTask")
        {
            isAsync = true;
            var inner = generic.TypeArgumentList.Arguments[0];
            return SimpleNameOf(inner is NullableTypeSyntax n ? n.ElementType : inner);
        }

        isAsync = false;
        return SimpleNameOf(returnType is NullableTypeSyntax nullable ? nullable.ElementType : returnType);
    }

    /// <summary>Returns the declared namespace name of a parsed C# syntax root, or an empty string when none is declared.</summary>
    /// <param name="root">The parsed syntax root.</param>
    /// <returns>The namespace name text.</returns>
    private static string QueryNamespaceOf(SyntaxNode root) =>
        root.DescendantNodes()
            .OfType<BaseNamespaceDeclarationSyntax>()
            .FirstOrDefault()?.Name.ToString() ?? "";

    /// <summary>Parses the C# files under one folder in deterministic path order.</summary>
    /// <param name="folder">The folder to enumerate.</param>
    /// <param name="includeGenerated">Whether to include <c>.generated.cs</c> files.</param>
    /// <returns>The parsed file path and syntax root pairs.</returns>
    private static List<(string FilePath, SyntaxNode Root)> QueryCSharpEntriesOf(string folder, bool includeGenerated) =>
        QueryFolderEntriesOf(folder, includeGenerated, sorted: true, stopOnFailure: true);

    /// <summary>Gets the parsed entries of the C# files under one folder, cached per model by folder and scan flags unless the active pass deletes paths.</summary>
    /// <param name="folder">The folder to enumerate.</param>
    /// <param name="includeGenerated">Whether to include <c>.generated.cs</c> files.</param>
    /// <param name="sorted">Whether entries are ordered by file path.</param>
    /// <param name="stopOnFailure">Whether an unreadable file ends the scan instead of being skipped.</param>
    /// <returns>The parsed file path and syntax root pairs.</returns>
    private static List<(string FilePath, SyntaxNode Root)> QueryFolderEntriesOf(
        string folder,
        bool includeGenerated,
        bool sorted,
        bool stopOnFailure)
    {
        var model = s_activeFolderScanModel;
        if (model is null || SyncPlan.CurrentOptions.DeletedPaths is { Count: > 0 })
        {
            return BuildQueryFolderEntries(model, folder, includeGenerated, sorted, stopOnFailure);
        }

        var cache = GetFolderEntriesCache(model);
        var key = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + (includeGenerated ? "|generated" : "|hand-written")
            + (sorted ? "|sorted" : "|disk-order")
            + (stopOnFailure ? "|stop-on-failure" : "|continue-on-failure");
        return cache.Entries.GetOrAdd(key, _ => BuildQueryFolderEntries(model, folder, includeGenerated, sorted, stopOnFailure));
    }

    /// <summary>Gets the per-model folder entries cache, clearing entries built from a superseded source-tree set.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The per-model folder entries cache.</returns>
    private static FolderEntriesCache GetFolderEntriesCache(ProjectModel model)
    {
        var cache = FolderEntriesByModel.GetOrCreateValue(model);
        var sourceTrees = model.SourceTrees;
        if (!ReferenceEquals(cache.SourceTrees, sourceTrees) || cache.SourceCount != sourceTrees.Count)
        {
            lock (cache)
            {
                if (!ReferenceEquals(cache.SourceTrees, sourceTrees) || cache.SourceCount != sourceTrees.Count)
                {
                    cache.Entries.Clear();
                    cache.SourceTrees = sourceTrees;
                    cache.SourceCount = sourceTrees.Count;
                }
            }
        }

        return cache;
    }

    /// <summary>Builds the parsed entries of the C# files under one folder, reusing the matching source tree of <paramref name="model" /> when one exists.</summary>
    /// <param name="model">The built project model holding the source trees, or null outside a collection pass.</param>
    /// <param name="folder">The folder to enumerate.</param>
    /// <param name="includeGenerated">Whether to include <c>.generated.cs</c> files.</param>
    /// <param name="sorted">Whether entries are ordered by file path.</param>
    /// <param name="stopOnFailure">Whether an unreadable file ends the scan instead of being skipped.</param>
    /// <returns>The parsed file path and syntax root pairs.</returns>
    private static List<(string FilePath, SyntaxNode Root)> BuildQueryFolderEntries(
        ProjectModel? model,
        string folder,
        bool includeGenerated,
        bool sorted,
        bool stopOnFailure)
    {
        var entries = new List<(string FilePath, SyntaxNode Root)>();
        if (!Directory.Exists(folder))
        {
            return entries;
        }

        var treeLookup = model is null
            ? new Dictionary<string, SyntaxTree>(StringComparer.OrdinalIgnoreCase)
            : SyncPlan.GetNormalizedSourceTrees(model).Lookup;

        try
        {
            IEnumerable<string> files = Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories);
            if (sorted)
            {
                files = files.OrderBy(path => path, StringComparer.Ordinal);
            }

            foreach (var file in files)
            {
                if (!includeGenerated && Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (SyncPlan.IsDeletedPath(file))
                {
                    continue;
                }

                if (treeLookup.TryGetValue(Path.GetFullPath(file), out var tree))
                {
                    entries.Add((file, tree.GetRoot()));
                    continue;
                }

                string text;

                try
                {
                    text = File.ReadAllText(file);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    if (stopOnFailure)
                    {
                        return entries;
                    }

                    continue;
                }

                entries.Add((file, CSharpSyntaxTree.ParseText(text).GetRoot()));
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return entries;
        }

        return entries;
    }

    /// <summary>
    ///     Rewrites the using block of one rendered file in place, keeping only the namespaces
    ///     <see cref="SyncNaming.TrimUsings" /> retains for the rendered body beyond the using block.
    /// </summary>
    /// <param name="lines">The rendered file lines, opening with the unified file header.</param>
    /// <param name="currentNamespace">The namespace the file declares.</param>
    private static void TrimRenderedUsings(List<string> lines, string currentNamespace)
    {
        const int headerLineCount = 4;

        if (lines.Count <= headerLineCount)
        {
            return;
        }

        var candidates = new List<string>();
        var index = headerLineCount;

        while (index < lines.Count
            && lines[index].StartsWith("using ", StringComparison.Ordinal)
            && lines[index].EndsWith(';'))
        {
            candidates.Add(lines[index]["using ".Length..^1].Trim());
            index++;
        }

        if (candidates.Count == 0)
        {
            return;
        }

        var restStart = index;

        if (restStart < lines.Count && lines[restStart].Length == 0)
        {
            restStart++;
        }

        var body = string.Join("\n", lines.Skip(restStart));
        var trimmed = SyncNaming.TrimUsings(candidates, body, currentNamespace).ToList();

        // TimeProvider is missing from the trimmer representative lists, so a body that
        // names it keeps the System using its clock field resolves through.
        if (candidates.Contains("System")
            && !trimmed.Contains("System")
            && body.Contains("TimeProvider", StringComparison.Ordinal))
        {
            trimmed.Add("System");
            trimmed.Sort(StringComparer.Ordinal);
        }
        lines.RemoveRange(headerLineCount, restStart - headerLineCount);

        for (var position = 0; position < trimmed.Count; position++)
        {
            lines.Insert(headerLineCount + position, $"using {trimmed[position]};");
        }

        if (trimmed.Count > 0)
        {
            lines.Insert(headerLineCount + trimmed.Count, "");
        }
    }

    /// <summary>Renders a deterministic context-backed query handler as C#.</summary>
    /// <param name="spec">The resolved context-backed query handler specification.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderContextDotnet(ContextQueryHandlerSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "LiteBus.Messaging.Abstractions",
            "LiteBus.Queries.Abstractions",
            "System",
            "System.Threading",
            "System.Threading.Tasks",
            spec.InputsNamespace,
            spec.OutputsNamespace,
        };

        if (spec.ContextNamespace.Length > 0)
        {
            usings.Add(spec.ContextNamespace);
        }

        if (spec.ParsedNamespace is { Length: > 0 } parsedNs)
        {
            usings.Add(parsedNs);
        }

        if (spec.MappingsNamespace is { Length: > 0 } mappingsNs)
        {
            usings.Add(mappingsNs);
        }

        if (spec.ClockUsing is { Length: > 0 } clockUsing)
        {
            usings.Add(clockUsing);
        }

        usings.Remove(spec.AppNamespace);

        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {spec.AppNamespace};");
        lines.Add("");
        lines.AddRange(SyncNaming.XmlDocLines(spec.Summary.Length > 0 ? spec.Summary : spec.RecordId, ""));
        lines.Add(SyncNaming.ImplementsLine(spec.RecordId));
        var classDeclaration = spec.CustomHandler
            ? $"internal sealed partial class {spec.HandlerName} : IQueryHandler<{spec.MessageName}, {spec.ResultName}>"
            : $"internal sealed class {spec.HandlerName} : IQueryHandler<{spec.MessageName}, {spec.ResultName}>";
        if (classDeclaration.Length <= 140)
        {
            lines.Add(classDeclaration);
        }
        else
        {
            lines.Add(spec.CustomHandler
                ? $"internal sealed partial class {spec.HandlerName}"
                : $"internal sealed class {spec.HandlerName}");
            lines.Add($"    : IQueryHandler<{spec.MessageName}, {spec.ResultName}>");
        }
        lines.Add("{");
        lines.Add("    /// <summary>The pre-loaded query context.</summary>");
        lines.Add($"    private readonly IMessageContext<{spec.ContextType}> _context;");

        var ctorParams = new List<(string Type, string Name, string Field, string Doc)>
        {
            ($"IMessageContext<{spec.ContextType}>", "context", "_context", "The pre-loaded query context."),
        };

        if (spec.ParsedType is { Length: > 0 } parsedType)
        {
            lines.Add("");
            lines.Add("    /// <summary>The parsed query input.</summary>");
            lines.Add($"    private readonly IParsedMessage<{parsedType}> _parsed;");
            ctorParams.Add(($"IParsedMessage<{parsedType}>", "parsed", "_parsed", "The parsed query input."));
        }

        if (spec.ClockType is { Length: > 0 } clockType && spec.ClockField is { Length: > 0 } clockField)
        {
            var clockParam = clockField.TrimStart('_');
            lines.Add("");
            lines.Add($"    /// <summary>The {clockType} the handler reads timestamps from.</summary>");
            lines.Add($"    private readonly {clockType} {clockField};");
            ctorParams.Add((clockType, clockParam, clockField, $"The {clockType}."));
        }

        lines.Add("");
        var constructorSummary = $"    /// <summary>Initializes a new instance of the <see cref=\"{spec.HandlerName}\"/> class.</summary>";
        if (constructorSummary.Length <= 140)
        {
            lines.Add(constructorSummary);
        }
        else
        {
            lines.Add("    /// <summary>Initializes a new instance of the");
            lines.Add($"    /// <see cref=\"{spec.HandlerName}\"/> class.</summary>");
        }
        foreach (var param in ctorParams)
        {
            lines.Add($"    /// <param name=\"{param.Name}\">{param.Doc}</param>");
        }

        lines.AddRange(SyncNaming.WrapArguments(
            $"public {spec.HandlerName}(",
            ctorParams.Select(param => $"{param.Type} {param.Name}").ToList(),
            ")",
            "    "));
        lines.Add("    {");
        foreach (var param in ctorParams)
        {
            var assignment = $"        {param.Field} = {param.Name} ?? throw new ArgumentNullException(nameof({param.Name}));";
            if (assignment.Length <= 140)
            {
                lines.Add(assignment);
            }
            else
            {
                lines.Add($"        {param.Field} = {param.Name}");
                lines.Add($"            ?? throw new ArgumentNullException(nameof({param.Name}));");
            }
        }

        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <inheritdoc />");
        if (spec.CustomHandler)
        {
            var handleDeclaration = $"    public Task<{spec.ResultName}> HandleAsync({spec.MessageName} query, CancellationToken cancellationToken = default) =>";
            if (handleDeclaration.Length <= 140)
            {
                lines.Add(handleDeclaration);
            }
            else
            {
                lines.Add($"    public Task<{spec.ResultName}> HandleAsync(");
                lines.Add($"        {spec.MessageName} query,");
                lines.Add("        CancellationToken cancellationToken = default) =>");
            }
            lines.Add("        ExecuteAsync(query, cancellationToken);");
            lines.Add("");
            lines.Add("    /// <summary>");
            lines.Add("    ///     Executes the query; implemented by the hand-written handler companion");
            lines.Add("    ///     because the record sets <c>customHandler: true</c>.");
            lines.Add("    /// </summary>");
            lines.Add("    /// <param name=\"query\">The query to handle.</param>");
            lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
            lines.Add("    /// <returns>The query result.</returns>");
            lines.AddRange(SyncNaming.WrapArguments(
                $"private partial Task<{spec.ResultName}> ExecuteAsync(",
                [$"{spec.MessageName} query", "CancellationToken cancellationToken"],
                ");",
                "    "));
        }
        else if (spec.ResultIsAsync)
        {
            lines.AddRange(SyncNaming.WrapArguments(
                $"public async Task<{spec.ResultName}> HandleAsync(",
                [$"{spec.MessageName} query", "CancellationToken cancellationToken = default"],
                ")",
                "    "));
            lines.Add("    {");
            lines.Add("        ArgumentNullException.ThrowIfNull(query);");
            lines.Add($"        return await {spec.ResultExpression}.ConfigureAwait(false);");
            lines.Add("    }");
        }
        else
        {
            lines.Add($"    public Task<{spec.ResultName}> HandleAsync({spec.MessageName} query, CancellationToken cancellationToken = default)");
            lines.Add("    {");
            lines.Add("        ArgumentNullException.ThrowIfNull(query);");
            lines.Add($"        return Task.FromResult({spec.ResultExpression});");
            lines.Add("    }");
        }

        lines.Add("}");
        TrimRenderedUsings(lines, spec.AppNamespace);

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Whether a type declaration names a method.</summary>
    /// <param name="declaration">The type declaration to search.</param>
    /// <param name="methodName">The method name to find.</param>
    /// <returns>True when a method with that name is declared; otherwise false.</returns>
    private static bool HasMethod(TypeDeclarationSyntax declaration, string methodName) =>
        declaration.Members.OfType<MethodDeclarationSyntax>().Any(method => method.Identifier.ValueText == methodName);

    /// <summary>The simple name of one base type syntax, through qualification.</summary>
    /// <param name="type">The base type syntax.</param>
    /// <returns>The simple type name.</returns>
    private static string SimpleNameOf(TypeSyntax type) => type switch
    {
        GenericNameSyntax generic => generic.Identifier.ValueText,
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        QualifiedNameSyntax qualified => SimpleNameOf(qualified.Right),
        _ => "",
    };

    /// <summary>The first generic argument text of one base type syntax, or null when it carries none.</summary>
    /// <param name="type">The base type syntax.</param>
    /// <returns>The first argument text, or null.</returns>
    private static string? FirstArgumentOf(TypeSyntax type) =>
        type is GenericNameSyntax generic && generic.TypeArgumentList.Arguments.Count > 0
            ? generic.TypeArgumentList.Arguments[0].ToString()
            : null;

    /// <summary>Renders the minimal partial handler shell for a <c>customHandler: true</c> query whose shape is non-declarative: the shell implements <c>IQueryHandler</c>, forwards <c>HandleAsync</c> to <c>ExecuteAsync</c>, and leaves constructor dependencies and <c>ExecuteAsync</c> to the hand-written companion.</summary>
    /// <param name="recordId">The use-case record identifier.</param>
    /// <param name="summary">The XML summary text for the generated handler.</param>
    /// <param name="appNamespace">The C# namespace of the handler.</param>
    /// <param name="inputsNamespace">The C# namespace declaring the query message.</param>
    /// <param name="outputsNamespace">The C# namespace declaring the query result.</param>
    /// <param name="handlerName">The handler type name.</param>
    /// <param name="messageName">The query message type name.</param>
    /// <param name="resultName">The query result type name.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    private static string RenderCustomShellDotnet(
        string recordId,
        string summary,
        string appNamespace,
        string inputsNamespace,
        string outputsNamespace,
        string handlerName,
        string messageName,
        string resultName)
    {
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "LiteBus.Queries.Abstractions",
            "System.Threading",
            "System.Threading.Tasks",
        };
        if (!string.IsNullOrWhiteSpace(inputsNamespace))
        {
            usings.Add(inputsNamespace);
        }

        if (!string.IsNullOrWhiteSpace(outputsNamespace))
        {
            usings.Add(outputsNamespace);
        }

        usings.Remove(appNamespace);
        var lines = new List<string>(SyncNaming.FileHeaderLines());
        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {appNamespace};");
        lines.Add("");
        lines.AddRange(SyncNaming.XmlDocLines(summary.Length > 0 ? summary : recordId, ""));
        lines.Add(SyncNaming.ImplementsLine(recordId));
        var classDeclaration = $"internal sealed partial class {handlerName} : IQueryHandler<{messageName}, {resultName}>";
        if (classDeclaration.Length <= 140)
        {
            lines.Add(classDeclaration);
        }
        else
        {
            lines.Add($"internal sealed partial class {handlerName}");
            lines.Add($"    : IQueryHandler<{messageName}, {resultName}>");
        }

        lines.Add("{");
        lines.Add("    /// <inheritdoc />");
        var handleDeclaration = $"    public Task<{resultName}> HandleAsync({messageName} query, CancellationToken cancellationToken = default) =>";
        if (handleDeclaration.Length <= 140)
        {
            lines.Add(handleDeclaration);
        }
        else
        {
            lines.Add($"    public Task<{resultName}> HandleAsync(");
            lines.Add($"        {messageName} query,");
            lines.Add("        CancellationToken cancellationToken = default) =>");
        }

        lines.Add("        ExecuteAsync(query, cancellationToken);");
        lines.Add("");
        lines.Add("    /// <summary>");
        lines.Add("    ///     Executes the query; implemented by the hand-written handler companion");
        lines.Add("    ///     because the record sets <c>customHandler: true</c>.");
        lines.Add("    /// </summary>");
        lines.Add("    /// <param name=\"query\">The query to handle.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>The query result.</returns>");
        lines.AddRange(SyncNaming.WrapArguments(
            $"private partial Task<{resultName}> ExecuteAsync(",
            [$"{messageName} query", "CancellationToken cancellationToken"],
            ");",
            "    "));
        lines.Add("}");
        return SyncNaming.JoinLines(lines);
    }

    /// <summary>
    ///     Renders one query handler as C#: the header, the dialect usings, and one
    ///     <c>internal sealed class</c> implementing <c>IQueryHandler</c> over an explicit
    ///     constructor-injected read context or query session. The body applies the identity
    ///     predicate or the mapped filters, slices the page for ListPaged, and projects each
    ///     row to the result. A <c>customHandler: true</c> specification renders a partial class
    ///     whose <c>HandleAsync</c> delegates to the declared <c>private partial Task&lt;{Result}&gt; ExecuteAsync(...)</c> hook.
    /// </summary>
    /// <param name="spec">The resolved handler specification.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(QueryHandlerSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        var efCore = IsEfCore(spec.Dialect);
        var cursorHelpers = spec.PagingStyle == "opaque-cursor" && spec.CursorInputProperty is not null;
        var root = spec.AppNamespace.Split('.')[0];
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "LiteBus.Queries.Abstractions",
            "System",
            "System.Collections.Generic",
            "System.Linq",
            "System.Threading",
            "System.Threading.Tasks",
            spec.InputsNamespace,
            spec.OutputsNamespace,
            spec.SourceNamespace,
        };

        foreach (var extraUsing in spec.ExtraUsings)
        {
            usings.Add(extraUsing);
        }

        if (spec.NotFoundNamespace is { Length: > 0 })
        {
            usings.Add(spec.NotFoundNamespace);
        }

        if (efCore)
        {
            var needsEfCoreUsing = !spec.UseReadQuery
                || (spec.Shape == "read-by-id" ? !spec.UseLoadFirstOrDefault : !spec.UseLoadList);

            if (needsEfCoreUsing)
            {
                usings.Add("Microsoft.EntityFrameworkCore");
            }

            usings.Add(spec.ReadContextNamespace is { Length: > 0 } rcNs ? rcNs : root + ".Platform.Persistence");

            if (spec.ReadHelperUsings is { Count: > 0 } helperUsings)
            {
                foreach (var helperUsing in helperUsings)
                {
                    usings.Add(helperUsing);
                }
            }
        }
        else
        {
            usings.Add("Marten");
        }

        if (cursorHelpers)
        {
            usings.Add("System.Globalization");
            usings.Add("System.Text");
        }

        usings.Remove(spec.AppNamespace);
        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {spec.AppNamespace};");
        lines.Add("");
        lines.AddRange(SyncNaming.XmlDocLines(spec.Summary.Length > 0 ? spec.Summary : spec.RecordId, ""));
        lines.Add(SyncNaming.ImplementsLine(spec.RecordId));
        var classDeclaration = spec.CustomHandler
            ? $"internal sealed partial class {spec.HandlerName} : IQueryHandler<{spec.MessageName}, {spec.ResultName}>"
            : $"internal sealed class {spec.HandlerName} : IQueryHandler<{spec.MessageName}, {spec.ResultName}>";
        if (classDeclaration.Length <= 140)
        {
            lines.Add(classDeclaration);
        }
        else
        {
            lines.Add(spec.CustomHandler
                ? $"internal sealed partial class {spec.HandlerName}"
                : $"internal sealed class {spec.HandlerName}");
            lines.Add($"    : IQueryHandler<{spec.MessageName}, {spec.ResultName}>");
        }
        lines.Add("{");
        AddConstructor(lines, spec, efCore);
        lines.Add("");
        lines.Add("    /// <inheritdoc />");

        if (spec.CustomHandler)
        {
            var handleDeclaration = $"    public Task<{spec.ResultName}> HandleAsync({spec.MessageName} query, CancellationToken cancellationToken = default) =>";
            if (handleDeclaration.Length <= 140)
            {
                lines.Add(handleDeclaration);
            }
            else
            {
                lines.Add($"    public Task<{spec.ResultName}> HandleAsync(");
                lines.Add($"        {spec.MessageName} query,");
                lines.Add("        CancellationToken cancellationToken = default) =>");
            }
            lines.Add("        ExecuteAsync(query, cancellationToken);");
            lines.Add("");
            lines.Add("    /// <summary>");
            lines.Add("    ///     Executes the query; implemented by the hand-written handler companion");
            lines.Add("    ///     because the record sets <c>customHandler: true</c>.");
            lines.Add("    /// </summary>");
            lines.Add("    /// <param name=\"query\">The query to handle.</param>");
            lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
            lines.Add("    /// <returns>The query result.</returns>");
            lines.AddRange(SyncNaming.WrapArguments(
                $"private partial Task<{spec.ResultName}> ExecuteAsync(",
                [$"{spec.MessageName} query", "CancellationToken cancellationToken"],
                ");",
                "    "));
        }
        else
        {
            lines.AddRange(SyncNaming.WrapArguments(
                $"public async Task<{spec.ResultName}> HandleAsync(",
                [$"{spec.MessageName} query", "CancellationToken cancellationToken = default"],
                ")",
                "    "));
            lines.Add("    {");
            AddHandleBody(lines, spec);
            lines.Add("    }");
        }

        if (!spec.CustomHandler && cursorHelpers)
        {
            lines.Add("");
            AddCursorHelpers(lines, spec);
        }

        lines.Add("}");
        TrimRenderedUsings(lines, spec.AppNamespace);

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Adds the read-context or query-session field and the explicit constructor of the handler.</summary>
    /// <param name="lines">The output lines to append the members to.</param>
    /// <param name="spec">The resolved handler specification.</param>
    /// <param name="efCore">Whether the dialect reads through EF Core.</param>
    private static void AddConstructor(List<string> lines, QueryHandlerSpec spec, bool efCore)
    {
        string contextType;
        string fieldName;
        string parameterName;
        string role;

        if (efCore)
        {
            contextType = "IReadDbContext";
            fieldName = "_readContext";
            parameterName = "readContext";
            role = "read database context";
        }
        else
        {
            contextType = "IQuerySession";
            fieldName = "_queries";
            parameterName = "queries";
            role = "Marten query session";
        }

        lines.Add($"    /// <summary>The {role} the handler projects through.</summary>");
        lines.Add($"    private readonly {contextType} {fieldName};");
        lines.Add("");
        var constructorSummary = $"    /// <summary>Initializes a new instance of the <see cref=\"{spec.HandlerName}\"/> class.</summary>";
        if (constructorSummary.Length <= 140)
        {
            lines.Add(constructorSummary);
        }
        else
        {
            lines.Add("    /// <summary>Initializes a new instance of the");
            lines.Add($"    /// <see cref=\"{spec.HandlerName}\"/> class.</summary>");
        }
        lines.Add($"    /// <param name=\"{parameterName}\">The {role}.</param>");
        var constructorLine = $"    public {spec.HandlerName}({contextType} {parameterName})";
        if (constructorLine.Length <= 140)
        {
            lines.Add(constructorLine);
        }
        else
        {
            lines.Add($"    public {spec.HandlerName}(");
            lines.Add($"        {contextType} {parameterName})");
        }
        lines.Add("    {");
        lines.Add($"        {fieldName} = {parameterName} ?? throw new ArgumentNullException(nameof({parameterName}));");
        lines.Add("    }");
    }

    /// <summary>Adds the <c>HandleAsync</c> body for every dialect and shape: the null guard, the identity predicate or mapped filters, ordering with the identity tie-breaker, offset or opaque-cursor slicing, and the result projection.</summary>
    /// <param name="lines">The output lines to append the body to.</param>
    /// <param name="spec">The resolved handler specification.</param>
    private static void AddHandleBody(List<string> lines, QueryHandlerSpec spec)
    {
        var rowVariable = SyncNaming.Camel(spec.SourceType);

        lines.Add("        ArgumentNullException.ThrowIfNull(query);");

        if (spec.Shape == "list-paged")
        {
            AddLimitLines(lines, spec);
        }

        AddEmptyInShortCircuits(lines, spec);

        if (IsEfCore(spec.Dialect))
        {
            var sourceExpr = spec.UseReadQuery
                ? $"_readContext.Query<{spec.SourceType}>()"
                : $"_readContext.Set<{spec.SourceType}>().AsNoTracking()";
            lines.Add($"        var source = {sourceExpr};");
        }
        else
        {
            lines.Add($"        IMartenQueryable<{spec.SourceType}> source = _queries.Query<{spec.SourceType}>();");
        }

        if (spec.Shape == "read-by-id")
        {
            lines.Add($"        source = source.Where(candidate => candidate.{spec.IdentityMember.Property} == query.{spec.IdentifyingInputProperty});");
        }

        AddQueryableFilters(lines, spec, spec.Filters);

        if (spec.Shape == "read-by-id")
        {
            var loadFirstMethod = spec.UseLoadFirstOrDefault ? "LoadFirstOrDefaultAsync" : "FirstOrDefaultAsync";
            lines.Add($"        var {rowVariable} = await source.{loadFirstMethod}(cancellationToken).ConfigureAwait(false);");

            lines.Add($"        if ({rowVariable} is null)");
            lines.Add("        {");
            lines.Add($"            throw new {spec.NotFoundException}();");
            lines.Add("        }");
            lines.Add("");
            AddReturnLines(lines, spec, rowVariable, isRow: false);
            return;
        }

        var loadListMethod = spec.UseLoadList ? "LoadListAsync" : "ToListAsync";

        if (spec.Shape == "list-unpaged")
        {
            lines.Add($"        var rows = await source.{loadListMethod}(cancellationToken).ConfigureAwait(false);");
        }
        else
        {
            var method = spec.OrderDescending ? "OrderByDescending" : "OrderBy";
            lines.Add($"        source = source.{method}(candidate => candidate.{spec.OrderMember!.Property}).ThenBy(candidate => candidate.{spec.IdentityMember.Property});");

            if (spec.PagingStyle == "opaque-cursor" && spec.CursorInputProperty is not null)
            {
                AddCursorLines(lines, spec, "source");
            }

            if (spec.PagingStyle == "opaque-cursor")
            {
                lines.Add($"        var rows = await source.Take(limit + 1).{loadListMethod}(cancellationToken).ConfigureAwait(false);");
                lines.Add("        if (rows.Count > limit)");
                lines.Add("        {");
                lines.Add("            rows.RemoveAt(rows.Count - 1);");
                lines.Add("        }");
            }
            else
            {
                lines.Add($"        var rows = await source{SkipTakeOf(spec)}.{loadListMethod}(cancellationToken).ConfigureAwait(false);");
            }
        }

        lines.Add("");
        AddReturnLines(lines, spec, "rows", isRow: true);
    }

    /// <summary>The offset slicing chain of one ListPaged handler: <c>.Skip(offset).Take(limit)</c> with a declared offset input, else <c>.Take(limit)</c>.</summary>
    /// <param name="spec">The resolved handler specification.</param>
    /// <returns>The slicing chain text.</returns>
    private static string SkipTakeOf(QueryHandlerSpec spec) =>
        spec.OffsetInputProperty is not null ? ".Skip(offset).Take(limit)" : ".Take(limit)";

    /// <summary>Adds the limit and offset locals of one ListPaged handler: the declared limit input clamped to the maximum, else the default limit constant.</summary>
    /// <param name="lines">The output lines to append the locals to.</param>
    /// <param name="spec">The resolved handler specification.</param>
    private static void AddLimitLines(List<string> lines, QueryHandlerSpec spec)
    {
        if (spec.LimitInputProperty is { } limitProperty)
        {
            lines.Add(spec.LimitInputRequired
                ? $"        var limit = Math.Min(query.{limitProperty}, {spec.MaxLimit});"
                : $"        var limit = Math.Min(query.{limitProperty} ?? {spec.DefaultLimit}, {spec.MaxLimit});");
        }
        else
        {
            lines.Add($"        const int limit = {spec.DefaultLimit};");
        }

        if (spec.PagingStyle == "offset" && spec.OffsetInputProperty is { } offsetProperty)
        {
            lines.Add(spec.OffsetInputRequired
                ? $"        var offset = query.{offsetProperty};"
                : $"        var offset = query.{offsetProperty} ?? 0;");
        }
    }

    /// <summary>Adds the empty <c>in</c>-list short-circuits before any query on either dialect: an empty list result for a list shape, the not-found exception for ReadById, so an empty filter list never reaches the database.</summary>
    /// <param name="lines">The output lines to append the guards to.</param>
    /// <param name="spec">The resolved handler specification.</param>
    private static void AddEmptyInShortCircuits(List<string> lines, QueryHandlerSpec spec)
    {
        foreach (var filter in spec.Filters.Where(candidate => candidate.IsList))
        {
            lines.Add($"        if (query.{filter.InputProperty} is {{ Count: 0 }})");
            lines.Add("        {");

            if (spec.Shape is "list-paged" or "list-unpaged")
            {
                var emptyResult = string.Equals(spec.RecordStyle, "init-properties", StringComparison.Ordinal)
                    && spec.ListFieldProperty is { Length: > 0 }
                    ? $"new {spec.ResultName} {{ {spec.ListFieldProperty} = [] }}"
                    : $"new {spec.ResultName}([])";
                lines.Add($"            return {emptyResult};");
            }
            else
            {
                lines.Add($"            throw new {spec.NotFoundException}();");
            }

            lines.Add("        }");
            lines.Add("");
        }
    }

    /// <summary>Adds the queryable filter assignments of one handler body: unconditional for a required input, guarded on presence for an optional input.</summary>
    /// <param name="lines">The output lines to append the assignments to.</param>
    /// <param name="spec">The resolved handler specification.</param>
    /// <param name="filters">The filters to apply before materialization.</param>
    private static void AddQueryableFilters(List<string> lines, QueryHandlerSpec spec, IReadOnlyList<FilterMap> filters)
    {
        foreach (var filter in filters)
        {
            var expr = PredicateExpr(spec, filter);

            if (filter.Required)
            {
                lines.Add($"        source = source.Where(candidate => {expr});");
                continue;
            }

            var guard = filter.IsList
                ? $"query.{filter.InputProperty} is {{ Count: > 0 }}"
                : $"query.{filter.InputProperty} is not null";
            lines.Add($"        if ({guard})");
            lines.Add("        {");
            lines.Add($"            source = source.Where(candidate => {expr});");
            lines.Add("        }");
        }
    }

    /// <summary>The boolean predicate of one filter over a <c>candidate</c> row: a Marten closed-set state reads through <c>MatchesSql(DocumentSql.StateIs*)</c>, an EF Core state reads through its <c>Code</c> when the input is text, and every other filter is an equality or an <c>in</c>-list containment.</summary>
    /// <param name="spec">The resolved handler specification.</param>
    /// <param name="filter">The filter to state.</param>
    /// <returns>The predicate expression text.</returns>
    private static string PredicateExpr(QueryHandlerSpec spec, FilterMap filter)
    {
        if (IsMarten(spec.Dialect) && filter.IsState)
        {
            var value = filter.InputScalarType == "string"
                ? $"query.{filter.InputProperty}"
                : filter.IsList
                    ? $"query.{filter.InputProperty}.Select(state => state.Code)"
                    : $"query.{filter.InputProperty}.Code";
            return filter.IsList
                ? $"candidate.MatchesSql(DocumentSql.StateIsAnyOf({value}))"
                : $"candidate.MatchesSql(DocumentSql.StateIs({value}))";
        }

        if (filter.IsState)
        {
            var member = filter.InputScalarType == "string" ? "candidate.State.Code" : "candidate.State";
            return filter.IsList
                ? $"query.{filter.InputProperty}.Contains({member})"
                : $"{member} == query.{filter.InputProperty}";
        }

        if (filter.FromCodeType is { Length: > 0 } fromCodeType)
        {
            return filter.IsList
                ? $"query.{filter.InputProperty}.Select(value => {fromCodeType}.FromCode(value)).Contains(candidate.{filter.MemberProperty})"
                : $"candidate.{filter.MemberProperty} == {fromCodeType}.FromCode(query.{filter.InputProperty})";
        }

        return filter.IsList
            ? $"query.{filter.InputProperty}.Contains(candidate.{filter.MemberProperty})"
            : $"candidate.{filter.MemberProperty} == query.{filter.InputProperty}";
    }

    /// <summary>Adds the opaque-cursor keyset predicate over one ordered query or loaded row sequence: rows strictly past the decoded cursor order value in paging direction, or tied with an ascending identity.</summary>
    /// <param name="lines">The output lines to append the predicate to.</param>
    /// <param name="spec">The resolved handler specification.</param>
    /// <param name="targetVariable">The query or row sequence variable the predicate filters.</param>
    private static void AddCursorLines(List<string> lines, QueryHandlerSpec spec, string targetVariable)
    {
        var order = spec.OrderMember!;
        var comparison = spec.OrderDescending ? "<" : ">";
        var identityAccess = spec.IdentityMember.Property
            + (spec.IdentityMember.CSharpType.TrimEnd('?') == "Guid" ? "" : ".Value");
        lines.Add($"        if (!string.IsNullOrEmpty(query.{spec.CursorInputProperty}))");
        lines.Add("        {");
        lines.Add($"            var (cursorOrder, cursorId) = DecodeCursor(query.{spec.CursorInputProperty});");
        lines.Add($"            {targetVariable} = {targetVariable}.Where(candidate => candidate.{order.Property}.CompareTo(cursorOrder) {comparison} 0 || (candidate.{order.Property}.CompareTo(cursorOrder) == 0 && candidate.{identityAccess}.CompareTo(cursorId) > 0));");
        lines.Add("        }");
    }

    /// <summary>Adds the cursor helpers of one opaque-cursor handler: the Base64 decode of the order value and identity, and the typed parse of the order value.</summary>
    /// <param name="lines">The output lines to append the helpers to.</param>
    /// <param name="spec">The resolved handler specification.</param>
    private static void AddCursorHelpers(List<string> lines, QueryHandlerSpec spec)
    {
        var orderType = spec.OrderMember!.CSharpType.TrimEnd('?');
        lines.Add("    /// <summary>Decodes an opaque cursor into its order value and row identity.</summary>");
        lines.Add($"    private static ({orderType} Order, Guid Id) DecodeCursor(string cursor)");
        lines.Add("    {");
        lines.Add("        var parts = Encoding.UTF8.GetString(Convert.FromBase64String(cursor)).Split('|', 2);");
        lines.Add("        return (ParseCursorOrder(parts[0]), Guid.Parse(parts[1]));");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Parses the order value of an opaque cursor.</summary>");
        lines.Add($"    private static {orderType} ParseCursorOrder(string text) => {ParseCursorOrderExpr(orderType)};");
    }

    /// <summary>The parse expression of one order value type in an opaque cursor.</summary>
    /// <param name="orderType">The C# type text of the order member.</param>
    /// <returns>The parse expression text.</returns>
    private static string ParseCursorOrderExpr(string orderType) => orderType switch
    {
        "int" => "int.Parse(text, CultureInfo.InvariantCulture)",
        "decimal" => "decimal.Parse(text, CultureInfo.InvariantCulture)",
        "bool" => "bool.Parse(text)",
        "DateOnly" => "DateOnly.Parse(text, CultureInfo.InvariantCulture)",
        "DateTimeOffset" => "DateTimeOffset.Parse(text, CultureInfo.InvariantCulture)",
        "Guid" => "Guid.Parse(text)",
        _ => "text",
    };

    /// <summary>Adds the return lines projecting the loaded row or page into the result: positional unless the declared record style is <c>init-properties</c>, matching the message renderer constructor rule. A flattened list projects with <c>SelectMany</c> over its child collection after the parent page loads.</summary>
    /// <param name="lines">The output lines to append the return to.</param>
    /// <param name="spec">The resolved handler specification.</param>
    /// <param name="rowVariable">The loaded row variable, or the page variable for ListPaged.</param>
    /// <param name="isRow">Whether the projection builds one row record per page entry.</param>
    private static void AddReturnLines(List<string> lines, QueryHandlerSpec spec, string rowVariable, bool isRow)
    {
        var useInit = UseInitStyle(spec.RecordStyle);

        if (!isRow && !useInit)
        {
            var args = string.Join(", ", spec.Outputs.Select(output => ExprOf(output, RootOf(output, rowVariable), 0, spec.RecordStyle)));
            lines.Add($"        return new {spec.ResultName}({args});");
            return;
        }

        if (!isRow)
        {
            lines.Add($"        return new {spec.ResultName}");
            lines.Add("        {");

            foreach (var output in spec.Outputs)
            {
                lines.Add($"            {ScaffoldNaming.PropertyName(output.FieldName)} = {ExprOf(output, RootOf(output, rowVariable), 0, spec.RecordStyle)},");
            }

            lines.Add("        };");
            return;
        }

        var outerInit = string.Equals(spec.RecordStyle, "init-properties", StringComparison.Ordinal)
            && spec.ListFieldProperty is { Length: > 0 };

        if (spec.FlattenCollectionProperty is { Length: > 0 } flattenCollection)
        {
            var rowConstruction = useInit
                ? InitConstructionOf(spec.RowTypeName!, spec.Outputs, output => RootOf(output, "candidate"), 1, spec.RecordStyle)
                : PositionalConstructionOf(spec.RowTypeName!, spec.Outputs, output => RootOf(output, "candidate"), 1, spec.RecordStyle);
            var flattened = $"{rowVariable}.SelectMany(candidate => candidate.{flattenCollection} ?? [], (candidate, child) => {rowConstruction}).ToList()";

            if (outerInit)
            {
                lines.Add($"        return new {spec.ResultName}");
                lines.Add("        {");
                lines.Add($"            {spec.ListFieldProperty} = {flattened},");
                lines.Add("        };");
            }
            else
            {
                lines.Add($"        return new {spec.ResultName}({flattened});");
            }

            return;
        }

        if (!useInit && !outerInit)
        {
            var args = string.Join(", ", spec.Outputs.Select(output => ExprOf(output, "candidate", 0, spec.RecordStyle)));
            lines.Add($"        return new {spec.ResultName}({rowVariable}.Select(candidate => new {spec.RowTypeName}({args})).ToList());");
            return;
        }

        if (!useInit && outerInit)
        {
            var args = string.Join(", ", spec.Outputs.Select(output => ExprOf(output, "candidate", 0, spec.RecordStyle)));
            lines.Add($"        return new {spec.ResultName}");
            lines.Add("        {");
            lines.Add($"            {spec.ListFieldProperty} = {rowVariable}.Select(candidate => new {spec.RowTypeName}({args})).ToList(),");
            lines.Add("        };");
            return;
        }

        if (outerInit)
        {
            lines.Add($"        return new {spec.ResultName}");
            lines.Add("        {");
            lines.Add($"            {spec.ListFieldProperty} = {rowVariable}.Select(candidate => new {spec.RowTypeName}");
            lines.Add("            {");

            foreach (var output in spec.Outputs)
            {
                lines.Add($"                {ScaffoldNaming.PropertyName(output.FieldName)} = {ExprOf(output, "candidate", 0, spec.RecordStyle)},");
            }

            lines.Add("            }).ToList(),");
            lines.Add("        };");
            return;
        }

        lines.Add($"        return new {spec.ResultName}(");
        lines.Add($"            {rowVariable}.Select(candidate => new {spec.RowTypeName}");
        lines.Add("            {");

        foreach (var output in spec.Outputs)
        {
            lines.Add($"                {ScaffoldNaming.PropertyName(output.FieldName)} = {ExprOf(output, "candidate", 0, spec.RecordStyle)},");
        }

        lines.Add("            }).ToList());");
    }

    /// <summary>Whether a message, result, or part record uses init properties instead of positional parameters, matching <see cref="UseCaseMessagesRenderer" />: only an explicit <c>init-properties</c> record style selects init construction.</summary>
    /// <param name="recordStyle">The declared <c>use-case-messages</c> record style, or null when the record states none, which constructs positionally.</param>
    /// <returns>True when the record style is <c>init-properties</c>; otherwise false for positional parameters.</returns>
    private static bool UseInitStyle(string? recordStyle) =>
        string.Equals(recordStyle, "init-properties", StringComparison.Ordinal);

    /// <summary>The lambda root one output field reads from: the child in a flattened row, else the candidate root the caller names.</summary>
    /// <param name="output">The mapped output field.</param>
    /// <param name="candidateRoot">The parent-row root the caller names.</param>
    /// <returns>The root the field access starts from.</returns>
    private static string RootOf(OutputFieldMap output, string candidateRoot) =>
        output.AccessRoot == "child" ? "child" : candidateRoot;

    /// <summary>The projection expression of one mapped output field read from one root: a direct member read for a scalar, a positional or object-initializer part for a nested object matching <paramref name="recordStyle" />, and a <c>Select</c> over the child collection for a child-list field.</summary>
    /// <param name="output">The mapped output field.</param>
    /// <param name="root">The access root the field reads from.</param>
    /// <param name="depth">The child-collection nesting depth, naming each <c>Select</c> lambda variable.</param>
    /// <param name="recordStyle">The declared <c>use-case-messages</c> record style, or null when the record states none, which constructs positionally.</param>
    /// <returns>The projection expression text.</returns>
    private static string ExprOf(OutputFieldMap output, string root, int depth, string? recordStyle)
    {
        if (output.Kind == "nested")
        {
            var access = $"{root}.{output.MemberProperty}";
            var construction = UseInitStyle(recordStyle)
                ? InitConstructionOf(output.NestedTypeName!, output.Children!, _ => access, depth, recordStyle)
                : PositionalConstructionOf(output.NestedTypeName!, output.Children!, _ => access, depth, recordStyle);
            return output.Required ? construction : $"{access} is null ? null : {construction}";
        }

        if (output.Kind == "child-list")
        {
            var variable = depth == 0 ? "child" : $"child{depth}";
            var construction = UseInitStyle(recordStyle)
                ? InitConstructionOf(output.NestedTypeName!, output.Children!, _ => variable, depth + 1, recordStyle)
                : PositionalConstructionOf(output.NestedTypeName!, output.Children!, _ => variable, depth + 1, recordStyle);
            return $"({root}.{output.MemberProperty} ?? []).Select({variable} => {construction}).ToList()";
        }

        return $"{root}.{output.MemberProperty}{output.Suffix}";
    }

    /// <summary>The positional construction of one part record from its mapped fields.</summary>
    /// <param name="typeName">The part record type name.</param>
    /// <param name="outputs">The mapped fields of the part, in record order.</param>
    /// <param name="rootOf">The access root of each field.</param>
    /// <param name="depth">The child-collection nesting depth, naming each <c>Select</c> lambda variable.</param>
    /// <param name="recordStyle">The declared <c>use-case-messages</c> record style, or null when the record states none, which constructs positionally.</param>
    /// <returns>The construction expression text.</returns>
    private static string PositionalConstructionOf(
        string typeName,
        IReadOnlyList<OutputFieldMap> outputs,
        Func<OutputFieldMap, string> rootOf,
        int depth,
        string? recordStyle)
    {
        var args = string.Join(", ", outputs.Select(output => ExprOf(output, rootOf(output), depth, recordStyle)));
        return $"new {typeName}({args})";
    }

    /// <summary>The object-initializer construction of one part record from its mapped fields.</summary>
    /// <param name="typeName">The part record type name.</param>
    /// <param name="outputs">The mapped fields of the part, in record order.</param>
    /// <param name="rootOf">The access root of each field.</param>
    /// <param name="depth">The child-collection nesting depth, naming each <c>Select</c> lambda variable.</param>
    /// <param name="recordStyle">The declared <c>use-case-messages</c> record style, or null when the record states none, which constructs positionally.</param>
    /// <returns>The construction expression text.</returns>
    private static string InitConstructionOf(
        string typeName,
        IReadOnlyList<OutputFieldMap> outputs,
        Func<OutputFieldMap, string> rootOf,
        int depth,
        string? recordStyle)
    {
        var assignments = string.Join(", ", outputs.Select(output =>
            $"{ScaffoldNaming.PropertyName(output.FieldName)} = {ExprOf(output, rootOf(output), depth, recordStyle)}"));
        return $"new {typeName} {{ {assignments} }}";
    }
}

/// <summary>The query-handler part of the sync plan: collects generated handler partials when linked.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated query handler partials when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    /// <param name="warnings">The non-blocking warning list.</param>
    static partial void CollectQueryHandlers(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors, List<string> warnings) =>
        QueryHandlersRenderer.Collect(model, target, files, errors, warnings);
}
#pragma warning restore SA1402
