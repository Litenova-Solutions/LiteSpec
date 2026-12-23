using LiteSpec.Analyzers.Rules.Layers.Infrastructure;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Infrastructure;

/// <summary>Tests for LS2053, the unfiltered full-table load rule.</summary>
public sealed class UnfilteredFullTableLoadAnalyzerTests
{
    /// <summary>The read context surface the test sources name, declared in one file of each project.</summary>
    private const string Stubs = """
        using System;
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;

        namespace Claimwick.Spending.Infrastructure.Persistence
        {
            public class Table<T>
                where T : class
            {
                public Table<T> Where(Func<T, bool> predicate) => this;

                public Table<T> Take(int count) => this;

                public Table<T> Skip(int count) => this;

                public Table<T> AsNoTracking() => this;

                public Table<T> OrderBy(Func<T, object> keySelector) => this;

                public Task<List<T>> LoadListAsync(CancellationToken cancellationToken = default) => null!;

                public Task<List<T>> LoadListForWriteAsync(CancellationToken cancellationToken = default) => null!;

                public Task<List<T>> ToListAsync(CancellationToken cancellationToken = default) => null!;

                public List<T> ToList() => null!;
            }

            public sealed class DbSet<T> : Table<T>
                where T : class
            {
            }

            public abstract class SpendingReadContext
            {
                public abstract Table<T> Set<T>()
                    where T : class;

                public abstract Table<T> Query<T>()
                    where T : class;
            }
        }
        """;

    /// <summary>The expense aggregate the test sources load, declared in one file of each project.</summary>
    private const string Expense = """
        namespace Claimwick.Spending.Domain.Expenses
        {
            public sealed class Expense
            {
            }
        }
        """;

