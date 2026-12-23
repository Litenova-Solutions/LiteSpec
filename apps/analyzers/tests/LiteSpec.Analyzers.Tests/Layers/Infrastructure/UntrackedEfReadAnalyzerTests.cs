using LiteSpec.Analyzers.Rules.Layers.Infrastructure;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Infrastructure;

/// <summary>Tests for LS2096, EF Core reads that omit AsNoTracking in query handlers and readers.</summary>
public sealed class UntrackedEfReadAnalyzerTests
{
    /// <summary>The read context surface the test sources name, declared in one file of each project.</summary>
    private const string Stubs = """
        using System;
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;
        using Claimwick.Spending.Domain.Expenses;

        namespace Claimwick.Spending.Application
        {
            public interface IQueryHandler<T>
            {
            }
        }

        namespace Claimwick.Spending.Infrastructure.Persistence
        {
            public class StubQueryable<T>
            {
                public StubQueryable<T> Where(Func<T, bool> predicate) => this;

                public StubQueryable<T> AsNoTracking() => this;

                public StubQueryable<T> AsNoTrackingWithIdentityResolution() => this;

                public StubQueryable<T> OrderBy(Func<T, object> keySelector) => this;

                public Task<T?> FirstOrDefaultAsync(CancellationToken cancellationToken = default) => null!;

                public Task<T?> FirstOrDefaultAsync(Func<T, bool> predicate, CancellationToken cancellationToken = default) => null!;

                public Task<T> FirstAsync(CancellationToken cancellationToken = default) => null!;

                public Task<T?> SingleOrDefaultAsync(CancellationToken cancellationToken = default) => null!;

                public Task<T> SingleAsync(CancellationToken cancellationToken = default) => null!;

                public Task<List<T>> ToListAsync(CancellationToken cancellationToken = default) => null!;

                public Task<T[]> ToArrayAsync(CancellationToken cancellationToken = default) => null!;
            }

            public sealed class DbSet<T> : StubQueryable<T>
            {
                public Task<T?> FindAsync(object[] keyValues, CancellationToken cancellationToken = default) => null!;
            }

            public interface IReadDbContext
            {
                StubQueryable<T> Set<T>()
                    where T : class;

                StubQueryable<T> Query<T>()
                    where T : class;
            }

            public sealed class SpendingDbContext
            {
                public DbSet<Expense> Expenses { get; } = new();

                public StubQueryable<T> Set<T>()
                    where T : class => new();
            }
        }
        """;

    /// <summary>The expense aggregate the test sources read, declared in one file of each project.</summary>
    private const string Expense = """
        namespace Claimwick.Spending.Domain.Expenses
        {
            public sealed class Expense
            {
            }
        }
        """;

