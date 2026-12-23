using System.Text.Json;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves the focused refusal wiring alone registers every refusal code exactly once, the module entry delegates to the focused wiring classes, and Marten summary store configurations register their projection document through ConfigureGeneratedProjections.</summary>
public sealed class WiringAndProjectionsPrecisionTests
{
    /// <summary>Refusal wiring rendered for a module registers each refusal code in exactly one file, and the module entry and module wiring delegate their refusal helpers to refusal wiring.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ModuleAndOutboxWiringRegisterEachRefusalCodeExactlyOnce()
    {
        var (moduleText, refusalText, contractsText, outboxText, recurringText, entryText) = RenderTasksWiring();
        var combined = moduleText + refusalText + contractsText + outboxText + recurringText + entryText;

        Assert.Contains("public static class TasksRefusalWiring", refusalText);
        Assert.Contains("public static readonly IReadOnlyList<TasksRefusalProblemEntry> RefusalProblemCatalog", refusalText);
        Assert.Contains("public static readonly IReadOnlyDictionary<string, string> RefusalMap", refusalText);
        Assert.Contains("public static void AddTasksRefusalMap(System.Collections.Generic.IDictionary<string, string> registry)", refusalText);
        Assert.Contains("public static void ContributeGeneratedRefusals(IRefusalWriter refusals)", refusalText);
        Assert.Contains("public static void ContributeGeneratedRefusalProblems(IRefusalProblemCatalog catalog)", refusalText);

        foreach (var other in new[] { moduleText, contractsText, outboxText, recurringText, entryText })
        {
            Assert.DoesNotContain("new TasksRefusalProblemEntry(", other);
            Assert.DoesNotContain("IReadOnlyList<TasksRefusalProblemEntry> RefusalProblemCatalog", other);
            Assert.DoesNotContain("IReadOnlyDictionary<string, string> RefusalMap", other);
            Assert.DoesNotContain("refusals.Map(", other);
            Assert.DoesNotContain("catalog.Replace(", other);
        }

        Assert.Contains("TasksRefusalWiring.ContributeGeneratedRefusals(messaging.Refusals);", moduleText);
        Assert.Contains("TasksRefusalWiring.ContributeGeneratedRefusals(refusals);", entryText);
        Assert.Contains("TasksRefusalWiring.ContributeGeneratedRefusalProblems(catalog);", entryText);
        Assert.Contains("public sealed partial class TasksModule : IModule", entryText);

        foreach (var code in new[] { "tasks.todo-not-found", "tasks.todo-already-completed" })
        {
            Assert.Equal(1, CountOccurrences(combined, $"new TasksRefusalProblemEntry(\"{code}\""));
            Assert.Equal(
                1,
                CountOccurrences(combined, $"refusals.Map(\"{code}\"")
                + CountOccurrences(combined, $"refusals.Map(\n            \"{code}\""));
            Assert.Equal(
                1,
                CountOccurrences(combined, $"catalog.Replace(\"{code}\"")
                + CountOccurrences(combined, $"catalog.Replace(\n            \"{code}\""));
        }
    }

