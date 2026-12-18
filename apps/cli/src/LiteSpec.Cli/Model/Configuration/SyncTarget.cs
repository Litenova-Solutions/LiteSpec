namespace LiteSpec.Cli.Model.Configuration;

/// <summary>
///     One file set <c>litespec sync</c> writes from the records, from an entry of the
///     <c>sync</c> list in the consumer declaration: the kind of facts, the stack to
///     write for, the folder the files go in, and optional dialect and code-generation settings.
/// </summary>
/// <param name="Kind">The record facts the target writes.</param>
/// <param name="Stack">The stack the target writes for: dotnet writes C#, svelte writes TypeScript.</param>
/// <param name="Path">The folder the target writes into, relative to the consumer root with forward slashes, with {module} or {Module} for the module name on a .NET stack.</param>
/// <param name="Namespace">The C# namespace of the synced files, with {module} or {Module} for the module name; empty when the declaration names none.</param>
/// <param name="DbContext">The optional qualified EF Core DbContext type name for <c>efcore-repositories</c> and <c>efcore-configurations</c> targets; null when omitted.</param>
/// <param name="AssertionScope">Whether a <c>scenario-harness</c> target wraps its Then assertions in an AwesomeAssertions assertion scope; false when omitted.</param>
/// <param name="Placement">Optional placement for typed-ids or use-case-messages: contracts or domain.</param>
/// <param name="Visibility">Optional accessibility for typed-ids or use-case-messages: public or internal.</param>
/// <param name="AllowNewInContracts">Optional flag controlling whether typed-ids placed in Contracts emit New().</param>
/// <param name="AccessPoliciesNamespace">Optional C# namespace holding AccessPolicies helpers for pipeline-definitions.</param>
/// <param name="PersistenceDialect">Optional persistence dialect: relational, hybrid-sqlite, marten-standard, or marten-module-store.</param>
/// <param name="SchemaPerModule">Optional flag controlling whether marten-configurations assigns a schema per module.</param>
/// <param name="MartenTenancy">Optional Marten tenancy mode: row-level or session.</param>
/// <param name="IndexStrategy">Optional Marten index strategy: index or duplicate-field.</param>
/// <param name="EndpointStyle">Optional WebApi endpoint mapping style: map or map-endpoint.</param>
/// <param name="SessionBinder">Optional session binder parameter type for webapi-transport.</param>
/// <param name="RecordStyle">Optional C# record style for use-case-messages: positional or init-properties.</param>
/// <param name="ExceptionConstructor">Optional constructor shape for domain-exceptions: parameterless, message, message-and-id, or parameterized.</param>
/// <param name="MoneyWireAmount">Optional JSON wire format of Money amounts: string or number.</param>
/// <param name="ClockAbstraction">Optional clock abstraction for command-handlers and query-handlers: time-provider, execution-context, or handled-clock.</param>
/// <param name="PagingStyle">Optional paging style for query-handlers: offset or opaque-cursor.</param>
/// <param name="PortStubPath">Optional folder pattern for external-systems generated port stubs, supporting {module} or {Module}.</param>
/// <param name="MessengerInterface">Optional messenger interface name for notifications targets (default IMessenger).</param>
/// <param name="ZodExportPattern">Optional HeyAPI Zod schema export pattern for screen-forms targets (default z{Pascal}Body).</param>
/// <param name="NotFoundException">Optional domain exception type name thrown when a target aggregate is not found.</param>
/// <param name="ActingAccountInterface">Optional marker interface name or prefix for acting-account messages.</param>
/// <param name="ActingAccountClaimInput">Optional claim input name triggering acting-account marker emission.</param>
/// <param name="ActingAccountGuidMember">Optional explicit interface member forwarding the acting account claim input as a Guid.</param>
/// <param name="RequestSuffix">Optional request DTO suffix for webapi-transport (default Request).</param>
/// <param name="ResponseSuffix">Optional response DTO suffix for webapi-transport (default Response).</param>
/// <param name="SessionIdConversion">Optional session ID conversion mode: direct or from-method.</param>
/// <param name="NullableSession">Whether webapi-transport emits a nullable session parameter with a 401 guard.</param>
/// <param name="ReturnStyle">Optional endpoint return style: results-problem or ok-only.</param>
/// <param name="BaseClass">Optional qualified repository base class for marten-repositories.</param>
/// <param name="CollectorInterface">Optional qualified collector interface for marten-repositories.</param>
/// <param name="ClassPrefix">Optional repository class prefix; empty string omits prefix.</param>
/// <param name="EmitBaseTypes">Whether marten-repositories emits module-local base types (default true).</param>
/// <param name="LoadRequiredStyle">Optional required-load style for marten-repositories: generic or factory-with-id.</param>
/// <param name="EmitStoreAll">Whether marten-repositories emits a StoreAll batch method.</param>
/// <param name="TenantParamStyle">Optional tenant parameter style for efcore-repositories: guid or typed-id.</param>
/// <param name="EraseReturnType">Optional EraseWorkspaceAsync return type for efcore-repositories: int or tuple.</param>
/// <param name="SubscriberNameAttribute">Whether reaction-dispatch emits [SubscriberName].</param>
/// <param name="SystemIdentityExpression">Optional C# expression supplying system mediation identity in reaction-dispatch.</param>
/// <param name="FromCodeHierarchy">Whether closed-sets emits abstract record hierarchies with FromCode/TryFromCode/All.</param>
/// <param name="FloorplanImport">Optional UI package import path for screen-shells floorplan primitives.</param>
/// <param name="McpCallType">Optional MCP call parameter type for mcp-tools (default McpToolCall).</param>
/// <param name="McpResultStyle">Optional MCP result style for mcp-tools: ok or json-error.</param>
/// <param name="ConnectionContextFields">Whether mcp-tools binds workspace/business fields from connection context.</param>
/// <param name="TenantFilterMode">Optional tenant filter mode for query-handlers: explicit-input (default) or ambient-context.</param>
sealed record SyncTarget(
    string Kind,
    string Stack,
    string Path,
    string Namespace,
    string? DbContext = null,
    bool AssertionScope = false,
    string? Placement = null,
    string? Visibility = null,
    bool? AllowNewInContracts = null,
    string? AccessPoliciesNamespace = null,
    string? PersistenceDialect = null,
    bool? SchemaPerModule = null,
    string? MartenTenancy = null,
    string? IndexStrategy = null,
    string? EndpointStyle = null,
    string? SessionBinder = null,
    string? RecordStyle = null,
    string? ExceptionConstructor = null,
    string? MoneyWireAmount = null,
    string? ClockAbstraction = null,
    string? PagingStyle = null,
    string? PortStubPath = null,
    string? MessengerInterface = null,
    string? ZodExportPattern = null,
    string? NotFoundException = null,
    string? ActingAccountInterface = null,
    string? ActingAccountClaimInput = null,
    string? ActingAccountGuidMember = null,
    string? RequestSuffix = null,
    string? ResponseSuffix = null,
    string? SessionIdConversion = null,
    bool NullableSession = false,
    string? ReturnStyle = null,
    string? BaseClass = null,
    string? CollectorInterface = null,
    string? ClassPrefix = null,
    bool? EmitBaseTypes = null,
    string? LoadRequiredStyle = null,
    bool EmitStoreAll = false,
    string? TenantParamStyle = null,
    string? EraseReturnType = null,
    bool SubscriberNameAttribute = false,
    string? SystemIdentityExpression = null,
    bool FromCodeHierarchy = false,
    string? FloorplanImport = null,
    string? McpCallType = null,
    string? McpResultStyle = null,
    bool ConnectionContextFields = false,
    string? TenantFilterMode = null)
{
    /// <summary>Every supported <c>sync[].kind</c> value in schema order.</summary>
    internal static readonly IReadOnlyList<string> AllowedKinds =
    [
        "refusal-codes",
        "permissions",
        "event-decisions",
        "closed-sets",
        "module-wiring",
        "cast",
        "typed-ids",
        "aggregate-states",
        "domain-events",
        "domain-exceptions",
        "marten-repositories",
        "efcore-repositories",
        "pipeline-definitions",
        "use-case-messages",
        "webapi-transport",
        "svelte-use-case-hooks",
        "calculation-examples",
        "aggregate-transitions",
        "scenario-harness",
        "efcore-configurations",
        "marten-configurations",
        "read-models",
        "contract-events",
        "rule-tables",
        "persistence-registry",
        "validators",
        "parsers",
        "settings-accessors",
        "aggregate-transition-guards",
        "mcp-tools",
        "scope-lookups",
        "read-model-projectors",
        "cross-module-readers",
        "outbox-wiring",
        "reaction-dispatch",
        "recurring-jobs",
        "telemetry-wiring",
        "scenario-tests",
        "browser-scenario-harness",
        "command-handlers",
        "query-handlers",
        "external-systems",
        "notifications",
        "screen-data-slices",
        "screen-forms",
        "screen-shells",
        "withheld-tests",
        "stored-contracts",
    ];

    /// <summary>The allowed sync kinds set for fast lookup.</summary>
    private static readonly HashSet<string> AllowedKindSet = new(AllowedKinds, StringComparer.Ordinal);

    /// <summary>Whether <paramref name="kind"/> names a supported sync target kind.</summary>
    /// <param name="kind">The candidate sync target kind.</param>
    /// <returns>True when the kind is supported; otherwise false.</returns>
    internal static bool IsKnownKind(string kind) => AllowedKindSet.Contains(kind);
}
