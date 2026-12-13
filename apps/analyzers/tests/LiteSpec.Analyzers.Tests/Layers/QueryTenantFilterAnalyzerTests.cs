using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers;

/// <summary>Tests for LS2063, the tenant filter rule for Marten queries.</summary>
public sealed class QueryTenantFilterAnalyzerTests
{
    /// <summary>The Marten, domain, and message surfaces the test sources name.</summary>
    private const string Prefix = """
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

            public interface IDocumentSession : IQuerySession;
        }

        namespace Shop
        {
            using Marten.Linq;

            public interface IQuerySession
            {
                IMartenQueryable<T> Query<T>();
            }
        }

        namespace Claimwick.Spending.Domain.Expenses
        {
            public readonly record struct ExpenseId(Guid Value);

            public readonly record struct TenantId(Guid Value);

            public sealed class Expense
            {
                public ExpenseId Id { get; set; }

                public TenantId TenantId { get; set; }

                public string Name { get; set; } = "";
            }

            public sealed class Country
            {
                public string Name { get; set; } = "";
            }
        }

        namespace Claimwick.Spending.Application
        {
            using Claimwick.Spending.Domain.Expenses;

            public interface IQueryHandler<TQuery, TResult>
            {
            }

            public sealed record ListExpensesQuery(TenantId TenantId);

            public sealed record ListCountriesQuery();

            public sealed record ListReportsQuery(int Page);

            public interface ITenancyDefinition<TMessage>
            {
                TenancyDeclaration Tenancy { get; }
            }

            public sealed class TenancyDeclaration
            {
                public static TenancyDeclaration Required() => new();

                public static TenancyDeclaration CrossTenant() => new();

                public static TenancyDeclaration None() => new();

                public static TenancyDeclaration Public() => new();
            }
        }

        """;

