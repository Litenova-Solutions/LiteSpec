using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using LiteSpec.Analyzers.Rules.Layers.Naming;
using LiteSpec.Analyzers.Tests.Support;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.Tests.Layers;

/// <summary>Tests for LS2061, architectural suffix placement.</summary>
public sealed class ArchitecturalSuffixAnalyzerTests
{
    /// <summary>LS2061 reports a port interface outside the Ports folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 reports a port interface outside the Ports folder")]
    public Task ReportsAPortInterfaceOutsideThePortsFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Application/SubmitExpense/IMailSenderPort.cs", """
                    namespace Claimwick.Spending.Application.SubmitExpense;

                    public interface {|LS2061:IMailSenderPort|}
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 accepts a port interface in its Ports folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 accepts a port interface in its Ports folder")]
    public Task AcceptsAPortInterfaceInItsPortsFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Ports/MailSender/IMailSender.cs", """
                    namespace Claimwick.Spending.Ports.MailSender;

                    public interface IMailSender
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 reports a Port-suffixed interface inside the Ports folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 reports a Port-suffixed interface inside the Ports folder")]
    public Task ReportsAPortSuffixedInterfaceInsideThePortsFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Ports/MailSender/IMailSenderPort.cs", """
                    namespace Claimwick.Spending.Ports.MailSender;

                    public interface {|LS2061:IMailSenderPort|}
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 reports a bare noun port interface in a bare noun Ports folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 reports a bare noun port interface in a bare noun Ports folder")]
    public Task ReportsABareNounPortInABareNounPortsFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Ports/Mail/IMail.cs", """
                    namespace Claimwick.Spending.Ports.Mail;

                    public interface {|LS2061:IMail|}
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 reports a plural-suffix port interface in its Ports folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 reports a plural-suffix port interface in its Ports folder")]
    public Task ReportsAPluralSuffixPortInItsPortsFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Ports/MailSenders/IMailSenders.cs", """
                    namespace Claimwick.Spending.Ports.MailSenders;

                    public interface {|LS2061:IMailSenders|}
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 reports a port interface in a folder that does not match its stem.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 reports a port interface in a folder that does not match its stem")]
    public Task ReportsAPortInterfaceInAFolderThatDoesNotMatchItsStem() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Ports/ReceiptSender/IMailSender.cs", """
                    namespace Claimwick.Spending.Ports.ReceiptSender;

                    public interface {|LS2061:IMailSender|}
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 reports a concrete class directly in a port folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 reports a concrete class directly in a port folder")]
    public Task ReportsAConcreteClassDirectlyInAPortFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Ports/MailSender/MailSenderRequest.cs", """
                    namespace Claimwick.Spending.Ports.MailSender;

                    public sealed record {|LS2061:MailSenderRequest|}(string Subject);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 reports a port Options class directly in a port folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 reports a port Options class directly in a port folder")]
    public Task ReportsAPortOptionsClassDirectlyInAPortFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Ports/MailSender/MailSenderOptions.cs", """
                    namespace Claimwick.Spending.Ports.MailSender;

                    public sealed class {|LS2061:MailSenderOptions|}
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 reports a port Exception class directly in a port folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 reports a port Exception class directly in a port folder")]
    public Task ReportsAPortExceptionClassDirectlyInAPortFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Ports/MailSender/MailSenderException.cs", """
                    namespace Claimwick.Spending.Ports.MailSender;

                    public sealed class {|LS2061:MailSenderException|} : System.Exception
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 accepts a port DTO in its Models folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 accepts a port DTO in its Models folder")]
    public Task AcceptsAPortDtoInItsModelsFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Ports/MailSender/Models/MailSenderRequest.cs", """
                    namespace Claimwick.Spending.Ports.MailSender.Models;

                    public sealed record MailSenderRequest(string Subject);
                    """),
                ("Claimwick.Spending/Ports/MailSender/Models/MailSenderOptions.cs", """
                    namespace Claimwick.Spending.Ports.MailSender.Models;

                    public sealed class MailSenderOptions
                    {
                    }
                    """),
                ("Claimwick.Spending/Ports/MailSender/Models/MailSenderException.cs", """
                    namespace Claimwick.Spending.Ports.MailSender.Models;

                    public sealed class MailSenderException : System.Exception
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 reports a port DTO in the shared Ports Models folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 reports a port DTO in the shared Ports Models folder")]
    public Task ReportsAPortDtoInTheSharedPortsModelsFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Ports/Models/MailSenderRequest.cs", """
                    namespace Claimwick.Spending.Ports.Models;

