using System.Text.Json;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves module wiring alone registers every refusal code exactly once, outbox wiring delegates refusal contribution to module wiring, and Marten summary store configurations register their projection document through ConfigureGeneratedProjections.</summary>
public sealed class WiringAndProjectionsPrecisionTests
{
    /// <summary>Module wiring and outbox wiring rendered for the same module register each refusal code in exactly one file, and outbox wiring delegates its refusal helpers to module wiring.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ModuleAndOutboxWiringRegisterEachRefusalCodeExactlyOnce()
    {
        var (moduleText, outboxText) = RenderTasksWiring();
        var combined = moduleText + outboxText;

        Assert.Contains("public static readonly IReadOnlyList<RefusalProblemEntry> RefusalProblemCatalog", moduleText);
        Assert.Contains("public static readonly IReadOnlyDictionary<string, string> RefusalMap", moduleText);
        Assert.DoesNotContain("new RefusalProblemEntry(", outboxText);
        Assert.DoesNotContain("IReadOnlyList<RefusalProblemEntry> RefusalProblemCatalog", outboxText);
        Assert.DoesNotContain("IReadOnlyDictionary<string, string> RefusalMap", outboxText);
        Assert.DoesNotContain("refusals.Map(", outboxText);
        Assert.DoesNotContain("catalog.Replace(", outboxText);
        Assert.Contains("TasksModuleWiring.AddTasksRefusalMap(registry);", outboxText);
        Assert.Contains("TasksModuleWiring.ContributeGeneratedRefusals(refusals);", outboxText);
        Assert.Contains("TasksModuleWiring.ContributeGeneratedRefusalProblems(catalog);", outboxText);

        foreach (var code in new[] { "tasks.todo-not-found", "tasks.todo-already-completed" })
        {
            Assert.Equal(1, CountOccurrences(combined, $"new RefusalProblemEntry(\"{code}\""));
            Assert.Equal(1, CountOccurrences(combined, $"refusals.Map(\"{code}\""));
            Assert.Equal(1, CountOccurrences(combined, $"catalog.Replace(\"{code}\""));
        }
    }

    /// <summary>Module wiring owns the LiteBus configuration extension and its command contracts, while outbox wiring keeps the outbox configuration, recurring jobs, and producer verification.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OutboxWiringKeepsOutboxAndLiteBusResponsibilities()
    {
        var (moduleText, outboxText) = RenderTasksWiring();

        Assert.Contains("public static class TasksOutboxWiring", outboxText);
        Assert.Contains("public static void ConfigureGeneratedOutbox(OutboxModuleBuilder outbox)", outboxText);
        Assert.Contains("commands.Contracts.Register<AddTodoItemCommand>(\"tasks.add-todo-item\", 1);", moduleText);
        Assert.Contains("public static ILiteBusBuilder ConfigureGeneratedLiteBus(this ILiteBusBuilder liteBus)", moduleText);
        Assert.DoesNotContain("public static ILiteBusBuilder ConfigureGeneratedLiteBus(this ILiteBusBuilder liteBus)", outboxText);
        Assert.Contains("liteBus.AddOutbox(ConfigureGeneratedOutbox);", moduleText);
        Assert.Contains("public static void AddRecurringJobs(CommandModuleBuilder commands)", outboxText);
        Assert.Contains("public static void VerifyEventProducers(ICompositionModel composition)", outboxText);
    }

