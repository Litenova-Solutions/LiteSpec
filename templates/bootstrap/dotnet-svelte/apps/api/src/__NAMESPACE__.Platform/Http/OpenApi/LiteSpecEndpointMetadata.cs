using System.Collections.Generic;

namespace __NAMESPACE__.Platform.Http;

/// <summary>The endpoint metadata every generated route attaches: the use case it runs and the permissions, refusals and invalidations its contract publishes.</summary>
/// <param name="UseCaseId">The canonical identifier of the use case the endpoint runs.</param>
/// <param name="Kind">The use-case kind, such as <c>command</c> or <c>query</c>.</param>
/// <param name="Permissions">The permission identifiers the operation requires.</param>
/// <param name="Refusals">The refusals the operation declares.</param>
/// <param name="Invalidates">The query use-case identifiers the operation invalidates on success.</param>
/// <follows>litespec/core/backend-api#name-the-use-case-on-every-published-operation</follows>
public sealed record LiteSpecEndpointMetadata(
    string UseCaseId,
    string Kind,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<LiteSpecRefusal> Refusals,
    IReadOnlyList<string> Invalidates);
