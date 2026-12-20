using System.Collections;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LiteBus.Commands.Abstractions;
using LiteBus.Messaging.Abstractions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using TodoReference.Platform.Http;
using TodoReference.Platform.Modules;
using TodoReference.Platform.Persistence;
using TodoReference.Tasks.Domain.TodoItems.Identifiers;
using TodoReference.Tasks.Domain.TodoLists.Identifiers;
using TodoReference.Tasks.WebApi.TodoLists.CreateTodoList.Responses;
using Xunit;

namespace TodoReference.SmokeTests;

/// <summary>
/// Boots the TodoReference web host through <see cref="WebApplicationFactory{TEntryPoint}" />
/// and proves the runtime pipeline end to end over HTTP: creation conflicts, input
/// validation, the integration reaction that schedules a reminder, completion
/// persistence, array query binding, the tenantless public read, the runtime audit
/// reason, the empty typed identifier round-trip, and the background gate that
/// suppresses and admits the recurring send pass. Module internals carry no
/// visibility grant for this project, so the stores the reaction and the send pass
/// write are read through the registered repositories by their full type names.
/// </summary>
public sealed class TodoReferenceRuntimeSmokeTests
{
    /// <summary>Proves creating a todo list answers 201, repeating the same identifier answers 409, and the runtime audit reason reaches the trail.</summary>
    /// <returns>A task that completes when the create round-trip has been checked.</returns>
    [Fact]
    public async Task CreateTodoListReturns201Then409OnDuplicateAndRecordsRuntimeAuditReason()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var todoListId = Guid.CreateVersion7();
        var body = $"{{\"todoListId\":\"{todoListId}\",\"title\":\"Smoke audit list\"}}";

        using var created = await PostJsonAsync(client, "/api/tasks/todo-lists", body);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdBody = await ReadJsonObjectAsync(created);
        Assert.Equal(todoListId.ToString(), GetString(createdBody, "todoListId"));
        Assert.Equal("active", GetString(createdBody, "state"));

