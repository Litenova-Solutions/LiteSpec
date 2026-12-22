using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Domain;

/// <summary>Tests for LS1023, Domain service names and placement.</summary>
public sealed class DomainServiceAnalyzerTests
{
    /// <summary>LS1023 accepts a Domain service class in Domain Services.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS1023 accepts a Domain service class in Domain Services")]
    public Task AcceptsADomainServiceInServices() =>
        Verify.AnalyzerAsync<DomainServiceAnalyzer>(
            """
            namespace Claimwick.Spending.Domain.Services;

            public sealed class CounterpartyMatchingDomainService
            {
            }
            """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Domain/Services/CounterpartyMatchingDomainService.cs");

    /// <summary>LS1023 reports a class in Domain Services that lacks the suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS1023 reports a class in Domain Services that lacks the suffix")]
    public Task ReportsAClassInServicesThatLacksTheSuffix() =>
        Verify.AnalyzerAsync<DomainServiceAnalyzer>(
            """
            namespace Claimwick.Spending.Domain.Services;

            public sealed class {|LS1023:SpendingRounding|}
            {
            }
            """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Domain/Services/SpendingRounding.cs");

    /// <summary>LS1023 reports a Domain service class outside Domain Services.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS1023 reports a Domain service class outside Domain Services")]
    public Task ReportsADomainServiceOutsideServices() =>
        Verify.AnalyzerAsync<DomainServiceAnalyzer>(
            """
            namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

            internal sealed class {|LS1023:CounterpartyMatchingDomainService|}
            {
            }
            """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Expenses/SubmitExpense/CounterpartyMatchingDomainService.cs");

    /// <summary>LS1023 reports a record in a Domain Services Models folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS1023 reports a record in a Domain Services Models folder")]
    public Task ReportsARecordInDomainServicesModels() =>
        Verify.AnalyzerAsync<DomainServiceAnalyzer>(
            """
            namespace Claimwick.Spending.Domain.Services.Pricing;

            public sealed record {|LS1023:PricingInput|}(decimal Rate);
            """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Domain/Services/Pricing/Models/PricingInput.cs");

    /// <summary>LS1023 accepts an ordinary class outside Domain Services.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS1023 accepts an ordinary class outside Domain Services")]
    public Task AcceptsAnOrdinaryClassOutsideServices() =>
        Verify.AnalyzerAsync<DomainServiceAnalyzer>(
            """
            namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

            internal sealed class SubmitExpenseCommandHandler
            {
            }
            """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS1023 ignores an interface in Domain Services.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS1023 ignores an interface in Domain Services")]
    public Task IgnoresAnInterfaceInServices() =>
        Verify.AnalyzerAsync<DomainServiceAnalyzer>(
            """
            namespace Claimwick.Spending.Domain.Services;

            public interface IPricingRules
            {
            }
            """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Domain/Services/IPricingRules.cs");

    /// <summary>LS1023 reports a Domain service class that is not sealed.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS1023 reports a Domain service class that is not sealed")]
    public Task ReportsAnUnsealedDomainService() =>
        Verify.AnalyzerAsync<DomainServiceAnalyzer>(
            """
            namespace Claimwick.Spending.Domain.Services;

            public class {|LS1023:CounterpartyMatchingDomainService|}
            {
            }
            """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Domain/Services/CounterpartyMatchingDomainService.cs");

    /// <summary>LS1023 reports a Domain service class with a mutable instance field.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS1023 reports a Domain service class with a mutable instance field")]
    public Task ReportsADomainServiceWithAMutableField() =>
        Verify.AnalyzerAsync<DomainServiceAnalyzer>(
            """
            namespace Claimwick.Spending.Domain.Services;

            public sealed class {|LS1023:CounterpartyMatchingDomainService|}
            {
                private int _matches;
            }
            """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Domain/Services/CounterpartyMatchingDomainService.cs");

    /// <summary>LS1023 reports a Domain service class with a mutable auto-property.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS1023 reports a Domain service class with a mutable property")]
    public Task ReportsADomainServiceWithAMutableProperty() =>
        Verify.AnalyzerAsync<DomainServiceAnalyzer>(
            """
            namespace Claimwick.Spending.Domain.Services;

            public sealed class {|LS1023:CounterpartyMatchingDomainService|}
            {
                public string Label { get; set; } = "";
            }
            """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Domain/Services/CounterpartyMatchingDomainService.cs");

    /// <summary>LS1023 accepts a Domain service class with a readonly injected Domain dependency and an init-only property.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS1023 accepts a Domain service class with a Domain dependency")]
    public Task AcceptsADomainServiceWithADomainDependency() =>
        Verify.AnalyzerAsync<DomainServiceAnalyzer>(
            """
            namespace Claimwick.Spending.Domain.Services;

            public interface ICounterpartyAnswers
            {
            }

            public sealed class CounterpartyMatchingDomainService
            {
                public CounterpartyMatchingDomainService(ICounterpartyAnswers answers)
                {
                    Answers = answers;
                }

                public ICounterpartyAnswers Answers { get; }

                public string Label { get; init; } = "";
            }
            """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Domain/Services/CounterpartyMatchingDomainService.cs");

    /// <summary>LS1023 reports a Domain service class injecting an outer-layer dependency.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS1023 reports a Domain service class injecting an outer-layer dependency")]
    public Task ReportsADomainServiceInjectingAnOuterLayerDependency() =>
        Verify.AnalyzerAsync<DomainServiceAnalyzer>(
            [
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/ICounterpartyLookup.cs", """
                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    public interface ICounterpartyLookup
                    {
                    }
                    """),
                ("Claimwick.Spending/Domain/Services/CounterpartyMatchingDomainService.cs", """
                    using Claimwick.Spending.Application.Expenses.SubmitExpense;

                    namespace Claimwick.Spending.Domain.Services;

                    public sealed class {|LS1023:CounterpartyMatchingDomainService|}
                    {
                        public CounterpartyMatchingDomainService(ICounterpartyLookup lookup)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1023 reports a Domain service class injecting a repository dependency.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS1023 reports a Domain service class injecting a repository dependency")]
    public Task ReportsADomainServiceInjectingARepository() =>
        Verify.AnalyzerAsync<DomainServiceAnalyzer>(
            """
            namespace Claimwick.Spending.Domain.Services;

            public interface IExpenseRepository
            {
            }

            public sealed class {|LS1023:CounterpartyMatchingDomainService|}
            {
                public CounterpartyMatchingDomainService(IExpenseRepository repository)
                {
                }
            }
            """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Domain/Services/CounterpartyMatchingDomainService.cs");

    /// <summary>LS1023 reports a Domain service class injecting a port dependency.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS1023 reports a Domain service class injecting a port dependency")]
    public Task ReportsADomainServiceInjectingAPort() =>
        Verify.AnalyzerAsync<DomainServiceAnalyzer>(
            [
                ("Claimwick.Spending/Ports/ICounterpartyLookup.cs", """
                    namespace Claimwick.Spending.Ports;

                    public interface ICounterpartyLookup
                    {
                    }
                    """),
                ("Claimwick.Spending/Domain/Services/CounterpartyMatchingDomainService.cs", """
                    using Claimwick.Spending.Ports;

                    namespace Claimwick.Spending.Domain.Services;

                    public sealed class {|LS1023:CounterpartyMatchingDomainService|}
                    {
                        public CounterpartyMatchingDomainService(ICounterpartyLookup lookup)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1023 reports a Domain service class injecting more than three dependencies.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS1023 reports a Domain service class injecting more than three dependencies")]
    public Task ReportsADomainServiceWithMoreThanThreeDependencies() =>
        Verify.AnalyzerAsync<DomainServiceAnalyzer>(
            """
            namespace Claimwick.Spending.Domain.Services;

            public interface IFirstAnswers
            {
            }

            public interface ISecondAnswers
            {
            }

            public interface IThirdAnswers
            {
            }

            public interface IFourthAnswers
            {
            }

            public sealed class {|LS1023:CounterpartyMatchingDomainService|}
            {
                public CounterpartyMatchingDomainService(IFirstAnswers first, ISecondAnswers second, IThirdAnswers third, IFourthAnswers fourth)
                {
                }
            }
            """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Domain/Services/CounterpartyMatchingDomainService.cs");

    /// <summary>LS1023 reports a Domain service class with more than 150 executable lines.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS1023 reports a Domain service class with more than 150 executable lines")]
    public Task ReportsADomainServiceWithMoreThan150ExecutableLines()
    {
        var assignments = string.Join("\n", Enumerable.Range(0, 151).Select(index => "            total += " + index + ";"));
        var source = "namespace Claimwick.Spending.Domain.Services;\n\npublic sealed class {|LS1023:CounterpartyMatchingDomainService|}\n{\n    public int Total()\n    {\n        var total = 0;\n" + assignments + "\n        return total;\n    }\n}\n";
        return Verify.AnalyzerAsync<DomainServiceAnalyzer>(
            source,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Domain/Services/CounterpartyMatchingDomainService.cs");
    }

    /// <summary>LS1023 reports a Domain service class with more than three public methods.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS1023 reports a Domain service class with more than three public methods")]
    public Task ReportsADomainServiceWithMoreThanThreePublicMethods() =>
        Verify.AnalyzerAsync<DomainServiceAnalyzer>(
            """
            namespace Claimwick.Spending.Domain.Services;

            public sealed class {|LS1023:CounterpartyMatchingDomainService|}
            {
                public void First()
                {
                }

                public void Second()
                {
                }

                public void Third()
                {
                }

                public void Fourth()
                {
                }
            }
            """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Domain/Services/CounterpartyMatchingDomainService.cs");

    /// <summary>LS1023 reports a Domain service class with the stacked ServiceDomainService suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS1023 reports a Domain service class with the stacked ServiceDomainService suffix")]
    public Task ReportsADomainServiceWithAStackedSuffix() =>
        Verify.AnalyzerAsync<DomainServiceAnalyzer>(
            """
            namespace Claimwick.Spending.Domain.Services;

            public sealed class {|LS1023:SpendingRoundingServiceDomainService|}
            {
            }
            """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Domain/Services/SpendingRoundingServiceDomainService.cs");

    /// <summary>LS1023 reports a static class in Domain Services.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS1023 reports a static class in Domain Services")]
    public Task ReportsAStaticClassInDomainServices() =>
        Verify.AnalyzerAsync<DomainServiceAnalyzer>(
            """
            namespace Claimwick.Spending.Domain.Services;

            public static class {|LS1023:CounterpartyMatchingDomainService|}
            {
            }
            """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Domain/Services/CounterpartyMatchingDomainService.cs");

    /// <summary>LS1023 reports a Domain service class injecting a dependency declared outside every layer.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS1023 reports a Domain service class injecting a dependency outside every layer")]
    public Task ReportsADomainServiceInjectingADependencyOutsideEveryLayer() =>
        Verify.AnalyzerAsync<DomainServiceAnalyzer>(
            [
                ("Claimwick.Spending/ICounterpartyAnswers.cs", """
                    namespace Claimwick.Spending;

                    public interface ICounterpartyAnswers
                    {
                    }
                    """),
                ("Claimwick.Spending/Domain/Services/CounterpartyMatchingDomainService.cs", """
                    namespace Claimwick.Spending.Domain.Services;

                    public sealed class {|LS1023:CounterpartyMatchingDomainService|}
                    {
                        public CounterpartyMatchingDomainService(ICounterpartyAnswers answers)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
