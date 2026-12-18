using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Rules.Style;
using LiteSpec.Analyzers.Tests.Support;
using static LiteSpec.Analyzers.Tests.Support.TraceabilityFixtures;

namespace LiteSpec.Analyzers.Tests.Rules;

/// <summary>Tests for the tightened Application-layer analyzer rules.</summary>
public sealed class TightenedApplicationAnalyzersTests
{
    /// <summary>LS2065 reports a second act on the same root in an atomic handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 reports a second act on the same root in an atomic handler")]
    public Task ReportsASecondActOnTheSameRootInAnAtomicHandler() =>
        Verify.AnalyzerWithRecordsAsync<SingleAggregateActAnalyzer>(
            [
                ("Shop.Spending/Domain/Loans/Loan.cs", """
                    namespace Shop.Loans;

                    public sealed class Loan
                    {
                        public void Approve()
                        {
                        }

                        public void Notify()
                        {
                        }
                    }
                    """),
                ("Shop.Spending/Application/Source.cs", """
                    using System.Threading.Tasks;

                    namespace Shop.Loans;

                    public interface ILoanRepository
                    {
                        Task<Loan> LoadAsync(string id);
                    }

                    public sealed record ApproveLoanCommand(string LoanId);

                    /// <implements>use-case/spending.approve-loan</implements>
                    internal sealed class ApproveLoanCommandHandler(ILoanRepository loanRepository)
                    {
                        public async Task Handle(ApproveLoanCommand command)
                        {
                            var loan = await loanRepository.LoadAsync(command.LoanId);
                            loan.Approve();
                            loan.{|LS2065:Notify|}();
                        }
                    }
                    """),
            ],
            [ProjectFile(), ConsistentUseCase("use-case/spending.approve-loan", "Approve loan", "atomic")]);

    /// <summary>LS2065 accepts one act on each distinct root in an atomic handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 accepts one act on each distinct root in an atomic handler")]
    public Task AcceptsOneActOnEachDistinctRootInAnAtomicHandler() =>
        Verify.AnalyzerWithRecordsAsync<SingleAggregateActAnalyzer>(
            [
                ("Shop.Spending/Domain/Loans/Loan.cs", """
                    namespace Shop.Loans;

                    public sealed class Loan
                    {
                        public void Approve()
                        {
                        }
                    }
                    """),
                ("Shop.Spending/Application/Source.cs", """
                    using System.Threading.Tasks;

                    namespace Shop.Loans;

                    public interface ILoanRepository
                    {
                        Task<Loan> LoadAsync(string id);
                    }

                    public sealed record ApproveLoanCommand(string LoanId, string SecondLoanId);

                    /// <implements>use-case/spending.approve-loan</implements>
                    internal sealed class ApproveLoanCommandHandler(ILoanRepository loanRepository)
                    {
                        public async Task Handle(ApproveLoanCommand command)
                        {
                            var loan = await loanRepository.LoadAsync(command.LoanId);
                            var second = await loanRepository.LoadAsync(command.SecondLoanId);
                            loan.Approve();
                            second.Approve();
                        }
                    }
                    """),
            ],
            [ProjectFile(), ConsistentUseCase("use-case/spending.approve-loan", "Approve loan", "atomic")]);

    /// <summary>LS2065 reports a second act reached through a private helper.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 reports a second act reached through a private helper")]
    public Task ReportsASecondActReachedThroughAPrivateHelper() =>
        Verify.AnalyzerAsync<SingleAggregateActAnalyzer>(
            [
                ("Shop.Spending/Domain/Loans/Loan.cs", """
                    namespace Shop.Loans;

                    public sealed class Loan
                    {
                        public void Approve()
                        {
                        }

                        public void Notify()
                        {
                        }
                    }
                    """),
                ("Shop.Spending/Application/Source.cs", """
                    using System.Threading.Tasks;

                    namespace Shop.Loans;

                    public interface ILoanRepository
                    {
                        Task<Loan> LoadAsync(string id);
                    }

                    public sealed record ApproveLoanCommand(string LoanId);

                    internal sealed class ApproveLoanCommandHandler(ILoanRepository loanRepository)
                    {
                        public async Task Handle(ApproveLoanCommand command)
                        {
                            var loan = await loanRepository.LoadAsync(command.LoanId);
                            loan.Approve();
                            NotifyLoan(loan);
                        }

                        private void NotifyLoan(Loan loan)
                        {
                            loan.{|LS2065:Notify|}();
                        }
                    }
                    """),
            ]);

    /// <summary>LS2065 reports a second act reached through a local function.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 reports a second act reached through a local function")]
    public Task ReportsASecondActReachedThroughALocalFunction() =>
        Verify.AnalyzerAsync<SingleAggregateActAnalyzer>(
            [
                ("Shop.Spending/Domain/Loans/Loan.cs", """
                    namespace Shop.Loans;

                    public sealed class Loan
                    {
                        public void Approve()
                        {
                        }

                        public void Notify()
                        {
                        }
                    }
                    """),
                ("Shop.Spending/Application/Source.cs", """
                    using System.Threading.Tasks;

                    namespace Shop.Loans;

                    public interface ILoanRepository
                    {
                        Task<Loan> LoadAsync(string id);
                    }

                    public sealed record ApproveLoanCommand(string LoanId);

                    internal sealed class ApproveLoanCommandHandler(ILoanRepository loanRepository)
                    {
                        public async Task Handle(ApproveLoanCommand command)
                        {
                            var loan = await loanRepository.LoadAsync(command.LoanId);
                            void ActTwice()
                            {
                                loan.Approve();
                                loan.{|LS2065:Notify|}();
                            }

                            ActTwice();
                        }
                    }
                    """),
            ]);

    /// <summary>LS2065 reports a state guard inside a private helper the handler calls.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 reports a state guard inside a private helper")]
    public Task ReportsAStateGuardInsideAPrivateHelper() =>
        Verify.AnalyzerAsync<SingleAggregateActAnalyzer>(
            [
                ("Shop.Spending/Domain/Loans/Loan.cs", """
                    namespace Shop.Loans;

                    public sealed class Loan
                    {
                        public string Status { get; } = string.Empty;

                        public void Approve()
                        {
                        }
                    }
                    """),
                ("Shop.Spending/Application/Source.cs", """
                    using System.Threading.Tasks;

                    namespace Shop.Loans;

                    public interface ILoanRepository
                    {
                        Task<Loan> LoadAsync(string id);
                    }

                    public sealed record ApproveLoanCommand(string LoanId);

                    internal sealed class ApproveLoanCommandHandler(ILoanRepository loanRepository)
                    {
                        public async Task Handle(ApproveLoanCommand command)
                        {
                            var loan = await loanRepository.LoadAsync(command.LoanId);
                            ApproveWhenPending(loan);
                        }

                        private void ApproveWhenPending(Loan loan)
                        {
                            if ({|LS2065:loan.Status|} == "Pending")
                            {
                                loan.Approve();
                            }
                        }
                    }
                    """),
            ]);

