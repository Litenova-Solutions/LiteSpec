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
/// <param name="ExceptionConstructor">Optional constructor shape for domain-exceptions: parameterless, message, or message-and-id.</param>
/// <param name="MoneyWireAmount">Optional JSON wire format of Money amounts: string or number.</param>
/// <param name="ClockAbstraction">Optional clock abstraction for command-handlers and query-handlers: time-provider, execution-context, or handled-clock.</param>
/// <param name="PagingStyle">Optional paging style for query-handlers: offset or opaque-cursor.</param>
/// <param name="PortStubPath">Optional folder pattern for external-systems generated port stubs, supporting {module} or {Module}.</param>
/// <param name="MessengerInterface">Optional messenger interface name for notifications targets (default IMessenger).</param>
/// <param name="ZodExportPattern">Optional HeyAPI Zod schema export pattern for screen-forms targets (default z{Pascal}Body).</param>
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
    string? ZodExportPattern = null);