    /// <summary>LS2063 reports a tenant-scoped query handler calling Query without a tenant filter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 reports a tenant-scoped query handler calling Query without a tenant filter")]
    public Task ReportsAnUnfilteredTenantQuery() =>
        Verify.AnalyzerAsync<QueryTenantFilterAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.ListExpenses
                {
                    using System.Linq;
                    using Claimwick.Spending.Application;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class ListExpensesQueryHandler : IQueryHandler<ListExpensesQuery, int>
                    {
                        public IQueryable<Expense> Handle(ListExpensesQuery query, IQuerySession session) =>
                            session.{|LS2063:Query|}<Expense>();
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2063 reports a query handler detected through IQueryHandler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 reports a query handler detected through IQueryHandler")]
    public Task ReportsAnInterfaceDetectedQueryHandler() =>
        Verify.AnalyzerAsync<QueryTenantFilterAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.ListExpenses
                {
                    using System.Linq;
                    using Claimwick.Spending.Application;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class ListExpensesReader : IQueryHandler<ListExpensesQuery, int>
                    {
                        public IQueryable<Expense> Handle(ListExpensesQuery query, IQuerySession session) =>
                            session.{|LS2063:Query|}<Expense>();
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2063 reports a query filtered only by a non-tenant predicate.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 reports a query filtered only by a non-tenant predicate")]
    public Task ReportsAQueryFilteredByANonTenantPredicate() =>
        Verify.AnalyzerAsync<QueryTenantFilterAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.ListExpenses
                {
                    using System.Linq;
                    using Claimwick.Spending.Application;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class ListExpensesQueryHandler : IQueryHandler<ListExpensesQuery, int>
                    {
                        public IQueryable<Expense> Handle(ListExpensesQuery query, IQuerySession session, string name) =>
                            session.{|LS2063:Query|}<Expense>().Where(expense => expense.Name == name);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2063 reports a tenant query stored in a local and returned unfiltered.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 reports a tenant query stored in a local and returned unfiltered")]
    public Task ReportsAnUnfilteredQueryStoredInALocal() =>
        Verify.AnalyzerAsync<QueryTenantFilterAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.ListExpenses
                {
                    using System.Linq;
                    using Claimwick.Spending.Application;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class ListExpensesQueryHandler : IQueryHandler<ListExpensesQuery, int>
                    {
                        public IQueryable<Expense> Handle(ListExpensesQuery query, IQuerySession session)
                        {
                            var expenses = session.{|LS2063:Query|}<Expense>();
                            return expenses;
                        }
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2063 reports an unfiltered query whose message carries a required tenancy definition.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 reports an unfiltered query whose message carries a required tenancy definition")]
    public Task ReportsAQueryScopedByATenancyDefinition() =>
        Verify.AnalyzerAsync<QueryTenantFilterAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.ListReports
                {
                    using System.Linq;
                    using Claimwick.Spending.Application;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class ListReportsQueryTenancyDefinition : ITenancyDefinition<ListReportsQuery>
                    {
                        public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
                    }

                    internal sealed class ListReportsQueryHandler : IQueryHandler<ListReportsQuery, int>
                    {
                        public IQueryable<Country> Handle(ListReportsQuery query, IQuerySession session) =>
                            session.{|LS2063:Query|}<Country>();
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2063 accepts a query filtered by a Where predicate referencing the tenant.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 accepts a query filtered by a Where predicate referencing the tenant")]
    public Task AcceptsATenantWhereFilter() =>
        Verify.AnalyzerAsync<QueryTenantFilterAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.ListExpenses
                {
                    using System.Linq;
                    using Claimwick.Spending.Application;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class ListExpensesQueryHandler : IQueryHandler<ListExpensesQuery, int>
                    {
                        public IQueryable<Expense> Handle(ListExpensesQuery query, IQuerySession session) =>
                            session.Query<Expense>().Where(expense => expense.TenantId == query.TenantId);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2063 accepts a query whose session runs ForTenant before Query.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 accepts a query whose session runs ForTenant before Query")]
    public Task AcceptsForTenantOnTheSession() =>
        Verify.AnalyzerAsync<QueryTenantFilterAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.ListExpenses
                {
                    using System.Linq;
                    using Claimwick.Spending.Application;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class ListExpensesQueryHandler : IQueryHandler<ListExpensesQuery, int>
                    {
                        public IQueryable<Expense> Handle(ListExpensesQuery query, IQuerySession session) =>
                            session.ForTenant(query.TenantId.ToString()).Query<Expense>();
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2063 accepts a tenant filter applied to a query stored in a local.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 accepts a tenant filter applied to a query stored in a local")]
    public Task AcceptsATenantFilterOnAnAssignedLocal() =>
        Verify.AnalyzerAsync<QueryTenantFilterAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.ListExpenses
                {
                    using System.Linq;
                    using Claimwick.Spending.Application;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class ListExpensesQueryHandler : IQueryHandler<ListExpensesQuery, int>
                    {
                        public IQueryable<Expense> Handle(ListExpensesQuery query, IQuerySession session)
                        {
                            var expenses = session.Query<Expense>();
                            return expenses.Where(expense => expense.TenantId == query.TenantId);
                        }
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2063 accepts an unfiltered query from a handler with no tenant scope.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 accepts an unfiltered query from a handler with no tenant scope")]
    public Task AcceptsANonTenantScopedQuery() =>
        Verify.AnalyzerAsync<QueryTenantFilterAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.ListCountries
                {
                    using System.Linq;
                    using Claimwick.Spending.Application;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class ListCountriesQueryHandler : IQueryHandler<ListCountriesQuery, int>
                    {
                        public IQueryable<Country> Handle(ListCountriesQuery query, IQuerySession session) =>
                            session.Query<Country>();
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2063 accepts an unfiltered query under a cross-tenant tenancy definition.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 accepts an unfiltered query under a cross-tenant tenancy definition")]
    public Task AcceptsACrossTenantDefinitionQuery() =>
        Verify.AnalyzerAsync<QueryTenantFilterAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.ListReports
                {
                    using System.Linq;
                    using Claimwick.Spending.Application;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class ListReportsQueryTenancyDefinition : ITenancyDefinition<ListReportsQuery>
                    {
                        public TenancyDeclaration Tenancy => TenancyDeclaration.CrossTenant();
                    }

                    internal sealed class ListReportsQueryHandler : IQueryHandler<ListReportsQuery, int>
                    {
                        public IQueryable<Country> Handle(ListReportsQuery query, IQuerySession session) =>
                            session.Query<Country>();
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2063 accepts an unfiltered query in a command handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 accepts an unfiltered query in a command handler")]
    public Task AcceptsACommandHandlerQuery() =>
        Verify.AnalyzerAsync<QueryTenantFilterAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.ListExpenses
                {
                    using System.Linq;
                    using Claimwick.Spending.Application;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class ListExpensesCommandHandler
                    {
                        public IQueryable<Expense> Handle(ListExpensesQuery query, IQuerySession session) =>
                            session.Query<Expense>();
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2063 accepts a Query call on a session outside the Marten namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 accepts a Query call on a session outside the Marten namespace")]
    public Task AcceptsANonMartenSessionQuery() =>
        Verify.AnalyzerAsync<QueryTenantFilterAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.ListExpenses
                {
                    using System.Linq;
                    using Claimwick.Spending.Application;
                    using Claimwick.Spending.Domain.Expenses;

                    internal sealed class ListExpensesQueryHandler : IQueryHandler<ListExpensesQuery, int>
                    {
                        public IQueryable<Expense> Handle(ListExpensesQuery query, Shop.IQuerySession session) =>
                            session.Query<Expense>();
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2063 stays silent outside Application and Infrastructure.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 stays silent outside Application and Infrastructure")]
    public Task StaysSilentOutsideItsLayers() =>
        Verify.AnalyzerAsync<QueryTenantFilterAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.ListExpenses
                {
                    using System.Linq;
                    using Claimwick.Spending.Application;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class ListExpensesQueryHandler : IQueryHandler<ListExpensesQuery, int>
                    {
                        public IQueryable<Expense> Handle(ListExpensesQuery query, IQuerySession session) =>
                            session.Query<Expense>();
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Domain/Source.cs");
}
