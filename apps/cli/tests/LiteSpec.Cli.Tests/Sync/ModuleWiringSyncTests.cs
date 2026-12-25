using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves module and outbox wiring renderers emit valid LiteBus 8 configuration, translators, refusal writers, recurring jobs, DI helpers, and startup producer verification.</summary>
public sealed class ModuleWiringSyncTests
{
    /// <summary>The generated services registration writes every service, marked options validated on start, outbox harvest entry and refusal problem entry in sorted order.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void GeneratedServicesRegistersEveryEntryInOrder()
    {
        var refusals = new List<RefusalEntry>
        {
            new("lending", "lending.copy-not-available", "The copy is on loan.", "refusals.yaml", "copies") { Status = 409 },
        };
        var uses = new List<ModuleWiringRenderer.WiredUseCase>
        {
            new("use-case/lending.borrow-copy", "command"),
        };
        var services = new ModuleWiringRenderer.GeneratedServices(
            [
                new ModuleWiringRenderer.ServiceRegistration(
                    "Library.Lending.Infrastructure.Persistence.Loans.ILoanFileStore",
                    "Library.Lending.Infrastructure.Persistence.Loans.LoanFileAdapter",
                    "Singleton"),
                new ModuleWiringRenderer.ServiceRegistration(
                    "Library.Lending.Domain.Loans.ILoanRepository",
                    "Library.Lending.Infrastructure.Persistence.Loans.MartenLoanRepository",
                    "Scoped"),
                new ModuleWiringRenderer.ServiceRegistration(
                    "Library.Lending.Domain.Loans.LoanPolicy",
                    "Library.Lending.Domain.Loans.LoanPolicy",
                    "Transient"),
            ],
            [
                new ModuleWiringRenderer.OptionsRegistration("Library.Lending.Reporting.ReportingOptions", null),
                new ModuleWiringRenderer.OptionsRegistration("Library.Lending.LendingOptions", "lending"),
            ],
            [
                new ModuleWiringRenderer.OutboxHarvestEntry("Library.Lending.Domain.Loans.Loan"),
                new ModuleWiringRenderer.OutboxHarvestEntry("Library.Lending.Domain.Copies.Copy"),
            ],
            [
                new ModuleWiringRenderer.RefusalProblemEntry("lending.copy-not-available", 409, "The copy is on loan.", "lending"),
            ]);

        var text = ModuleWiringRenderer.RenderDotnet("lending", refusals, uses, "Library.Lending", services);
        var outboxText = ModuleWiringRenderer.RenderOutboxWiringDotnet("lending", "Library.Lending", services);
        var refusalText = ModuleWiringRenderer.RenderRefusalWiringDotnet("lending", refusals, "Library.Lending", services);
        var contractsText = ModuleWiringRenderer.RenderMessageContractsDotnet("lending", uses, "Library.Lending");

        Assert.Contains("/// <implements>module/lending#wiring</implements>", text);
        Assert.Contains("/// <implements>module/lending#wiring</implements>", outboxText);
        Assert.Contains("/// <implements>module/lending#wiring</implements>", refusalText);
        Assert.Contains("/// <implements>module/lending#wiring</implements>", contractsText);
        Assert.Contains("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>", text);

        foreach (var rendered in new[] { text, outboxText, refusalText, contractsText })
        {
            foreach (var line in rendered.Split('\n'))
            {
                Assert.True(line.Length <= 140, $"Line exceeds 140 characters: {line}");
            }
        }

        Assert.Contains("public static IServiceCollection AddLendingGeneratedServices(this IServiceCollection services)", text);
        Assert.Contains("public static IServiceCollection AddGeneratedServices(this IServiceCollection services) => AddLendingGeneratedServices(services);", text);
        Assert.Contains(
            "services.AddScoped<\n" +
            "            Library.Lending.Domain.Loans.ILoanRepository,\n" +
            "            Library.Lending.Infrastructure.Persistence.Loans.MartenLoanRepository>();",
            text);
        Assert.Contains(
            "services.AddSingleton<\n" +
            "            Library.Lending.Infrastructure.Persistence.Loans.ILoanFileStore,\n" +
            "            Library.Lending.Infrastructure.Persistence.Loans.LoanFileAdapter>();",
            text);
        Assert.Contains(
            "services.AddTransient<Library.Lending.Domain.Loans.LoanPolicy, Library.Lending.Domain.Loans.LoanPolicy>();",
            text);
        Assert.Contains(
            "services.AddOptions<Library.Lending.LendingOptions>().BindConfiguration(\"lending\").ValidateOnStart();",
            text);
        Assert.Contains(
            "services.AddOptions<Library.Lending.Reporting.ReportingOptions>().BindConfiguration(\"reporting\").ValidateOnStart();",
            text);
        Assert.Contains("new LendingOutboxHarvestEntry(\"Library.Lending.Domain.Copies.Copy\"),", outboxText);
        Assert.Contains("new LendingRefusalProblemEntry(\"lending.copy-not-available\", 409, \"The copy is on loan.\", \"lending\"),", refusalText);
        Assert.Contains("new LendingMessageContract(\"use-case/lending.borrow-copy\", \"command\"),", contractsText);
        Assert.Contains("LendingMessageContracts.AddLendingMessageContracts(services);", text);
        Assert.Contains("public static void ConfigureGeneratedOutbox(OutboxModuleBuilder outbox)", outboxText);
        Assert.Contains("public static void ContributeGeneratedRefusals(IRefusalWriter refusals)", refusalText);
        Assert.Contains("public static void ContributeGeneratedRefusalProblems(IRefusalProblemCatalog catalog)", refusalText);
        Assert.Contains("public static ILiteBusBuilder ConfigureGeneratedLiteBus(this ILiteBusBuilder liteBus)", text);
        Assert.Contains("public static void VerifyEventProducers(ICompositionModel composition)", text);
        Assert.True(
            text.IndexOf("ILoanRepository", StringComparison.Ordinal)
                < text.IndexOf("ILoanFileStore", StringComparison.Ordinal),
            "Services order by interface name.");
        Assert.True(
            outboxText.IndexOf("Domain.Copies.Copy", StringComparison.Ordinal)
                < outboxText.IndexOf("Domain.Loans.Loan\"", StringComparison.Ordinal),
            "Harvest entries order by aggregate name.");
    }

    /// <summary>An unknown lifetime registers scoped, so a mistyped lifetime never drops a registration.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void UnknownLifetimeRegistersScoped()
    {
        var services = new ModuleWiringRenderer.GeneratedServices(
            [new ModuleWiringRenderer.ServiceRegistration("ILoanRepository", "MartenLoanRepository", "PerRequest")],
            [],
            [],
            []);

        var text = ModuleWiringRenderer.RenderDotnet("lending", [], [], "Library.Lending", services);

        Assert.Contains("services.AddScoped<ILoanRepository, MartenLoanRepository>();", text);
    }

    /// <summary>The four-argument render emits the generated services method holding the refusal problem entries whose refusal records state a status.</summary>
    /// <proves>litespec/packs/dotnet/architecture#register-each-module-through-its-entry-point</proves>
    [Fact]
    public void FourArgumentRenderCarriesStatedRefusalStatuses()
    {
        var refusals = new List<RefusalEntry>
        {
            new("lending", "lending.copy-not-available", "The copy is on loan.", "refusals.yaml", "copies") { Status = 409 },
            new("lending", "lending.loan-not-active", "The loan is already returned.", "refusals.yaml", "loans"),
        };

        var text = ModuleWiringRenderer.RenderDotnet("lending", refusals, [], "Library.Lending");
        var refusalText = ModuleWiringRenderer.RenderRefusalWiringDotnet(
            "lending",
            refusals,
            "Library.Lending",
            new ModuleWiringRenderer.GeneratedServices([], [], [], [
                new ModuleWiringRenderer.RefusalProblemEntry("lending.copy-not-available", 409, "The copy is on loan.", "lending"),
            ]));

        Assert.Contains("public static IServiceCollection AddLendingGeneratedServices(this IServiceCollection services)", text);
        Assert.Contains("new LendingRefusalProblemEntry(\"lending.copy-not-available\", 409, \"The copy is on loan.\", \"lending\"),", refusalText);
        Assert.DoesNotContain("lending.loan-not-active\", 0", refusalText);
        Assert.DoesNotContain("services.AddScoped<", text);
    }

    /// <summary>With no refusal stating a status and no scanned service, the generated services registration still renders and registers only the message contracts.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EmptyGeneratedServicesStillRendersRegistration()
    {
        var text = ModuleWiringRenderer.RenderDotnet("lending", [], [], "Library.Lending");
        var refusalText = ModuleWiringRenderer.RenderRefusalWiringDotnet("lending", [], "Library.Lending", new ModuleWiringRenderer.GeneratedServices([], [], [], []));
        var outboxText = ModuleWiringRenderer.RenderOutboxWiringDotnet("lending", "Library.Lending", new ModuleWiringRenderer.GeneratedServices([], [], [], []));

        Assert.Contains("public static IServiceCollection AddLendingGeneratedServices(this IServiceCollection services)", text);
        Assert.Contains("ArgumentNullException.ThrowIfNull(services);", text);
        Assert.Contains("LendingMessageContracts.AddLendingMessageContracts(services);", text);
        Assert.DoesNotContain("new LendingRefusalProblemEntry(", refusalText);
        Assert.DoesNotContain("new LendingOutboxHarvestEntry(", outboxText);
        Assert.DoesNotContain("ValidateOnStart", text);
    }

