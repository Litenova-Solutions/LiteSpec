using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Domain;

/// <summary>Tests for LS1014, construction of aggregate parts outside their Domain folder.</summary>
public sealed class AggregateAccessAnalyzerTests
{
    private const string Stubs = """
        namespace Claimwick.Spending.Domain;

        public abstract class AggregateRoot<TId>;

        public abstract class Entity<TId>;

        public abstract class DomainException : System.Exception
        {
        }

        public interface IStronglyTypedId;

        public interface ITypedId;

        public readonly record struct ExpenseId(System.Guid Value);

        public readonly record struct ExpenseLineId(System.Guid Value);
        """;

    private const string Root = """
        namespace Claimwick.Spending.Domain.Expenses;

        public sealed class Expense : AggregateRoot<ExpenseId>
        {
            public Expense(ExpenseId id)
            {
            }

            public static Expense Submit(ExpenseId id)
            {
                return new Expense(id);
            }
        }
        """;

    private const string RootWithInput = """
        namespace Claimwick.Spending.Domain.Expenses;

        public sealed class Expense : AggregateRoot<ExpenseId>
        {
            public Expense(ExpenseId id)
            {
            }

            public static Expense Submit(ExpenseId id, ExpenseLineInput input)
            {
                return new Expense(id);
            }
        }
        """;

    private const string Line = """
        namespace Claimwick.Spending.Domain.Expenses;

        public sealed class ExpenseLine : Entity<ExpenseLineId>
        {
            public ExpenseLine(ExpenseLineId id)
            {
            }
        }
        """;

    private const string Input = """
        namespace Claimwick.Spending.Domain.Expenses;

        public sealed record ExpenseLineInput(int Quantity);
        """;