    /// <summary>LS2065 reports a guard on a child entity of the loaded root.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 reports a guard on a child entity of the loaded root")]
    public Task ReportsAGuardOnAChildEntityOfTheLoadedRoot() =>
        Verify.AnalyzerAsync<SingleAggregateActAnalyzer>(
            [
                ("Shop.Spending/Domain/Loans/Loan.cs", """
                    using System.Collections.Generic;

                    namespace Shop.Loans;

                    public sealed class LoanLine
                    {
                        public int Quantity { get; }
                    }

                    public sealed class Loan
                    {
                        public List<LoanLine> Lines { get; } = [];

                        public void Approve()
                        {
                        }
                    }
                    """),
                ("Shop.Spending/Application/Source.cs", """
                    using System.Threading.Tasks;

                    namespace Shop.Loans;

                    public interface ILoanRepository
                    {
                        Task<Loan> LoadAsync(string id);
                    }

                    public sealed record ApproveLoanCommand(string LoanId);

                    internal sealed class ApproveLoanCommandHandler(ILoanRepository loanRepository)
                    {
                        public async Task Handle(ApproveLoanCommand command)
                        {
                            var loan = await loanRepository.LoadAsync(command.LoanId);
                            if ({|LS2065:loan.Lines[0].Quantity|} > 0)
                            {
                                loan.Approve();
                            }
                        }
                    }
                    """),
            ]);

    /// <summary>LS2065 reports a property pattern guard on the loaded root.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 reports a property pattern guard on the loaded root")]
    public Task ReportsAPropertyPatternGuardOnTheLoadedRoot() =>
        Verify.AnalyzerAsync<SingleAggregateActAnalyzer>(
            [
                ("Shop.Spending/Domain/Loans/Loan.cs", """
                    namespace Shop.Loans;

                    public sealed class Loan
                    {
                        public string Status { get; } = string.Empty;

                        public void Approve()
                        {
                        }
                    }
                    """),
                ("Shop.Spending/Application/Source.cs", """
                    using System.Threading.Tasks;

                    namespace Shop.Loans;

                    public interface ILoanRepository
                    {
                        Task<Loan> LoadAsync(string id);
                    }

                    public sealed record ApproveLoanCommand(string LoanId);

                    internal sealed class ApproveLoanCommandHandler(ILoanRepository loanRepository)
                    {
                        public async Task Handle(ApproveLoanCommand command)
                        {
                            var loan = await loanRepository.LoadAsync(command.LoanId);
                            if (loan is { {|LS2065:Status|}: "Pending" })
                            {
                                loan.Approve();
                            }
                        }
                    }
                    """),
            ]);

    /// <summary>LS2065 reports a switch expression guard on the loaded root.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 reports a switch expression guard on the loaded root")]
    public Task ReportsASwitchExpressionGuardOnTheLoadedRoot() =>
        Verify.AnalyzerAsync<SingleAggregateActAnalyzer>(
            [
                ("Shop.Spending/Domain/Loans/Loan.cs", """
                    namespace Shop.Loans;

                    public sealed class Loan
                    {
                        public string Status { get; } = string.Empty;

                        public bool Approve()
                        {
                            return true;
                        }

                        public bool GetStatus()
                        {
                            return false;
                        }
                    }
                    """),
                ("Shop.Spending/Application/Source.cs", """
                    using System.Threading.Tasks;

                    namespace Shop.Loans;

                    public interface ILoanRepository
                    {
                        Task<Loan> LoadAsync(string id);
                    }

                    public sealed record ApproveLoanCommand(string LoanId);

                    internal sealed class ApproveLoanCommandHandler(ILoanRepository loanRepository)
                    {
                        public async Task Handle(ApproveLoanCommand command)
                        {
                            var loan = await loanRepository.LoadAsync(command.LoanId);
                            _ = {|LS2065:loan.Status|} switch
                            {
                                "Pending" => loan.Approve(),
                                _ => loan.GetStatus(),
                            };
                        }
                    }
                    """),
            ]);

    /// <summary>LS2065 reports a coalesce guard whose fallback throws.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 reports a coalesce guard whose fallback throws")]
    public Task ReportsACoalesceGuardWhoseFallbackThrows() =>
        Verify.AnalyzerAsync<SingleAggregateActAnalyzer>(
            [
                ("Shop.Spending/Domain/Loans/Loan.cs", """
                    namespace Shop.Loans;

                    public sealed class Loan
                    {
                        public string? Status { get; }

                        public void Approve()
                        {
                        }
                    }
                    """),
                ("Shop.Spending/Application/Source.cs", """
                    using System;
                    using System.Threading.Tasks;

                    namespace Shop.Loans;

                    public interface ILoanRepository
                    {
                        Task<Loan> LoadAsync(string id);
                    }

                    public sealed record ApproveLoanCommand(string LoanId);

                    internal sealed class ApproveLoanCommandHandler(ILoanRepository loanRepository)
                    {
                        public async Task Handle(ApproveLoanCommand command)
                        {
                            var loan = await loanRepository.LoadAsync(command.LoanId);
                            var status = {|LS2065:loan.Status|} ?? throw new InvalidOperationException();
                            _ = status;
                            loan.Approve();
                        }
                    }
                    """),
            ]);

    /// <summary>LS2065 reports a separate guard call before the act on the loaded root.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 reports a separate guard call before the act")]
    public Task ReportsASeparateGuardCallBeforeTheAct() =>
        Verify.AnalyzerAsync<SingleAggregateActAnalyzer>(
            [
                ("Shop.Spending/Domain/Loans/Loan.cs", """
                    namespace Shop.Loans;

                    public sealed class Loan
                    {
                        public void ValidateReady()
                        {
                        }

                        public void Approve()
                        {
                        }
                    }
                    """),
                ("Shop.Spending/Application/Source.cs", """
                    using System.Threading.Tasks;

                    namespace Shop.Loans;

                    public interface ILoanRepository
                    {
                        Task<Loan> LoadAsync(string id);
                    }

                    public sealed record ApproveLoanCommand(string LoanId);

                    internal sealed class ApproveLoanCommandHandler(ILoanRepository loanRepository)
                    {
                        public async Task Handle(ApproveLoanCommand command)
                        {
                            var loan = await loanRepository.LoadAsync(command.LoanId);
                            loan.{|LS2065:ValidateReady|}();
                            loan.Approve();
                        }
                    }
                    """),
            ]);

