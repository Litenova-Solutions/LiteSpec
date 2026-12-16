using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Application;

/// <summary>Tests for LS2063 tenancy resolution: semantic definitions, attributes, and use-case records.</summary>
public sealed class QueryTenantFilterAnalyzerTests
{
    /// <summary>The Marten session, documents, messages, and tenancy declarations the test sources name.</summary>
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
        }

        namespace Claimwick.Spending.Domain.Expenses
        {
            public sealed class Expense
            {
                public Guid Id { get; set; }

                public string Name { get; set; } = "";
            }

            public sealed class Country
            {
                public string Name { get; set; } = "";
            }
        }

        namespace Claimwick.Spending.Application
        {
            using System;

            public interface IQueryHandler<TQuery, TResult>
            {
            }

            public sealed record ListReportsQuery(int Page);

            public sealed record AttributedQuery(int Page);

            public interface ITenancyDefinition<TMessage>
            {
                TenancyDeclaration Tenancy { get; }
            }

            public sealed class TenancyDeclaration
            {
                public static TenancyDeclaration Required() => new TenancyDeclaration();

                public static TenancyDeclaration TenantScoped() => new TenancyDeclaration();

                public static TenancyDeclaration CrossTenant(string reason) => new TenancyDeclaration();

                public static TenancyDeclaration None(string reason) => new TenancyDeclaration();

                public static TenancyDeclaration Optional() => new TenancyDeclaration();
            }

            public sealed class TenancyAttribute : Attribute
            {
                public TenancyAttribute(string requirement)
                {
                    Requirement = requirement;
                }

                public string Requirement { get; }
            }
        }

        """;

    /// <summary>The project file the record-backed tests hand the analyzer.</summary>
    private const string ProjectFile = """
        schemaVersion: 1
        project:
          name: Claimwick
        marks: xml
        paths:
          docs: .litespec
        """;

    /// <summary>Returns a use-case record file stating one tenant reach for the list-reports query.</summary>
    /// <param name="tenant">The access tenant value the record states.</param>
    /// <returns>The record file path and text.</returns>
    private static (string Path, string Source) UseCaseRecord(string tenant) =>
        ("/repo/.litespec/use-cases/list-reports.yaml", $$"""
            type: use-case
            id: use-case/spending.list-reports
            title: List Reports
            kind: query
            access:
              grant: signed-in
              tenant: {{tenant}}
            """);

    /// <summary>LS2063 reports an unfiltered query whose tenancy comes from a helper method.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 reports an unfiltered query whose tenancy comes from a helper method")]
    public Task ReportsAQueryScopedByAHelperTenancy() =>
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
                        public TenancyDeclaration Tenancy => BuildTenancy();

                        private static TenancyDeclaration BuildTenancy() => TenancyDeclaration.Required();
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

    /// <summary>LS2063 reports an unfiltered query scoped by a TenantScoped tenancy declaration.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 reports an unfiltered query scoped by a TenantScoped tenancy declaration")]
    public Task ReportsAQueryScopedByATenantScopedDeclaration() =>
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
                        public TenancyDeclaration Tenancy => TenancyDeclaration.TenantScoped();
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

    /// <summary>LS2063 reads the tenancy factory, not a comment naming another factory.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 reads the tenancy factory, not a comment naming another factory")]
    public Task ReportsAQueryWhoseCommentNamesAnotherFactory() =>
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
                        // TenancyDeclaration.CrossTenant("read by every tenant")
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

    /// <summary>LS2063 accepts an unfiltered query under an optional tenancy declaration.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 accepts an unfiltered query under an optional tenancy declaration")]
    public Task AcceptsAnOptionalTenancyQuery() =>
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
                        public TenancyDeclaration Tenancy => TenancyDeclaration.Optional();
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

    /// <summary>LS2063 accepts an unfiltered query under a no-tenant tenancy declaration.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 accepts an unfiltered query under a no-tenant tenancy declaration")]
    public Task AcceptsANoTenantDeclarationQuery() =>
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
                        public TenancyDeclaration Tenancy => TenancyDeclaration.None("no tenant owns the report list");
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

    /// <summary>LS2063 reports an unfiltered query whose message carries a required tenancy attribute.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 reports an unfiltered query whose message carries a required tenancy attribute")]
    public Task ReportsAQueryScopedByATenancyAttribute() =>
        Verify.AnalyzerAsync<QueryTenantFilterAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.ListReports
                {
                    using System.Linq;
                    using Claimwick.Spending.Application;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    [Tenancy("Required")]
                    internal sealed record ScopedQuery(int Page);

                    internal sealed class ScopedQueryHandler : IQueryHandler<ScopedQuery, int>
                    {
                        public IQueryable<Country> Handle(ScopedQuery query, IQuerySession session) =>
                            session.{|LS2063:Query|}<Country>();
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2063 reports an unfiltered query its use-case record scopes to one tenant.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 reports an unfiltered query its use-case record scopes to one tenant")]
    public Task ReportsAQueryScopedByTheRecord() =>
        Verify.AnalyzerWithRecordsAsync<QueryTenantFilterAnalyzer>(
            [("Claimwick.Spending/Application/Source.cs", Prefix + """
                namespace Claimwick.Spending.Application.ListReports
                {
                    using System.Linq;
                    using Claimwick.Spending.Application;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class ListReportsQueryHandler : IQueryHandler<ListReportsQuery, int>
                    {
                        public IQueryable<Country> Handle(ListReportsQuery query, IQuerySession session) =>
                            session.{|LS2063:Query|}<Country>();
                    }
                }
                """)],
            [("/repo/.litespec/project.yaml", ProjectFile), UseCaseRecord("own")],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2063 accepts an unfiltered query its use-case record scopes across tenants.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 accepts an unfiltered query its use-case record scopes across tenants")]
    public Task AcceptsAQueryTheRecordScopesAcrossTenants() =>
        Verify.AnalyzerWithRecordsAsync<QueryTenantFilterAnalyzer>(
            [("Claimwick.Spending/Application/Source.cs", Prefix + """
                namespace Claimwick.Spending.Application.ListReports
                {
                    using System.Linq;
                    using Claimwick.Spending.Application;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class ListReportsQueryHandler : IQueryHandler<ListReportsQuery, int>
                    {
                        public IQueryable<Country> Handle(ListReportsQuery query, IQuerySession session) =>
                            session.Query<Country>();
                    }
                }
                """)],
            [("/repo/.litespec/project.yaml", ProjectFile), UseCaseRecord("cross")],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2063 accepts an unfiltered query its use-case record scopes to no tenant.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 accepts an unfiltered query its use-case record scopes to no tenant")]
    public Task AcceptsAQueryTheRecordScopesToNoTenant() =>
        Verify.AnalyzerWithRecordsAsync<QueryTenantFilterAnalyzer>(
            [("Claimwick.Spending/Application/Source.cs", Prefix + """
                namespace Claimwick.Spending.Application.ListReports
                {
                    using System.Linq;
                    using Claimwick.Spending.Application;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class ListReportsQueryHandler : IQueryHandler<ListReportsQuery, int>
                    {
                        public IQueryable<Country> Handle(ListReportsQuery query, IQuerySession session) =>
                            session.Query<Country>();
                    }
                }
                """)],
            [("/repo/.litespec/project.yaml", ProjectFile), UseCaseRecord("none")],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2063 stays silent when the tenancy definition and the use-case record disagree.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2063 stays silent when the tenancy definition and the use-case record disagree")]
    public Task StaysSilentWhenTheDefinitionAndRecordDisagree() =>
        Verify.AnalyzerWithRecordsAsync<QueryTenantFilterAnalyzer>(
            [("Claimwick.Spending/Application/Source.cs", Prefix + """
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
                            session.Query<Country>();
                    }
                }
                """)],
            [("/repo/.litespec/project.yaml", ProjectFile), UseCaseRecord("cross")],
            assemblyName: "Claimwick.Spending");
}
