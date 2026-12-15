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

    /// <summary>LS1023 accepts a service input record in a Models folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS1023 accepts a service input record in a Models folder")]
    public Task AcceptsAServiceInputRecordInModels() =>
        Verify.AnalyzerAsync<DomainServiceAnalyzer>(
            """
            namespace Claimwick.Spending.Domain.Services.Pricing;

            public sealed record PricingInput(decimal Rate);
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
}
