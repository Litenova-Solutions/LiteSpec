namespace LiteSpec.Cli.Model.OpenApi;

/// <summary>Metadata extracted for one HTTP operation from an OpenAPI document.</summary>
/// <param name="OperationId">The OpenAPI <c>operationId</c>, or empty when omitted.</param>
/// <param name="Method">The uppercase HTTP method (GET, POST, PUT, PATCH, DELETE).</param>
/// <param name="Path">The OpenAPI route template.</param>
/// <param name="UseCaseId">The <c>x-litespec-use-case</c> identifier, or null when absent.</param>
/// <param name="Kind">The <c>x-litespec-kind</c> value (<c>command</c> or <c>query</c>), or null when absent.</param>
/// <param name="Permissions">The <c>x-litespec-permissions</c> identifiers in document order.</param>
/// <param name="Refusals">The <c>x-litespec-refusals</c> entries in document order.</param>
/// <param name="Invalidates">The <c>x-litespec-invalidates</c> query identifiers in document order.</param>
/// <param name="HasPermissionsExtension">Whether the operation explicitly carried the <c>x-litespec-permissions</c> key.</param>
/// <param name="HasRefusalsExtension">Whether the operation explicitly carried the <c>x-litespec-refusals</c> key.</param>
internal sealed record OpenApiOperationMetadata(
    string OperationId,
    string Method,
    string Path,
    string? UseCaseId,
    string? Kind,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<OpenApiRefusalMetadata> Refusals,
    IReadOnlyList<string> Invalidates,
    bool HasPermissionsExtension = false,
    bool HasRefusalsExtension = false);
