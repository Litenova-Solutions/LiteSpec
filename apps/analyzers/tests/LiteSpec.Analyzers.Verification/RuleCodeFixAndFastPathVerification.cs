using System.Collections.Immutable;
using LiteSpec.Analyzers.CodeFixes;
using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Rules.Layers.Architecture;
using LiteSpec.Analyzers.Rules.Layers.Infrastructure;
using LiteSpec.Analyzers.Rules.Layers.Naming;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.Verification;

/// <summary>
///     Verifies the new v1 CodeFix providers (LS2104, LS2076, LS1011) and ensures the
///     speed-optimized boundary analyzers keep zero false negatives.
/// </summary>
public sealed class RuleCodeFixAndFastPathVerification
{
    /// <summary>Verifies <see cref="FixModuleOptionsContractCodeFixProvider"/> fixes LS2104 to pass cleanly.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2104_CodeFixDeclaresPublicSealedAndSectionNameAsync()
    {
        const string source = """
            namespace Storefront.Billing.Options;

            internal class BillingOptions
            {
                public int TimeoutSeconds { get; init; } = 30;
            }
            """;

        const string path = "/repo/apps/api/Modules/Billing/Storefront.Billing/Options/BillingOptions.cs";
        var fixedText = await ApplyFirstCodeFixAsync(
            source,
            path,
            new ModuleOptionsContractAnalyzer(),
            new FixModuleOptionsContractCodeFixProvider(),
            "LS2104").ConfigureAwait(false);

        Expect.That(fixedText.Contains("public sealed class BillingOptions", StringComparison.Ordinal)).IsTrue();
        Expect.That(fixedText.Contains("public const string SectionName = \"Billing\";", StringComparison.Ordinal)).IsTrue();

        var after = await RunAnalyzersAsync([(fixedText, path)], new ModuleOptionsContractAnalyzer()).ConfigureAwait(false);
        Expect.That(after.Count(d => d.Id == "LS2104")).IsEqualTo(0);
    }

    /// <summary>Verifies <see cref="ReplaceInvalidOperationWithUnreachableCodeFixProvider"/> fixes LS2076 to pass cleanly.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2076_CodeFixReplacesInvalidOperationWithUnreachableAsync()
    {
        const string source = """
            using System;

            namespace Storefront.Billing.Application.Plans.DraftPlan;

            internal sealed class DraftPlanCommandHandler
            {
                public string Map(int kind) => kind switch
                {
                    1 => "ok",
                    _ => throw new InvalidOperationException("Unexpected kind."),
                };
            }
            """;

        const string path = "/repo/apps/api/Modules/Billing/Storefront.Billing/Application/Plans/DraftPlan/DraftPlanCommandHandler.cs";
        var fixedText = await ApplyFirstCodeFixAsync(
            source,
            path,
            new ApplicationImperativeLeakAnalyzer(),
            new ReplaceInvalidOperationWithUnreachableCodeFixProvider(),
            "LS2076").ConfigureAwait(false);

        Expect.That(fixedText.Contains("using System.Diagnostics;", StringComparison.Ordinal)).IsTrue();
        Expect.That(fixedText.Contains("new UnreachableException(", StringComparison.Ordinal)).IsTrue();
        Expect.That(fixedText.Contains("InvalidOperationException", StringComparison.Ordinal)).IsFalse();

        var after = await RunAnalyzersAsync([(fixedText, path)], new ApplicationImperativeLeakAnalyzer()).ConfigureAwait(false);
        Expect.That(after.Count(d => d.Id == "LS2076")).IsEqualTo(0);
    }

