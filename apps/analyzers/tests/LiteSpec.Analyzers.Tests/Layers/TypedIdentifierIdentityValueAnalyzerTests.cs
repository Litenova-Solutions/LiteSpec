using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers;

/// <summary>Tests for LS2037, the identity value read rule.</summary>
public sealed class TypedIdentifierIdentityValueAnalyzerTests
{
    /// <summary>The Marten query surfaces the test sources name, declared in one file of each project.</summary>
    private const string MartenStubs = """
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
            }

            public interface IDocumentSession : IQuerySession;
        }
        """;

    /// <summary>The Entity Framework Core query surfaces the test sources name, declared in one file of each project.</summary>
    private const string EfCoreStubs = """
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Linq;
        using System.Linq.Expressions;
        using System.Threading;
        using System.Threading.Tasks;

        namespace Microsoft.EntityFrameworkCore
        {
            public abstract class DbSet<T> : IQueryable<T>
                where T : class
            {
                public Type ElementType => typeof(T);

                public Expression Expression => Expression.Constant(this);

                public IQueryProvider Provider => null!;

                public IEnumerator<T> GetEnumerator() => null!;

                IEnumerator IEnumerable.GetEnumerator() => null!;
            }

            public class DbContext
            {
                public DbSet<T> Set<T>()
                    where T : class => null!;
            }

            public static class EntityFrameworkQueryableExtensions
            {
                public static IQueryable<T> AsNoTracking<T>(this IQueryable<T> source)
                    where T : class => source;

                public static Task<T?> FirstOrDefaultAsync<T>(
                    this IQueryable<T> source,
                    Expression<Func<T, bool>> predicate,
                    CancellationToken cancellationToken = default) => Task.FromResult<T?>(default);
            }
        }
        """;

    /// <summary>The expense identity and aggregate the test sources name, declared in one file of each project.</summary>
    private const string Stubs = """
        using System;

        namespace Claimwick.Spending.Domain.Expenses
        {
            public readonly record struct ExpenseId(Guid Value);

            public readonly record struct OwnerId(Guid Value);

            public sealed class Expense
            {
                public ExpenseId Id { get; set; }

                public OwnerId Owner { get; set; }
            }
        }
        """;