    /// <summary>Module wiring and outbox wiring compiled together declare each extension method exactly once, on the module wiring class, with no duplicate on the outbox wiring class.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ModuleAndOutboxWiringDeclareEachExtensionMethodExactlyOnce()
    {
        var (moduleText, outboxText) = RenderTasksWiring();
        var combined = moduleText + outboxText;

        foreach (var signature in new[]
        {
            "public static IServiceCollection AddTasksGeneratedServices(this IServiceCollection services)",
            "public static IServiceCollection AddGeneratedServices(this IServiceCollection services)",
            "public static ILiteBusBuilder ConfigureGeneratedLiteBus(this ILiteBusBuilder liteBus)",
            "public static IServiceCollection AddTasksMessageContracts(this IServiceCollection services)",
        })
        {
            Assert.Equal(1, CountOccurrences(combined, signature));
            Assert.Contains(signature, moduleText);
            Assert.DoesNotContain(signature, outboxText);
        }

        Assert.Contains("public sealed record RefusalProblemEntry", moduleText);
        Assert.DoesNotContain("public sealed record RefusalProblemEntry", outboxText);
        Assert.Contains("public sealed record ReactionFailurePolicyEntry", moduleText);
        Assert.DoesNotContain("public sealed record ReactionFailurePolicyEntry", outboxText);
        Assert.Contains("public sealed record OutboxHarvestEntry", outboxText);
        Assert.Contains("public static void ConfigureGeneratedOutbox(OutboxModuleBuilder outbox)", outboxText);
    }

    /// <summary>A recurring-command job is registered by AddRecurringJobs through its generated registration type, with the job namespace imported and no duplicate options method.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RecurringCommandJobIsRegisteredThroughAddRecurringJobs()
    {
        var spec = new ModuleWiringRenderer.LiteBusWiringSpec(
            [],
            [],
            [],
            [],
            [],
            [],
            [
                new ModuleWiringRenderer.RecurringJobEntry(
                    "job/tasks.send-due-reminders",
                    "SendDueReminders",
                    "Library.Tasks.Application.Jobs.SendDueReminders",
                    IntervalTicks: TimeSpan.FromMinutes(5).Ticks,
                    Kind: "recurring-command"),
            ],
            []);
        var uses = new List<ModuleWiringRenderer.WiredUseCase>
        {
            new("use-case/tasks.send-due-reminders", "command"),
        };
        var services = new ModuleWiringRenderer.GeneratedServices([], [], [], []);

        var moduleText = ModuleWiringRenderer.RenderDotnet("tasks", [], uses, "Library.Tasks", services, spec);
        var outboxText = ModuleWiringRenderer.RenderWiringClass(
            "tasks",
            "TasksOutboxWiring",
            emitGeneratedCodeAttribute: true,
            [],
            uses,
            "Library.Tasks",
            services,
            spec,
            isOutboxWiring: true);

        Assert.Contains("using Library.Tasks.Application.Jobs.SendDueReminders;", moduleText);
        Assert.Contains("SendDueRemindersRecurringRegistration.Register(commands);", moduleText);
        Assert.Equal(1, CountOccurrences(moduleText, "SendDueRemindersRecurringRegistration.Register(commands);"));
        Assert.Contains("SendDueRemindersRecurringRegistration.Register(commands);", outboxText);
        Assert.DoesNotContain("ConfigureSendDueRemindersOptions", moduleText);
        Assert.DoesNotContain("ConfigureSendDueRemindersOptions", outboxText);
    }

    /// <summary>Module wiring rendered without a LiteBus specification delegates the outbox configuration and recurring jobs to the outbox wiring class instead of emitting an empty body.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ModuleWiringWithoutLiteBusSpecificationDelegatesOutboxAndRecurringJobsToOutboxWiring()
    {
        var services = new ModuleWiringRenderer.GeneratedServices(
            [],
            [],
            [new ModuleWiringRenderer.OutboxHarvestEntry("Library.Tasks.Domain.TodoLists.TodoList")],
            []);
        var uses = new List<ModuleWiringRenderer.WiredUseCase>
        {
            new("use-case/tasks.add-todo-item", "command"),
        };

        var moduleText = ModuleWiringRenderer.RenderDotnet("tasks", [], uses, "Library.Tasks", services);

        Assert.Contains("TasksOutboxWiring.ConfigureGeneratedOutbox(outbox);", moduleText);
        Assert.Contains("TasksOutboxWiring.AddRecurringJobs(commands);", moduleText);
        Assert.DoesNotContain("outbox.HarvestDomainEvents<", moduleText);
    }