    /// <summary>Module wiring owns the LiteBus configuration extension and its command contracts, outbox wiring keeps the outbox configuration, recurring job wiring keeps job registration, and the module entry delegates to each focused class.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OutboxWiringKeepsOutboxAndLiteBusResponsibilities()
    {
        var (moduleText, refusalText, contractsText, outboxText, recurringText, entryText) = RenderTasksWiring();

        Assert.Contains("public static class TasksOutboxWiring", outboxText);
        Assert.Contains("public static readonly IReadOnlyList<TasksOutboxHarvestEntry> OutboxHarvestEntries", outboxText);
        Assert.Contains("public static void ConfigureGeneratedOutbox(OutboxModuleBuilder outbox)", outboxText);
        Assert.Contains("commands.Contracts.Register<AddTodoItemCommand>(\"tasks.add-todo-item\", 1);", moduleText);
        Assert.Contains("public static ILiteBusBuilder ConfigureGeneratedLiteBus(this ILiteBusBuilder liteBus)", moduleText);
        Assert.DoesNotContain("public static ILiteBusBuilder ConfigureGeneratedLiteBus(this ILiteBusBuilder liteBus)", outboxText);
        Assert.Contains("liteBus.AddOutbox(TasksOutboxWiring.ConfigureGeneratedOutbox);", moduleText);
        Assert.Contains("TasksRecurringJobWiring.AddRecurringJobs(commands);", moduleText);
        Assert.Contains("public static void VerifyEventProducers(ICompositionModel composition)", moduleText);
        Assert.DoesNotContain("public static void VerifyEventProducers(ICompositionModel composition)", outboxText);
        Assert.Contains("public static class TasksRecurringJobWiring", recurringText);
        Assert.Contains("public static readonly IReadOnlyList<TasksReactionFailurePolicyEntry> ReactionFailurePolicies", recurringText);
        Assert.Contains("public static readonly IReadOnlyList<TasksRecurringJobPolicyEntry> RecurringJobPolicies", recurringText);
        Assert.Contains("public static void AddRecurringJobs(CommandModuleBuilder commands)", recurringText);
        Assert.DoesNotContain("public static void AddRecurringJobs(CommandModuleBuilder commands)", outboxText);
        Assert.Contains("public static class TasksMessageContracts", contractsText);
        Assert.Contains("public static class TasksRefusalWiring", refusalText);
        Assert.DoesNotContain("public static class TasksRefusalWiring", moduleText);
        Assert.Contains("public static class TasksModuleWiring", moduleText);
        Assert.Contains("services.AddTasksGeneratedServices();", entryText);
        Assert.Contains("TasksRecurringJobWiring.AddRecurringJobs(commands);", entryText);
        Assert.Contains("TasksOutboxWiring.ConfigureGeneratedOutbox(outbox);", entryText);
        Assert.DoesNotContain("public static class TasksOutboxWiring", entryText);
    }

