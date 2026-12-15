using LiteSpec.Analyzers.Rules.Tests;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Tests;

/// <summary>Tests for LS4004, handler and repository access outside the test harness.</summary>
public sealed class TestBoundaryLeakAnalyzerTests
{
    /// <summary>LS4004 reports a test that constructs a handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4004 reports a test that constructs a handler")]
    public Task ReportsATestThatConstructsAHandler() =>
        Verify.AnalyzerAsync<TestBoundaryLeakAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class PlaceOrderHandler
            {
                public void Handle() { }
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var handler = new {|LS4004:PlaceOrderHandler|}();
                    handler.Handle();
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4004 reports a test that constructs a repository.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4004 reports a test that constructs a repository")]
    public Task ReportsATestThatConstructsARepository() =>
        Verify.AnalyzerAsync<TestBoundaryLeakAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderRepository
            {
                public void Add() { }
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var repository = new {|LS4004:OrderRepository|}();
                    repository.Add();
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4004 reports a test field that constructs a handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4004 reports a test field that constructs a handler")]
    public Task ReportsATestFieldThatConstructsAHandler() =>
        Verify.AnalyzerAsync<TestBoundaryLeakAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class PlaceOrderHandler
            {
                public void Handle() { }
            }

            public sealed class OrderTests
            {
                private readonly PlaceOrderHandler _handler = new {|LS4004:PlaceOrderHandler|}();

                [Fact]
                public void PlaceWhenDraftMarksPlaced() => _handler.Handle();
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4004 reports a test that resolves a repository from the provider.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4004 reports a test that resolves a repository from the provider")]
    public Task ReportsATestThatResolvesARepositoryFromTheProvider() =>
        Verify.AnalyzerAsync<TestBoundaryLeakAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public interface IOrderRepository
            {
                void Add();
            }

            public interface IProvider
            {
                object? GetService(Type serviceType);
            }

            public static class ProviderExtensions
            {
                public static T GetRequiredService<T>(this IProvider provider) where T : class =>
                    provider.GetService(typeof(T)) as T ?? throw new InvalidOperationException();
            }

            public sealed class StubProvider : IProvider
            {
                public object? GetService(Type serviceType) => null;
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    IProvider provider = new StubProvider();
                    var repository = provider.GetRequiredService<{|LS4004:IOrderRepository|}>();
                    repository.Add();
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4004 reports a test that resolves a handler by type from the provider.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4004 reports a test that resolves a handler by type from the provider")]
    public Task ReportsATestThatResolvesAHandlerByTypeFromTheProvider() =>
        Verify.AnalyzerAsync<TestBoundaryLeakAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class PlaceOrderHandler
            {
                public void Handle() { }
            }

            public interface IProvider
            {
                object? GetService(Type serviceType);
            }

            public sealed class StubProvider : IProvider
            {
                public object? GetService(Type serviceType) => null;
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    IProvider provider = new StubProvider();
                    var handler = (PlaceOrderHandler)provider.GetService(typeof({|LS4004:PlaceOrderHandler|}))!;
                    handler.Handle();
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4004 accepts a handler constructed under a Support folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4004 accepts a handler constructed under a Support folder")]
    public Task AcceptsAHandlerConstructedUnderASupportFolder() =>
        Verify.AnalyzerAsync<TestBoundaryLeakAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class PlaceOrderHandler
            {
                public void Handle() { }
            }

            public sealed class OrderTestSupport
            {
                public PlaceOrderHandler CreateHandler() => new PlaceOrderHandler();
            }
            """, assemblyName: "Shop.Domain.Tests", path: "Shop.Orders.Tests/Support/OrderTestSupport.cs");

    /// <summary>LS4004 accepts a handler constructed in a Support namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4004 accepts a handler constructed in a Support namespace")]
    public Task AcceptsAHandlerConstructedInASupportNamespace() =>
        Verify.AnalyzerAsync<TestBoundaryLeakAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests.Support;

            public sealed class PlaceOrderHandler
            {
                public void Handle() { }
            }

            public sealed class OrderSupport
            {
                public PlaceOrderHandler CreateHandler() => new PlaceOrderHandler();
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4004 accepts a handler constructed by a harness type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4004 accepts a handler constructed by a harness type")]
    public Task AcceptsAHandlerConstructedByAHarnessType() =>
        Verify.AnalyzerAsync<TestBoundaryLeakAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class PlaceOrderHandler
            {
                public void Handle() { }
            }

            public sealed class OrderTestHarness
            {
                public PlaceOrderHandler CreateHandler() => new PlaceOrderHandler();
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4004 accepts a repository constructed by a fixture type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4004 accepts a repository constructed by a fixture type")]
    public Task AcceptsARepositoryConstructedByAFixtureType() =>
        Verify.AnalyzerAsync<TestBoundaryLeakAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class OrderRepository
            {
                public void Add() { }
            }

            public sealed class OrderFixture
            {
                public OrderRepository CreateRepository() => new OrderRepository();
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4004 accepts a test that constructs an ordinary type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4004 accepts a test that constructs an ordinary type")]
    public Task AcceptsATestThatConstructsAnOrdinaryType() =>
        Verify.AnalyzerAsync<TestBoundaryLeakAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class Order
            {
                public void Place() { }
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var order = new Order();
                    order.Place();
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4004 accepts a test that resolves an ordinary type from the provider.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4004 accepts a test that resolves an ordinary type from the provider")]
    public Task AcceptsATestThatResolvesAnOrdinaryTypeFromTheProvider() =>
        Verify.AnalyzerAsync<TestBoundaryLeakAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class Order
            {
                public void Place() { }
            }

            public interface IProvider
            {
                object? GetService(Type serviceType);
            }

            public static class ProviderExtensions
            {
                public static T GetRequiredService<T>(this IProvider provider) where T : class =>
                    provider.GetService(typeof(T)) as T ?? throw new InvalidOperationException();
            }

            public sealed class StubProvider : IProvider
            {
                public object? GetService(Type serviceType) => null;
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    IProvider provider = new StubProvider();
                    var order = provider.GetRequiredService<Order>();
                    order.Place();
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4004 ignores a handler constructed outside test projects.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4004 ignores a handler constructed outside test projects")]
    public Task IgnoresAHandlerConstructedOutsideTestProjects() =>
        Verify.AnalyzerAsync<TestBoundaryLeakAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public sealed class PlaceOrderHandler
            {
                public void Handle() { }
            }

            public sealed class OrderRegistration
            {
                public PlaceOrderHandler CreateHandler() => new PlaceOrderHandler();
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS4004 reports a test that substitutes a repository.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4004 reports a test that substitutes a repository")]
    public Task ReportsATestThatSubstitutesARepository() =>
        Verify.AnalyzerAsync<TestBoundaryLeakAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Substitute
            {
                public static T For<T>() where T : class => throw new NotImplementedException();

                public static T ForPartsOf<T>() where T : class => throw new NotImplementedException();

                public static object For(params Type[] types) => throw new NotImplementedException();
            }

            public interface IExpenseRepository
            {
                void Add();
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var repository = Substitute.For<{|LS4004:IExpenseRepository|}>();
                    repository.Add();
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4004 reports a test that substitutes a handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4004 reports a test that substitutes a handler")]
    public Task ReportsATestThatSubstitutesAHandler() =>
        Verify.AnalyzerAsync<TestBoundaryLeakAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Substitute
            {
                public static T For<T>() where T : class => throw new NotImplementedException();

                public static T ForPartsOf<T>() where T : class => throw new NotImplementedException();

                public static object For(params Type[] types) => throw new NotImplementedException();
            }

            public sealed class SubmitExpenseCommandHandler
            {
                public void Handle() { }
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var handler = Substitute.For<{|LS4004:SubmitExpenseCommandHandler|}>();
                    handler.Handle();
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4004 reports a test that substitutes a DbContext.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4004 reports a test that substitutes a DbContext")]
    public Task ReportsATestThatSubstitutesADbContext() =>
        Verify.AnalyzerAsync<TestBoundaryLeakAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Substitute
            {
                public static T For<T>() where T : class => throw new NotImplementedException();

                public static T ForPartsOf<T>() where T : class => throw new NotImplementedException();

                public static object For(params Type[] types) => throw new NotImplementedException();
            }

            public sealed class ExpenseDbContext
            {
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var context = Substitute.For<{|LS4004:ExpenseDbContext|}>();
                    _ = context;
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4004 reports a test that substitutes a document session.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4004 reports a test that substitutes a document session")]
    public Task ReportsATestThatSubstitutesADocumentSession() =>
        Verify.AnalyzerAsync<TestBoundaryLeakAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Substitute
            {
                public static T For<T>() where T : class => throw new NotImplementedException();

                public static T ForPartsOf<T>() where T : class => throw new NotImplementedException();

                public static object For(params Type[] types) => throw new NotImplementedException();
            }

            public interface IDocumentSession
            {
                void Save();
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var session = Substitute.For<{|LS4004:IDocumentSession|}>();
                    session.Save();
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4004 reports a test that substitutes a handler through ForPartsOf.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4004 reports a test that substitutes a handler through ForPartsOf")]
    public Task ReportsATestThatSubstitutesAHandlerThroughForPartsOf() =>
        Verify.AnalyzerAsync<TestBoundaryLeakAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Substitute
            {
                public static T For<T>() where T : class => throw new NotImplementedException();

                public static T ForPartsOf<T>() where T : class => throw new NotImplementedException();

                public static object For(params Type[] types) => throw new NotImplementedException();
            }

            public sealed class SubmitExpenseCommandHandler
            {
                public void Handle() { }
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var handler = Substitute.ForPartsOf<{|LS4004:SubmitExpenseCommandHandler|}>();
                    handler.Handle();
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4004 reports a test that substitutes a handler by typeof.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4004 reports a test that substitutes a handler by typeof")]
    public Task ReportsATestThatSubstitutesAHandlerByTypeof() =>
        Verify.AnalyzerAsync<TestBoundaryLeakAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Substitute
            {
                public static T For<T>() where T : class => throw new NotImplementedException();

                public static T ForPartsOf<T>() where T : class => throw new NotImplementedException();

                public static object For(params Type[] types) => throw new NotImplementedException();
            }

            public sealed class SubmitExpenseCommandHandler
            {
                public void Handle() { }
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var handler = Substitute.For(new[] { typeof({|LS4004:SubmitExpenseCommandHandler|}) });
                    _ = handler;
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4004 accepts a test that substitutes an outside port.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4004 accepts a test that substitutes an outside port")]
    public Task AcceptsATestThatSubstitutesAnOutsidePort() =>
        Verify.AnalyzerAsync<TestBoundaryLeakAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Substitute
            {
                public static T For<T>() where T : class => throw new NotImplementedException();

                public static T ForPartsOf<T>() where T : class => throw new NotImplementedException();

                public static object For(params Type[] types) => throw new NotImplementedException();
            }

            public interface IPaymentGateway
            {
                void Charge();
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var gateway = Substitute.For<IPaymentGateway>();
                    gateway.Charge();
                }
            }
            """, assemblyName: "Shop.Domain.Tests");

    /// <summary>LS4004 accepts a substitute created by a harness type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4004 accepts a substitute created by a harness type")]
    public Task AcceptsASubstituteCreatedByAHarnessType() =>
        Verify.AnalyzerAsync<TestBoundaryLeakAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public static class Substitute
            {
                public static T For<T>() where T : class => throw new NotImplementedException();

                public static T ForPartsOf<T>() where T : class => throw new NotImplementedException();

                public static object For(params Type[] types) => throw new NotImplementedException();
            }

            public sealed class SubmitExpenseCommandHandler
            {
                public void Handle() { }
            }

            public sealed class OrderTestHarness
            {
                public SubmitExpenseCommandHandler CreateSubstitute() => Substitute.For<SubmitExpenseCommandHandler>();
            }
            """, assemblyName: "Shop.Domain.Tests");
}
