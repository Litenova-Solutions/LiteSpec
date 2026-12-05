using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;
using LiteSpec.Model;
using static LiteSpec.Analyzers.Tests.Support.TraceabilityFixtures;

namespace LiteSpec.Analyzers.Tests.Layers.Application;

/// <summary>Tests for LS2043, the handler dependency budget rule.</summary>
public sealed class HandlerDependencyBudgetAnalyzerTests
{
    /// <summary>LS2043 reports a command handler with seven constructor dependencies.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2043 reports a command handler with seven constructor dependencies")]
    public Task ReportsACommandHandlerWithSevenDependencies() =>
        Verify.AnalyzerAsync<HandlerDependencyBudgetAnalyzer>("""
            namespace Claimwick.Spending;

            public interface IExpenseRepository
            {
            }

            public interface IEmployeeReader
            {
            }

            public interface IPolicyReader
            {
            }

            public interface IReceiptStore
            {
            }

            public interface ICurrencyRates
            {
            }

            public interface IAuditTrail
            {
            }

            public interface INotificationQueue
            {
            }

            internal sealed class {|LS2043:SubmitExpenseCommandHandler|}
            {
                public SubmitExpenseCommandHandler(
                    IExpenseRepository expenseRepository,
                    IEmployeeReader employeeReader,
                    IPolicyReader policyReader,
                    IReceiptStore receiptStore,
                    ICurrencyRates currencyRates,
                    IAuditTrail auditTrail,
                    INotificationQueue notificationQueue)
                {
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2043 reports a query handler with seven constructor dependencies.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2043 reports a query handler with seven constructor dependencies")]
    public Task ReportsAQueryHandlerWithSevenDependencies() =>
        Verify.AnalyzerAsync<HandlerDependencyBudgetAnalyzer>("""
            namespace Claimwick.Spending;

            public interface IExpenseRepository
            {
            }

            public interface IEmployeeReader
            {
            }

            public interface IPolicyReader
            {
            }

            public interface IReceiptStore
            {
            }

            public interface ICurrencyRates
            {
            }

            public interface IAuditTrail
            {
            }

            public interface INotificationQueue
            {
            }

            internal sealed class {|LS2043:ListExpensesQueryHandler|}
            {
                public ListExpensesQueryHandler(
                    IExpenseRepository expenseRepository,
                    IEmployeeReader employeeReader,
                    IPolicyReader policyReader,
                    IReceiptStore receiptStore,
                    ICurrencyRates currencyRates,
                    IAuditTrail auditTrail,
                    INotificationQueue notificationQueue)
                {
                }
            }
            """, path: "Claimwick.Spending/Application/ListExpenses/ListExpensesQueryHandler.cs");

    /// <summary>LS2043 reports a handler detected through its command handler contract.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2043 reports a handler detected through its command handler contract")]
    public Task ReportsAHandlerDetectedThroughItsContract() =>
        Verify.AnalyzerAsync<HandlerDependencyBudgetAnalyzer>("""
            namespace Claimwick.Spending;

            public interface ICommandHandler<TCommand, TResult>
            {
            }

            public sealed record SubmitExpenseCommand(int ExpenseId);

            public interface IFirstDependency
            {
            }

            public interface ISecondDependency
            {
            }

            public interface IThirdDependency
            {
            }

            public interface IFourthDependency
            {
            }

            public interface IFifthDependency
            {
            }

            public interface ISixthDependency
            {
            }

            public interface ISeventhDependency
            {
            }

            internal sealed class {|LS2043:SubmitExpenseUseCase|} : ICommandHandler<SubmitExpenseCommand, int>
            {
                public SubmitExpenseUseCase(
                    IFirstDependency first,
                    ISecondDependency second,
                    IThirdDependency third,
                    IFourthDependency fourth,
                    IFifthDependency fifth,
                    ISixthDependency sixth,
                    ISeventhDependency seventh)
                {
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseUseCase.cs");

    /// <summary>LS2043 accepts a handler with exactly six constructor dependencies.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2043 accepts a handler with exactly six constructor dependencies")]
    public Task AcceptsAHandlerWithExactlySixDependencies() =>
        Verify.AnalyzerAsync<HandlerDependencyBudgetAnalyzer>("""
            namespace Claimwick.Spending;

            public interface IExpenseRepository
            {
            }

            public interface IEmployeeReader
            {
            }

            public interface IPolicyReader
            {
            }

            public interface IReceiptStore
            {
            }

            public interface ICurrencyRates
            {
            }

            public interface IAuditTrail
            {
            }

            internal sealed class SubmitExpenseCommandHandler
            {
                public SubmitExpenseCommandHandler(
                    IExpenseRepository expenseRepository,
                    IEmployeeReader employeeReader,
                    IPolicyReader policyReader,
                    IReceiptStore receiptStore,
                    ICurrencyRates currencyRates,
                    IAuditTrail auditTrail)
                {
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2043 excludes the execution context and the parsed message from the budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2043 excludes the execution context and the parsed message from the budget")]
    public Task ExcludesTheExecutionContextAndTheParsedMessage() =>
        Verify.AnalyzerAsync<HandlerDependencyBudgetAnalyzer>("""
            namespace Claimwick.Spending;

            public interface IExecutionContext
            {
            }

            public interface IParsedMessage<TMessage>
            {
            }

            public sealed record SubmitExpenseCommand(int ExpenseId);

            public interface IExpenseRepository
            {
            }

            public interface IEmployeeReader
            {
            }

            public interface IPolicyReader
            {
            }

            public interface IReceiptStore
            {
            }

            public interface ICurrencyRates
            {
            }

            public interface IAuditTrail
            {
            }

            internal sealed class SubmitExpenseCommandHandler
            {
                public SubmitExpenseCommandHandler(
                    IExecutionContext executionContext,
                    IParsedMessage<SubmitExpenseCommand> parsed,
                    IExpenseRepository expenseRepository,
                    IEmployeeReader employeeReader,
                    IPolicyReader policyReader,
                    IReceiptStore receiptStore,
                    ICurrencyRates currencyRates,
                    IAuditTrail auditTrail)
                {
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2043 excludes the audit scope a pre-handler opens for each message from the budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2043 excludes the audit scope from the budget")]
    public Task ExcludesTheAuditScope() =>
        Verify.AnalyzerAsync<HandlerDependencyBudgetAnalyzer>("""
            namespace Claimwick.Spending;

            public interface IAuditScope
            {
            }

            public interface IExpenseRepository
            {
            }

            public interface IEmployeeReader
            {
            }

            public interface IPolicyReader
            {
            }

            public interface IReceiptStore
            {
            }

            public interface ICurrencyRates
            {
            }

            public interface IAuditTrail
            {
            }

            internal sealed class SubmitExpenseCommandHandler
            {
                public SubmitExpenseCommandHandler(
                    IAuditScope auditScope,
                    IExpenseRepository expenseRepository,
                    IEmployeeReader employeeReader,
                    IPolicyReader policyReader,
                    IReceiptStore receiptStore,
                    ICurrencyRates currencyRates,
                    IAuditTrail auditTrail)
                {
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2043 still reports seven business dependencies beside the audit scope.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2043 reports seven business dependencies beside the audit scope")]
    public Task ReportsSevenBusinessDependenciesBesideTheAuditScope() =>
        Verify.AnalyzerAsync<HandlerDependencyBudgetAnalyzer>("""
            namespace Claimwick.Spending;

            public interface IAuditScope
            {
            }

            public interface IExpenseRepository
            {
            }

            public interface IEmployeeReader
            {
            }

            public interface IPolicyReader
            {
            }

            public interface IReceiptStore
            {
            }

            public interface ICurrencyRates
            {
            }

            public interface IAuditTrail
            {
            }

            public interface INotificationQueue
            {
            }

            internal sealed class {|LS2043:SubmitExpenseCommandHandler|}
            {
                public SubmitExpenseCommandHandler(
                    IAuditScope auditScope,
                    IExpenseRepository expenseRepository,
                    IEmployeeReader employeeReader,
                    IPolicyReader policyReader,
                    IReceiptStore receiptStore,
                    ICurrencyRates currencyRates,
                    IAuditTrail auditTrail,
                    INotificationQueue notificationQueue)
                {
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2043 accepts a handler with no declared constructor.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2043 accepts a handler with no declared constructor")]
    public Task AcceptsAHandlerWithNoDeclaredConstructor() =>
        Verify.AnalyzerAsync<HandlerDependencyBudgetAnalyzer>("""
            namespace Claimwick.Spending;

            internal sealed class SubmitExpenseCommandHandler
            {
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2043 accepts a non-handler with seven constructor dependencies.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2043 accepts a non-handler with seven constructor dependencies")]
    public Task AcceptsANonHandlerWithSevenDependencies() =>
        Verify.AnalyzerAsync<HandlerDependencyBudgetAnalyzer>("""
            namespace Claimwick.Spending;

            public interface IFirstDependency
            {
            }

            public interface ISecondDependency
            {
            }

            public interface IThirdDependency
            {
            }

            public interface IFourthDependency
            {
            }

            public interface IFifthDependency
            {
            }

            public interface ISixthDependency
            {
            }

            public interface ISeventhDependency
            {
            }

            internal sealed class ExpenseReportBuilder
            {
                public ExpenseReportBuilder(
                    IFirstDependency first,
                    ISecondDependency second,
                    IThirdDependency third,
                    IFourthDependency fourth,
                    IFifthDependency fifth,
                    ISixthDependency sixth,
                    ISeventhDependency seventh)
                {
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/ExpenseReportBuilder.cs");

    /// <summary>LS2043 accepts a command handler with eight dependencies whose record writes six aggregates.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2043 accepts a command handler with eight dependencies writing six aggregates")]
    public Task AcceptsACommandHandlerWritingSixAggregates() =>
        Verify.AnalyzerWithRecordsAsync<HandlerDependencyBudgetAnalyzer>(
            [("Shop.Lending/Application/Source.cs", """
                namespace Shop.Lending;

                public interface ILoanRepository
                {
                }

                public interface IHoldRepository
                {
                }

                public interface IMemberRepository
                {
                }

                public interface ICopyRepository
                {
                }

                public interface IFineRepository
                {
                }

                public interface INoticeRepository
                {
                }

                public interface IHoldCheck
                {
                }

                public interface INotificationQueue
                {
                }

                /// <implements>use-case/lending.erase-branch-data</implements>
                internal sealed class EraseBranchDataCommandHandler
                {
                    public EraseBranchDataCommandHandler(
                        ILoanRepository loanRepository,
                        IHoldRepository holdRepository,
                        IMemberRepository memberRepository,
                        ICopyRepository copyRepository,
                        IFineRepository fineRepository,
                        INoticeRepository noticeRepository,
                        IHoldCheck holdCheck,
                        INotificationQueue notificationQueue)
                    {
                    }
                }
                """)],
            [ProjectFile(), WritesUseCase(
                "use-case/lending.erase-branch-data",
                "Erase branch data",
                "aggregate/lending.loan",
                "aggregate/lending.hold",
                "aggregate/lending.member",
                "aggregate/lending.copy",
                "aggregate/lending.fine",
                "aggregate/lending.notice")]);

    /// <summary>LS2043 reports a command handler with nine dependencies whose record writes six aggregates.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2043 reports a command handler with nine dependencies writing six aggregates")]
    public Task ReportsACommandHandlerWithNineDependenciesWritingSixAggregates() =>
        Verify.AnalyzerWithRecordsAsync<HandlerDependencyBudgetAnalyzer>(
            [("Shop.Lending/Application/Source.cs", """
                namespace Shop.Lending;

                public interface ILoanRepository
                {
                }

                public interface IHoldRepository
                {
                }

                public interface IMemberRepository
                {
                }

                public interface ICopyRepository
                {
                }

                public interface IFineRepository
                {
                }

                public interface INoticeRepository
                {
                }

                public interface IHoldCheck
                {
                }

                public interface INotificationQueue
                {
                }

                public interface IAuditTrail
                {
                }

                /// <implements>use-case/lending.erase-branch-data</implements>
                internal sealed class {|LS2043:EraseBranchDataCommandHandler|}
                {
                    public EraseBranchDataCommandHandler(
                        ILoanRepository loanRepository,
                        IHoldRepository holdRepository,
                        IMemberRepository memberRepository,
                        ICopyRepository copyRepository,
                        IFineRepository fineRepository,
                        INoticeRepository noticeRepository,
                        IHoldCheck holdCheck,
                        INotificationQueue notificationQueue,
                        IAuditTrail auditTrail)
                    {
                    }
                }
                """)],
            [ProjectFile(), WritesUseCase(
                "use-case/lending.erase-branch-data",
                "Erase branch data",
                "aggregate/lending.loan",
                "aggregate/lending.hold",
                "aggregate/lending.member",
                "aggregate/lending.copy",
                "aggregate/lending.fine",
                "aggregate/lending.notice")]);

    /// <summary>LS2043 reports a command handler with seven dependencies whose record writes four aggregates.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2043 reports a command handler with seven dependencies writing four aggregates")]
    public Task ReportsACommandHandlerWithSevenDependenciesWritingFourAggregates() =>
        Verify.AnalyzerWithRecordsAsync<HandlerDependencyBudgetAnalyzer>(
            [("Shop.Lending/Application/Source.cs", """
                namespace Shop.Lending;

                public interface ILoanRepository
                {
                }

                public interface IHoldRepository
                {
                }

                public interface IMemberRepository
                {
                }

                public interface ICopyRepository
                {
                }

                public interface ICurrencyRates
                {
                }

                public interface IAuditTrail
                {
                }

                public interface INotificationQueue
                {
                }

                /// <implements>use-case/lending.erase-branch-data</implements>
                internal sealed class {|LS2043:EraseBranchDataCommandHandler|}
                {
                    public EraseBranchDataCommandHandler(
                        ILoanRepository loanRepository,
                        IHoldRepository holdRepository,
                        IMemberRepository memberRepository,
                        ICopyRepository copyRepository,
                        ICurrencyRates currencyRates,
                        IAuditTrail auditTrail,
                        INotificationQueue notificationQueue)
                    {
                    }
                }
                """)],
            [ProjectFile(), WritesUseCase(
                "use-case/lending.erase-branch-data",
                "Erase branch data",
                "aggregate/lending.loan",
                "aggregate/lending.hold",
                "aggregate/lending.member",
                "aggregate/lending.copy")]);

    /// <summary>LS2043 stays silent for a handler with seven dependencies outside its layers.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2043 stays silent for a handler with seven dependencies outside its layers")]
    public Task StaysSilentOutsideItsLayers() =>
        Verify.AnalyzerAsync<HandlerDependencyBudgetAnalyzer>("""
            namespace Claimwick.Spending;

            public interface IFirstDependency
            {
            }

            public interface ISecondDependency
            {
            }

            public interface IThirdDependency
            {
            }

            public interface IFourthDependency
            {
            }

            public interface IFifthDependency
            {
            }

            public interface ISixthDependency
            {
            }

            public interface ISeventhDependency
            {
            }

            internal sealed class SubmitExpenseCommandHandler
            {
                public SubmitExpenseCommandHandler(
                    IFirstDependency first,
                    ISecondDependency second,
                    IThirdDependency third,
                    IFourthDependency fourth,
                    IFifthDependency fifth,
                    ISixthDependency sixth,
                    ISeventhDependency seventh)
                {
                }
            }
            """, path: "Claimwick.Spending/Domain/Expenses/SubmitExpenseCommandHandler.cs");

    /// <summary>Builds a use-case page listing the aggregates the use case writes.</summary>
    /// <param name="id">The record identifier of the page.</param>
    /// <param name="title">The title of the page.</param>
    /// <param name="writes">The aggregate identifiers the use case writes.</param>
    /// <returns>The path and source text of the additional file.</returns>
    private static (string Path, string Source) WritesUseCase(string id, string title, params string[] writes)
    {
        var dot = id.IndexOf('.', id.IndexOf('/') + 1) + 1;
        var file = string.Concat(id.AsSpan(dot), ".yaml");
        var listed = string.Join(", ", writes.Select(written => "\"" + written + "\""));

        return (
            $"{DocsRoot}/{file}",
            YamlWriter.Write(JsonText.Parse(
                $$"""{"type": "use-case", "id": "{{id}}", "title": "{{title}}", "writes": [{{listed}}]}""")));
    }
}
