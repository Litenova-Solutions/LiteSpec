using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Domain;

/// <summary>Tests for LS1020, instantiation of a stateless helper class.</summary>
public sealed class StatelessHelperInstantiationAnalyzerTests
{
    private const string Stubs = """
        namespace Claimwick.Spending.Domain;

        public abstract class AggregateRoot<TId>;

        public abstract class Entity<TId>;

        public abstract class DomainException(string message) : System.Exception(message);

        public interface IProjection;

        public interface IStatefulProjection;

        public readonly record struct ExpenseId(System.Guid Value);
        """;

    private const string ReceiptMatching = """
        namespace Claimwick.Spending.Domain.Services;

        public sealed class ReceiptMatching
        {
            public bool Matches(decimal claimed, decimal receipt) => claimed == receipt;
        }
        """;

    /// <summary>LS1020 reports a stateless helper created in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1020 reports a stateless helper created in Domain")]
    public Task ReportsAStatelessHelperCreatedInDomain() =>
        Verify.AnalyzerAsync<StatelessHelperInstantiationAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Services/ReceiptMatching.cs", ReceiptMatching),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Services;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        public bool Matches(decimal claimed, decimal receipt)
                        {
                            return new {|LS1020:ReceiptMatching|}().Matches(claimed, receipt);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1020 reports a stateless helper created in Application.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1020 reports a stateless helper created in Application")]
    public Task ReportsAStatelessHelperCreatedInApplication() =>
        Verify.AnalyzerAsync<StatelessHelperInstantiationAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Services/ReceiptMatching.cs", ReceiptMatching),
                ("Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Domain.Services;

                    namespace Claimwick.Spending.Application.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        public bool Handle(decimal claimed, decimal receipt)
                        {
                            return new {|LS1020:ReceiptMatching|}().Matches(claimed, receipt);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1020 reports a class with only a computed property beside its methods.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1020 reports a class with only a computed property")]
    public Task ReportsAClassWithOnlyAComputedProperty() =>
        Verify.AnalyzerAsync<StatelessHelperInstantiationAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/ReceiptLabels.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class ReceiptLabels
                    {
                        public string Label => "receipt";

                        public string Describe() => Label;
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        public string Describe()
                        {
                            return new {|LS1020:ReceiptLabels|}().Describe();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1020 accepts a helper carrying an instance field.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1020 accepts a helper carrying an instance field")]
    public Task AcceptsAHelperCarryingAnInstanceField() =>
        Verify.AnalyzerAsync<StatelessHelperInstantiationAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Services/ReceiptTotals.cs", """
                    namespace Claimwick.Spending.Domain.Services;

                    public sealed class ReceiptTotals
                    {
                        private decimal _rate;

                        public ReceiptTotals()
                        {
                            _rate = 1.0m;
                        }

                        public decimal Apply(decimal amount) => amount * _rate;
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Services;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        public decimal Apply(decimal amount)
                        {
                            return new ReceiptTotals().Apply(amount);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1020 accepts a helper carrying an instance auto-property.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1020 accepts a helper carrying an instance auto-property")]
    public Task AcceptsAHelperCarryingAnInstanceAutoProperty() =>
        Verify.AnalyzerAsync<StatelessHelperInstantiationAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Services/ReceiptTotals.cs", """
                    namespace Claimwick.Spending.Domain.Services;

                    public sealed class ReceiptTotals
                    {
                        public ReceiptTotals()
                        {
                            Total = 0m;
                        }

                        public decimal Total { get; }

                        public decimal Add(decimal amount) => Total + amount;
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Services;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        public decimal Add(decimal amount)
                        {
                            return new ReceiptTotals().Add(amount);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1020 accepts a helper with no parameterless constructor.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1020 accepts a helper with no parameterless constructor")]
    public Task AcceptsAHelperWithNoParameterlessConstructor() =>
        Verify.AnalyzerAsync<StatelessHelperInstantiationAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Services/ReceiptTotals.cs", """
                    namespace Claimwick.Spending.Domain.Services;

                    public sealed class ReceiptTotals
                    {
                        public ReceiptTotals(decimal rate)
                        {
                        }

                        public string Label => "receipt";

                        public string Describe() => Label;
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Services;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        public string Describe(decimal rate)
                        {
                            return new ReceiptTotals(rate).Describe();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1020 accepts a record with no instance state.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1020 accepts a record with no instance state")]
    public Task AcceptsARecordWithNoInstanceState() =>
        Verify.AnalyzerAsync<StatelessHelperInstantiationAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/ReceiptEmpty.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed record ReceiptEmpty;
                    """),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        public ReceiptEmpty Empty()
                        {
                            return new ReceiptEmpty();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1020 accepts a Domain exception.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1020 accepts a Domain exception")]
    public Task AcceptsADomainException() =>
        Verify.AnalyzerAsync<StatelessHelperInstantiationAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseOverLimitException.cs", """
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Domain.Expenses.Exceptions;

                    public sealed class ExpenseOverLimitException() : DomainException("The expense is over the limit.");
                    """),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses.Exceptions;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        public void Reject(bool over)
                        {
                            if (over)
                            {
                                throw new ExpenseOverLimitException();
                            }
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1020 accepts an attribute.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1020 accepts an attribute")]
    public Task AcceptsAnAttribute() =>
        Verify.AnalyzerAsync<StatelessHelperInstantiationAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/ExpenseCategoryAttribute.cs", """
                    using System;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class ExpenseCategoryAttribute : Attribute
                    {
                        public string Describe() => "category";
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        public string Describe()
                        {
                            return new ExpenseCategoryAttribute().Describe();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1020 accepts an aggregate root with no instance state.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1020 accepts an aggregate root with no instance state")]
    public Task AcceptsAnAggregateRootWithNoInstanceState() =>
        Verify.AnalyzerAsync<StatelessHelperInstantiationAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        public bool IsEmpty() => true;
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/ExpenseChecks.cs", """
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class ExpenseChecks
                    {
                        public bool IsEmpty()
                        {
                            return new Expense().IsEmpty();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1020 accepts a child entity with no instance state.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1020 accepts a child entity with no instance state")]
    public Task AcceptsAChildEntityWithNoInstanceState() =>
        Verify.AnalyzerAsync<StatelessHelperInstantiationAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/ExpenseLine.cs", """
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class ExpenseLine : Entity<ExpenseId>
                    {
                        public bool IsEmpty() => true;
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        public bool IsEmpty()
                        {
                            return new ExpenseLine().IsEmpty();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1020 accepts a stateless projection.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1020 accepts a stateless projection")]
    public Task AcceptsAStatelessProjection() =>
        Verify.AnalyzerAsync<StatelessHelperInstantiationAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/ExpenseListProjection.cs", """
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class ExpenseListProjection : IProjection
                    {
                        public bool IsEmpty() => true;
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        public bool IsEmpty()
                        {
                            return new ExpenseListProjection().IsEmpty();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1020 accepts a stateless stateful projection.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1020 accepts a stateless stateful projection")]
    public Task AcceptsAStatelessStatefulProjection() =>
        Verify.AnalyzerAsync<StatelessHelperInstantiationAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/ExpenseTotalsProjection.cs", """
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class ExpenseTotalsProjection : IStatefulProjection
                    {
                        public bool IsEmpty() => true;
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        public bool IsEmpty()
                        {
                            return new ExpenseTotalsProjection().IsEmpty();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1020 stays quiet outside Domain and Application.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1020 stays quiet outside Domain and Application")]
    public Task StaysQuietOutsideDomainAndApplication() =>
        Verify.AnalyzerAsync<StatelessHelperInstantiationAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Services/ReceiptMatching.cs", ReceiptMatching),
                ("Claimwick.Spending/Infrastructure/Receipts/ReceiptReader.cs", """
                    using Claimwick.Spending.Domain.Services;

                    namespace Claimwick.Spending.Infrastructure.Receipts;

                    internal sealed class ReceiptReader
                    {
                        public bool Handle(decimal claimed, decimal receipt)
                        {
                            return new ReceiptMatching().Matches(claimed, receipt);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1020 stays quiet on a collection created in Domain, because a referenced type's private state is not visible and its state cannot be judged.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1020 stays quiet on a collection created in Domain")]
    public Task StaysQuietOnACollectionCreatedInDomain() =>
        Verify.AnalyzerAsync<StatelessHelperInstantiationAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using System.Collections.Generic;
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        public int Count(IEnumerable<string> receipts)
                        {
                            var kept = new List<string>(receipts);
                            var byName = new Dictionary<string, int>();
                            foreach (var receipt in kept)
                            {
                                byName[receipt] = receipt.Length;
                            }

                            return byName.Count;
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1020 exempts an empty CommandResult data carrier and a generated carrier, while a real stateless helper still reports.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1020 exempts an empty CommandResult and a generated carrier while reporting a stateless helper")]
    public Task ExemptsEmptyCommandResultAndGeneratedCarrierWhileReportingAStatelessHelper() =>
        Verify.AnalyzerAsync<StatelessHelperInstantiationAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Services/ReceiptMatching.cs", ReceiptMatching),
                ("Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandResult.cs", """
                    namespace Claimwick.Spending.Application.SubmitExpense;

                    public sealed class SubmitExpenseCommandResult
                    {
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/ReceiptSummaryData.generated.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class ReceiptSummaryData
                    {
                    }
                    """),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Application.SubmitExpense;
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Domain.Services;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        public SubmitExpenseCommandResult SubmitResult()
                        {
                            return new SubmitExpenseCommandResult();
                        }

                        public ReceiptSummaryData Summary()
                        {
                            return new ReceiptSummaryData();
                        }

                        public bool Matches(decimal claimed, decimal receipt)
                        {
                            return new {|LS1020:ReceiptMatching|}().Matches(claimed, receipt);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
