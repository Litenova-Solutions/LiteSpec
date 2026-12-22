using System.Text;
using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Domain;

/// <summary>Regression tests for hardened Domain analyzers LS1006, LS1012, LS1023, LS1024, and LS1028.</summary>
public sealed class DomainAnalyzerHardeningTests
{
    /// <summary>LS1006 reports a hand-written module Domain exception in a non-generated Exceptions file.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1006 reports a hand-written module Domain exception in a non-generated file")]
    public Task ReportsHandWrittenModuleDomainException() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>("""
            using System;

            namespace Shop.Expenses;

            public abstract class DomainException(string message) : Exception(message);

            public sealed class {|LS1006:ExpenseLimitDomainException|} : DomainException
            {
                public ExpenseLimitDomainException() : base("The expense limit is exceeded.") { }
            }
            """, path: "Shop.Spending/Domain/Expenses/Exceptions/ExpenseLimitDomainException.cs");

    /// <summary>LS1006 reports a partial Kernel Domain exception in the Kernel Exceptions folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1006 reports a partial Kernel Domain exception")]
    public Task ReportsPartialKernelDomainException() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>("""
            using System;

            namespace Shop.Kernel.Domain.Exceptions;

            public abstract class DomainException(string message) : Exception(message);

            public sealed partial class {|LS1006:ExpenseLimitDomainException|} : DomainException
            {
                public ExpenseLimitDomainException() : base("The expense limit is exceeded.") { }
            }
            """, assemblyName: "Shop.Kernel", path: "Shop.Kernel/Domain/Exceptions/ExpenseLimitDomainException.cs");

    /// <summary>LS1024 reports a DomainException-derived class without the DomainException suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1024 reports a DomainException-derived class without the DomainException suffix")]
    public Task ReportsDomainDerivedClassWithoutSuffix() =>
        Verify.AnalyzerAsync<DomainExceptionSuffixAnalyzer>(
            [
                ("Shop.Spending/Domain/Stubs.cs", """
                    using System;

                    namespace Shop.Spending.Domain;

                    public abstract class DomainException : Exception
                    {
                        protected DomainException()
                        {
                        }
                    }
                    """),
                ("Shop.Spending/Domain/Expenses/Exceptions/BadOrderFailure.cs", """
                    using Shop.Spending.Domain;

                    namespace Shop.Spending.Domain.Expenses;

                    public sealed class {|LS1024:BadOrderFailure|} : DomainException
                    {
                    }
                    """),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS1024 reports a direct Exception subclass without the DomainException suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1024 reports a direct Exception subclass without the DomainException suffix")]
    public Task ReportsDirectExceptionClassWithoutSuffix() =>
        Verify.AnalyzerAsync<DomainExceptionSuffixAnalyzer>("""
            using System;

            namespace Shop.Spending.Domain.Expenses;

            public sealed class {|LS1024:BadOrderFailure|} : Exception
            {
            }
            """, assemblyName: "Shop.Spending", path: "Shop.Spending/Domain/Expenses/Exceptions/BadOrderFailure.cs");

    /// <summary>LS1012 reports a malformed typed identifier in a Contracts assembly.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers</proves>
    [Fact(DisplayName = "LS1012 reports a malformed typed identifier in a Contracts assembly")]
    public Task ReportsMalformedIdentifierInContractsAssembly() =>
        Verify.AnalyzerAsync<TypedIdentifierAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public readonly record struct {|LS1012:OrderId|}(Guid Value);
            """, assemblyName: "Shop.Spending.Contracts", path: "Shop.Spending.Contracts/Orders/OrderId.cs");

    /// <summary>LS1012 accepts a well-formed typed identifier in a Contracts assembly.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers</proves>
    [Fact(DisplayName = "LS1012 accepts a well-formed typed identifier in a Contracts assembly")]
    public Task AcceptsWellFormedIdentifierInContractsAssembly() =>
        Verify.AnalyzerAsync<TypedIdentifierAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public interface ITypedId
            {
                Guid Value { get; }
            }

            public readonly record struct OrderId : ITypedId, IParsable<OrderId>
            {
                private OrderId(Guid value)
                {
                    Value = value;
                }

                public Guid Value { get; }

                public static OrderId From(Guid value)
                {
                    if (value == Guid.Empty)
                    {
                        throw new ArgumentException("The order identifier is empty.", nameof(value));
                    }

                    return new OrderId(value);
                }

                public static OrderId Parse(string value, IFormatProvider? provider) => From(Guid.Parse(value));

                public static bool TryParse(string? value, IFormatProvider? provider, out OrderId result)
                {
                    if (Guid.TryParse(value, out var parsed) && parsed != Guid.Empty)
                    {
                        result = new OrderId(parsed);
                        return true;
                    }

                    result = default;
                    return false;
                }
            }
            """, assemblyName: "Shop.Spending.Contracts", path: "Shop.Spending.Contracts/Orders/OrderId.cs");

    /// <summary>LS1023 reports a DomainService class placed in Domain outside Domain Services.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS1023 reports a DomainService class in Domain outside Domain Services")]
    public Task ReportsDomainServiceInDomainOutsideServices() =>
        Verify.AnalyzerAsync<DomainServiceAnalyzer>("""
            namespace Shop.Spending.Domain.Expenses;

            public sealed class {|LS1023:ExpenseMatchingDomainService|}
            {
            }
            """, assemblyName: "Shop.Spending", path: "Shop.Spending/Domain/Expenses/ExpenseMatchingDomainService.cs");

    /// <summary>LS1023 reports a Domain service injecting four constructor parameters of one dependency type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS1023 reports a Domain service injecting four parameters of one dependency type")]
    public Task ReportsDomainServiceWithFourParametersOfOneType() =>
        Verify.AnalyzerAsync<DomainServiceAnalyzer>("""
            namespace Shop.Spending.Domain.Services;

            public interface IExpenseAnswers
            {
            }

            public sealed class {|LS1023:ExpenseMatchingDomainService|}
            {
                public ExpenseMatchingDomainService(IExpenseAnswers first, IExpenseAnswers second, IExpenseAnswers third, IExpenseAnswers fourth)
                {
                }
            }
            """, assemblyName: "Shop.Spending", path: "Shop.Spending/Domain/Services/ExpenseMatchingDomainService.cs");

    /// <summary>LS1028 reports an aggregate root past the method budget when an internal method is counted.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 reports an aggregate past the budget with an internal method")]
    public Task ReportsAggregatePastBudgetWithInternalMethod() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            AggregateSource(publicMethods: 25, internalMethods: 1, markType: true),
            path: "Shop.Spending/Domain/Expenses/Expense.cs");

