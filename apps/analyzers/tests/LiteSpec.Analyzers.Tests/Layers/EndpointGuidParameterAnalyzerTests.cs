using LiteSpec.Analyzers.Rules.Layers.Naming;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers;

/// <summary>Tests for LS2057, the raw Guid identifier in an endpoint.</summary>
public sealed class EndpointGuidParameterAnalyzerTests
{
    /// <summary>LS2057 reports an endpoint binding a raw Guid identifier.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "LS2057 reports an endpoint binding a raw Guid identifier")]
    public Task ReportsAnEndpointBindingARawGuidIdentifier() =>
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

    /// <summary>LS2057 reports an endpoint binding a nullable Guid identifier.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "LS2057 reports an endpoint binding a nullable Guid identifier")]
    public Task ReportsAnEndpointBindingANullableGuidIdentifier() =>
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
                        internal string Get({|LS2057:Guid?|} expenseId) => expenseId?.ToString() ?? "none";
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2057 accepts an endpoint binding a typed identifier.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "LS2057 accepts an endpoint binding a typed identifier")]
    public Task AcceptsAnEndpointBindingATypedIdentifier() =>
        Verify.AnalyzerAsync<EndpointGuidParameterAnalyzer>(
            [
                ("Claimwick.Spending/Contracts/Identifiers/ExpenseId.cs", """
                    namespace Claimwick.Spending;

                    internal readonly record struct ExpenseId(System.Guid Value);
                    """),
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ReadExpenseEndpoint.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    public interface IEndpoint
                    {
                    }

                    internal sealed class ReadExpenseEndpoint : IEndpoint
                    {
                        internal string Get(Claimwick.Spending.ExpenseId expenseId) => expenseId.ToString();
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2057 ignores a raw Guid in a class that serves no endpoint.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "LS2057 ignores a raw Guid in a class that serves no endpoint")]
    public Task IgnoresARawGuidInAClassThatServesNoEndpoint() =>
        Verify.AnalyzerAsync<EndpointGuidParameterAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ExpenseReader.cs", """
                    using System;

                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    internal sealed class ExpenseReader
                    {
                        internal string Get(Guid expenseId) => expenseId.ToString();
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