                    public sealed record {|LS2061:MailSenderRequest|}(string Subject);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 reports a port DTO in a Models folder nested under another folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 reports a port DTO in a Models folder nested under another folder")]
    public Task ReportsAPortDtoInANestedOtherModelsFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Ports/MailSender/Other/Models/MailSenderRequest.cs", """
                    namespace Claimwick.Spending.Ports.MailSender.Other.Models;

                    public sealed record {|LS2061:MailSenderRequest|}(string Subject);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 reports an AggregateRoot parameter in a port signature.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 reports an AggregateRoot parameter in a port signature")]
    public Task ReportsAnAggregateRootParameterInAPortSignature() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", """
                    namespace Claimwick.Spending.Domain;

                    public abstract class AggregateRoot<TId>;

                    public readonly record struct ExpenseId(System.Guid Value);
                    """),
                ("Claimwick.Spending/Ports/MailSender/IMailSender.cs", """
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Ports.MailSender;

                    public interface {|LS2061:IMailSender|}
                    {
                        void Send(AggregateRoot<ExpenseId> expense);
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 accepts a port signature with a sealed class data carrier from an Events folder and no AggregateRoot base in reach.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 accepts a sealed class data carrier from an Events folder as a port parameter")]
    public Task AcceptsASealedClassDataCarrierFromAnEventsFolderAsAPortParameter() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expenses/Events/ExpenseSubmitted.cs", """
                    namespace Claimwick.Spending.Domain.Expenses.Events;

                    public sealed class ExpenseSubmitted
                    {
                        public int Step { get; init; }
                    }
                    """),
                ("Claimwick.Spending/Ports/MailSender/IMailSender.cs", """
                    using Claimwick.Spending.Domain.Expenses.Events;

                    namespace Claimwick.Spending.Ports.MailSender;

                    public interface IMailSender
                    {
                        void Send(ExpenseSubmitted submitted);
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 accepts a port signature with a sealed class domain event and no AggregateRoot base in reach.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 accepts a sealed class domain event as a port parameter")]
    public Task AcceptsASealedClassDomainEventAsAPortParameter() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", """
                    namespace Claimwick.Spending.Domain;

                    public interface IDomainEvent
                    {
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/ExpenseSubmitted.cs", """
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class ExpenseSubmitted : IDomainEvent
                    {
                        public int Step { get; init; }
                    }
                    """),
                ("Claimwick.Spending/Ports/MailSender/IMailSender.cs", """
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Ports.MailSender;

                    public interface IMailSender
                    {
                        void Send(ExpenseSubmitted submitted);
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 reports a record standing in for an aggregate root as a port parameter when no AggregateRoot base is in reach.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 reports a record aggregate stand-in as a port parameter")]
    public Task ReportsARecordAggregateStandInAsAPortParameter() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed record Expense(int Step);
                    """),
                ("Claimwick.Spending/Ports/MailSender/IMailSender.cs", """
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Ports.MailSender;

                    public interface {|LS2061:IMailSender|}
                    {
                        void Send(Expense expense);
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 reports a record struct standing in for an aggregate root as a port parameter when no AggregateRoot base is in reach.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 reports a record struct aggregate stand-in as a port parameter")]
    public Task ReportsARecordStructAggregateStandInAsAPortParameter() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public readonly record struct Expense(int Step);
                    """),
                ("Claimwick.Spending/Ports/MailSender/IMailSender.cs", """
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Ports.MailSender;

                    public interface {|LS2061:IMailSender|}
                    {
                        void Send(Expense expense);
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 accepts a port signature with a sealed class aggregate part from an Entities folder and no AggregateRoot base in reach.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 accepts a sealed class aggregate part from an Entities folder as a port parameter")]
    public Task AcceptsASealedClassAggregatePartFromAnEntitiesFolderAsAPortParameter() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expenses/Entities/ExpenseLine.cs", """
                    namespace Claimwick.Spending.Domain.Expenses.Entities;

                    public sealed class ExpenseLine
                    {
                        public int Step { get; init; }
                    }
                    """),
                ("Claimwick.Spending/Ports/MailSender/IMailSender.cs", """
                    using Claimwick.Spending.Domain.Expenses.Entities;

                    namespace Claimwick.Spending.Ports.MailSender;

