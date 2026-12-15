using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Domain;

/// <summary>Tests for LS1024, aggregate exception names.</summary>
public sealed class DomainExceptionSuffixAnalyzerTests
{
    private const string Stubs = """
        using System;

        namespace Claimwick.Spending.Domain;

        public abstract class DomainException : Exception
        {
            protected DomainException()
            {
            }
        }
        """;

    /// <summary>LS1024 accepts a sealed Domain exception in an Exceptions folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1024 accepts a sealed Domain exception in an Exceptions folder")]
    public Task AcceptsASealedDomainExceptionInExceptions() =>
        Verify.AnalyzerAsync<DomainExceptionSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseUnknownDomainException.cs", """
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class ExpenseUnknownDomainException : DomainException
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1024 reports an exception that lacks the Domain exception suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1024 reports an exception that lacks the Domain exception suffix")]
    public Task ReportsAnExceptionThatLacksTheSuffix() =>
        Verify.AnalyzerAsync<DomainExceptionSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseUnknownException.cs", """
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class {|LS1024:ExpenseUnknownException|} : DomainException
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1024 reports an exception that skips the Domain exception base.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1024 reports an exception that skips the Domain exception base")]
    public Task ReportsAnExceptionThatSkipsTheBase() =>
        Verify.AnalyzerAsync<DomainExceptionSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseUnknownDomainException.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class {|LS1024:ExpenseUnknownDomainException|} : System.Exception
                    {
                        public ExpenseUnknownDomainException()
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1024 reports an exception that lacks the Domain exception suffix outside the Exceptions folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1024 reports an exception that lacks the suffix outside the Exceptions folder")]
    public Task ReportsAnExceptionOutsideTheExceptionsFolder() =>
        Verify.AnalyzerAsync<DomainExceptionSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/ExpenseUnknownException.cs", """
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class {|LS1024:ExpenseUnknownException|} : DomainException
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1024 accepts an abstract Domain exception base.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1024 accepts an abstract Domain exception base")]
    public Task AcceptsAnAbstractDomainExceptionBase() =>
        Verify.AnalyzerAsync<DomainExceptionSuffixAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Exceptions/ExpenseRefusalDomainException.cs", """
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public abstract class ExpenseRefusalDomainException : DomainException
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1024 reports a misnamed exception in a rulebook model.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1024 reports a misnamed exception in a rulebook model")]
    public Task ReportsAMisnamedExceptionInARulebookModel() =>
        Verify.AnalyzerAsync<DomainExceptionSuffixAnalyzer>("""
            using System;

            namespace Claimwick.Travel;

            public abstract class DomainException(string message) : Exception(message);

            public sealed class {|LS1024:TravelRuleFailure|} : DomainException
            {
                public TravelRuleFailure() : base("Broken.") { }
            }
            """, assemblyName: "Claimwick.Travel", path: "src/Rulebooks/Claimwick.Travel/TravelRuleFailure.cs");
}