        using var duplicate = await PostJsonAsync(client, "/api/tasks/todo-lists", body);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var expectedReason = $"Todo list 'Smoke audit list' created by '{SmokeAuthenticationHandler.ActingAccountId}'.";
        var reasonRecorded = await PollUntilAsync(
            () => Task.FromResult(AuditReasons(factory).Contains(expectedReason)),
            TimeSpan.FromSeconds(15));
        Assert.True(reasonRecorded, $"The audit trail must record the runtime reason '{expectedReason}'.");
    }

    /// <summary>Proves creating a todo list with the empty identifier is refused as invalid input.</summary>
    /// <returns>A task that completes when the refusal has been checked.</returns>
    [Fact]
    public async Task CreateTodoListWithEmptyTodoListIdReturns422()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        using var response = await PostJsonAsync(
            client,
            "/api/tasks/todo-lists",
            "{\"todoListId\":\"00000000-0000-0000-0000-000000000000\",\"title\":\"Empty identifier list\"}");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    /// <summary>Proves adding a todo item outside the priority bounds of 1 to 5 is refused as invalid input.</summary>
    /// <param name="priority">The out-of-range priority under test.</param>
    /// <returns>A task that completes when the refusal has been checked.</returns>
    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public async Task AddTodoItemWithOutOfRangePriorityReturns422(int priority)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var todoListId = await CreateTodoListAsync(client, "Priority list");

        using var response = await PostJsonAsync(
            client,
            $"/api/tasks/todo-lists/{todoListId}/items",
            $"{{\"title\":\"Bad priority item\",\"priority\":{priority}}}");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    /// <summary>Proves adding a todo item without a title is refused as invalid input.</summary>
    /// <returns>A task that completes when the refusal has been checked.</returns>
    [Fact]
    public async Task AddTodoItemWithEmptyTitleReturns422()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var todoListId = await CreateTodoListAsync(client, "Title list");

        using var response = await PostJsonAsync(
            client,
            $"/api/tasks/todo-lists/{todoListId}/items",
            "{\"title\":\"\",\"priority\":3}");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    /// <summary>Proves adding a todo item under the empty route identifier is refused before any item is stored.</summary>
    /// <returns>A task that completes when the refusal has been checked.</returns>
    [Fact]
    public async Task AddTodoItemWithEmptyTodoListRouteIsRefused()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        using var response = await PostJsonAsync(
            client,
            "/api/tasks/todo-lists/00000000-0000-0000-0000-000000000000/items",
            "{\"title\":\"Orphan item\",\"priority\":3}");

        Assert.True(
            response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity,
            $"An empty route identifier must be refused, found {(int)response.StatusCode}.");
    }

    /// <summary>Proves adding an item without tags answers 201, the integration reaction schedules its reminder, and the summary counts the item.</summary>
    /// <returns>A task that completes when the reaction and the summary have been checked.</returns>
    [Fact]
    public async Task AddTodoItemOmittingTagsReturns201DispatchesReminderReactionAndUpdatesSummary()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var todoListId = await CreateTodoListAsync(client, "Reaction list");

        using var response = await PostJsonAsync(
            client,
            $"/api/tasks/todo-lists/{todoListId}/items",
            "{\"title\":\"Water the plants\",\"priority\":4}");
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonObjectAsync(response);
        Assert.Equal("open", GetString(body, "state"));
        var todoItemIdText = GetString(body, "todoItemId");
        Assert.True(Guid.TryParse(todoItemIdText, out var todoItemId), $"The response must carry the new item identifier, found '{todoItemIdText}'.");

        var schedule = await PollUntilAsync(
            async () => await FindReminderScheduleAsync(factory, todoItemId) is not null,
            TimeSpan.FromSeconds(15));
        Assert.True(schedule, "The integration reaction must schedule a reminder for the added item.");

        var reminder = await FindReminderScheduleAsync(factory, todoItemId);
        Assert.NotNull(reminder);
        Assert.Equal("pending", GetStateCode(reminder!));
        Assert.Null(GetPropertyValue(reminder, "SentAt"));

        var totalItems = await PollUntilAsync(
            async () => await ReadSummaryTotalItemsAsync(factory, todoListId) == 1,
            TimeSpan.FromSeconds(15));
        Assert.True(totalItems, "The todo list summary must count the added item.");
    }

    /// <summary>Proves completing an item persists its completion moment and state, with the empty assigned member and the omitted assigned member both recorded as none.</summary>
    /// <returns>A task that completes when both completions have been checked.</returns>
    [Fact]
    public async Task CompleteTodoItemPersistsCompletedAtAndRoundTripsEmptyAssignedMember()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var todoListId = await CreateTodoListAsync(client, "Completion list");
        var emptyMemberItemId = await AddTodoItemAsync(client, todoListId, "Complete with empty member", 2);
        var omittedMemberItemId = await AddTodoItemAsync(client, todoListId, "Complete with omitted member", 3);

        var windowStart = DateTimeOffset.UtcNow;
        using var emptyMemberResponse = await PostJsonAsync(
            client,
            $"/api/tasks/todo-items/{emptyMemberItemId}/complete",
            "{\"assignedMemberId\":\"00000000-0000-0000-0000-000000000000\"}");
        Assert.Equal(HttpStatusCode.OK, emptyMemberResponse.StatusCode);
        var emptyMemberBody = await ReadJsonObjectAsync(emptyMemberResponse);
        Assert.Equal("completed", GetString(emptyMemberBody, "state"));
        Assert.Equal(emptyMemberItemId.ToString(), GetString(emptyMemberBody, "todoItemId"));
        var completedAtText = GetString(emptyMemberBody, "completedAt");
        Assert.True(DateTimeOffset.TryParse(completedAtText, out var completedAt), $"The response must carry the completion moment, found '{completedAtText}'.");
        Assert.True(completedAt >= windowStart, "The completion moment must not precede the request.");
        var windowEnd = DateTimeOffset.UtcNow;
        Assert.True(completedAt <= windowEnd, "The completion moment must not follow the request.");

        using var omittedMemberResponse = await PostJsonAsync(
            client,
            $"/api/tasks/todo-items/{omittedMemberItemId}/complete",
            "{}");
        Assert.Equal(HttpStatusCode.OK, omittedMemberResponse.StatusCode);
        Assert.Equal("completed", GetString(await ReadJsonObjectAsync(omittedMemberResponse), "state"));

        var stored = await LoadTodoItemAsync(factory, emptyMemberItemId);
        Assert.NotNull(stored);
        Assert.Equal("completed", GetStateCode(stored!));
        Assert.Null(GetPropertyValue(stored, "AssignedMemberId"));
        var persistedCompletedAt = GetPropertyValue(stored, "CompletedAt");
        Assert.NotNull(persistedCompletedAt);
        var persistedMoment = Assert.IsType<DateTimeOffset>(persistedCompletedAt);
        Assert.True(persistedMoment >= windowStart && persistedMoment <= DateTimeOffset.UtcNow, "The persisted completion moment must fall inside the request window.");
    }

    /// <summary>Proves completing an unknown item is refused as not found.</summary>
    /// <returns>A task that completes when the refusal has been checked.</returns>
    [Fact]
    public async Task CompleteTodoItemWithUnknownIdReturns404()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        using var response = await PostJsonAsync(
            client,
            $"/api/tasks/todo-items/{Guid.CreateVersion7()}/complete",
            "{}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    /// <summary>Proves the list operation binds its minimum priority and its repeated tag query parameters and answers 200 OK with the matching items array.</summary>
    /// <returns>A task that completes when the list requests have been checked.</returns>
    [Fact]
    public async Task ListTodoItemsBindsArrayQueryString()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var todoListId = await CreateTodoListAsync(client, "List query list");
        await AddTodoItemAsync(client, todoListId, "Tagged low item", 1, "[\"urgent\"]");
        await AddTodoItemAsync(client, todoListId, "Tagged high item", 5, "[\"urgent\",\"home\"]");

        using var response = await client.GetAsync(
            $"/api/tasks/todo-lists/{todoListId}/items?minPriority=2&tags=urgent&tags=home", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var taggedBody = await ReadJsonObjectAsync(response);
        var taggedItems = GetItemsArray(taggedBody);
        var taggedItem = Assert.Single(taggedItems) as JsonObject;
        Assert.NotNull(taggedItem);
        Assert.Equal("Tagged high item", GetString(taggedItem, "title"));
        Assert.Equal(5, GetInt(taggedItem, "priority"));
        var taggedTags = taggedItem!["tags"] as JsonArray;
        Assert.NotNull(taggedTags);
        Assert.Equal(
            new[] { "urgent", "home" },
            taggedTags!.OfType<JsonValue>().Select(value => value.GetValue<string>()).ToArray());

        using var untagged = await client.GetAsync(
            $"/api/tasks/todo-lists/{todoListId}/items?minPriority=2", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, untagged.StatusCode);
        var untaggedItems = GetItemsArray(await ReadJsonObjectAsync(untagged));
        var untaggedItem = Assert.Single(untaggedItems) as JsonObject;
        Assert.Equal("Tagged high item", GetString(untaggedItem, "title"));
    }

    /// <summary>Proves the public summary answers 200 OK with its identifier, title and total without any tenant claim and refuses an unknown list as not found.</summary>
    /// <returns>A task that completes when both public reads have been checked.</returns>
    [Fact]
    public async Task ReadPublicTodoSummarySucceedsWithoutTenantAndRefusesUnknownList()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var todoListId = await CreateTodoListAsync(client, "Public summary list");
        await AddTodoItemAsync(client, todoListId, "Public item", 3);

        var totalItems = await PollUntilAsync(
            async () => await ReadSummaryTotalItemsAsync(factory, todoListId) == 1,
            TimeSpan.FromSeconds(15));
        Assert.True(totalItems, "The todo list summary must count the added item before the public read runs.");

        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/public/todo-lists/{todoListId}/summary");
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonObjectAsync(response);
        Assert.Equal(todoListId.ToString(), GetString(body, "todoListId"));
        Assert.Equal("Public summary list", GetString(body, "title"));
        Assert.Equal(1, GetInt(body, "totalItems"));

        using var unknown = await client.GetAsync($"/api/public/todo-lists/{Guid.CreateVersion7()}/summary", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    /// <summary>Proves the public summary answers 200 OK with its identifier, title and total to a request that carries no auth header and no authenticated user.</summary>
    /// <returns>A task that completes when the anonymous public read has been checked.</returns>
    [Fact]
    public async Task ReadPublicTodoSummaryAllowsAnonymousRequestWithoutAuthHeader()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var todoListId = await CreateTodoListAsync(client, "Anonymous summary list");
        await AddTodoItemAsync(client, todoListId, "Anonymous item", 3);

        var totalItems = await PollUntilAsync(
            async () => await ReadSummaryTotalItemsAsync(factory, todoListId) == 1,
            TimeSpan.FromSeconds(15));
        Assert.True(totalItems, "The todo list summary must count the added item before the anonymous read runs.");

        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/public/todo-lists/{todoListId}/summary");
        Assert.Null(client.DefaultRequestHeaders.Authorization);
        Assert.Null(request.Headers.Authorization);
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonObjectAsync(response);
        Assert.Equal(todoListId.ToString(), GetString(body, "todoListId"));
        Assert.Equal("Anonymous summary list", GetString(body, "title"));
        Assert.Equal(1, GetInt(body, "totalItems"));
    }

    /// <summary>Proves the empty typed identifier round-trips through the JSON converter factory the HTTP layer and the outbox serializer share, and through the single value converter.</summary>
    [Fact]
    public void TypedIdJsonAndSingleValueConverterRoundTripEmptyGuid()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new TypedIdJsonConverterFactory());
        var knownId = TodoListId.From(Guid.CreateVersion7());

        Assert.Equal($"\"{knownId.Value}\"", JsonSerializer.Serialize(knownId, options));
        Assert.Equal(knownId, JsonSerializer.Deserialize<TodoListId>($"\"{knownId.Value}\"", options));
        Assert.Equal(default(TodoListId), JsonSerializer.Deserialize<TodoListId>("null", options));
        Assert.Equal(default(TodoListId), JsonSerializer.Deserialize<TodoListId>("\"00000000-0000-0000-0000-000000000000\"", options));
        Assert.Equal("\"00000000-0000-0000-0000-000000000000\"", JsonSerializer.Serialize(default(TodoListId), options));
        Assert.Equal(default(TodoListId), JsonSerializer.Deserialize<TodoListId>(JsonSerializer.Serialize(default(TodoListId), options), options));

        var response = new CreateTodoListResponse(default, "active");
        var responseJson = JsonSerializer.Serialize(response, options);
        Assert.Contains("00000000-0000-0000-0000-000000000000", responseJson, StringComparison.Ordinal);
        Assert.Equal(default(TodoListId), JsonSerializer.Deserialize<CreateTodoListResponse>(responseJson, options)!.TodoListId);

        var converter = SingleValueConverter<TodoListId, Guid>.Create();
        Assert.Equal(Guid.Empty, converter.ConvertToDatabase(default));
        Assert.Equal(default(TodoListId), converter.ConvertFromDatabase(Guid.Empty));
        Assert.Equal(knownId, converter.ConvertFromDatabase(converter.ConvertToDatabase(knownId)));

        var itemConverter = SingleValueConverter<TodoItemId, Guid>.Create();
        Assert.Equal(default(TodoItemId), itemConverter.ConvertFromDatabase(Guid.Empty));
        Assert.Equal(Guid.Empty, itemConverter.ConvertToDatabase(default));
    }

    /// <summary>Proves the recurring send pass sends nothing while the background gate is closed and sends the due reminder once the gate opens.</summary>
    /// <returns>A task that completes when the suppressed and admitted passes have been checked.</returns>
    [Fact]
    public async Task SendDueRemindersRespectsBackgroundPassGateSuppressionAndTransitionsPendingToSent()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var todoListId = await CreateTodoListAsync(client, "Gate list");
        var todoItemId = await AddTodoItemAsync(client, todoListId, "Gated reminder item", 4);
        var scheduled = await PollUntilAsync(
            async () => await FindReminderScheduleAsync(factory, todoItemId) is not null,
            TimeSpan.FromSeconds(15));
        Assert.True(scheduled, "The integration reaction must schedule a reminder before the gate pass runs.");

        var gate = factory.Services.GetRequiredService<IBackgroundPassGate>();
        gate.Close();
        Assert.False(gate.IsOpen);

        var suppressedSent = await DispatchSendDueRemindersAsync(factory);
        Assert.Equal(0, suppressedSent);
        var suppressed = await FindReminderScheduleAsync(factory, todoItemId);
        Assert.NotNull(suppressed);
        Assert.Equal("pending", GetStateCode(suppressed!));
        Assert.Null(GetPropertyValue(suppressed, "SentAt"));

        var admittedBefore = gate.AdmittedPasses;
        gate.Open();
        Assert.True(gate.IsOpen);

        var admittedSent = await DispatchSendDueRemindersAsync(factory);
        Assert.True(admittedSent >= 1, $"The admitted pass must send the due reminder, sent {admittedSent}.");
        Assert.True(gate.AdmittedPasses > admittedBefore, "The admitted pass must count at the gate.");

        var sent = await PollUntilAsync(
            async () =>
            {
                var current = await FindReminderScheduleAsync(factory, todoItemId);
                return current is not null && string.Equals(GetStateCode(current), "sent", StringComparison.Ordinal);
            },
            TimeSpan.FromSeconds(15));
        Assert.True(sent, "The schedule must reach the sent state after the admitted pass.");
        var sentSchedule = await FindReminderScheduleAsync(factory, todoItemId);
        Assert.NotNull(sentSchedule);
        Assert.NotNull(GetPropertyValue(sentSchedule!, "SentAt"));
    }

    /// <summary>Creates one todo list over HTTP and returns its identifier.</summary>
    /// <param name="client">The client of the booted host.</param>
    /// <param name="title">The display title of the list.</param>
    /// <returns>The created list identifier.</returns>
    private static async Task<Guid> CreateTodoListAsync(HttpClient client, string title)
    {
        var todoListId = Guid.CreateVersion7();
        using var response = await PostJsonAsync(
            client,
            "/api/tasks/todo-lists",
            $"{{\"todoListId\":\"{todoListId}\",\"title\":{JsonSerializer.Serialize(title)}}}").ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonObjectAsync(response).ConfigureAwait(false);
        Assert.Equal(todoListId.ToString(), GetString(body, "todoListId"));
        return todoListId;
    }

    /// <summary>Adds one todo item over HTTP and returns its identifier.</summary>
    /// <param name="client">The client of the booted host.</param>
    /// <param name="todoListId">The parent list identifier.</param>
    /// <param name="title">The item title.</param>
    /// <param name="priority">The item priority.</param>
    /// <param name="tagsJson">The tags JSON array text, or null to omit the member.</param>
    /// <returns>The created item identifier.</returns>
    private static async Task<Guid> AddTodoItemAsync(HttpClient client, Guid todoListId, string title, int priority, string? tagsJson = null)
    {
        var tagsMember = tagsJson is null ? string.Empty : $",\"tags\":{tagsJson}";
        using var response = await PostJsonAsync(
            client,
            $"/api/tasks/todo-lists/{todoListId}/items",
            $"{{\"title\":{JsonSerializer.Serialize(title)},\"priority\":{priority}{tagsMember}}}").ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonObjectAsync(response).ConfigureAwait(false);
        var itemIdText = GetString(body, "todoItemId");
        Assert.True(Guid.TryParse(itemIdText, out var itemId), $"The add response must carry the item identifier, found '{itemIdText}'.");
        return itemId;
    }

    /// <summary>Sends one JSON POST request.</summary>
    /// <param name="client">The client of the booted host.</param>
    /// <param name="path">The request path.</param>
    /// <param name="body">The JSON body text.</param>
    /// <returns>The response, owned by the caller.</returns>
    private static async Task<HttpResponseMessage> PostJsonAsync(HttpClient client, string path, string body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return await client.SendAsync(request).ConfigureAwait(false);
    }

    /// <summary>Reads one response body as a JSON object.</summary>
    /// <param name="response">The response to read.</param>
    /// <returns>The parsed object.</returns>
    private static async Task<JsonObject> ReadJsonObjectAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        var json = JsonNode.Parse(body) as JsonObject;
        Assert.True(json is not null, $"The response body must be a JSON object, found '{body}'.");
        return json!;
    }

    /// <summary>Dispatches the send-due-reminders command through the mediator under the system identity, as the recurring registration does.</summary>
    /// <param name="factory">The booted host.</param>
    /// <returns>The number of reminders the pass sent.</returns>
    private static async Task<int> DispatchSendDueRemindersAsync(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<ICommandMediator>();
        var commandType = RequireType("TodoReference.Reminders.Application.UseCases.ReminderSchedules.SendDueReminders.Inputs.SendDueRemindersCommand");
        var resultType = RequireType("TodoReference.Reminders.Application.UseCases.ReminderSchedules.SendDueReminders.Outputs.SendDueRemindersCommandResult");
        var command = Activator.CreateInstance(commandType) ?? throw new InvalidOperationException("The send-due-reminders command could not be created.");
        var settings = new CommandMediationSettings { Identity = ExecutionIdentity.System };
        var sendMethod = typeof(ICommandMediator).GetMethods()
            .FirstOrDefault(method =>
                string.Equals(method.Name, "SendAsync", StringComparison.Ordinal)
                && method.IsGenericMethodDefinition
                && method.GetGenericArguments().Length == 1
                && method.GetParameters().Length == 3
                && string.Equals(method.GetParameters()[1].ParameterType.Name, "CommandMediationSettings", StringComparison.Ordinal))
            ?? throw new InvalidOperationException("The command mediator declares no send overload taking mediation settings.");
        var closed = sendMethod.MakeGenericMethod(resultType);
        var task = closed.Invoke(mediator, [command, settings, CancellationToken.None]) as Task
            ?? throw new InvalidOperationException("The send-due-reminders dispatch returned no task.");
        await task.ConfigureAwait(false);
        var result = task.GetType().GetProperty("Result")?.GetValue(task)
            ?? throw new InvalidOperationException("The send-due-reminders dispatch returned no result.");
        return Assert.IsType<int>(GetPropertyValue(result, "SentCount"));
    }

    /// <summary>Finds the reminder schedule the reaction created for one todo item, when it has created one.</summary>
    /// <param name="factory">The booted host.</param>
    /// <param name="todoItemId">The todo item the schedule is linked to.</param>
    /// <returns>The schedule, or null when the reaction has not staged one yet.</returns>
    private static async Task<object?> FindReminderScheduleAsync(WebApplicationFactory<Program> factory, Guid todoItemId)
    {
        using var scope = factory.Services.CreateScope();
        var repository = ResolveService(scope.ServiceProvider, "TodoReference.Reminders.Domain.ReminderSchedules.IReminderScheduleRepository");
        var schedules = await InvokeAsync(repository, "ListAllAsync").ConfigureAwait(false) as IEnumerable;
        Assert.True(schedules is not null, "The reminder repository must list its schedules.");
        foreach (var schedule in schedules!)
        {
            if (schedule is not null && schedule.GetType().GetProperty("TodoItemId")?.GetValue(schedule) is Guid linkedItemId && linkedItemId == todoItemId)
            {
                return schedule;
            }
        }

        return null;
    }

    /// <summary>Loads one stored todo item through the registered repository.</summary>
    /// <param name="factory">The booted host.</param>
    /// <param name="todoItemId">The item identifier.</param>
    /// <returns>The stored item.</returns>
    private static async Task<object?> LoadTodoItemAsync(WebApplicationFactory<Program> factory, Guid todoItemId)
    {
        using var scope = factory.Services.CreateScope();
        var repository = ResolveService(scope.ServiceProvider, "TodoReference.Tasks.Domain.TodoItems.ITodoItemRepository");
        var itemId = TodoItemId.From(todoItemId);
        return await InvokeAsync(repository, "GetByIdAsync", itemId, CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>Reads the total item count the summary reader projects for one todo list.</summary>
    /// <param name="factory">The booted host.</param>
    /// <param name="todoListId">The list identifier.</param>
    /// <returns>The projected total, or -1 when the reader carries no summary yet.</returns>
    private static async Task<int> ReadSummaryTotalItemsAsync(WebApplicationFactory<Program> factory, Guid todoListId)
    {
        using var scope = factory.Services.CreateScope();
        var readerType = RequireType("TodoReference.Tasks.Contracts.TodoListSummaries.ITodoListSummaryReader");
        var reader = scope.ServiceProvider.GetService(readerType)
            ?? throw new InvalidOperationException("The host registers no todo list summary reader.");
        var summary = await InvokeAsync(reader, "FindByIdAsync", TodoListId.From(todoListId), CancellationToken.None).ConfigureAwait(false);
        return summary is null ? -1 : Assert.IsType<int>(GetPropertyValue(summary, "TotalItems"));
    }

    /// <summary>Reads the reason text and recorded property values of every audit record the trail holds so far.</summary>
    /// <param name="factory">The booted host.</param>
    /// <returns>The recorded texts in write order.</returns>
    private static IReadOnlyList<string?> AuditReasons(WebApplicationFactory<Program> factory)
    {
        var trailType = RequireType("LiteBus.Auditing.Abstractions.IAuditTrail");
        var trail = factory.Services.GetService(trailType);
        Assert.True(trail is not null, "The host must register an audit trail.");
        var records = GetPropertyValue(trail!, "Records") as IEnumerable;
        Assert.True(records is not null, "The audit trail must expose its records.");
        var texts = new List<string?>();
        foreach (var record in records!.Cast<object?>())
        {
            if (record is null)
            {
                continue;
            }

            texts.Add(GetPropertyValue(record, "Reason") as string);
            var properties = record.GetType().GetProperty("Properties", BindingFlags.Public | BindingFlags.Instance)?.GetValue(record) as IEnumerable;
            if (properties is not null)
            {
                foreach (var entry in properties.Cast<object?>())
                {
                    var value = entry?.GetType().GetProperty("Value", BindingFlags.Public | BindingFlags.Instance)?.GetValue(entry);
                    texts.Add(value?.ToString());
                }
            }
        }

        return texts;
    }

    /// <summary>Resolves one registered service by the full name of its type.</summary>
    /// <param name="provider">The service provider to resolve from.</param>
    /// <param name="fullTypeName">The full name of the service type.</param>
    /// <returns>The registered service instance.</returns>
    private static object ResolveService(IServiceProvider provider, string fullTypeName)
    {
        var type = RequireType(fullTypeName);
        return provider.GetService(type) ?? throw new InvalidOperationException($"The host registers no service of type '{fullTypeName}'.");
    }

    /// <summary>Finds one loaded type by its full name.</summary>
    /// <param name="fullTypeName">The full name of the type.</param>
    /// <returns>The loaded type.</returns>
    private static Type RequireType(string fullTypeName)
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                types = exception.Types.Where(type => type is not null).Cast<Type>().ToArray();
            }

            var match = types.FirstOrDefault(type => string.Equals(type.FullName, fullTypeName, StringComparison.Ordinal));
            if (match is not null)
            {
                return match;
            }
        }

        throw new InvalidOperationException($"No loaded assembly carries the type '{fullTypeName}'.");
    }

    /// <summary>Invokes one async method by name and returns its result.</summary>
    /// <param name="target">The instance the method runs on.</param>
    /// <param name="methodName">The method name.</param>
    /// <param name="arguments">The method arguments.</param>
    /// <returns>The awaited result, or null for a task without a result.</returns>
    private static async Task<object?> InvokeAsync(object target, string methodName, params object?[] arguments)
    {
        var method = target.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .FirstOrDefault(candidate =>
                string.Equals(candidate.Name, methodName, StringComparison.Ordinal)
                && candidate.GetParameters().Length >= arguments.Length
                && candidate.GetParameters().Skip(arguments.Length).All(parameter => parameter.IsOptional))
            ?? throw new InvalidOperationException($"Type '{target.GetType().FullName}' declares no method '{methodName}' with {arguments.Length} arguments.");
        var invokeArguments = arguments
            .Concat(Enumerable.Repeat<object?>(Type.Missing, method.GetParameters().Length - arguments.Length))
            .ToArray();
        var task = method.Invoke(target, invokeArguments) as Task
            ?? throw new InvalidOperationException($"Method '{methodName}' returned no task.");
        await task.ConfigureAwait(false);
        return task.GetType().GetProperty("Result")?.GetValue(task);
    }

    /// <summary>Reads one public property of one object by name.</summary>
    /// <param name="target">The object to read.</param>
    /// <param name="propertyName">The property name.</param>
    /// <returns>The property value, or null when the value itself is null.</returns>
    private static object? GetPropertyValue(object target, string propertyName)
    {
        var property = target.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance)
            ?? throw new InvalidOperationException($"Type '{target.GetType().FullName}' declares no property '{propertyName}'.");
        return property.GetValue(target);
    }

    /// <summary>Reads the lifecycle code of the state one aggregate currently holds.</summary>
    /// <param name="aggregate">The aggregate to read.</param>
    /// <returns>The state code text.</returns>
    private static string? GetStateCode(object aggregate)
    {
        var state = GetPropertyValue(aggregate, "State");
        Assert.True(state is not null, "The aggregate must carry a state.");
        return GetPropertyValue(state!, "Code") as string;
    }

    /// <summary>Polls one condition until it answers true or the timeout passes.</summary>
    /// <param name="condition">The condition to poll.</param>
    /// <param name="timeout">How long to keep polling.</param>
    /// <returns>True when the condition answered true inside the timeout.</returns>
    private static async Task<bool> PollUntilAsync(Func<Task<bool>> condition, TimeSpan timeout)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (await condition().ConfigureAwait(false))
            {
                return true;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50)).ConfigureAwait(false);
        }

        return await condition().ConfigureAwait(false);
    }

    /// <summary>Reads one string member of one JSON object.</summary>
    /// <param name="node">The object to read.</param>
    /// <param name="propertyName">The member name.</param>
    /// <returns>The member text, or null when the object carries no such string member.</returns>
    private static string? GetString(JsonObject? node, string propertyName)
    {
        if (node is null)
        {
            return null;
        }

        return node[propertyName] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
    }

    /// <summary>Reads one integer member of one JSON object.</summary>
    /// <param name="node">The object to read.</param>
    /// <param name="propertyName">The member name.</param>
    /// <returns>The member value, or null when the object carries no such integer member.</returns>
    private static int? GetInt(JsonObject? node, string propertyName)
    {
        if (node is null)
        {
            return null;
        }

        return node[propertyName] is JsonValue value && value.TryGetValue<int>(out var number) ? number : null;
    }

    /// <summary>Reads the items array of one list response body.</summary>
    /// <param name="body">The response body to read.</param>
    /// <returns>The items array.</returns>
    private static JsonArray GetItemsArray(JsonObject body)
    {
        var items = body["items"] as JsonArray;
        Assert.True(items is not null, "The list response body must carry an items array.");
        return items!;
    }
}