    /// <summary>A summary store configuration registers its summary document through ConfigureGeneratedProjections, which Configure invokes, while a non-summary configuration carries no projection method.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SummaryStoreConfigurationRegistersProjectionThroughConfigureGeneratedProjections()
    {
        var summary = MartenConfigurationsRenderer.RenderDotnet(
            new MartenConfigurationsRenderer.MartenConfiguration(
                "read-model/tasks.todo-list-summary",
                "tasks",
                "TodoListSummary",
                "Library.Tasks.ReadModels.TodoLists",
                HasIdentity: true,
                "Id",
                Indexes: []),
            "Library.Tasks");

        Assert.Contains("internal static void ConfigureGeneratedProjections(StoreOptions options)", summary);
        var configureCall = summary.IndexOf("ConfigureGeneratedProjections(options);", StringComparison.Ordinal);
        var projectionsDefinition = summary.IndexOf("internal static void ConfigureGeneratedProjections(StoreOptions options)", StringComparison.Ordinal);
        var documentMapping = summary.IndexOf("options.Schema.For<TodoListSummary>()", StringComparison.Ordinal);
        Assert.True(configureCall >= 0, "Configure invokes ConfigureGeneratedProjections.");
        Assert.True(projectionsDefinition > configureCall, "ConfigureGeneratedProjections is defined after Configure.");
        Assert.True(documentMapping > projectionsDefinition, "The summary document mapping sits inside ConfigureGeneratedProjections.");
        Assert.Contains("mapping.DatabaseSchemaName(\"tasks\");", summary);
        Assert.Contains("mapping.DocumentAlias(\"todo_list_summaries\");", summary);

        var plain = MartenConfigurationsRenderer.RenderDotnet(
            new MartenConfigurationsRenderer.MartenConfiguration(
                "aggregate/tasks.todo-list",
                "tasks",
                "TodoList",
                "Library.Tasks.Domain.TodoLists",
                HasIdentity: true,
                "Id",
                Indexes: []),
            "Library.Tasks");

        Assert.DoesNotContain("ConfigureGeneratedProjections", plain);
        Assert.Contains("options.Schema.For<TodoList>();", plain);
    }

