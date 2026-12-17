using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using __NAMESPACE__.Platform.Http;

namespace __NAMESPACE__.Platform.Http.OpenApi;

/// <summary>Publishes each use-case operation with its use-case, kind, permission, refusal and invalidation extensions from its endpoint metadata.</summary>
/// <follows>litespec/core/backend-api#name-the-use-case-on-every-published-operation</follows>
internal sealed class UseCaseOperationTransformer : IOpenApiOperationTransformer
{
    /// <summary>The extension that names the use case an operation implements.</summary>
    private const string UseCaseExtensionName = "x-litespec-use-case";

    /// <summary>The extension that names the use-case kind an operation implements.</summary>
    private const string KindExtensionName = "x-litespec-kind";

    /// <summary>The extension that lists the permissions an operation requires.</summary>
    private const string PermissionsExtensionName = "x-litespec-permissions";

    /// <summary>The extension that lists the refusals an operation declares.</summary>
    private const string RefusalsExtensionName = "x-litespec-refusals";

    /// <summary>The extension that lists the query use cases a command invalidates.</summary>
    private const string InvalidatesExtensionName = "x-litespec-invalidates";

    /// <summary>Creates the transformer.</summary>
    public UseCaseOperationTransformer()
    {
    }

    /// <summary>Sets the PascalCase operation name and the LiteSpec extensions of one operation from its endpoint metadata, else from the compile-time host registry.</summary>
    /// <param name="operation">The operation being published.</param>
    /// <param name="context">The transformer context, carrying the endpoint metadata of the mapped route.</param>
    /// <param name="cancellationToken">The token to cancel the operation.</param>
    /// <returns>A completed task.</returns>
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        if (operation.OperationId is not { Length: > 0 } operationId)
        {
            return Task.CompletedTask;
        }

        var pascal = PascalCase(operationId);
        operation.OperationId = pascal;
        var metadata = MetadataOf(context) ?? HostMetadataOf(pascal);
        if (metadata is null)
        {
            return Task.CompletedTask;
        }

        operation.Extensions ??= new Dictionary<string, IOpenApiExtension>(StringComparer.Ordinal);
        operation.Extensions[UseCaseExtensionName] = new JsonNodeExtension(JsonValue.Create(metadata.UseCaseId)!);
        operation.Extensions[KindExtensionName] = new JsonNodeExtension(JsonValue.Create(metadata.Kind)!);
        operation.Extensions[PermissionsExtensionName] = new JsonNodeExtension(StringArrayOf(metadata.Permissions));
        operation.Extensions[RefusalsExtensionName] = new JsonNodeExtension(RefusalsArrayOf(metadata.Refusals));
        if (metadata.Invalidates.Count > 0)
        {
            operation.Extensions[InvalidatesExtensionName] = new JsonNodeExtension(StringArrayOf(metadata.Invalidates));
        }

        return Task.CompletedTask;
    }

    /// <summary>The endpoint metadata the mapped route carries, or null when the route attaches none.</summary>
    /// <param name="context">The transformer context of the operation being published.</param>
    /// <returns>The attached metadata, or null.</returns>
    private static LiteSpecEndpointMetadata? MetadataOf(OpenApiOperationTransformerContext context) =>
        context.Description?.ActionDescriptor.EndpointMetadata?.OfType<LiteSpecEndpointMetadata>().FirstOrDefault();

    /// <summary>The endpoint metadata the compile-time host registry publishes for one operation id, or null when the registry names none.</summary>
    /// <param name="operationId">The PascalCase operation id.</param>
    /// <returns>The registered metadata, or null.</returns>
    private static LiteSpecEndpointMetadata? HostMetadataOf(string operationId)
    {
        var host = LiteSpecHostOperations.Operations.FirstOrDefault(candidate =>
            string.Equals(candidate.OperationId, operationId, StringComparison.Ordinal));
        return host is null
            ? null
            : new LiteSpecEndpointMetadata(host.UseCaseId, host.Kind, host.Permissions, host.Refusals, host.Invalidates);
    }

    /// <summary>The JSON array of one list of strings.</summary>
    /// <param name="values">The strings to publish.</param>
    /// <returns>The array node.</returns>
    private static JsonArray StringArrayOf(IReadOnlyList<string> values) =>
        new(values.Select(value => (JsonNode?)JsonValue.Create(value)!).ToArray());

    /// <summary>The JSON array of one list of refusals, each as its code, status and category.</summary>
    /// <param name="refusals">The refusals to publish.</param>
    /// <returns>The array node.</returns>
    private static JsonArray RefusalsArrayOf(IReadOnlyList<LiteSpecRefusal> refusals) =>
        new(refusals.Select(refusal => (JsonNode)new JsonObject
        {
            ["code"] = JsonValue.Create(refusal.Code),
            ["status"] = JsonValue.Create(refusal.Status),
            ["category"] = JsonValue.Create(refusal.Category),
        }).ToArray());

    /// <summary>The PascalCase form of one operation name.</summary>
    /// <param name="value">The operation name in kebab-case, snake-case, camelCase or PascalCase.</param>
    /// <returns>The PascalCase operation name.</returns>
    private static string PascalCase(string value)
    {
        var parts = value.Split(['-', '_'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length <= 1)
        {
            return parts.Length == 0 ? value : char.ToUpperInvariant(parts[0][0]) + parts[0][1..];
        }

        return string.Concat(parts.Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
    }
}
