using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Application;

/// <summary>Tests for LS2047, the batch sweep, polling loop, and broad catch rule.</summary>
public sealed class CommandBatchSweepAnalyzerTests
{
    /// <summary>LS2047 reports a cursor while loop in a command handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2047 reports a cursor while loop in a command handler")]
    public Task ReportsACursorWhileLoopInACommandHandler() =>
        Verify.AnalyzerAsync<CommandBatchSweepAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public sealed class LoanCursor
            {
                public bool HasMore { get; }

                public LoanCursor Next(IReadOnlyList<Loan> page) => this;
            }

            public interface ILoanRepository
            {
                Task<IReadOnlyList<Loan>> LoadPageAsync(LoanCursor cursor, CancellationToken cancellationToken);
            }

            public sealed record ExpireLoansCommand(int Batch);

            internal sealed class ExpireLoansCommandHandler(ILoanRepository loanRepository)
            {
                public async Task HandleAsync(ExpireLoansCommand command, LoanCursor cursor, CancellationToken cancellationToken)
                {
                    {|LS2047:while|} (cursor.HasMore)
                    {
                        var page = await loanRepository.LoadPageAsync(cursor, cancellationToken).ConfigureAwait(false);
                        cursor = cursor.Next(page);
                    }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2047 reports a cursor do loop in a command handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2047 reports a cursor do loop in a command handler")]
    public Task ReportsACursorDoLoopInACommandHandler() =>
        Verify.AnalyzerAsync<CommandBatchSweepAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public sealed class LoanCursor
            {
                public bool HasMore { get; }

                public LoanCursor Next(IReadOnlyList<Loan> page) => this;
            }

            public interface ILoanRepository
            {
                Task<IReadOnlyList<Loan>> LoadPageAsync(LoanCursor cursor, CancellationToken cancellationToken);
            }

            public sealed record ExpireLoansCommand(int Batch);

            internal sealed class ExpireLoansCommandHandler(ILoanRepository loanRepository)
            {
                public async Task HandleAsync(ExpireLoansCommand command, LoanCursor cursor, CancellationToken cancellationToken)
                {
                    {|LS2047:do|}
                    {
                        var page = await loanRepository.LoadPageAsync(cursor, cancellationToken).ConfigureAwait(false);
                        cursor = cursor.Next(page);
                    }
                    while (cursor.HasMore);
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2047 reports a delay polling loop in a command handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2047 reports a delay polling loop in a command handler")]
    public Task ReportsADelayPollingLoopInACommandHandler() =>
        Verify.AnalyzerAsync<CommandBatchSweepAnalyzer>("""
            using System;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Shop.Loans;

            public interface ILoanReads
            {
                bool HasRunning(Guid workspaceId);
            }

            public sealed record CloseWorkspaceCommand(Guid WorkspaceId);

            internal sealed class CloseWorkspaceCommandHandler(ILoanReads reads)
            {
                public async Task HandleAsync(CloseWorkspaceCommand command, CancellationToken cancellationToken)
                {
                    {|LS2047:while|} (reads.HasRunning(command.WorkspaceId))
                    {
                        await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false);
                    }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2047 reports a broad exception catch in a command handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2047 reports a broad exception catch in a command handler")]
    public Task ReportsABroadExceptionCatchInACommandHandler() =>
        Verify.AnalyzerAsync<CommandBatchSweepAnalyzer>("""
            using System;
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public interface ILoanRepository
            {
                Task StoreAsync(Loan loan, CancellationToken cancellationToken);
            }

            public sealed record ExpireLoanCommand(int LoanId);

            internal sealed class ExpireLoanCommandHandler(ILoanRepository loanRepository)
            {
                public async Task HandleAsync(ExpireLoanCommand command, Loan loan, CancellationToken cancellationToken)
                {
                    try
                    {
                        await loanRepository.StoreAsync(loan, cancellationToken).ConfigureAwait(false);
                    }
                    catch ({|LS2047:Exception|})
                    {
                    }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2047 accepts a narrow catch in a command handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2047 accepts a narrow catch in a command handler")]
    public Task AcceptsANarrowCatchInACommandHandler() =>
        Verify.AnalyzerAsync<CommandBatchSweepAnalyzer>("""
            using System;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public interface ILoanRepository
            {
                Task StoreAsync(Loan loan, CancellationToken cancellationToken);
            }

            public sealed record ExpireLoanCommand(int LoanId);

            internal sealed class ExpireLoanCommandHandler(ILoanRepository loanRepository)
            {
                public async Task HandleAsync(ExpireLoanCommand command, Loan loan, CancellationToken cancellationToken)
                {
                    try
                    {
                        await loanRepository.StoreAsync(loan, cancellationToken).ConfigureAwait(false);
                    }
                    catch (InvalidOperationException)
                    {
                    }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2047 accepts a foreach loop in a command handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2047 accepts a foreach loop in a command handler")]
    public Task AcceptsAForeachLoopInACommandHandler() =>
        Verify.AnalyzerAsync<CommandBatchSweepAnalyzer>("""
            using System.Collections.Generic;

            namespace Shop.Loans;

            public sealed class Loan
            {
                public bool HasWork { get; }
            }

            public sealed record ExpireLoansCommand(int Batch);

            internal sealed class ExpireLoansCommandHandler
            {
                public List<Loan> Handle(ExpireLoansCommand command, List<Loan> loans)
                {
                    var due = new List<Loan>();
                    foreach (var loan in loans)
                    {
                        if (loan.HasWork)
                        {
                            due.Add(loan);
                        }
                    }

                    return due;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2047 accepts a while loop in a query handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2047 accepts a while loop in a query handler")]
    public Task AcceptsAWhileLoopInAQueryHandler() =>
        Verify.AnalyzerAsync<CommandBatchSweepAnalyzer>("""
            using System.Collections.Generic;

            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public sealed record ListLoansQuery(int Page);

            internal sealed class ListLoansQueryHandler
            {
                public List<Loan> Handle(ListLoansQuery query, Queue<Loan> loans)
                {
                    var page = new List<Loan>();
                    while (loans.Count > 0 && page.Count < query.Page)
                    {
                        page.Add(loans.Dequeue());
                    }

                    return page;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2047 accepts a broad catch in a job.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2047 accepts a broad catch in a job")]
    public Task AcceptsABroadCatchInAJob() =>
        Verify.AnalyzerAsync<CommandBatchSweepAnalyzer>("""
            using System;

            namespace Shop.Loans;

            internal sealed class ExpireLoansJob
            {
                public void Run()
                {
                    try
                    {
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2047 stays silent outside Application, Infrastructure and Worker.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2047 stays silent outside its layers")]
    public Task StaysSilentOutsideItsLayers() =>
        Verify.AnalyzerAsync<CommandBatchSweepAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public sealed record ExpireLoanCommand(int LoanId);

            internal sealed class ExpireLoanCommandHandler
            {
                public void Handle(ExpireLoanCommand command)
                {
                    try
                    {
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");
}
