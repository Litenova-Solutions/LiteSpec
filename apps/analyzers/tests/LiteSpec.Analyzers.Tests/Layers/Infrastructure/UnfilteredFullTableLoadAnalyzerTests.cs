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
            public sealed class Table<T>
                where T : class
            {
                public Table<T> Where(Func<T, bool> predicate) => this;

                public Table<T> Take(int count) => this;

                public Table<T> Skip(int count) => this;

                public Task<List<T>> LoadListAsync(CancellationToken cancellationToken = default) => null!;

                public Task<List<T>> LoadListForWriteAsync(CancellationToken cancellationToken = default) => null!;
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
}
