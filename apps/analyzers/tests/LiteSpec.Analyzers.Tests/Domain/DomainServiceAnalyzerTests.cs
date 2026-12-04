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
}
