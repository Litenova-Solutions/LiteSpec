using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Domain;

/// <summary>Tests for LS1019, asynchronous methods in Domain.</summary>
public sealed class DomainAsyncMethodAnalyzerTests
{
    /// <summary>LS1019 reports every task-like return type in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-asynchronous-reads-out-of-domain</proves>
    [Fact(DisplayName = "LS1019 reports every task-like return type in Domain")]
    public Task ReportsEveryTaskLikeReturnType() =>
        Verify.AnalyzerAsync<DomainAsyncMethodAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;

            namespace Shop.Orders;

            public sealed class OrderReads
            {
                public Task {|LS1019:Load|}() => Task.CompletedTask;

                public Task<int> {|LS1019:Count|}() => Task.FromResult(0);

                public ValueTask {|LS1019:Flush|}() => ValueTask.CompletedTask;

                public ValueTask<int> {|LS1019:Measure|}() => new ValueTask<int>(0);

                public IAsyncEnumerable<int> {|LS1019:List|}() => Watch();

                private static async IAsyncEnumerable<int> {|LS1019:Watch|}()
                {
                    await Task.CompletedTask;
                    yield return 1;
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1019 reports an async method with no task return type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-asynchronous-reads-out-of-domain</proves>
    [Fact(DisplayName = "LS1019 reports an async method with no task return type")]
    public Task ReportsAnAsyncMethodWithNoTaskReturnType() =>
        Verify.AnalyzerAsync<DomainAsyncMethodAnalyzer>("""
            using System.Threading.Tasks;

            namespace Shop.Orders;

            public sealed class OrderFlusher
            {
                public async void {|LS1019:Flush|}()
                {
                    await Task.CompletedTask;
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1019 reports a task method on an interface outside a repository.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-asynchronous-reads-out-of-domain</proves>
    [Fact(DisplayName = "LS1019 reports a task method on an interface outside a repository")]
    public Task ReportsATaskMethodOnAnInterfaceOutsideARepository() =>
        Verify.AnalyzerAsync<DomainAsyncMethodAnalyzer>("""
            using System;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Shop.Orders;

            public sealed class Order
            {
            }

            public readonly record struct OrderId(Guid Value);

            public interface IOrderQueries
            {
                Task<Order?> {|LS1019:FindAsync|}(OrderId id, CancellationToken cancellationToken);
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1019 accepts an asynchronous declaration on a repository interface.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-asynchronous-reads-out-of-domain</proves>
    [Fact(DisplayName = "LS1019 accepts an asynchronous declaration on a repository interface")]
    public Task AcceptsAnAsynchronousDeclarationOnARepositoryInterface() =>
        Verify.AnalyzerAsync<DomainAsyncMethodAnalyzer>("""
            using System;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Shop.Orders;

            public sealed class Order
            {
            }

            public readonly record struct OrderId(Guid Value);

            public interface IOrderRepository
            {
                Task<Order?> FindAsync(OrderId id, CancellationToken cancellationToken);
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1019 accepts a class method implementing a repository interface member.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-asynchronous-reads-out-of-domain</proves>
    [Fact(DisplayName = "LS1019 accepts a class method implementing a repository interface member")]
    public Task AcceptsAClassMethodImplementingARepositoryInterfaceMember() =>
        Verify.AnalyzerAsync<DomainAsyncMethodAnalyzer>("""
            using System;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Shop.Orders;

            public sealed class Order
            {
            }

            public readonly record struct OrderId(Guid Value);

            public interface IOrderRepository
            {
                Task<Order?> FindAsync(OrderId id, CancellationToken cancellationToken);
            }

            public sealed class OrderStore : IOrderRepository
            {
                public Task<Order?> FindAsync(OrderId id, CancellationToken cancellationToken) => Task.FromResult<Order?>(null);
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1019 accepts a synchronous method in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-asynchronous-reads-out-of-domain</proves>
    [Fact(DisplayName = "LS1019 accepts a synchronous method in Domain")]
    public Task AcceptsASynchronousMethodInDomain() =>
        Verify.AnalyzerAsync<DomainAsyncMethodAnalyzer>("""
            namespace Shop.Orders;

            public sealed class OrderTotals
            {
                public int Total(int first, int second) => first + second;
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1019 stays quiet outside Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-asynchronous-reads-out-of-domain</proves>
    [Fact(DisplayName = "LS1019 stays quiet outside Domain")]
    public Task StaysQuietOutsideDomain() =>
        Verify.AnalyzerAsync<DomainAsyncMethodAnalyzer>("""
            using System.Threading.Tasks;

            namespace Shop.Orders;

            public sealed class OrderReads
            {
                public Task<int> Count() => Task.FromResult(0);
            }
            """, path: "Shop.Spending/Application/Source.cs");
}