    /// <summary>The focused wiring classes compiled together declare each extension method exactly once, on its owning class, with no duplicate on any other wiring class, and each entry record stands in its own file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ModuleAndOutboxWiringDeclareEachExtensionMethodExactlyOnce()
    {
        var (moduleText, refusalText, contractsText, outboxText, recurringText, entryText) = RenderTasksWiring();
        var combined = moduleText + refusalText + contractsText + outboxText + recurringText + entryText;
        var texts = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["module"] = moduleText,
            ["refusal"] = refusalText,
            ["contracts"] = contractsText,
            ["outbox"] = outboxText,
            ["recurring"] = recurringText,
            ["entry"] = entryText,
        };
        var owners = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["public static IServiceCollection AddTasksGeneratedServices(this IServiceCollection services)"] = "module",
            ["public static IServiceCollection AddGeneratedServices(this IServiceCollection services)"] = "module",
            ["public static ILiteBusBuilder ConfigureGeneratedLiteBus(this ILiteBusBuilder liteBus)"] = "module",
            ["public static IServiceCollection AddTasksMessageContracts(this IServiceCollection services)"] = "contracts",
        };

        foreach (var (signature, owner) in owners)
        {
            Assert.Equal(1, CountOccurrences(combined, signature));
            Assert.Contains(signature, texts[owner]);

            foreach (var (name, text) in texts)
            {
                if (!string.Equals(name, owner, StringComparison.Ordinal))
                {
                    Assert.DoesNotContain(signature, text);
                }
            }
        }

        var messageContractRecord = ModuleWiringRenderer.RenderMessageContractRecordDotnet("tasks", "Library.Tasks");
        var refusalProblemRecord = ModuleWiringRenderer.RenderRefusalProblemEntryRecordDotnet("tasks", "Library.Tasks");
        var harvestRecord = ModuleWiringRenderer.RenderOutboxHarvestEntryRecordDotnet("tasks", "Library.Tasks");
        var failurePolicyRecord = ModuleWiringRenderer.RenderReactionFailurePolicyEntryRecordDotnet("tasks", "Library.Tasks");
        var recurringPolicyRecord = ModuleWiringRenderer.RenderRecurringJobPolicyEntryRecordDotnet("tasks", "Library.Tasks");

        Assert.Contains("public sealed record TasksMessageContract(string UseCaseId, string Kind);", messageContractRecord);
        Assert.Contains("public sealed record TasksRefusalProblemEntry(string Code, int Status, string Meaning, string Owner);", refusalProblemRecord);
        Assert.Contains("public sealed record TasksOutboxHarvestEntry(string AggregateName);", harvestRecord);
        Assert.Contains("public sealed record TasksReactionFailurePolicyEntry(", failurePolicyRecord);
        Assert.Contains("public sealed record TasksRecurringJobPolicyEntry(", recurringPolicyRecord);
        Assert.Contains("/// <implements>module/tasks#wiring</implements>", messageContractRecord);
        Assert.Contains("/// <implements>module/tasks#wiring</implements>", refusalProblemRecord);
        Assert.Contains("/// <implements>module/tasks#wiring</implements>", harvestRecord);
        Assert.Contains("/// <implements>module/tasks#wiring</implements>", failurePolicyRecord);
        Assert.Contains("/// <implements>module/tasks#wiring</implements>", recurringPolicyRecord);
        Assert.Contains("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>", messageContractRecord);

        foreach (var declaration in new[]
        {
            "public sealed record TasksMessageContract(",
            "public sealed record TasksRefusalProblemEntry(",
            "public sealed record TasksOutboxHarvestEntry(",
            "public sealed record TasksReactionFailurePolicyEntry(",
            "public sealed record TasksRecurringJobPolicyEntry(",
        })
        {
            Assert.DoesNotContain(declaration, combined);
        }

        Assert.Contains("IReadOnlyList<TasksMessageContract> MessageContracts", contractsText);
        Assert.Contains("IReadOnlyList<TasksRefusalProblemEntry> RefusalProblemCatalog", refusalText);
        Assert.Contains("IReadOnlyList<TasksOutboxHarvestEntry> OutboxHarvestEntries", outboxText);
        Assert.Contains("IReadOnlyList<TasksReactionFailurePolicyEntry> ReactionFailurePolicies", recurringText);
        Assert.Contains("IReadOnlyList<TasksRecurringJobPolicyEntry> RecurringJobPolicies", recurringText);
        Assert.Equal(1, CountOccurrences(combined, "public static void ConfigureGeneratedOutbox(OutboxModuleBuilder outbox)"));
        Assert.Contains("public static void ConfigureGeneratedOutbox(OutboxModuleBuilder outbox)", outboxText);
    }

    /// <summary>A recurring-command job is registered by the recurring job wiring AddRecurringJobs through its generated registration type, with the job namespace imported and no duplicate options method, while module wiring and outbox wiring only delegate to it.</summary>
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
        var services = new ModuleWiringRenderer.GeneratedServices([], [], [], []);

        var moduleText = ModuleWiringRenderer.RenderModuleWiringDotnet("tasks", "Library.Tasks", services, spec);
        var recurringText = ModuleWiringRenderer.RenderRecurringJobWiringDotnet("tasks", "Library.Tasks", spec);
        var outboxText = ModuleWiringRenderer.RenderOutboxWiringDotnet("tasks", "Library.Tasks", services, spec);

        Assert.Contains("using Library.Tasks.Application.Jobs.SendDueReminders;", recurringText);
        Assert.Contains("public static void AddRecurringJobs(CommandModuleBuilder commands)", recurringText);
        Assert.Contains("SendDueRemindersRecurringRegistration.Register(commands);", recurringText);
        Assert.Equal(1, CountOccurrences(recurringText, "SendDueRemindersRecurringRegistration.Register(commands);"));
        Assert.Contains("TasksRecurringJobWiring.AddRecurringJobs(commands);", moduleText);
        Assert.DoesNotContain("SendDueRemindersRecurringRegistration.Register(commands);", moduleText);
        Assert.DoesNotContain("SendDueRemindersRecurringRegistration.Register(commands);", outboxText);
        Assert.DoesNotContain("public static void AddRecurringJobs(CommandModuleBuilder commands)", outboxText);
        Assert.DoesNotContain("ConfigureSendDueRemindersOptions", moduleText);
        Assert.DoesNotContain("ConfigureSendDueRemindersOptions", recurringText);
        Assert.DoesNotContain("ConfigureSendDueRemindersOptions", outboxText);
    }

    /// <summary>Outbox wiring harvests <c>DomainEvents</c> for a modern kernel aggregate root and <c>StagedDomainEvents</c> for a legacy one.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OutboxWiringHarvestsDomainEventsOrStagedDomainEventsByKernelSurface()
    {
        var services = new ModuleWiringRenderer.GeneratedServices(
            [],
            [],
            [new ModuleWiringRenderer.OutboxHarvestEntry("Library.Tasks.Domain.TodoLists.TodoList")],
            []);

        var modern = ModuleWiringRenderer.RenderOutboxWiringDotnet("tasks", "Library.Tasks", services, liteBus: null, useStagedDomainEvents: false);
        var legacy = ModuleWiringRenderer.RenderOutboxWiringDotnet("tasks", "Library.Tasks", services, liteBus: null, useStagedDomainEvents: true);

        Assert.Contains("aggregate => aggregate.DomainEvents.Select(domainEvent => (object)domainEvent),", modern);
        Assert.DoesNotContain("StagedDomainEvents", modern);
        Assert.Contains("aggregate => aggregate.StagedDomainEvents.Select(domainEvent => (object)domainEvent),", legacy);
    }

    /// <summary>Module wiring rendered without a LiteBus specification delegates the outbox configuration to outbox wiring and recurring jobs to recurring job wiring instead of emitting an empty body, and the module entry delegates to both.</summary>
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
        var entryText = ModuleWiringRenderer.RenderModuleEntryDotnet("tasks", "Library.Tasks", "efcore", []);

        Assert.Contains("liteBus.AddOutbox(TasksOutboxWiring.ConfigureGeneratedOutbox);", moduleText);
        Assert.Contains("TasksRecurringJobWiring.AddRecurringJobs(commands);", moduleText);
        Assert.DoesNotContain("outbox.HarvestDomainEvents<", moduleText);
        Assert.Contains("TasksOutboxWiring.ConfigureGeneratedOutbox(outbox);", entryText);
        Assert.Contains("TasksRecurringJobWiring.AddRecurringJobs(commands);", entryText);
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

    /// <summary>Outbox wiring of a module holding neither refusals nor use cases carries no refusal, LiteBus, or service registration, and refusal contribution stays on the refusal wiring class.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OutboxWiringWithoutRefusalsOrUseCasesAppliesNoModuleWiringReference()
    {
        var bare = RenderOutboxWiring("reminders", [], []);

        Assert.Contains("public static class RemindersOutboxWiring", bare);
        Assert.Contains("public static void ConfigureGeneratedOutbox(OutboxModuleBuilder outbox)", bare);
        Assert.DoesNotContain("public static void ContributeGeneratedRefusals(IRefusalWriter refusals)", bare);
        Assert.DoesNotContain("public static ILiteBusBuilder ConfigureGeneratedLiteBus(this ILiteBusBuilder liteBus)", bare);
        Assert.DoesNotContain("public static IServiceCollection AddGeneratedServices(this IServiceCollection services)", bare);
        Assert.DoesNotContain("RemindersModuleWiring.", bare);
        Assert.DoesNotContain("refusals.Map(", bare);
        Assert.DoesNotContain("catalog.Replace(", bare);

        var withUseCase = RenderOutboxWiring(
            "reminders",
            [],
            [new ModuleWiringRenderer.WiredUseCase("use-case/reminders.send-due-reminders", "command")]);

        Assert.DoesNotContain("RemindersModuleWiring.", withUseCase);
        Assert.DoesNotContain("ContributeGeneratedRefusals", withUseCase);
        Assert.DoesNotContain("ConfigureGeneratedLiteBus(this ILiteBusBuilder liteBus)", withUseCase);
        Assert.DoesNotContain("AddGeneratedServices(this IServiceCollection services)", withUseCase);

        var refusalText = ModuleWiringRenderer.RenderRefusalWiringDotnet(
            "reminders",
            [],
            "Library.Reminders",
            new ModuleWiringRenderer.GeneratedServices([], [], [], []));

        Assert.Contains("public static class RemindersRefusalWiring", refusalText);
        Assert.Contains("public static void ContributeGeneratedRefusals(IRefusalWriter refusals)", refusalText);
        Assert.Contains("public static void ContributeGeneratedRefusalProblems(IRefusalProblemCatalog catalog)", refusalText);
        Assert.DoesNotContain("refusals.Map(", refusalText);
        Assert.DoesNotContain("catalog.Replace(", refusalText);

        var entryText = ModuleWiringRenderer.RenderModuleEntryDotnet("reminders", "Library.Reminders", "efcore", []);

        Assert.Contains("RemindersRefusalWiring.ContributeGeneratedRefusals(refusals);", entryText);
        Assert.Contains("RemindersRefusalWiring.ContributeGeneratedRefusalProblems(catalog);", entryText);
        Assert.Contains("RemindersOutboxWiring.ConfigureGeneratedOutbox(outbox);", entryText);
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

    /// <summary>The refusal, outbox, and recurring job wiring files carry no using whose namespace the rendered body never names, while the module wiring file keeps the dependency injection, JSON, and LINQ usings its startup verification body names.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void WiringFilesCarryOnlyUsingsTheirBodiesUse()
    {
        var (moduleText, refusalText, _, outboxText, recurringText, _) = RenderTasksWiring();

        Assert.Contains("using Microsoft.Extensions.DependencyInjection;", moduleText);
        Assert.Contains("using System.Text.Json;", moduleText);
        Assert.Contains("using System.Linq;", moduleText);

        foreach (var text in new[] { refusalText, outboxText, recurringText })
        {
            Assert.DoesNotContain("using System.Linq;", text, StringComparison.Ordinal);
            Assert.DoesNotContain("using System.Text.Json;", text, StringComparison.Ordinal);
            Assert.DoesNotContain("using Microsoft.Extensions.DependencyInjection;", text, StringComparison.Ordinal);
            Assert.Contains("using System;", text);
        }
    }

    /// <summary>A module event translating a domain event whose name shares a word with its aggregate registers the contract type name with the shared seam word stated once.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ModuleEventContractTypeNameDeduplicatesSharedSeamWord()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            DomainEventRecord("domain-event/bank-statement.statement-already-imported", "banking"),
            ModuleEventRecord(
                "module-event/banking.bank-statement-already-imported",
                "banking",
                "domain-event/bank-statement.statement-already-imported"));
        var target = new LiteSpec.Cli.Model.Configuration.SyncTarget(
            "contract-events",
            "dotnet",
            "apps/api/src/Modules/Library.{Module}",
            "Library.{Module}",
            "");

        var (contracts, _) = OutboxWiringRenderer.CollectContractAndInboundEvents(model, target, "banking");

        var contract = Assert.Single(contracts);
        Assert.Equal("BankStatementAlreadyImportedModuleEvent", contract.EventType);
        Assert.DoesNotContain("StatementStatement", contract.EventType, StringComparison.Ordinal);
    }

    /// <summary>Renders the focused wiring texts and the module entry text of the tasks module for the same refusals, use case, services, and LiteBus specification.</summary>
    /// <returns>The module wiring, refusal wiring, message contracts, outbox wiring, recurring job wiring, and module entry texts.</returns>
    private static (string ModuleText, string RefusalText, string ContractsText, string OutboxText, string RecurringText, string EntryText) RenderTasksWiring()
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

        var moduleText = ModuleWiringRenderer.RenderModuleWiringDotnet("tasks", "Library.Tasks", services, spec);
        var refusalText = ModuleWiringRenderer.RenderRefusalWiringDotnet("tasks", refusals, "Library.Tasks", services, spec);
        var contractsText = ModuleWiringRenderer.RenderMessageContractsDotnet("tasks", uses, "Library.Tasks");
        var outboxText = ModuleWiringRenderer.RenderOutboxWiringDotnet("tasks", "Library.Tasks", services, spec);
        var recurringText = ModuleWiringRenderer.RenderRecurringJobWiringDotnet("tasks", "Library.Tasks", spec);
        var entryText = ModuleWiringRenderer.RenderModuleEntryDotnet("tasks", "Library.Tasks", "efcore", []);

        return (moduleText, refusalText, contractsText, outboxText, recurringText, entryText);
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
        ModuleWiringRenderer.RenderOutboxWiringDotnet(
            module,
            "Library." + SyncNaming.ModulePascal(module),
            new ModuleWiringRenderer.GeneratedServices([], [], [], []),
            liteBus: null);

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
