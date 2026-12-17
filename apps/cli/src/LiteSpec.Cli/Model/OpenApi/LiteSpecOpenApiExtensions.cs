namespace LiteSpec.Cli.Model.OpenApi;

/// <summary>
///     Canonical OpenAPI vendor-extension keys and ASP.NET Core endpoint metadata contract names
///     shared across OpenAPI transformers, <c>ApiOperationChecks</c>, <c>WebApiTransportRenderer</c>,
///     <c>SvelteHooksRenderer</c>, and browser scenario proof harnesses.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal static class LiteSpecOpenApiExtensions
{
    /// <summary>Operation extension naming the canonical use-case record identifier, such as <c>use-case/spending.submit-expense</c>.</summary>
    public const string UseCase = "x-litespec-use-case";

    /// <summary>Operation extension naming the use-case kind (<c>command</c> or <c>query</c>).</summary>
    public const string Kind = "x-litespec-kind";

    /// <summary>Operation extension listing the permission identifiers required by the use case's access grant.</summary>
    public const string Permissions = "x-litespec-permissions";

    /// <summary>Operation extension listing structured refusal entries (<c>{ code, status, category }</c>) declared on the use case.</summary>
    public const string Refusals = "x-litespec-refusals";

    /// <summary>Operation extension listing the query use-case identifiers invalidated when a command succeeds.</summary>
    public const string Invalidates = "x-litespec-invalidates";

    /// <summary>Schema extension naming the strongly typed identifier type, such as <c>ExpenseId</c>.</summary>
    public const string Id = "x-litespec-id";

    /// <summary>Schema extension naming the closed-set record anchor, such as <c>aggregate/spending.expense#state</c>.</summary>
    public const string ClosedSet = "x-litespec-closed-set";

    /// <summary>Schema extension naming the source LiteSpec record identifier of a schema component.</summary>
    public const string Record = "x-litespec-record";

    /// <summary>The canonical ASP.NET Core endpoint metadata record type name attached via <c>.WithMetadata(new LiteSpecEndpointMetadata(...))</c>.</summary>
    public const string EndpointMetadataTypeName = "LiteSpecEndpointMetadata";

    /// <summary>The canonical Platform HTTP sub-namespace holding <see cref="EndpointMetadataTypeName" />.</summary>
    /// <param name="rootNamespace">The product root namespace segment, such as <c>Claimwick</c>.</param>
    /// <returns>The Platform HTTP namespace, such as <c>Claimwick.Platform.Http</c>.</returns>
    public static string PlatformHttpNamespace(string rootNamespace) => $"{rootNamespace}.Platform.Http";
}