                    public interface IMailSender
                    {
                        void Send(ExpenseLine line);
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 accepts a read-model reader interface in its ReadModels folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 accepts a read-model reader interface in its ReadModels folder")]
    public Task AcceptsAReadModelReaderInterfaceInItsReadModelsFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/ReadModels/ExpenseSummaries/IExpenseSummaryReadModelReader.cs", """
                    namespace Claimwick.Spending.ReadModels.ExpenseSummaries;

                    public interface IExpenseSummaryReadModelReader
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 reports an adapter outside its Infrastructure port folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 reports an adapter outside its Infrastructure port folder")]
    public Task ReportsAnAdapterOutsideItsInfrastructurePortFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Application/SubmitExpense/MailSenderAdapter.cs", """
                    namespace Claimwick.Spending.Application.SubmitExpense;

                    internal sealed class {|LS2061:MailSenderAdapter|}
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 reports an adapter filed under Infrastructure Persistence.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 reports an adapter filed under Infrastructure Persistence")]
    public Task ReportsAnAdapterFiledUnderInfrastructurePersistence() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/MailSenderAdapter.cs", """
                    namespace Claimwick.Spending.Infrastructure.Persistence;

                    internal sealed class {|LS2061:MailSenderAdapter|}
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 accepts an adapter in its Infrastructure port folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 accepts an adapter in its Infrastructure port folder")]
    public Task AcceptsAnAdapterInItsInfrastructurePortFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Mail/MailSenderAdapter.cs", """
                    namespace Claimwick.Spending.Infrastructure.Mail;

                    internal sealed class MailSenderAdapter
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 reports a read model outside the ReadModels folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 reports a read model outside the ReadModels folder")]
    public Task ReportsAReadModelOutsideTheReadModelsFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Application/SubmitExpense/ExpenseSummaryReadModel.cs", """
                    namespace Claimwick.Spending.Application.SubmitExpense;

                    internal sealed record {|LS2061:ExpenseSummaryReadModel|}(int ExpenseId);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 reports a read model filed under Infrastructure Persistence.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 reports a read model filed under Infrastructure Persistence")]
    public Task ReportsAReadModelFiledUnderInfrastructurePersistence() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/ReadModels/ExpenseSummaries/ExpenseSummaryReadModel.cs", """
                    namespace Claimwick.Spending.Infrastructure.Persistence.ReadModels.ExpenseSummaries;

                    internal sealed record {|LS2061:ExpenseSummaryReadModel|}(int ExpenseId);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 accepts a read model in its ReadModels folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 accepts a read model in its ReadModels folder")]
    public Task AcceptsAReadModelInItsReadModelsFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/ReadModels/ExpenseSummaries/ExpenseSummaryReadModel.cs", """
                    namespace Claimwick.Spending.ReadModels.ExpenseSummaries;

                    internal sealed record ExpenseSummaryReadModel(int ExpenseId);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 reports an event handler outside the Reactions folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 reports an event handler outside the Reactions folder")]
    public Task ReportsAnEventHandlerOutsideTheReactionsFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Application/SubmitExpense/NotifyOnExpenseSubmittedEventHandler.cs", """
                    namespace Claimwick.Spending.Application.SubmitExpense;

                    internal sealed class {|LS2061:NotifyOnExpenseSubmittedEventHandler|}
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 accepts an event handler in its Reactions folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 accepts an event handler in its Reactions folder")]
    public Task AcceptsAnEventHandlerInItsReactionsFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Application/Reactions/OnExpenseSubmitted/NotifyOnExpenseSubmittedEventHandler.cs", """
                    namespace Claimwick.Spending.Application.Reactions.OnExpenseSubmitted;

                    internal sealed class NotifyOnExpenseSubmittedEventHandler
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 reports a process orchestrator outside the Processes folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 reports a process orchestrator outside the Processes folder")]
    public Task ReportsAProcessOrchestratorOutsideTheProcessesFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Application/SubmitExpense/WorkspaceErasureProcessOrchestrator.cs", """
                    namespace Claimwick.Spending.Application.SubmitExpense;

                    internal sealed class {|LS2061:WorkspaceErasureProcessOrchestrator|}
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 reports a process state outside the Processes folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 reports a process state outside the Processes folder")]
    public Task ReportsAProcessStateOutsideTheProcessesFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Application/SubmitExpense/WorkspaceErasureProcessState.cs", """
                    namespace Claimwick.Spending.Application.SubmitExpense;