    /// <summary>LS2065 accepts a null check after a load followed by one act.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 accepts a null check after a load followed by one act")]
    public Task AcceptsANullCheckAfterALoadFollowedByOneAct() =>
        Verify.AnalyzerAsync<SingleAggregateActAnalyzer>(
            [
                ("Shop.Spending/Domain/Loans/Loan.cs", """
                    namespace Shop.Loans;

                    public sealed class Loan
                    {
                        public void Approve()
                        {
                        }
                    }
                    """),
                ("Shop.Spending/Application/Source.cs", """
                    using System.Threading.Tasks;

                    namespace Shop.Loans;

                    public interface ILoanRepository
                    {
                        Task<Loan?> FindAsync(string id);
                    }

                    public sealed record ApproveLoanCommand(string LoanId);

                    internal sealed class ApproveLoanCommandHandler(ILoanRepository loanRepository)
                    {
                        public async Task Handle(ApproveLoanCommand command)
                        {
                            var loan = await loanRepository.FindAsync(command.LoanId);
                            if (loan is null)
                            {
                                return;
                            }

                            loan.Approve();
                        }
                    }
                    """),
            ]);

    private const string AggregateStubs = """
        namespace Claimwick.Spending.Domain;

        public abstract class AggregateRoot<TId>;

        public abstract class Entity<TId>;

        public interface IStronglyTypedId;

        public readonly record struct ExpenseId(System.Guid Value);

        public readonly record struct ExpenseLineId(System.Guid Value);
        """;

    private const string ExpenseRoot = """
        namespace Claimwick.Spending.Domain.Expenses;

        public sealed class Expense : AggregateRoot<ExpenseId>
        {
            public Expense(ExpenseId id)
            {
            }
        }
        """;

