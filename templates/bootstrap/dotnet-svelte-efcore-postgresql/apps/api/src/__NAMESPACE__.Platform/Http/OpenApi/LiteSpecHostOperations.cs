using System.Collections.Generic;

namespace __NAMESPACE__.Platform.Http.OpenApi;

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
