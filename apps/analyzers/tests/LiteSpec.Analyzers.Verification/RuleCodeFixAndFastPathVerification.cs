using System.Collections.Immutable;
using LiteSpec.Analyzers.CodeFixes;
using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Rules.Layers.Architecture;
using LiteSpec.Analyzers.Rules.Layers.Infrastructure;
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

    private static async Task<ImmutableArray<Diagnostic>> RunAnalyzersAsync(
        (string Source, string Path)[] files,
        DiagnosticAnalyzer analyzer)
    {
        var trees = files.Select(f => CSharpSyntaxTree.ParseText(f.Source, path: f.Path)).ToArray();
        var compilation = CSharpCompilation.Create(
            "Storefront.Billing",
            trees,
            MetadataReferences(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var withAnalyzers = compilation.WithAnalyzers([analyzer]);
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
