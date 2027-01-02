using System.Collections.Immutable;
using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Rules.Layers.Architecture;
using LiteSpec.Analyzers.Rules.Layers.Infrastructure;
using LiteSpec.Analyzers.Rules.Traceability;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Verification;

/// <summary>Verifies LS2098-LS2105 anti-cheat and v1 architecture analyzers plus modernized Domain rules.</summary>
public sealed class AntiCheatAnalyzerVerification
{
    private const string StubContracts = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;

        namespace Storefront.Kernel.Domain
        {
            public interface IValueObject { }
            public interface IDomainState { string Code { get; } }
            public interface IDomainEvent { }
            public abstract class AggregateRoot<TId> { public TId Id { get; protected set; } = default!; }
            public abstract class DomainException : Exception
            {
                protected DomainException(string message) : base(message) { }
                public abstract string Code { get; }
            }
        }
        namespace LiteBus.Commands.Abstractions
        {
            public interface ICommand<TResult> { }
            public interface ICommandHandler<TCommand, TResult> where TCommand : ICommand<TResult>
            {
                Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken = default);
            }
        }
        namespace LiteBus.Queries.Abstractions
        {
            public interface IQuery<TResult> { }
            public interface IQueryHandler<TQuery, TResult> where TQuery : IQuery<TResult>
            {
                Task<TResult> HandleAsync(TQuery query, CancellationToken cancellationToken = default);
            }
        }
        namespace LiteBus.Messaging.Abstractions
        {
            public interface IMessageContext<TContext> { TContext Value { get; } }
            public interface ICommandContextLoader<TCommand, TContext> { Task<TContext> LoadAsync(TCommand command, CancellationToken ct); }
        }
        namespace LitePersist.Abstractions.Sessions
        {
            public interface IReadSession { }
        }
        """;

    /// <summary>Verifies LS2098 catches file-scoped helper classes smuggled inside an Application handler file.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2098_FlagsFileScopedHelperInApplicationHandlerAsync()
    {
        const string source = """
            namespace Storefront.Billing.Application.Plans.DraftPlan
            {
                internal sealed class DraftPlanCommandHandler { }
                file static class DraftPlanCommandCursor { }
            }
            """;

        var diagnostics = await RunAsync(
            source,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Application/Plans/DraftPlan/DraftPlanCommandHandler.cs",
            new FileScopedTypeSmugglingAnalyzer()).ConfigureAwait(false);

        Expect.That(diagnostics.Count(d => d.Id == "LS2098")).IsEqualTo(1);
    }

    /// <summary>Verifies LS2099 catches nested value objects inside a repository interface and nested contexts inside a handler.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2099_FlagsNestedTypesInHandlersAndRepositoriesAsync()
    {
        const string repoSource = """
            namespace Storefront.Billing.Domain.Subscriptions
            {
                internal interface ISubscriptionRepository
                {
                    internal sealed record NestedValue(string Code);
                }
            }
            """;

        const string handlerSource = """
            namespace Storefront.Billing.Application.Subscriptions.CancelSubscription
            {
                internal sealed class CancelSubscriptionCommandHandler
                {
                    internal sealed record CancelContext(string Id);
                }
            }
            """;

        var repoDiags = await RunAsync(
            repoSource,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Domain/Subscriptions/ISubscriptionRepository.cs",
            new NestedTypeInHandlerOrRepositoryAnalyzer()).ConfigureAwait(false);

        var handlerDiags = await RunAsync(
            handlerSource,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Application/Subscriptions/CancelSubscription/CancelSubscriptionCommandHandler.cs",
            new NestedTypeInHandlerOrRepositoryAnalyzer()).ConfigureAwait(false);

        Expect.That(repoDiags.Count(d => d.Id == "LS2099")).IsEqualTo(1);
        Expect.That(handlerDiags.Count(d => d.Id == "LS2099")).IsEqualTo(1);
    }

    /// <summary>Verifies LS2100 rejects bloated handlers with loops or excessive branching while accepting thin 4-line handlers.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2100_FlagsLoopAndBranchHeavyHandlerButAllowsThinHandlerAsync()
    {
        const string bloatedSource = StubContracts + """
            namespace Storefront.Billing.Application.Plans.Bloated
            {
                using System.Threading;
                using System.Threading.Tasks;
                using LiteBus.Commands.Abstractions;

                internal sealed class BloatedCommand : ICommand<int> { public int[] Items { get; init; } = []; }
                internal sealed class BloatedCommandHandler : ICommandHandler<BloatedCommand, int>
                {
                    public Task<int> HandleAsync(BloatedCommand command, CancellationToken cancellationToken = default)
                    {
                        var total = 0;
                        foreach (var item in command.Items)
                        {
                            total += item;
                        }
                        return Task.FromResult(total);
                    }
                }
            }
            """;

        const string thinSource = StubContracts + """
            namespace Storefront.Billing.Application.Plans.Thin
            {
                using System.Threading;
                using System.Threading.Tasks;
                using LiteBus.Commands.Abstractions;

                internal sealed class ThinCommand : ICommand<int> { }
                internal sealed class ThinCommandHandler : ICommandHandler<ThinCommand, int>
                {
                    public Task<int> HandleAsync(ThinCommand command, CancellationToken cancellationToken = default) =>
                        Task.FromResult(42);
                }
            }
            """;

        var bloatedDiags = await RunAsync(
            bloatedSource,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Application/Plans/Bloated/BloatedCommandHandler.cs",
            new HandlerOrchestrationBudgetAnalyzer()).ConfigureAwait(false);

        var thinDiags = await RunAsync(
            thinSource,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Application/Plans/Thin/ThinCommandHandler.cs",
            new HandlerOrchestrationBudgetAnalyzer()).ConfigureAwait(false);

        Expect.That(bloatedDiags.Count(d => d.Id == "LS2100")).IsEqualTo(1);
        Expect.That(thinDiags.Count(d => d.Id == "LS2100")).IsEqualTo(0);
    }

    /// <summary>Verifies LS2101 rejects query handlers injecting write-side repositories while accepting IReadSession.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2101_FlagsRepositoryInjectionInQueryHandlerButAllowsReadSessionAsync()
    {
        const string badQuery = StubContracts + """
            namespace Storefront.Billing.Domain.Plans { internal interface IPlanRepository { } }
            namespace Storefront.Billing.Application.Plans.ListPlans
            {
                using System.Threading;
                using System.Threading.Tasks;
                using LiteBus.Queries.Abstractions;
                using Storefront.Billing.Domain.Plans;

                internal sealed class ListPlansQuery : IQuery<int> { }
                internal sealed class ListPlansQueryHandler : IQueryHandler<ListPlansQuery, int>
                {
                    private readonly IPlanRepository _plans;
                    public ListPlansQueryHandler(IPlanRepository plans) { _plans = plans; }
                    public Task<int> HandleAsync(ListPlansQuery query, CancellationToken cancellationToken = default) => Task.FromResult(0);
                }
            }
            """;

        const string goodQuery = StubContracts + """
            namespace Storefront.Billing.Application.Plans.ListPlans
            {
                using System.Threading;
                using System.Threading.Tasks;
                using LiteBus.Queries.Abstractions;
                using LitePersist.Abstractions.Sessions;

                internal sealed class ListPlansQuery : IQuery<int> { }
                internal sealed class ListPlansQueryHandler : IQueryHandler<ListPlansQuery, int>
                {
                    private readonly IReadSession _readSession;
                    public ListPlansQueryHandler(IReadSession readSession) { _readSession = readSession; }
                    public Task<int> HandleAsync(ListPlansQuery query, CancellationToken cancellationToken = default) => Task.FromResult(0);
                }
            }
            """;

        var badDiags = await RunAsync(
            badQuery,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Application/Plans/ListPlans/ListPlansQueryHandler.cs",
            new QueryHandlerRepositoryInjectionAnalyzer()).ConfigureAwait(false);

        var goodDiags = await RunAsync(
            goodQuery,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Application/Plans/ListPlans/ListPlansQueryHandler.cs",
            new QueryHandlerRepositoryInjectionAnalyzer()).ConfigureAwait(false);

        Expect.That(badDiags.Count(d => d.Id == "LS2101")).IsEqualTo(1);
        Expect.That(goodDiags.Count(d => d.Id == "LS2101")).IsEqualTo(0);
    }

    /// <summary>Verifies LS2102 flags retired ContextLoader and IMessageContext usage.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2102_FlagsContextLoaderAndMessageContextAsync()
    {
        const string source = StubContracts + """
            namespace Storefront.Billing.Application.Subscriptions.CancelSubscription
            {
                using System.Threading;
                using System.Threading.Tasks;
                using LiteBus.Commands.Abstractions;
                using LiteBus.Messaging.Abstractions;

                internal sealed class CancelCommand : ICommand<int> { }
                internal sealed class CancelContext { }
                internal sealed class CancelCommandHandler : ICommandHandler<CancelCommand, int>
                {
                    private readonly IMessageContext<CancelContext> _context;
                    public CancelCommandHandler(IMessageContext<CancelContext> context) { _context = context; }
                    public Task<int> HandleAsync(CancelCommand command, CancellationToken cancellationToken = default) => Task.FromResult(0);
                }
            }
            """;

        var diagnostics = await RunAsync(
            source,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Application/Subscriptions/CancelSubscription/CancelCommandHandler.cs",
            new ContextLoaderRetiredAnalyzer()).ConfigureAwait(false);

        Expect.That(diagnostics.Count(d => d.Id == "LS2102")).IsEqualTo(1);
    }

    /// <summary>Verifies LS2103 flags retired technical bucket folders and allows Option A concept folders and root Options.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2103_FlagsRetiredBucketFoldersAndAllowsOptionAConceptFoldersAsync()
    {
        const string voSource = "namespace Storefront.Billing.Domain.Invoices { internal sealed record InvoiceNumber; }";
        const string settingsSource = "namespace Storefront.Billing.Application.Settings { internal sealed class BillingSettings { } }";
        const string mapSource = "namespace Storefront.Billing.Infrastructure.Persistence.Maps { internal sealed class InvoiceDocumentMap { } }";

        var voDiags = await RunAsync(
            voSource,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Domain/Invoices/ValueObjects/InvoiceNumber.cs",
            new RetiredBucketFolderAnalyzer()).ConfigureAwait(false);

        var settingsDiags = await RunAsync(
            settingsSource,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Application/Settings/BillingSettings.cs",
            new RetiredBucketFolderAnalyzer()).ConfigureAwait(false);

        var mapDiags = await RunAsync(
            mapSource,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Infrastructure/Persistence/Maps/InvoiceDocumentMap.cs",
            new RetiredBucketFolderAnalyzer()).ConfigureAwait(false);

        var conceptDiags = await RunAsync(
            voSource,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Domain/Invoices/InvoiceLine/InvoiceLine.cs",
            new RetiredBucketFolderAnalyzer()).ConfigureAwait(false);

        Expect.That(voDiags.Count(d => d.Id == "LS2103")).IsEqualTo(1);
        Expect.That(settingsDiags.Count(d => d.Id == "LS2103")).IsEqualTo(1);
        Expect.That(mapDiags.Count(d => d.Id == "LS2103")).IsEqualTo(1);
        Expect.That(conceptDiags.Count(d => d.Id == "LS2103")).IsEqualTo(0);
    }

    /// <summary>Verifies LS2104 requires public sealed *Options classes with public const string SectionName under Options/.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2104_EnforcesModuleOptionsContractAsync()
    {
        const string badOptions = """
            namespace Storefront.Billing.Options
            {
                internal sealed class BillingOptions
                {
                    public string Currency { get; init; } = "EUR";
                }
            }
            """;

        const string missingSection = """
            namespace Storefront.Billing.Options
            {
                public sealed class BillingOptions
                {
                    public string Currency { get; init; } = "EUR";
                }
            }
            """;

        const string goodOptions = """
            namespace Storefront.Billing.Options
            {
                public sealed class BillingOptions
                {
                    public const string SectionName = "Billing";
                    public string Currency { get; init; } = "EUR";
                }
            }
            """;

        var badDiags = await RunAsync(
            badOptions,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Options/BillingOptions.cs",
            new ModuleOptionsContractAnalyzer()).ConfigureAwait(false);

        var missingDiags = await RunAsync(
            missingSection,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Options/BillingOptions.cs",
            new ModuleOptionsContractAnalyzer()).ConfigureAwait(false);

        var goodDiags = await RunAsync(
            goodOptions,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Options/BillingOptions.cs",
            new ModuleOptionsContractAnalyzer()).ConfigureAwait(false);

        Expect.That(badDiags.Count(d => d.Id == "LS2104")).IsEqualTo(1);
        Expect.That(missingDiags.Count(d => d.Id == "LS2104")).IsEqualTo(1);
        Expect.That(goodDiags.Count(d => d.Id == "LS2104")).IsEqualTo(0);
    }

    /// <summary>Verifies LS2105 rejects concrete payment vendor names in Domain and Application while allowing them in Infrastructure.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2105_FlagsPaymentVendorsInCoreAndAllowsInfrastructureAdaptersAsync()
    {
        const string leakyDomain = """
            namespace Storefront.Billing.Domain.Subscriptions
            {
                internal sealed record StripeSubscriptionReference { public string CustomerId { get; init; } = string.Empty; }
            }
            """;

        const string cleanDomain = """
            namespace Storefront.Billing.Domain.Subscriptions
            {
                internal sealed record ExternalSubscriptionReference { public string CustomerId { get; init; } = string.Empty; }
            }
            """;

        var domainDiags = await RunAsync(
            leakyDomain,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Domain/Subscriptions/StripeSubscriptionReference.cs",
            new ProviderAgnosticCoreAnalyzer()).ConfigureAwait(false);

        var cleanDiags = await RunAsync(
            cleanDomain,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Domain/Subscriptions/ExternalSubscriptionReference.cs",
            new ProviderAgnosticCoreAnalyzer()).ConfigureAwait(false);

        var infraDiags = await RunAsync(
            leakyDomain,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Infrastructure/Payments/StripeSubscriptionReference.cs",
            new ProviderAgnosticCoreAnalyzer()).ConfigureAwait(false);

        Expect.That(domainDiags.Count(d => d.Id == "LS2105")).IsEqualTo(1);
        Expect.That(cleanDiags.Count(d => d.Id == "LS2105")).IsEqualTo(0);
        Expect.That(infraDiags.Count(d => d.Id == "LS2105")).IsEqualTo(0);
    }

    /// <summary>Verifies modernized Domain rules: stateless aggregate passes LS1003, hand-written exception in Domain/Invoices/Exceptions passes LS1006, required/init event passes LS1007, public VO ctor fails LS1015, and polymorphic union passes LS1025.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task ModernizedV1DomainRulesMatchReferenceBlueprintAsync()
    {
        const string statelessAggregate = StubContracts + """
            namespace Storefront.Billing.Domain.MonthlyUsages
            {
                using Storefront.Kernel.Domain;
                internal sealed class MonthlyUsage : AggregateRoot<string> { }
            }
            """;

        const string handwrittenException = StubContracts + """
            namespace Storefront.Billing.Domain.Invoices.Exceptions
            {
                using Storefront.Kernel.Domain;
                internal sealed class InvoicePartyAddressRequiredDomainException : DomainException
                {
                    public InvoicePartyAddressRequiredDomainException() : base("Required") { }
                    public override string Code => "billing.invoice_party_address_required";
                }
            }
            """;

        const string initOnlyEvent = StubContracts + """
            namespace Storefront.Billing.Domain.Invoices.Events
            {
                using Storefront.Kernel.Domain;
                internal sealed class InvoiceIssuedDomainEvent : IDomainEvent
                {
                    public required string Number { get; init; }
                }
            }
            """;

        const string publicCtorValueObject = StubContracts + """
            namespace Storefront.Billing.Domain.Invoices
            {
                using Storefront.Kernel.Domain;
                internal sealed record InvoiceNumber : IValueObject
                {
                    public InvoiceNumber(string value) { Value = value; }
                    public string Value { get; }
                }
            }
            """;

        const string polymorphicUnion = StubContracts + """
            namespace Storefront.Billing.Domain.Invoices.InvoiceLine
            {
                using Storefront.Kernel.Domain;
                internal abstract record InvoiceLine : IValueObject { }
                internal sealed record InvoiceLineSubscription : InvoiceLine
                {
                    private InvoiceLineSubscription(int quantity) { Quantity = quantity; }
                    public int Quantity { get; }
                    public static InvoiceLineSubscription Create(int quantity) => new(quantity);
                }
            }
            """;

        var ls1003 = await RunAsync(
            statelessAggregate,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Domain/MonthlyUsages/MonthlyUsage.cs",
            new AggregateStateAnalyzer()).ConfigureAwait(false);

        var ls1006 = await RunAsync(
            handwrittenException,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Domain/Invoices/Exceptions/InvoicePartyAddressRequiredDomainException.cs",
            new DomainExceptionAnalyzer()).ConfigureAwait(false);

        var ls1007 = await RunAsync(
            initOnlyEvent,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Domain/Invoices/Events/InvoiceIssuedDomainEvent.cs",
            new DomainEventAnalyzer()).ConfigureAwait(false);

        var ls1015 = await RunAsync(
            publicCtorValueObject,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Domain/Invoices/InvoiceNumber.cs",
            new AggregateMutationAnalyzer()).ConfigureAwait(false);

        var ls1025 = await RunAsync(
            polymorphicUnion,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Domain/Invoices/InvoiceLine/InvoiceLine.cs",
            new ClosedSetContractAnalyzer()).ConfigureAwait(false);

        Expect.That(ls1003.Count(d => d.Id == "LS1003")).IsEqualTo(0);
        Expect.That(ls1006.Count(d => d.Id == "LS1006")).IsEqualTo(0);
        Expect.That(ls1007.Count(d => d.Id == "LS1007")).IsEqualTo(0);
        Expect.That(ls1015.Count(d => d.Id == "LS1015")).IsEqualTo(1);
        Expect.That(ls1025.Count(d => d.Id == "LS1025")).IsEqualTo(0);
    }

    /// <summary>Verifies colocated *.Verification assemblies under Modules/ classify as Test and flat aggregate-first Application files pass LS5017.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task ColocatedVerificationAndFlatAggregateApplicationAreRecognizedAsync()
    {
        var layer = ArchitectureLayerResolver.FileLayer(
            "/repo/apps/api/Modules/Billing/Storefront.Billing.Verification/Plans/PlanLifecycleVerification.cs",
            "Storefront.Billing.Verification",
            declared: null);
        Expect.That(layer).IsEqualTo(ArchitectureLayer.Test);

        const string flatCommand = """
            namespace Storefront.Billing.Application.Plans.DraftPlan
            {
                internal sealed class DraftPlanCommand { }
                internal sealed class DraftPlanCommandResult { }
            }
            """;

        var diagnostics = await RunAsync(
            flatCommand,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Application/Plans/DraftPlan/DraftPlanCommand.cs",
            new UnclassifiedApplicationRoleAnalyzer()).ConfigureAwait(false);

        Expect.That(diagnostics.Count(d => d.Id == "LS5017")).IsEqualTo(0);
    }

    private static async Task<ImmutableArray<Diagnostic>> RunAsync(
        string source,
        string path,
        DiagnosticAnalyzer analyzer)
    {
        var tree = CSharpSyntaxTree.ParseText(source, path: path);
        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var references = new[]
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Task).Assembly.Location),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Runtime.dll")),
        };
        var compilation = CSharpCompilation.Create(
            "Storefront.Billing",
            [tree],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var withAnalyzers = compilation.WithAnalyzers([analyzer]);
        return await withAnalyzers.GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);
    }
}
