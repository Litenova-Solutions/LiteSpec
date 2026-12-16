using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers;

/// <summary>Tests for LS2062, the handler or repository commit rule.</summary>
public sealed class SaveChangesInHandlerOrRepoAnalyzerTests
{
    /// <summary>LS2062 reports a command handler calling SaveChangesAsync on a document session.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2062 reports a command handler calling SaveChangesAsync on a document session")]
    public Task ReportsACommandHandlerCallingSaveChangesAsyncOnASession() =>
        Verify.AnalyzerAsync<SaveChangesInHandlerOrRepoAnalyzer>("""
            using System.Threading.Tasks;
            using Marten;

            namespace Marten
            {
                public interface IDocumentSession
                {
                    void Store(object entity);
                    Task SaveChangesAsync();
                }
            }

            namespace Shop.Orders
            {
                public sealed record PlaceOrderCommand(int Quantity);

                internal sealed class PlaceOrderCommandHandler(IDocumentSession session)
                {
                    public async Task HandleAsync(PlaceOrderCommand command)
                    {
                        session.Store(command);
                        await session.{|LS2062:SaveChangesAsync|}();
                    }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2062 reports a repository calling SaveChanges on a database context.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2062 reports a repository calling SaveChanges on a database context")]
    public Task ReportsARepositoryCallingSaveChangesOnADbContext() =>
        Verify.AnalyzerAsync<SaveChangesInHandlerOrRepoAnalyzer>("""
            namespace Microsoft.EntityFrameworkCore
            {
                public class DbContext
                {
                    public int SaveChanges() => 0;
                }
            }

            namespace Shop.Spending.Infrastructure
            {
                public sealed class ShopDb : Microsoft.EntityFrameworkCore.DbContext { }

                internal sealed class OrderRepository(ShopDb db)
                {
                    public void Store(object order) => db.{|LS2062:SaveChanges|}();
                }
            }
            """, path: "Shop.Spending/Infrastructure/Source.cs");

    /// <summary>LS2062 reports a repository calling SaveChangesAsync on a document session.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2062 reports a repository calling SaveChangesAsync on a document session")]
    public Task ReportsARepositoryCallingSaveChangesAsyncOnASession() =>
        Verify.AnalyzerAsync<SaveChangesInHandlerOrRepoAnalyzer>("""
            using System.Threading.Tasks;
            using Marten;

            namespace Marten
            {
                public interface IDocumentSession
                {
                    void Store(object entity);
                    Task SaveChangesAsync();
                }
            }

            namespace Shop.Spending.Infrastructure
            {
                internal sealed class OrderRepository(IDocumentSession session)
                {
                    public async Task StoreAsync(object order)
                    {
                        session.Store(order);
                        await session.{|LS2062:SaveChangesAsync|}();
                    }
                }
            }
            """, path: "Shop.Spending/Infrastructure/Source.cs");

    /// <summary>LS2062 reports a handler calling SaveChangesAsync on a unit of work.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2062 reports a handler calling SaveChangesAsync on a unit of work")]
    public Task ReportsAHandlerCallingSaveChangesAsyncOnAUnitOfWork() =>
        Verify.AnalyzerAsync<SaveChangesInHandlerOrRepoAnalyzer>("""
            using System.Threading.Tasks;

            namespace Shop.Persistence
            {
                public interface IUnitOfWork
                {
                    Task SaveChangesAsync();
                }
            }

            namespace Shop.Orders
            {
                using Shop.Persistence;

                public sealed record PlaceOrderCommand(int Quantity);

                internal sealed class PlaceOrderCommandHandler(IUnitOfWork unitOfWork)
                {
                    public async Task HandleAsync(PlaceOrderCommand command)
                    {
                        await unitOfWork.{|LS2062:SaveChangesAsync|}();
                    }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2062 reports a handler calling SaveChangesAsync on a store whose base type is a unit of work.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2062 reports a handler calling SaveChangesAsync on a store whose base type is a unit of work")]
    public Task ReportsAHandlerCallingSaveChangesAsyncOnAStoreDerivedFromAUnitOfWork() =>
        Verify.AnalyzerAsync<SaveChangesInHandlerOrRepoAnalyzer>("""
            using System.Threading.Tasks;

            namespace Shop.Persistence
            {
                public class EfUnitOfWork
                {
                    public Task SaveChangesAsync() => Task.CompletedTask;
                }

                public sealed class OrderStore : EfUnitOfWork { }
            }

            namespace Shop.Orders
            {
                using Shop.Persistence;

                internal sealed class PlaceOrderCommandHandler(OrderStore store)
                {
                    public async Task HandleAsync()
                    {
                        await store.{|LS2062:SaveChangesAsync|}();
                    }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2062 reports a query handler calling SaveChangesAsync on a document session.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2062 reports a query handler calling SaveChangesAsync on a document session")]
    public Task ReportsAQueryHandlerCallingSaveChangesAsync() =>
        Verify.AnalyzerAsync<SaveChangesInHandlerOrRepoAnalyzer>("""
            using System.Threading.Tasks;
            using Marten;

            namespace Marten
            {
                public interface IDocumentSession
                {
                    Task SaveChangesAsync();
                }
            }

            namespace Shop.Orders
            {
                internal sealed class GetOrderQueryHandler(IDocumentSession session)
                {
                    public async Task HandleAsync()
                    {
                        await session.{|LS2062:SaveChangesAsync|}();
                    }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2062 reports a pipeline-named handler calling SaveChangesAsync on a document session.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2062 reports a pipeline-named handler calling SaveChangesAsync on a document session")]
    public Task ReportsAnOrderPipelineHandlerCallingSaveChangesAsync() =>
        Verify.AnalyzerAsync<SaveChangesInHandlerOrRepoAnalyzer>("""
            using System.Threading.Tasks;
            using Marten;

            namespace Marten
            {
                public interface IDocumentSession
                {
                    Task SaveChangesAsync();
                }
            }

            namespace Shop.Orders
            {
                internal sealed class OrderPipelineHandler(IDocumentSession session)
                {
                    public async Task HandleAsync()
                    {
                        await session.{|LS2062:SaveChangesAsync|}();
                    }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2062 reports pipeline commit middleware calling SaveChangesAsync on a document session.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2062 reports pipeline commit middleware calling SaveChangesAsync on a document session")]
    public Task ReportsAPipelineCommitMiddlewareCallingSaveChangesAsync() =>
        Verify.AnalyzerAsync<SaveChangesInHandlerOrRepoAnalyzer>("""
            using System.Threading.Tasks;
            using Marten;

            namespace Marten
            {
                public interface IDocumentSession
                {
                    Task SaveChangesAsync();
                }
            }

            namespace Shop.Spending.Infrastructure.Pipeline
            {
                internal sealed class CommandCommitMiddleware(IDocumentSession session)
                {
                    public async Task CommitAsync()
                    {
                        await session.{|LS2062:SaveChangesAsync|}();
                    }
                }
            }
            """, path: "Shop.Spending/Infrastructure/Pipeline/CommandCommitMiddleware.cs");

    /// <summary>LS2062 reports a pipeline behavior calling SaveChangesAsync on a document session.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2062 reports a pipeline behavior calling SaveChangesAsync on a document session")]
    public Task ReportsAPipelineBehaviorCallingSaveChangesAsync() =>
        Verify.AnalyzerAsync<SaveChangesInHandlerOrRepoAnalyzer>("""
            using System.Threading.Tasks;
            using Marten;

            namespace Marten
            {
                public interface IDocumentSession
                {
                    Task SaveChangesAsync();
                }
            }

            namespace Shop.Spending.Infrastructure.Pipeline
            {
                internal sealed class CommandCommitBehavior(IDocumentSession session)
                {
                    public async Task CommitAsync()
                    {
                        await session.{|LS2062:SaveChangesAsync|}();
                    }
                }
            }
            """, path: "Shop.Spending/Infrastructure/Pipeline/CommandCommitBehavior.cs");

    /// <summary>LS2062 accepts a Platform post-handler calling SaveChangesAsync on a document session.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2062 accepts a Platform post-handler calling SaveChangesAsync on a document session")]
    public Task AcceptsAPlatformPostHandlerCallingSaveChangesAsync() =>
        Verify.AnalyzerAsync<SaveChangesInHandlerOrRepoAnalyzer>("""
            using System.Threading.Tasks;
            using Marten;

            namespace Marten
            {
                public interface IDocumentSession
                {
                    Task SaveChangesAsync();
                }
            }

            namespace Shop.Platform.Persistence
            {
                internal sealed class CommitPostHandler(IDocumentSession session)
                {
                    public async Task CommitAsync()
                    {
                        await session.SaveChangesAsync();
                    }
                }
            }
            """, path: "Shop.Platform/Persistence/CommitPostHandler.cs");

    /// <summary>LS2062 accepts a handler calling SaveChangesAsync on an unrelated store.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2062 accepts a handler calling SaveChangesAsync on an unrelated store")]
    public Task AcceptsAHandlerCallingSaveChangesAsyncOnAnUnrelatedStore() =>
        Verify.AnalyzerAsync<SaveChangesInHandlerOrRepoAnalyzer>("""
            using System.Threading.Tasks;

            namespace Shop.Orders
            {
                public sealed record PlaceOrderCommand(int Quantity);

                internal sealed class OrderStore
                {
                    public Task SaveChangesAsync() => Task.CompletedTask;
                }

                internal sealed class PlaceOrderCommandHandler(OrderStore store)
                {
                    public async Task HandleAsync(PlaceOrderCommand command)
                    {
                        await store.SaveChangesAsync();
                    }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2062 accepts a handler calling another session method.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2062 accepts a handler calling another session method")]
    public Task AcceptsAHandlerCallingAnotherSessionMethod() =>
        Verify.AnalyzerAsync<SaveChangesInHandlerOrRepoAnalyzer>("""
            using System.Threading.Tasks;
            using Marten;

            namespace Marten
            {
                public interface IDocumentSession
                {
                    void Store(object entity);
                    Task SaveChangesAsync();
                }
            }

            namespace Shop.Orders
            {
                public sealed record PlaceOrderCommand(int Quantity);

                internal sealed class PlaceOrderCommandHandler(IDocumentSession session)
                {
                    public void Handle(PlaceOrderCommand command) => session.Store(command);
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2062 accepts a non-handler service calling SaveChangesAsync on a document session.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2062 accepts a non-handler service calling SaveChangesAsync on a document session")]
    public Task AcceptsANonHandlerServiceCallingSaveChangesAsync() =>
        Verify.AnalyzerAsync<SaveChangesInHandlerOrRepoAnalyzer>("""
            using System.Threading.Tasks;
            using Marten;

            namespace Marten
            {
                public interface IDocumentSession
                {
                    Task SaveChangesAsync();
                }
            }

            namespace Shop.Orders
            {
                internal sealed class OrderService(IDocumentSession session)
                {
                    public async Task CommitAsync()
                    {
                        await session.SaveChangesAsync();
                    }
                }
            }
            """, path: "Shop.Spending/Infrastructure/Source.cs");

    /// <summary>LS2062 stays silent in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2062 stays silent in Domain")]
    public Task StaysSilentInDomain() =>
        Verify.AnalyzerAsync<SaveChangesInHandlerOrRepoAnalyzer>("""
            using System.Threading.Tasks;
            using Marten;

            namespace Marten
            {
                public interface IDocumentSession
                {
                    Task SaveChangesAsync();
                }
            }

            namespace Shop.Orders
            {
                internal sealed class PlaceOrderCommandHandler(IDocumentSession session)
                {
                    public async Task HandleAsync()
                    {
                        await session.SaveChangesAsync();
                    }
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS2062 accepts a store implementing IXmlRepository calling SaveChanges on a database context.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2062 accepts a store implementing IXmlRepository calling SaveChanges on a database context")]
    public Task AcceptsAStoreImplementingXmlRepositoryCallingSaveChangesOnADbContext() =>
        Verify.AnalyzerAsync<SaveChangesInHandlerOrRepoAnalyzer>("""
            namespace Microsoft.AspNetCore.DataProtection.Repositories
            {
                public interface IXmlRepository
                {
                    string Retrieve();
                }
            }

            namespace Microsoft.EntityFrameworkCore
            {
                public class DbContext
                {
                    public int SaveChanges() => 0;
                }
            }

            namespace Shop.Spending.Infrastructure
            {
                public sealed class ShopDb : Microsoft.EntityFrameworkCore.DbContext { }

                internal sealed class XmlKeyStore(ShopDb db) : Microsoft.AspNetCore.DataProtection.Repositories.IXmlRepository
                {
                    public string Retrieve()
                    {
                        db.SaveChanges();
                        return string.Empty;
                    }
                }
            }
            """, path: "Shop.Spending/Infrastructure/Source.cs");

    /// <summary>LS2062 accepts a store implementing a framework handler contract calling SaveChanges on a database context.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2062 accepts a store implementing a framework handler contract calling SaveChanges on a database context")]
    public Task AcceptsAStoreImplementingAFrameworkHandlerCallingSaveChangesOnADbContext() =>
        Verify.AnalyzerAsync<SaveChangesInHandlerOrRepoAnalyzer>("""
            namespace System.Net.Http
            {
                public interface ITextHandler
                {
                    void Handle();
                }
            }

            namespace Microsoft.EntityFrameworkCore
            {
                public class DbContext
                {
                    public int SaveChanges() => 0;
                }
            }

            namespace Shop.Spending.Infrastructure
            {
                public sealed class ShopDb : Microsoft.EntityFrameworkCore.DbContext { }

                internal sealed class TextStore(ShopDb db) : System.Net.Http.ITextHandler
                {
                    public void Handle() => db.SaveChanges();
                }
            }
            """, path: "Shop.Spending/Infrastructure/Source.cs");

    /// <summary>LS2062 reports a store implementing IOrderRepository calling SaveChanges on a database context.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2062 reports a store implementing IOrderRepository calling SaveChanges on a database context")]
    public Task ReportsAStoreImplementingOrderRepositoryCallingSaveChangesOnADbContext() =>
        Verify.AnalyzerAsync<SaveChangesInHandlerOrRepoAnalyzer>("""
            namespace Microsoft.EntityFrameworkCore
            {
                public class DbContext
                {
                    public int SaveChanges() => 0;
                }
            }

            namespace Shop.Orders
            {
                public interface IOrderRepository
                {
                    void Add(object order);
                }
            }

            namespace Shop.Spending.Infrastructure
            {
                using Shop.Orders;

                public sealed class ShopDb : Microsoft.EntityFrameworkCore.DbContext { }

                internal sealed class OrderStore(ShopDb db) : IOrderRepository
                {
                    public void Add(object order) => db.{|LS2062:SaveChanges|}();
                }
            }
            """, path: "Shop.Spending/Infrastructure/Source.cs");

    /// <summary>LS2062 reports a handler calling SaveChanges on a context named by the DbContext suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2062 reports a handler calling SaveChanges on a DbContext-suffixed context")]
    public Task ReportsAHandlerCallingSaveChangesOnADbContextSuffixedContext() =>
        Verify.AnalyzerAsync<SaveChangesInHandlerOrRepoAnalyzer>("""
            namespace Shop.Spending.Infrastructure
            {
                public sealed class ExpenseDbContext
                {
                    public int SaveChanges() => 0;
                }

                internal sealed class ExpenseSubmitterHandler(ExpenseDbContext db)
                {
                    public void Handle() => db.{|LS2062:SaveChanges|}();
                }
            }
            """, path: "Shop.Spending/Infrastructure/Source.cs");

    /// <summary>LS2062 reports SubmitOrderCommandHandler calling SaveChangesAsync on a document session.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2062 reports SubmitOrderCommandHandler calling SaveChangesAsync on a document session")]
    public Task ReportsSubmitOrderCommandHandlerCallingSaveChangesAsyncOnASession() =>
        Verify.AnalyzerAsync<SaveChangesInHandlerOrRepoAnalyzer>("""
            using System.Threading.Tasks;
            using Marten;

            namespace Marten
            {
                public interface IDocumentSession
                {
                    Task SaveChangesAsync();
                }
            }

            namespace Shop.Orders
            {
                public sealed record SubmitOrderCommand(int Quantity);

                internal sealed class SubmitOrderCommandHandler(IDocumentSession session)
                {
                    public async Task HandleAsync(SubmitOrderCommand command)
                    {
                        await session.{|LS2062:SaveChangesAsync|}();
                    }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");
}
