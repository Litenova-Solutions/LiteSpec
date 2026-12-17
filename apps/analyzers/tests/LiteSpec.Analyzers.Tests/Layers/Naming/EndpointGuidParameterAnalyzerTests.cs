using LiteSpec.Analyzers.Rules.Layers.Naming;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Naming;

/// <summary>Tests for LS2057, the raw Guid identifier in an endpoint, on both endpoint shapes.</summary>
public sealed class EndpointGuidParameterAnalyzerTests
{
    /// <summary>LS2057 reports an IEndpoint implementation binding a raw Guid identifier.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "LS2057 reports an IEndpoint implementation binding a raw Guid identifier")]
    public Task ReportsAnIEndpointBindingARawGuidIdentifier() =>
        Verify.AnalyzerAsync<EndpointGuidParameterAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ReadExpenseEndpoint.cs", """
                    using System;

                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    public interface IEndpoint
                    {
                    }

                    internal sealed class ReadExpenseEndpoint : IEndpoint
                    {
                        internal string Get({|LS2057:Guid|} expenseId) => expenseId.ToString();
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2057 reports a static endpoint class binding a raw Guid identifier.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "LS2057 reports a static endpoint class binding a raw Guid identifier")]
    public Task ReportsAStaticEndpointBindingARawGuidIdentifier() =>
        Verify.AnalyzerAsync<EndpointGuidParameterAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ReadExpenseEndpoint.cs", """
                    using System;

                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    internal static class ReadExpenseEndpoint
                    {
                        internal static string Get({|LS2057:Guid|} expenseId) => expenseId.ToString();
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2057 accepts a static endpoint class binding a typed identifier.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "LS2057 accepts a static endpoint class binding a typed identifier")]
    public Task AcceptsAStaticEndpointBindingATypedIdentifier() =>
        Verify.AnalyzerAsync<EndpointGuidParameterAnalyzer>(
            [
                ("Claimwick.Spending/Contracts/Identifiers/ExpenseId.cs", """
                    namespace Claimwick.Spending;

                    internal readonly record struct ExpenseId(System.Guid Value);
                    """),
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ReadExpenseEndpoint.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    internal static class ReadExpenseEndpoint
                    {
                        internal static string Get(Claimwick.Spending.ExpenseId expenseId) => expenseId.ToString();
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