    /// <summary>LS1014 reports a handler constructing an entity of an aggregate.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports a handler constructing an entity of an aggregate")]
    public Task ReportsAHandlerConstructingAnEntity() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/ExpenseLine.cs", Line),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal void Handle(ExpenseLineId id)
                        {
                            var line = new {|LS1014:ExpenseLine|}(id);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts a handler constructing a module domain service from Domain/Services, which belongs to no aggregate.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a handler constructing a module domain service")]
    public Task AcceptsAHandlerConstructingAModuleDomainService() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Services/SpendingRounding.cs", """
                    namespace Claimwick.Spending.Domain.Services;

                    internal sealed class SpendingRounding
                    {
                        internal decimal Round(decimal amount) => decimal.Round(amount, 2);
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain.Services;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal decimal Handle(decimal amount) => new SpendingRounding().Round(amount);
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts a handler constructing input records the root takes as a list, in a sub-namespace of the aggregate.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts input records the root takes as a list")]
    public Task AcceptsInputRecordsTheRootTakesAsAList() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        public Expense(ExpenseId id)
                        {
                        }

                        public static Expense Submit(ExpenseId id, System.Collections.Generic.IReadOnlyList<Inputs.ExpenseLineInput> lines)
                        {
                            return new Expense(id);
                        }
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/Inputs/ExpenseLineInput.cs", """
                    namespace Claimwick.Spending.Domain.Expenses.Inputs;

                    public sealed record ExpenseLineInput(int Quantity);
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses.Inputs;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal ExpenseLineInput[] Handle()
                        {
                            return [new ExpenseLineInput(1)];
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports a handler constructing the aggregate root itself.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports a handler constructing the aggregate root itself")]
    public Task ReportsAHandlerConstructingTheRoot() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal void Handle(ExpenseId id)
                        {
                            var expense = new {|LS1014:Expense|}(id);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports a handler constructing an event of an aggregate, while its refusal throw is allowed.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports a handler constructing an aggregate event")]
    public Task ReportsAHandlerConstructingAnEvent() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Events/ExpenseClosedEvent.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class ExpenseClosedEvent
                    {
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseClosedException.cs", """
                    using Claimwick.Spending.Domain;


                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class ExpenseClosedException : DomainException
                    {
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/CloseExpense/CloseExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Application.Expenses.CloseExpense;

                    internal sealed class CloseExpenseCommandHandler
                    {
                        internal void Handle()
                        {
                            var fact = new {|LS1014:ExpenseClosedEvent|}();
                            throw new ExpenseClosedException();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts the root constructing its parts inside its own folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts the root constructing its parts inside its own folder")]
    public Task AcceptsConstructionInsideTheAggregateFolder() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        public Expense(ExpenseId id)
                        {
                        }

                        public static Expense Submit(ExpenseId id, ExpenseLineId lineId)
                        {
                            var line = new ExpenseLine(lineId);
                            return new Expense(id);
                        }
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/ExpenseLine.cs", Line),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts a handler constructing the root's input record.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a handler constructing the root's input record")]
    public Task AcceptsConstructionOfAnInputRecord() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", RootWithInput),
                ("Claimwick.Spending/Domain/Expenses/ExpenseLineInput.cs", Input),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal void Handle()
                        {
                            var input = new ExpenseLineInput(2);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts a handler constructing typed identifiers.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a handler constructing typed identifiers")]
    public Task AcceptsConstructionOfTypedIdentifiers() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/CorrelationKey.cs", """
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class CorrelationKey : IStronglyTypedId
                    {
                        public CorrelationKey(string value)
                        {
                        }
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/CorrelationToken.cs", """
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class CorrelationToken : ITypedId
                    {
                        public CorrelationToken(string value)
                        {
                        }
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal void Handle()
                        {
                            var id = new ExpenseId(System.Guid.NewGuid());
                            var key = new CorrelationKey("submit");
                            var token = new CorrelationToken("submit");
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports construction from the one-modules-project deviation.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports construction from the one-modules-project deviation")]
    public Task ReportsConstructionUnderOneModulesProject() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Modules/Spending/Contracts/Stubs.cs", Stubs),
                ("Claimwick.Modules/Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Modules/Spending/Domain/Expenses/ExpenseLine.cs", Line),
                ("Claimwick.Modules/Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal void Handle(ExpenseLineId id)
                        {
                            var line = new {|LS1014:ExpenseLine|}(id);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS1014 stays silent in a test project.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 stays silent in a test project")]
    public Task StaysSilentInATestProject() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending.Tests/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending.Tests/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending.Tests/Domain/Expenses/ExpenseLine.cs", Line),
                ("Claimwick.Spending.Tests/ExpenseTests.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Tests;

                    internal sealed class ExpenseTests
                    {
                        internal void BuildsALine(ExpenseLineId id)
                        {
                            var line = new ExpenseLine(id);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending.Tests");

    private const string Repository = """
        namespace Claimwick.Spending.Domain.Expenses;

        public sealed record ExpenseTotals(decimal Submitted, decimal Approved);

        public sealed record ExpenseYear(int Year);

        public interface IExpenseRepository
        {
            System.Threading.Tasks.Task<ExpenseTotals> TotalsAsync(ExpenseId id);

            System.Threading.Tasks.Task<System.Collections.Generic.IReadOnlyList<ExpenseTotals>> AllTotalsAsync();

            System.Threading.Tasks.Task<System.Collections.Generic.IReadOnlyList<ExpenseYear>> YearsAsync();
        }
        """;

    /// <summary>LS1014 accepts a repository building the query result its Domain interface returns.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a repository building the result its Domain interface returns")]
    public Task AcceptsARepositoryBuildingTheResultItsInterfaceReturns() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/IExpenseRepository.cs", Repository),
                ("Claimwick.Spending/Infrastructure/Persistence/ExpenseRepository.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Infrastructure.Persistence;

                    internal sealed class ExpenseRepository : IExpenseRepository
                    {
                        public System.Threading.Tasks.Task<ExpenseTotals> TotalsAsync(ExpenseId id)
                        {
                            return System.Threading.Tasks.Task.FromResult(new ExpenseTotals(0m, 0m));
                        }

                        public System.Threading.Tasks.Task<System.Collections.Generic.IReadOnlyList<ExpenseTotals>> AllTotalsAsync()
                        {
                            return System.Threading.Tasks.Task.FromResult<System.Collections.Generic.IReadOnlyList<ExpenseTotals>>(new[] { new ExpenseTotals(1m, 1m) });
                        }

                        public System.Threading.Tasks.Task<System.Collections.Generic.IReadOnlyList<ExpenseYear>> YearsAsync()
                        {
                            return System.Threading.Tasks.Task.FromResult<System.Collections.Generic.IReadOnlyList<ExpenseYear>>(new[] { new ExpenseYear(2026) });
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 still reports a handler building the result a repository interface returns.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports a handler building the result a repository interface returns")]
    public Task ReportsAHandlerBuildingARepositoryResult() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/IExpenseRepository.cs", Repository),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal ExpenseTotals Handle()
                        {
                            return new {|LS1014:ExpenseTotals|}(0m, 0m);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts a repository building the result its interface returns inside a lambda.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a repository building its interface result inside a lambda")]
    public Task AcceptsARepositoryBuildingItsResultInsideALambda() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/IExpenseRepository.cs", Repository),
                ("Claimwick.Spending/Infrastructure/Persistence/ExpenseRepository.cs", """
                    using System.Linq;
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Infrastructure.Persistence;

                    internal sealed class ExpenseRepository : IExpenseRepository
                    {
                        public System.Threading.Tasks.Task<ExpenseTotals> TotalsAsync(ExpenseId id)
                        {
                            var totals = new[] { 1m }.Select(amount => new ExpenseTotals(amount, amount)).First();
                            return System.Threading.Tasks.Task.FromResult(totals);
                        }

                        public System.Threading.Tasks.Task<System.Collections.Generic.IReadOnlyList<ExpenseTotals>> AllTotalsAsync()
                        {
                            return System.Threading.Tasks.Task.FromResult<System.Collections.Generic.IReadOnlyList<ExpenseTotals>>(new[] { new ExpenseTotals(1m, 1m) });
                        }

                        public System.Threading.Tasks.Task<System.Collections.Generic.IReadOnlyList<ExpenseYear>> YearsAsync()
                        {
                            return System.Threading.Tasks.Task.FromResult<System.Collections.Generic.IReadOnlyList<ExpenseYear>>(new[] { new ExpenseYear(2026) });
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts a handler constructing a nested input reached through properties and type arguments.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a nested input reached through properties and type arguments")]
    public Task AcceptsANestedInputReachedThroughPropertiesAndTypeArguments() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        public Expense(ExpenseId id)
                        {
                        }

                        public static Expense Submit(ExpenseId id, ExpenseSubmitInput input)
                        {
                            return new Expense(id);
                        }
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/ExpenseSubmitInput.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed record ExpenseSubmitInput(
                        ExpenseLineInput Line,
                        System.Collections.Generic.IReadOnlyList<ExpenseLineInput> Lines);
                    """),
                ("Claimwick.Spending/Domain/Expenses/ExpenseLineInput.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed record ExpenseLineInput(ExpenseDetailInput Detail);
                    """),
                ("Claimwick.Spending/Domain/Expenses/ExpenseDetailInput.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed record ExpenseDetailInput(int Quantity);
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal void Handle()
                        {
                            var detail = new ExpenseDetailInput(1);
                            var line = new ExpenseLineInput(detail);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports a handler constructing an entity when the root takes a nested input.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports an entity when the root takes a nested input")]
    public Task ReportsAnEntityWhenTheRootTakesANestedInput() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        public Expense(ExpenseId id)
                        {
                        }

                        public static Expense Submit(ExpenseId id, ExpenseSubmitInput input)
                        {
                            return new Expense(id);
                        }
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/ExpenseSubmitInput.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed record ExpenseSubmitInput(ExpenseLineInput Line);
                    """),
                ("Claimwick.Spending/Domain/Expenses/ExpenseLineInput.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed record ExpenseLineInput(ExpenseDetailInput Detail);
                    """),
                ("Claimwick.Spending/Domain/Expenses/ExpenseDetailInput.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed record ExpenseDetailInput(int Quantity);
                    """),
                ("Claimwick.Spending/Domain/Expenses/ExpenseLine.cs", Line),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal void Handle(ExpenseLineId id)
                        {
                            var line = new {|LS1014:ExpenseLine|}(id);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts a cyclic input pair without hanging the reach walk.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a cyclic input pair without hanging")]
    public Task AcceptsACyclicInputPairWithoutHanging() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        public Expense(ExpenseId id)
                        {
                        }

                        public static Expense Submit(ExpenseId id, ExpenseNodeA input)
                        {
                            return new Expense(id);
                        }
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/ExpenseNodeA.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed record ExpenseNodeA(ExpenseNodeB? Next);
                    """),
                ("Claimwick.Spending/Domain/Expenses/ExpenseNodeB.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed record ExpenseNodeB(ExpenseNodeA? Next);
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal void Handle()
                        {
                            var next = new ExpenseNodeB(null);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts a repository throwing its aggregate not-found refusal.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a repository throwing its not-found refusal")]
    public Task AcceptsARepositoryThrowingItsNotFoundRefusal() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseNotFoundException.cs", """
                    using Claimwick.Spending.Domain;


                    namespace Claimwick.Spending.Domain.Expenses.Exceptions;

                    public sealed class ExpenseNotFoundException : DomainException
                    {
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/IExpenseRepository.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public interface IExpenseRepository
                    {
                        System.Threading.Tasks.Task<Expense> GetByIdAsync(ExpenseId id, System.Threading.CancellationToken cancellationToken);
                    }
                    """),
                ("Claimwick.Spending/Infrastructure/Persistence/ExpenseRepository.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Domain.Expenses.Exceptions;

                    namespace Claimwick.Spending.Infrastructure.Persistence;

                    internal sealed class ExpenseRepository : IExpenseRepository
                    {
                        public System.Threading.Tasks.Task<Expense> GetByIdAsync(ExpenseId id, System.Threading.CancellationToken cancellationToken)
                        {
                            throw new ExpenseNotFoundException();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports another Infrastructure class throwing the aggregate refusal.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports another Infrastructure class throwing the refusal")]
    public Task ReportsAnotherInfrastructureClassThrowingTheRefusal() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseNotFoundException.cs", """
                    using Claimwick.Spending.Domain;


                    namespace Claimwick.Spending.Domain.Expenses.Exceptions;

                    public sealed class ExpenseNotFoundException : DomainException
                    {
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/IExpenseRepository.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public interface IExpenseRepository
                    {
                        System.Threading.Tasks.Task<Expense> GetByIdAsync(ExpenseId id, System.Threading.CancellationToken cancellationToken);
                    }
                    """),
                ("Claimwick.Spending/Infrastructure/Persistence/ExpenseReader.cs", """
                    using Claimwick.Spending.Domain.Expenses.Exceptions;

                    namespace Claimwick.Spending.Infrastructure.Persistence;

                    internal sealed class ExpenseReader
                    {
                        internal void Handle()
                        {
                            throw new {|LS1014:ExpenseNotFoundException|}();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts a Domain service throwing the refusal of the aggregate its rule belongs to.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a Domain service throwing an aggregate refusal")]
    public Task AcceptsADomainServiceThrowingAnAggregateRefusal() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseOverLimitException.cs", """
                    using Claimwick.Spending.Domain;


                    namespace Claimwick.Spending.Domain.Expenses.Exceptions;

                    public sealed class ExpenseOverLimitException : DomainException
                    {
                    }
                    """),
                ("Claimwick.Spending/Domain/Services/SpendingLimitService.cs", """
                    using Claimwick.Spending.Domain.Expenses.Exceptions;

                    namespace Claimwick.Spending.Domain.Services;

                    internal sealed class SpendingLimitService
                    {
                        public void RefuseOverLimit(decimal claimed, decimal limit)
                        {
                            if (claimed > limit)
                            {
                                throw new ExpenseOverLimitException();
                            }
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts an Application query handler throwing an aggregate refusal itself.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a query handler throwing an aggregate refusal")]
    public Task AcceptsAQueryHandlerThrowingAnAggregateRefusal() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseOverLimitException.cs", """
                    using Claimwick.Spending.Domain;


                    namespace Claimwick.Spending.Domain.Expenses.Exceptions;

                    public sealed class ExpenseOverLimitException : DomainException
                    {
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/ReadSpendingLimit/ReadSpendingLimitQueryHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses.Exceptions;

                    namespace Claimwick.Spending.Application.Expenses.ReadSpendingLimit;

                    internal sealed class ReadSpendingLimitQueryHandler
                    {
                        internal void Handle(decimal claimed, decimal limit)
                        {
                            if (claimed > limit)
                            {
                                throw new ExpenseOverLimitException();
                            }
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts a command handler throwing an aggregate refusal itself.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a command handler throwing an aggregate refusal")]
    public Task AcceptsACommandHandlerThrowingAnAggregateRefusal() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseOverLimitException.cs", """
                    using Claimwick.Spending.Domain;


                    namespace Claimwick.Spending.Domain.Expenses.Exceptions;

                    public sealed class ExpenseOverLimitException : DomainException
                    {
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses.Exceptions;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal void Handle(decimal claimed, decimal limit)
                        {
                            if (claimed > limit)
                            {
                                throw new ExpenseOverLimitException();
                            }
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts a type implementing a query handler contract throwing an aggregate refusal.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts an implementing query handler throwing an aggregate refusal")]
    public Task AcceptsAnImplementingQueryHandlerThrowingAnAggregateRefusal() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseOverLimitException.cs", """
                    using Claimwick.Spending.Domain;


                    namespace Claimwick.Spending.Domain.Expenses.Exceptions;

                    public sealed class ExpenseOverLimitException : DomainException
                    {
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/ReadSpendingLimit/ReadSpendingLimit.cs", """
                    using Claimwick.Spending.Domain.Expenses.Exceptions;

                    namespace Claimwick.Spending.Application.Expenses.ReadSpendingLimit;

                    public interface IQueryHandler<TQuery, TResult>
                    {
                    }

                    public sealed record ReadSpendingLimitQuery(decimal Claimed);

                    public sealed class ReadSpendingLimitResult
                    {
                    }

                    internal sealed class SpendingLimitReader : IQueryHandler<ReadSpendingLimitQuery, ReadSpendingLimitResult>
                    {
                        internal void Handle(decimal claimed, decimal limit)
                        {
                            if (claimed > limit)
                            {
                                throw new ExpenseOverLimitException();
                            }
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts a handler building a value a Domain service of the module takes as a method input.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a handler building a Domain service input")]
    public Task AcceptsAHandlerBuildingADomainServiceInput() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Values/ClaimedAmount.cs", """
                    namespace Claimwick.Spending.Domain.Expenses.Values;

                    public sealed record ClaimedAmount(decimal Amount);
                    """),
                ("Claimwick.Spending/Domain/Services/SpendingLimitService.cs", """
                    using Claimwick.Spending.Domain.Expenses.Values;

                    namespace Claimwick.Spending.Domain.Services;

                    public sealed class SpendingLimitService
                    {
                        public SpendingLimitService(ClaimedAmount ceiling)
                        {
                        }

                        public bool Exceeds(ClaimedAmount claimed)
                        {
                            return false;
                        }
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/ReadSpendingLimit/ReadSpendingLimitQueryHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses.Values;
                    using Claimwick.Spending.Domain.Services;

                    namespace Claimwick.Spending.Application.Expenses.ReadSpendingLimit;

                    internal sealed class ReadSpendingLimitQueryHandler
                    {
                        internal bool Handle(SpendingLimitService limits, decimal claimed)
                        {
                            return limits.Exceeds(new ClaimedAmount(claimed));
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts a handler building a value that a Domain service in a Services concept folder, with its own namespace, takes as a method input.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a handler building the input of a service in a concept folder")]
    public Task AcceptsAHandlerBuildingAConceptFolderServiceInput() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Values/ClaimedAmount.cs", """
                    namespace Claimwick.Spending.Domain.Expenses.Values;

                    public sealed record ClaimedAmount(decimal Amount);
                    """),
                ("Claimwick.Spending/Domain/Services/Limits/SpendingLimitService.cs", """
                    using Claimwick.Spending.Domain.Expenses.Values;

                    namespace Claimwick.Spending.Domain.Services.Limits;

                    public sealed class SpendingLimitService
                    {
                        public bool Exceeds(ClaimedAmount claimed)
                        {
                            return false;
                        }
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/ReadSpendingLimit/ReadSpendingLimitQueryHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses.Values;
                    using Claimwick.Spending.Domain.Services.Limits;

                    namespace Claimwick.Spending.Application.Expenses.ReadSpendingLimit;

                    internal sealed class ReadSpendingLimitQueryHandler
                    {
                        internal bool Handle(SpendingLimitService limits, decimal claimed)
                        {
                            return limits.Exceeds(new ClaimedAmount(claimed));
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts a handler building an immutable Domain/Values record even without a dummy root overload.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a handler building an immutable Domain/Values record")]
    public Task AcceptsAHandlerBuildingAnImmutableValuesRecord() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Values/ClaimedAmount.cs", """
                    namespace Claimwick.Spending.Domain.Expenses.Values;

                    public sealed record ClaimedAmount(decimal Amount);
                    """),
                ("Claimwick.Spending/Domain/Services/SpendingLimitService.cs", """
                    using Claimwick.Spending.Domain.Expenses.Values;

                    namespace Claimwick.Spending.Domain.Services;

                    public sealed class SpendingLimitService
                    {
                        public SpendingLimitService(ClaimedAmount ceiling)
                        {
                        }

                        public bool Exceeds(decimal claimed)
                        {
                            return false;
                        }
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/ReadSpendingLimit/ReadSpendingLimitQueryHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses.Values;
                    using Claimwick.Spending.Domain.Services;

                    namespace Claimwick.Spending.Application.Expenses.ReadSpendingLimit;

                    internal sealed class ReadSpendingLimitQueryHandler
                    {
                        internal bool Handle(SpendingLimitService limits, decimal claimed)
                        {
                            return limits.Exceeds(new ClaimedAmount(claimed).Amount);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts a Domain service returning a value of an aggregate it computes.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a Domain service returning an aggregate value")]
    public Task AcceptsADomainServiceReturningAnAggregateValue() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Values/ClaimedAmount.cs", """
                    namespace Claimwick.Spending.Domain.Expenses.Values;

                    public sealed record ClaimedAmount(decimal Amount);
                    """),
                ("Claimwick.Spending/Domain/Services/ClaimTotalService.cs", """
                    using Claimwick.Spending.Domain.Expenses.Values;

                    namespace Claimwick.Spending.Domain.Services;

                    public sealed class ClaimTotalService
                    {
                        public ClaimedAmount Total(decimal first, decimal second)
                        {
                            return new ClaimedAmount(first + second);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports a Domain service building an entity of an aggregate, which only the root builds.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports a Domain service building an aggregate entity")]
    public Task ReportsADomainServiceBuildingAnAggregateEntity() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/ExpenseLine.cs", Line),
                ("Claimwick.Spending/Domain/Services/ExpenseLineService.cs", """
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Domain.Services;

                    public sealed class ExpenseLineService
                    {
                        public ExpenseLine Open(ExpenseLineId id)
                        {
                            return new {|LS1014:ExpenseLine|}(id);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    private const string OverLimitRefusal = """
        using Claimwick.Spending.Domain;

        namespace Claimwick.Spending.Domain.Expenses.Exceptions;

        public sealed class ExpenseOverLimitDomainException : DomainException
        {
        }
        """;

    /// <summary>LS1014 accepts an Application command handler throwing a DomainException refusal of the aggregate.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a handler throwing a DomainException refusal")]
    public Task AcceptsAHandlerThrowingADomainException() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseOverLimitDomainException.cs", OverLimitRefusal),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses.Exceptions;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal void Handle(decimal claimed, decimal limit)
                        {
                            if (claimed > limit)
                            {
                                throw new ExpenseOverLimitDomainException();
                            }
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts an Application validator throwing a DomainException refusal of the aggregate.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a validator throwing a DomainException refusal")]
    public Task AcceptsAValidatorThrowingADomainException() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseOverLimitDomainException.cs", OverLimitRefusal),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseValidator.cs", """
                    using Claimwick.Spending.Domain.Expenses.Exceptions;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseValidator
                    {
                        internal void Validate(decimal claimed, decimal limit)
                        {
                            if (claimed > limit)
                            {
                                throw new ExpenseOverLimitDomainException();
                            }
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts an Application context loader throwing a DomainException refusal of the aggregate.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a context loader throwing a DomainException refusal")]
    public Task AcceptsAContextLoaderThrowingADomainException() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseOverLimitDomainException.cs", OverLimitRefusal),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseContextLoader.cs", """
                    using Claimwick.Spending.Domain.Expenses.Exceptions;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseContextLoader
                    {
                        internal void Load(decimal claimed, decimal limit)
                        {
                            if (claimed > limit)
                            {
                                throw new ExpenseOverLimitDomainException();
                            }
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports a mappings class throwing a DomainException refusal of an aggregate.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports a mappings class throwing a DomainException refusal")]
    public Task ReportsAMappingsThrowingADomainException() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseOverLimitDomainException.cs", OverLimitRefusal),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseMappings.cs", """
                    using Claimwick.Spending.Domain.Expenses.Exceptions;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseMappings
                    {
                        internal void Map()
                        {
                            throw new {|LS1014:ExpenseOverLimitDomainException|}();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports another Application class throwing a DomainException refusal of an aggregate.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports another Application class throwing a DomainException refusal")]
    public Task ReportsAnotherApplicationClassThrowingADomainException() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseOverLimitDomainException.cs", OverLimitRefusal),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/OverLimitGuard.cs", """
                    using Claimwick.Spending.Domain.Expenses.Exceptions;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class OverLimitGuard
                    {
                        internal void Guard(decimal claimed, decimal limit)
                        {
                            if (claimed > limit)
                            {
                                throw new {|LS1014:ExpenseOverLimitDomainException|}();
                            }
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports a non-Application handler throwing a DomainException refusal of an aggregate.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports a non-Application handler throwing a DomainException refusal")]
    public Task ReportsANonApplicationHandlerThrowingADomainException() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseOverLimitDomainException.cs", OverLimitRefusal),
                ("Claimwick.Spending/Infrastructure/Persistence/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses.Exceptions;

                    namespace Claimwick.Spending.Infrastructure.Persistence;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal void Handle(decimal claimed, decimal limit)
                        {
                            if (claimed > limit)
                            {
                                throw new {|LS1014:ExpenseOverLimitDomainException|}();
                            }
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports an Application handler throwing an exception that does not derive from DomainException.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports a handler throwing a non-DomainException refusal")]
    public Task ReportsAHandlerThrowingANonDomainExceptionRefusal() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseOverLimitException.cs", """
                    namespace Claimwick.Spending.Domain.Expenses.Exceptions;

                    public sealed class ExpenseOverLimitException : System.Exception
                    {
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses.Exceptions;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal void Handle(decimal claimed, decimal limit)
                        {
                            if (claimed > limit)
                            {
                                throw new {|LS1014:ExpenseOverLimitException|}();
                            }
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports an Application handler throwing a DomainException declared outside the aggregate Exceptions folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports a handler throwing a DomainException outside the Exceptions folder")]
    public Task ReportsAHandlerThrowingADomainExceptionOutsideTheExceptionsFolder() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/ExpenseOverLimitDomainException.cs", """
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class ExpenseOverLimitDomainException : DomainException
                    {
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal void Handle(decimal claimed, decimal limit)
                        {
                            if (claimed > limit)
                            {
                                throw new {|LS1014:ExpenseOverLimitDomainException|}();
                            }
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports a handler constructing an entity the root takes as a method input.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports an entity reached as a root method input")]
    public Task ReportsAnEntityReachedAsARootMethodInput() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        public Expense(ExpenseId id)
                        {
                        }

                        public static Expense Submit(ExpenseId id, ExpenseLine line)
                        {
                            return new Expense(id);
                        }
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/ExpenseLine.cs", Line),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal void Handle(ExpenseLineId id)
                        {
                            var line = new {|LS1014:ExpenseLine|}(id);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports a handler constructing the root the root takes as a method input.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports a root reached as a root method input")]
    public Task ReportsARootReachedAsARootMethodInput() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        public Expense(ExpenseId id)
                        {
                        }

                        public static Expense Submit(ExpenseId id, Expense other)
                        {
                            return new Expense(id);
                        }
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal void Handle(ExpenseId id)
                        {
                            var expense = new {|LS1014:Expense|}(id);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports a repository constructing an entity its interface returns.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports a repository constructing an entity its interface returns")]
    public Task ReportsARepositoryConstructingAnEntityItsInterfaceReturns() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/ExpenseLine.cs", Line),
                ("Claimwick.Spending/Domain/Expenses/IExpenseRepository.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public interface IExpenseRepository
                    {
                        System.Threading.Tasks.Task<ExpenseLine> GetLineAsync(ExpenseLineId id);
                    }
                    """),
                ("Claimwick.Spending/Infrastructure/Persistence/ExpenseRepository.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Infrastructure.Persistence;

                    internal sealed class ExpenseRepository : IExpenseRepository
                    {
                        public System.Threading.Tasks.Task<ExpenseLine> GetLineAsync(ExpenseLineId id)
                        {
                            return System.Threading.Tasks.Task.FromResult(new {|LS1014:ExpenseLine|}(id));
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports a repository constructing the root its interface returns.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports a repository constructing the root its interface returns")]
    public Task ReportsARepositoryConstructingTheRootItsInterfaceReturns() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/IExpenseRepository.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public interface IExpenseRepository
                    {
                        System.Threading.Tasks.Task<Expense> GetByIdAsync(ExpenseId id);
                    }
                    """),
                ("Claimwick.Spending/Infrastructure/Persistence/ExpenseRepository.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Infrastructure.Persistence;

                    internal sealed class ExpenseRepository : IExpenseRepository
                    {
                        public System.Threading.Tasks.Task<Expense> GetByIdAsync(ExpenseId id)
                        {
                            return System.Threading.Tasks.Task.FromResult(new {|LS1014:Expense|}(id));
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports a file under Domain Services Models constructing an aggregate value.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports a Domain Services Models file constructing an aggregate value")]
    public Task ReportsADomainServicesModelsFileConstructingAnAggregateValue() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Values/ClaimedAmount.cs", """
                    namespace Claimwick.Spending.Domain.Expenses.Values;

                    public sealed record ClaimedAmount(decimal Amount);
                    """),
                ("Claimwick.Spending/Domain/Services/Models/ClaimTotalService.cs", """
                    using Claimwick.Spending.Domain.Expenses.Values;

                    namespace Claimwick.Spending.Domain.Services.Models;

                    public sealed class ClaimTotalService
                    {
                        public ClaimedAmount Total(decimal first)
                        {
                            return new {|LS1014:ClaimedAmount|}(first);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    private const string SealedClassValue = """
        namespace Claimwick.Spending.Domain.Expenses.Values;

        public sealed class ClaimedAmount
        {
            public ClaimedAmount(decimal amount)
            {
                Amount = amount;
            }

            public decimal Amount { get; init; }
        }
        """;

    /// <summary>LS1014 accepts a handler building an immutable sealed class value from the aggregate Values folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a handler building an immutable sealed class Domain/Values value")]
    public Task AcceptsAHandlerBuildingAnImmutableSealedClassValue() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Values/ClaimedAmount.cs", SealedClassValue),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses.Values;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal ClaimedAmount Handle(decimal claimed)
                        {
                            return new ClaimedAmount(claimed);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts a parser building an immutable sealed class value held in a readonly field.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a parser building an immutable sealed class Domain/Values value")]
    public Task AcceptsAParserBuildingAnImmutableSealedClassValue() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Values/ClaimedAmount.cs", """
                    namespace Claimwick.Spending.Domain.Expenses.Values;

                    public sealed class ClaimedAmount
                    {
                        private readonly decimal amount;

                        public ClaimedAmount(decimal amount)
                        {
                            this.amount = amount;
                        }

                        public decimal Amount => amount;
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseParser.cs", """
                    using Claimwick.Spending.Domain.Expenses.Values;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseParser
                    {
                        internal ClaimedAmount Parse(decimal claimed)
                        {
                            return new ClaimedAmount(claimed);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts a mappings class building an immutable sealed class value from the aggregate Values folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a mappings class building an immutable sealed class Domain/Values value")]
    public Task AcceptsAMappingsBuildingAnImmutableSealedClassValue() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Values/ClaimedAmount.cs", SealedClassValue),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseMappings.cs", """
                    using Claimwick.Spending.Domain.Expenses.Values;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseMappings
                    {
                        internal ClaimedAmount Map(decimal claimed)
                        {
                            return new ClaimedAmount(claimed);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 accepts a handler building a readonly record struct value from the aggregate Values folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 accepts a handler building a readonly record struct Domain/Values value")]
    public Task AcceptsAHandlerBuildingAReadonlyRecordStructValue() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Values/ClaimedAmount.cs", """
                    namespace Claimwick.Spending.Domain.Expenses.Values;

                    public readonly record struct ClaimedAmount(decimal Amount);
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses.Values;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal ClaimedAmount Handle(decimal claimed)
                        {
                            return new ClaimedAmount(claimed);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports a handler building a mutable sealed class value from the aggregate Values folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports a handler building a mutable sealed class Domain/Values value")]
    public Task ReportsAHandlerBuildingAMutableSealedClassValue() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Values/ClaimedAmount.cs", """
                    namespace Claimwick.Spending.Domain.Expenses.Values;

                    public sealed class ClaimedAmount
                    {
                        public ClaimedAmount(decimal amount)
                        {
                            Amount = amount;
                        }

                        public decimal Amount { get; set; }
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses.Values;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal ClaimedAmount Handle(decimal claimed)
                        {
                            return new {|LS1014:ClaimedAmount|}(claimed);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports a handler building a sealed class value with a mutable field from the aggregate Values folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports a handler building a sealed class Domain/Values value with a mutable field")]
    public Task ReportsAHandlerBuildingASealedClassValueWithAMutableField() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Values/ClaimedAmount.cs", """
                    namespace Claimwick.Spending.Domain.Expenses.Values;

                    public sealed class ClaimedAmount
                    {
                        private decimal amount;

                        public ClaimedAmount(decimal amount)
                        {
                            this.amount = amount;
                        }

                        public decimal Amount => amount;
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses.Values;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal ClaimedAmount Handle(decimal claimed)
                        {
                            return new {|LS1014:ClaimedAmount|}(claimed);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports a handler building a non-sealed class value from the aggregate Values folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports a handler building a non-sealed class Domain/Values value")]
    public Task ReportsAHandlerBuildingANonSealedClassValue() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Values/ClaimedAmount.cs", """
                    namespace Claimwick.Spending.Domain.Expenses.Values;

                    public class ClaimedAmount
                    {
                        public ClaimedAmount(decimal amount)
                        {
                            Amount = amount;
                        }

                        public decimal Amount { get; init; }
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses.Values;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal ClaimedAmount Handle(decimal claimed)
                        {
                            return new {|LS1014:ClaimedAmount|}(claimed);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports a handler building an immutable sealed class outside the aggregate Values folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports a handler building an immutable sealed class outside Domain/Values")]
    public Task ReportsAHandlerBuildingAnImmutableSealedClassOutsideValues() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/ClaimedAmount.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class ClaimedAmount
                    {
                        public ClaimedAmount(decimal amount)
                        {
                            Amount = amount;
                        }

                        public decimal Amount { get; init; }
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal ClaimedAmount Handle(decimal claimed)
                        {
                            return new {|LS1014:ClaimedAmount|}(claimed);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1014 reports an Infrastructure type building an immutable sealed class value from the aggregate Values folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact(DisplayName = "LS1014 reports an Infrastructure type building an immutable sealed class Domain/Values value")]
    public Task ReportsAnInfrastructureTypeBuildingAnImmutableSealedClassValue() =>
        Verify.AnalyzerAsync<AggregateAccessAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Values/ClaimedAmount.cs", SealedClassValue),
                ("Claimwick.Spending/Infrastructure/Persistence/ExpenseReader.cs", """
                    using Claimwick.Spending.Domain.Expenses.Values;

                    namespace Claimwick.Spending.Infrastructure.Persistence;

                    internal sealed class ExpenseReader
                    {
                        internal ClaimedAmount Read(decimal claimed)
                        {
                            return new {|LS1014:ClaimedAmount|}(claimed);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
