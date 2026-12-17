using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers;

/// <summary>Tests for LS2004, the repository write rule.</summary>
public sealed class CommandPipelineAnalyzerTests
{
    /// <summary>LS2004 accepts a handler calling a repository.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2004 accepts a handler calling a repository")]
    public Task AcceptsAHandlerCallingARepository() =>
        Verify.AnalyzerAsync<CommandPipelineAnalyzer>("""
            namespace Shop.Orders;

            public interface IOrderRepository
            {
                void Store(object order);
            }

            public sealed record PlaceOrderCommand(int Quantity);

            internal sealed class PlaceOrderCommandHandler(IOrderRepository orders)
            {
                public void Handle(PlaceOrderCommand command) => orders.Store(command);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>
    ///     LS2004 reports no session write for a command handler holding the command mediator. The mediator
    ///     itself is LS2021's finding, which MessageSentOutsideEntryPointAnalyzerTests covers.
    /// </summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2004 stays quiet for a command handler holding the command mediator")]
    public Task AcceptsADispatchThroughTheMediator() =>
        Verify.AnalyzerAsync<CommandPipelineAnalyzer>("""
            using System.Threading;
            using System.Threading.Tasks;

            namespace Shop.Orders;

            public interface ICommandMediator
            {
                Task SendAsync(object command, CancellationToken cancellationToken);
            }

            public sealed record PlaceOrderCommand(int Quantity);

            internal sealed class PlaceOrderCommandHandler(ICommandMediator mediator)
            {
                public Task HandleAsync(PlaceOrderCommand command, CancellationToken cancellationToken) =>
                    mediator.SendAsync(command, cancellationToken);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2004 reports an IDocumentSession field.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2004 reports an IDocumentSession field")]
    public Task ReportsASessionField() =>
        Verify.AnalyzerAsync<CommandPipelineAnalyzer>("""
            using Marten;

            namespace Marten
            {
                public interface IDocumentSession { }
            }

            namespace Shop.Orders
            {
                internal sealed class PlaceOrderCommandHandler
                {
                    private readonly {|LS2004:IDocumentSession|} _session = null!;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2004 reports a DbContext subclass parameter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2004 reports a DbContext subclass parameter")]
    public Task ReportsADbContextSubclassParameter() =>
        Verify.AnalyzerAsync<CommandPipelineAnalyzer>("""
            namespace Microsoft.EntityFrameworkCore
            {
                public class DbContext { }
            }

            namespace Shop.Orders
            {
                public sealed class ShopDb : Microsoft.EntityFrameworkCore.DbContext { }

                internal sealed class PlaceOrderCommandHandler
                {
                    public PlaceOrderCommandHandler({|LS2004:ShopDb|} db) { }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2004 reports a session property.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2004 reports a session property")]
    public Task ReportsASessionProperty() =>
        Verify.AnalyzerAsync<CommandPipelineAnalyzer>("""
            using Marten;

            namespace Marten
            {
                public interface IDocumentSession { }
            }

            namespace Shop.Orders
            {
                internal sealed class PlaceOrderCommandHandler
                {
                    public {|LS2004:IDocumentSession|} Session { get; } = null!;
                }
            }
            """, path: "Shop.Spending/Infrastructure/Source.cs");

    /// <summary>LS2004 reports a session local.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2004 reports a session local")]
    public Task ReportsASessionLocal() =>
        Verify.AnalyzerAsync<CommandPipelineAnalyzer>("""
            using Marten;

            namespace Marten
            {
                public interface IDocumentSession { }
            }

            namespace Shop.Orders
            {
                public sealed record PlaceOrderCommand(int Quantity);

                internal sealed class PlaceOrderCommandHandler
                {
                    public void Handle(PlaceOrderCommand command)
                    {
                        {|LS2004:IDocumentSession|} session = null!;
                    }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2004 reports an invocation through a session receiver.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2004 reports an invocation through a session receiver")]
    public Task ReportsASessionReceiverInvocation() =>
        Verify.AnalyzerAsync<CommandPipelineAnalyzer>("""
            using Marten;

            namespace Marten
            {
                public interface IDocumentSession
                {
                    void Store(object entity);
                }
            }

            namespace Shop.Orders
            {
                public sealed record PlaceOrderCommand(int Quantity);

                internal sealed class PlaceOrderCommandHandler
                {
                    private IDocumentSession GetSession() => null!;

                    public void Handle(PlaceOrderCommand command) => GetSession().{|LS2004:Store|}(command);
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2004 accepts a query handler using IDocumentSession.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2004 accepts a query handler using IDocumentSession")]
    public Task AcceptsAQueryHandlerUsingTheSession() =>
        Verify.AnalyzerAsync<CommandPipelineAnalyzer>("""
            using Marten;

            namespace Marten
            {
                public interface IDocumentSession { }
            }

            namespace Shop.Orders
            {
                internal sealed class GetOrderQueryHandler
                {
                    private readonly IDocumentSession _session = null!;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2004 reports a DbContext field and DbSet field.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2004 reports a DbContext field and DbSet field")]
    public Task ReportsADbContextAndDbSetField() =>
        Verify.AnalyzerAsync<CommandPipelineAnalyzer>("""
            using Microsoft.EntityFrameworkCore;

            namespace Microsoft.EntityFrameworkCore
            {
                public class DbContext { }

                public class DbSet<T> { }
            }

            namespace Shop.Orders
            {
                internal sealed class Order { }

                internal sealed class PlaceOrderCommandHandler
                {
                    private readonly {|LS2004:DbContext|} _dbContext = null!;
                    private readonly {|LS2004:DbSet<Order>|} _orders = null!;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2004 accepts a query handler using DbContext.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2004 accepts a query handler using DbContext")]
    public Task AcceptsAQueryHandlerUsingDbContext() =>
        Verify.AnalyzerAsync<CommandPipelineAnalyzer>("""
            using Microsoft.EntityFrameworkCore;

            namespace Microsoft.EntityFrameworkCore
            {
                public class DbContext { }
            }

            namespace Shop.Orders
            {
                public sealed class ShopDb : DbContext { }

                internal sealed class GetOrderQueryHandler
                {
                    private readonly ShopDb _db = null!;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2004 stays silent in WebApi.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2004 stays silent in WebApi")]
    public Task StaysSilentInWebApi() =>
        Verify.AnalyzerAsync<CommandPipelineAnalyzer>("""
            using Marten;

            namespace Marten
            {
                public interface IDocumentSession { }
            }

            namespace Shop.Orders
            {
                internal sealed class PlaceOrderCommandHandler
                {
                    private readonly IDocumentSession _session = null!;
                }
            }
            """, assemblyName: "Shop.WebApi");

    /// <summary>LS2004 stays silent in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2004 stays silent in Domain")]
    public Task StaysSilentInDomain() =>
        Verify.AnalyzerAsync<CommandPipelineAnalyzer>("""
            using Marten;

            namespace Marten
            {
                public interface IDocumentSession { }
            }

            namespace Shop.Orders
            {
                internal sealed class PlaceOrderCommandHandler
                {
                    private readonly IDocumentSession _session = null!;
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

}
