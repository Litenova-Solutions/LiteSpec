using System.Net;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace TodoReference.SmokeTests;

/// <summary>
/// Boots the TodoReference web host and proves the OpenAPI document it serves at
/// <c>/openapi/v1.json</c> is valid: every published route is present, the create
/// request schema never carries the acting account the session supplies, strongly
/// typed identifiers inline as uuid strings, the list operation publishes its
/// array query parameters, and the list and public summary operations publish
/// 200 OK responses with their JSON response schemas.
/// </summary>
public sealed class TodoReferenceOpenApiSmokeTests
{
    /// <summary>Proves the served OpenAPI document parses as JSON and publishes every TodoReference route.</summary>
    /// <returns>A task that completes when the document has been checked.</returns>
    [Fact]
    public async Task OpenApiDocumentIsValidAndPublishesEveryRoute()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var document = await ReadDocumentAsync(client);
        var openApiVersion = GetString(document, "openapi");
        Assert.True(
            openApiVersion is not null && openApiVersion.StartsWith("3.", StringComparison.Ordinal),
            $"The document must declare an OpenAPI 3 version, found '{openApiVersion}'.");

        var paths = document["paths"] as JsonObject;
        Assert.NotNull(paths);
        Assert.Contains("/api/tasks/todo-lists", paths!.AsEnumerable().Select(pair => pair.Key));
        Assert.Contains("/api/tasks/todo-lists/{todoListId}/items", paths!.AsEnumerable().Select(pair => pair.Key));
        Assert.Contains("/api/tasks/todo-items/{todoItemId}/complete", paths!.AsEnumerable().Select(pair => pair.Key));
        Assert.Contains("/api/public/todo-lists/{todoListId}/summary", paths!.AsEnumerable().Select(pair => pair.Key));
    }

    /// <summary>Proves the create request schema carries only the client-supplied fields, with its typed identifier inlined as a uuid string.</summary>
    /// <returns>A task that completes when the schema has been checked.</returns>
    [Fact]
    public async Task CreateTodoListRequestSchemaExcludesActingAccountAndInlinesTodoListIdAsUuidString()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var document = await ReadDocumentAsync(client);

        var requestSchema = GetComponentSchema(document, "CreateTodoListRequest");
        Assert.NotNull(requestSchema);
        Assert.DoesNotContain("actingAccountId", requestSchema!.ToJsonString(), StringComparison.OrdinalIgnoreCase);

        var properties = requestSchema["properties"] as JsonObject;
        Assert.NotNull(properties);
        Assert.Equal(
            new[] { "title", "todoListId" },
            properties!.AsEnumerable().Select(pair => pair.Key).OrderBy(key => key, StringComparer.Ordinal).ToArray());

        var todoListIdSchema = ResolveSchema(document, properties!["todoListId"]);
        AssertUuidStringSchema(todoListIdSchema, "CreateTodoListRequest.todoListId");
    }

    /// <summary>Proves each response schema inlines its strongly typed identifier as a uuid string.</summary>
    /// <param name="schemaName">The component schema that carries the identifier.</param>
    /// <param name="propertyName">The identifier property of the schema.</param>
    /// <returns>A task that completes when the schema has been checked.</returns>
    [Theory]
    [InlineData("CreateTodoListResponse", "todoListId")]
    [InlineData("AddTodoItemResponse", "todoItemId")]
    [InlineData("CompleteTodoItemResponse", "todoItemId")]
    public async Task StronglyTypedIdResponsesInlineIdsAsUuidStrings(string schemaName, string propertyName)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var document = await ReadDocumentAsync(client);

        var schema = GetComponentSchema(document, schemaName);
        Assert.NotNull(schema);
        var properties = schema!["properties"] as JsonObject;
        Assert.NotNull(properties);
        Assert.True(properties!.ContainsKey(propertyName), $"Schema '{schemaName}' must carry '{propertyName}'.");

        var idSchema = ResolveSchema(document, properties[propertyName]);
        AssertUuidStringSchema(idSchema, $"{schemaName}.{propertyName}");
    }

    /// <summary>Proves the list operation publishes its path identity and its minimum priority and repeated tag query parameters.</summary>
    /// <returns>A task that completes when the operation has been checked.</returns>
    [Fact]
    public async Task ListTodoItemsOperationPublishesArrayQueryParameters()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var document = await ReadDocumentAsync(client);

        var paths = document["paths"] as JsonObject;
        Assert.NotNull(paths);
        var operation = paths!["/api/tasks/todo-lists/{todoListId}/items"] as JsonObject;
        Assert.NotNull(operation);
        var get = operation!["get"] as JsonObject;
        Assert.NotNull(get);

        var parameters = get!["parameters"] as JsonArray;
        Assert.NotNull(parameters);
        Assert.True(parameters!.Count >= 3, "The list operation must publish its path and query parameters.");

        var todoListId = FindParameter(parameters, "todoListId");
        Assert.NotNull(todoListId);
        Assert.Equal("path", GetString(todoListId!, "in"));

        var minPriority = FindParameter(parameters, "minPriority");
        Assert.NotNull(minPriority);
        Assert.Equal("query", GetString(minPriority!, "in"));
        var minPriorityType = minPriority["schema"]?["type"];
        Assert.True(
            (minPriorityType is JsonValue val && string.Equals(val.GetValue<string>(), "integer", StringComparison.Ordinal))
            || (minPriorityType is JsonArray arr && arr.OfType<JsonValue>().Any(v => string.Equals(v.GetValue<string>(), "integer", StringComparison.Ordinal))),
            $"Expected integer schema type for minPriority, got: {minPriorityType?.ToJsonString() ?? "<null>"}");

        var tags = FindParameter(parameters, "tags");
        Assert.NotNull(tags);
        Assert.Equal("query", GetString(tags!, "in"));
        var tagsSchema = ResolveSchema(document, tags["schema"]);
        Assert.Equal("array", GetString(tagsSchema, "type"));
        var itemsSchema = ResolveSchema(document, tagsSchema?["items"]);
        Assert.Equal("string", GetString(itemsSchema, "type"));
    }

    /// <summary>Proves the list operation and the public summary operation each publish a 200 OK response whose JSON schema carries the response fields.</summary>
    /// <returns>A task that completes when both operations have been checked.</returns>
    [Fact]
    public async Task ListTodoItemsAndPublicSummaryOperationsPublishOkResponses()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var document = await ReadDocumentAsync(client);

        var listSchema = GetOkResponseSchema(document, "/api/tasks/todo-lists/{todoListId}/items");
        Assert.NotNull(listSchema);
        var listProperties = listSchema!["properties"] as JsonObject;
        Assert.NotNull(listProperties);
        Assert.True(listProperties!.ContainsKey("items"), "Schema 'ListTodoItemsResponse' must carry 'items'.");
        var itemsSchema = ResolveSchema(document, listProperties["items"]);
        Assert.Equal("array", GetString(itemsSchema, "type"));

        var summarySchema = GetOkResponseSchema(document, "/api/public/todo-lists/{todoListId}/summary");
        Assert.NotNull(summarySchema);
        var summaryProperties = summarySchema!["properties"] as JsonObject;
        Assert.NotNull(summaryProperties);
        Assert.True(summaryProperties!.ContainsKey("todoListId"), "Schema 'ReadPublicTodoSummaryResponse' must carry 'todoListId'.");
        Assert.True(summaryProperties.ContainsKey("title"), "Schema 'ReadPublicTodoSummaryResponse' must carry 'title'.");
        Assert.True(summaryProperties.ContainsKey("totalItems"), "Schema 'ReadPublicTodoSummaryResponse' must carry 'totalItems'.");
        var todoListIdSchema = ResolveSchema(document, summaryProperties["todoListId"]);
        AssertUuidStringSchema(todoListIdSchema, "ReadPublicTodoSummaryResponse.todoListId");
    }

    /// <summary>Fetches and parses the OpenAPI document the host serves.</summary>
    /// <param name="client">The client of the booted host.</param>
    /// <returns>The parsed document.</returns>
    private static async Task<JsonObject> ReadDocumentAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/openapi/v1.json").ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        var document = JsonNode.Parse(body) as JsonObject;
        Assert.NotNull(document);
        return document!;
    }

    /// <summary>Gets one named component schema of the document.</summary>
    /// <param name="document">The parsed document.</param>
    /// <param name="schemaName">The component schema name.</param>
    /// <returns>The schema, or null when the document publishes none under that name.</returns>
    private static JsonObject? GetComponentSchema(JsonObject document, string schemaName)
    {
        var schemas = document["components"]?["schemas"] as JsonObject;
        return schemas?[schemaName] as JsonObject;
    }

    /// <summary>Resolves one schema node through a component reference when it carries one.</summary>
    /// <param name="document">The parsed document the reference resolves against.</param>
    /// <param name="schema">The schema node to resolve.</param>
    /// <returns>The resolved schema, or the node itself when it carries no reference.</returns>
    private static JsonObject? ResolveSchema(JsonObject document, JsonNode? schema)
    {
        var node = schema as JsonObject;
        if (node is null)
        {
            return null;
        }

        var reference = GetString(node, "$ref");
        if (reference is null)
        {
            return node;
        }

        const string prefix = "#/components/schemas/";
        Assert.True(reference.StartsWith(prefix, StringComparison.Ordinal), $"The schema reference '{reference}' must name a component schema.");
        return GetComponentSchema(document, reference[prefix.Length..]);
    }

    /// <summary>Finds one operation parameter by its published name.</summary>
    /// <param name="parameters">The operation parameters.</param>
    /// <param name="name">The parameter name.</param>
    /// <returns>The parameter, or null when the operation publishes none under that name.</returns>
    private static JsonObject? FindParameter(JsonArray parameters, string name)
    {
        return parameters
            .OfType<JsonObject>()
            .FirstOrDefault(parameter => string.Equals(GetString(parameter, "name"), name, StringComparison.Ordinal));
    }

    /// <summary>Asserts one resolved schema is the uuid string shape every strongly typed identifier publishes as.</summary>
    /// <param name="schema">The resolved schema under test.</param>
    /// <param name="subject">The name of the property the schema answers for, used in failure messages.</param>
    private static void AssertUuidStringSchema(JsonObject? schema, string subject)
    {
        Assert.NotNull(schema);
        Assert.True(
            string.Equals("string", GetString(schema!, "type"), StringComparison.Ordinal),
            $"The schema of '{subject}' must publish type string.");
        Assert.True(
            string.Equals("uuid", GetString(schema, "format"), StringComparison.Ordinal),
            $"The schema of '{subject}' must publish format uuid.");
    }

    /// <summary>Resolves the schema of the 200 OK response the GET operation of one path publishes.</summary>
    /// <param name="document">The parsed document the operation resolves against.</param>
    /// <param name="path">The published route pattern of the operation.</param>
    /// <returns>The resolved 200 OK response schema.</returns>
    private static JsonObject? GetOkResponseSchema(JsonObject document, string path)
    {
        var paths = document["paths"] as JsonObject;
        Assert.NotNull(paths);
        var operation = paths![path] as JsonObject;
        Assert.NotNull(operation);
        var get = operation!["get"] as JsonObject;
        Assert.NotNull(get);

        var responses = get!["responses"] as JsonObject;
        Assert.NotNull(responses);
        Assert.True(responses!.ContainsKey("200"), $"Operation 'GET {path}' must publish a 200 response.");
        Assert.DoesNotContain("204", responses.AsEnumerable().Select(pair => pair.Key));
        var ok = responses["200"] as JsonObject;
        Assert.NotNull(ok);
        var content = ok!["content"] as JsonObject;
        Assert.NotNull(content);
        var mediaType = content!.AsEnumerable().Select(pair => pair.Value as JsonObject).FirstOrDefault(candidate => candidate is not null);
        Assert.NotNull(mediaType);
        return ResolveSchema(document, mediaType!["schema"]);
    }

    /// <summary>Reads one string member of one node.</summary>
    /// <param name="node">The node to read.</param>
    /// <param name="propertyName">The member name.</param>
    /// <returns>The member text, or null when the node carries no such string member.</returns>
    private static string? GetString(JsonNode? node, string propertyName)
    {
        if (node is not JsonObject jsonObject)
        {
            return null;
        }

        return jsonObject[propertyName] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
    }
}