    /// <summary>Verifies <see cref="FormatMultiLineSummaryCodeFixProvider"/> inserts a clean multi-line XML summary scaffold for LS1011.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1011_CodeFixInsertsMultiLineSummaryScaffoldAsync()
    {
        const string source = """
            namespace Storefront.Billing.Domain.Invoices;

            public sealed class InvoiceNumber
            {
                /// <summary>
                ///     Gets the formatted value.
                /// </summary>
                public string Value { get; init; } = string.Empty;
            }
            """;

        const string path = "/repo/apps/api/Modules/Billing/Storefront.Billing/Domain/Invoices/InvoiceNumber.cs";
        var fixedText = await ApplyFirstCodeFixAsync(
            source,
            path,
            new DomainDocumentationAnalyzer(),
            new FormatMultiLineSummaryCodeFixProvider(),
            "LS1011").ConfigureAwait(false);

        Expect.That(fixedText.Contains("/// <summary>\n///     Describes <see cref=\"InvoiceNumber\" />.\n/// </summary>", StringComparison.Ordinal)
            || fixedText.Contains("/// <summary>\r\n///     Describes <see cref=\"InvoiceNumber\" />.\r\n/// </summary>", StringComparison.Ordinal)).IsTrue();

        var after = await RunAnalyzersAsync([(fixedText, path)], new DomainDocumentationAnalyzer()).ConfigureAwait(false);
        Expect.That(after.Count(d => d.Id == "LS1011")).IsEqualTo(0);
    }

    /// <summary>Verifies the optimized LS2022 fast path still catches both direct and aliased <c>IEventMediator</c> calls.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task OptimizedAnalyzers_LS2022_StillCatchesDirectAndAliasedEventPublishAsync()
    {
        const string contracts = """
            using System.Threading;
            using System.Threading.Tasks;

            namespace LiteBus.Events.Abstractions
            {
                public interface IEventMediator
                {
                    Task PublishAsync(object message, CancellationToken ct = default);
                }
            }
            """;

        const string directHandler = """
            using LiteBus.Events.Abstractions;

            namespace Storefront.Billing.Application.Plans.DraftPlan;

            internal sealed class DraftPlanCommandHandler(IEventMediator events)
            {
                public void Run() => _ = events.PublishAsync(new object());
            }
            """;

        const string aliasedHandler = """
            using Publisher = LiteBus.Events.Abstractions.IEventMediator;

            namespace Storefront.Billing.Application.Plans.ArchivePlan;

            internal sealed class ArchivePlanCommandHandler(Publisher events)
            {
                public void Run() => _ = events.PublishAsync(new object());
            }
            """;

        var directDiags = await RunAnalyzersAsync(
            [
                (contracts, "/repo/apps/api/Kernel/Contracts.cs"),
                (directHandler, "/repo/apps/api/Modules/Billing/Storefront.Billing/Application/Plans/DraftPlan/DraftPlanCommandHandler.cs"),
            ],
            new EventPublishedByUserCodeAnalyzer()).ConfigureAwait(false);

        var aliasedDiags = await RunAnalyzersAsync(
            [
                (contracts, "/repo/apps/api/Kernel/Contracts.cs"),
                (aliasedHandler, "/repo/apps/api/Modules/Billing/Storefront.Billing/Application/Plans/ArchivePlan/ArchivePlanCommandHandler.cs"),
            ],
            new EventPublishedByUserCodeAnalyzer()).ConfigureAwait(false);

        Expect.That(directDiags.Any(d => d.Id == "LS2022")).IsTrue();
        Expect.That(aliasedDiags.Any(d => d.Id == "LS2022")).IsTrue();
    }

