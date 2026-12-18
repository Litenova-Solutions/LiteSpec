using LiteSpec.Analyzers.Rules.Layers.Naming;
using LiteSpec.Analyzers.Tests.Support;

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
}
