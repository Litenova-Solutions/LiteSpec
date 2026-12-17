using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Application;

/// <summary>Tests for LS2046, the asynchronous read inside a loop rule.</summary>
public sealed class HandlerLoopReadAnalyzerTests
{
    /// <summary>LS2046 reports a mediator query in a foreach body.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2046 reports a mediator query in a foreach body")]
    public Task ReportsAMediatorQueryInAForeachBody() =>
        Verify.AnalyzerAsync<HandlerLoopReadAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public sealed record ListLoansQuery(int Page);

            public interface IQueryMediator
            {
                Task<IReadOnlyList<Loan>> QueryAsync(ListLoansQuery query, CancellationToken cancellationToken);
            }

            internal sealed class ListLoansQueryHandler(IQueryMediator queryMediator)
            {
                public async Task<List<Loan>> HandleAsync(List<int> pages, CancellationToken cancellationToken)
                {
                    var loans = new List<Loan>();
                    foreach (var page in pages)
                    {
                        loans.AddRange(await queryMediator.{|LS2046:QueryAsync|}(new ListLoansQuery(page), cancellationToken).ConfigureAwait(false));
                    }

                    return loans;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2046 reports a read context load in a for body.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2046 reports a read context load in a for body")]
    public Task ReportsAReadContextLoadInAForBody() =>
        Verify.AnalyzerAsync<HandlerLoopReadAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public interface IReadDbContext
            {
                Task<IReadOnlyList<Loan>> LoadLoansAsync(CancellationToken cancellationToken);
            }

            internal sealed class ListLoansQueryHandler(IReadDbContext readContext)
            {
                public async Task<List<Loan>> HandleAsync(List<int> pages, CancellationToken cancellationToken)
                {
                    var loans = new List<Loan>();
                    for (var index = 0; index < pages.Count; index++)
                    {
                        loans.AddRange(await readContext.{|LS2046:LoadLoansAsync|}(cancellationToken).ConfigureAwait(false));
                    }

                    return loans;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2046 reports a repository read in a while body.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2046 reports a repository read in a while body")]
    public Task ReportsARepositoryReadInAWhileBody() =>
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
                public async Task<List<Loan>> HandleAsync(Queue<int> ids, CancellationToken cancellationToken)
                {
                    var loans = new List<Loan>();
                    while (ids.Count > 0)
                    {
                        var loan = await loanRepository.{|LS2046:FindByIdAsync|}(ids.Dequeue(), cancellationToken).ConfigureAwait(false);
                        if (loan is not null)
                        {
                            loans.Add(loan);
                        }
                    }

                    return loans;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2046 reports a private helper holding a read in a foreach body.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2046 reports a private helper holding a read in a foreach body")]
    public Task ReportsAPrivateHelperHoldingAReadInAForeachBody() =>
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
                    await loanRepository.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2046 accepts a read before the loop.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2046 accepts a read before the loop")]
    public Task AcceptsAReadBeforeTheLoop() =>
        Verify.AnalyzerAsync<HandlerLoopReadAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Shop.Loans;

            public sealed class Loan
            {
                public bool HasWork { get; }
            }

            public interface ILoanRepository
            {
                Task<IReadOnlyList<Loan>> LoadDueAsync(CancellationToken cancellationToken);
            }

            internal sealed class ListLoansQueryHandler(ILoanRepository loanRepository)
            {
                public async Task<List<Loan>> HandleAsync(CancellationToken cancellationToken)
                {
                    var due = await loanRepository.LoadDueAsync(cancellationToken).ConfigureAwait(false);
                    var loans = new List<Loan>();
                    foreach (var loan in due)
                    {
                        if (loan.HasWork)
                        {
                            loans.Add(loan);
                        }
                    }

                    return loans;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2046 accepts a loop with no reads.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2046 accepts a loop with no reads")]
    public Task AcceptsALoopWithNoReads() =>
        Verify.AnalyzerAsync<HandlerLoopReadAnalyzer>("""
            using System.Collections.Generic;

            namespace Shop.Loans;

            public sealed class Loan
            {
                public decimal Amount { get; }
            }

            internal sealed class TotalLoansQueryHandler
            {
                public decimal Handle(List<Loan> loans)
                {
                    var total = 0m;
                    foreach (var loan in loans)
                    {
                        total += loan.Amount;
                    }

                    return total;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2046 accepts a loop read in a type that handles nothing.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2046 accepts a loop read in a type that handles nothing")]
    public Task AcceptsALoopReadInATypeThatHandlesNothing() =>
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

            internal sealed class LoanCalculator(ILoanRepository loanRepository)
            {
                public async Task<List<Loan>> CollectAsync(List<int> ids, CancellationToken cancellationToken)
                {
                    var loans = new List<Loan>();
                    foreach (var id in ids)
                    {
                        var loan = await loanRepository.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
                        if (loan is not null)
                        {
                            loans.Add(loan);
                        }
                    }

                    return loans;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2046 accepts a synchronous repository call in a loop.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2046 accepts a synchronous repository call in a loop")]
    public Task AcceptsASynchronousRepositoryCallInALoop() =>
        Verify.AnalyzerAsync<HandlerLoopReadAnalyzer>("""
            using System.Collections.Generic;

            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public interface ILoanRepository
            {
                Loan? FindById(int id);
            }

            internal sealed class CollectLoansQueryHandler(ILoanRepository loanRepository)
            {
                public List<Loan> Handle(List<int> ids)
                {
                    var loans = new List<Loan>();
                    foreach (var id in ids)
                    {
                        var loan = loanRepository.FindById(id);
                        if (loan is not null)
                        {
                            loans.Add(loan);
                        }
                    }

                    return loans;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2046 stays silent outside Application, Infrastructure and Worker.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2046 stays silent outside its layers")]
    public Task StaysSilentOutsideItsLayers() =>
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
                        var loan = await loanRepository.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
                        if (loan is not null)
                        {
                            loans.Add(loan);
                        }
                    }

                    return loans;
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");
}