    /// <summary>Verifies the optimized LS2018, LS2019, and LS2020 fast paths still catch layer, use-case, and module boundary violations.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task OptimizedAnalyzers_BoundaryChecksStillReportRealViolationsAsync()
    {
        const string infraType = """
            namespace Storefront.Billing.Infrastructure.Persistence;
            internal sealed class BillingDocumentStore { }
            """;

        const string applicationLayerViolation = """
            using Storefront.Billing.Infrastructure.Persistence;
            namespace Storefront.Billing.Application.Plans.DraftPlan;
            internal sealed class DraftPlanCommandHandler
            {
                internal BillingDocumentStore? Store { get; init; }
            }
            """;

        const string otherUseCase = """
            namespace Storefront.Billing.Application.Plans.ArchivePlan;
            internal sealed class ArchivePlanCommand { }
            """;

        const string useCaseViolation = """
            using Storefront.Billing.Application.Plans.ArchivePlan;
            namespace Storefront.Billing.Application.Plans.DraftPlan;
            internal sealed class DraftPlanCommandHandler
            {
                public ArchivePlanCommand Create() => new();
            }
            """;

        const string foreignModuleDomain = """
            namespace Storefront.Catalog.Domain.Events;
            public sealed class EventRecord { }
            """;

        const string moduleViolation = """
            using Storefront.Catalog.Domain.Events;
            namespace Storefront.Billing.Application.Plans.DraftPlan;
            internal sealed class DraftPlanCommandHandler
            {
                public EventRecord? Foreign { get; init; }
            }
            """;

        var layerDiags = await RunAnalyzersAsync(
            [
                (infraType, "/repo/apps/api/Modules/Billing/Storefront.Billing/Infrastructure/Persistence/BillingDocumentStore.cs"),
                (applicationLayerViolation, "/repo/apps/api/Modules/Billing/Storefront.Billing/Application/Plans/DraftPlan/DraftPlanCommandHandler.cs"),
            ],
            new LayerDirectionAnalyzer()).ConfigureAwait(false);

        var useCaseDiags = await RunAnalyzersAsync(
            [
                (otherUseCase, "/repo/apps/api/Modules/Billing/Storefront.Billing/Application/Plans/ArchivePlan/ArchivePlanCommand.cs"),
                (useCaseViolation, "/repo/apps/api/Modules/Billing/Storefront.Billing/Application/Plans/DraftPlan/DraftPlanCommandHandler.cs"),
            ],
            new UseCaseIsolationAnalyzer()).ConfigureAwait(false);

        var moduleDiags = await RunAnalyzersAsync(
            [
                (foreignModuleDomain, "/repo/apps/api/Modules/Catalog/Storefront.Catalog/Domain/Events/EventRecord.cs"),
                (moduleViolation, "/repo/apps/api/Modules/Billing/Storefront.Billing/Application/Plans/DraftPlan/DraftPlanCommandHandler.cs"),
            ],
            new ModuleBoundaryAnalyzer()).ConfigureAwait(false);

        Expect.That(layerDiags.Any(d => d.Id == "LS2018")).IsTrue();
        Expect.That(useCaseDiags.Any(d => d.Id == "LS2019")).IsTrue();
        Expect.That(moduleDiags.Any(d => d.Id == "LS2020")).IsTrue();
    }

    /// <summary>Verifies LS2020 handles CompilationReference like PortableExecutableReference: exempting Rulebooks and non-Modules projects while still flagging Modules types outside Contracts.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task ModuleBoundary_CompilationReferenceExemptsNonModulesAndStillCatchesModulesAsync()
    {
        var baseRefs = MetadataReferences();
        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary);

        const string regulationSource = """
            namespace Storefront.Regulations.Tax;
            public sealed class TaxRateRule { }
            """;

        const string supportSource = """
            namespace Storefront.Support.Formatting;
            public sealed class CurrencyFormatter { }
            """;

        const string catalogDomainSource = """
            namespace Storefront.Catalog.Domain.Products;
            public sealed class ProductAggregate { }
            """;

        var regulationsCompilation = CSharpCompilation.Create(
            "Storefront.Regulations",
            [CSharpSyntaxTree.ParseText(regulationSource, path: "/repo/apps/api/Rulebooks/Regulations/Storefront.Regulations/Tax/TaxRateRule.cs")],
            baseRefs,
            options);

        var supportCompilation = CSharpCompilation.Create(
            "Storefront.Support",
            [CSharpSyntaxTree.ParseText(supportSource, path: "/repo/apps/api/Libraries/Storefront.Support/Formatting/CurrencyFormatter.cs")],
            baseRefs,
            options);

        var catalogCompilation = CSharpCompilation.Create(
            "Storefront.Catalog",
            [CSharpSyntaxTree.ParseText(catalogDomainSource, path: "/repo/apps/api/Modules/Catalog/Storefront.Catalog/Domain/Products/ProductAggregate.cs")],
            baseRefs,
            options);

        const string taxesUsingRegulations = """
            using Storefront.Regulations.Tax;
            namespace Storefront.Taxes.Application.Rates;
            internal sealed class CalculateTaxHandler
            {
                public TaxRateRule? Rule { get; init; }
            }
            """;

        const string taxesUsingSupport = """
            using Storefront.Support.Formatting;
            namespace Storefront.Taxes.Application.Rates;
            internal sealed class FormatTaxHandler
            {
                public CurrencyFormatter? Formatter { get; init; }
            }
            """;

