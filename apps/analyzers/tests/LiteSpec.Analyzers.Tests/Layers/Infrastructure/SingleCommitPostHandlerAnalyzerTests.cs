using LiteSpec.Analyzers.Rules.Layers.Infrastructure;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Infrastructure;

/// <summary>Tests for LS2067, the single Platform commit post-handler.</summary>
public sealed class SingleCommitPostHandlerAnalyzerTests
{
    /// <summary>The commit target surface the test sources name, declared in one file of each project.</summary>
    private const string Stubs = """
        using System.Threading;
        using System.Threading.Tasks;

        namespace Claimwick.Spending.Infrastructure.Persistence
        {
            public interface IDocumentSession
            {
                Task SaveChangesAsync(CancellationToken cancellationToken = default);
            }

            public abstract class DbContext
            {
                public virtual Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(0);
            }

            public sealed class SpendingDbContext : DbContext
            {
            }
        }
        """;

    /// <summary>LS2067 reports a handler that commits the document session itself.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2067 reports a handler that commits the document session itself")]
    public Task ReportsAHandlerCommittingTheSession() =>
        Verify.AnalyzerAsync<SingleCommitPostHandlerAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal Task Handle(IDocumentSession session)
                        {
                            return session.{|LS2067:SaveChangesAsync|}();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2067 reports a pipeline behavior that commits outside the Platform post-handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2067 reports a pipeline behavior that commits outside the Platform post-handler")]
    public Task ReportsABehaviorCommittingOutsideThePlatformPostHandler() =>
        Verify.AnalyzerAsync<SingleCommitPostHandlerAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Infrastructure/Pipeline/ExpenseCommitBehavior.cs", """
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Infrastructure.Pipeline;

                    internal sealed class ExpenseCommitBehavior
                    {
                        internal Task Handle(SpendingDbContext context)
                        {
                            return context.{|LS2067:SaveChangesAsync|}();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2067 accepts the Platform commit post-handler committing the scoped session.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2067 accepts the Platform commit post-handler committing the scoped session")]
    public Task AcceptsThePlatformCommitPostHandler() =>
        Verify.AnalyzerAsync<SingleCommitPostHandlerAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Infrastructure/Platform/Persistence/CommitPostHandler.cs", """
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Infrastructure.Platform.Persistence;

                    internal sealed class CommitPostHandler
                    {
                        internal Task Handle(IDocumentSession session)
                        {
                            return session.SaveChangesAsync();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2067 reports a post-handler that sits outside Platform.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2067 reports a post-handler that sits outside Platform")]
    public Task ReportsAPostHandlerOutsidePlatform() =>
        Verify.AnalyzerAsync<SingleCommitPostHandlerAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Infrastructure/Persistence/CommitPostHandler.cs", """
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Infrastructure.Persistence;

                    internal sealed class CommitPostHandler
                    {
                        internal Task Handle(IDocumentSession session)
                        {
                            return session.{|LS2067:SaveChangesAsync|}();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2067 stays quiet for a save call on a type that is no commit target.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    [Fact(DisplayName = "LS2067 stays quiet for a save call on a type that is no commit target")]
    public Task StaysQuietForANonCommitTarget() =>
        Verify.AnalyzerAsync<SingleCommitPostHandlerAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class DraftStore
                    {
                        internal int SaveChangesAsync() => 0;
                    }

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal int Handle(DraftStore store)
                        {
                            return store.SaveChangesAsync();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
