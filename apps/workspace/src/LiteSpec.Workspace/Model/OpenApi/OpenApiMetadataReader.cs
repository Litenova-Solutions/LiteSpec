using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace LiteSpec.Cli.Model.OpenApi;

/// <summary>
///     Reads and caches <see cref="OpenApiMetadataIndex" /> snapshots from OpenAPI JSON files,
///     extracting every <c>x-litespec-*</c> operation and component schema extension once per
///     <see cref="ProjectModel" /> and contract file path.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal static class OpenApiMetadataReader
{
    /// <summary>HTTP operation property names recognized under OpenAPI path items.</summary>
    private static readonly HashSet<string> HttpMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        "get", "post", "put", "patch", "delete", "head", "options",
    };

    /// <summary>Per-model cache of parsed OpenAPI metadata indexes keyed by full contract path.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, ConcurrentDictionary<string, OpenApiMetadataIndex>> Cache = new();

    /// <summary>Reads and caches the OpenAPI metadata index for one contract path under a built project model.</summary>
    /// <param name="model">The built project model scoping the cache lifetime.</param>
    /// <param name="contractPath">The absolute path to the OpenAPI JSON contract file.</param>
    /// <returns>The parsed index, or <see cref="OpenApiMetadataIndex.Empty" /> when the file is missing or unreadable.</returns>
    public static OpenApiMetadataIndex ForContract(ProjectModel model, string? contractPath)
    {
        if (string.IsNullOrWhiteSpace(contractPath))
        {
            return OpenApiMetadataIndex.Empty;
        }

        var fullPath = Path.GetFullPath(contractPath);
        var perModel = Cache.GetOrCreateValue(model);
        return perModel.GetOrAdd(fullPath, static path => ReadFile(path));
    }

    /// <summary>Reads an <see cref="OpenApiMetadataIndex" /> directly from an OpenAPI JSON file on disk.</summary>
    /// <param name="path">The file path.</param>
    /// <returns>The parsed index, or <see cref="OpenApiMetadataIndex.Empty" /> when missing or invalid JSON.</returns>
    public static OpenApiMetadataIndex ReadFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return OpenApiMetadataIndex.Empty;
        }

        try
        {
            return ReadJson(File.ReadAllText(path));
        }
        catch (IOException)
        {
            return OpenApiMetadataIndex.Empty;
        }
        catch (UnauthorizedAccessException)
        {
            return OpenApiMetadataIndex.Empty;
        }
    }

    /// <summary>Parses an <see cref="OpenApiMetadataIndex" /> from raw OpenAPI JSON text.</summary>
    /// <param name="json">The raw OpenAPI JSON document text.</param>
    /// <returns>The parsed index, or <see cref="OpenApiMetadataIndex.Empty" /> when the JSON is malformed.</returns>
    public static OpenApiMetadataIndex ReadJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return OpenApiMetadataIndex.Empty;
        }

        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return OpenApiMetadataIndex.Empty;
        }

        using (document)
        {
            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
            {
                return OpenApiMetadataIndex.Empty;
            }

            var operations = new List<OpenApiOperationMetadata>();
            var byUseCase = new Dictionary<string, OpenApiOperationMetadata>(StringComparer.Ordinal);
            var byOperationId = new Dictionary<string, OpenApiOperationMetadata>(StringComparer.OrdinalIgnoreCase);

            if (root.TryGetProperty("paths", out var paths) && paths.ValueKind == JsonValueKind.Object)
            {
                foreach (var pathEntry in paths.EnumerateObject())
                {
                    if (pathEntry.Value.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    foreach (var methodEntry in pathEntry.Value.EnumerateObject())
                    {
                        if (!HttpMethods.Contains(methodEntry.Name)
                            || methodEntry.Value.ValueKind != JsonValueKind.Object)
                        {
                            continue;
                        }

                        var op = ReadOperation(pathEntry.Name, methodEntry.Name.ToUpperInvariant(), methodEntry.Value);
                        operations.Add(op);

                        if (op.UseCaseId is { Length: > 0 } && !byUseCase.ContainsKey(op.UseCaseId))
                        {
                            byUseCase.Add(op.UseCaseId, op);
                        }

                        if (op.OperationId.Length > 0 && !byOperationId.ContainsKey(op.OperationId))
                        {
                            byOperationId.Add(op.OperationId, op);
                        }
                    }
                }
            }

            var typedIds = new Dictionary<string, string>(StringComparer.Ordinal);
            var closedSets = new Dictionary<string, OpenApiClosedSetMetadata>(StringComparer.Ordinal);
            var records = new Dictionary<string, string>(StringComparer.Ordinal);

            if (root.TryGetProperty("components", out var components)
                && components.ValueKind == JsonValueKind.Object
                && components.TryGetProperty("schemas", out var schemas)
                && schemas.ValueKind == JsonValueKind.Object)
            {
                foreach (var schemaEntry in schemas.EnumerateObject())
                {
                    if (schemaEntry.Value.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    if (ReadString(schemaEntry.Value, LiteSpecOpenApiExtensions.Id) is { Length: > 0 } typedId)
                    {
                        typedIds[schemaEntry.Name] = typedId;
                    }

                    if (ReadString(schemaEntry.Value, LiteSpecOpenApiExtensions.ClosedSet) is { Length: > 0 } closedSet)
                    {
                        closedSets[schemaEntry.Name] = new OpenApiClosedSetMetadata(
                            schemaEntry.Name,
                            closedSet,
                            ReadStringArray(schemaEntry.Value, "enum"));
                    }

                    if (ReadString(schemaEntry.Value, LiteSpecOpenApiExtensions.Record) is { Length: > 0 } recordId)
                    {
                        records[schemaEntry.Name] = recordId;
                    }
                }
            }

            return new OpenApiMetadataIndex(
                operations,
                byUseCase,
                byOperationId,
                typedIds,
                closedSets,
                records);
        }
    }

    /// <summary>Reads one HTTP operation object and its <c>x-litespec-*</c> extensions.</summary>
    /// <param name="path">The OpenAPI route template.</param>
    /// <param name="method">The uppercase HTTP method.</param>
    /// <param name="node">The operation JSON object.</param>
    /// <returns>The parsed operation metadata.</returns>
    private static OpenApiOperationMetadata ReadOperation(string path, string method, JsonElement node)
    {
        var operationId = ReadString(node, "operationId") ?? "";
        var useCaseId = ReadString(node, LiteSpecOpenApiExtensions.UseCase);
        var kind = ReadString(node, LiteSpecOpenApiExtensions.Kind);
        var hasPermissions = node.TryGetProperty(LiteSpecOpenApiExtensions.Permissions, out var permissionsNode);
        var permissions = hasPermissions ? ReadStringArray(permissionsNode) : [];
        var hasRefusals = node.TryGetProperty(LiteSpecOpenApiExtensions.Refusals, out var refusalsNode);
        var refusals = hasRefusals ? ReadRefusals(refusalsNode) : [];
        var invalidates = ReadStringArray(node, LiteSpecOpenApiExtensions.Invalidates);

        return new OpenApiOperationMetadata(
            operationId,
            method,
            path,
            useCaseId,
            kind,
            permissions,
            refusals,
            invalidates,
            hasPermissions,
            hasRefusals);
    }

    /// <summary>Reads a structured <c>x-litespec-refusals</c> array supporting both object entries and bare code strings.</summary>
    /// <param name="array">The JSON array element.</param>
    /// <returns>The parsed refusal metadata entries.</returns>
    private static List<OpenApiRefusalMetadata> ReadRefusals(JsonElement array)
    {
        var entries = new List<OpenApiRefusalMetadata>();

        if (array.ValueKind != JsonValueKind.Array)
        {
            return entries;
        }

        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.GetString() is { Length: > 0 } bareCode)
            {
                entries.Add(new OpenApiRefusalMetadata(bareCode, 422, "business"));
                continue;
            }

            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var code = ReadString(item, "code");

            if (code is not { Length: > 0 })
            {
                continue;
            }

            var status = item.TryGetProperty("status", out var statusNode)
                && statusNode.ValueKind == JsonValueKind.Number
                && statusNode.TryGetInt32(out var parsedStatus)
                    ? parsedStatus
                    : 422;
            var category = ReadString(item, "category") ?? "business";
            entries.Add(new OpenApiRefusalMetadata(code, status, category));
        }

        return entries;
    }

    /// <summary>Reads a string property from a JSON object.</summary>
    /// <param name="node">The parent JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The string value, or null when missing or not a string.</returns>
    private static string? ReadString(JsonElement node, string name) =>
        node.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>Reads a string array property from a JSON object.</summary>
    /// <param name="node">The parent JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The non-empty string values in array order.</returns>
    private static List<string> ReadStringArray(JsonElement node, string name) =>
        node.TryGetProperty(name, out var array) ? ReadStringArray(array) : [];

    /// <summary>Reads non-empty strings from a JSON array element.</summary>
    /// <param name="array">The JSON array element.</param>
    /// <returns>The non-empty string values in array order.</returns>
    private static List<string> ReadStringArray(JsonElement array)
    {
        var values = new List<string>();

        if (array.ValueKind != JsonValueKind.Array)
        {
            return values;
        }

        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.GetString() is { Length: > 0 } text)
            {
                values.Add(text);
            }
        }

        return values;
    }
}