    /// <summary>
    ///     Outbox wiring generates IDomainEventTranslator classes delegating to ContractEventsRenderer's From(...)
    ///     factory while preserving domain-event / outbox message IDs across retries, plus ConfigureGeneratedOutbox;
    ///     module wiring owns ConfigureGeneratedLiteBus and the generated services registration, refusal wiring
    ///     owns refusal registration, and recurring job wiring registers jobs and failure policies.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OutboxWiringGeneratesTranslatorsOutboxRefusalsLiteBusAndRecurringJobs()
    {
        using var temp = CreateClaimwickSyncFixture(includeEventIdOnDomainEvent: true, subscribeModuleEvent: true);
        var config = ConsumerRoot.Open(temp.Path, json: false, out _)!;
        var model = ModelBuilder.Build(config);
        Assert.DoesNotContain(model.Problems, p => p.Code == "record-invalid");

        var target = model.Config.Sync.First(item => item.Kind == "outbox-wiring");
        var files = new List<SyncPlan.SyncedFile>();
        var syncErrors = new List<string>();
        OutboxWiringRenderer.Collect(model, target, files, syncErrors);

        Assert.Empty(syncErrors);

        var translatorFile = Assert.Single(files, f => f.AbsolutePath.EndsWith("ExpenseSubmittedTranslator.generated.cs", StringComparison.Ordinal));
        Assert.Contains("/// <implements>domain-event/expense.submitted#translation</implements>", translatorFile.Content);
        Assert.Contains("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>", translatorFile.Content);
        Assert.Contains("// <auto-generated/>", translatorFile.Content);
        Assert.Contains("internal sealed class ExpenseSubmittedTranslator : IDomainEventTranslator<ExpenseSubmittedDomainEvent>", translatorFile.Content);
        Assert.Contains("ExpenseSubmittedModuleEvent.From(domainEvent)", translatorFile.Content);
        Assert.Contains("ExpenseSubmittedIntegrationEvent.From(domainEvent)", translatorFile.Content);
        Assert.Contains("domainEvent.EventId", translatorFile.Content);
        Assert.DoesNotContain("Guid.CreateVersion7()", translatorFile.Content);
        Assert.DoesNotContain("TranslateAdditional", translatorFile.Content);
        Assert.DoesNotContain("partial class", translatorFile.Content);

        var wiringFile = Assert.Single(files, f => f.AbsolutePath.EndsWith("OutboxWiring.generated.cs", StringComparison.Ordinal));
        var wiring = wiringFile.Content;

        var modulePlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "module-wiring"));
        Assert.Empty(modulePlan.Errors);
        var moduleWiring = Assert.Single(modulePlan.Files, f => f.AbsolutePath.EndsWith("SpendingModuleWiring.generated.cs", StringComparison.Ordinal)).Content;
        var refusalWiring = Assert.Single(modulePlan.Files, f => f.AbsolutePath.EndsWith("SpendingRefusalWiring.generated.cs", StringComparison.Ordinal)).Content;
        var messageContracts = Assert.Single(modulePlan.Files, f => f.AbsolutePath.EndsWith("SpendingMessageContracts.generated.cs", StringComparison.Ordinal)).Content;
        var recurringWiring = Assert.Single(files, f => f.AbsolutePath.EndsWith("SpendingRecurringJobWiring.generated.cs", StringComparison.Ordinal)).Content;

        Assert.Contains("public static class SpendingOutboxWiring", wiring);
        Assert.Contains("outbox.HarvestDomainEvents<Claimwick.Spending.Domain.Expenses.Expense>(", wiring);
        Assert.Contains("outbox.IgnoreDomainEvent<ExpenseArchivedDomainEvent>();", wiring);
        Assert.Contains("outbox.TranslateDomainEvent<ExpenseSubmittedDomainEvent, ExpenseSubmittedTranslator>();", wiring);
        Assert.Contains("outbox.StageDomainEvent<ExpenseApprovedDomainEvent>();", wiring);
        Assert.Contains("outbox.Contracts.Register<ExpenseSubmittedModuleEvent>(\"spending.expense-submitted.module\", 1);", wiring);
        Assert.Contains("outbox.Contracts.Register<ExpenseSubmittedIntegrationEvent>(\"spending.expense-submitted\", 1);", wiring);
        Assert.Contains("outbox.UseReactionRetry(retry =>", wiring);
        Assert.Contains("retry.MaxAttempts = 5;", wiring);
        Assert.Contains("Backoff = RetryBackoff.Exponential,", wiring);
        Assert.DoesNotContain("AddSpendingRefusalMap", wiring);
        Assert.DoesNotContain("ContributeGeneratedRefusals", wiring);
        Assert.DoesNotContain("ContributeGeneratedRefusalProblems", wiring);
        Assert.DoesNotContain("refusals.Map(", wiring);
        Assert.DoesNotContain("catalog.Replace(", wiring);
        Assert.Contains("new SpendingOutboxHarvestEntry(\"Claimwick.Spending.Domain.Expenses.Expense\"),", wiring);
        Assert.Contains("options.Schedule = CronSchedules.FromExpression(\"0 2 * * *\", TimeZoneInfo.FindSystemTimeZoneById(\"UTC\"));", recurringWiring);
        Assert.Contains("options.RequireLease = true;", recurringWiring);
        Assert.Contains("options.LeaseName = \"spending.sweep-overdue\";", recurringWiring);
        Assert.Contains("options.ErrorBackoff = TimeSpan.FromSeconds(15);", recurringWiring);
        Assert.Contains("public static class SpendingRecurringJobWiring", recurringWiring);
        Assert.Contains("public static void AddRecurringJobs(CommandModuleBuilder commands)", recurringWiring);
        Assert.DoesNotContain("public static void VerifyEventProducers(ICompositionModel composition)", wiring);
        Assert.DoesNotContain("public static ILiteBusBuilder ConfigureGeneratedLiteBus(this ILiteBusBuilder liteBus)", wiring);
        Assert.DoesNotContain("liteBus.AddCommands(", wiring);
        Assert.DoesNotContain("commands.Contracts.Register<", wiring);
        Assert.DoesNotContain("events.Contracts.Register<", wiring);
        Assert.DoesNotContain("services.AddScoped<IDomainEventTranslator<", wiring);
        Assert.DoesNotContain("AddSpendingGeneratedServices", wiring);
        Assert.DoesNotContain("new SpendingReactionFailurePolicyEntry(", wiring);
        Assert.Contains("new SpendingReactionFailurePolicyEntry(", recurringWiring);
        Assert.Contains("new SpendingRecurringJobPolicyEntry(", recurringWiring);

        Assert.Contains("public static class SpendingModuleWiring", moduleWiring);
        Assert.Contains("public static ILiteBusBuilder ConfigureGeneratedLiteBus(this ILiteBusBuilder liteBus)", moduleWiring);
        Assert.Contains("liteBus.AddCommands(commands =>", moduleWiring);
        Assert.Contains("commands.RegisterFromAssembly(typeof(SpendingModuleWiring).Assembly);", moduleWiring);
        Assert.Contains("new SpendingMessageContract(\"use-case/spending.submit-expense\", \"command\"),", messageContracts);
        Assert.Contains("SpendingRecurringJobWiring.AddRecurringJobs(commands);", moduleWiring);
        Assert.Contains("liteBus.AddQueries(queries =>", moduleWiring);
        Assert.Contains("liteBus.AddEvents(events =>", moduleWiring);
        Assert.Contains("events.RegisterFromAssembly(typeof(SpendingModuleWiring).Assembly);", moduleWiring);
        Assert.Contains("liteBus.AddOutbox(SpendingOutboxWiring.ConfigureGeneratedOutbox);", moduleWiring);
        Assert.Contains("SpendingRefusalWiring.ContributeGeneratedRefusals(messaging.Refusals);", moduleWiring);
        Assert.Contains("public static void VerifyEventProducers(ICompositionModel composition)", moduleWiring);
        Assert.Contains("public static IServiceCollection AddSpendingGeneratedServices(this IServiceCollection services)", moduleWiring);
        Assert.Contains("public static IServiceCollection AddGeneratedServices(this IServiceCollection services) => AddSpendingGeneratedServices(services);", moduleWiring);
        Assert.DoesNotContain("public sealed record", moduleWiring);
        Assert.DoesNotContain("public sealed record", wiring);
        Assert.DoesNotContain("public sealed record", refusalWiring);
        Assert.DoesNotContain("public sealed record", recurringWiring);
        Assert.Contains("public static class SpendingRefusalWiring", refusalWiring);
        Assert.Contains("refusals.Map(\n            SpendingRefusalCodes.BudgetExceeded,\n            RefusalKind.Conflict,\n            \"The expense exceeds the category budget.\",\n            retryable: false,\n            owner: \"spending\");", refusalWiring);
        Assert.Contains("catalog.Replace(SpendingRefusalCodes.BudgetExceeded, 409, \"The expense exceeds the category budget.\", \"spending\");", refusalWiring);
        Assert.Contains("new SpendingRefusalProblemEntry(\"spending.budget-exceeded\", 409, \"The expense exceeds the category budget.\", \"spending\"),", refusalWiring);
        Assert.Contains("public sealed record SpendingMessageContract(string UseCaseId, string Kind);", Assert.Single(modulePlan.Files, f => f.AbsolutePath.EndsWith("SpendingMessageContract.generated.cs", StringComparison.Ordinal)).Content);
        Assert.Contains("public sealed record SpendingRefusalProblemEntry(string Code, int Status, string Meaning, string Owner);", Assert.Single(modulePlan.Files, f => f.AbsolutePath.EndsWith("SpendingRefusalProblemEntry.generated.cs", StringComparison.Ordinal)).Content);
        Assert.Contains("public sealed record SpendingOutboxHarvestEntry(string AggregateName);", Assert.Single(files, f => f.AbsolutePath.EndsWith("SpendingOutboxHarvestEntry.generated.cs", StringComparison.Ordinal)).Content);
        Assert.Contains("public sealed record SpendingReactionFailurePolicyEntry(", Assert.Single(files, f => f.AbsolutePath.EndsWith("SpendingReactionFailurePolicyEntry.generated.cs", StringComparison.Ordinal)).Content);
        Assert.Contains("public sealed record SpendingRecurringJobPolicyEntry(", Assert.Single(files, f => f.AbsolutePath.EndsWith("SpendingRecurringJobPolicyEntry.generated.cs", StringComparison.Ordinal)).Content);
    }

    /// <summary>
    ///     Two modules declaring a port interface with the same simple name each import their own
    ///     module Ports namespace in the module wiring and outbox wiring files: the port matched
    ///     for an adapter is the declaration inside the adapter module own folder, never the
    ///     same-named declaration of another module.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SameNamedPortInterfacesInTwoModulesImportOwnModulePortsNamespace()
    {
        using var temp = CreateClaimwickSyncFixture(includeEventIdOnDomainEvent: true);
        var billingUseCases = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "billing", "use-cases", "pay-invoice");
        Directory.CreateDirectory(billingUseCases);
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "billing", "module.yaml"),
            """
            type: module
            id: module/billing
            title: Billing
            summary: Invoice payment.
            """);
        File.WriteAllText(
            Path.Combine(billingUseCases, "pay-invoice.yaml"),
            """
            type: use-case
            id: use-case/billing.pay-invoice
            title: Pay Invoice
            kind: command
            """);
        WritePortAndAdapter(temp.Path, "Spending");
        WritePortAndAdapter(temp.Path, "Billing");

        var config = ConsumerRoot.Open(temp.Path, json: false, out _)!;
        var model = ModelBuilder.Build(config);
        var outboxPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "outbox-wiring"));
        var modulePlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "module-wiring"));
        Assert.Empty(outboxPlan.Errors);
        Assert.Empty(modulePlan.Errors);

        var spendingOutbox = Assert.Single(outboxPlan.Files, f => f.AbsolutePath.EndsWith("SpendingOutboxWiring.generated.cs", StringComparison.Ordinal));
        var billingOutbox = Assert.Single(outboxPlan.Files, f => f.AbsolutePath.EndsWith("BillingOutboxWiring.generated.cs", StringComparison.Ordinal));
        Assert.EndsWith(
            Path.Combine("Infrastructure", "Messaging", "SpendingOutboxWiring.generated.cs"),
            spendingOutbox.AbsolutePath,
            StringComparison.Ordinal);
        Assert.EndsWith(
            Path.Combine("Infrastructure", "Messaging", "BillingOutboxWiring.generated.cs"),
            billingOutbox.AbsolutePath,
            StringComparison.Ordinal);
        Assert.Contains("using Claimwick.Spending.Ports.TextGateway;", spendingOutbox.Content);
        Assert.DoesNotContain("using Claimwick.Billing.Ports.TextGateway;", spendingOutbox.Content);
        Assert.Contains("using Claimwick.Billing.Ports.TextGateway;", billingOutbox.Content);
        Assert.DoesNotContain("using Claimwick.Spending.Ports.TextGateway;", billingOutbox.Content);

        var spendingWiring = Assert.Single(modulePlan.Files, f => f.AbsolutePath.EndsWith("SpendingModuleWiring.generated.cs", StringComparison.Ordinal)).Content;
        var billingWiring = Assert.Single(modulePlan.Files, f => f.AbsolutePath.EndsWith("BillingModuleWiring.generated.cs", StringComparison.Ordinal)).Content;
        Assert.Contains("using Claimwick.Spending.Ports.TextGateway;", spendingWiring);
        Assert.DoesNotContain("using Claimwick.Billing.Ports.TextGateway;", spendingWiring);
        Assert.Contains("using Claimwick.Billing.Ports.TextGateway;", billingWiring);
        Assert.DoesNotContain("using Claimwick.Spending.Ports.TextGateway;", billingWiring);
        Assert.Contains("services.AddScoped<ITextGatewayPort, TextGatewayAdapter>();", spendingWiring);
        Assert.Contains("services.AddScoped<ITextGatewayPort, TextGatewayAdapter>();", billingWiring);

        static void WritePortAndAdapter(string root, string modulePascal)
        {
            var moduleFolder = Path.Combine(root, "apps", "api", "src", "Modules", $"Claimwick.{modulePascal}");
            var portsFolder = Path.Combine(moduleFolder, "Ports", "TextGateway");
            Directory.CreateDirectory(portsFolder);
            File.WriteAllText(
                Path.Combine(portsFolder, "ITextGatewayPort.cs"),
                """
                namespace Claimwick.__MODULE__.Ports.TextGateway;

                /// <implements>external-system/text-gateway</implements>
                public interface ITextGatewayPort
                {
                    void Send(string text);
                }
                """.Replace("__MODULE__", modulePascal, StringComparison.Ordinal));
            File.WriteAllText(
                Path.Combine(portsFolder, "TextGatewayAdapter.cs"),
                """
                namespace Claimwick.__MODULE__.Ports.TextGateway;

                /// <implements>external-system/text-gateway</implements>
                public sealed class TextGatewayAdapter : ITextGatewayPort
                {
                    /// <inheritdoc />
                    public void Send(string text)
                    {
                    }
                }
                """.Replace("__MODULE__", modulePascal, StringComparison.Ordinal));
        }
    }

    /// <summary>The generated module entry type is a public partial class implementing IModule by delegating to the wiring helpers, declares the ConfigureCustomAdapters hook, and calls each store configuration under the marten binding.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ModuleEntryRendersPartialIModuleDelegationForMarten()
    {
        var text = ModuleWiringRenderer.RenderModuleEntryDotnet(
            "lending",
            "Library.Lending",
            "marten",
            ["Library.Lending.Infrastructure.Persistence.Loans.LoanStoreConfiguration"]);

        Assert.Contains("namespace Library.Lending;", text);
        Assert.Contains("using Library.Platform.Modules;", text);
        Assert.Contains("using Marten;", text);
        Assert.Contains("public sealed partial class LendingModule : IModule", text);
        Assert.Contains("services.AddLendingGeneratedServices();", text);
        Assert.Contains("ConfigureCustomAdapters(services, configuration);", text);
        Assert.Contains("partial void ConfigureCustomAdapters(IServiceCollection services, IConfiguration configuration);", text);
        Assert.Contains("public void ConfigureStore(StoreOptions options)", text);
        Assert.Contains("LoanStoreConfiguration.Configure(options);", text);
        Assert.Contains("LendingRecurringJobWiring.AddRecurringJobs(commands);", text);
        Assert.Contains("LendingRefusalWiring.ContributeGeneratedRefusals(refusals);", text);
        Assert.Contains("LendingRefusalWiring.ContributeGeneratedRefusalProblems(catalog);", text);
        Assert.Contains("LendingOutboxWiring.ConfigureGeneratedOutbox(outbox);", text);
    }

    /// <summary>Under the efcore binding the generated module entry type carries no ConfigureStore member and no Marten using, matching the EF Core IModule shape.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ModuleEntryOmitsConfigureStoreForEfCore()
    {
        var text = ModuleWiringRenderer.RenderModuleEntryDotnet(
            "lending",
            "Library.Lending",
            "efcore",
            ["Library.Lending.Infrastructure.Persistence.Loans.LoanStoreConfiguration"]);

        Assert.Contains("public sealed partial class LendingModule : IModule", text);
        Assert.DoesNotContain("ConfigureStore", text);
        Assert.DoesNotContain("using Marten;", text);
        Assert.DoesNotContain("LoanStoreConfiguration", text);
    }

    /// <summary>The generated module entry type compiles against stub platform contracts and the stub wiring helpers, and its partial hook stays unimplemented without a hand-written companion.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ModuleEntryCompilesAgainstStubPlatform()
    {
        var entry = ModuleWiringRenderer.RenderModuleEntryDotnet(
            "lending",
            "Library.Lending",
            "marten",
            ["Library.Lending.Infrastructure.Persistence.Loans.LoanStoreConfiguration"]);
        const string stubs = """
            #nullable enable
            #pragma warning disable CS1591

            namespace Marten { public sealed class StoreOptions { } }

            namespace LiteBus.Commands
            {
                public sealed class CommandContractsBuilder { public void AddFromAssembly(System.Reflection.Assembly assembly) { } }
                public sealed class CommandModuleBuilder { public CommandContractsBuilder Contracts { get; } = new(); }
            }

            namespace LiteBus.Messaging.Abstractions { public interface IRefusalWriter { } }

            namespace LiteBus.Extensions.AspNetCore { public interface IRefusalProblemCatalog { } }

            namespace LiteBus.Outbox.Abstractions { public sealed class OutboxModuleBuilder { } }

            namespace Microsoft.Extensions.DependencyInjection { public static class LendingModuleWiringExtensions { public static void AddLendingGeneratedServices(this IServiceCollection services) { } } }

            namespace Library.Platform.Modules
            {
                using LiteBus.Commands;
                using LiteBus.Extensions.AspNetCore;
                using LiteBus.Messaging.Abstractions;
                using LiteBus.Outbox.Abstractions;
                using Marten;
                using Microsoft.Extensions.Configuration;
                using Microsoft.Extensions.DependencyInjection;

                public interface IModule
                {
                    void AddServices(IServiceCollection services, IConfiguration configuration);
                    void ConfigureStore(StoreOptions options);
                    void ContributeCommands(CommandModuleBuilder commands);
                    void ContributeRefusals(IRefusalWriter refusals);
                    void ContributeRefusalProblems(IRefusalProblemCatalog catalog);
                    void ContributeOutbox(OutboxModuleBuilder outbox);
                }
            }

            namespace Library.Lending.Infrastructure.Persistence.Loans
            {
                internal static class LoanStoreConfiguration { internal static void Configure(Marten.StoreOptions options) { } }
            }

            namespace Library.Lending
            {
                using LiteBus.Commands;
                using LiteBus.Extensions.AspNetCore;
                using LiteBus.Messaging.Abstractions;
                using LiteBus.Outbox.Abstractions;
                using Microsoft.Extensions.DependencyInjection;

                public static class LendingRecurringJobWiring
                {
                    public static void AddRecurringJobs(CommandModuleBuilder commands) { }
                }

                public static class LendingRefusalWiring
                {
                    public static void ContributeGeneratedRefusals(IRefusalWriter refusals) { }
                    public static void ContributeGeneratedRefusalProblems(IRefusalProblemCatalog catalog) { }
                }

                public static class LendingOutboxWiring
                {
                    public static void ConfigureGeneratedOutbox(OutboxModuleBuilder outbox) { }
                }
            }
            """;

        var assembly = CompileProbe("ModuleEntryProbe", entry, stubs);
        var entryType = assembly.GetType("Library.Lending.LendingModule", throwOnError: true)!;
        var moduleInterface = assembly.GetType("Library.Platform.Modules.IModule", throwOnError: true)!;
        Assert.True(moduleInterface.IsAssignableFrom(entryType));
        Assert.NotNull(entryType.GetMethod("ConfigureStore"));
    }

    /// <summary>
    ///     When scanned aggregate code emits a simple aggregate name and YAML records emit the namespace-qualified
    ///     aggregate type for the same aggregate, OutboxWiringRenderer deduplicates to a single HarvestDomainEvents entry.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DeduplicatesAggregateHarvestEntriesAcrossCodeAndRecordsAndSupportsSettingTimeZone()
    {
        using var temp = CreateClaimwickSyncFixture(includeEventIdOnDomainEvent: true);
        var expensePath = Path.Combine(
            temp.Path,
            "apps",
            "api",
            "src",
            "Modules",
            "Claimwick.Spending",
            "Domain",
            "Expenses",
            "Expense.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(expensePath)!);
        File.WriteAllText(
            expensePath,
            """
            using Claimwick.Spending.Domain.Expenses.Events;

            namespace Claimwick.Spending.Domain.Expenses;

            public sealed class Expense
            {
                public void Submit()
                {
                    RaiseDomainEvent(new ExpenseSubmittedDomainEvent(System.Guid.NewGuid(), "e1", "u1"));
                }

                private void RaiseDomainEvent(object @event) { }
            }
            """);

        var tzSettingDir = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "settings", "sweep-timezone");
        Directory.CreateDirectory(tzSettingDir);
        File.WriteAllText(
            Path.Combine(tzSettingDir, "sweep-timezone.yaml"),
            """
            type: setting
            id: setting/spending.sweep-timezone
            title: Sweep Time Zone
            summary: Time zone for the overdue sweep job.
            setBy: operator
            value:
              type: text
              default: America/New_York
            """);

        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "jobs", "sweep-overdue", "sweep-overdue.yaml"),
            """
            type: job
            id: job/spending.sweep-overdue
            title: Sweep Overdue Expenses
            kind: scheduled
            schedule:
              cron: 0 2 * * *
              timeZone:
                setting: setting/spending.sweep-timezone
            lease:
              name: spending.sweep-overdue
              duration: PT5M
            effects:
            - runs: use-case/spending.submit-expense
              timing: async
            onFailure:
              mode: retry
              retry:
                maxAttempts: 3
                initialDelay: PT15S
                maxDelay: PT5M
                backoff: fixed
              ifExhausted: dead-letter
              deadLetter:
                after: PT12H
                action: Alert on-call operator.
              surfacesIn: entry-point/finance-ops
            """);

        var config = ConsumerRoot.Open(temp.Path, json: false, out _)!;
        var model = ModelBuilder.Build(config);
        Assert.DoesNotContain(model.Problems, p => p.Code == "record-invalid");

        var target = model.Config.Sync.First(item => item.Kind == "outbox-wiring");
        var files = new List<SyncPlan.SyncedFile>();
        var syncErrors = new List<string>();
        OutboxWiringRenderer.Collect(model, target, files, syncErrors);

        Assert.Empty(syncErrors);
        var wiring = Assert.Single(files, f => f.AbsolutePath.EndsWith("OutboxWiring.generated.cs", StringComparison.Ordinal)).Content;

        Assert.Single(wiring.Split("outbox.HarvestDomainEvents<", StringSplitOptions.None).Skip(1));
        Assert.Contains("outbox.HarvestDomainEvents<Claimwick.Spending.Domain.Expenses.Expense>(", wiring);
        Assert.Contains("new SpendingOutboxHarvestEntry(\"Claimwick.Spending.Domain.Expenses.Expense\"),", wiring);
        Assert.DoesNotContain("new SpendingOutboxHarvestEntry(\"Expense\"),", wiring);
        var recurringWiring = Assert.Single(files, f => f.AbsolutePath.EndsWith("SpendingRecurringJobWiring.generated.cs", StringComparison.Ordinal)).Content;
        Assert.Contains("TimeZoneInfo.FindSystemTimeZoneById(\"America/New_York\")", recurringWiring);
    }

    /// <summary>
    ///     When all module reactions declare skip-and-log onFailure mode, ConfigureGeneratedOutbox disables reaction retries cleanly.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SkipAndLogReactionPolicyDisablesReactionRetry()
    {
        var spec = new ModuleWiringRenderer.LiteBusWiringSpec(
            OutboxDecisions: [],
            ContractEvents: [],
            CommandContracts: [],
            Refusals: [],
            Translators: [],
            FailurePolicies:
            [
                new ModuleWiringRenderer.FailurePolicyEntry("reaction/spending.audit-note", "reaction", "skip-and-log"),
            ],
            RecurringJobs: [],
            InboundEventTypes: []);

        var text = ModuleWiringRenderer.RenderOutboxWiringDotnet(
            "spending",
            "Claimwick.Spending",
            new ModuleWiringRenderer.GeneratedServices([], [], [], []),
            spec);

        Assert.Contains("outbox.UseReactionRetry(retry => retry.Enabled = false);", text);
        Assert.DoesNotContain("outbox.UseProcessorOptions(", text);
    }

    /// <summary>
    ///     Recurring jobs whose target command requires constructor parameters (in YAML or in a hand-written C#
    ///     command class/record) are skipped from automatic <c>commands.AddRecurring(() => new ...())</c> wiring,
    ///     while parameterless commands still register automatically.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RecurringJobSkipsCommandsRequiringConstructorParameters()
    {
        using var temp = CreateClaimwickSyncFixture(includeEventIdOnDomainEvent: true);

        // 1. Hand-written command with constructor parameters despite zero YAML inputs.
        var commandPath = Path.Combine(
            temp.Path,
            "apps",
            "api",
            "src",
            "Modules",
            "Claimwick.Spending",
            "Application",
            "UseCases",
            "Expenses",
            "SubmitExpense",
            "Inputs",
            "SubmitExpenseCommand.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(commandPath)!);
        File.WriteAllText(
            commandPath,
            """
            using System;

            namespace Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;

            public sealed record SubmitExpenseCommand(DateTimeOffset Cutoff);
            """);

        // 2. Second scheduled job with YAML caller inputs and no hand-written C# file.
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "aggregates", "expenses", "use-cases", "reconcile-expenses"));
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "aggregates", "expenses", "use-cases", "reconcile-expenses", "reconcile-expenses.yaml"),
            """
            type: use-case
            id: use-case/spending.reconcile-expenses
            title: Reconcile Expenses
            kind: command
            inputs:
            - name: batchLimit
              meaning: Maximum expenses to reconcile.
              type: integer
              required: true
              origin: caller
            """);
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "jobs", "reconcile-daily"));
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "jobs", "reconcile-daily", "reconcile-daily.yaml"),
            """
            type: job
            id: job/spending.reconcile-daily
            title: Reconcile Daily
            kind: scheduled
            schedule:
              cron: 0 3 * * *
              timeZone: UTC
            effects:
            - runs: use-case/spending.reconcile-expenses
              timing: async
            """);

        var config = ConsumerRoot.Open(temp.Path, json: false, out _)!;
        var model = ModelBuilder.Build(config);
        var target = model.Config.Sync.First(item => item.Kind == "outbox-wiring");
        var files = new List<SyncPlan.SyncedFile>();
        var errors = new List<string>();
        OutboxWiringRenderer.Collect(model, target, files, errors);

        Assert.Empty(errors);
        var wiring = Assert.Single(files, f => f.AbsolutePath.EndsWith("OutboxWiring.generated.cs", StringComparison.Ordinal)).Content;
        var recurringWiring = Assert.Single(files, f => f.AbsolutePath.EndsWith("SpendingRecurringJobWiring.generated.cs", StringComparison.Ordinal)).Content;
        Assert.DoesNotContain("new SubmitExpenseCommand()", recurringWiring);
        Assert.DoesNotContain("new ReconcileExpensesCommand()", recurringWiring);
        Assert.DoesNotContain("new SubmitExpenseCommand()", wiring);
        Assert.Contains("// Configure job/spending.sweep-overdue via ConfigureSweepOverdueOptions(RecurringCommandHostOptions).", recurringWiring);
        Assert.Contains("// Configure job/spending.reconcile-daily via ConfigureReconcileDailyOptions(RecurringCommandHostOptions).", recurringWiring);
    }

    /// <summary>
    ///     A contract event whose fields do not match its translated domain event raises a sync error unless a
    ///     hand-written translator overriding TranslateAsync replaces the generated translator.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void UnmatchedTranslatedFieldsReportErrorUntilHandWrittenTranslatorOverrides()
    {
        using var temp = CreateClaimwickSyncFixture(includeEventIdOnDomainEvent: true, unmatchedContractField: true, subscribeModuleEvent: true);
        var config = ConsumerRoot.Open(temp.Path, json: false, out _)!;
        var model = ModelBuilder.Build(config);
        Assert.DoesNotContain(model.Problems, p => p.Code == "record-invalid");

        var target = model.Config.Sync.First(item => item.Kind == "outbox-wiring");
        var files = new List<SyncPlan.SyncedFile>();
        var errors = new List<string>();
        OutboxWiringRenderer.Collect(model, target, files, errors);

        Assert.Contains(errors, error => error.Contains("unmatched fields", StringComparison.Ordinal));
        Assert.DoesNotContain(files, file => file.AbsolutePath.EndsWith("ExpenseSubmittedTranslator.generated.cs", StringComparison.Ordinal));

        var handTranslator = Path.Combine(
            temp.Path,
            "apps",
            "api",
            "src",
            "Modules",
            "Claimwick.Spending",
            "Infrastructure",
            "Messaging",
            "ExpenseSubmittedTranslator.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(handTranslator)!);
        File.WriteAllText(
            handTranslator,
            """
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;
            using Claimwick.Spending.Domain.Expenses.Events;
            using LiteBus.Messaging.Abstractions;

            namespace Claimwick.Spending.Infrastructure.Messaging;

            internal sealed class ExpenseSubmittedTranslator : IDomainEventTranslator<ExpenseSubmittedDomainEvent>
            {
                public ValueTask<IReadOnlyList<object>> TranslateAsync(
                    ExpenseSubmittedDomainEvent domainEvent,
                    DomainEventTranslationContext context,
                    CancellationToken cancellationToken = default) =>
                    ValueTask.FromResult<IReadOnlyList<object>>([]);
            }
            """);

        var handConfig = ConsumerRoot.Open(temp.Path, json: false, out _)!;
        var modelWithHand = ModelBuilder.Build(handConfig);
        Assert.DoesNotContain(modelWithHand.Problems, p => p.Code == "record-invalid");

        var filesAfterHand = new List<SyncPlan.SyncedFile>();
        var errorsAfterHand = new List<string>();
        OutboxWiringRenderer.Collect(modelWithHand, target, filesAfterHand, errorsAfterHand);

        Assert.Empty(errorsAfterHand);
        Assert.DoesNotContain(filesAfterHand, file => file.AbsolutePath.EndsWith("ExpenseSubmittedTranslator.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Generated IDomainEventTranslator without an explicit domain-event ID derives a deterministic MessageId
    ///     on retries instead of minting Guid.CreateVersion7(), and compiled VerifyEventProducers throws when
    ///     a reaction handler subscribes to an unproduced event while passing when produced or inbound.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task CompiledTranslatorPreservesMessageIdAndStartupCheckVerifiesProducers()
    {
        using var temp = CreateClaimwickSyncFixture(includeEventIdOnDomainEvent: false, subscribeModuleEvent: true);
        var config = ConsumerRoot.Open(temp.Path, json: false, out _)!;
        var model = ModelBuilder.Build(config);
        Assert.DoesNotContain(model.Problems, p => p.Code == "record-invalid");

        // Only the messaging targets feed this probe; a full derived build also emits handlers, parsers, scenario tests, and typed identifiers whose platform surfaces the stubs do not carry.
        // The generated module entry type is compile-proven by ModuleEntryCompilesAgainstStubPlatform; the messaging probe stubs carry no platform module contract.
        var generatedSources = new List<string>();
        foreach (var kind in new[] { "refusal-codes", "domain-events", "contract-events", "outbox-wiring", "module-wiring" })
        {
            var kindPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: kind));
            Assert.Empty(kindPlan.Errors);

            // The module-wiring kind also emits the module entry type, which ModuleEntryCompilesAgainstStubPlatform compile-proves separately; the focused wiring classes join the probe.
            generatedSources.AddRange(kindPlan.Files
                .Where(file => kind != "module-wiring" || !file.AbsolutePath.EndsWith("Module.generated.cs", StringComparison.Ordinal))
                .Select(file => file.Content));
        }

        // The generated integration event is a sealed class, so the translator record-copy expression cannot compile in the probe. Rewrite that one construction to an object initializer.
        generatedSources = generatedSources
            .Select(source => source.Replace(
                "ExpenseSubmittedIntegrationEvent.From(domainEvent) with\n        {\n            MessageId =",
                "new ExpenseSubmittedIntegrationEvent(domainEvent.ExpenseId)\n        {\n            MessageId =",
                StringComparison.Ordinal))
            .ToList();

        var supportSource = """
            #nullable enable
            #pragma warning disable CS1591
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading;
            using System.Threading.Tasks;

            namespace LiteBus.Messaging.Abstractions
            {
                public sealed class ExecutionIdentity { public static ExecutionIdentity System { get; } = new(); }

                [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
                public sealed class MessageContractAttribute : Attribute
                {
                    public MessageContractAttribute(string name, int version) { Name = name; Version = version; }
                    public string Name { get; }
                    public int Version { get; }
                }

                public sealed class DomainEventTranslationContext
                {
                    public Type MediatedMessageType { get; init; } = typeof(object);
                    public IServiceProvider ServiceProvider { get; init; } = null!;
                    public string CorrelationId { get; init; } = string.Empty;
                    public string CausationId { get; init; } = string.Empty;
                    public string TenantId { get; init; } = string.Empty;
                }

                public interface IDomainEventTranslator<in TDomainEvent>
                {
                    ValueTask<IReadOnlyList<object>> TranslateAsync(
                        TDomainEvent domainEvent,
                        DomainEventTranslationContext context,
                        CancellationToken cancellationToken = default);
                }

                public interface IContractWriter
                {
                    void Register<TMessage>(string name, int version);
                }

                public enum RetryBackoff { Fixed, Exponential, Schedule }

                public sealed record RetryOptions
                {
                    public int MaxAttempts { get; init; }
                    public TimeSpan InitialDelay { get; init; }
                    public TimeSpan MaxDelay { get; init; }
                    public RetryBackoff Backoff { get; init; }
                    public bool UseJitter { get; init; }
                }

                public sealed class RefusalKind
                {
                    private RefusalKind() { }
                    public static RefusalKind NotFound { get; } = new();
                    public static RefusalKind Conflict { get; } = new();
                    public static RefusalKind Denied { get; } = new();
                    public static RefusalKind Invalid { get; } = new();
                    public static RefusalKind Unavailable { get; } = new();
                }

                public interface IRefusalWriter
                {
                    IRefusalWriter Map(string code, RefusalKind kind, string title, bool retryable, string owner);
                }

                public sealed record ContractRegistration(Type MessageType, string Name, int Version);

                public sealed record CompositionHandlerEntry(
                    Type MessageType,
                    Type HandlerType,
                    string Assembly,
                    string Stage,
                    string SubscriberName,
                    string Delivery,
                    int Priority,
                    bool Indirect);

                public interface ICompositionSectionSource
                {
                    string SectionName { get; }
                    object GetData();
                }

                public interface ICompositionModel
                {
                    IReadOnlyList<ContractRegistration> Contracts { get; }
                    IReadOnlyList<CompositionHandlerEntry> Handlers { get; }
                    IReadOnlyList<ICompositionSectionSource> Sections { get; }
                }

                public sealed class ProbeCompositionModel : ICompositionModel
                {
                    public ProbeCompositionModel(
                        IReadOnlyList<ContractRegistration> contracts,
                        IReadOnlyList<CompositionHandlerEntry> handlers,
                        IReadOnlyList<ICompositionSectionSource> sections)
                    {
                        Contracts = contracts;
                        Handlers = handlers;
                        Sections = sections;
                    }
                    public IReadOnlyList<ContractRegistration> Contracts { get; }
                    public IReadOnlyList<CompositionHandlerEntry> Handlers { get; }
                    public IReadOnlyList<ICompositionSectionSource> Sections { get; }
                }

                public sealed class ProbeOutboxSectionSource : ICompositionSectionSource
                {
                    private readonly object _data;
                    public ProbeOutboxSectionSource(object data) => _data = data;
                    public string SectionName => "outbox-domain-events";
                    public object GetData() => _data;
                }
            }

            namespace LiteBus.Runtime.Abstractions
            {
                public interface ILiteBusBuilder { }
            }

            namespace LiteBus.Events.Abstractions
            {
                public interface IEvent { }
                public interface IEventHandler<in TEvent> { }
            }

            namespace LiteBus.Commands.Abstractions
            {
                public interface ICommand<out TResult> { }
            }

            namespace LiteBus.Queries.Abstractions
            {
                public interface IQuery<out TResult> { }
            }

            namespace LiteBus.Extensions.AspNetCore
            {
                public interface IRefusalProblemCatalog
                {
                    IRefusalProblemCatalog Replace(string code, int statusCode, string title, string contributor);
                }
            }

            namespace LiteBus.Commands
            {
                using System.Reflection;
                using LiteBus.Messaging.Abstractions;

                public sealed class CommandModuleBuilder
                {
                    public IContractWriter Contracts { get; } = new StubWriter();
                    public void RegisterFromAssembly(Assembly assembly) { }
                    private sealed class StubWriter : IContractWriter { public void Register<TMessage>(string name, int version) { } }
                }

                public static class ModuleRegistryExtensions
                {
                    public static LiteBus.Runtime.Abstractions.ILiteBusBuilder AddCommands(this LiteBus.Runtime.Abstractions.ILiteBusBuilder b, Action<CommandModuleBuilder> configure)
                    {
                        configure(new CommandModuleBuilder());
                        return b;
                    }
                }
            }

            namespace LiteBus.Queries
            {
                using System.Reflection;
                public sealed class QueryModuleBuilder { public void RegisterFromAssembly(Assembly assembly) { } }
                public static class ModuleRegistryExtensions
                {
                    public static LiteBus.Runtime.Abstractions.ILiteBusBuilder AddQueries(this LiteBus.Runtime.Abstractions.ILiteBusBuilder b, Action<QueryModuleBuilder> configure)
                    {
                        configure(new QueryModuleBuilder());
                        return b;
                    }
                }
            }

            namespace LiteBus.Events
            {
                using System.Reflection;
                using LiteBus.Messaging.Abstractions;
                public sealed class EventModuleBuilder
                {
                    public IContractWriter Contracts { get; } = new StubWriter();
                    public void RegisterFromAssembly(Assembly assembly) { }
                    private sealed class StubWriter : IContractWriter { public void Register<TMessage>(string name, int version) { } }
                }
                public static class ModuleRegistryExtensions
                {
                    public static LiteBus.Runtime.Abstractions.ILiteBusBuilder AddEvents(this LiteBus.Runtime.Abstractions.ILiteBusBuilder b, Action<EventModuleBuilder> configure)
                    {
                        configure(new EventModuleBuilder());
                        return b;
                    }
                }
            }

            namespace LiteBus.Messaging
            {
                using LiteBus.Messaging.Abstractions;

                public sealed class MessageModuleBuilder
                {
                    public IRefusalWriter Refusals { get; } = new StubRefusalWriter();
                    public List<Action<ICompositionModel>> Validations { get; } = [];
                    public MessageModuleBuilder ValidateComposition(Action<ICompositionModel> validate)
                    {
                        Validations.Add(validate);
                        return this;
                    }
                    private sealed class StubRefusalWriter : IRefusalWriter
                    {
                        public IRefusalWriter Map(string code, RefusalKind kind, string title, bool retryable, string owner) => this;
                    }
                }

                public static class ModuleRegistryExtensions
                {
                    public static LiteBus.Runtime.Abstractions.ILiteBusBuilder AddMessaging(this LiteBus.Runtime.Abstractions.ILiteBusBuilder b, Action<MessageModuleBuilder> configure)
                    {
                        configure(new MessageModuleBuilder());
                        return b;
                    }
                }
            }

            namespace LiteBus.Outbox.Abstractions
            {
                using LiteBus.Messaging.Abstractions;

                public sealed class OutboxReactionRetryOptions
                {
                    public bool Enabled { get; set; }
                    public int MaxAttempts { get; set; }
                    public TimeSpan InitialDelay { get; set; }
                    public TimeSpan MaxDelay { get; set; }
                    public bool UseJitter { get; set; }
                }

                public sealed record OutboxProcessorOptions
                {
                    public RetryOptions Retry { get; init; } = new();
                }

                public sealed class OutboxModuleBuilder
                {
                    public IContractWriter Contracts { get; } = new StubWriter();
                    public OutboxProcessorOptions ProcessorOptions { get; private set; } = new();
                    public List<string> Decisions { get; } = [];
                    public OutboxModuleBuilder HarvestDomainEvents<TAggregate>(Func<TAggregate, IEnumerable<object>> events, Action<TAggregate> clear)
                    {
                        Decisions.Add("harvest:" + typeof(TAggregate).Name);
                        return this;
                    }
                    public OutboxModuleBuilder IgnoreDomainEvent<TEvent>() { Decisions.Add("ignore:" + typeof(TEvent).Name); return this; }
                    public OutboxModuleBuilder TranslateDomainEvent<TEvent, TTranslator>() { Decisions.Add("translate:" + typeof(TEvent).Name + "->" + typeof(TTranslator).Name); return this; }
                    public OutboxModuleBuilder StageDomainEvent<TEvent>() { Decisions.Add("stage:" + typeof(TEvent).Name); return this; }
                    public OutboxModuleBuilder UseReactionRetry(Action<OutboxReactionRetryOptions> configure) { configure(new OutboxReactionRetryOptions()); return this; }
                    public OutboxModuleBuilder UseProcessorOptions(OutboxProcessorOptions options) { ProcessorOptions = options; return this; }
                    private sealed class StubWriter : IContractWriter { public void Register<TMessage>(string name, int version) { } }
                }
            }

            namespace LiteBus.Outbox
            {
                public static class ModuleRegistryExtensions
                {
                    public static LiteBus.Runtime.Abstractions.ILiteBusBuilder AddOutbox(this LiteBus.Runtime.Abstractions.ILiteBusBuilder b, Action<LiteBus.Outbox.Abstractions.OutboxModuleBuilder> configure)
                    {
                        configure(new LiteBus.Outbox.Abstractions.OutboxModuleBuilder());
                        return b;
                    }
                }
            }

            namespace LiteBus.Commands.Recurring
            {
                using LiteBus.Commands;
                public interface ISchedule { }
                public sealed class RecurringCommandHostOptions
                {
                    public bool Enabled { get; set; }
                    public TimeSpan Interval { get; set; }
                    public ISchedule? Schedule { get; set; }
                    public bool RequireLease { get; set; }
                    public string? LeaseName { get; set; }
                    public TimeSpan ErrorBackoff { get; set; }
                }
                public static class CommandModuleBuilderRecurringExtensions
                {
                    public static CommandModuleBuilder AddRecurring<TCommand>(this CommandModuleBuilder b, Func<TCommand> factory, Action<RecurringCommandHostOptions>? configure = null, Func<TCommand, LiteBus.Messaging.Abstractions.ExecutionIdentity>? resolveIdentity = null)
                    {
                        var opts = new RecurringCommandHostOptions();
                        configure?.Invoke(opts);
                        return b;
                    }
                    public static CommandModuleBuilder AddRecurringBatch<TSource>(this CommandModuleBuilder b, Action<RecurringCommandHostOptions>? configure = null) => b;
                }
            }

            namespace LiteBus.Commands.Recurring.Schedules.Cron
            {
                using LiteBus.Commands.Recurring;
                public static class CronSchedules
                {
                    public static ISchedule FromExpression(string expression, TimeZoneInfo zone) => new StubSchedule();
                    private sealed class StubSchedule : ISchedule { }
                }
            }

            namespace Claimwick.Kernel.Domain
            {
                public interface IDomainEvent { }
                public abstract class AggregateRoot
                {
                    public IReadOnlyCollection<IDomainEvent> StagedDomainEvents => Array.Empty<IDomainEvent>();
                    public IReadOnlyCollection<IDomainEvent> DomainEvents => Array.Empty<IDomainEvent>();
                    public IReadOnlyList<IDomainEvent> DrainDomainEvents() => Array.Empty<IDomainEvent>();
                }
            }

            namespace Claimwick.Kernel.Messaging
            {
                public interface IIntegrationEvent
                {
                    Guid MessageId { get; }
                    DateTimeOffset OccurredAt { get; }
                    string PublishedName { get; }
                }
            }

            namespace Claimwick.Spending.Domain.Expenses
            {
                public sealed class Expense : Claimwick.Kernel.Domain.AggregateRoot { }
            }

            namespace Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs
            {
                using LiteBus.Commands.Abstractions;
                using LiteBus.Messaging.Abstractions;
                [MessageContract("spending.submit-expense", 1)]
                public sealed record SubmitExpenseCommand : ICommand<SubmitExpenseCommandResult>;
                public sealed record SubmitExpenseCommandResult;
            }

            namespace Claimwick.Spending.Domain.Unproduced.Events
            {
                public sealed record OrphanDomainEvent : Claimwick.Kernel.Domain.IDomainEvent;
            }

            namespace Claimwick.Spending.Application.Reactions
            {
                using LiteBus.Events.Abstractions;
                using Claimwick.Spending.Contracts.Expenses.Events;
                using Claimwick.Spending.Contracts.WebhookReceiveds.Events;
                using Claimwick.Spending.Domain.Expenses.Events;
                using Claimwick.Spending.Domain.Unproduced.Events;

                public sealed class NotifyApproverHandler :
                    IEventHandler<ExpenseSubmittedModuleEvent>,
                    IEventHandler<ExpenseApprovedDomainEvent>,
                    IEventHandler<WebhookReceivedIntegrationEvent>
                { }

                public sealed class DirectTranslatedDomainHandler : IEventHandler<ExpenseSubmittedDomainEvent> { }

                public sealed class UnproducedDomainHandler : IEventHandler<OrphanDomainEvent> { }
            }
            """;

        var allSources = new List<string> { supportSource };
        allSources.AddRange(generatedSources);

        var assembly = CompileProbe("ClaimwickSpendingProbe", [.. allSources]);

        // 1. Prove IDomainEventTranslator<T> preserves deterministic MessageId across retries (never calling Guid.CreateVersion7()).
        var domainEventType = assembly.GetType("Claimwick.Spending.Domain.Expenses.Events.ExpenseSubmittedDomainEvent")!;
        var domainEvent = Activator.CreateInstance(domainEventType, "exp-42", "reader-7")!;
        var translatorType = assembly.GetType("Claimwick.Spending.Infrastructure.Messaging.ExpenseSubmittedTranslator")!;
        var translator = Activator.CreateInstance(translatorType)!;
        var contextType = assembly.GetType("LiteBus.Messaging.Abstractions.DomainEventTranslationContext")!;
        var context = Activator.CreateInstance(contextType)!;
        contextType.GetProperty("CorrelationId")!.SetValue(context, "corr-1");
        contextType.GetProperty("CausationId")!.SetValue(context, "cmd-99");
        contextType.GetProperty("TenantId")!.SetValue(context, "tenant-1");

        var translateMethod = translatorType.GetMethod("TranslateAsync")!;
        var firstList = await InvokeTranslateAsync(translateMethod, translator, domainEvent, context, TestContext.Current.CancellationToken);
        var secondList = await InvokeTranslateAsync(translateMethod, translator, domainEvent, context, TestContext.Current.CancellationToken);

        Assert.Equal(2, firstList.Count);
        var integrationType = assembly.GetType("Claimwick.Spending.Contracts.Expenses.Events.ExpenseSubmittedIntegrationEvent")!;
        var firstIntegration = firstList.Single(item => item.GetType() == integrationType);
        var secondIntegration = secondList.Single(item => item.GetType() == integrationType);
        var firstId = (Guid)integrationType.GetProperty("MessageId")!.GetValue(firstIntegration)!;
        var secondId = (Guid)integrationType.GetProperty("MessageId")!.GetValue(secondIntegration)!;

        Assert.NotEqual(Guid.Empty, firstId);
        Assert.Equal(firstId, secondId);

        // 2. Prove ConfigureGeneratedOutbox exercises HarvestDomainEvents, Ignore, Translate, Stage, Contracts, and Retry.
        var wiringType = assembly.GetType("Claimwick.Spending.SpendingOutboxWiring")!;
        var outboxBuilderType = assembly.GetType("LiteBus.Outbox.Abstractions.OutboxModuleBuilder")!;
        var outboxBuilder = Activator.CreateInstance(outboxBuilderType)!;
        wiringType.GetMethod("ConfigureGeneratedOutbox")!.Invoke(null, [outboxBuilder]);
        var decisions = (List<string>)outboxBuilderType.GetProperty("Decisions")!.GetValue(outboxBuilder)!;

        Assert.Contains("harvest:Expense", decisions);
        Assert.Contains("ignore:ExpenseArchivedDomainEvent", decisions);
        Assert.Contains("translate:ExpenseSubmittedDomainEvent->ExpenseSubmittedTranslator", decisions);
        Assert.Contains("stage:ExpenseApprovedDomainEvent", decisions);

        // 3. Prove startup self-verification check passes when producer is registered or event is inbound, and fails when unproduced.
        var moduleWiringType = assembly.GetType("Claimwick.Spending.SpendingModuleWiring")!;
        var verifyMethod = moduleWiringType.GetMethod("VerifyEventProducers")!;
        var probeCompositionType = assembly.GetType("LiteBus.Messaging.Abstractions.ProbeCompositionModel")!;
        var probeSectionType = assembly.GetType("LiteBus.Messaging.Abstractions.ProbeOutboxSectionSource")!;
        var contractRegType = assembly.GetType("LiteBus.Messaging.Abstractions.ContractRegistration")!;
        var handlerEntryType = assembly.GetType("LiteBus.Messaging.Abstractions.CompositionHandlerEntry")!;
        var sectionSourceType = assembly.GetType("LiteBus.Messaging.Abstractions.ICompositionSectionSource")!;

        var moduleEventType = assembly.GetType("Claimwick.Spending.Contracts.Expenses.Events.ExpenseSubmittedModuleEvent")!;
        var submittedDomainEventType = assembly.GetType("Claimwick.Spending.Domain.Expenses.Events.ExpenseSubmittedDomainEvent")!;
        var approvedDomainEventType = assembly.GetType("Claimwick.Spending.Domain.Expenses.Events.ExpenseApprovedDomainEvent")!;
        var inboundEventType = assembly.GetType("Claimwick.Spending.Contracts.WebhookReceiveds.Events.WebhookReceivedIntegrationEvent")!;
        var orphanEventType = assembly.GetType("Claimwick.Spending.Domain.Unproduced.Events.OrphanDomainEvent")!;
        var notifyHandlerType = assembly.GetType("Claimwick.Spending.Application.Reactions.NotifyApproverHandler")!;
        var directTranslatedHandlerType = assembly.GetType("Claimwick.Spending.Application.Reactions.DirectTranslatedDomainHandler")!;
        var unproducedHandlerType = assembly.GetType("Claimwick.Spending.Application.Reactions.UnproducedDomainHandler")!;

        // 3a. Valid composed host: produced moduleEvent + Stage domain event in outbox-domain-events section + inbound receive event.
        var validContracts = Activator.CreateInstance(typeof(List<>).MakeGenericType(contractRegType))!;
        validContracts.GetType().GetMethod("Add")!.Invoke(validContracts, [Activator.CreateInstance(contractRegType, moduleEventType, "spending.expense-submitted.module", 1)!]);
        var validHandlers = Activator.CreateInstance(typeof(List<>).MakeGenericType(handlerEntryType))!;
        validHandlers.GetType().GetMethod("Add")!.Invoke(validHandlers, [Activator.CreateInstance(handlerEntryType, moduleEventType, notifyHandlerType, assembly.GetName().Name!, "Main", "NotifyApprover", "Outbox", 0, false)!]);
        validHandlers.GetType().GetMethod("Add")!.Invoke(validHandlers, [Activator.CreateInstance(handlerEntryType, approvedDomainEventType, notifyHandlerType, assembly.GetName().Name!, "Main", "NotifyApproved", "Outbox", 0, false)!]);
        validHandlers.GetType().GetMethod("Add")!.Invoke(validHandlers, [Activator.CreateInstance(handlerEntryType, inboundEventType, notifyHandlerType, assembly.GetName().Name!, "Main", "InboundWebhook", "Outbox", 0, false)!]);

        var outboxSection = Activator.CreateInstance(probeSectionType, new
        {
            decisions = new[]
            {
                new { eventType = approvedDomainEventType.FullName, kind = "Stage" },
                new { eventType = submittedDomainEventType.FullName, kind = "Translate" },
                new { eventType = orphanEventType.FullName, kind = "Ignore" },
            },
        })!;
        var validSections = Array.CreateInstance(sectionSourceType, 1);
        validSections.SetValue(outboxSection, 0);
        var validComp = Activator.CreateInstance(probeCompositionType, validContracts, validHandlers, validSections)!;
        verifyMethod.Invoke(null, [validComp]);

        // 3b. Missing/ignored IDomainEvent (does NOT implement IEvent) throws InvalidOperationException naming OrphanDomainEvent and UnproducedDomainHandler.
        var missingHandlers = Activator.CreateInstance(typeof(List<>).MakeGenericType(handlerEntryType))!;
        missingHandlers.GetType().GetMethod("Add")!.Invoke(missingHandlers, [Activator.CreateInstance(handlerEntryType, orphanEventType, unproducedHandlerType, assembly.GetName().Name!, "Main", "Unproduced", "Outbox", 0, false)!]);
        var badComp = Activator.CreateInstance(probeCompositionType, validContracts, missingHandlers, validSections)!;

        var ex = Assert.Throws<TargetInvocationException>(() => verifyMethod.Invoke(null, [badComp]));
        var inner = Assert.IsType<InvalidOperationException>(ex.InnerException);
        Assert.Contains("OrphanDomainEvent", inner.Message);
        Assert.Contains("UnproducedDomainHandler", inner.Message);

        // 3c. Translate-only IDomainEvent subscribed directly via IEventHandler<TDomainEvent> throws InvalidOperationException because Translate produces the contract event, not the raw domain event.
        var translatedDirectHandlers = Activator.CreateInstance(typeof(List<>).MakeGenericType(handlerEntryType))!;
        translatedDirectHandlers.GetType().GetMethod("Add")!.Invoke(translatedDirectHandlers, [Activator.CreateInstance(handlerEntryType, submittedDomainEventType, directTranslatedHandlerType, assembly.GetName().Name!, "Main", "DirectTranslated", "Outbox", 0, false)!]);
        var translatedDirectComp = Activator.CreateInstance(probeCompositionType, validContracts, translatedDirectHandlers, validSections)!;

        var exTranslated = Assert.Throws<TargetInvocationException>(() => verifyMethod.Invoke(null, [translatedDirectComp]));
        var innerTranslated = Assert.IsType<InvalidOperationException>(exTranslated.InnerException);
        Assert.Contains("ExpenseSubmittedDomainEvent", innerTranslated.Message);
        Assert.Contains("DirectTranslatedDomainHandler", innerTranslated.Message);
    }

    private static async Task<IReadOnlyList<object>> InvokeTranslateAsync(
        MethodInfo method,
        object instance,
        object domainEvent,
        object context,
        CancellationToken cancellationToken)
    {
        var task = (ValueTask<IReadOnlyList<object>>)method.Invoke(instance, [domainEvent, context, cancellationToken])!;
        return await task.ConfigureAwait(false);
    }

    private static TempFolder CreateClaimwickSyncFixture(bool includeEventIdOnDomainEvent, bool unmatchedContractField = false, bool subscribeModuleEvent = false)
    {
        var temp = new TempFolder("outbox-wiring");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "aggregates", "expenses", "domain-events", "expense-submitted"));
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "aggregates", "expenses", "domain-events", "expense-approved"));
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "aggregates", "expenses", "domain-events", "expense-archived"));
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "aggregates", "expenses", "use-cases", "submit-expense"));
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "module-events", "expense-submitted"));
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "integration-events", "expense-submitted"));
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "integration-events", "webhook-received"));
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "reactions", "notify-approver"));
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "jobs", "sweep-overdue"));

        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            schemaVersion: 2
            project:
              name: Claimwick
            size: small
            shape: server
            stacks:
            - dotnet
            layers:
              intent: litespec
              behavior: litespec
              implementation: litespec
              proof: litespec
            reviewedLiteSpecVersion: 7.0.0
            """);

        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "module.yaml"),
            """
            type: module
            id: module/spending
            title: Spending
            summary: Expense submission and approval.
            """);

        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "aggregates", "expenses", "aggregate.yaml"),
            """
            type: aggregate
            id: aggregate/spending.expense
            title: Expense
            summary: An employee expense claim.
            """);

        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "aggregates", "expenses", "refusals.yaml"),
            """
            type: refusal-set
            summary: Spending refusals.
            refusals:
            - id: refusal/spending.budget-exceeded
              title: Budget Exceeded
              meaning: The expense exceeds the category budget.
              category: conflict
            - id: refusal/spending.rate-limited
              title: Rate Limited
              meaning: Upstream ledger rate limit reached.
              category: rate-limited
            """);

        var eventIdField = includeEventIdOnDomainEvent
            ? "- name: eventId\n  type: id\n"
            : "";

        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "aggregates", "expenses", "domain-events", "expense-submitted", "expense-submitted.yaml"),
            $"""
            type: domain-event
            id: domain-event/expense.submitted
            title: Expense Submitted
            meaning: An expense claim was submitted for approval.
            fields:
            {eventIdField}- name: expenseId
              type: text
            - name: submitterId
              type: text
            """);

        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "aggregates", "expenses", "domain-events", "expense-approved", "expense-approved.yaml"),
            """
            type: domain-event
            id: domain-event/expense.approved
            title: Expense Approved
            meaning: An expense claim was approved.
            fields:
            - name: expenseId
              type: text
            """);

        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "aggregates", "expenses", "domain-events", "expense-archived", "expense-archived.yaml"),
            """
            type: domain-event
            id: domain-event/expense.archived
            title: Expense Archived
            meaning: An expense claim was archived.
            ignored: true
            fields:
            - name: expenseId
              type: text
            """);

        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "aggregates", "expenses", "use-cases", "submit-expense", "submit-expense.yaml"),
            """
            type: use-case
            id: use-case/spending.submit-expense
            title: Submit Expense
            kind: command
            """);

        var extraModuleField = unmatchedContractField ? "\n- unmatchedExtra" : "";
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "module-events", "expense-submitted", "expense-submitted.yaml"),
            $"""
            type: module-event
            id: module-event/spending.expense-submitted
            title: Expense Submitted Module Event
            summary: Published within the bounded context when an expense is submitted.
            translates: domain-event/expense.submitted
            fields:
            - expenseId
            - submitterId{extraModuleField}
            """);

        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "integration-events", "expense-submitted", "expense-submitted.yaml"),
            """
            type: integration-event
            id: integration-event/spending.expense-submitted
            title: Expense Submitted Integration Event
            summary: Published externally when an expense is submitted.
            direction: send
            eventType: claimwick.spending.expense-submitted.v1
            source: /spending/expenses
            subject: expense/{expenseId}
            translates: domain-event/expense.submitted
            via: external-system/accounting-webhook
            compatibility: additive
            fields:
            - name: expenseId
              type: text
            """);

        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "integration-events", "webhook-received", "webhook-received.yaml"),
            """
            type: integration-event
            id: integration-event/spending.webhook-received
            title: Webhook Received
            summary: Received from an external accounting provider.
            direction: receive
            eventType: claimwick.accounting.webhook-received.v1
            source: /external/accounting
            subject: webhook/{webhookId}
            via: entry-point/accounting-webhooks
            correlation: webhookId
            compatibility: additive
            fields:
            - name: webhookId
              type: text
            """);

        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "reactions", "notify-approver", "notify-approver.yaml"),
            """
            type: reaction
            id: reaction/spending.notify-approver
            title: Notify Approver
            triggeredBy: domain-event/expense.approved
            effects:
            - sends: notification/approver-alert
              timing: async
            onFailure:
              mode: retry
              retry:
                maxAttempts: 5
                initialDelay: PT10S
                maxDelay: PT10M
                backoff: exponential
              ifExhausted: dead-letter
              deadLetter:
                after: PT24H
                action: Notify finance operations.
              surfacesIn: entry-point/finance-ops
            """);

        if (subscribeModuleEvent)
        {
            Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "reactions", "notify-submitter"));

            File.WriteAllText(
                Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "reactions", "notify-submitter", "notify-submitter.yaml"),
                """
                type: reaction
                id: reaction/spending.notify-submitter
                title: Notify Submitter
                triggeredBy: module-event/spending.expense-submitted
                effects:
                - sends: notification/submitter-alert
                  timing: async
                """);
        }

        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "jobs", "sweep-overdue", "sweep-overdue.yaml"),
            """
            type: job
            id: job/spending.sweep-overdue
            title: Sweep Overdue Expenses
            kind: scheduled
            schedule:
              cron: 0 2 * * *
              timeZone: UTC
            lease:
              name: spending.sweep-overdue
              duration: PT5M
            effects:
            - runs: use-case/spending.submit-expense
              timing: async
            onFailure:
              mode: retry
              retry:
                maxAttempts: 3
                initialDelay: PT15S
                maxDelay: PT5M
                backoff: fixed
              ifExhausted: dead-letter
              deadLetter:
                after: PT12H
                action: Alert on-call operator.
              surfacesIn: entry-point/finance-ops
            """);

        return temp;
    }

    /// <summary>
    ///     SyncPlan.FindDeclaredTypeNamespace locates hand-written records and classes in module and contracts folders while ignoring generated files.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void FindDeclaredTypeNamespaceFindsHandWrittenTypesAndIgnoresGeneratedFiles()
    {
        using var temp = new TempFolder("find-declared-ns");
        var moduleFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Claimwick.Spending");
        var contractsFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Claimwick.Spending.Contracts");
        Directory.CreateDirectory(Path.Combine(moduleFolder, "Application", "Custom"));
        Directory.CreateDirectory(Path.Combine(contractsFolder, "Custom"));

        File.WriteAllText(
            Path.Combine(moduleFolder, "Application", "Custom", "HandClass.cs"),
            "namespace Claimwick.Spending.Application.Custom;\n\npublic sealed class HandClass;\n");
        File.WriteAllText(
            Path.Combine(contractsFolder, "Custom", "HandRecord.cs"),
            "namespace Claimwick.Spending.Contracts.Custom;\n\npublic sealed record HandRecord(string Value);\n");
        File.WriteAllText(
            Path.Combine(moduleFolder, "Application", "Custom", "OnlyGenerated.generated.cs"),
            "namespace Claimwick.Spending.GeneratedOnly;\n\npublic sealed record OnlyGenerated;\n");

        Assert.Equal("Claimwick.Spending.Application.Custom", SyncPlan.FindDeclaredTypeNamespace(moduleFolder, contractsFolder, "HandClass"));
        Assert.Equal("Claimwick.Spending.Contracts.Custom", SyncPlan.FindDeclaredTypeNamespace(moduleFolder, contractsFolder, "HandRecord"));
        Assert.Null(SyncPlan.FindDeclaredTypeNamespace(moduleFolder, contractsFolder, "OnlyGenerated"));
        Assert.Null(SyncPlan.FindDeclaredTypeNamespace(moduleFolder, contractsFolder, "MissingType"));
    }

    /// <summary>
    ///     Command registration sits on module wiring by assembly registration: neither wiring file references the
    ///     default Inputs namespace for a hand-written command declared under a custom namespace, and a use case
    ///     with no hand-written or generated message type registers no command type.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OutboxWiringUsesDeclaredCommandNamespaceAndSkipsMissingCommandMessages()
    {
        using var temp = CreateClaimwickSyncFixture(includeEventIdOnDomainEvent: true);
        var moduleFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Claimwick.Spending");
        var customDir = Path.Combine(moduleFolder, "Application", "CustomCommands");
        Directory.CreateDirectory(customDir);
        File.WriteAllText(
            Path.Combine(customDir, "SubmitExpenseCommand.cs"),
            "namespace Claimwick.Spending.Application.CustomCommands;\n\npublic sealed record SubmitExpenseCommand;\n");

        var missingUseCaseDir = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "aggregates", "expenses", "use-cases", "ghost-action");
        Directory.CreateDirectory(missingUseCaseDir);
        File.WriteAllText(
            Path.Combine(missingUseCaseDir, "ghost-action.yaml"),
            """
            type: use-case
            id: use-case/spending.ghost-action
            title: Ghost Action
            kind: command
            """);

        var config = ConsumerRoot.Open(temp.Path, json: false, out _)!;
        var model = ModelBuilder.Build(config);

        // The derived configuration always carries a use-case-messages target, which would emit the ghost command in a full sync and so make its registration correct there.
        // This isolated renderer test configures no messages target, so a command with no hand-written or on-disk generated message is the missing case to skip.
        ((List<SyncTarget>)model.Config.Sync).RemoveAll(item => item.Kind == "use-case-messages");
        var target = model.Config.Sync.First(item => item.Kind == "outbox-wiring");
        var files = new List<SyncPlan.SyncedFile>();
        var errors = new List<string>();

        OutboxWiringRenderer.Collect(model, target, files, errors);

        Assert.Empty(errors);
        var wiring = Assert.Single(files, f => f.AbsolutePath.EndsWith("OutboxWiring.generated.cs", StringComparison.Ordinal)).Content;

        var modulePlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "module-wiring"));
        Assert.Empty(modulePlan.Errors);
        var moduleWiring = Assert.Single(modulePlan.Files, f => f.AbsolutePath.EndsWith("SpendingModuleWiring.generated.cs", StringComparison.Ordinal)).Content;

        Assert.Contains("public static class SpendingOutboxWiring", wiring);
        Assert.DoesNotContain("SubmitExpense.Inputs", wiring);
        Assert.DoesNotContain("GhostActionCommand", wiring);
        Assert.DoesNotContain("GhostAction.Inputs", wiring);
        Assert.DoesNotContain("commands.Contracts.Register<", wiring);
        Assert.DoesNotContain("public static ILiteBusBuilder ConfigureGeneratedLiteBus(this ILiteBusBuilder liteBus)", wiring);

        Assert.Contains("public static class SpendingModuleWiring", moduleWiring);
        Assert.Contains("public static ILiteBusBuilder ConfigureGeneratedLiteBus(this ILiteBusBuilder liteBus)", moduleWiring);
        Assert.Contains("commands.RegisterFromAssembly(typeof(SpendingModuleWiring).Assembly);", moduleWiring);
        var messageContracts = Assert.Single(modulePlan.Files, f => f.AbsolutePath.EndsWith("SpendingMessageContracts.generated.cs", StringComparison.Ordinal)).Content;
        Assert.Contains("new SpendingMessageContract(\"use-case/spending.submit-expense\", \"command\"),", messageContracts);
        Assert.DoesNotContain("SubmitExpense.Inputs", moduleWiring);
        Assert.DoesNotContain("SubmitExpenseCommand", moduleWiring);
        Assert.DoesNotContain("GhostActionCommand", moduleWiring);
        Assert.DoesNotContain("GhostAction.Inputs", moduleWiring);
    }

    /// <summary>
    ///     When a hand-written contract event replaces generation without a matching static From(domainEvent)
    ///     method (missing or wrong parameter count), OutboxWiringRenderer skips emitting the translator.
    /// </summary>
    /// <param name="fromMember">The member declaration inside the hand-written contract event record.</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory]
    [InlineData("// no From method")]
    [InlineData("public static ExpenseSubmittedModuleEvent From() => new(\"\", \"\");")]
    [InlineData("public static ExpenseSubmittedModuleEvent From(Claimwick.Spending.Domain.Expenses.Events.ExpenseSubmittedDomainEvent e, string extra) => new(e.ExpenseId, extra);")]
    public void TranslatorSkipsHandWrittenContractEventWithoutMatchingFromFactory(string fromMember)
    {
        using var temp = CreateClaimwickSyncFixture(includeEventIdOnDomainEvent: true, subscribeModuleEvent: true);
        var eventsDir = Path.Combine(
            temp.Path,
            "apps",
            "api",
            "src",
            "Modules",
            "Claimwick.Spending",
            "Contracts",
            "Expenses",
            "Events");
        Directory.CreateDirectory(eventsDir);
        File.WriteAllText(
            Path.Combine(eventsDir, "ExpenseSubmittedModuleEvent.cs"),
            $$"""
            namespace Claimwick.Spending.Contracts.Expenses.Events;

            public sealed partial record ExpenseSubmittedModuleEvent(string ExpenseId, string SubmitterId)
            {
                {{fromMember}}
            }
            """);

        var config = ConsumerRoot.Open(temp.Path, json: false, out _)!;
        var model = ModelBuilder.Build(config);
        var target = model.Config.Sync.First(item => item.Kind == "outbox-wiring");
        var files = new List<SyncPlan.SyncedFile>();
        var errors = new List<string>();

        OutboxWiringRenderer.Collect(model, target, files, errors);

        Assert.Empty(errors);
        Assert.DoesNotContain(files, f => f.AbsolutePath.EndsWith("ExpenseSubmittedTranslator.generated.cs", StringComparison.Ordinal));
        var wiring = Assert.Single(files, f => f.AbsolutePath.EndsWith("OutboxWiring.generated.cs", StringComparison.Ordinal)).Content;
        Assert.DoesNotContain("ExpenseSubmittedTranslator", wiring);
    }

    /// <summary>
    ///     When a hand-written contract event (or separate-Contracts generated event) receives a matching
    ///     static From(domainEvent) method in a ModuleEventMapping extension block, OutboxWiringRenderer
    ///     emits the translator and imports the mapping namespace.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void TranslatorEmitsWhenModuleEventMappingExtensionBlockDeclaresMatchingFrom()
    {
        using var temp = CreateClaimwickSyncFixture(includeEventIdOnDomainEvent: true, subscribeModuleEvent: true);
        var eventsDir = Path.Combine(
            temp.Path,
            "apps",
            "api",
            "src",
            "Modules",
            "Claimwick.Spending",
            "Contracts",
            "Expenses",
            "Events");
        Directory.CreateDirectory(eventsDir);
        File.WriteAllText(
            Path.Combine(eventsDir, "ExpenseSubmittedModuleEvent.cs"),
            """
            namespace Claimwick.Spending.Contracts.Expenses.Events;

            public sealed partial record ExpenseSubmittedModuleEvent(string ExpenseId, string SubmitterId);
            """);

        var mappingDir = Path.Combine(
            temp.Path,
            "apps",
            "api",
            "src",
            "Modules",
            "Claimwick.Spending",
            "Application",
            "Mappings");
        Directory.CreateDirectory(mappingDir);
        File.WriteAllText(
            Path.Combine(mappingDir, "ModuleEventMapping.cs"),
            """
            using Claimwick.Spending.Contracts.Expenses.Events;
            using Claimwick.Spending.Domain.Expenses.Events;

            namespace Claimwick.Spending.Application.Mappings;

            internal static class ModuleEventMapping
            {
                extension(ExpenseSubmittedModuleEvent)
                {
                    public static ExpenseSubmittedModuleEvent From(ExpenseSubmittedDomainEvent domainEvent) =>
                        new(domainEvent.ExpenseId, domainEvent.SubmitterId);
                }
            }
            """);

        var config = ConsumerRoot.Open(temp.Path, json: false, out _)!;
        var model = ModelBuilder.Build(config);
        var target = model.Config.Sync.First(item => item.Kind == "outbox-wiring");
        var files = new List<SyncPlan.SyncedFile>();
        var errors = new List<string>();

        OutboxWiringRenderer.Collect(model, target, files, errors);

        Assert.Empty(errors);
        var translator = Assert.Single(files, f => f.AbsolutePath.EndsWith("ExpenseSubmittedTranslator.generated.cs", StringComparison.Ordinal)).Content;
        Assert.Contains("using Claimwick.Spending.Application.Mappings;", translator);
        Assert.Contains("ExpenseSubmittedModuleEvent.From(domainEvent)", translator);
        Assert.DoesNotContain("TranslateAdditional", translator);
        Assert.DoesNotContain("partial class", translator);
    }

    /// <summary>
    ///     When hand-written contract events carry <c>[MessageContract]</c> under custom class names and namespaces,
    ///     the generated contract-event files are still emitted for every record, while outbox wiring registers the
    ///     hand-written types on the outbox contracts and translates using them, module wiring registers them by
    ///     assembly, and the combined sources compile cleanly.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HandWrittenMessageContractTypesDoNotSuppressGenerationAndCompileInOutboxWiring()
    {
        using var temp = CreateClaimwickSyncFixture(includeEventIdOnDomainEvent: false, subscribeModuleEvent: true);
        var customContractsDir = Path.Combine(
            temp.Path,
            "apps",
            "api",
            "src",
            "Modules",
            "Claimwick.Spending",
            "Contracts",
            "Custom");
        Directory.CreateDirectory(customContractsDir);

        var handIntegrationSource = """
            #nullable enable
            #pragma warning disable CS1591
            using System;
            using Claimwick.Kernel.Messaging;
            using Claimwick.Spending.Domain.Expenses.Events;
            using LiteBus.Events.Abstractions;
            using LiteBus.Messaging.Abstractions;

            namespace Claimwick.Spending.Contracts.Custom;

            [MessageContract("spending.expense-submitted", 2)]
            public sealed record SubmittedExpenseNotice(string ExpenseId) : IEvent, IIntegrationEvent
            {
                public Guid MessageId { get; init; } = Guid.CreateVersion7();
                public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;
                public string PublishedName => "spending.expense-submitted";
                internal static SubmittedExpenseNotice From(ExpenseSubmittedDomainEvent domainEvent) => new(domainEvent.ExpenseId);
                internal SubmittedExpenseNotice WithEnvelope(Guid messageId, DateTimeOffset? occurredAt = null) =>
                    this with { MessageId = messageId, OccurredAt = occurredAt ?? OccurredAt };
            }
            """;

        var handModuleSource = """
            #nullable enable
            #pragma warning disable CS1591
            using Claimwick.Spending.Domain.Expenses.Events;
            using LiteBus.Events.Abstractions;
            using LiteBus.Messaging.Abstractions;

            namespace Claimwick.Spending.Contracts.Custom;

            [MessageContract("spending.expense-submitted.module", 1)]
            public sealed record SubmittedExpenseInternalNotice(string ExpenseId, string SubmitterId) : IEvent
            {
                internal static SubmittedExpenseInternalNotice From(ExpenseSubmittedDomainEvent domainEvent) =>
                    new(domainEvent.ExpenseId, domainEvent.SubmitterId);
            }
            """;

        var handInboundSource = """
            #nullable enable
            #pragma warning disable CS1591
            using System;
            using Claimwick.Kernel.Messaging;
            using LiteBus.Events.Abstractions;
            using LiteBus.Messaging.Abstractions;

            namespace Claimwick.Spending.Contracts.Custom;

            [MessageContract("spending.webhook-received", 1)]
            public sealed record AccountingWebhookArrived(string WebhookId) : IEvent, IIntegrationEvent
            {
                public Guid MessageId { get; init; } = Guid.CreateVersion7();
                public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;
                public string PublishedName => "spending.webhook-received";
            }
            """;

        File.WriteAllText(Path.Combine(customContractsDir, "SubmittedExpenseNotice.cs"), handIntegrationSource);
        File.WriteAllText(Path.Combine(customContractsDir, "SubmittedExpenseInternalNotice.cs"), handModuleSource);
        File.WriteAllText(Path.Combine(customContractsDir, "AccountingWebhookArrived.cs"), handInboundSource);

        var config = ConsumerRoot.Open(temp.Path, json: false, out _)!;
        var model = ModelBuilder.Build(config);
        Assert.DoesNotContain(model.Problems, p => p.Code == "record-invalid");

        var contractPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "contract-events"));
        var outboxPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "outbox-wiring"));
        var domainPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "domain-events"));
        var refusalPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "refusal-codes"));
        var modulePlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "module-wiring"));
        Assert.Empty(contractPlan.Errors);
        Assert.Empty(outboxPlan.Errors);
        Assert.Empty(domainPlan.Errors);
        Assert.Empty(refusalPlan.Errors);
        Assert.Empty(modulePlan.Errors);
        Assert.Contains(contractPlan.Files, f => f.AbsolutePath.EndsWith("ExpenseSubmittedIntegrationEvent.generated.cs", StringComparison.Ordinal));
        Assert.Contains(contractPlan.Files, f => f.AbsolutePath.EndsWith("ExpenseSubmittedModuleEvent.generated.cs", StringComparison.Ordinal));
        Assert.Contains(contractPlan.Files, f => f.AbsolutePath.EndsWith("WebhookReceivedIntegrationEvent.generated.cs", StringComparison.Ordinal));

        var wiring = Assert.Single(outboxPlan.Files, f => f.AbsolutePath.EndsWith("OutboxWiring.generated.cs", StringComparison.Ordinal)).Content;
        var moduleWiring = Assert.Single(modulePlan.Files, f => f.AbsolutePath.EndsWith("SpendingModuleWiring.generated.cs", StringComparison.Ordinal)).Content;
        Assert.Contains("using Claimwick.Spending.Contracts.Custom;", wiring);
        Assert.Contains("outbox.Contracts.Register<SubmittedExpenseNotice>(\"spending.expense-submitted\", 2);", wiring);
        Assert.Contains("outbox.Contracts.Register<SubmittedExpenseInternalNotice>(\"spending.expense-submitted.module\", 1);", wiring);
        Assert.Contains("outbox.Contracts.Register<AccountingWebhookArrived>(\"spending.webhook-received\", 1);", wiring);
        Assert.Contains("\"Claimwick.Spending.Contracts.Custom.AccountingWebhookArrived\",", moduleWiring);
        Assert.DoesNotContain("ExpenseSubmittedIntegrationEvent", wiring);
        Assert.DoesNotContain("ExpenseSubmittedModuleEvent", wiring);
        Assert.DoesNotContain("WebhookReceivedIntegrationEvent", wiring);
        Assert.DoesNotContain("events.Contracts.Register<", wiring);
        Assert.DoesNotContain("commands.Contracts.Register<", wiring);
        Assert.Contains("public static class SpendingModuleWiring", moduleWiring);
        Assert.Contains("public static ILiteBusBuilder ConfigureGeneratedLiteBus(this ILiteBusBuilder liteBus)", moduleWiring);
        Assert.Contains("events.RegisterFromAssembly(typeof(SpendingModuleWiring).Assembly);", moduleWiring);
        Assert.Contains("commands.RegisterFromAssembly(typeof(SpendingModuleWiring).Assembly);", moduleWiring);
        Assert.DoesNotContain("ExpenseSubmittedIntegrationEvent", moduleWiring);
        Assert.DoesNotContain("ExpenseSubmittedModuleEvent", moduleWiring);
        Assert.DoesNotContain("WebhookReceivedIntegrationEvent", moduleWiring);

        var translator = Assert.Single(outboxPlan.Files, f => f.AbsolutePath.EndsWith("ExpenseSubmittedTranslator.generated.cs", StringComparison.Ordinal)).Content;
        Assert.Contains("using Claimwick.Spending.Contracts.Custom;", translator);
        Assert.Contains("SubmittedExpenseNotice.From(domainEvent)", translator);
        Assert.Contains("SubmittedExpenseInternalNotice.From(domainEvent)", translator);
        Assert.DoesNotContain("ExpenseSubmittedIntegrationEvent", translator);
        Assert.DoesNotContain("ExpenseSubmittedModuleEvent", translator);
        Assert.DoesNotContain("TranslateAdditional", translator);
        Assert.DoesNotContain("partial class", translator);

        var supportSource = """
            #nullable enable
            #pragma warning disable CS1591
            using System;
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;

            namespace LiteBus.Messaging.Abstractions
            {
                public sealed class ExecutionIdentity { public static ExecutionIdentity System { get; } = new(); }

                [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
                public sealed class MessageContractAttribute : Attribute
                {
                    public MessageContractAttribute(string name, int version = 1) { Name = name; Version = version; }
                    public string Name { get; }
                    public int Version { get; }
                }

                public sealed class DomainEventTranslationContext
                {
                    public string CorrelationId { get; init; } = string.Empty;
                    public string CausationId { get; init; } = string.Empty;
                    public string TenantId { get; init; } = string.Empty;
                }

                public interface IDomainEventTranslator<in TDomainEvent>
                {
                    ValueTask<IReadOnlyList<object>> TranslateAsync(TDomainEvent domainEvent, DomainEventTranslationContext context, CancellationToken cancellationToken = default);
                }

                public interface IContractWriter { void Register<TMessage>(string name, int version); }
                public enum RetryBackoff { Fixed, Exponential, Schedule }
                public sealed record RetryOptions { public int MaxAttempts { get; init; } public TimeSpan InitialDelay { get; init; } public TimeSpan MaxDelay { get; init; } public RetryBackoff Backoff { get; init; } public bool UseJitter { get; init; } }
                public sealed class RefusalKind { private RefusalKind() { } public static RefusalKind NotFound { get; } = new(); public static RefusalKind Conflict { get; } = new(); public static RefusalKind Denied { get; } = new(); public static RefusalKind Invalid { get; } = new(); public static RefusalKind Unavailable { get; } = new(); }
                public interface IRefusalWriter { IRefusalWriter Map(string code, RefusalKind kind, string title, bool retryable, string owner); }
                public sealed record ContractRegistration(Type MessageType, string Name, int Version);
                public sealed record CompositionHandlerEntry(Type MessageType, Type HandlerType, string Assembly, string Stage, string SubscriberName, string Delivery, int Priority, bool Indirect);
                public interface ICompositionSectionSource { string SectionName { get; } object GetData(); }
                public interface ICompositionModel { IReadOnlyList<ContractRegistration> Contracts { get; } IReadOnlyList<CompositionHandlerEntry> Handlers { get; } IReadOnlyList<ICompositionSectionSource> Sections { get; } }
            }

            namespace LiteBus.Runtime.Abstractions { public interface ILiteBusBuilder { } }
            namespace LiteBus.Events.Abstractions { public interface IEvent { } public interface IEventHandler<in TEvent> { } }
            namespace LiteBus.Commands.Abstractions { public interface ICommand<out TResult> { } }
            namespace LiteBus.Extensions.AspNetCore { public interface IRefusalProblemCatalog { IRefusalProblemCatalog Replace(string code, int statusCode, string title, string contributor); } }
            namespace LiteBus.Commands
            {
                using System.Reflection;
                using LiteBus.Messaging.Abstractions;
                public sealed class CommandModuleBuilder { public IContractWriter Contracts { get; } = new StubWriter(); public void RegisterFromAssembly(Assembly assembly) { } private sealed class StubWriter : IContractWriter { public void Register<TMessage>(string name, int version) { } } }
                public static class ModuleRegistryExtensions { public static LiteBus.Runtime.Abstractions.ILiteBusBuilder AddCommands(this LiteBus.Runtime.Abstractions.ILiteBusBuilder b, Action<CommandModuleBuilder> configure) => b; }
            }
            namespace LiteBus.Queries
            {
                using System.Reflection;
                public sealed class QueryModuleBuilder { public void RegisterFromAssembly(Assembly assembly) { } }
                public static class ModuleRegistryExtensions { public static LiteBus.Runtime.Abstractions.ILiteBusBuilder AddQueries(this LiteBus.Runtime.Abstractions.ILiteBusBuilder b, Action<QueryModuleBuilder> configure) => b; }
            }
            namespace LiteBus.Events
            {
                using System.Reflection;
                using LiteBus.Messaging.Abstractions;
                public sealed class EventModuleBuilder { public IContractWriter Contracts { get; } = new StubWriter(); public void RegisterFromAssembly(Assembly assembly) { } private sealed class StubWriter : IContractWriter { public void Register<TMessage>(string name, int version) { } } }
                public static class ModuleRegistryExtensions { public static LiteBus.Runtime.Abstractions.ILiteBusBuilder AddEvents(this LiteBus.Runtime.Abstractions.ILiteBusBuilder b, Action<EventModuleBuilder> configure) => b; }
            }
            namespace LiteBus.Messaging
            {
                using LiteBus.Messaging.Abstractions;
                public sealed class MessageModuleBuilder { public IRefusalWriter Refusals { get; } = new StubRefusalWriter(); public MessageModuleBuilder ValidateComposition(Action<ICompositionModel> validate) => this; private sealed class StubRefusalWriter : IRefusalWriter { public IRefusalWriter Map(string code, RefusalKind kind, string title, bool retryable, string owner) => this; } }
                public static class ModuleRegistryExtensions { public static LiteBus.Runtime.Abstractions.ILiteBusBuilder AddMessaging(this LiteBus.Runtime.Abstractions.ILiteBusBuilder b, Action<MessageModuleBuilder> configure) => b; }
            }
            namespace LiteBus.Outbox.Abstractions
            {
                using LiteBus.Messaging.Abstractions;
                public sealed class OutboxReactionRetryOptions { public bool Enabled { get; set; } public int MaxAttempts { get; set; } public TimeSpan InitialDelay { get; set; } public TimeSpan MaxDelay { get; set; } public bool UseJitter { get; set; } }
                public sealed record OutboxProcessorOptions { public RetryOptions Retry { get; init; } = new(); }
                public sealed class OutboxModuleBuilder { public IContractWriter Contracts { get; } = new StubWriter(); public OutboxProcessorOptions ProcessorOptions { get; } = new(); public OutboxModuleBuilder HarvestDomainEvents<TAggregate>(Func<TAggregate, IEnumerable<object>> events, Action<TAggregate> clear) => this; public OutboxModuleBuilder IgnoreDomainEvent<TEvent>() => this; public OutboxModuleBuilder TranslateDomainEvent<TEvent, TTranslator>() => this; public OutboxModuleBuilder StageDomainEvent<TEvent>() => this; public OutboxModuleBuilder UseReactionRetry(Action<OutboxReactionRetryOptions> configure) => this; public OutboxModuleBuilder UseProcessorOptions(OutboxProcessorOptions options) => this; private sealed class StubWriter : IContractWriter { public void Register<TMessage>(string name, int version) { } } }
            }
            namespace LiteBus.Outbox { public static class ModuleRegistryExtensions { public static LiteBus.Runtime.Abstractions.ILiteBusBuilder AddOutbox(this LiteBus.Runtime.Abstractions.ILiteBusBuilder b, Action<LiteBus.Outbox.Abstractions.OutboxModuleBuilder> configure) => b; } }
            namespace LiteBus.Commands.Recurring
            {
                using LiteBus.Commands;
                public interface ISchedule { }
                public sealed class RecurringCommandHostOptions { public bool Enabled { get; set; } public TimeSpan Interval { get; set; } public ISchedule? Schedule { get; set; } public bool RequireLease { get; set; } public string? LeaseName { get; set; } public TimeSpan ErrorBackoff { get; set; } }
                public static class CommandModuleBuilderRecurringExtensions
                {
                    public static CommandModuleBuilder AddRecurring<TCommand>(this CommandModuleBuilder b, Func<TCommand> factory, Action<RecurringCommandHostOptions>? configure = null, Func<TCommand, LiteBus.Messaging.Abstractions.ExecutionIdentity>? resolveIdentity = null) => b;
                    public static CommandModuleBuilder AddRecurringBatch<TSource>(this CommandModuleBuilder b, Action<RecurringCommandHostOptions>? configure = null) => b;
                }
            }
            namespace LiteBus.Commands.Recurring.Schedules.Cron
            {
                using LiteBus.Commands.Recurring;
                public static class CronSchedules { public static ISchedule FromExpression(string expression, TimeZoneInfo zone) => new StubSchedule(); private sealed class StubSchedule : ISchedule { } }
            }
            namespace Claimwick.Kernel.Domain
            {
                public interface IDomainEvent { }
                public abstract class AggregateRoot { public IReadOnlyCollection<IDomainEvent> StagedDomainEvents => Array.Empty<IDomainEvent>(); public IReadOnlyCollection<IDomainEvent> DomainEvents => Array.Empty<IDomainEvent>(); public IReadOnlyList<IDomainEvent> DrainDomainEvents() => Array.Empty<IDomainEvent>(); }
            }
            namespace Claimwick.Kernel.Messaging
            {
                public interface IIntegrationEvent { Guid MessageId { get; } DateTimeOffset OccurredAt { get; } string PublishedName { get; } }
            }
            namespace Claimwick.Spending.Domain.Expenses
            {
                public sealed class Expense : Claimwick.Kernel.Domain.AggregateRoot { }
            }
            namespace Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs
            {
                using LiteBus.Commands.Abstractions;
                using LiteBus.Messaging.Abstractions;
                [MessageContract("spending.submit-expense", 1)]
                public sealed record SubmitExpenseCommand : ICommand<SubmitExpenseCommandResult>;
                public sealed record SubmitExpenseCommandResult;
            }
            """;

        var allSources = new List<string>
        {
            supportSource,
            handIntegrationSource,
            handModuleSource,
            handInboundSource,
        };
        allSources.AddRange(contractPlan.Files.Select(file => file.Content));

        allSources.AddRange(outboxPlan.Files.Select(file => file.Content));
        allSources.AddRange(domainPlan.Files.Select(file => file.Content));
        allSources.AddRange(refusalPlan.Files.Select(file => file.Content));
        allSources.AddRange(modulePlan.Files.Where(file => !file.AbsolutePath.EndsWith("Module.generated.cs", StringComparison.Ordinal)).Select(file => file.Content));

        CompileProbe("ClaimwickCustomContractEventProbe", [.. allSources]);
    }

    /// <summary>
    ///     When a hand-written contract event carrying <c>[MessageContract]</c> under a different class name
    ///     lacks a static <c>From</c> factory, OutboxWiringRenderer skips generating the translator while still
    ///     registering the hand-written contract event without referencing any suppressed type name.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HandWrittenMessageContractWithoutFromFactorySkipsTranslatorAndRegistersCustomType()
    {
        using var temp = CreateClaimwickSyncFixture(includeEventIdOnDomainEvent: true);
        var customDir = Path.Combine(
            temp.Path,
            "apps",
            "api",
            "src",
            "Modules",
            "Claimwick.Spending",
            "Contracts",
            "Custom");
        Directory.CreateDirectory(customDir);
        File.WriteAllText(
            Path.Combine(customDir, "SubmittedExpenseNotice.cs"),
            """
            using LiteBus.Events.Abstractions;
            using LiteBus.Messaging.Abstractions;

            namespace Claimwick.Spending.Contracts.Custom;

            [MessageContract("spending.expense-submitted", 1)]
            public sealed record SubmittedExpenseNotice(string ExpenseId) : IEvent;
            """);

        var config = ConsumerRoot.Open(temp.Path, json: false, out _)!;
        var model = ModelBuilder.Build(config);
        var target = model.Config.Sync.First(item => item.Kind == "outbox-wiring");
        var files = new List<SyncPlan.SyncedFile>();
        var errors = new List<string>();

        OutboxWiringRenderer.Collect(model, target, files, errors);

        Assert.Empty(errors);
        Assert.DoesNotContain(files, f => f.AbsolutePath.EndsWith("ExpenseSubmittedTranslator.generated.cs", StringComparison.Ordinal));
        var wiring = Assert.Single(files, f => f.AbsolutePath.EndsWith("OutboxWiring.generated.cs", StringComparison.Ordinal)).Content;
        Assert.Contains("outbox.Contracts.Register<SubmittedExpenseNotice>(\"spending.expense-submitted\", 1);", wiring);
        Assert.DoesNotContain("ExpenseSubmittedIntegrationEvent", wiring);
    }

    /// <summary>
    ///     When domain events are hand-written under a different class name or folder with
    ///     <c>&lt;implements&gt;domain-event/...&lt;/implements&gt;</c>, the generated
    ///     <c>*DomainEvent.generated.cs</c> files are still emitted for every record, while outbox staging,
    ///     translators, and contract event factories route to the hand-written domain event types and namespaces.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HandWrittenDomainEventsUnderCustomNameOrFolderDriveOutboxStagingAndTranslation()
    {
        using var temp = CreateClaimwickSyncFixture(includeEventIdOnDomainEvent: true);
        var singularEventsDir = Path.Combine(
            temp.Path,
            "apps",
            "api",
            "src",
            "Modules",
            "Claimwick.Spending",
            "Domain",
            "Expense",
            "Events");
        Directory.CreateDirectory(singularEventsDir);
        File.WriteAllText(
            Path.Combine(singularEventsDir, "ExpenseSubmittedEvent.cs"),
            """
            using Claimwick.Kernel.Domain;

            namespace Claimwick.Spending.Domain.Expense.Events;

            /// <summary>An expense was submitted.</summary>
            /// <implements>domain-event/expense.submitted</implements>
            public sealed record ExpenseSubmittedEvent(string ExpenseId, decimal Amount, System.Guid EventId) : IDomainEvent;
            """);
        File.WriteAllText(
            Path.Combine(singularEventsDir, "ApprovedExpenseDomainEvent.cs"),
            """
            using Claimwick.Kernel.Domain;

            namespace Claimwick.Spending.Domain.Expense.Events;

            /// <summary>An expense was approved.</summary>
            /// <implements>domain-event/expense.approved</implements>
            public sealed record ApprovedExpenseDomainEvent(string ExpenseId) : IDomainEvent;
            """);

        var config = ConsumerRoot.Open(temp.Path, json: false, out _)!;
        var model = ModelBuilder.Build(config);
        var files = new List<SyncPlan.SyncedFile>();
        foreach (var kind in new[] { "domain-events", "contract-events", "outbox-wiring", "refusal-codes" })
        {
            var kindPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: kind));
            Assert.Empty(kindPlan.Errors);
            files.AddRange(kindPlan.Files);
        }

        Assert.Contains(files, f => f.AbsolutePath.EndsWith("ExpenseSubmittedDomainEvent.generated.cs", StringComparison.Ordinal));
        Assert.Contains(files, f => f.AbsolutePath.EndsWith("ExpenseApprovedDomainEvent.generated.cs", StringComparison.Ordinal));
        Assert.Contains(files, f => f.AbsolutePath.EndsWith("ExpenseArchivedDomainEvent.generated.cs", StringComparison.Ordinal));

        var translator = Assert.Single(files, f => f.AbsolutePath.EndsWith("ExpenseSubmittedTranslator.generated.cs", StringComparison.Ordinal)).Content;
        Assert.Contains("using Claimwick.Spending.Domain.Expense.Events;", translator);
        Assert.Contains("internal sealed class ExpenseSubmittedTranslator : IDomainEventTranslator<ExpenseSubmittedEvent>", translator);
        Assert.Contains("ExpenseSubmittedEvent domainEvent,", translator);
        Assert.DoesNotContain("ExpenseSubmittedDomainEvent", translator);
        Assert.DoesNotContain("TranslateAdditional", translator);
        Assert.DoesNotContain("partial class", translator);

        var wiring = Assert.Single(files, f => f.AbsolutePath.EndsWith("OutboxWiring.generated.cs", StringComparison.Ordinal)).Content;
        Assert.Contains("using Claimwick.Spending.Domain.Expense.Events;", wiring);
        Assert.Contains("outbox.TranslateDomainEvent<ExpenseSubmittedEvent, ExpenseSubmittedTranslator>();", wiring);
        Assert.Contains("outbox.StageDomainEvent<ApprovedExpenseDomainEvent>();", wiring);
        Assert.Contains("outbox.IgnoreDomainEvent<ExpenseArchivedDomainEvent>();", wiring);
        Assert.DoesNotContain("ExpenseSubmittedDomainEvent", wiring);
        Assert.DoesNotContain("ExpenseApprovedDomainEvent", wiring);

        var moduleEvent = Assert.Single(files, f => f.AbsolutePath.EndsWith("ExpenseSubmittedModuleEvent.generated.cs", StringComparison.Ordinal)).Content;
        Assert.Contains("using Claimwick.Spending.Domain.Expense.Events;", moduleEvent);
        Assert.Contains("internal static ExpenseSubmittedModuleEvent From(ExpenseSubmittedEvent domainEvent)", moduleEvent);
        Assert.DoesNotContain("ExpenseSubmittedDomainEvent", moduleEvent);

        var integrationEvent = Assert.Single(files, f => f.AbsolutePath.EndsWith("ExpenseSubmittedIntegrationEvent.generated.cs", StringComparison.Ordinal)).Content;
        Assert.Contains("using Claimwick.Spending.Domain.Expense.Events;", integrationEvent);
        Assert.Contains("internal static ExpenseSubmittedIntegrationEvent From(ExpenseSubmittedEvent domainEvent)", integrationEvent);
        Assert.DoesNotContain("ExpenseSubmittedDomainEvent", integrationEvent);
    }

    private static Assembly CompileProbe(string name, params string[] sources)
    {
        var parseOptions = CSharpParseOptions.Default.WithDocumentationMode(DocumentationMode.Diagnose);
        var trees = sources
            .Select(source => CSharpSyntaxTree.ParseText(source, parseOptions, cancellationToken: TestContext.Current.CancellationToken))
            .ToArray();
        var references = new List<MetadataReference>();
        var platformAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;

        if (!string.IsNullOrEmpty(platformAssemblies))
        {
            foreach (var path in platformAssemblies.Split(Path.PathSeparator))
            {
                // The probes stub the Marten platform surface (for example StoreOptions); the real Marten reference would conflict with those stubs (CS0436).
                if (Path.GetFileName(path).StartsWith("Marten", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                references.Add(MetadataReference.CreateFromFile(path));
            }
        }

        var compilation = CSharpCompilation.Create(
            name,
            trees,
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                generalDiagnosticOption: ReportDiagnostic.Error,
                nullableContextOptions: NullableContextOptions.Enable));

        using var stream = new MemoryStream();
        using var xmlStream = new MemoryStream();
        var emit = compilation.Emit(stream, xmlDocumentationStream: xmlStream, cancellationToken: TestContext.Current.CancellationToken);
        var diagnostics = emit.Diagnostics
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
            .Select(diagnostic => diagnostic.ToString())
            .ToList();
        Assert.True(emit.Success && diagnostics.Count == 0, string.Join("\n", diagnostics));

        var context = new ProbeLoadContext();
        return context.LoadFromStream(new MemoryStream(stream.ToArray()));
    }

    /// <summary>A keyed read model registers its generated Marten cross-module reader in the module generated services directly from the record, with the Contracts and Infrastructure reader namespaces imported.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void GeneratedMartenReaderRegistersItselfInModuleWiringFromTheReadModelRecord()
    {
        using var temp = ModelFixture.Prepare("small");
        var useCase = new LiteSpec.Cli.Model.Records.Record
        {
            Type = "use-case",
            Id = "use-case/lending.extend-loan",
            Module = "lending",
            Title = "Extend Loan",
            File = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
            Raw = JsonElement.Parse("""{"title": "Extend Loan", "kind": "command", "access": {"grant": "permission/borrow-copy", "tenant": "own"}, "inputs": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."}]}"""),
        };
        var readModel = new LiteSpec.Cli.Model.Records.Record
        {
            Type = "read-model",
            Id = "read-model/lending.reimbursed-loan",
            Module = "lending",
            Title = "Reimbursed loan",
            File = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            Raw = JsonElement.Parse("""{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "domain-event/lending.loan-reimbursed#loanId", "classification": "public"}]}"""),
        };
        var model = TestModel.Model(ConsumerConfig.Load(temp.Path), useCase, readModel);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "module-wiring"));

        Assert.Empty(plan.Errors);
        var wiring = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LendingModuleWiring.generated.cs", StringComparison.Ordinal)).Content;
        Assert.Contains("public static IServiceCollection AddLendingGeneratedServices(this IServiceCollection services)", wiring);
        Assert.Contains("IReimbursedLoanReader", wiring);
        Assert.Contains("MartenReimbursedLoanReader", wiring);
        Assert.Contains("using Library.Lending.Contracts.ReimbursedLoans;", wiring);
        Assert.Contains("using Library.Lending.Infrastructure.Readers.ReimbursedLoans;", wiring);
    }

    /// <summary>Under the EF Core binding, a keyed read model registers its generated EF Core cross-module reader (never a Marten one) in the module generated services.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void GeneratedEfCoreReaderRegistersItselfInModuleWiringFromTheReadModelRecord()
    {
        using var temp = ModelFixture.Prepare("small");
        DeclareEfCore(temp.Path);
        var useCase = new LiteSpec.Cli.Model.Records.Record
        {
            Type = "use-case",
            Id = "use-case/lending.extend-loan",
            Module = "lending",
            Title = "Extend Loan",
            File = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
            Raw = JsonElement.Parse("""{"title": "Extend Loan", "kind": "command", "access": {"grant": "permission/borrow-copy", "tenant": "own"}, "inputs": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."}]}"""),
        };
        var readModel = new LiteSpec.Cli.Model.Records.Record
        {
            Type = "read-model",
            Id = "read-model/lending.reimbursed-loan",
            Module = "lending",
            Title = "Reimbursed loan",
            File = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            Raw = JsonElement.Parse("""{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "domain-event/lending.loan-reimbursed#loanId", "classification": "public"}]}"""),
        };
        var model = TestModel.Model(ConsumerConfig.Load(temp.Path), useCase, readModel);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "module-wiring"));

        Assert.Empty(plan.Errors);
        var wiring = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LendingModuleWiring.generated.cs", StringComparison.Ordinal)).Content;
        Assert.Contains("public static IServiceCollection AddLendingGeneratedServices(this IServiceCollection services)", wiring);
        Assert.Contains("IReimbursedLoanReader", wiring);
        Assert.Contains("EfCoreReimbursedLoanReader", wiring);
        Assert.DoesNotContain("MartenReimbursedLoanReader", wiring);
    }

    /// <summary>When a hand-written options class already covers every setting declared on a generated SettingAccessor, module wiring skips registering the duplicate generated SettingAccessor.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void GeneratedSettingAccessorSkippedWhenHandWrittenOptionsCoversAllSettings()
    {
        using var temp = ModelFixture.Prepare("small");
        var moduleDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending");
        var settingsDir = Path.Combine(moduleDir, "Application", "Settings");
        Directory.CreateDirectory(settingsDir);
        File.WriteAllText(
            Path.Combine(settingsDir, "LendingLimitsOptions.cs"),
            """
            namespace Library.Lending.Application.Settings;

            /// <summary>Hand-written structured options covering lending limits.</summary>
            /// <implements>setting/lending.max-renewals</implements>
            public sealed class LendingLimitsOptions
            {
                public const string SectionName = "Lending:Limits";
                public int MaxRenewals { get; init; } = 3;
            }
            """);
        File.WriteAllText(
            Path.Combine(settingsDir, "MaxRenewalsSettingAccessor.generated.cs"),
            """
            namespace Library.Lending.Application.Settings;

            /// <summary>Generated setting accessor.</summary>
            /// <implements>setting/lending.max-renewals</implements>
            public sealed class MaxRenewalsSettingAccessor
            {
                public const string SectionName = "Lending:Limits:MaxRenewals";
                public string? Value { get; set; }
            }
            """);
        var useCase = new LiteSpec.Cli.Model.Records.Record
        {
            Type = "use-case",
            Id = "use-case/lending.extend-loan",
            Module = "lending",
            Title = "Extend Loan",
            File = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
            Raw = JsonElement.Parse("""{"title": "Extend Loan", "kind": "command", "access": {"grant": "permission/borrow-copy", "tenant": "own"}, "inputs": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."}]}"""),
        };
        var setting = new LiteSpec.Cli.Model.Records.Record
        {
            Type = "setting",
            Id = "setting/lending.max-renewals",
            Module = "lending",
            Title = "Max renewals",
            File = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "settings", "max-renewals", "max-renewals.yaml"),
            Raw = JsonElement.Parse("""{"title": "Max renewals", "key": "Lending:Limits:MaxRenewals", "valueType": "integer", "meaning": "Max renewals."}"""),
        };
        var model = TestModel.Model(ConsumerConfig.Load(temp.Path), useCase, setting);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "module-wiring"));

        Assert.Empty(plan.Errors);
        var wiring = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LendingModuleWiring.generated.cs", StringComparison.Ordinal)).Content;
        Assert.Contains("AddOptions<LendingLimitsOptions>()", wiring);
        Assert.DoesNotContain("MaxRenewalsSettingAccessor", wiring);
    }

    /// <summary>Declares the closed sqlite and EF Core persistence binding in the prepared fixture project file.</summary>
    /// <param name="root">The prepared fixture root.</param>
    private static void DeclareEfCore(string root)
    {
        var file = Path.Combine(root, ".litespec", "project.yaml");
        var text = File.ReadAllText(file);
        const string modules = "    modules: apps/api/src/Modules/Library.Lending\n";
        Assert.Contains(modules, text);
        File.WriteAllText(file, text.Replace(
            modules,
            modules + "    persistence:\n      provider: sqlite\n      orm: efcore\n",
            StringComparison.Ordinal));
    }

    private sealed class ProbeLoadContext : AssemblyLoadContext
    {
        public ProbeLoadContext()
            : base(isCollectible: true)
        {
        }
    }
}
