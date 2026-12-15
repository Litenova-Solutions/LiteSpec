using LiteSpec.Analyzers.CodeFixes;
using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.CodeFixes;

/// <summary>Tests the remove direct commit fix: the removed statement, and the Fix All policy.</summary>
public sealed class RemoveDirectCommitCodeFixTests
{
    /// <summary>Remove direct commit removes an awaited SaveChangesAsync statement from a handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "Remove direct commit removes an awaited SaveChangesAsync statement from a handler")]
    public Task RemovesAnAwaitedSaveChangesStatementFromAHandler() =>
        Verify.CodeFixAsync<SaveChangesInHandlerOrRepoAnalyzer, RemoveDirectCommitCodeFixProvider>(
            """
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
                        await session.SaveChangesAsync();
                    }
                }
            }
            """,
            """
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
                    }
                }
            }
            """,
            "Remove direct commit",
            [], "Shop.Spending", path: "Shop.Spending/Application/Source.cs");

    /// <summary>Remove direct commit removes a SaveChanges statement sharing its line with staged work.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "Remove direct commit removes a SaveChanges statement sharing its line")]
    public Task RemovesASaveChangesStatementSharingItsLine() =>
        Verify.CodeFixAsync<SaveChangesInHandlerOrRepoAnalyzer, RemoveDirectCommitCodeFixProvider>(
            """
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
                        await session.SaveChangesAsync(); session.Store(command);
                    }
                }
            }
            """,
            """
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
                    }
                }
            }
            """,
            "Remove direct commit",
            [], "Shop.Spending", path: "Shop.Spending/Application/Source.cs");

    /// <summary>Fix All removes direct commits in two files.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "Fix All removes direct commits in two files")]
    public Task FixAllRemovesDirectCommitsInTwoFiles() =>
        Verify.CodeFixAllAsync<SaveChangesInHandlerOrRepoAnalyzer, RemoveDirectCommitCodeFixProvider>(
            [
                ("Shop.Spending/Application/PlaceOrder.cs", """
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
                        internal sealed class PlaceOrderCommandHandler(IDocumentSession session)
                        {
                            public async Task HandleAsync()
                            {
                                await session.SaveChangesAsync();
                            }
                        }
                    }
                    """),
                ("Shop.Spending/Infrastructure/OrderRepository.cs", """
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
                            public void Store(object order)
                            {
                                db.SaveChanges();
                            }
                        }
                    }
                    """),
            ],
            [
                ("Shop.Spending/Application/PlaceOrder.cs", """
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
                        internal sealed class PlaceOrderCommandHandler(IDocumentSession session)
                        {
                            public async Task HandleAsync()
                            {
                            }
                        }
                    }
                    """),
                ("Shop.Spending/Infrastructure/OrderRepository.cs", """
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
                            public void Store(object order)
                            {
                            }
                        }
                    }
                    """),
            ],
            [],
            "RemoveDirectCommit",
            "Shop.Spending");

    /// <summary>A Platform post-handler commit reports nothing, so no fix is offered.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "A Platform post-handler commit reports nothing")]
    public Task IgnoresAPlatformPostHandlerCommit() =>
        Verify.AnalyzerAsync<SaveChangesInHandlerOrRepoAnalyzer>(
            """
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

    /// <summary>Remove direct commit offers Fix All.</summary>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "Remove direct commit offers Fix All")]
    public void OffersFixAll()
    {
        Assert.NotNull(new RemoveDirectCommitCodeFixProvider().GetFixAllProvider());
    }
}
