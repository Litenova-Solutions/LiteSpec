using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Domain;

/// <summary>Tests for LS1022, the aggregate root prefix.</summary>
public sealed class AggregateRootPrefixAnalyzerTests
{
    private const string Stubs = """
        namespace Claimwick.Spending.Domain;

        public abstract class AggregateRoot<TId>
        {
        }

        public abstract class Entity<TId>
        {
        }

        public interface IDomainEvent
        {
        }

        public readonly record struct ExpenseId(System.Guid Value);

        public readonly record struct ExpenseLineId(System.Guid Value);
        """;

    private const string Root = """
        namespace Claimwick.Spending.Domain.Expenses;

        public sealed class Expense : AggregateRoot<ExpenseId>
        {
        }
        """;

    /// <summary>LS1022 accepts every aggregate type starting with its root name.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-architecture#organize-code-by-module-aggregate-and-use-case</proves>
    [Fact(DisplayName = "LS1022 accepts every aggregate type starting with its root name")]
    public Task AcceptsTypesStartingWithTheRootName() =>
        Verify.AnalyzerAsync<AggregateRootPrefixAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/ExpenseLine.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class ExpenseLine : Entity<ExpenseLineId>
                    {
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/ExpenseMoney.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed record ExpenseMoney(decimal Amount);
                    """),
                ("Claimwick.Spending/Domain/Expenses/IExpenseRepository.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public interface IExpenseRepository
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1022 reports a type that lacks the aggregate root prefix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-architecture#organize-code-by-module-aggregate-and-use-case</proves>
    [Fact(DisplayName = "LS1022 reports a type that lacks the aggregate root prefix")]
    public Task ReportsATypeThatLacksThePrefix() =>
        Verify.AnalyzerAsync<AggregateRootPrefixAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/Pricing.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class {|LS1022:Pricing|}
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1022 reports an interface that lacks the repository prefix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-architecture#organize-code-by-module-aggregate-and-use-case</proves>
    [Fact(DisplayName = "LS1022 reports an interface that lacks the repository prefix")]
    public Task ReportsAnInterfaceThatLacksThePrefix() =>
        Verify.AnalyzerAsync<AggregateRootPrefixAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/IStore.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public interface {|LS1022:IStore|}
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1022 ignores a type declared directly under Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-architecture#organize-code-by-module-aggregate-and-use-case</proves>
    [Fact(DisplayName = "LS1022 ignores a type declared directly under Domain")]
    public Task IgnoresATypeDirectlyUnderDomain() =>
        Verify.AnalyzerAsync<AggregateRootPrefixAnalyzer>(
            """
            namespace Claimwick.Spending.Domain;

            public sealed class Pricing
            {
            }
            """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Domain/Source.cs");

    /// <summary>LS1022 ignores nested payload records inside a Domain event.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-architecture#organize-code-by-module-aggregate-and-use-case</proves>
    [Fact(DisplayName = "LS1022 ignores nested payload records inside a Domain event")]
    public Task IgnoresNestedPayloadRecordsInsideAnEvent() =>
        Verify.AnalyzerAsync<AggregateRootPrefixAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Root),
                ("Claimwick.Spending/Domain/Expenses/ExpenseSubmittedDomainEvent.cs", """
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed record ExpenseSubmittedDomainEvent(ExpenseId ExpenseId) : IDomainEvent
                    {
                        public sealed record LineKept(ExpenseLineId LineId);

                        public sealed record LineFact(int Quantity);
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1022 ignores an aggregate folder with no root to name the prefix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-architecture#organize-code-by-module-aggregate-and-use-case</proves>
    [Fact(DisplayName = "LS1022 ignores an aggregate folder with no root to name the prefix")]
    public Task IgnoresAnAggregateFolderWithNoRoot() =>
        Verify.AnalyzerAsync<AggregateRootPrefixAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Pricing.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Pricing
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