    /// <summary>LS1028 accepts an aggregate root at the method budget with an internal method counted.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 accepts an aggregate at the budget with an internal method")]
    public Task AcceptsAggregateAtBudgetWithInternalMethod() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            AggregateSource(publicMethods: 24, internalMethods: 1, markType: false),
            path: "Shop.Spending/Domain/Expenses/Expense.cs");

    /// <summary>Builds one aggregate root source with the given public and internal method counts.</summary>
    /// <param name="publicMethods">The count of public methods on the root.</param>
    /// <param name="internalMethods">The count of internal methods on the root.</param>
    /// <param name="markType">Whether the class name carries the LS1028 span mark.</param>
    /// <returns>The source text.</returns>
    private static string AggregateSource(int publicMethods, int internalMethods, bool markType)
    {
        var source = new StringBuilder();
        source.AppendLine("using System;");
        source.AppendLine();
        source.AppendLine("namespace Shop.Spending.Domain.Expenses;");
        source.AppendLine();
        source.AppendLine("public abstract class AggregateRoot<TId>");
        source.AppendLine("{");
        source.AppendLine("    protected AggregateRoot(TId id) { Id = id; }");
        source.AppendLine("    public TId Id { get; }");
        source.AppendLine("}");
        source.AppendLine();
        source.AppendLine("public readonly record struct ExpenseId(Guid Value);");
        source.AppendLine();
        source.AppendLine("public sealed partial class " + (markType ? "{|LS1028:Expense|}" : "Expense") + " : AggregateRoot<ExpenseId>");
        source.AppendLine("{");
        source.AppendLine("    private Expense(ExpenseId id) : base(id) { }");
        for (var index = 1; index <= publicMethods; index++)
        {
            source.AppendLine("    public void Act" + index.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + "() { }");
        }

        for (var index = 1; index <= internalMethods; index++)
        {
            source.AppendLine("    internal void ActInternal" + index.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + "() { }");
        }

        source.AppendLine("}");
        return source.ToString();
    }
}
