using System.Collections.Generic;
using __NAMESPACE__.Platform.Http;

namespace __NAMESPACE__.Platform.Http.OpenApi;

/// <summary>One published host operation the sync writes at compile time: its operation id and the endpoint metadata its transformers publish.</summary>
/// <param name="OperationId">The PascalCase OpenAPI operation identifier.</param>
/// <param name="UseCaseId">The canonical identifier of the use case the operation runs.</param>
/// <param name="Kind">The use-case kind, such as <c>command</c> or <c>query</c>.</param>
/// <param name="Permissions">The permission identifiers the operation requires.</param>
/// <param name="Refusals">The refusals the operation declares.</param>
/// <param name="Invalidates">The query use-case identifiers the operation invalidates on success.</param>
public sealed record LiteSpecHostOperation(
    string OperationId,
    string UseCaseId,
    string Kind,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<LiteSpecRefusal> Refusals,
    IReadOnlyList<string> Invalidates);

/// <summary>One closed set the sync publishes as a named code component: its set name, module, record anchor, codes, nullability and CLR type full name.</summary>
/// <param name="Name">The declared closed-set name.</param>
/// <param name="Module">The owning module name used to disambiguate colliding component names.</param>
/// <param name="Anchor">The LiteSpec record anchor for the closed set.</param>
/// <param name="Values">The ordered wire codes of the closed set.</param>
/// <param name="Nullable">Whether references to the closed set allow <c>null</c>.</param>
/// <param name="TypeFullName">The CLR full type name of the closed set, or <c>null</c> when unbound.</param>
public sealed record LiteSpecClosedSet(
    string Name,
    string Module,
    string Anchor,
    IReadOnlyList<string> Values,
    bool Nullable,
    string? TypeFullName);

/// <summary>
/// The compile-time registry of the host's published operations, closed sets and refusal codes.
/// <c>litespec sync</c> writes this file from the records; the OpenAPI transformers read it here
/// instead of walking assemblies or guessing from namespaces.
/// </summary>
/// <follows>litespec/packs/dotnet/api#register-openapi-schema-transformers-in-platform</follows>
public static class LiteSpecHostOperations
{
    /// <summary>Gets every published host operation.</summary>
    public static IReadOnlyList<LiteSpecHostOperation> Operations { get; } = [];

    /// <summary>Gets every closed set published as a named code component.</summary>
    public static IReadOnlyList<LiteSpecClosedSet> ClosedSets { get; } = [];

    /// <summary>Gets every declared refusal code the document publishes as the RefusalCode enum.</summary>
    public static IReadOnlyList<string> RefusalCodes { get; } = [];
}