    /// <summary>LS2096 reports a Set read without AsNoTracking in a query handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2096 reports a Set read without AsNoTracking in a query handler")]
    public Task ReportsASetReadWithoutAsNoTrackingInAQueryHandler() =>
        Verify.AnalyzerAsync<UntrackedEfReadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System.Collections.Generic;
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal Task<List<Expense>> Handle(IReadDbContext read, CancellationToken cancellationToken)
                        {
                            return read.Set<Expense>().{|LS2096:ToListAsync|}(cancellationToken);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2096 reports a DbSet read without AsNoTracking in a query handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2096 reports a DbSet read without AsNoTracking in a query handler")]
    public Task ReportsADbSetReadWithoutAsNoTrackingInAQueryHandler() =>
        Verify.AnalyzerAsync<UntrackedEfReadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Application/Expenses/GetExpense/GetExpenseQueryHandler.cs", """
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.GetExpense;

                    internal sealed class GetExpenseQueryHandler
                    {
                        internal Task<Expense?> Handle(SpendingDbContext db, CancellationToken cancellationToken)
                        {
                            return db.Expenses.{|LS2096:FirstOrDefaultAsync|}(cancellationToken);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2096 reports a tracked FindAsync read in a reader.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2096 reports a tracked FindAsync read in a reader")]
    public Task ReportsATrackedFindAsyncReadInAReader() =>
        Verify.AnalyzerAsync<UntrackedEfReadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Infrastructure/Readers/Expenses/ExpenseReader.cs", """
                    using System;
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Infrastructure.Readers.Expenses;

                    internal sealed class ExpenseReader
                    {
                        internal Task<Expense?> FindByIdAsync(SpendingDbContext db, Guid id, CancellationToken cancellationToken)
                        {
                            return db.Expenses.{|LS2096:FindAsync|}(new object[] { id }, cancellationToken);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2096 reports a Set read with a predicate and without AsNoTracking in a reader.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2096 reports a Set read with a predicate and without AsNoTracking in a reader")]
    public Task ReportsASetReadWithAPredicateInAReader() =>
        Verify.AnalyzerAsync<UntrackedEfReadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Infrastructure/Readers/Expenses/ExpenseReader.cs", """
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Infrastructure.Readers.Expenses;

                    internal sealed class ExpenseReader
                    {
                        internal Task<Expense?> FindFirstAsync(SpendingDbContext db, CancellationToken cancellationToken)
                        {
                            return db.Set<Expense>().{|LS2096:FirstOrDefaultAsync|}(expense => expense != null, cancellationToken);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2096 accepts a Set read with AsNoTracking in a query handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2096 accepts a Set read with AsNoTracking in a query handler")]
    public Task AcceptsASetReadWithAsNoTracking() =>
        Verify.AnalyzerAsync<UntrackedEfReadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System.Collections.Generic;
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal Task<List<Expense>> Handle(IReadDbContext read, CancellationToken cancellationToken)
                        {
                            return read.Set<Expense>().AsNoTracking().Where(expense => expense != null).ToListAsync(cancellationToken);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2096 accepts a DbSet read with AsNoTrackingWithIdentityResolution in a reader.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2096 accepts a DbSet read with AsNoTrackingWithIdentityResolution in a reader")]
    public Task AcceptsADbSetReadWithAsNoTrackingWithIdentityResolution() =>
        Verify.AnalyzerAsync<UntrackedEfReadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Infrastructure/Readers/Expenses/ExpenseReader.cs", """
                    using System.Collections.Generic;
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Infrastructure.Readers.Expenses;

                    internal sealed class ExpenseReader
                    {
                        internal Task<List<Expense>> ListAsync(SpendingDbContext db, CancellationToken cancellationToken)
                        {
                            return db.Expenses.AsNoTrackingWithIdentityResolution().ToListAsync(cancellationToken);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2096 accepts a Query read without AsNoTracking because the Query surface already returns untracked queries.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2096 accepts a Query read without AsNoTracking")]
    public Task AcceptsAQueryReadWithoutAsNoTracking() =>
        Verify.AnalyzerAsync<UntrackedEfReadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System.Collections.Generic;
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal Task<List<Expense>> Handle(IReadDbContext read, CancellationToken cancellationToken)
                        {
                            return read.Query<Expense>().Where(expense => expense != null).ToListAsync(cancellationToken);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2096 reports a tracked read in a type that implements the query handler contract without the suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2096 reports a tracked read in an IQueryHandler implementation")]
    public Task ReportsATrackedReadInAnIQueryHandlerImplementation() =>
        Verify.AnalyzerAsync<UntrackedEfReadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Application/Expenses/GetExpense/ExpenseLookup.cs", """
                    using System.Collections.Generic;
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Application;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.GetExpense;

                    internal sealed class ExpenseLookup : IQueryHandler<Expense>
                    {
                        internal Task<List<Expense>> Handle(IReadDbContext read, CancellationToken cancellationToken)
                        {
                            return read.Set<Expense>().{|LS2096:ToListAsync|}(cancellationToken);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2096 stays quiet for a projector under Infrastructure/Projections.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2096 stays quiet for a projector")]
    public Task StaysQuietForAProjector() =>
        Verify.AnalyzerAsync<UntrackedEfReadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Infrastructure/Projections/Expenses/ExpenseProjector.cs", """
                    using System.Collections.Generic;
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Infrastructure.Projections.Expenses;

                    internal sealed class ExpenseProjector
                    {
                        internal Task<List<Expense>> Handle(SpendingDbContext db, CancellationToken cancellationToken)
                        {
                            return db.Set<Expense>().ToListAsync(cancellationToken);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2096 stays quiet in a command handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2096 stays quiet in a command handler")]
    public Task StaysQuietInACommandHandler() =>
        Verify.AnalyzerAsync<UntrackedEfReadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using System.Collections.Generic;
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal Task<List<Expense>> Handle(SpendingDbContext db, CancellationToken cancellationToken)
                        {
                            return db.Set<Expense>().ToListAsync(cancellationToken);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2096 skips generated handlers.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2096 skips generated handlers")]
    public Task SkipsGeneratedHandlers() =>
        Verify.AnalyzerAsync<UntrackedEfReadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.generated.cs", """
                    using System.Collections.Generic;
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal Task<List<Expense>> Handle(IReadDbContext read, CancellationToken cancellationToken)
                        {
                            return read.Set<Expense>().ToListAsync(cancellationToken);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
