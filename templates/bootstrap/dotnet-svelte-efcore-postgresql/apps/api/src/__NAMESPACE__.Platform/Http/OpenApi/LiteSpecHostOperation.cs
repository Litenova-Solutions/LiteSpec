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
