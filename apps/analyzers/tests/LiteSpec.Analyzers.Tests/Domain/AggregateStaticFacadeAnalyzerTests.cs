using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Domain;

/// <summary>Tests for LS1021, static pass-through methods on an aggregate root.</summary>
public sealed class AggregateStaticFacadeAnalyzerTests
{
    private const string Stubs = """
        namespace Claimwick.Spending.Domain;

        public abstract class AggregateRoot<TId>;

        public abstract class DomainException(string message) : System.Exception(message);

        public readonly record struct ExpenseId(System.Guid Value);
        """;

    private const string OverLimitException = """
        using Claimwick.Spending.Domain;

        namespace Claimwick.Spending.Domain.Expenses.Exceptions;

        public sealed class ExpenseOverLimitException() : DomainException("The expense is over the limit.");
        """;

    private const string ReceiptMatching = """
        namespace Claimwick.Spending.Domain.Services;

        public sealed class ReceiptMatching
        {
            public bool Matches(decimal claimed, decimal receipt) => claimed == receipt;
        }
        """;

    /// <summary>LS1021 reports a static method returning a Domain exception.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1021 reports a static method returning a Domain exception")]
    public Task ReportsAStaticMethodReturningADomainException() =>
        Verify.AnalyzerAsync<AggregateStaticFacadeAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseOverLimitException.cs", OverLimitException),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses.Exceptions;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        private Expense(ExpenseId id)
                        {
                        }

                        public static ExpenseOverLimitException {|LS1021:CheckOverLimit|}(decimal amount)
                        {
                            return new ExpenseOverLimitException();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1021 reports a void static method throwing a Domain exception.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1021 reports a void static method throwing a Domain exception")]
    public Task ReportsAVoidStaticMethodThrowingADomainException() =>
        Verify.AnalyzerAsync<AggregateStaticFacadeAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseOverLimitException.cs", OverLimitException),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses.Exceptions;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        private Expense(ExpenseId id)
                        {
                        }

                        public static void {|LS1021:RejectOverLimit|}(decimal amount)
                        {
                            if (amount > 1000m)
                            {
                                throw new ExpenseOverLimitException();
                            }
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1021 reports a static method creating a Domain service.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1021 reports a static method creating a Domain service")]
    public Task ReportsAStaticMethodCreatingADomainService() =>
        Verify.AnalyzerAsync<AggregateStaticFacadeAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Services/ReceiptMatching.cs", ReceiptMatching),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Services;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        private Expense(ExpenseId id)
                        {
                        }

                        public static bool {|LS1021:MatchesReceipt|}(decimal claimed, decimal receipt)
                        {
                            return new ReceiptMatching().Matches(claimed, receipt);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1021 reports a static method calling a Domain service.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1021 reports a static method calling a Domain service")]
    public Task ReportsAStaticMethodCallingADomainService() =>
        Verify.AnalyzerAsync<AggregateStaticFacadeAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Services/ReceiptMatching.cs", ReceiptMatching),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Services;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        private Expense(ExpenseId id)
                        {
                        }

                        public static bool {|LS1021:MatchesReceipt|}(ReceiptMatching matching, decimal claimed, decimal receipt) =>
                            matching.Matches(claimed, receipt);
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1021 accepts a factory returning the aggregate root.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1021 accepts a factory returning the aggregate root")]
    public Task AcceptsAFactoryReturningTheAggregateRoot() =>
        Verify.AnalyzerAsync<AggregateStaticFacadeAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        private Expense(ExpenseId id)
                        {
                        }

                        public static Expense Submit(ExpenseId id)
                        {
                            return new Expense(id);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1021 accepts a factory returning the root even when it throws.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1021 accepts a factory returning the root even when it throws")]
    public Task AcceptsAFactoryReturningTheRootEvenWhenItThrows() =>
        Verify.AnalyzerAsync<AggregateStaticFacadeAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseOverLimitException.cs", OverLimitException),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Expenses.Exceptions;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        private Expense(ExpenseId id)
                        {
                        }

                        public static Expense Submit(ExpenseId id, decimal amount)
                        {
                            if (amount <= 0m)
                            {
                                throw new ExpenseOverLimitException();
                            }

                            return new Expense(id);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1021 accepts a non-public static method delegating to a Domain service.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1021 accepts a non-public static method")]
    public Task AcceptsANonPublicStaticMethod() =>
        Verify.AnalyzerAsync<AggregateStaticFacadeAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Services/ReceiptMatching.cs", ReceiptMatching),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Services;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        private Expense(ExpenseId id)
                        {
                        }

                        internal static bool MatchesReceipt(decimal claimed, decimal receipt)
                        {
                            return new ReceiptMatching().Matches(claimed, receipt);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1021 accepts an instance method delegating to a Domain service.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1021 accepts an instance method")]
    public Task AcceptsAnInstanceMethod() =>
        Verify.AnalyzerAsync<AggregateStaticFacadeAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Services/ReceiptMatching.cs", ReceiptMatching),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Services;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        private Expense(ExpenseId id)
                        {
                        }

                        public bool MatchesReceipt(decimal claimed, decimal receipt)
                        {
                            return new ReceiptMatching().Matches(claimed, receipt);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1021 accepts a static method returning a plain value.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1021 accepts a static method returning a plain value")]
    public Task AcceptsAStaticMethodReturningAPlainValue() =>
        Verify.AnalyzerAsync<AggregateStaticFacadeAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        private Expense(ExpenseId id)
                        {
                        }

                        public static decimal Total(decimal first, decimal second) => first + second;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1021 accepts a void static method throwing a plain exception.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1021 accepts a void static method throwing a plain exception")]
    public Task AcceptsAVoidStaticMethodThrowingAPlainException() =>
        Verify.AnalyzerAsync<AggregateStaticFacadeAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using System;
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        private Expense(ExpenseId id)
                        {
                        }

                        public static void RejectNegative(decimal amount)
                        {
                            if (amount < 0m)
                            {
                                throw new ArgumentOutOfRangeException(nameof(amount));
                            }
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1021 accepts a static method on a type that is not a root.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1021 accepts a static method on a type that is not a root")]
    public Task AcceptsAStaticMethodOnATypeThatIsNotARoot() =>
        Verify.AnalyzerAsync<AggregateStaticFacadeAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Services/ReceiptMatching.cs", ReceiptMatching),
                ("Claimwick.Spending/Domain/Expenses/ExpenseChecks.cs", """
                    using Claimwick.Spending.Domain.Services;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class ExpenseChecks
                    {
                        public static bool MatchesReceipt(decimal claimed, decimal receipt)
                        {
                            return new ReceiptMatching().Matches(claimed, receipt);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1021 stays quiet outside Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1021 stays quiet outside Domain")]
    public Task StaysQuietOutsideDomain() =>
        Verify.AnalyzerAsync<AggregateStaticFacadeAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Services/ReceiptMatching.cs", ReceiptMatching),
                ("Claimwick.Spending/Application/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;
                    using Claimwick.Spending.Domain.Services;

                    namespace Claimwick.Spending.Application.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        private Expense(ExpenseId id)
                        {
                        }

                        public static bool MatchesReceipt(decimal claimed, decimal receipt)
                        {
                            return new ReceiptMatching().Matches(claimed, receipt);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
