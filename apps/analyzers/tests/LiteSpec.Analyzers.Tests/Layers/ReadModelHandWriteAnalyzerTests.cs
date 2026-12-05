using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers;

/// <summary>Tests for LS2054, the hand-written read-model write in an event handler.</summary>
public sealed class ReadModelHandWriteAnalyzerTests
{
    /// <summary>LS2054 reports an event handler adding to a read-model set.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#place-each-read-model-in-its-top-level-read-models-folder</proves>
    [Fact(DisplayName = "LS2054 reports an event handler adding to a read-model set")]
    public Task ReportsAnEventHandlerAddingToAReadModelSet() =>
        Verify.AnalyzerAsync<ReadModelHandWriteAnalyzer>(
            [
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/Stubs.cs", """
                    namespace StoreStubs;

                    public class DbSet<T>
                    {
                        public void Add(T entity) { }
                    }

                    public abstract class ExpenseStoreContext
                    {
                        internal DbSet<Claimwick.Spending.ReadModels.ExpenseSummaries.ExpenseSummary> Summaries { get; } = null!;

                        internal virtual int SaveChangesAsync() => 0;
                    }

                    public interface IEventHandler<TEvent>;

                    public sealed class ExpenseSubmittedDomainEvent;
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/ExpenseSummariesOnSubmittedHandler.cs", """
                    using StoreStubs;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class ExpenseSummariesOnSubmittedHandler : IEventHandler<ExpenseSubmittedDomainEvent>
                    {
                        private readonly DbSet<Claimwick.Spending.ReadModels.ExpenseSummaries.ExpenseSummary> _summaries;
                        private readonly ExpenseStoreContext _store;

                        public ExpenseSummariesOnSubmittedHandler(
                            DbSet<Claimwick.Spending.ReadModels.ExpenseSummaries.ExpenseSummary> summaries,
                            ExpenseStoreContext store)
                        {
                            _summaries = summaries;
                            _store = store;
                        }

                        internal void Handle(ExpenseSubmittedDomainEvent @event)
                        {
                            _summaries.{|LS2054:Add|}(new Claimwick.Spending.ReadModels.ExpenseSummaries.ExpenseSummary());
                            _store.{|LS2054:SaveChangesAsync|}();
                        }
                    }
                    """),
                ("Claimwick.Spending/ReadModels/ExpenseSummaries/ExpenseSummary.cs", """
                    namespace Claimwick.Spending.ReadModels.ExpenseSummaries;

                    internal sealed class ExpenseSummary
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2054 accepts an event handler that stages through a repository.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#place-each-read-model-in-its-top-level-read-models-folder</proves>
    [Fact(DisplayName = "LS2054 accepts an event handler that stages through a repository")]
    public Task AcceptsAnEventHandlerThatStagesThroughARepository() =>
        Verify.AnalyzerAsync<ReadModelHandWriteAnalyzer>(
            [
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/Stubs.cs", """
                    namespace StoreStubs;

                    public interface IEventHandler<TEvent>;

                    public sealed class ExpenseSubmittedDomainEvent;

                    public interface IExpenseRepository
                    {
                        void Stage(object expense);
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/ExpenseSummariesOnSubmittedHandler.cs", """
                    using StoreStubs;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class ExpenseSummariesOnSubmittedHandler : IEventHandler<ExpenseSubmittedDomainEvent>
                    {
                        private readonly IExpenseRepository _expenses;

                        public ExpenseSummariesOnSubmittedHandler(IExpenseRepository expenses)
                        {
                            _expenses = expenses;
                        }

                        internal void Handle(ExpenseSubmittedDomainEvent @event)
                        {
                        }
                    }
                    """),
                ("Claimwick.Spending/ReadModels/ExpenseSummaries/ExpenseSummary.cs", """
                    namespace Claimwick.Spending.ReadModels.ExpenseSummaries;

                    internal sealed class ExpenseSummary
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2054 ignores a write to an aggregate set that holds no read model.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#place-each-read-model-in-its-top-level-read-models-folder</proves>
    [Fact(DisplayName = "LS2054 ignores a write to an aggregate set that holds no read model")]
    public Task IgnoresAWriteToAnAggregateSetThatHoldsNoReadModel() =>
        Verify.AnalyzerAsync<ReadModelHandWriteAnalyzer>(
            [
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/Stubs.cs", """
                    namespace StoreStubs;

                    public class DbSet<T>
                    {
                        public void Add(T entity) { }
                    }

                    public abstract class ExpenseStoreContext
                    {
                        internal DbSet<Claimwick.Spending.Domain.Expenses.Expense> Expenses { get; } = null!;

                        internal virtual int SaveChangesAsync() => 0;
                    }

                    public interface IEventHandler<TEvent>;

                    public sealed class ExpenseSubmittedDomainEvent;
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/ExpenseOnSubmittedHandler.cs", """
                    using StoreStubs;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class ExpenseOnSubmittedHandler : IEventHandler<ExpenseSubmittedDomainEvent>
                    {
                        private readonly DbSet<Claimwick.Spending.Domain.Expenses.Expense> _expenses;
                        private readonly ExpenseStoreContext _store;

                        public ExpenseOnSubmittedHandler(
                            DbSet<Claimwick.Spending.Domain.Expenses.Expense> expenses,
                            ExpenseStoreContext store)
                        {
                            _expenses = expenses;
                            _store = store;
                        }

                        internal void Handle(ExpenseSubmittedDomainEvent @event)
                        {
                            _expenses.Add(new Claimwick.Spending.Domain.Expenses.Expense());
                            _store.SaveChangesAsync();
                        }
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    internal sealed class Expense
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2054 ignores a read-model write in a class that handles no event.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#place-each-read-model-in-its-top-level-read-models-folder</proves>
    [Fact(DisplayName = "LS2054 ignores a read-model write in a class that handles no event")]
    public Task IgnoresAReadModelWriteInAClassThatHandlesNoEvent() =>
        Verify.AnalyzerAsync<ReadModelHandWriteAnalyzer>(
            [
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/Stubs.cs", """
                    namespace StoreStubs;

                    public class DbSet<T>
                    {
                        public void Add(T entity) { }
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/ExpenseSummaryWriter.cs", """
                    using StoreStubs;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class ExpenseSummaryWriter
                    {
                        private readonly DbSet<Claimwick.Spending.ReadModels.ExpenseSummaries.ExpenseSummary> _summaries;

                        public ExpenseSummaryWriter(DbSet<Claimwick.Spending.ReadModels.ExpenseSummaries.ExpenseSummary> summaries)
                        {
                            _summaries = summaries;
                        }

                        internal void Write()
                        {
                            _summaries.Add(new Claimwick.Spending.ReadModels.ExpenseSummaries.ExpenseSummary());
                        }
                    }
                    """),
                ("Claimwick.Spending/ReadModels/ExpenseSummaries/ExpenseSummary.cs", """
                    namespace Claimwick.Spending.ReadModels.ExpenseSummaries;

                    internal sealed class ExpenseSummary
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