                    internal sealed record {|LS2061:WorkspaceErasureProcessState|}(int Step);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 accepts a process pair in its Processes folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 accepts a process pair in its Processes folder")]
    public Task AcceptsAProcessPairInItsProcessesFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Application/Processes/Erasure/WorkspaceErasureProcessOrchestrator.cs", """
                    namespace Claimwick.Spending.Application.Processes.Erasure;

                    internal sealed class WorkspaceErasureProcessOrchestrator
                    {
                    }
                    """),
                ("Claimwick.Spending/Application/Processes/Erasure/WorkspaceErasureProcessState.cs", """
                    namespace Claimwick.Spending.Application.Processes.Erasure;

                    internal sealed record WorkspaceErasureProcessState(int Step);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 reports a model configuration outside Infrastructure Persistence.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 reports a model configuration outside Infrastructure Persistence")]
    public Task ReportsAModelConfigurationOutsideInfrastructurePersistence() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Application/SubmitExpense/SpendingModelConfiguration.cs", """
                    namespace Claimwick.Spending.Application.SubmitExpense;

                    internal sealed class {|LS2061:SpendingModelConfiguration|}
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 reports a store configuration outside Infrastructure Persistence.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 reports a store configuration outside Infrastructure Persistence")]
    public Task ReportsAStoreConfigurationOutsideInfrastructurePersistence() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Mail/SpendingStoreConfiguration.cs", """
                    namespace Claimwick.Spending.Infrastructure.Mail;

                    internal sealed class {|LS2061:SpendingStoreConfiguration|}
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 accepts the persistence pair in Infrastructure Persistence.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 accepts the persistence pair in Infrastructure Persistence")]
    public Task AcceptsThePersistencePairInInfrastructurePersistence() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/SpendingModelConfiguration.cs", """
                    namespace Claimwick.Spending.Infrastructure.Persistence;

                    internal sealed class SpendingModelConfiguration
                    {
                    }
                    """),
                ("Claimwick.Spending/Infrastructure/Persistence/SpendingStoreConfiguration.cs", """
                    namespace Claimwick.Spending.Infrastructure.Persistence;

                    internal sealed class SpendingStoreConfiguration
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 ignores an adapter exception outside an adapter folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 ignores an adapter exception outside an adapter folder")]
    public Task IgnoresAnAdapterExceptionOutsideAnAdapterFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Application/SubmitExpense/MailSenderAdapterException.cs", """
                    namespace Claimwick.Spending.Application.SubmitExpense;

                    internal sealed class MailSenderAdapterException : System.Exception
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 ignores a port exception outside the Ports folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 ignores a port exception outside the Ports folder")]
    public Task IgnoresAPortExceptionOutsideThePortsFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Application/SubmitExpense/IMailSenderPortException.cs", """
                    namespace Claimwick.Spending.Application.SubmitExpense;

                    public interface IMailSenderPortException
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2061 ignores a domain state record outside the Processes folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 ignores a domain state record outside the Processes folder")]
    public Task IgnoresADomainStateRecordOutsideTheProcessesFolder() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>("""
            namespace Shop.Spending.Domain.Expenses;

            public sealed record ExpenseState(int Step);
            """, path: "Shop.Spending/Domain/Expenses/ExpenseState.cs");

