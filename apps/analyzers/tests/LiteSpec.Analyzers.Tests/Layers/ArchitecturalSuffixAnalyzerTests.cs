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
                ("Claimwick.Spending/Ports/Mail/IMailSenderPort.cs", """
                    namespace Claimwick.Spending.Ports.Mail;

                    public interface IMailSenderPort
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
