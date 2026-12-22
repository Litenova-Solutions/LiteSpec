using LiteSpec.Analyzers.Rules.Tests;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Tests;

/// <summary>Tests for LS4005, direct persistence access in scenario tests.</summary>
public sealed class TestPersistenceBypassAnalyzerTests
{
    /// <summary>LS4005 reports a DbContext type reference in a scenario test.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4005 reports a DbContext type reference in a scenario test")]
    public Task ReportsADbContextTypeReference() =>
        Verify.AnalyzerAsync<TestPersistenceBypassAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class DbContext
            {
            }

            public sealed class OrderTests
            {
                private readonly {|LS4005:DbContext|} _context = new();

                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4005 reports an IDocumentSession type reference in a scenario test.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4005 reports an IDocumentSession type reference in a scenario test")]
    public Task ReportsADocumentSessionTypeReference() =>
        Verify.AnalyzerAsync<TestPersistenceBypassAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public interface IDocumentSession
            {
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    {|LS4005:IDocumentSession|} session = null!;
                    _ = session;
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4005 reports a context type whose name ends with DbContext.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4005 reports a context type whose name ends with DbContext")]
    public Task ReportsAContextTypeNamedDbContext() =>
        Verify.AnalyzerAsync<TestPersistenceBypassAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class LendingDbContext
            {
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var {|LS4005:context|} = new {|LS4005:LendingDbContext|}();
                    _ = context;
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4005 reports a context type derived from DbContext under another name.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4005 reports a context type derived from DbContext under another name")]
    public Task ReportsAContextDerivedFromDbContext() =>
        Verify.AnalyzerAsync<TestPersistenceBypassAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public class DbContext
            {
            }

            public sealed class ExpensesContext : {|LS4005:DbContext|}
            {
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var {|LS4005:context|} = new {|LS4005:ExpensesContext|}();
                    _ = context;
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4005 reports a SqliteConnection construction in a scenario test.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4005 reports a SqliteConnection construction in a scenario test")]
    public Task ReportsASqliteConnectionConstruction() =>
        Verify.AnalyzerAsync<TestPersistenceBypassAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class SqliteConnection : IDisposable
            {
                public SqliteConnection(string connectionString)
                {
                }

                public void Dispose()
                {
                }
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    using var {|LS4005:connection|} = new {|LS4005:SqliteConnection|}("Data Source=:memory:");
                    _ = connection;
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4005 reports ExecuteSql, ExecuteSqlAsync, and ExecuteSqlRaw calls in a scenario test.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4005 reports ExecuteSql, ExecuteSqlAsync, and ExecuteSqlRaw calls in a scenario test")]
    public Task ReportsExecuteSqlCalls() =>
        Verify.AnalyzerAsync<TestPersistenceBypassAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderStore
            {
                public void ExecuteSql(string sql) { }

                public void ExecuteSqlAsync(string sql) { }

                public void ExecuteSqlRaw(string sql) { }
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var store = new OrderStore();
                    store.{|LS4005:ExecuteSql|}("UPDATE Orders SET Placed = 1");
                    store.{|LS4005:ExecuteSqlAsync|}("UPDATE Orders SET Placed = 1");
                    store.{|LS4005:ExecuteSqlRaw|}("UPDATE Orders SET Placed = 1");
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4005 reports a DbContext resolved as a generic service argument.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4005 reports a DbContext resolved as a generic service argument")]
    public Task ReportsAGenericDbContextResolution() =>
        Verify.AnalyzerAsync<TestPersistenceBypassAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class DbContext
            {
            }

            public sealed class ServiceRegistry
            {
                public T? GetService<T>()
                    where T : class => null;
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var registry = new ServiceRegistry();
                    var {|LS4005:context|} = registry.GetService<{|LS4005:DbContext|}>();
                    _ = context;
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4005 reports a fully qualified DbContext reference in a scenario test.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4005 reports a fully qualified DbContext reference in a scenario test")]
    public Task ReportsAFullyQualifiedDbContextReference() =>
        Verify.AnalyzerAsync<TestPersistenceBypassAnalyzer>("""
            namespace Microsoft.EntityFrameworkCore
            {
                public sealed class DbContext
                {
                }
            }

            namespace Shop.Orders.Tests
            {
                public sealed class FactAttribute : System.Attribute;

                public sealed class OrderTests
                {
                    [Fact]
                    public void PlaceWhenDraftMarksPlaced()
                    {
                        var {|LS4005:context|} = new Microsoft.EntityFrameworkCore.{|LS4005:DbContext|}();
                        _ = context;
                    }
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4005 ignores persistence access in a Support folder test file.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4005 ignores persistence access in a Support folder test file")]
    public Task IgnoresPersistenceInASupportFolder() =>
        Verify.AnalyzerAsync<TestPersistenceBypassAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class DbContext
            {
            }

            public sealed class OrderTests
            {
                private readonly DbContext _context = new();

                public DbContext Context => _context;
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "Shop.Acceptance.Tests/Support/OrderTests.cs");

    /// <summary>LS4005 ignores persistence access in a persistence plumbing test file.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4005 ignores persistence access in a persistence plumbing test file")]
    public Task IgnoresPersistenceInAPersistencePlumbingFile() =>
        Verify.AnalyzerAsync<TestPersistenceBypassAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class DbContext
            {
            }

            public sealed class OrderPersistenceTests
            {
                [Fact]
                public void ContextMapsTheOrderTable()
                {
                    var context = new DbContext();
                    _ = context;
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "Shop.Acceptance.Tests/Plumbing/OrderPersistenceTests.cs");

    /// <summary>LS4005 ignores persistence access in a migration plumbing test file.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4005 ignores persistence access in a migration plumbing test file")]
    public Task IgnoresPersistenceInAMigrationPlumbingFile() =>
        Verify.AnalyzerAsync<TestPersistenceBypassAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class SqliteConnection : IDisposable
            {
                public SqliteConnection(string connectionString)
                {
                }

                public void Dispose()
                {
                }
            }

            public sealed class OrderMigrationTests
            {
                [Fact]
                public void MigrationCreatesTheOrderTable()
                {
                    using var connection = new SqliteConnection("Data Source=:memory:");
                    _ = connection;
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "Shop.Acceptance.Tests/Plumbing/OrderMigrationTests.cs");

    /// <summary>LS4005 ignores persistence access in an audit plumbing test file.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4005 ignores persistence access in an audit plumbing test file")]
    public Task IgnoresPersistenceInAnAuditPlumbingFile() =>
        Verify.AnalyzerAsync<TestPersistenceBypassAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class DbContext
            {
            }

            public sealed class OrderAuditTests
            {
                [Fact]
                public void AuditRowsSurviveDeletion()
                {
                    var context = new DbContext();
                    _ = context;
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "Shop.Acceptance.Tests/Plumbing/OrderAuditTests.cs");

    /// <summary>LS4005 ignores persistence access in a fixture class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4005 ignores persistence access in a fixture class")]
    public Task IgnoresPersistenceInAFixtureClass() =>
        Verify.AnalyzerAsync<TestPersistenceBypassAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class DbContext
            {
            }

            public sealed class OrderFixture
            {
                private readonly DbContext _context = new();

                public DbContext Context => _context;
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var fixture = new OrderFixture();
                    _ = fixture.Context;
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4005 ignores persistence access in a plumbing tests class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4005 ignores persistence access in a plumbing tests class")]
    public Task IgnoresPersistenceInAPlumbingTestsClass() =>
        Verify.AnalyzerAsync<TestPersistenceBypassAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class DbContext
            {
            }

            public sealed class OrderPlumbingTests
            {
                [Fact]
                public void ContextOpensInMemory()
                {
                    var context = new DbContext();
                    _ = context;
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4005 ignores persistence access outside test projects.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4005 ignores persistence access outside test projects")]
    public Task IgnoresPersistenceOutsideTestProjects() =>
        Verify.AnalyzerAsync<TestPersistenceBypassAnalyzer>("""
            namespace Shop.Orders;

            public sealed class DbContext
            {
            }

            public sealed class OrderService
            {
                private readonly DbContext _context = new();

                public DbContext Context => _context;
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS4005 ignores persistence names inside string literals.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4005 ignores persistence names inside string literals")]
    public Task IgnoresPersistenceNamesInStringLiterals() =>
        Verify.AnalyzerAsync<TestPersistenceBypassAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var text = "DbContext ExecuteSql SqliteConnection";
                    _ = text;
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4005 accepts a scenario test that drives behavior through a mediator.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4005 accepts a scenario test that drives behavior through a mediator")]
    public Task AcceptsATestThroughThePublicBoundary() =>
        Verify.AnalyzerAsync<TestPersistenceBypassAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Assert
            {
                public static void True(bool condition) { }
            }

            public sealed record PlaceOrderCommand(string OrderId);

            public sealed class CommandMediator
            {
                public bool Send(PlaceOrderCommand command) => command.OrderId.Length > 0;
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var mediator = new CommandMediator();
                    var placed = mediator.Send(new PlaceOrderCommand("order-1"));
                    Assert.True(placed);
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4005 reports a var context inferred from a factory return type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4005 reports a var context inferred from a factory return type")]
    public Task ReportsAContextInferredFromAReturnType() =>
        Verify.AnalyzerAsync<TestPersistenceBypassAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class LendingDbContext
            {
            }

            public sealed class ContextFactory
            {
                public LendingDbContext Create() => new();
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var factory = new ContextFactory();
                    var {|LS4005:ctx|} = factory.Create();
                    _ = ctx;
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4005 reports a var session inferred as a document session.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4005 reports a var session inferred as a document session")]
    public Task ReportsASessionInferredAsADocumentSession() =>
        Verify.AnalyzerAsync<TestPersistenceBypassAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public interface IDocumentSession
            {
            }

            public sealed class SessionFactory
            {
                public IDocumentSession Open() => null!;
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var opener = new SessionFactory();
                    var {|LS4005:session|} = opener.Open();
                    _ = session;
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4005 reports persistence access in a persistence-named file outside a Plumbing folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4005 reports persistence access in a persistence-named file outside a Plumbing folder")]
    public Task ReportsPersistenceInAPersistenceNamedFileOutsidePlumbing() =>
        Verify.AnalyzerAsync<TestPersistenceBypassAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class DbContext
            {
            }

            public sealed class OrderPersistenceTests
            {
                [Fact]
                public void ContextMapsTheOrderTable()
                {
                    var {|LS4005:context|} = new {|LS4005:DbContext|}();
                    _ = context;
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "Shop.Acceptance.Tests/OrderPersistenceTests.cs");

    /// <summary>LS4005 accepts a DbContext reference inside a Steps type, which is test support.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4005 accepts a DbContext reference inside a Steps type")]
    public Task AcceptsADbContextReferenceInAStepsType() =>
        Verify.AnalyzerAsync<TestPersistenceBypassAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class DbContext
            {
            }

            public sealed class PlaceOrderSteps
            {
                public DbContext Open()
                {
                    return new DbContext();
                }
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    _ = new PlaceOrderSteps().Open();
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");
}
