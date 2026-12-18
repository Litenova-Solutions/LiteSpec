using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;
using static LiteSpec.Analyzers.Tests.Support.TraceabilityFixtures;

namespace LiteSpec.Analyzers.Tests.Layers.Application;

/// <summary>Tests for LS2065, the single aggregate act rule.</summary>
public sealed class SingleAggregateActAnalyzerTests
{
    /// <summary>LS2065 reports a second act on the loaded root.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 reports a second act on the loaded root")]
    public Task ReportsASecondActOnTheLoadedRoot() =>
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

                        void Store(Loan loan);
                    }

                    public sealed record ApproveLoanCommand(string LoanId);

                    internal sealed class ApproveLoanCommandHandler(ILoanRepository loanRepository)
                    {
                        public async Task Handle(ApproveLoanCommand command)
                        {
                            var loan = await loanRepository.LoadAsync(command.LoanId);
                            loan.Approve();
                            loan.{|LS2065:Notify|}();
                            loanRepository.Store(loan);
                        }
                    }

                    """),
            ]);

    /// <summary>LS2065 reports a second act on a root the method receives.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 reports a second act on a received root")]
    public Task ReportsASecondActOnAReceivedRoot() =>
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
                    namespace Shop.Loans;

                    public sealed record ApproveLoanCommand(string LoanId);

                    internal sealed class ApproveLoanCommandHandler
                    {
                        public void Handle(ApproveLoanCommand command, Loan loan)
                        {
                            loan.Approve();
                            loan.{|LS2065:Notify|}();
                        }
                    }

                    """),
            ]);

    /// <summary>LS2065 accepts one act on the loaded root.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 accepts one act on the loaded root")]
    public Task AcceptsOneActOnTheLoadedRoot() =>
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
                        Task<Loan> LoadAsync(string id);

                        void Store(Loan loan);
                    }

                    public sealed record ApproveLoanCommand(string LoanId);

                    internal sealed class ApproveLoanCommandHandler(ILoanRepository loanRepository)
                    {
                        public async Task Handle(ApproveLoanCommand command)
                        {
                            var loan = await loanRepository.LoadAsync(command.LoanId);
                            loan.Approve();
                            loanRepository.Store(loan);
                        }
                    }

                    """),
            ]);

    /// <summary>LS2065 accepts one act on each of two roots.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 accepts one act on each of two roots")]
    public Task AcceptsOneActOnEachOfTwoRoots() =>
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
                        Task<Loan> LoadAsync(string id);
                    }

                    public sealed record ApproveLoanCommand(string LoanId, string SecondLoanId);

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
            ]);

    /// <summary>LS2065 accepts getter calls on the root beside one act.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 accepts getter calls beside one act")]
    public Task AcceptsGetterCallsBesideOneAct() =>
        Verify.AnalyzerAsync<SingleAggregateActAnalyzer>(
            [
                ("Shop.Spending/Domain/Loans/Loan.cs", """
                    namespace Shop.Loans;

                    public sealed class Loan
                    {
                        public bool IsExpired()
                        {
                            return false;
                        }

                        public string GetStatus()
                        {
                            return string.Empty;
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
                            _ = loan.IsExpired();
                            _ = loan.GetStatus();
                            loan.Approve();
                        }
                    }

                    """),
            ]);

    /// <summary>LS2065 reports a handler branch on root state.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 reports a handler branch on root state")]
    public Task ReportsABranchOnRootState() =>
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
                            if ({|LS2065:loan.Status|} == "Pending")
                            {
                                loan.Approve();
                            }
                        }
                    }

                    """),
            ]);

    /// <summary>LS2065 accepts a handler branch on the command value.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 accepts a handler branch on the command value")]
    public Task AcceptsABranchOnTheCommandValue() =>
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
                        Task<Loan> LoadAsync(string id);
                    }

                    public sealed record ApproveLoanCommand(string LoanId, bool Escalate);

                    internal sealed class ApproveLoanCommandHandler(ILoanRepository loanRepository)
                    {
                        public async Task Handle(ApproveLoanCommand command)
                        {
                            var loan = await loanRepository.LoadAsync(command.LoanId);
                            if (command.Escalate)
                            {
                                loan.Approve();
                            }
                        }
                    }

                    """),
            ]);

    /// <summary>LS2065 accepts multiple acts in a query handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 accepts multiple acts in a query handler")]
    public Task AcceptsMultipleActsInAQueryHandler() =>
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
                    namespace Shop.Loans;

                    public sealed record LoanSummaryQuery(string LoanId);

                    internal sealed class LoanSummaryQueryHandler
                    {
                        public void Handle(LoanSummaryQuery query, Loan loan)
                        {
                            loan.Approve();
                            loan.Notify();
                        }
                    }

                    """),
            ]);

    /// <summary>LS2065 reports multiple acts on the same root even in an atomic group handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 reports multiple acts on the same root in an atomic group handler")]
    public Task ReportsMultipleActsOnSameRootInAnAtomicGroupHandler() =>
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

    /// <summary>LS2065 reports a separate Validate guard call beside one act on the loaded root.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 reports a separate Validate guard call beside one act")]
    public Task ReportsAGuardCallBesideOneAct() =>
        Verify.AnalyzerAsync<SingleAggregateActAnalyzer>(
            [
                ("Shop.Spending/Domain/Loans/Loan.cs", """
                    namespace Shop.Loans;

                    public sealed class Loan
                    {
                        public void Validate()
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
                            loan.{|LS2065:Validate|}();
                            loan.Approve();
                        }
                    }
                    """),
            ]);

    /// <summary>LS2065 reports a handler branch on state its root declares on a base type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 reports a handler branch on base-type root state")]
    public Task ReportsABranchOnBaseTypeRootState() =>
        Verify.AnalyzerAsync<SingleAggregateActAnalyzer>(
            [
                ("Shop.Spending/Domain/Loans/Loan.cs", """
                    namespace Shop.Loans;

                    public abstract class LoanBase
                    {
                        public string Status { get; } = string.Empty;
                    }

                    public sealed class Loan : LoanBase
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

                    public sealed record ApproveLoanCommand(string LoanId);

                    internal sealed class ApproveLoanCommandHandler(ILoanRepository loanRepository)
                    {
                        public async Task Handle(ApproveLoanCommand command)
                        {
                            var loan = await loanRepository.LoadAsync(command.LoanId);
                            if ({|LS2065:loan.Status|} == "Pending")
                            {
                                loan.Approve();
                            }
                        }
                    }
                    """),
            ]);

    /// <summary>LS2065 accepts multiple calls on a type filed outside every Domain aggregate folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 accepts multiple calls on a non-domain type")]
    public Task AcceptsMultipleCallsOnANonDomainType() =>
        Verify.AnalyzerAsync<SingleAggregateActAnalyzer>("""
            namespace Shop.Loans;

            public sealed class LoanEditor
            {
                public void Approve()
                {
                }

                public void Notify()
                {
                }
            }

            public sealed record ApproveLoanCommand(string LoanId);

            internal sealed class ApproveLoanCommandHandler
            {
                public void Handle(ApproveLoanCommand command, LoanEditor editor)
                {
                    editor.Approve();
                    editor.Notify();
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2065 stays silent outside Application and Infrastructure.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 stays silent outside its layers")]
    public Task StaysSilentOutsideItsLayers() =>
        Verify.AnalyzerAsync<SingleAggregateActAnalyzer>("""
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

            public sealed record ApproveLoanCommand(string LoanId);

            internal sealed class ApproveLoanCommandHandler
            {
                public void Handle(ApproveLoanCommand command, Loan loan)
                {
                    loan.Approve();
                    loan.Notify();
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");
}
