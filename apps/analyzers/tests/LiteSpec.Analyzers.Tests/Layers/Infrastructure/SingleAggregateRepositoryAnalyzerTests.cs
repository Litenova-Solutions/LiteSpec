using LiteSpec.Analyzers.Rules.Layers.Infrastructure;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Infrastructure;

/// <summary>Tests for LS2052, the single-aggregate repository boundary.</summary>
public sealed class SingleAggregateRepositoryAnalyzerTests
{
    /// <summary>The aggregate roots and persistence surface the test sources name, declared in one file of each project.</summary>
    private const string Stubs = """
        using System;

        namespace Claimwick.Spending.Domain.Expenses
        {
            public abstract class AggregateRoot<TId>;

            public readonly record struct ExpenseId(Guid Value);

            public sealed class Expense : AggregateRoot<ExpenseId>
            {
            }

            public sealed class ExpenseLineRow
            {
            }
        }

        namespace Claimwick.Spending.Domain.Orders
        {
            public readonly record struct OrderId(Guid Value);

            public sealed class Order : Claimwick.Spending.Domain.Expenses.AggregateRoot<OrderId>
            {
            }
        }

        namespace Claimwick.Spending.Infrastructure.Persistence
        {
            public sealed class Table<T>
                where T : class
            {
            }

            public abstract class SpendingDbContext
            {
                public abstract Table<T> Set<T>()
                    where T : class;

                public abstract Table<T> Query<T>()
                    where T : class;
            }

            public abstract class SpendingSession
            {
                public abstract System.Threading.Tasks.Task<T> LoadAsync<T>(Guid id)
                    where T : class;

                public abstract System.Threading.Tasks.Task<System.Collections.Generic.List<T>> LoadManyAsync<T>(params Guid[] ids)
                    where T : class;
            }
        }
        """;

    /// <summary>LS2052 reports a repository staging another aggregate through Set.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2052 reports a repository staging another aggregate through Set")]
    public Task ReportsARepositoryStagingAnotherAggregateThroughSet() =>
        Verify.AnalyzerAsync<SingleAggregateRepositoryAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseRepository.cs", """
                    using Claimwick.Spending.Domain.Orders;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Infrastructure.Persistence.Expenses;

                    internal sealed class ExpenseRepository
                    {
                        internal void Stage(SpendingDbContext context)
                        {
                            context.Set<{|LS2052:Order|}>();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2052 reports a repository querying another aggregate through Query.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2052 reports a repository querying another aggregate through Query")]
    public Task ReportsARepositoryQueryingAnotherAggregateThroughQuery() =>
        Verify.AnalyzerAsync<SingleAggregateRepositoryAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseRepository.cs", """
                    using Claimwick.Spending.Domain.Orders;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Infrastructure.Persistence.Expenses;

                    internal sealed class ExpenseRepository
                    {
                        internal void Load(SpendingDbContext context)
                        {
                            context.Query<{|LS2052:Order|}>();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2052 reports a repository calling a Domain service.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2052 reports a repository calling a Domain service")]
    public Task ReportsARepositoryCallingADomainService() =>
        Verify.AnalyzerAsync<SingleAggregateRepositoryAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Services/ExpensePricing.cs", """
                    namespace Claimwick.Spending.Domain.Services;

                    public sealed class ExpensePricing
                    {
                        public decimal Calculate() => 0m;
                    }
                    """),
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseRepository.cs", """
                    using Claimwick.Spending.Domain.Services;

                    namespace Claimwick.Spending.Infrastructure.Persistence.Expenses;

                    internal sealed class ExpenseRepository
                    {
                        internal decimal Total(ExpensePricing pricing)
                        {
                            return pricing.{|LS2052:Calculate|}();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2052 accepts a repository staging its own root and an auxiliary row of its folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2052 accepts a repository staging its own root and an auxiliary row of its folder")]
    public Task AcceptsARepositoryStagingItsOwnRootAndAuxiliaryRow() =>
        Verify.AnalyzerAsync<SingleAggregateRepositoryAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseRepository.cs", """
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Infrastructure.Persistence.Expenses;

                    internal sealed class ExpenseRepository
                    {
                        internal void Stage(SpendingDbContext context)
                        {
                            context.Set<Expense>();
                            context.Set<ExpenseLineRow>();
                            context.Query<Expense>();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2052 stays quiet for a read-model repository under Persistence ReadModels.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2052 stays quiet for a read-model repository under Persistence ReadModels")]
    public Task StaysQuietForAReadModelRepository() =>
        Verify.AnalyzerAsync<SingleAggregateRepositoryAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Infrastructure/Persistence/ReadModels/ExpenseSummaries/ExpenseSummaryRepository.cs", """
                    using Claimwick.Spending.Domain.Orders;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Infrastructure.Persistence.ReadModels.ExpenseSummaries;

                    internal sealed class ExpenseSummaryRepository
                    {
                        internal void Stage(SpendingDbContext context)
                        {
                            context.Set<Order>();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2052 reports a Marten prefixed repository loading another aggregate through LoadAsync.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2052 reports a Marten prefixed repository loading another aggregate through LoadAsync")]
    public Task ReportsAMartenRepositoryLoadingAnotherAggregateThroughLoadAsync() =>
        Verify.AnalyzerAsync<SingleAggregateRepositoryAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/MartenExpenseRepository.cs", """
                    using System;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Orders;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Infrastructure.Persistence.Expenses;

                    internal sealed class MartenExpenseRepository
                    {
                        internal Task<Order> Load(SpendingSession session)
                        {
                            return session.LoadAsync<{|LS2052:Order|}>(Guid.Empty);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2052 reports an EfCore prefixed repository loading another aggregate through LoadManyAsync.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2052 reports an EfCore prefixed repository loading another aggregate through LoadManyAsync")]
    public Task ReportsAnEfCoreRepositoryLoadingAnotherAggregateThroughLoadManyAsync() =>
        Verify.AnalyzerAsync<SingleAggregateRepositoryAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/EfCoreExpenseRepository.cs", """
                    using System;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Orders;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Infrastructure.Persistence.Expenses;

                    internal sealed class EfCoreExpenseRepository
                    {
                        internal Task<System.Collections.Generic.List<Order>> Load(SpendingSession session)
                        {
                            return session.LoadManyAsync<{|LS2052:Order|}>(Guid.Empty);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2052 accepts a Marten prefixed repository loading its own root through LoadAsync and LoadManyAsync.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2052 accepts a Marten prefixed repository loading its own root through LoadAsync and LoadManyAsync")]
    public Task AcceptsAMartenRepositoryLoadingItsOwnRoot() =>
        Verify.AnalyzerAsync<SingleAggregateRepositoryAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/MartenExpenseRepository.cs", """
                    using System;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Infrastructure.Persistence.Expenses;

                    internal sealed class MartenExpenseRepository
                    {
                        internal async Task Load(SpendingSession session)
                        {
                            await session.LoadAsync<Expense>(Guid.Empty);
                            await session.LoadManyAsync<Expense>(Guid.Empty);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2052 stays quiet outside Infrastructure.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2052 stays quiet outside Infrastructure")]
    public Task StaysQuietOutsideInfrastructure() =>
        Verify.AnalyzerAsync<SingleAggregateRepositoryAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/ExpenseRepository.cs", """
                    using Claimwick.Spending.Domain.Orders;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class ExpenseRepository
                    {
                        internal void Stage(SpendingDbContext context)
                        {
                            context.Set<Order>();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