    /// <summary>LS2053 reports LoadListAsync directly on Set without a Where filter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2053 reports LoadListAsync directly on Set without a Where filter")]
    public Task ReportsLoadListDirectlyOnSet() =>
        Verify.AnalyzerAsync<UnfilteredFullTableLoadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System.Collections.Generic;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal Task<List<Expense>> Handle(SpendingReadContext context)
                        {
                            return context.Set<Expense>().{|LS2053:LoadListAsync|}();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2053 reports LoadListForWriteAsync directly on Query without a Where filter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2053 reports LoadListForWriteAsync directly on Query without a Where filter")]
    public Task ReportsLoadListForWriteDirectlyOnQuery() =>
        Verify.AnalyzerAsync<UnfilteredFullTableLoadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System.Collections.Generic;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal Task<List<Expense>> Handle(SpendingReadContext context)
                        {
                            return context.Query<Expense>().{|LS2053:LoadListForWriteAsync|}();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2053 reports a Take chain without a Where filter outside a job.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2053 reports a Take chain without a Where filter outside a job")]
    public Task ReportsTakeChainWithoutWhereOutsideAJob() =>
        Verify.AnalyzerAsync<UnfilteredFullTableLoadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System.Collections.Generic;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal Task<List<Expense>> Handle(SpendingReadContext context)
                        {
                            return context.Set<Expense>().Take(100).{|LS2053:LoadListAsync|}();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2053 accepts a filtered load with a Where predicate.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2053 accepts a filtered load with a Where predicate")]
    public Task AcceptsAFilteredLoad() =>
        Verify.AnalyzerAsync<UnfilteredFullTableLoadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System.Collections.Generic;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal Task<List<Expense>> Handle(SpendingReadContext context)
                        {
                            return context.Set<Expense>().Where(expense => expense != null).LoadListAsync();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2053 accepts a cursor-paged load bounded with Take and Skip in a job.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2053 accepts a cursor-paged load bounded with Take and Skip in a job")]
    public Task AcceptsACursorPagedLoadInAJob() =>
        Verify.AnalyzerAsync<UnfilteredFullTableLoadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Application/Expenses/RebuildSummaries/RebuildExpenseSummariesJob.cs", """
                    using System.Collections.Generic;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.RebuildSummaries;

                    internal sealed class RebuildExpenseSummariesJob
                    {
                        internal Task<List<Expense>> Handle(SpendingReadContext context)
                        {
                            return context.Set<Expense>().Skip(200).Take(100).LoadListAsync();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2053 reports an unbounded load in a job with no Take or Skip page.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2053 reports an unbounded load in a job with no Take or Skip page")]
    public Task ReportsAnUnboundedLoadInAJob() =>
        Verify.AnalyzerAsync<UnfilteredFullTableLoadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Application/Expenses/RebuildSummaries/RebuildExpenseSummariesJob.cs", """
                    using System.Collections.Generic;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.RebuildSummaries;

                    internal sealed class RebuildExpenseSummariesJob
                    {
                        internal Task<List<Expense>> Handle(SpendingReadContext context)
                        {
                            return context.Set<Expense>().{|LS2053:LoadListAsync|}();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2053 stays quiet for a load from no table call.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2053 stays quiet for a load from no table call")]
    public Task StaysQuietForALoadFromNoTableCall() =>
        Verify.AnalyzerAsync<UnfilteredFullTableLoadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System.Collections.Generic;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal Task<List<Expense>> Handle(Table<Expense> table)
                        {
                            return table.LoadListAsync();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2053 stays quiet outside Application, Infrastructure and Worker.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2053 stays quiet outside Application, Infrastructure and Worker")]
    public Task StaysQuietOutsideItsLayers() =>
        Verify.AnalyzerAsync<UnfilteredFullTableLoadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Domain/ExpenseQueries.cs", """
                    using System.Collections.Generic;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpenseQueries
                    {
                        internal Task<List<Expense>> Handle(SpendingReadContext context)
                        {
                            return context.Set<Expense>().LoadListAsync();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2053 reports ToListAsync directly on Set without a Where filter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2053 reports ToListAsync directly on Set without a Where filter")]
    public Task ReportsToListDirectlyOnSet() =>
        Verify.AnalyzerAsync<UnfilteredFullTableLoadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System.Collections.Generic;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal Task<List<Expense>> Handle(SpendingReadContext context)
                        {
                            return context.Set<Expense>().{|LS2053:ToListAsync|}();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2053 reports ToListAsync through AsNoTracking and OrderBy without a Where filter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2053 reports ToListAsync through AsNoTracking and OrderBy without a Where filter")]
    public Task ReportsToListThroughAsNoTrackingAndOrderBy() =>
        Verify.AnalyzerAsync<UnfilteredFullTableLoadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System.Collections.Generic;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal Task<List<Expense>> Handle(SpendingReadContext context)
                        {
                            return context.Set<Expense>().AsNoTracking().OrderBy(expense => expense).{|LS2053:ToListAsync|}();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2053 reports ToList on a DbSet property without a Where filter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2053 reports ToList on a DbSet property without a Where filter")]
    public Task ReportsToListOnADbSetProperty() =>
        Verify.AnalyzerAsync<UnfilteredFullTableLoadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System.Collections.Generic;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ExpenseDbContext
                    {
                        public DbSet<Expense> Expenses { get; } = new();
                    }

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal List<Expense> Handle(ExpenseDbContext context)
                        {
                            return context.Expenses.{|LS2053:ToList|}();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2053 accepts ToListAsync with a Where filter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2053 accepts ToListAsync with a Where filter")]
    public Task AcceptsToListWithAWhereFilter() =>
        Verify.AnalyzerAsync<UnfilteredFullTableLoadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System.Collections.Generic;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal Task<List<Expense>> Handle(SpendingReadContext context)
                        {
                            return context.Query<Expense>().Where(expense => expense != null).ToListAsync();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2053 accepts ToListAsync bounded with Take and no Where filter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2053 accepts ToListAsync bounded with Take and no Where filter")]
    public Task AcceptsToListBoundedWithTake() =>
        Verify.AnalyzerAsync<UnfilteredFullTableLoadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System.Collections.Generic;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal Task<List<Expense>> Handle(SpendingReadContext context)
                        {
                            return context.Set<Expense>().AsNoTracking().OrderBy(expense => expense).Take(10).ToListAsync();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2053 accepts ToListAsync on a DbSet property with a Where filter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2053 accepts ToListAsync on a DbSet property with a Where filter")]
    public Task AcceptsToListOnADbSetWithAWhereFilter() =>
        Verify.AnalyzerAsync<UnfilteredFullTableLoadAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System.Collections.Generic;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ExpenseDbContext
                    {
                        public DbSet<Expense> Expenses { get; } = new();
                    }

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal Task<List<Expense>> Handle(ExpenseDbContext context)
                        {
                            return context.Expenses.Where(expense => expense != null).ToListAsync();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