    /// <summary>LS2037 reports an identity value comparison in a Marten queryable expression.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#compare-typed-identifiers-by-their-underlying-values-in-queries</proves>
    [Fact(DisplayName = "LS2037 reports an identity value comparison in a Marten queryable expression")]
    public Task ReportsAnIdentityValueComparison() =>
        Verify.AnalyzerAsync<TypedIdentifierIdentityValueAnalyzer>(
            [
                ("Claimwick.Spending/Domain/MartenStubs.cs", MartenStubs),
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Application/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System.Linq;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    namespace Claimwick.Spending.Application.ListExpenses
                    {
                        internal sealed class ListExpensesQueryHandler
                        {
                            public IQueryable<Expense> Handle(IQuerySession session, ExpenseId id)
                            {
                                return session.Query<Expense>().Where(expense => expense.Id.{|LS2037:Value|} == id.Value);
                            }
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2037 reports an identity value CompareTo in a Marten queryable expression.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#compare-typed-identifiers-by-their-underlying-values-in-queries</proves>
    [Fact(DisplayName = "LS2037 reports an identity value CompareTo in a Marten queryable expression")]
    public Task ReportsAnIdentityValueCompareTo() =>
        Verify.AnalyzerAsync<TypedIdentifierIdentityValueAnalyzer>(
            [
                ("Claimwick.Spending/Domain/MartenStubs.cs", MartenStubs),
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Application/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System;
                    using System.Linq;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    namespace Claimwick.Spending.Application.ListExpenses
                    {
                        internal sealed class ListExpensesQueryHandler
                        {
                            public IQueryable<Expense> Handle(IDocumentSession session, Guid cursor)
                            {
                                return session.Query<Expense>().Where(expense => expense.Id.{|LS2037:Value|}.CompareTo(cursor) < 0);
                            }
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2037 reports an identity value read on a chained Marten local query and IMartenQueryable parameter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#compare-typed-identifiers-by-their-underlying-values-in-queries</proves>
    [Fact(DisplayName = "LS2037 reports an identity value read on a chained Marten local query and IMartenQueryable parameter")]
    public Task ReportsAnIdentityValueReadOnAChainedMartenQuery() =>
        Verify.AnalyzerAsync<TypedIdentifierIdentityValueAnalyzer>(
            [
                ("Claimwick.Spending/Domain/MartenStubs.cs", MartenStubs),
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Application/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System.Linq;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;
                    using Marten.Linq;

                    namespace Claimwick.Spending.Application.ListExpenses
                    {
                        internal sealed class ListExpensesQueryHandler
                        {
                            public IQueryable<Expense> HandleLocal(IQuerySession session, ExpenseId id)
                            {
                                IQueryable<Expense> query = session.Query<Expense>();
                                query = query.Where(expense => expense != null);
                                return query.Where(expense => expense.Id.{|LS2037:Value|} == id.Value);
                            }

                            public IQueryable<Expense> HandleParameter(IMartenQueryable<Expense> query, ExpenseId id)
                            {
                                return query.Where(expense => expense.Id.{|LS2037:Value|} == id.Value);
                            }
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2037 accepts a value read on a member that is no identity in a Marten queryable expression.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#compare-typed-identifiers-by-their-underlying-values-in-queries</proves>
    [Fact(DisplayName = "LS2037 accepts a value read on a member that is no identity in a Marten queryable expression")]
    public Task AcceptsAValueReadOnANonIdentityMember() =>
        Verify.AnalyzerAsync<TypedIdentifierIdentityValueAnalyzer>(
            [
                ("Claimwick.Spending/Domain/MartenStubs.cs", MartenStubs),
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Application/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System.Linq;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    namespace Claimwick.Spending.Application.ListExpenses
                    {
                        internal sealed class ListExpensesQueryHandler
                        {
                            public IQueryable<Expense> Handle(IQuerySession session, OwnerId owner)
                            {
                                return session.Query<Expense>().Where(expense => expense.Owner.Value == owner.Value);
                            }
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2037 stays quiet for Entity Framework Core DbSet and DbContext queries.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#compare-typed-identifiers-by-their-underlying-values-in-queries</proves>
    [Fact(DisplayName = "LS2037 stays quiet for Entity Framework Core DbSet and DbContext queries")]
    public Task StaysQuietForEfCoreQueries() =>
        Verify.AnalyzerAsync<TypedIdentifierIdentityValueAnalyzer>(
            [
                ("Claimwick.Spending/Domain/EfCoreStubs.cs", EfCoreStubs),
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Application/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System;
                    using System.Linq;
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Microsoft.EntityFrameworkCore;

                    namespace Claimwick.Spending.Application.ListExpenses;

                    internal sealed class SpendingDbContext : DbContext
                    {
                        public DbSet<Expense> Expenses => Set<Expense>();
                    }

                    internal sealed class ListExpensesQueryHandler
                    {
                        public Task<Expense?> HandleAsync(
                            SpendingDbContext dbContext,
                            ExpenseId id,
                            Guid cursor,
                            CancellationToken cancellationToken)
                        {
                            IQueryable<Expense> filtered = dbContext.Expenses.Where(expense => expense.Id.Value == id.Value);
                            IQueryable<Expense> ordered = dbContext.Set<Expense>().AsNoTracking().OrderBy(expense => expense.Id.Value);
                            return filtered.Concat(ordered).FirstOrDefaultAsync(expense => expense.Id.Value.CompareTo(cursor) < 0, cancellationToken);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2037 stays quiet for a plain queryable parameter without a Marten surface.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#compare-typed-identifiers-by-their-underlying-values-in-queries</proves>
    [Fact(DisplayName = "LS2037 stays quiet for a plain queryable parameter without a Marten surface")]
    public Task StaysQuietForAPlainQueryable() =>
        Verify.AnalyzerAsync<TypedIdentifierIdentityValueAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Application/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System.Linq;
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Application.ListExpenses
                    {
                        internal sealed class ListExpensesQueryHandler
                        {
                            public IQueryable<Expense> Handle(IQueryable<Expense> query, ExpenseId id)
                            {
                                return query.Where(expense => expense.Id.Value == id.Value);
                            }
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2037 stays quiet for an identity value read in memory.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#compare-typed-identifiers-by-their-underlying-values-in-queries</proves>
    [Fact(DisplayName = "LS2037 stays quiet for an identity value read in memory")]
    public Task StaysQuietForAnInMemoryValueRead() =>
        Verify.AnalyzerAsync<TypedIdentifierIdentityValueAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Application/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System.Collections.Generic;
                    using System.Linq;
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Application.ListExpenses
                    {
                        internal sealed class ListExpensesQueryHandler
                        {
                            public IEnumerable<Expense> Handle(IEnumerable<Expense> expenses, ExpenseId id)
                            {
                                return expenses.Where(expense => expense.Id.Value == id.Value);
                            }
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2037 stays quiet for an expression tree passed to a method that is no queryable operator.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#compare-typed-identifiers-by-their-underlying-values-in-queries</proves>
    [Fact(DisplayName = "LS2037 stays quiet for an expression tree passed to a method that is no queryable operator")]
    public Task StaysQuietForANonQueryableOperator() =>
        Verify.AnalyzerAsync<TypedIdentifierIdentityValueAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Application/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System;
                    using System.Linq.Expressions;
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Application.ListExpenses
                    {
                        internal sealed class ExpenseFinder
                        {
                            public Expense? Find(Expression<Func<Expense, bool>> predicate) => null;
                        }

                        internal sealed class ListExpensesQueryHandler
                        {
                            public Expense? Handle(ExpenseFinder finder, ExpenseId id)
                            {
                                return finder.Find(expense => expense.Id.Value == id.Value);
                            }
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2037 stays quiet outside Application, Infrastructure and Worker.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#compare-typed-identifiers-by-their-underlying-values-in-queries</proves>
    [Fact(DisplayName = "LS2037 stays quiet outside Application, Infrastructure and Worker")]
    public Task StaysQuietOutsideItsLayers() =>
        Verify.AnalyzerAsync<TypedIdentifierIdentityValueAnalyzer>(
            [
                ("Claimwick.Spending/Domain/MartenStubs.cs", MartenStubs),
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses.cs", """
                    using System.Linq;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpenseQueries
                    {
                        public IQueryable<Expense> Handle(IQuerySession session, ExpenseId id)
                        {
                            return session.Query<Expense>().Where(expense => expense.Id.Value == id.Value);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