        const string taxesUsingCatalogDomain = """
            using Storefront.Catalog.Domain.Products;
            namespace Storefront.Taxes.Application.Rates;
            internal sealed class InspectProductHandler
            {
                public ProductAggregate? Product { get; init; }
            }
            """;

        var regulationDiags = await RunAnalyzersAsync(
            [(taxesUsingRegulations, "/repo/apps/api/Modules/Taxes/Storefront.Taxes/Application/Rates/CalculateTaxHandler.cs")],
            [new ModuleBoundaryAnalyzer()],
            assemblyName: "Storefront.Taxes",
            extraReferences: [regulationsCompilation.ToMetadataReference()]).ConfigureAwait(false);

        var supportDiags = await RunAnalyzersAsync(
            [(taxesUsingSupport, "/repo/apps/api/Modules/Taxes/Storefront.Taxes/Application/Rates/FormatTaxHandler.cs")],
            [new ModuleBoundaryAnalyzer()],
            assemblyName: "Storefront.Taxes",
            extraReferences: [supportCompilation.ToMetadataReference()]).ConfigureAwait(false);

        var catalogDiags = await RunAnalyzersAsync(
            [(taxesUsingCatalogDomain, "/repo/apps/api/Modules/Taxes/Storefront.Taxes/Application/Rates/InspectProductHandler.cs")],
            [new ModuleBoundaryAnalyzer()],
            assemblyName: "Storefront.Taxes",
            extraReferences: [catalogCompilation.ToMetadataReference()]).ConfigureAwait(false);

