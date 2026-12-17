using LiteSpec.Analyzers.Rules.Layers.Naming;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers;

/// <summary>Tests for LS2060, WebApi QueryString and Route bindings.</summary>
public sealed class WebApiBindingAnalyzerTests
{
    /// <summary>The stub query and route binding attributes the fixtures carry.</summary>
    private const string Stubs = """
        using System;

        namespace Microsoft.AspNetCore.Mvc;

        [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
        public sealed class FromQueryAttribute : Attribute
        {
            public string? Name { get; set; }
        }

        [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
        public sealed class FromRouteAttribute : Attribute
        {
        }
        """;

    /// <summary>LS2060 reports a QueryString property with no FromQuery binding.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "LS2060 reports a QueryString property with no FromQuery binding")]
    public Task ReportsAQueryStringPropertyWithNoFromQueryBinding() =>
        Verify.AnalyzerAsync<WebApiBindingAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/ListExpenses/HttpStubs.cs", Stubs),
                ("Claimwick.Spending/WebApi/ListExpenses/Requests/ListExpensesQueryString.cs", """
                    namespace Claimwick.Spending.WebApi.ListExpenses.Requests;

                    public sealed record ListExpensesQueryString
                    {
                        public string {|LS2060:Status|} { get; init; } = string.Empty;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2060 reports a QueryString property whose query name starts uppercase.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "LS2060 reports a QueryString property whose query name starts uppercase")]
    public Task ReportsAQueryStringPropertyWhoseQueryNameStartsUppercase() =>
        Verify.AnalyzerAsync<WebApiBindingAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/ListExpenses/HttpStubs.cs", Stubs),
                ("Claimwick.Spending/WebApi/ListExpenses/Requests/ListExpensesQueryString.cs", """
                    using Microsoft.AspNetCore.Mvc;

                    namespace Claimwick.Spending.WebApi.ListExpenses.Requests;

                    public sealed record ListExpensesQueryString
                    {
                        [FromQuery(Name = "Status")]
                        public string {|LS2060:Status|} { get; init; } = string.Empty;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2060 reports a QueryString property whose FromQuery names no key.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "LS2060 reports a QueryString property whose FromQuery names no key")]
    public Task ReportsAQueryStringPropertyWhoseFromQueryNamesNoKey() =>
        Verify.AnalyzerAsync<WebApiBindingAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/ListExpenses/HttpStubs.cs", Stubs),
                ("Claimwick.Spending/WebApi/ListExpenses/Requests/ListExpensesQueryString.cs", """
                    using Microsoft.AspNetCore.Mvc;

                    namespace Claimwick.Spending.WebApi.ListExpenses.Requests;

                    public sealed record ListExpensesQueryString
                    {
                        [FromQuery]
                        public string {|LS2060:Status|} { get; init; } = string.Empty;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2060 reports a QueryString property that binds from the route.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "LS2060 reports a QueryString property that binds from the route")]
    public Task ReportsAQueryStringPropertyThatBindsFromTheRoute() =>
        Verify.AnalyzerAsync<WebApiBindingAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/ListExpenses/HttpStubs.cs", Stubs),
                ("Claimwick.Spending/WebApi/ListExpenses/Requests/ListExpensesQueryString.cs", """
                    using Microsoft.AspNetCore.Mvc;

                    namespace Claimwick.Spending.WebApi.ListExpenses.Requests;

                    public sealed record ListExpensesQueryString
                    {
                        [FromRoute]
                        public string {|LS2060:Status|} { get; init; } = string.Empty;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2060 accepts a QueryString whose properties bind camelCase query keys.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "LS2060 accepts a QueryString whose properties bind camelCase query keys")]
    public Task AcceptsAQueryStringWhosePropertiesBindCamelCaseQueryKeys() =>
        Verify.AnalyzerAsync<WebApiBindingAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/ListExpenses/HttpStubs.cs", Stubs),
                ("Claimwick.Spending/WebApi/ListExpenses/Requests/ListExpensesQueryString.cs", """
                    using Microsoft.AspNetCore.Mvc;

                    namespace Claimwick.Spending.WebApi.ListExpenses.Requests;

                    public sealed record ListExpensesQueryString(
                        [FromQuery(Name = "status")] string Status,
                        [FromQuery(Name = "page")] int Page);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2060 reports a Route property with no FromRoute binding.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "LS2060 reports a Route property with no FromRoute binding")]
    public Task ReportsARoutePropertyWithNoFromRouteBinding() =>
        Verify.AnalyzerAsync<WebApiBindingAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/ReadExpense/HttpStubs.cs", Stubs),
                ("Claimwick.Spending/WebApi/ReadExpense/Requests/ReadExpenseRoute.cs", """
                    namespace Claimwick.Spending.WebApi.ReadExpense.Requests;

                    public sealed record ReadExpenseRoute
                    {
                        public string {|LS2060:ExpenseId|} { get; init; } = string.Empty;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2060 reports a Route property that binds from the query string.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "LS2060 reports a Route property that binds from the query string")]
    public Task ReportsARoutePropertyThatBindsFromTheQueryString() =>
        Verify.AnalyzerAsync<WebApiBindingAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/ReadExpense/HttpStubs.cs", Stubs),
                ("Claimwick.Spending/WebApi/ReadExpense/Requests/ReadExpenseRoute.cs", """
                    using Microsoft.AspNetCore.Mvc;

                    namespace Claimwick.Spending.WebApi.ReadExpense.Requests;

                    public sealed record ReadExpenseRoute
                    {
                        [FromQuery(Name = "expenseId")]
                        public string {|LS2060:ExpenseId|} { get; init; } = string.Empty;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2060 accepts a Route whose properties bind from the route only.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "LS2060 accepts a Route whose properties bind from the route only")]
    public Task AcceptsARouteWhosePropertiesBindFromTheRouteOnly() =>
        Verify.AnalyzerAsync<WebApiBindingAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/ReadExpense/HttpStubs.cs", Stubs),
                ("Claimwick.Spending/WebApi/ReadExpense/Requests/ReadExpenseRoute.cs", """
                    using Microsoft.AspNetCore.Mvc;

                    namespace Claimwick.Spending.WebApi.ReadExpense.Requests;

                    public sealed record ReadExpenseRoute(
                        [FromRoute] string ExpenseId,
                        [FromRoute] string LedgerId);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2060 reports a Filter type used as a query binding.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "LS2060 reports a Filter type used as a query binding")]
    public Task ReportsAFilterTypeUsedAsAQueryBinding() =>
        Verify.AnalyzerAsync<WebApiBindingAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/ListExpenses/HttpStubs.cs", Stubs),
                ("Claimwick.Spending/WebApi/ListExpenses/Requests/ListExpensesFilter.cs", """
                    namespace Claimwick.Spending.WebApi.ListExpenses.Requests;

                    public sealed record {|LS2060:ListExpensesFilter|}(string Status);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2060 reports a Request type that binds from the query string.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "LS2060 reports a Request type that binds from the query string")]
    public Task ReportsARequestTypeThatBindsFromTheQueryString() =>
        Verify.AnalyzerAsync<WebApiBindingAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/ListExpenses/HttpStubs.cs", Stubs),
                ("Claimwick.Spending/WebApi/ListExpenses/Requests/ListExpensesRequest.cs", """
                    using Microsoft.AspNetCore.Mvc;

                    namespace Claimwick.Spending.WebApi.ListExpenses.Requests;

                    public sealed record {|LS2060:ListExpensesRequest|}([FromQuery(Name = "status")] string Status);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2060 accepts a Request body with no query bindings.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "LS2060 accepts a Request body with no query bindings")]
    public Task AcceptsARequestBodyWithNoQueryBindings() =>
        Verify.AnalyzerAsync<WebApiBindingAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/SubmitExpense/HttpStubs.cs", Stubs),
                ("Claimwick.Spending/WebApi/SubmitExpense/Requests/SubmitExpenseRequest.cs", """
                    namespace Claimwick.Spending.WebApi.SubmitExpense.Requests;

                    public sealed record SubmitExpenseRequest(string Note, decimal Amount);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2060 ignores a QueryString record outside WebApi.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "LS2060 ignores a QueryString record outside WebApi")]
    public Task IgnoresAQueryStringRecordOutsideWebApi() =>
        Verify.AnalyzerAsync<WebApiBindingAnalyzer>("""
            namespace Shop.Spending.Application.ListExpenses;

            public sealed record ListExpensesQueryString(string Status);
            """, path: "Shop.Spending/Application/Source.cs");
}