    /// <summary>The sync plan supplies the summary store configuration to the generated module entry automatically, so its store hook calls the configuration that registers the summary projection.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanModuleEntryRegistersSummaryStoreConfigurationAutomatically()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ReadModelRecord("read-model/tasks.todo-list-summary", "tasks"),
            UseCaseRecord("use-case/tasks.add-todo-item", "tasks"));

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "module-wiring"));

        var entry = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("TasksModule.generated.cs", StringComparison.Ordinal));
        Assert.Contains("public void ConfigureStore(StoreOptions options)", entry.Content);
        Assert.Contains("Infrastructure.Persistence.TodoListSummaries", entry.Content);
        Assert.Contains("TodoListSummaryStoreConfiguration.Configure(options);", entry.Content);
    }

    /// <summary>Outbox wiring of a module holding neither refusals nor use cases references no module wiring type, because the sync plan generates no such type for that module.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OutboxWiringWithoutRefusalsOrUseCasesAppliesNoModuleWiringReference()
    {
        var bare = RenderOutboxWiring("reminders", [], []);

        Assert.Contains("public static class RemindersOutboxWiring", bare);
        Assert.Contains("public static void ContributeGeneratedRefusals(IRefusalWriter refusals)", bare);
        Assert.Contains("public static void ConfigureGeneratedOutbox(OutboxModuleBuilder outbox)", bare);
        Assert.Contains("public static ILiteBusBuilder ConfigureGeneratedLiteBus(this ILiteBusBuilder liteBus)", bare);
        Assert.Contains("public static IServiceCollection AddGeneratedServices(this IServiceCollection services)", bare);
        Assert.DoesNotContain("RemindersModuleWiring.", bare);
        Assert.DoesNotContain("refusals.Map(", bare);
        Assert.DoesNotContain("catalog.Replace(", bare);

        var withUseCase = RenderOutboxWiring(
            "reminders",
            [],
            [new ModuleWiringRenderer.WiredUseCase("use-case/reminders.send-due-reminders", "command")]);

        Assert.Contains("RemindersModuleWiring.ContributeGeneratedRefusals(refusals);", withUseCase);
        Assert.Contains("RemindersModuleWiring.ContributeGeneratedRefusalProblems(catalog);", withUseCase);
        Assert.DoesNotContain("ConfigureGeneratedLiteBus(this ILiteBusBuilder liteBus)", withUseCase);
        Assert.DoesNotContain("AddGeneratedServices(this IServiceCollection services)", withUseCase);
    }

    /// <summary>An unsubscribed module event is not staged, so no translator is generated for its domain event.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void UnsubscribedModuleEventGeneratesNoTranslator()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            AggregateRecord("aggregate/tasks.todo-list", "tasks"),
            DomainEventRecord("domain-event/tasks.todo-item-added", "tasks"),
            ModuleEventRecord("module-event/tasks.todo-item-added", "tasks", "domain-event/tasks.todo-item-added"));

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "outbox-wiring"));

        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.Contains("Translator.generated.cs", StringComparison.Ordinal));
        var wiring = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("OutboxWiring.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain("TodoItemAddedTranslator", wiring.Content);
        Assert.DoesNotContain("TranslateDomainEvent<TodoItemAddedDomainEvent", wiring.Content);
    }

    /// <summary>The sync plan collects one store configuration for a declared summary read model, and that configuration carries the explicit projection registration method.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanSummaryReadModelCarriesProjectionRegistration()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = TestModel.Model(TestModel.Config(temp.Path), ReadModelRecord("read-model/tasks.todo-list-summary", "tasks"));

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "marten-configurations"));

        var file = Assert.Single(plan.Files);
        Assert.EndsWith("TodoListSummaryStoreConfiguration.generated.cs", file.AbsolutePath);
        Assert.Contains("internal sealed class TodoListSummaryStoreConfiguration", file.Content);
        Assert.Contains("internal static void ConfigureGeneratedProjections(StoreOptions options)", file.Content);
        Assert.Contains("ConfigureGeneratedProjections(options);", file.Content);
    }

    /// <summary>Renders the module wiring and outbox wiring texts of the tasks module for the same refusals, use case, services, and LiteBus specification.</summary>
    /// <returns>The module wiring text and the outbox wiring text.</returns>
    private static (string ModuleText, string OutboxText) RenderTasksWiring()
    {
        var refusals = new List<RefusalEntry>
        {
            new("tasks", "tasks.todo-not-found", "The todo list was not found.", "refusals.yaml", "todo-lists") { Status = 404 },
            new("tasks", "tasks.todo-already-completed", "The todo item is already completed.", "refusals.yaml", "todo-lists") { Status = 409 },
        };
        var uses = new List<ModuleWiringRenderer.WiredUseCase>
        {
            new("use-case/tasks.add-todo-item", "command"),
        };
        var services = new ModuleWiringRenderer.GeneratedServices(
            [],
            [],
            [],
            [
                new ModuleWiringRenderer.RefusalProblemEntry("tasks.todo-not-found", 404, "The todo list was not found.", "tasks"),
                new ModuleWiringRenderer.RefusalProblemEntry("tasks.todo-already-completed", 409, "The todo item is already completed.", "tasks"),
            ]);
        var spec = new ModuleWiringRenderer.LiteBusWiringSpec(
            [],
            [],
            [new ModuleWiringRenderer.CommandContractEntry("AddTodoItemCommand", "tasks.add-todo-item")],
            [
                new ModuleWiringRenderer.RefusalContributionEntry("tasks.todo-not-found", "NotFound", "The todo list was not found.", false, 404),
                new ModuleWiringRenderer.RefusalContributionEntry("tasks.todo-already-completed", "Conflict", "The todo item is already completed.", false, 409),
            ],
            [],
            [],
            [],
            []);

        var moduleText = ModuleWiringRenderer.RenderDotnet("tasks", refusals, uses, "Library.Tasks", services, spec);
        var outboxText = ModuleWiringRenderer.RenderWiringClass(
            "tasks",
            "TasksOutboxWiring",
            emitGeneratedCodeAttribute: true,
            refusals,
            uses,
            "Library.Tasks",
            services,
            spec,
            isOutboxWiring: true);

        return (moduleText, outboxText);
    }

    /// <summary>Counts non-overlapping occurrences of one ordinal needle in one text.</summary>
    /// <param name="text">The text to search.</param>
    /// <param name="needle">The ordinal text to count.</param>
    /// <returns>The occurrence count.</returns>
    private static int CountOccurrences(string text, string needle)
    {
        var count = 0;
        var index = 0;

        while ((index = text.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += needle.Length;
        }

        return count;
    }

    /// <summary>Renders one outbox wiring text for a module from its refusals and use cases alone.</summary>
    /// <param name="module">The module slug.</param>
    /// <param name="refusals">The module refusals, in code order.</param>
    /// <param name="useCases">The module use cases.</param>
    /// <returns>The outbox wiring text.</returns>
    private static string RenderOutboxWiring(
        string module,
        IReadOnlyList<RefusalEntry> refusals,
        IReadOnlyList<ModuleWiringRenderer.WiredUseCase> useCases) =>
        ModuleWiringRenderer.RenderWiringClass(
            module,
            SyncNaming.ModulePascal(module) + "OutboxWiring",
            emitGeneratedCodeAttribute: true,
            refusals,
            useCases,
            "Library." + SyncNaming.ModulePascal(module),
            new ModuleWiringRenderer.GeneratedServices([], [], [], []),
            liteBus: null,
            isOutboxWiring: true);

    /// <summary>One use-case record with the given identifier and module folder.</summary>
    /// <param name="id">The use-case record identifier.</param>
    /// <param name="module">The module folder name.</param>
    /// <returns>The use-case record.</returns>
    private static Record UseCaseRecord(string id, string? module) => new()
    {
        Type = RecordTypes.UseCase,
        Id = id,
        Title = id,
        Module = module,
        Raw = JsonElement.Parse("{}"),
    };

    /// <summary>One aggregate record with the given identifier and module folder.</summary>
    /// <param name="id">The aggregate record identifier.</param>
    /// <param name="module">The module folder name.</param>
    /// <returns>The aggregate record.</returns>
    private static Record AggregateRecord(string id, string? module) => new()
    {
        Type = RecordTypes.Aggregate,
        Id = id,
        Title = id,
        Module = module,
        Raw = JsonElement.Parse("{}"),
    };

    /// <summary>One domain-event record with the given identifier and module folder.</summary>
    /// <param name="id">The domain-event record identifier.</param>
    /// <param name="module">The module folder name.</param>
    /// <returns>The domain-event record.</returns>
    private static Record DomainEventRecord(string id, string? module) => new()
    {
        Type = RecordTypes.DomainEvent,
        Id = id,
        Title = id,
        Module = module,
        Raw = JsonElement.Parse("{}"),
    };

    /// <summary>One module-event record translating one domain event.</summary>
    /// <param name="id">The module-event record identifier.</param>
    /// <param name="module">The module folder name.</param>
    /// <param name="translates">The translated domain-event identifier.</param>
    /// <returns>The module-event record.</returns>
    private static Record ModuleEventRecord(string id, string? module, string translates) => new()
    {
        Type = RecordTypes.ModuleEvent,
        Id = id,
        Title = id,
        Module = module,
        Raw = JsonElement.Parse("{\"translates\":\"" + translates + "\"}"),
    };

    /// <summary>One read-model record with the given identifier and module folder.</summary>
    /// <param name="id">The read-model record identifier.</param>
    /// <param name="module">The module folder name, or null outside a module folder.</param>
    /// <returns>The read-model record.</returns>
    private static Record ReadModelRecord(string id, string? module) => new()
    {
        Type = RecordTypes.ReadModel,
        Id = id,
        Title = id,
        Module = module,
        Raw = JsonElement.Parse("{}"),
    };
}