    /// <summary>LS1014 accepts an Application handler constructing an immutable Domain value record.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts an Application handler constructing an immutable Domain value record")]
    public Task AcceptsAHandlerConstructingAnImmutableDomainValueRecord() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", AggregateStubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", ExpenseRoot),
                ("Claimwick.Spending/Domain/Expenses/Values/ClaimedAmount.cs", """
                    namespace Claimwick.Spending.Domain.Expenses.Values;

                    public sealed record ClaimedAmount(decimal Amount);
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses.Values;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal void Handle()
                        {
                            var amount = new ClaimedAmount(2m);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports an Application handler constructing a mutable Domain value record.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports an Application handler constructing a mutable Domain value record")]
    public Task ReportsAHandlerConstructingAMutableDomainValueRecord() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", AggregateStubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", ExpenseRoot),
                ("Claimwick.Spending/Domain/Expenses/Values/ClaimedAmount.cs", """
                    namespace Claimwick.Spending.Domain.Expenses.Values;

                    public record struct ClaimedAmount(decimal Amount);
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses.Values;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal void Handle()
                        {
                            var amount = new {|LS1014:ClaimedAmount|}(2m);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports an Application handler constructing a DomainException refusal.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports an Application handler constructing a DomainException refusal")]
    public Task ReportsAHandlerConstructingADomainExceptionRefusal() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", AggregateStubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", ExpenseRoot),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseDomainException.cs", """
                    namespace Claimwick.Spending.Domain.Expenses.Exceptions;

                    public sealed class ExpenseDomainException : System.Exception
                    {
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses.Exceptions;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal void Handle()
                        {
                            throw new {|LS1014:ExpenseDomainException|}();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts a repository throwing its DomainException not-found refusal.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a repository throwing its DomainException not-found refusal")]
    public Task AcceptsARepositoryThrowingItsDomainExceptionRefusal() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", AggregateStubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", ExpenseRoot),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseDomainException.cs", """
                    namespace Claimwick.Spending.Domain.Expenses.Exceptions;

                    public abstract class DomainException : System.Exception
                    {
                    }

                    public sealed class ExpenseDomainException : DomainException
                    {
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/IExpenseRepository.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public interface IExpenseRepository
                    {
                        System.Threading.Tasks.Task<Expense> GetByIdAsync(ExpenseId id, System.Threading.CancellationToken cancellationToken);
                    }
                    """),
                ("Claimwick.Spending/Infrastructure/Persistence/ExpenseRepository.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Domain.Expenses.Exceptions;

                    namespace Claimwick.Spending.Infrastructure.Persistence;

                    internal sealed class ExpenseRepository : IExpenseRepository
                    {
                        public System.Threading.Tasks.Task<Expense> GetByIdAsync(ExpenseId id, System.Threading.CancellationToken cancellationToken)
                        {
                            throw new ExpenseDomainException();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2043 reports a handler whose dependency bag hides seven dependencies.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2043 reports a handler whose dependency bag hides seven dependencies")]
    public Task ReportsAHandlerWhoseDependencyBagHidesSevenDependencies() =>
        Verify.AnalyzerAsync<HandlerDependencyBudgetAnalyzer>("""
            namespace Claimwick.Spending;

            public interface IExpenseRepository
            {
            }

            public interface ILoanRepository
            {
            }

            public interface IEmployeeRepository
            {
            }

            public sealed record ExpenseDependencies(IExpenseRepository Expenses, ILoanRepository Loans, IEmployeeRepository Employees);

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

            internal sealed class {|LS2043:SubmitExpenseCommandHandler|}
            {
                public SubmitExpenseCommandHandler(
                    ExpenseDependencies dependencies,
                    IPolicyReader policyReader,
                    IReceiptStore receiptStore,
                    ICurrencyRates currencyRates,
                    IAuditTrail auditTrail)
                {
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2043 accepts a handler beside the message context plumbing.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2043 accepts a handler beside the message context plumbing")]
    public Task AcceptsAHandlerBesideTheMessageContextPlumbing() =>
        Verify.AnalyzerAsync<HandlerDependencyBudgetAnalyzer>("""
            namespace Claimwick.Spending;

            public interface IMessageContext<TMessage>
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
                    IMessageContext<SubmitExpenseCommand> messageContext,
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

    /// <summary>LS2011 reports a query handler holding a bag interface that exposes a repository.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 reports a query handler holding a bag interface that exposes a repository")]
    public Task ReportsAQueryHandlerHoldingABagInterface() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface ILoanRepository
            {
                object GetById(object id);
            }

            public interface ILoanDependencies
            {
                ILoanRepository LoanRepository { get; }
            }

            internal sealed class ListLoansQueryHandler({|LS2011:ILoanDependencies|} dependencies)
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 reports a reaction holding a wrapper interface that extends a repository.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 reports a reaction holding a wrapper interface that extends a repository")]
    public Task ReportsAReactionHoldingAWrapperInterface() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface IEventHandler<TEvent>
            {
            }

            public sealed record LoanBorrowedEvent(string LoanId);

            public interface ILoanRepository
            {
                void Store(object loan);
            }

            public interface ILoanStore : ILoanRepository
            {
            }

            internal sealed class BorrowCopyOnLoanBorrowedEventHandler({|LS2011:ILoanStore|} loanStore)
                : IEventHandler<LoanBorrowedEvent>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 accepts a query handler holding a bag that exposes only the read context.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 accepts a query handler holding a bag that exposes only the read context")]
    public Task AcceptsAQueryHandlerHoldingAReadContextBag() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface IReadDbContext
            {
            }

            public interface ILoanReadDependencies
            {
                IReadDbContext ReadContext { get; }
            }

            internal sealed class ListLoansQueryHandler(ILoanReadDependencies dependencies)
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2012 reports a handler throwing a permission exception variant.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#enforce-target-authorization-in-the-pipeline</proves>
    [Fact(DisplayName = "LS2012 reports a handler throwing a permission exception variant")]
    public Task ReportsAHandlerThrowingAPermissionExceptionVariant() =>
        Verify.AnalyzerAsync<HandlerAuthorizationAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public sealed class LoanPermissionDomainException : Exception { }

            public sealed record RenewLoanCommand(Guid LoanId);

            internal sealed class RenewLoanCommandHandler
            {
                public void Handle(RenewLoanCommand command)
                {
                    throw new {|LS2012:LoanPermissionDomainException|}();
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2012 reports an inline claims check inside a handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#enforce-target-authorization-in-the-pipeline</proves>
    [Fact(DisplayName = "LS2012 reports an inline claims check inside a handler")]
    public Task ReportsAnInlineClaimsCheckInsideAHandler() =>
        Verify.AnalyzerAsync<HandlerAuthorizationAnalyzer>("""
            using System;
            using System.Security.Claims;

            namespace Shop.Loans;

            public sealed record RenewLoanCommand(Guid LoanId);

            internal sealed class RenewLoanCommandHandler
            {
                public void Handle(RenewLoanCommand command, ClaimsPrincipal principal)
                {
                    if (principal.{|LS2012:HasClaim|}("permission", "renew"))
                    {
                    }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2012 reports an inline holder check inside a handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#enforce-target-authorization-in-the-pipeline</proves>
    [Fact(DisplayName = "LS2012 reports an inline holder check inside a handler")]
    public Task ReportsAnInlineHolderCheckInsideAHandler() =>
        Verify.AnalyzerAsync<HandlerAuthorizationAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public static class HolderGuard
            {
                public static void RequireHolder()
                {
                }
            }

            public sealed record RenewLoanCommand(Guid LoanId);

            internal sealed class RenewLoanCommandHandler
            {
                public void Handle(RenewLoanCommand command)
                {
                    HolderGuard.{|LS2012:RequireHolder|}();
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2012 accepts a clean handler that throws a domain refusal.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#enforce-target-authorization-in-the-pipeline</proves>
    [Fact(DisplayName = "LS2012 accepts a clean handler that throws a domain refusal")]
    public Task AcceptsACleanHandlerThatThrowsADomainRefusal() =>
        Verify.AnalyzerAsync<HandlerAuthorizationAnalyzer>("""
            using System;

            namespace Claimwick.Spending;

            public sealed class ExpenseNotFoundException : Exception { }

            public sealed record SubmitExpenseCommand(Guid ExpenseId);

            internal sealed class SubmitExpenseCommandHandler
            {
                public void Handle(SubmitExpenseCommand command)
                {
                    if (command.ExpenseId == Guid.Empty)
                    {
                        throw new ExpenseNotFoundException();
                    }
                }
            }
            """, path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2013 reports an audit target traced through a single-assignment local.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#declare-the-audit-target-and-reason-beside-the-message</proves>
    [Fact(DisplayName = "LS2013 reports an audit target traced through a single-assignment local")]
    public Task ReportsAnAuditTargetTracedThroughALocal() =>
        Verify.AnalyzerAsync<HandlerAuditValueAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public interface IAuditScope
            {
                IAuditScope WithTarget(object target);
                IAuditScope WithReason(string reason);
            }

            public sealed record RenewLoanCommand(Guid LoanId);

            internal sealed class RenewLoanCommandHandler
            {
                public void Handle(RenewLoanCommand command, IAuditScope audit)
                {
                    var id = command.LoanId;
                    audit.{|LS2013:WithTarget|}(id);
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2013 reports a manual audit target when an audit definition exists for the message.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#declare-the-audit-target-and-reason-beside-the-message</proves>
    [Fact(DisplayName = "LS2013 reports a manual audit target when an audit definition exists")]
    public Task ReportsAManualAuditTargetWhenADefinitionExists() =>
        Verify.AnalyzerAsync<HandlerAuditValueAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public interface IAuditScope
            {
                IAuditScope WithTarget(object target);
                IAuditScope WithReason(string reason);
            }

            public interface IAuditDefinition<TMessage>
            {
            }

            public sealed record RenewLoanCommand(Guid LoanId);

            public sealed class RenewLoanAuditDefinition : IAuditDefinition<RenewLoanCommand>
            {
            }

            public sealed class Loan
            {
                public Guid Id { get; }
            }

            public interface ILoanRepository
            {
                Loan GetById(Guid id);
            }

            internal sealed class RenewLoanCommandHandler(ILoanRepository loanRepository)
            {
                public void Handle(RenewLoanCommand command, IAuditScope audit)
                {
                    var loan = loanRepository.GetById(command.LoanId);
                    audit.{|LS2013:WithTarget|}(loan.Id);
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2013 accepts a clean handler whose audit target comes from the loaded aggregate.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#declare-the-audit-target-and-reason-beside-the-message</proves>
    [Fact(DisplayName = "LS2013 accepts a clean handler whose audit target comes from the loaded aggregate")]
    public Task AcceptsACleanHandlerWithAnAggregateAuditTarget() =>
        Verify.AnalyzerAsync<HandlerAuditValueAnalyzer>("""
            using System;

            namespace Claimwick.Spending;

            public interface IAuditScope
            {
                IAuditScope WithTarget(object target);
                IAuditScope WithReason(string reason);
            }

            public sealed class Expense
            {
                public Guid Id { get; }
            }

            public interface IExpenseRepository
            {
                Expense GetById(Guid id);
            }

            public sealed record SubmitExpenseCommand(Guid ExpenseId);

            internal sealed class SubmitExpenseCommandHandler(IExpenseRepository expenseRepository)
            {
                public void Handle(SubmitExpenseCommand command, IAuditScope audit)
                {
                    var expense = expenseRepository.GetById(command.ExpenseId);
                    var expenseId = expense.Id;
                    audit.WithTarget(expenseId);
                }
            }
            """, path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2015 reports a loop write reached through a private helper.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2015 reports a loop write reached through a private helper")]
    public Task ReportsALoopWriteReachedThroughAPrivateHelper() =>
        Verify.AnalyzerAsync<HandlerLoopWriteAnalyzer>("""
            using System.Collections.Generic;

            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public interface ILoanRepository
            {
                void Store(Loan loan);
            }

            public sealed record ExpireLoansCommand(int Count);

            internal sealed class ExpireLoansCommandHandler(ILoanRepository loanRepository)
            {
                public void Handle(ExpireLoansCommand command, List<Loan> loans)
                {
                    foreach (var loan in loans)
                    {
                        {|LS2015:StoreLoan|}(loan);
                    }
                }

                private void StoreLoan(Loan loan)
                {
                    loanRepository.Store(loan);
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2015 reports a loop write reached through two helper hops.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2015 reports a loop write reached through two helper hops")]
    public Task ReportsALoopWriteReachedThroughTwoHelperHops() =>
        Verify.AnalyzerAsync<HandlerLoopWriteAnalyzer>("""
            using System.Collections.Generic;

            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public interface ILoanRepository
            {
                void Store(Loan loan);
            }

            public sealed record ExpireLoansCommand(int Count);

            internal sealed class ExpireLoansCommandHandler(ILoanRepository loanRepository)
            {
                public void Handle(ExpireLoansCommand command, List<Loan> loans)
                {
                    foreach (var loan in loans)
                    {
                        {|LS2015:ExpireLoan|}(loan);
                    }
                }

                private void ExpireLoan(Loan loan) => StoreLoan(loan);

                private void StoreLoan(Loan loan)
                {
                    loanRepository.Store(loan);
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2015 reports a document session store in a loop.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2015 reports a document session store in a loop")]
    public Task ReportsADocumentSessionStoreInALoop() =>
        Verify.AnalyzerAsync<HandlerLoopWriteAnalyzer>("""
            using System.Collections.Generic;

            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public interface IDocumentSession
            {
                void Store(Loan loan);
            }

            public sealed record ExpireLoansCommand(int Count);

            internal sealed class ExpireLoansCommandHandler(IDocumentSession session)
            {
                public void Handle(ExpireLoansCommand command, List<Loan> loans)
                {
                    foreach (var loan in loans)
                    {
                        session.{|LS2015:Store|}(loan);
                    }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2015 reports a database context add in a loop.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2015 reports a database context add in a loop")]
    public Task ReportsADatabaseContextAddInALoop() =>
        Verify.AnalyzerAsync<HandlerLoopWriteAnalyzer>("""
            using System.Collections.Generic;

            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public abstract class DbContext
            {
                public void Add(object entity)
                {
                }
            }

            public sealed record ImportLoansCommand(int Count);

            internal sealed class ImportLoansCommandHandler(DbContext context)
            {
                public void Handle(ImportLoansCommand command, List<Loan> loans)
                {
                    foreach (var loan in loans)
                    {
                        context.{|LS2015:Add|}(loan);
                    }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2015 reports a staged write through a dependency bag in a loop.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2015 reports a staged write through a dependency bag in a loop")]
    public Task ReportsAStagedWriteThroughABagInALoop() =>
        Verify.AnalyzerAsync<HandlerLoopWriteAnalyzer>("""
            using System.Collections.Generic;

            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public interface ILoanRepository
            {
                void Store(Loan loan);
            }

            public interface ILoanWrites
            {
                ILoanRepository Loans { get; }

                void StoreAll(List<Loan> loans);
            }

            public sealed record ExpireLoansCommand(int Count);

            internal sealed class ExpireLoansCommandHandler(ILoanWrites writes)
            {
                public void Handle(ExpireLoansCommand command, List<Loan> loans)
                {
                    foreach (var loan in loans)
                    {
                        writes.{|LS2015:StoreAll|}(loans);
                    }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2015 accepts a clean loop that only builds a result list.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2015 accepts a clean loop that only builds a result list")]
    public Task AcceptsACleanLoopThatOnlyBuildsAResultList() =>
        Verify.AnalyzerAsync<HandlerLoopWriteAnalyzer>("""
            using System;
            using System.Collections.Generic;

            namespace Claimwick.Spending;

            public sealed class Expense
            {
                public Guid Id { get; }

                public void Expire(DateTime now) { }
            }

            public sealed record ExpireExpensesCommand(DateTime Now);

            internal sealed class ExpireExpensesCommandHandler
            {
                public List<Guid> Handle(ExpireExpensesCommand command, List<Expense> expenses)
                {
                    var expired = new List<Guid>();
                    foreach (var expense in expenses)
                    {
                        expense.Expire(command.Now);
                        expired.Add(expense.Id);
                    }

                    return expired;
                }
            }
            """, path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2046 reports a loop read reached through two helper hops.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2046 reports a loop read reached through two helper hops")]
    public Task ReportsALoopReadReachedThroughTwoHelperHops() =>
        Verify.AnalyzerAsync<HandlerLoopReadAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public interface ILoanRepository
            {
                Task<Loan?> FindByIdAsync(int id, CancellationToken cancellationToken);
            }

            internal sealed class CollectLoansQueryHandler(ILoanRepository loanRepository)
            {
                public async Task<List<Loan>> HandleAsync(List<int> ids, CancellationToken cancellationToken)
                {
                    var loans = new List<Loan>();
                    foreach (var id in ids)
                    {
                        var loan = await {|LS2046:LoadLoanAsync|}(id, cancellationToken).ConfigureAwait(false);
                        if (loan is not null)
                        {
                            loans.Add(loan);
                        }
                    }

                    return loans;
                }

                private async Task<Loan?> LoadLoanAsync(int id, CancellationToken cancellationToken) =>
                    await LoadCoreAsync(id, cancellationToken).ConfigureAwait(false);

                private async Task<Loan?> LoadCoreAsync(int id, CancellationToken cancellationToken) =>
                    await loanRepository.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2046 reports an asynchronous read inside a Task.WhenAll fan-out.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2046 reports an asynchronous read inside a Task.WhenAll fan-out")]
    public Task ReportsAReadInsideATaskWhenAllFanOut() =>
        Verify.AnalyzerAsync<HandlerLoopReadAnalyzer>("""
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public interface ILoanRepository
            {
                Task<Loan?> FindByIdAsync(int id, CancellationToken cancellationToken);
            }

            internal sealed class CollectLoansQueryHandler(ILoanRepository loanRepository)
            {
                public async Task HandleAsync(List<int> ids, CancellationToken cancellationToken)
                {
                    await Task.WhenAll(ids.Select(async id => await loanRepository.{|LS2046:FindByIdAsync|}(id, cancellationToken).ConfigureAwait(false))).ConfigureAwait(false);
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2046 reports a document session load in a loop.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2046 reports a document session load in a loop")]
    public Task ReportsADocumentSessionLoadInALoop() =>
        Verify.AnalyzerAsync<HandlerLoopReadAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public interface IDocumentSession
            {
                Task<Loan?> LoadAsync(int id, CancellationToken cancellationToken);
            }

            internal sealed class CollectLoansQueryHandler(IDocumentSession session)
            {
                public async Task<List<Loan>> HandleAsync(List<int> ids, CancellationToken cancellationToken)
                {
                    var loans = new List<Loan>();
                    foreach (var id in ids)
                    {
                        var loan = await session.{|LS2046:LoadAsync|}(id, cancellationToken).ConfigureAwait(false);
                        if (loan is not null)
                        {
                            loans.Add(loan);
                        }
                    }

                    return loans;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2046 reports a database set find in a loop.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2046 reports a database set find in a loop")]
    public Task ReportsADatabaseSetFindInALoop() =>
        Verify.AnalyzerAsync<HandlerLoopReadAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public class DbSet<T>
            {
                public Task<T?> FindAsync(object[] keyValues, CancellationToken cancellationToken) => Task.FromResult(default(T));
            }

            public abstract class DbContext
            {
                public DbSet<T> Set<T>() where T : class => new();
            }

            internal sealed class CollectLoansQueryHandler(DbContext context)
            {
                public async Task<List<Loan>> HandleAsync(List<int> ids, CancellationToken cancellationToken)
                {
                    var loans = new List<Loan>();
                    foreach (var id in ids)
                    {
                        var loan = await context.Set<Loan>().{|LS2046:FindAsync|}([id], cancellationToken).ConfigureAwait(false);
                        if (loan is not null)
                        {
                            loans.Add(loan);
                        }
                    }

                    return loans;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2046 accepts a clean loop over already loaded rows.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2046 accepts a clean loop over already loaded rows")]
    public Task AcceptsACleanLoopOverAlreadyLoadedRows() =>
        Verify.AnalyzerAsync<HandlerLoopReadAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Claimwick.Spending;

            public sealed class Expense
            {
                public decimal Amount { get; }
            }

            public interface IExpenseRepository
            {
                Task<IReadOnlyList<Expense>> LoadDueAsync(CancellationToken cancellationToken);
            }

            internal sealed class ListExpensesQueryHandler(IExpenseRepository expenseRepository)
            {
                public async Task<decimal> HandleAsync(CancellationToken cancellationToken)
                {
                    var due = await expenseRepository.LoadDueAsync(cancellationToken).ConfigureAwait(false);
                    var total = 0m;
                    foreach (var expense in due)
                    {
                        total += expense.Amount;
                    }

                    return total;
                }
            }
            """, path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2049 reports an InvalidOperationException throw in a mappings class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2049 reports an InvalidOperationException throw in a mappings class")]
    public Task ReportsAnInvalidOperationThrowInAMappingsClass() =>
        Verify.AnalyzerAsync<PureApplicationMapperAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public sealed record ReadLoanQueryResult(decimal Amount);

            internal static class ReadLoanMappings
            {
                public static ReadLoanQueryResult ToResult(Loan? loan) =>
                    loan is null ? throw new {|LS2049:InvalidOperationException|}("missing") : new ReadLoanQueryResult(0m);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2049 reports text building in a mappings class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2049 reports text building in a mappings class")]
    public Task ReportsTextBuildingInAMappingsClass() =>
        Verify.AnalyzerAsync<PureApplicationMapperAnalyzer>("""
            using System.Text;

            namespace Shop.Loans;

            public sealed class Loan
            {
                public decimal Amount { get; }
            }

            internal static class ReadLoanMappings
            {
                public static string ToText(Loan loan) =>
                    new {|LS2049:StringBuilder|}().ToString();
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2049 reports a bag parameter that holds a repository in a mappings class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2049 reports a bag parameter that holds a repository in a mappings class")]
    public Task ReportsABagParameterInAMappingsClass() =>
        Verify.AnalyzerAsync<PureApplicationMapperAnalyzer>("""
            namespace Shop.Loans;

            public sealed class Loan
            {
                public decimal Amount { get; }
            }

            public interface ILoanRepository
            {
            }

            public interface ILoanServices
            {
                ILoanRepository Loans { get; }
            }

            public sealed record ReadLoanQueryResult(decimal Amount);

            internal static class ReadLoanMappings
            {
                public static ReadLoanQueryResult ToResult(Loan loan, {|LS2049:ILoanServices|} services) =>
                    new(loan.Amount);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2049 accepts a clean pure mappings class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2049 accepts a clean pure mappings class")]
    public Task AcceptsACleanPureMappingsClass() =>
        Verify.AnalyzerAsync<PureApplicationMapperAnalyzer>("""
            namespace Claimwick.Spending;

            public sealed class Expense
            {
                public decimal Amount { get; }
            }

            public sealed record ReadExpenseQueryResult(decimal Amount);

            internal static class ReadExpenseMappings
            {
                public static ReadExpenseQueryResult ToResult(Expense expense) =>
                    new(expense.Amount);
            }
            """, path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2050 reports a document session held by a parser.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2050 reports a document session held by a parser")]
    public Task ReportsADocumentSessionHeldByAParser() =>
        Verify.AnalyzerAsync<PureMessageParserAnalyzer>("""
            namespace Shop.Loans;

            public sealed record SubmitLoanCommand(string Amount);

            public sealed record ParsedLoan(decimal Amount);

            public interface IMessageParser<TMessage, TParsed>
            {
                TParsed Parse(TMessage message);
            }

            public interface IDocumentSession
            {
            }

            internal sealed class SubmitLoanCommandParser({|LS2050:IDocumentSession|} session)
                : IMessageParser<SubmitLoanCommand, ParsedLoan>
            {
                public ParsedLoan Parse(SubmitLoanCommand message) => new(0m);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2050 reports a database context held by a parser.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2050 reports a database context held by a parser")]
    public Task ReportsADatabaseContextHeldByAParser() =>
        Verify.AnalyzerAsync<PureMessageParserAnalyzer>("""
            namespace Shop.Loans;

            public sealed record SubmitLoanCommand(string Amount);

            public sealed record ParsedLoan(decimal Amount);

            public interface IMessageParser<TMessage, TParsed>
            {
                TParsed Parse(TMessage message);
            }

            public abstract class DbContext
            {
            }

            internal sealed class SubmitLoanCommandParser({|LS2050:DbContext|} context)
                : IMessageParser<SubmitLoanCommand, ParsedLoan>
            {
                public ParsedLoan Parse(SubmitLoanCommand message) => new(0m);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2050 accepts a clean parser that holds only parsed values.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2050 accepts a clean parser that holds only parsed values")]
    public Task AcceptsACleanParserHoldingOnlyParsedValues() =>
        Verify.AnalyzerAsync<PureMessageParserAnalyzer>("""
            namespace Claimwick.Spending;

            public sealed record SubmitExpenseCommand(string Amount);

            public sealed record ParsedExpense(decimal Amount);

            public interface IMessageParser<TMessage, TParsed>
            {
                TParsed Parse(TMessage message);
            }

            internal sealed class SubmitExpenseCommandParser
                : IMessageParser<SubmitExpenseCommand, ParsedExpense>
            {
                public ParsedExpense Parse(SubmitExpenseCommand message) =>
                    new(decimal.TryParse(message.Amount, out var amount) ? amount : 0m);
            }
            """, path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2063 reports an unfiltered database set query in a tenant-scoped handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 reports an unfiltered database set query in a tenant-scoped handler")]
    public Task ReportsAnUnfilteredDatabaseSetQuery() =>
        Verify.AnalyzerAsync<QueryTenantFilterAnalyzer>("""
            using System;
            using System.Linq;

            namespace Shop.Loans;

            public sealed class Expense
            {
                public Guid TenantId { get; set; }

                public string Name { get; set; } = "";
            }

            public interface IReadDbContext
            {
                IQueryable<T> Set<T>() where T : class;
            }

            public sealed record ListExpensesQuery(Guid TenantId);

            public interface IQueryHandler<TQuery, TResult>
            {
            }

            internal sealed class ListExpensesQueryHandler : IQueryHandler<ListExpensesQuery, int>
            {
                public IQueryable<Expense> Handle(ListExpensesQuery query, IReadDbContext readContext) =>
                    readContext.{|LS2063:Set|}<Expense>();
            }
            """, assemblyName: "Claimwick.Spending", path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2063 accepts a database set query filtered by a tenant equality.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 accepts a database set query filtered by a tenant equality")]
    public Task AcceptsADatabaseSetQueryFilteredByTenantEquality() =>
        Verify.AnalyzerAsync<QueryTenantFilterAnalyzer>("""
            using System;
            using System.Linq;

            namespace Claimwick.Spending;

            public sealed class Expense
            {
                public Guid TenantId { get; set; }

                public string Name { get; set; } = "";
            }

            public interface IReadDbContext
            {
                IQueryable<T> Set<T>() where T : class;
            }

            public sealed record ListExpensesQuery(Guid TenantId);

            public interface IQueryHandler<TQuery, TResult>
            {
            }

            internal sealed class ListExpensesQueryHandler : IQueryHandler<ListExpensesQuery, int>
            {
                public IQueryable<Expense> Handle(ListExpensesQuery query, IReadDbContext readContext) =>
                    readContext.Set<Expense>().Where(expense => expense.TenantId.Equals(query.TenantId));
            }
            """, assemblyName: "Claimwick.Spending", path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2063 reports a database set query filtered only by a non-empty tenant check.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 reports a database set query filtered only by a non-empty tenant check")]
    public Task ReportsADatabaseSetQueryFilteredOnlyByNonEmptyTenant() =>
        Verify.AnalyzerAsync<QueryTenantFilterAnalyzer>("""
            using System;
            using System.Linq;

            namespace Shop.Loans;

            public sealed class Expense
            {
                public Guid TenantId { get; set; }

                public string Name { get; set; } = "";
            }

            public interface IReadDbContext
            {
                IQueryable<T> Set<T>() where T : class;
            }

            public sealed record ListExpensesQuery(Guid TenantId);

            public interface IQueryHandler<TQuery, TResult>
            {
            }

            internal sealed class ListExpensesQueryHandler : IQueryHandler<ListExpensesQuery, int>
            {
                public IQueryable<Expense> Handle(ListExpensesQuery query, IReadDbContext readContext) =>
                    readContext.{|LS2063:Set|}<Expense>().Where(expense => expense.TenantId != Guid.Empty);
            }
            """, assemblyName: "Claimwick.Spending", path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2063 reports a database set query whose tenant equality sits in a disjunction.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 reports a database set query whose tenant equality sits in a disjunction")]
    public Task ReportsADatabaseSetQueryWithDisjunctionTenantEquality() =>
        Verify.AnalyzerAsync<QueryTenantFilterAnalyzer>("""
            using System;
            using System.Linq;

            namespace Shop.Loans;

            public sealed class Expense
            {
                public Guid TenantId { get; set; }

                public string Name { get; set; } = "";
            }

            public interface IReadDbContext
            {
                IQueryable<T> Set<T>() where T : class;
            }

            public sealed record ListExpensesQuery(Guid TenantId);

            public interface IQueryHandler<TQuery, TResult>
            {
            }

            internal sealed class ListExpensesQueryHandler : IQueryHandler<ListExpensesQuery, int>
            {
                public IQueryable<Expense> Handle(ListExpensesQuery query, IReadDbContext readContext) =>
                    readContext.{|LS2063:Set|}<Expense>().Where(expense => expense.TenantId == query.TenantId || expense.Name == "other");
            }
            """, assemblyName: "Claimwick.Spending", path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2015 reports a loop write reached through a local function.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2015 reports a loop write reached through a local function")]
    public Task ReportsALoopWriteReachedThroughALocalFunction() =>
        Verify.AnalyzerAsync<HandlerLoopWriteAnalyzer>("""
            using System.Collections.Generic;

            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public interface ILoanRepository
            {
                void Store(Loan loan);
            }

            public sealed record ExpireLoansCommand(int Count);

            internal sealed class ExpireLoansCommandHandler(ILoanRepository loanRepository)
            {
                public void Handle(ExpireLoansCommand command, List<Loan> loans)
                {
                    void StoreLoan(Loan loan)
                    {
                        loanRepository.Store(loan);
                    }

                    foreach (var loan in loans)
                    {
                        {|LS2015:StoreLoan|}(loan);
                    }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2063 accepts Marten ForTenant on the Query receiver chain or on an intermediate local variable.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 accepts Marten ForTenant on the Query receiver chain and local session variable")]
    public Task AcceptsMartenForTenantOnReceiverAndLocalSession() =>
        Verify.AnalyzerAsync<QueryTenantFilterAnalyzer>("""
            using System;
            using System.Linq;

            namespace Marten.Linq
            {
                public interface IMartenQueryable<T> : IQueryable<T>;
            }

            namespace Marten
            {
                using Marten.Linq;

                public interface IQuerySession
                {
                    IMartenQueryable<T> Query<T>();

                    IQuerySession ForTenant(string tenantId);
                }
            }

            namespace Claimwick.Spending
            {
                using Marten;

                public sealed class ExpenseReadModel
                {
                    public Guid TenantId { get; set; }

                    public string Name { get; set; } = "";
                }

                public sealed record ListExpensesQuery(Guid TenantId);

                public interface IQueryHandler<TQuery, TResult>
                {
                }

                internal sealed class ListExpensesQueryHandler : IQueryHandler<ListExpensesQuery, int>
                {
                    public IQueryable<ExpenseReadModel> Direct(ListExpensesQuery query, IQuerySession session) =>
                        session.ForTenant(query.TenantId.ToString()).Query<ExpenseReadModel>().Where(expense => expense.Name == "travel");

                    public IQueryable<ExpenseReadModel> ViaLocal(ListExpensesQuery query, IQuerySession session)
                    {
                        var tenantSession = session.ForTenant(query.TenantId.ToString());
                        return tenantSession.Query<ExpenseReadModel>().Where(expense => expense.Name == "travel");
                    }
                }
            }
            """, assemblyName: "Claimwick.Spending", path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS3006 still reports a method past its parameter budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 still reports a method past its parameter budget")]
    public Task ReportsAMethodPastItsParameterBudget() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpensePolicies.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpensePolicies
                    {
                        public void {|LS3006:ApproveExpense|}(string employee, string department, string project, string currency, decimal amount, string note)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2049 accepts port data records and session-named value records while rejecting port service interfaces.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2049 accepts port data records and session-named value records while rejecting port service interfaces")]
    public Task AcceptsPortDataRecordsAndSessionValueRecordsInAMappingsClass() =>
        Verify.AnalyzerAsync<PureApplicationMapperAnalyzer>("""
            namespace Claimwick.Spending.Ports.Receipts
            {
                public sealed record ReceiptScanProfile(string Merchant, decimal Total);

                public interface IReceiptScannerPort
                {
                }
            }

            namespace Claimwick.Spending.Application.SubmitExpense
            {
                using Claimwick.Spending.Ports.Receipts;

                public sealed record ReviewSession(string Reviewer);

                public sealed record SubmitExpenseResult(string Merchant, string Reviewer);

                internal static class SubmitExpenseMappings
                {
                    public static SubmitExpenseResult ToResult(ReceiptScanProfile scan, ReviewSession session) =>
                        new(scan.Merchant, session.Reviewer);

                    public static SubmitExpenseResult FromPort({|LS2049:IReceiptScannerPort|} port) =>
                        new("a", "b");
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseMappings.cs");

    /// <summary>LS2021 allows a context loader to hold the query mediator and rejects the command mediator.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2021 allows a context loader to hold the query mediator and rejects the command mediator")]
    public Task AllowsContextLoaderToHoldQueryMediatorAndRejectsCommandMediator() =>
        Verify.AnalyzerAsync<MessageSentOutsideEntryPointAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public interface IQueryMediator
            {
            }

            public interface ICommandMediator
            {
            }

            internal sealed class SubmitExpenseContextLoader(
                IQueryMediator queries,
                {|LS2021:ICommandMediator|} commands)
            {
                public IQueryMediator Queries { get; } = queries;

                public {|LS2021:ICommandMediator|} Commands { get; } = commands;
            }
            """, assemblyName: "Claimwick.Spending", path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseContextLoader.cs");

    /// <summary>LS3009 allows a static cross-module command dispatch factory returning CommandMediationSettings.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3009 allows a static cross-module command dispatch factory returning CommandMediationSettings")]
    public Task AllowsCrossModuleCommandDispatchFactoryOnInputsRecord() =>
        Verify.AnalyzerAsync<PureMessagePartRecordAnalyzer>("""
            namespace Claimwick.Identity.Contracts.People.EraseIdentity.Inputs;

            public sealed class CommandMediationSettings
            {
                public string Identity { get; init; } = string.Empty;
            }

            public sealed record EraseIdentityCommand(string PersonId)
            {
                public static (EraseIdentityCommand Command, CommandMediationSettings Settings) ForSystem(System.Guid tenantId, string personId)
                {
                    if (tenantId == System.Guid.Empty)
                    {
                        throw new System.ArgumentException("Tenant identity is required.", nameof(tenantId));
                    }

                    var command = new EraseIdentityCommand(personId);
                    var settings = new CommandMediationSettings { Identity = "system" };
                    return (command, settings);
                }

                public static string {|LS3009:FormatPerson|}(string personId)
                {
                    var trimmed = personId.Trim();
                    return trimmed.ToUpperInvariant();
                }
            }
            """, assemblyName: "Claimwick.Identity.Contracts", path: "Claimwick.Identity.Contracts/People/EraseIdentity/Inputs/EraseIdentityCommand.cs");
}