        Expect.That(regulationDiags.Any(d => d.Id == "LS2020")).IsFalse();
        Expect.That(supportDiags.Any(d => d.Id == "LS2020")).IsFalse();
        Expect.That(catalogDiags.Any(d => d.Id == "LS2020")).IsTrue();
    }

    /// <summary>Verifies that <c>ModuleApi/</c> adapters and <c>*.Contracts</c> operations pass cleanly when cohesive and fail loud on boundary violations.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task ModuleApiAndOperationContracts_EnforceCohesiveBoundaryRulesAsync()
    {
        const string liteBusStubs = """
            using System.Threading;
            using System.Threading.Tasks;

            namespace LiteBus.Messaging.Abstractions
            {
                public interface IMessage { }
                public interface IReadOnlyMessage : IMessage { }
                public interface IProducesResult<out TResult> : IMessage { }
                public interface IAsyncMessageHandler<in TMessage, TResult>
                {
                    Task<TResult> HandleAsync(TMessage message, CancellationToken cancellationToken = default);
                }
                public interface IMessageMediator { }
            }

            namespace LiteBus.Commands.Abstractions
            {
                public interface ICommand<TResult> { }
                public interface ICommandHandler<in TCommand, TResult> { }
                public interface ICommandMediator
                {
                    Task<TResult> SendAsync<TResult>(ICommand<TResult> command, CancellationToken ct = default);
                }
            }
            """;

        const string billingReadOperation = """
            using LiteBus.Messaging.Abstractions;
            namespace Storefront.Billing.Contracts.Subscriptions.ReadEntitlements;
            public sealed class ReadEntitlementsOperation : IReadOnlyMessage, IProducesResult<ReadEntitlementsOperationResult> { }
            """;

        const string billingReadResult = """
            namespace Storefront.Billing.Contracts.Subscriptions.ReadEntitlements;
            public sealed class ReadEntitlementsOperationResult { }
            """;

        const string billingWriteOperation = """
            using LiteBus.Messaging.Abstractions;
            namespace Storefront.Billing.Contracts.MonthlyUsages.RecordUsage;
            public sealed class RecordUsageOperation : IProducesResult<RecordUsageOperationResult> { }
            """;

        const string billingWriteResult = """
            namespace Storefront.Billing.Contracts.MonthlyUsages.RecordUsage;
            public sealed class RecordUsageOperationResult { }
            """;

        const string internalCommand = """
            using LiteBus.Commands.Abstractions;
            namespace Storefront.Billing.Application.MonthlyUsages.RecordUsage;
            internal sealed class RecordUsageCommand : ICommand<RecordUsageCommandResult> { }
            internal sealed class RecordUsageCommandResult { }
            """;

        const string otherUseCaseCommand = """
            using LiteBus.Commands.Abstractions;
            namespace Storefront.Billing.Application.Plans.DraftPlan;
            internal sealed class DraftPlanCommand : ICommand<DraftPlanCommandResult> { }
            internal sealed class DraftPlanCommandResult { }
            """;

        const string validModuleApiHandler = """
            using System.Threading;
            using System.Threading.Tasks;
            using LiteBus.Commands.Abstractions;
            using LiteBus.Messaging.Abstractions;
            using Storefront.Billing.Application.MonthlyUsages.RecordUsage;
            using Storefront.Billing.Contracts.MonthlyUsages.RecordUsage;

            namespace Storefront.Billing.ModuleApi.MonthlyUsages.RecordUsage;

            internal sealed class RecordUsageOperationHandler(ICommandMediator commands)
                : IAsyncMessageHandler<RecordUsageOperation, RecordUsageOperationResult>
            {
                public async Task<RecordUsageOperationResult> HandleAsync(
                    RecordUsageOperation message,
                    CancellationToken cancellationToken = default)
                {
                    var result = await commands.SendAsync(new RecordUsageCommand(), cancellationToken);
                    _ = result;
                    return new RecordUsageOperationResult();
                }
            }
            """;

        const string validCrossModuleReader = """
            using LiteBus.Commands.Abstractions;
            using LiteBus.Messaging.Abstractions;
            using Storefront.Billing.Contracts.Subscriptions.ReadEntitlements;

            namespace Storefront.Sales.Application.Orders.PlaceOrder;

            internal sealed class PlaceOrderCommand : ICommand<PlaceOrderCommandResult> { }
            internal sealed class PlaceOrderCommandResult { }

            internal sealed class PlaceOrderCommandHandler(IMessageMediator mediator)
                : ICommandHandler<PlaceOrderCommand, PlaceOrderCommandResult>
            {
                public ReadEntitlementsOperation Build()
                {
                    _ = mediator;
                    return new ReadEntitlementsOperation();
                }
            }
            """;

        const string illegalCrossModuleWriter = """
            using LiteBus.Commands.Abstractions;
            using Storefront.Billing.Contracts.MonthlyUsages.RecordUsage;

            namespace Storefront.Sales.Application.Orders.ConfirmOrder;

            internal sealed class ConfirmOrderCommand : ICommand<ConfirmOrderCommandResult> { }
            internal sealed class ConfirmOrderCommandResult { }

            internal sealed class ConfirmOrderCommandHandler
                : ICommandHandler<ConfirmOrderCommand, ConfirmOrderCommandResult>
            {
                public RecordUsageOperation Build() => new();
            }
            """;

        const string illegalModuleApiViolation = """
            using System.Threading;
            using System.Threading.Tasks;
            using LiteBus.Messaging.Abstractions;
            using Storefront.Billing.Application.Plans.DraftPlan;
            using Storefront.Billing.Contracts.MonthlyUsages.RecordUsage;

            namespace Storefront.Billing.ModuleApi.MonthlyUsages.RecordUsage;

            public class BadAdapter
                : IAsyncMessageHandler<RecordUsageOperation, RecordUsageOperationResult>
            {
                public Task<RecordUsageOperationResult> HandleAsync(
                    RecordUsageOperation message,
                    CancellationToken cancellationToken = default)
                {
                    _ = new DraftPlanCommand();
                    return Task.FromResult(new RecordUsageOperationResult());
                }
            }
            """;

        const string mismatchedOperationResult = """
            using LiteBus.Messaging.Abstractions;
            namespace Storefront.Billing.Contracts.Plans.LookupPlan;
            public sealed class LookupPlanOperation : IReadOnlyMessage, IProducesResult<LookupPlanDto> { }
            public sealed class LookupPlanDto { }
            """;

        DiagnosticAnalyzer[] validSuite =
        [
            new LayerDirectionAnalyzer(),
            new UseCaseIsolationAnalyzer(),
            new ImplementationVisibilityAnalyzer(),
            new HandlerNamingAnalyzer(),
            new ResultNamingAnalyzer(),
            new MessageSentOutsideEntryPointAnalyzer(),
            new ModuleVisibilityAnalyzer(),
            new ArchitecturalSuffixAnalyzer(),
            new ModuleContractsAnalyzer(),
        ];

        var validBillingDiags = await RunAnalyzersAsync(
            [
                (liteBusStubs, "/repo/apps/api/Kernel/LiteBusStubs.cs"),
                (billingReadOperation, "/repo/apps/api/Modules/Billing/Storefront.Billing.Contracts/Subscriptions/ReadEntitlements/ReadEntitlementsOperation.cs"),
                (billingReadResult, "/repo/apps/api/Modules/Billing/Storefront.Billing.Contracts/Subscriptions/ReadEntitlements/ReadEntitlementsOperationResult.cs"),
                (billingWriteOperation, "/repo/apps/api/Modules/Billing/Storefront.Billing.Contracts/MonthlyUsages/RecordUsage/RecordUsageOperation.cs"),
                (billingWriteResult, "/repo/apps/api/Modules/Billing/Storefront.Billing.Contracts/MonthlyUsages/RecordUsage/RecordUsageOperationResult.cs"),
                (internalCommand, "/repo/apps/api/Modules/Billing/Storefront.Billing/Application/MonthlyUsages/RecordUsage/RecordUsageCommand.cs"),
                (validModuleApiHandler, "/repo/apps/api/Modules/Billing/Storefront.Billing/ModuleApi/MonthlyUsages/RecordUsage/RecordUsageOperationHandler.cs"),
            ],
            validSuite).ConfigureAwait(false);

        Expect.That(validBillingDiags.Length).IsEqualTo(0);

        // Compile LiteBus stubs and Billing.Contracts as separate assemblies to verify real cross-project Sales -> Billing.Contracts rules.
        var liteBusCompilation = CSharpCompilation.Create(
            "LiteBus.Abstractions",
            [CSharpSyntaxTree.ParseText(liteBusStubs, path: "/repo/packages/LiteBus.Abstractions/Stubs.cs")],
            MetadataReferences(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var liteBusRef = liteBusCompilation.ToMetadataReference();

        var billingContractsCompilation = CSharpCompilation.Create(
            "Storefront.Billing.Contracts",
            [
                CSharpSyntaxTree.ParseText(billingReadOperation, path: "/repo/apps/api/Modules/Billing/Storefront.Billing.Contracts/Subscriptions/ReadEntitlements/ReadEntitlementsOperation.cs"),
                CSharpSyntaxTree.ParseText(billingReadResult, path: "/repo/apps/api/Modules/Billing/Storefront.Billing.Contracts/Subscriptions/ReadEntitlements/ReadEntitlementsOperationResult.cs"),
                CSharpSyntaxTree.ParseText(billingWriteOperation, path: "/repo/apps/api/Modules/Billing/Storefront.Billing.Contracts/MonthlyUsages/RecordUsage/RecordUsageOperation.cs"),
                CSharpSyntaxTree.ParseText(billingWriteResult, path: "/repo/apps/api/Modules/Billing/Storefront.Billing.Contracts/MonthlyUsages/RecordUsage/RecordUsageOperationResult.cs"),
            ],
            [.. MetadataReferences(), liteBusRef],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var validSalesDiags = await RunAnalyzersAsync(
            [
                (validCrossModuleReader, "/repo/apps/api/Modules/Sales/Storefront.Sales/Application/Orders/PlaceOrder/PlaceOrderCommandHandler.cs"),
            ],
            validSuite,
            assemblyName: "Storefront.Sales",
            extraReferences: [liteBusRef, billingContractsCompilation.ToMetadataReference()]).ConfigureAwait(false);

        Expect.That(validSalesDiags.Length).IsEqualTo(0);

        var illegalSalesDiags = await RunAnalyzersAsync(
            [
                (illegalCrossModuleWriter, "/repo/apps/api/Modules/Sales/Storefront.Sales/Application/Orders/ConfirmOrder/ConfirmOrderCommandHandler.cs"),
            ],
            validSuite,
            assemblyName: "Storefront.Sales",
            extraReferences: [liteBusRef, billingContractsCompilation.ToMetadataReference()]).ConfigureAwait(false);

        Expect.That(illegalSalesDiags.Any(d => d.Id == "LS2029")).IsTrue();

        var violationDiags = await RunAnalyzersAsync(
            [
                (liteBusStubs, "/repo/apps/api/Kernel/LiteBusStubs.cs"),
                (billingWriteOperation, "/repo/apps/api/Modules/Billing/Storefront.Billing.Contracts/MonthlyUsages/RecordUsage/RecordUsageOperation.cs"),
                (billingWriteResult, "/repo/apps/api/Modules/Billing/Storefront.Billing.Contracts/MonthlyUsages/RecordUsage/RecordUsageOperationResult.cs"),
                (otherUseCaseCommand, "/repo/apps/api/Modules/Billing/Storefront.Billing/Application/Plans/DraftPlan/DraftPlanCommand.cs"),
                (illegalModuleApiViolation, "/repo/apps/api/Modules/Billing/Storefront.Billing/ModuleApi/MonthlyUsages/RecordUsage/BadAdapter.cs"),
                (mismatchedOperationResult, "/repo/apps/api/Modules/Billing/Storefront.Billing.Contracts/Plans/LookupPlan/LookupPlanOperation.cs"),
            ],
            validSuite).ConfigureAwait(false);

        Expect.That(violationDiags.Any(d => d.Id == "LS2001")).IsTrue();
        Expect.That(violationDiags.Any(d => d.Id == "LS2005")).IsTrue();
        Expect.That(violationDiags.Any(d => d.Id == "LS2019")).IsTrue();
        Expect.That(violationDiags.Any(d => d.Id == "LS2042")).IsTrue();
    }

    private static async Task<string> ApplyFirstCodeFixAsync(
        string source,
        string path,
        DiagnosticAnalyzer analyzer,
        CodeFixProvider provider,
        string expectedDiagnosticId)
    {
        var diagnostics = await RunAnalyzersAsync([(source, path)], analyzer).ConfigureAwait(false);
        var diagnostic = diagnostics.FirstOrDefault(d => d.Id == expectedDiagnosticId);
        Expect.That(diagnostic).IsNotNull();

        using var workspace = new AdhocWorkspace();
        var projectId = ProjectId.CreateNewId();
        var documentId = DocumentId.CreateNewId(projectId);
        var solution = workspace.CurrentSolution
            .AddProject(projectId, "Storefront.Billing", "Storefront.Billing", LanguageNames.CSharp)
            .AddMetadataReferences(projectId, MetadataReferences())
            .AddDocument(documentId, Path.GetFileName(path), SourceText.From(source), filePath: path);
        var document = solution.GetDocument(documentId)!;

        var actions = new List<CodeAction>();
        var context = new CodeFixContext(
            document,
            diagnostic!,
            (action, _) => actions.Add(action),
            CancellationToken.None);

        await provider.RegisterCodeFixesAsync(context).ConfigureAwait(false);
        Expect.That(actions.Count >= 1).IsTrue();

        var operations = await actions[0].GetOperationsAsync(CancellationToken.None).ConfigureAwait(false);
        var applyOp = operations.OfType<ApplyChangesOperation>().FirstOrDefault();
        Expect.That(applyOp).IsNotNull();

        var updatedDocument = applyOp!.ChangedSolution.GetDocument(documentId)!;
        var updatedText = await updatedDocument.GetTextAsync().ConfigureAwait(false);
        return updatedText.ToString();
    }

    private static Task<ImmutableArray<Diagnostic>> RunAnalyzersAsync(
        (string Source, string Path)[] files,
        DiagnosticAnalyzer analyzer) =>
        RunAnalyzersAsync(files, [analyzer]);

    private static async Task<ImmutableArray<Diagnostic>> RunAnalyzersAsync(
        (string Source, string Path)[] files,
        DiagnosticAnalyzer[] analyzers,
        string assemblyName = "Storefront.Billing",
        MetadataReference[]? extraReferences = null)
    {
        var trees = files.Select(f => CSharpSyntaxTree.ParseText(f.Source, path: f.Path)).ToArray();
        var references = extraReferences is null
            ? MetadataReferences()
            : MetadataReferences().Concat(extraReferences).ToArray();
        var compilation = CSharpCompilation.Create(
            assemblyName,
            trees,
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var withAnalyzers = compilation.WithAnalyzers([.. analyzers]);
        return await withAnalyzers.GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);
    }

    private static MetadataReference[] MetadataReferences()
    {
        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        return
        [
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Task).Assembly.Location),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Runtime.dll")),
        ];
    }
}
