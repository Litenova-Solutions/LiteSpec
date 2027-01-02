using System.Collections.Immutable;
using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Rules.Layers.Architecture;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Verification;

/// <summary>
///     Verifies <c>LS1036</c>, <c>LS1037</c>, <c>LS1038</c>, <c>LS1039</c>, <c>LS2106</c>,
///     and <c>LS2107</c> aggregate-boundary and command-handler guardrail analyzers.
/// </summary>
public sealed class AggregateBoundaryGuardrailsVerification
{
    private const string SharedKernelStub = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;

        namespace Storefront.Kernel;

        public interface IEntity { }
        public interface IAggregateRoot : IEntity { }
        public interface IValueObject { }
        public interface IDomainState { string Code { get; } }
        public interface IDocumentMap<T> { }
        public interface ITableMap<T> { }
        public interface IWriteSession
        {
            Task StoreAsync<T>(T entity, CancellationToken cancellationToken);
        }
        public interface ICommandHandler<TCommand, TResult>
        {
            Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken);
        }
        public abstract class AggregateRoot<TId> : IAggregateRoot where TId : struct { public TId Id { get; protected set; } }
        public abstract class Entity<TId> : IEntity where TId : struct { public TId Id { get; protected set; } }
        public readonly record struct InvoiceId(Guid Value);
        public readonly record struct CreditNoteId(Guid Value);
        public readonly record struct ReceiptId(Guid Value);
        public readonly record struct ExpenseId(Guid Value);
        public readonly record struct JournalEntryId(Guid Value);
        """;

    /// <summary>Verifies LS1036 flags LSP throw guards and passive discriminators while allowing provenance fields and State projections.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1036_FlagsDiscriminatorSmellsAndAllowsProvenanceAndStateAsync()
    {
        const string badSource = """
            using System;
            using Storefront.Kernel;

            namespace Storefront.Invoicing.Domain.Invoices;

            internal sealed class Invoice : AggregateRoot<InvoiceId>
            {
                public string Kind { get; private set; } = "invoice";
                public string DocumentKind { get; private set; } = "standard";

                public void MarkPaid()
                {
                    if (Kind == "credit_note")
                    {
                        throw new InvalidOperationException("Credit notes cannot be paid.");
                    }
                }
            }
            """;

        const string goodSource = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.Receipts;

            internal abstract record ReceiptState : IDomainState { public abstract string Code { get; } }
            internal sealed record ReceiptDraftState : ReceiptState { public override string Code => "draft"; }
            internal sealed record ReceiptConfirmedState : ReceiptState { public override string Code => "confirmed"; }

            internal sealed class Receipt : AggregateRoot<ReceiptId>
            {
                public ReceiptState State { get; private set; } = new ReceiptDraftState();
                public string SourceKind { get; private set; } = "upload";
                public string Origin { get; private set; } = "web";
                public string Kind => State switch
                {
                    ReceiptDraftState => "draft",
                    ReceiptConfirmedState => "confirmed",
                    _ => throw new InvalidOperationException(),
                };

                public void Confirm() => State = new ReceiptConfirmedState();
            }
            """;

        var badDiags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Kernel.cs"),
                (badSource, "/repo/apps/api/Modules/Invoicing/Storefront.Invoicing/Domain/Invoices/Invoice.cs"),
            ],
            new AggregateDiscriminatorSmellAnalyzer(),
            "Storefront.Invoicing").ConfigureAwait(false);

        Expect.That(badDiags.Count(d => d.Id == "LS1036" && d.Severity == DiagnosticSeverity.Error)).IsEqualTo(2);

        var goodDiags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Kernel.cs"),
                (goodSource, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Receipts/Receipt.cs"),
            ],
            new AggregateDiscriminatorSmellAnalyzer(),
            "Storefront.Bookkeeping").ConfigureAwait(false);

        Expect.That(goodDiags.Count(d => d.Id == "LS1036")).IsEqualTo(0);
    }

    /// <summary>Verifies LS1037 flags mutating two aggregate types in one command handler while allowing two instances of the same type.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1037_EnforcesSingleMutatedAggregateTypePerCommandHandlerAsync()
    {
        const string domainSource = """
            using System.Threading;
            using System.Threading.Tasks;
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain;

            internal sealed class Receipt : AggregateRoot<ReceiptId> { }
            internal sealed class Expense : AggregateRoot<ExpenseId> { }
            internal sealed class JournalEntry : AggregateRoot<JournalEntryId> { }

            internal interface IReceiptRepository { Task StoreAsync(Receipt receipt, CancellationToken ct); }
            internal interface IExpenseRepository { Task StoreAsync(Expense expense, CancellationToken ct); }
            internal interface IJournalEntryRepository { Task StoreAsync(JournalEntry entry, CancellationToken ct); }
            """;

        const string badHandler = """
            using System.Threading;
            using System.Threading.Tasks;
            using Storefront.Kernel;
            using Storefront.Bookkeeping.Domain;

            namespace Storefront.Bookkeeping.Application.Receipts.ConfirmReceipt;

            internal sealed class ConfirmReceiptCommand { }
            internal sealed class ConfirmReceiptCommandResult { }

            internal sealed class ConfirmReceiptCommandHandler : ICommandHandler<ConfirmReceiptCommand, ConfirmReceiptCommandResult>
            {
                private readonly IReceiptRepository _receipts;
                private readonly IExpenseRepository _expenses;

                public ConfirmReceiptCommandHandler(IReceiptRepository receipts, IExpenseRepository expenses)
                {
                    _receipts = receipts;
                    _expenses = expenses;
                }

                public async Task<ConfirmReceiptCommandResult> HandleAsync(ConfirmReceiptCommand command, CancellationToken cancellationToken)
                {
                    await _receipts.StoreAsync(new Receipt(), cancellationToken);
                    await _expenses.StoreAsync(new Expense(), cancellationToken);
                    return new ConfirmReceiptCommandResult();
                }
            }
            """;

        const string goodReversalHandler = """
            using System.Threading;
            using System.Threading.Tasks;
            using Storefront.Kernel;
            using Storefront.Bookkeeping.Domain;

            namespace Storefront.Bookkeeping.Application.JournalEntries.ReverseEntry;

            internal sealed class ReverseEntryCommand { }
            internal sealed class ReverseEntryCommandResult { }

            internal sealed class ReverseEntryCommandHandler : ICommandHandler<ReverseEntryCommand, ReverseEntryCommandResult>
            {
                private readonly IJournalEntryRepository _entries;

                public ReverseEntryCommandHandler(IJournalEntryRepository entries) => _entries = entries;

                public async Task<ReverseEntryCommandResult> HandleAsync(ReverseEntryCommand command, CancellationToken cancellationToken)
                {
                    await _entries.StoreAsync(new JournalEntry(), cancellationToken);
                    await _entries.StoreAsync(new JournalEntry(), cancellationToken);
                    return new ReverseEntryCommandResult();
                }
            }
            """;

        var badDiags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Kernel.cs"),
                (domainSource, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Models.cs"),
                (badHandler, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Application/Receipts/ConfirmReceipt/ConfirmReceiptCommandHandler.cs"),
            ],
            new SingleAggregateMutationPerCommandAnalyzer(),
            "Storefront.Bookkeeping").ConfigureAwait(false);

        Expect.That(badDiags.Count(d => d.Id == "LS1037")).IsEqualTo(1);

        var goodDiags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Kernel.cs"),
                (domainSource, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Models.cs"),
                (goodReversalHandler, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Application/JournalEntries/ReverseEntry/ReverseEntryCommandHandler.cs"),
            ],
            new SingleAggregateMutationPerCommandAnalyzer(),
            "Storefront.Bookkeeping").ConfigureAwait(false);

        Expect.That(goodDiags.Count(d => d.Id == "LS1037")).IsEqualTo(0);
    }

    /// <summary>Verifies LS1038 flags non-BCL enums in Domain while allowing System enums like StringComparison and MidpointRounding.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1038_FlagsExternalEnumsAndAllowsBclEnumsAsync()
    {
        const string externalEnum = """
            namespace Storefront.Regulations;

            public enum SystemAccountRole
            {
                Bank,
                Cash,
            }
            """;

        const string badDomain = """
            using System;
            using System.Collections.Generic;
            using Storefront.Kernel;
            using Storefront.Regulations;

            namespace Storefront.Bookkeeping.Domain.Expenses;

            internal sealed class Expense : AggregateRoot<ExpenseId>
            {
                public SystemAccountRole Role { get; private set; }
                public IReadOnlyList<SystemAccountRole?> AllowedRoles { get; private set; } = [];
                public MidpointRounding Rounding { get; private set; } = MidpointRounding.ToEven;
                public StringComparison Comparison { get; private set; } = StringComparison.Ordinal;
            }
            """;

        var diags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Kernel.cs"),
                (externalEnum, "/repo/apps/api/Rulebooks/Storefront.Regulations/SystemAccountRole.cs"),
                (badDomain, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Expenses/Expense.cs"),
            ],
            new ExternalEnumInDomainAnalyzer(),
            "Storefront.Bookkeeping").ConfigureAwait(false);

        Expect.That(diags.Count(d => d.Id == "LS1038")).IsEqualTo(2);
    }

    /// <summary>Verifies LS1039 reports unreachable mutating aggregate methods when both Domain and Application files are present.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1039_FlagsUnreachableAggregateMutationsAndAllowsCalledOrReadOnlyMethodsAsync()
    {
        const string domainSource = """
            using Storefront.Kernel;

            namespace Storefront.Invoicing.Domain.Invoices;

            internal sealed class Invoice : AggregateRoot<InvoiceId>
            {
                public void MarkPaid() { }
                public void ArchiveLegacy() { }
                public void EnsureDraft() { }
                public string GetSummary() => "summary";
            }
            """;

        const string appSource = """
            using Storefront.Invoicing.Domain.Invoices;

            namespace Storefront.Invoicing.Application.Invoices.PayInvoice;

            internal sealed class PayInvoiceCommandHandler
            {
                public void Execute(Invoice invoice) => invoice.MarkPaid();
            }
            """;

        var diags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Kernel.cs"),
                (domainSource, "/repo/apps/api/Modules/Invoicing/Storefront.Invoicing/Domain/Invoices/Invoice.cs"),
                (appSource, "/repo/apps/api/Modules/Invoicing/Storefront.Invoicing/Application/Invoices/PayInvoice/PayInvoiceCommandHandler.cs"),
            ],
            new UnreachableAggregateMutationAnalyzer(),
            "Storefront.Invoicing").ConfigureAwait(false);

        Expect.That(diags.Count(d => d.Id == "LS1039")).IsEqualTo(1);
        Expect.That(diags.Single(d => d.Id == "LS1039").GetMessage()).Contains("ArchiveLegacy");

        var domainOnlyDiags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Kernel.cs"),
                (domainSource, "/repo/apps/api/Modules/Invoicing/Storefront.Invoicing/Domain/Invoices/Invoice.cs"),
            ],
            new UnreachableAggregateMutationAnalyzer(),
            "Storefront.Invoicing").ConfigureAwait(false);

        Expect.That(domainOnlyDiags.Count(d => d.Id == "LS1039")).IsEqualTo(0);
    }

    /// <summary>Verifies LS2106 forbids IDocumentMap, ITableMap, and entities in Host projects while allowing them in module Persistence folders.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2106_FlagsPersistenceMapsAndEntitiesInHostsAndAllowsModulesAsync()
    {
        const string hostSource = """
            using Storefront.Kernel;

            namespace Storefront.WebApi.Persistence;

            internal sealed class Order { }
            internal sealed class OrderDocumentMap : IDocumentMap<Order> { }
            internal sealed class HostEntity : AggregateRoot<InvoiceId> { }
            """;

        var hostDiags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Kernel.cs"),
                (hostSource, "/repo/apps/api/Hosts/Storefront.WebApi/Persistence/OrderDocumentMap.cs"),
            ],
            new HostDomainPersistenceAnalyzer(),
            "Storefront.WebApi").ConfigureAwait(false);

        Expect.That(hostDiags.Count(d => d.Id == "LS2106")).IsEqualTo(2);

        var moduleDiags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Kernel.cs"),
                (hostSource, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Infrastructure/Persistence/Orders/OrderDocumentMap.cs"),
            ],
            new HostDomainPersistenceAnalyzer(),
            "Storefront.Ordering").ConfigureAwait(false);

        Expect.That(moduleDiags.Count(d => d.Id == "LS2106")).IsEqualTo(0);
    }

    /// <summary>Verifies LS2107 flags command handlers switching on a discriminator across 3+ distinct aggregate mutations.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2107_FlagsCommandDiscriminatorDispatchAndAllowsSmallBranchesAsync()
    {
        const string domainSource = """
            using Storefront.Kernel;

            namespace Storefront.Invoicing.Domain.Invoices;

            internal sealed class Invoice : AggregateRoot<InvoiceId>
            {
                public void Confirm() { }
                public void Cancel() { }
                public void MarkPaid() { }
            }
            """;

        const string badHandler = """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using Storefront.Kernel;
            using Storefront.Invoicing.Domain.Invoices;

            namespace Storefront.Invoicing.Application.Invoices.UpdateInvoice;

            internal sealed class UpdateInvoiceCommand { public string Action { get; init; } = ""; }
            internal sealed class UpdateInvoiceCommandResult { }

            internal sealed class UpdateInvoiceCommandHandler : ICommandHandler<UpdateInvoiceCommand, UpdateInvoiceCommandResult>
            {
                public Task<UpdateInvoiceCommandResult> HandleAsync(UpdateInvoiceCommand command, CancellationToken cancellationToken)
                {
                    var invoice = new Invoice();
                    switch (command.Action)
                    {
                        case "confirm":
                            invoice.Confirm();
                            break;
                        case "cancel":
                            invoice.Cancel();
                            break;
                        case "pay":
                            invoice.MarkPaid();
                            break;
                        default:
                            throw new InvalidOperationException();
                    }

                    return Task.FromResult(new UpdateInvoiceCommandResult());
                }
            }
            """;

        const string goodHandler = """
            using System.Threading;
            using System.Threading.Tasks;
            using Storefront.Kernel;
            using Storefront.Invoicing.Domain.Invoices;

            namespace Storefront.Invoicing.Application.Invoices.ConfirmInvoice;

            internal sealed class ConfirmInvoiceCommand { public string Mode { get; init; } = ""; }
            internal sealed class ConfirmInvoiceCommandResult { }

            internal sealed class ConfirmInvoiceCommandHandler : ICommandHandler<ConfirmInvoiceCommand, ConfirmInvoiceCommandResult>
            {
                public Task<ConfirmInvoiceCommandResult> HandleAsync(ConfirmInvoiceCommand command, CancellationToken cancellationToken)
                {
                    var invoice = new Invoice();
                    switch (command.Mode)
                    {
                        case "confirm":
                            invoice.Confirm();
                            break;
                        default:
                            invoice.Cancel();
                            break;
                    }

                    return Task.FromResult(new ConfirmInvoiceCommandResult());
                }
            }
            """;

        var badDiags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Kernel.cs"),
                (domainSource, "/repo/apps/api/Modules/Invoicing/Storefront.Invoicing/Domain/Invoices/Invoice.cs"),
                (badHandler, "/repo/apps/api/Modules/Invoicing/Storefront.Invoicing/Application/Invoices/UpdateInvoice/UpdateInvoiceCommandHandler.cs"),
            ],
            new CommandDiscriminatorDispatchAnalyzer(),
            "Storefront.Invoicing").ConfigureAwait(false);

        Expect.That(badDiags.Count(d => d.Id == "LS2107")).IsEqualTo(1);

        var goodDiags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Kernel.cs"),
                (domainSource, "/repo/apps/api/Modules/Invoicing/Storefront.Invoicing/Domain/Invoices/Invoice.cs"),
                (goodHandler, "/repo/apps/api/Modules/Invoicing/Storefront.Invoicing/Application/Invoices/ConfirmInvoice/ConfirmInvoiceCommandHandler.cs"),
            ],
            new CommandDiscriminatorDispatchAnalyzer(),
            "Storefront.Invoicing").ConfigureAwait(false);

        Expect.That(goodDiags.Count(d => d.Id == "LS2107")).IsEqualTo(0);
    }

    private static async Task<ImmutableArray<Diagnostic>> RunAnalyzersAsync(
        (string Source, string Path)[] files,
        DiagnosticAnalyzer analyzer,
        string assemblyName)
    {
        var trees = files.Select(f => CSharpSyntaxTree.ParseText(f.Source, path: f.Path)).ToArray();
        var compilation = CSharpCompilation.Create(
            assemblyName,
            trees,
            MetadataReferences(),
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));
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
            MetadataReference.CreateFromFile(typeof(Enumerable).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ImmutableArray).Assembly.Location),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Runtime.dll")),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Collections.dll")),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Collections.Immutable.dll")),
        ];
    }
}