    /// <summary>LS2061 ignores the event handler contract itself.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 ignores the event handler contract itself")]
    public Task IgnoresTheEventHandlerContractItself() =>
        Verify.AnalyzerAsync<ArchitecturalSuffixAnalyzer>("""
            namespace Shop.Spending;

            public interface IEventHandler<TEvent>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2061 states the detected layer, type name, and exact allowed port roles for a banned Port name.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 states the detected layer, type name, and exact allowed port roles for a banned Port name")]
    public async Task BannedPortNameMessageStatesLayerTypeAndAllowedPortRoles()
    {
        var diagnostics = await AnalyzeAsync(
            "Claimwick.Spending/Application/SubmitExpense/IMailSenderPort.cs",
            """
            namespace Claimwick.Spending.Application.SubmitExpense;

            public interface IMailSenderPort
            {
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("LS2061", diagnostic.Id);
        Assert.Equal(
            "'IMailSenderPort' in layer 'Application' uses architectural suffix '*Port'; expected home 'Ports/<Capability><Role>/' (allowed suffixes for Application: *EventHandler, *ProcessOrchestrator, *ProcessState)",
            diagnostic.GetMessage(CultureInfo.InvariantCulture));
    }

    /// <summary>LS2061 states the detected layer and exact allowed suffixes for a bare noun port interface.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 states the detected layer and exact allowed suffixes for a bare noun port interface")]
    public async Task BareNounPortMessageStatesLayerAndClosedRoleTable()
    {
        var diagnostics = await AnalyzeAsync(
            "Claimwick.Spending/Ports/Mail/IMail.cs",
            """
            namespace Claimwick.Spending.Ports.Mail;

            public interface IMail
            {
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("LS2061", diagnostic.Id);
        var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        Assert.Contains("'IMail' in layer 'Ports'", message, StringComparison.Ordinal);
        Assert.Contains("uses architectural suffix 'I<Capability><Role>'; expected home 'Ports/<Capability><Role>/'", message, StringComparison.Ordinal);
        Assert.Contains("(allowed suffixes for Ports: I<Capability><Role> with Role in Gateway, Client, Store, Reader, Writer, Sender, Parser, Renderer, Scanner, Registry, Provider)", message, StringComparison.Ordinal);
        Assert.DoesNotContain("; for this type:", message, StringComparison.Ordinal);
    }

    /// <summary>LS2061 states the detected layer and exact allowed suffix for a read model outside the ReadModels folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 states the detected layer and exact allowed suffix for a read model outside the ReadModels folder")]
    public async Task ReadModelMessageStatesLayerAndExactAllowedSuffix()
    {
        var diagnostics = await AnalyzeAsync(
            "Claimwick.Spending/Application/SubmitExpense/ExpenseSummaryReadModel.cs",
            """
            namespace Claimwick.Spending.Application.SubmitExpense;

            internal sealed record ExpenseSummaryReadModel(int ExpenseId);
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("LS2061", diagnostic.Id);
        var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        Assert.Contains("'ExpenseSummaryReadModel' in layer 'Application'", message, StringComparison.Ordinal);
        Assert.Contains("uses architectural suffix '*ReadModel'; expected home 'ReadModels/<Plural>/'", message, StringComparison.Ordinal);
        Assert.Contains("(allowed suffixes for Application: *EventHandler, *ProcessOrchestrator, *ProcessState)", message, StringComparison.Ordinal);
    }

    /// <summary>LS2061 states that no suffix of the rule has its home in the Domain layer for a Domain adapter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 states that no suffix of the rule has its home in the Domain layer for a Domain adapter")]
    public async Task DomainAdapterMessageStatesLayerAndExactAllowedSuffix()
    {
        var diagnostics = await AnalyzeAsync(
            "Claimwick.Spending/Domain/Expenses/ExpenseAdapter.cs",
            """
            namespace Claimwick.Spending.Domain.Expenses;

            internal sealed class ExpenseAdapter
            {
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("LS2061", diagnostic.Id);
        var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        Assert.Contains("'ExpenseAdapter' in layer 'Domain'", message, StringComparison.Ordinal);
        Assert.Contains("uses architectural suffix '*Adapter'; expected home 'Infrastructure/<Port>/'", message, StringComparison.Ordinal);
        Assert.Contains("(allowed suffixes for Domain: none)", message, StringComparison.Ordinal);
    }

    /// <summary>LS2061 states the Infrastructure layer allowed suffixes for an adapter under Infrastructure Persistence.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 states the Infrastructure layer allowed suffixes for an adapter under Infrastructure Persistence")]
    public async Task InfrastructureAdapterMessageStatesLayerAllowedSuffixes()
    {
        var diagnostics = await AnalyzeAsync(
            "Claimwick.Spending/Infrastructure/Persistence/MailSenderAdapter.cs",
            """
            namespace Claimwick.Spending.Infrastructure.Persistence;

            internal sealed class MailSenderAdapter
            {
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("LS2061", diagnostic.Id);
        var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        Assert.Contains("'MailSenderAdapter' in layer 'Infrastructure'", message, StringComparison.Ordinal);
        Assert.Contains("uses architectural suffix '*Adapter'; expected home 'Infrastructure/<Port>/'", message, StringComparison.Ordinal);
        Assert.Contains("(allowed suffixes for Infrastructure: *Adapter, *Configuration, *ModelConfiguration, *StoreConfiguration)", message, StringComparison.Ordinal);
        Assert.DoesNotContain("; for this type:", message, StringComparison.Ordinal);
    }

    /// <summary>LS2061 states the ReadModels layer allowed suffixes for an adapter in the ReadModels folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 states the ReadModels layer allowed suffixes for an adapter in the ReadModels folder")]
    public async Task ReadModelsAdapterMessageStatesLayerAllowedSuffixes()
    {
        var diagnostics = await AnalyzeAsync(
            "Claimwick.Spending/ReadModels/ExpenseSummaries/ExpenseAdapter.cs",
            """
            namespace Claimwick.Spending.ReadModels.ExpenseSummaries;

            internal sealed class ExpenseAdapter
            {
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("LS2061", diagnostic.Id);
        var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        Assert.Contains("'ExpenseAdapter' in layer 'ReadModels'", message, StringComparison.Ordinal);
        Assert.Contains("uses architectural suffix '*Adapter'; expected home 'Infrastructure/<Port>/'", message, StringComparison.Ordinal);
        Assert.Contains("(allowed suffixes for ReadModels: *ReadModel, I<Model>ReadModelReader)", message, StringComparison.Ordinal);
        Assert.DoesNotContain("; for this type:", message, StringComparison.Ordinal);
    }

    /// <summary>LS2061 states the detected layer, suffix, and home for a Configuration outside Infrastructure Persistence.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 states the detected layer, suffix, and home for a Configuration outside Infrastructure Persistence")]
    public async Task ConfigurationMessageStatesLayerSuffixAndHome()
    {
        var diagnostics = await AnalyzeAsync(
            "Claimwick.Spending/Application/SubmitExpense/SpendingConfiguration.cs",
            """
            namespace Claimwick.Spending.Application.SubmitExpense;

            internal sealed class SpendingConfiguration
            {
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("LS2061", diagnostic.Id);
        var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        Assert.Contains("'SpendingConfiguration' in layer 'Application'", message, StringComparison.Ordinal);
        Assert.Contains("uses architectural suffix '*Configuration'; expected home 'Infrastructure/Persistence/'", message, StringComparison.Ordinal);
        Assert.Contains("(allowed suffixes for Application: *EventHandler, *ProcessOrchestrator, *ProcessState)", message, StringComparison.Ordinal);
        Assert.DoesNotContain("; for this type:", message, StringComparison.Ordinal);
    }

    /// <summary>LS2061 states the detected layer, suffix pair, and home for a ModelConfiguration outside Infrastructure Persistence.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 states the detected layer, suffix pair, and home for a ModelConfiguration outside Infrastructure Persistence")]
    public async Task ModelConfigurationMessageStatesLayerSuffixAndHome()
    {
        var diagnostics = await AnalyzeAsync(
            "Claimwick.Spending/Application/SubmitExpense/SpendingModelConfiguration.cs",
            """
            namespace Claimwick.Spending.Application.SubmitExpense;

            internal sealed class SpendingModelConfiguration
            {
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("LS2061", diagnostic.Id);
        var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        Assert.Contains("'SpendingModelConfiguration' in layer 'Application'", message, StringComparison.Ordinal);
        Assert.Contains("uses architectural suffix '*ModelConfiguration or *StoreConfiguration'; expected home 'Infrastructure/Persistence/'", message, StringComparison.Ordinal);
        Assert.Contains("(allowed suffixes for Application: *EventHandler, *ProcessOrchestrator, *ProcessState)", message, StringComparison.Ordinal);
        Assert.DoesNotContain("; for this type:", message, StringComparison.Ordinal);
    }

    /// <summary>LS2061 states the detected layer, role suffix, and home for a port interface outside the Ports folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 states the detected layer, role suffix, and home for a port interface outside the Ports folder")]
    public async Task PortInterfaceOutsidePortsMessageStatesLayerSuffixAndAllowed()
    {
        var diagnostics = await AnalyzeAsync(
            "Claimwick.Spending/Application/SubmitExpense/IMailSender.cs",
            """
            namespace Claimwick.Spending.Application.SubmitExpense;

            public interface IMailSender
            {
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("LS2061", diagnostic.Id);
        var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        Assert.Contains("'IMailSender' in layer 'Application'", message, StringComparison.Ordinal);
        Assert.Contains("uses architectural suffix '*Sender'; expected home 'Ports/MailSender/'", message, StringComparison.Ordinal);
        Assert.Contains("(allowed suffixes for Application: *EventHandler, *ProcessOrchestrator, *ProcessState)", message, StringComparison.Ordinal);
        Assert.DoesNotContain("; for this type:", message, StringComparison.Ordinal);
    }

    /// <summary>LS2061 states the Ports layer interface form and Models home for a concrete type in a port folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 states the Ports layer interface form and Models home for a concrete type in a port folder")]
    public async Task PortsConcreteMessageStatesLayerSuffixAndAllowed()
    {
        var diagnostics = await AnalyzeAsync(
            "Claimwick.Spending/Ports/MailSender/MailSenderRequest.cs",
            """
            namespace Claimwick.Spending.Ports.MailSender;

            public sealed record MailSenderRequest(string Subject);
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("LS2061", diagnostic.Id);
        var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        Assert.Contains("'MailSenderRequest' in layer 'Ports'", message, StringComparison.Ordinal);
        Assert.Contains("uses architectural suffix 'concrete signature type'; expected home 'Ports/<Capability><Role>/Models/'", message, StringComparison.Ordinal);
        Assert.Contains("(allowed suffixes for Ports: I<Capability><Role> with Role in Gateway, Client, Store, Reader, Writer, Sender, Parser, Renderer, Scanner, Registry, Provider)", message, StringComparison.Ordinal);
        Assert.DoesNotContain("; for this type:", message, StringComparison.Ordinal);
    }

    /// <summary>LS2061 states the Ports layer interface form and Infrastructure home for an adapter in a port folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 states the Ports layer interface form and Infrastructure home for an adapter in a port folder")]
    public async Task PortsAdapterMessageStatesLayerSuffixAndAllowed()
    {
        var diagnostics = await AnalyzeAsync(
            "Claimwick.Spending/Ports/MailSender/MailSenderAdapter.cs",
            """
            namespace Claimwick.Spending.Ports.MailSender;

            internal sealed class MailSenderAdapter
            {
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("LS2061", diagnostic.Id);
        var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        Assert.Contains("'MailSenderAdapter' in layer 'Ports'", message, StringComparison.Ordinal);
        Assert.Contains("uses architectural suffix '*Adapter'; expected home 'Infrastructure/<Port>/'", message, StringComparison.Ordinal);
        Assert.Contains("(allowed suffixes for Ports: I<Capability><Role> with Role in Gateway, Client, Store, Reader, Writer, Sender, Parser, Renderer, Scanner, Registry, Provider)", message, StringComparison.Ordinal);
        Assert.DoesNotContain("; for this type:", message, StringComparison.Ordinal);
    }

    /// <summary>LS2061 states removing the AggregateRoot parameter for a correctly filed port interface.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 states removing the AggregateRoot parameter for a correctly filed port interface")]
    public async Task AggregateRootInterfaceMessageStatesRemovalAndAllowed()
    {
        var diagnostics = await AnalyzeManyAsync(
        [
            ("Claimwick.Spending/Domain/Stubs.cs", """
                namespace Claimwick.Spending.Domain;

                public abstract class AggregateRoot<TId>;

                public readonly record struct ExpenseId(System.Guid Value);
                """),
            ("Claimwick.Spending/Ports/MailSender/IMailSender.cs", """
                using Claimwick.Spending.Domain;

                namespace Claimwick.Spending.Ports.MailSender;

                public interface IMailSender
                {
                    void Send(AggregateRoot<ExpenseId> expense);
                }
                """),
        ]);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("LS2061", diagnostic.Id);
        var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        Assert.Contains("'IMailSender' in layer 'Ports'", message, StringComparison.Ordinal);
        Assert.Contains("uses architectural suffix 'AggregateRoot parameter (remove it)'; expected home 'Ports/MailSender/'", message, StringComparison.Ordinal);
        Assert.Contains("(allowed suffixes for Ports: I<Capability><Role> with Role in Gateway, Client, Store, Reader, Writer, Sender, Parser, Renderer, Scanner, Registry, Provider)", message, StringComparison.Ordinal);
        Assert.DoesNotContain("; for this type:", message, StringComparison.Ordinal);
    }

    /// <summary>LS2061 states removing the AggregateRoot parameter for a concrete type in the exact port Models folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 states removing the AggregateRoot parameter for a concrete type in the exact port Models folder")]
    public async Task AggregateRootConcreteInModelsMessageStatesRemovalAndAllowed()
    {
        var diagnostics = await AnalyzeManyAsync(
        [
            ("Claimwick.Spending/Domain/Stubs.cs", """
                namespace Claimwick.Spending.Domain;

                public abstract class AggregateRoot<TId>;

                public readonly record struct ExpenseId(System.Guid Value);
                """),
            ("Claimwick.Spending/Ports/MailSender/Models/MailSenderRequest.cs", """
                using Claimwick.Spending.Domain;

                namespace Claimwick.Spending.Ports.MailSender.Models;

                public sealed record MailSenderRequest(AggregateRoot<ExpenseId> Expense);
                """),
        ]);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("LS2061", diagnostic.Id);
        var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        Assert.Contains("'MailSenderRequest' in layer 'Ports'", message, StringComparison.Ordinal);
        Assert.Contains("uses architectural suffix 'AggregateRoot parameter (remove it)'; expected home 'Ports/<Capability><Role>/Models/'", message, StringComparison.Ordinal);
        Assert.Contains("(allowed suffixes for Ports: I<Capability><Role> with Role in Gateway, Client, Store, Reader, Writer, Sender, Parser, Renderer, Scanner, Registry, Provider)", message, StringComparison.Ordinal);
        Assert.DoesNotContain("; for this type:", message, StringComparison.Ordinal);
    }

    /// <summary>LS2061 accepts a Domain aggregate root whose domain noun ends in Configuration.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2061 accepts a Domain aggregate root whose name ends in Configuration")]
    public async Task AcceptsADomainAggregateRootEndingInConfiguration()
    {
        var diagnostics = await AnalyzeManyAsync(
        [
            ("Claimwick.Spending/Domain/Stubs.cs", """
                namespace Claimwick.Spending.Domain;

                public abstract class AggregateRoot<TId>;

                public readonly record struct TaxConfigurationId(System.Guid Value);
                """),
            ("Claimwick.Spending/Domain/TaxConfigurations/TaxConfiguration.cs", """
                using Claimwick.Spending.Domain;

                namespace Claimwick.Spending.Domain.TaxConfigurations;

                public sealed class TaxConfiguration : AggregateRoot<TaxConfigurationId>
                {
                }
                """),
        ]);

        Assert.Empty(diagnostics);
    }

    /// <summary>Runs LS2061 over one source at its path and returns the diagnostics it reports.</summary>
    /// <param name="path">The file path, whose layer folder places the file.</param>
    /// <param name="source">The C# source text to run the analyzer over.</param>
    /// <returns>The diagnostics the analyzer reported.</returns>
    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string path, string source) =>
        AnalyzeManyAsync([(path, source)]);

    /// <summary>Runs LS2061 over several sources at their paths and returns the diagnostics it reports.</summary>
    /// <param name="files">The file paths and source texts to run the analyzer over.</param>
    /// <returns>The diagnostics the analyzer reported.</returns>
    private static async Task<ImmutableArray<Diagnostic>> AnalyzeManyAsync((string Path, string Source)[] files)
    {
        var parseOptions = new CSharpParseOptions(LanguageVersion.Latest, DocumentationMode.Parse);
        var trees = files
            .Select(file => CSharpSyntaxTree.ParseText(SourceText.From(file.Source, Encoding.UTF8), parseOptions, file.Path))
            .ToArray();
        var compilation = CSharpCompilation.Create(
            "Claimwick.Spending",
            trees,
            LoadReferences(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        var errors = compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();
        Assert.True(errors.Count == 0, "The test source does not compile:\n" + string.Join("\n", errors));

        var options = new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty, new EmptyOptionsProvider());
        return await compilation
            .WithAnalyzers([new ArchitecturalSuffixAnalyzer()], options)
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>The running .NET assemblies, enough to compile any BCL-only test source.</summary>
    /// <returns>The metadata references of the running .NET assemblies.</returns>
    private static ImmutableArray<MetadataReference> LoadReferences()
    {
        var paths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        return [.. paths
            .Where(path => Path.GetFileName(path) is var name
                && (name.StartsWith("System.", StringComparison.Ordinal) || name is "System.dll" or "netstandard.dll" or "mscorlib.dll"))
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))];
    }

    /// <summary>Supplies no analyzer configuration options to the analyzer under test.</summary>
    private sealed class EmptyOptionsProvider : AnalyzerConfigOptionsProvider
    {
        /// <summary>Initializes a new instance of the <see cref="EmptyOptionsProvider"/> class.</summary>
        public EmptyOptionsProvider()
        {
            GlobalOptions = new EmptyOptions();
        }

        /// <inheritdoc />
        public override AnalyzerConfigOptions GlobalOptions { get; }

        /// <inheritdoc />
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;

        /// <inheritdoc />
        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => GlobalOptions;

        /// <summary>Reads no build properties.</summary>
        private sealed class EmptyOptions : AnalyzerConfigOptions
        {
            /// <inheritdoc />
            public override bool TryGetValue(string key, out string value)
            {
                value = string.Empty;
                return false;
            }
        }
    }
}
