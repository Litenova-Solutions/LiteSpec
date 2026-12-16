using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace __NAMESPACE__.Platform.Http.OpenApi;

/// <summary>Names each use-case operation in PascalCase and carries its use-case identifier as an extension.</summary>
/// <follows>litespec/core/backend-api#name-the-use-case-on-every-published-operation</follows>
internal sealed class UseCaseOperationTransformer : IOpenApiOperationTransformer
{
    /// <summary>The extension that names the use case an operation implements.</summary>
    private const string UseCaseExtensionName = "x-litespec-use-case";

    /// <summary>The use-case identifier by PascalCase operation name, read once from the endpoint types of every loaded assembly.</summary>
    private static readonly Lazy<IReadOnlyDictionary<string, string>> UseCasesByOperation = new(BuildUseCaseMap);

    /// <summary>Creates the transformer.</summary>
    public UseCaseOperationTransformer()
    {
    }

    /// <summary>Sets the PascalCase operation name and the use-case extension of one operation.</summary>
    /// <param name="operation">The operation being published.</param>
    /// <param name="context">The transformer context.</param>
    /// <param name="cancellationToken">The token to cancel the operation.</param>
    /// <returns>A completed task.</returns>
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (operation.OperationId is not { Length: > 0 } operationId)
        {
            return Task.CompletedTask;
        }

        var pascal = PascalCase(operationId);
        operation.OperationId = pascal;
        if (UseCasesByOperation.Value.TryGetValue(pascal, out var useCase))
        {
            operation.Extensions ??= new Dictionary<string, IOpenApiExtension>(StringComparer.Ordinal);
            operation.Extensions[UseCaseExtensionName] = new JsonNodeExtension(JsonValue.Create(useCase)!);
        }

        return Task.CompletedTask;
    }

    /// <summary>The use-case identifier by PascalCase operation name of every endpoint type in every loaded assembly.</summary>
    /// <returns>The map from the PascalCase stem of each endpoint type to the use-case identifier its module and stem name.</returns>
    private static IReadOnlyDictionary<string, string> BuildUseCaseMap()
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies().OrderBy(candidate => candidate.FullName, StringComparer.Ordinal))
        {
            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                types = [.. exception.Types.Where(candidate => candidate is not null).Select(candidate => candidate!)];
            }

            foreach (var type in types.OrderBy(candidate => candidate.FullName, StringComparer.Ordinal))
            {
                if (!type.Name.EndsWith("Endpoint", StringComparison.Ordinal) || type.Namespace is not { } typeNamespace)
                {
                    continue;
                }

                var stem = type.Name[..^"Endpoint".Length];
                var segments = typeNamespace.Split('.');
                var webIndex = Array.IndexOf(segments, "WebApi");
                if (stem.Length == 0 || webIndex < 1)
                {
                    continue;
                }

                map.TryAdd(stem, $"use-case/{KebabCase(segments[webIndex - 1])}.{KebabCase(stem)}");
            }
        }

        return map;
    }

    /// <summary>The PascalCase form of one operation name.</summary>
    /// <param name="value">The operation name in kebab-case, snake-case, camelCase or PascalCase.</param>
    /// <returns>The PascalCase operation name.</returns>
    private static string PascalCase(string value)
    {
        var parts = value.Split(['-', '_'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length <= 1)
        {
            return char.ToUpperInvariant(value[0]) + value[1..];
        }

        return string.Concat(parts.Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
    }

    /// <summary>The kebab-case form of one PascalCase name.</summary>
    /// <param name="value">The PascalCase name.</param>
    /// <returns>The kebab-case name.</returns>
    private static string KebabCase(string value)
    {
        var builder = new StringBuilder();
        for (var index = 0; index < value.Length; index++)
        {
            var current = value[index];
            if (char.IsUpper(current) && index > 0 && (char.IsLower(value[index - 1]) || char.IsDigit(value[index - 1])))
            {
                builder.Append('-');
            }

            builder.Append(char.ToLowerInvariant(current));
        }

        return builder.ToString();
    }
}
