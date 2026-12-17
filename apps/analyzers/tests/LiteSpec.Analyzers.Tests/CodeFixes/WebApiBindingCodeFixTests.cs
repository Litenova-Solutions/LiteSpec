using LiteSpec.Analyzers.CodeFixes;
using LiteSpec.Analyzers.Rules.Layers.Naming;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.CodeFixes;

/// <summary>Tests the WebApi binding fixes: typed identifiers, bound session values, typed results, and binding attributes.</summary>
public sealed class WebApiBindingCodeFixTests
{
    /// <summary>The stub binding attributes the transport fixtures carry.</summary>
    private const string BindingStubs = """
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

    /// <summary>Bind typed identifier turns a raw Guid route parameter into the typed identifier.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "Bind typed identifier turns a raw Guid route parameter into the typed identifier")]
    public Task BindsATypedIdentifierForARawGuidParameter() =>
        Verify.CodeFixFilesAsync<EndpointGuidParameterAnalyzer, WebApiBindingCodeFixProvider>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ExpenseId.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    public readonly record struct ExpenseId(System.Guid Value);
                    """),
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ReadExpenseEndpoint.cs", """
                    using System;

                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    public interface IEndpoint
                    {
                    }

                    internal sealed class ReadExpenseEndpoint : IEndpoint
                    {
                        internal string Get(Guid expenseId) => expenseId.ToString();
                    }
                    """),
            ],
            [
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ExpenseId.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    public readonly record struct ExpenseId(System.Guid Value);
                    """),
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ReadExpenseEndpoint.cs", """
                    using System;

                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    public interface IEndpoint
                    {
                    }

                    internal sealed class ReadExpenseEndpoint : IEndpoint
                    {
                        internal string Get(ExpenseId expenseId) => expenseId.ToString();
                    }
                    """),
            ],
            "Bind typed identifier ExpenseId",
            [],
            assemblyName: "Claimwick.Spending");

    /// <summary>Bind as a parameter binds the workspace a hand-read session extracts.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-session-and-workspace-with-a-shared-parameter-binder</proves>
    [Fact(DisplayName = "Bind as a parameter binds the workspace a hand-read session extracts")]
    public Task BindsTheWorkspaceAHandReadSessionExtracts() =>
        Verify.CodeFixFilesAsync<EndpointSessionReadAnalyzer, WebApiBindingCodeFixProvider>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/Stubs.cs", """
                    namespace Claimwick.Platform.Access;

                    public sealed class SessionRequest
                    {
                        public bool TryGetWorkspace(out string workspace)
                        {
                            workspace = string.Empty;
                            return true;
                        }
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/ApproveExpenseEndpoint.cs", """
                    using Claimwick.Platform.Access;

                    namespace Claimwick.Spending.WebApi.Expenses.ApproveExpense;

                    public interface IEndpoint
                    {
                    }

                    internal sealed class ApproveExpenseEndpoint : IEndpoint
                    {
                        internal string Decide(SessionRequest session) =>
                            session.TryGetWorkspace(out var workspace) ? workspace : "none";
                    }
                    """),
            ],
            [
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/Stubs.cs", """
                    namespace Claimwick.Platform.Access;

                    public sealed class SessionRequest
                    {
                        public bool TryGetWorkspace(out string workspace)
                        {
                            workspace = string.Empty;
                            return true;
                        }
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/ApproveExpenseEndpoint.cs", """
                    using Claimwick.Platform.Access;

                    namespace Claimwick.Spending.WebApi.Expenses.ApproveExpense;

                    public interface IEndpoint
                    {
                    }

                    internal sealed class ApproveExpenseEndpoint : IEndpoint
                    {
                        internal string Decide(SessionRequest session, string workspace) =>
                            true ? workspace : "none";
                    }
                    """),
            ],
            "Bind as a parameter",
            [],
            assemblyName: "Claimwick.Spending");

    /// <summary>Bind as a parameter binds the user principal a hand-read context exposes.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-session-and-workspace-with-a-shared-parameter-binder</proves>
    [Fact(DisplayName = "Bind as a parameter binds the user principal a hand-read context exposes")]
    public Task BindsTheUserPrincipalAHandReadContextExposes() =>
        Verify.CodeFixFilesAsync<EndpointSessionReadAnalyzer, WebApiBindingCodeFixProvider>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/HttpStubs.cs", """
                    namespace EndpointStubs;

                    public sealed class HttpContext
                    {
                        public ClaimsPrincipal User { get; } = null!;
                    }

                    public class ClaimsPrincipal
                    {
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/ApproveExpenseEndpoint.cs", """
                    using EndpointStubs;

                    namespace Claimwick.Spending.WebApi.Expenses.ApproveExpense;

                    internal static class ApproveExpenseEndpoint
                    {
                        internal static string Decide(HttpContext context) =>
                            context.User is null ? "none" : "some";
                    }
                    """),
            ],
            [
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/HttpStubs.cs", """
                    namespace EndpointStubs;

                    public sealed class HttpContext
                    {
                        public ClaimsPrincipal User { get; } = null!;
                    }

                    public class ClaimsPrincipal
                    {
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/ApproveExpenseEndpoint.cs", """
                    using EndpointStubs;

                    namespace Claimwick.Spending.WebApi.Expenses.ApproveExpense;

                    internal static class ApproveExpenseEndpoint
                    {
                        internal static string Decide(HttpContext context, global::EndpointStubs.ClaimsPrincipal user) =>
                            user is null ? "none" : "some";
                    }
                    """),
            ],
            "Bind as a parameter",
            [],
            assemblyName: "Claimwick.Spending");

    /// <summary>Return typed results returns the one result type the endpoint body builds.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#return-typed-results-from-each-endpoint</proves>
    [Fact(DisplayName = "Return typed results returns the one result type the endpoint body builds")]
    public Task ReturnsTheOneResultTypeTheBodyBuilds() =>
        Verify.CodeFixFilesAsync<EndpointUntypedResultAnalyzer, WebApiBindingCodeFixProvider>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/HttpStubs.cs", """
                    namespace Microsoft.AspNetCore.Http;

                    public interface IResult
                    {
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ReadExpenseEndpoint.cs", """
                    using Microsoft.AspNetCore.Http;

                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    public interface IEndpoint
                    {
                    }

                    internal sealed class OkExpenseResult : IResult
                    {
                    }

                    internal sealed class ReadExpenseEndpoint : IEndpoint
                    {
                        internal IResult Get() => new OkExpenseResult();
                    }
                    """),
            ],
            [
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/HttpStubs.cs", """
                    namespace Microsoft.AspNetCore.Http;

                    public interface IResult
                    {
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ReadExpenseEndpoint.cs", """
                    using Microsoft.AspNetCore.Http;

                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    public interface IEndpoint
                    {
                    }

                    internal sealed class OkExpenseResult : IResult
                    {
                    }

                    internal sealed class ReadExpenseEndpoint : IEndpoint
                    {
                        internal global::Claimwick.Spending.WebApi.Expenses.ReadExpense.OkExpenseResult Get() => new OkExpenseResult();
                    }
                    """),
            ],
            "Return typed results",
            [],
            assemblyName: "Claimwick.Spending");

    /// <summary>Return typed results returns the Results union of every type the body builds.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#return-typed-results-from-each-endpoint</proves>
    [Fact(DisplayName = "Return typed results returns the Results union of every type the body builds")]
    public Task ReturnsTheResultsUnionOfEveryTypeTheBodyBuilds() =>
        Verify.CodeFixFilesAsync<EndpointUntypedResultAnalyzer, WebApiBindingCodeFixProvider>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/HttpStubs.cs", """
                    namespace Microsoft.AspNetCore.Http;

                    public interface IResult
                    {
                    }

                    public sealed class Results<TFirst, TSecond>
                    {
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ReadExpenseEndpoint.cs", """
                    using Microsoft.AspNetCore.Http;

                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    internal sealed class OkExpenseResult : IResult
                    {
                    }

                    internal sealed class NotFoundExpenseResult : IResult
                    {
                    }

                    internal static class ReadExpenseEndpoint
                    {
                        internal static IResult Get(bool found)
                        {
                            if (found)
                            {
                                return new OkExpenseResult();
                            }

                            return new NotFoundExpenseResult();
                        }
                    }
                    """),
            ],
            [
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/HttpStubs.cs", """
                    namespace Microsoft.AspNetCore.Http;

                    public interface IResult
                    {
                    }

                    public sealed class Results<TFirst, TSecond>
                    {
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ReadExpenseEndpoint.cs", """
                    using Microsoft.AspNetCore.Http;

                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    internal sealed class OkExpenseResult : IResult
                    {
                    }

                    internal sealed class NotFoundExpenseResult : IResult
                    {
                    }

                    internal static class ReadExpenseEndpoint
                    {
                        internal static global::Microsoft.AspNetCore.Http.Results<global::Claimwick.Spending.WebApi.Expenses.ReadExpense.OkExpenseResult, global::Claimwick.Spending.WebApi.Expenses.ReadExpense.NotFoundExpenseResult> Get(bool found)
                        {
                            if (found)
                            {
                                return new OkExpenseResult();
                            }

                            return new NotFoundExpenseResult();
                        }
                    }
                    """),
            ],
            "Return typed results",
            [],
            assemblyName: "Claimwick.Spending");

    /// <summary>Add FromQuery declares the camelCase query binding a QueryString property omits.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "Add FromQuery declares the camelCase query binding a QueryString property omits")]
    public Task AddsFromQueryToAQueryStringProperty() =>
        Verify.CodeFixFilesAsync<WebApiBindingAnalyzer, WebApiBindingCodeFixProvider>(
            [
                ("Claimwick.Spending/WebApi/ListExpenses/HttpStubs.cs", BindingStubs),
                ("Claimwick.Spending/WebApi/ListExpenses/Requests/ListExpensesQueryString.cs", """
                    namespace Claimwick.Spending.WebApi.ListExpenses.Requests;

                    public sealed record ListExpensesQueryString
                    {
                        public string Status { get; init; } = string.Empty;
                    }
                    """),
            ],
            [
                ("Claimwick.Spending/WebApi/ListExpenses/HttpStubs.cs", BindingStubs),
                ("Claimwick.Spending/WebApi/ListExpenses/Requests/ListExpensesQueryString.cs", """
                    using Microsoft.AspNetCore.Mvc;

                    namespace Claimwick.Spending.WebApi.ListExpenses.Requests;

                    public sealed record ListExpensesQueryString
                    {
                        [FromQuery(Name = "status")]
                        public string Status { get; init; } = string.Empty;
                    }
                    """),
            ],
            "Add [FromQuery(Name = \"status\")]",
            [],
            assemblyName: "Claimwick.Spending");

    /// <summary>Set FromQuery names the camelCase query key a QueryString property misnames.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "Set FromQuery names the camelCase query key a QueryString property misnames")]
    public Task SetsTheCamelCaseNameOfAFromQueryBinding() =>
        Verify.CodeFixFilesAsync<WebApiBindingAnalyzer, WebApiBindingCodeFixProvider>(
            [
                ("Claimwick.Spending/WebApi/ListExpenses/HttpStubs.cs", BindingStubs),
                ("Claimwick.Spending/WebApi/ListExpenses/Requests/ListExpensesQueryString.cs", """
                    using Microsoft.AspNetCore.Mvc;

                    namespace Claimwick.Spending.WebApi.ListExpenses.Requests;

                    public sealed record ListExpensesQueryString
                    {
                        [FromQuery(Name = "Status")]
                        public string Status { get; init; } = string.Empty;
                    }
                    """),
            ],
            [
                ("Claimwick.Spending/WebApi/ListExpenses/HttpStubs.cs", BindingStubs),
                ("Claimwick.Spending/WebApi/ListExpenses/Requests/ListExpensesQueryString.cs", """
                    using Microsoft.AspNetCore.Mvc;

                    namespace Claimwick.Spending.WebApi.ListExpenses.Requests;

                    public sealed record ListExpensesQueryString
                    {
                        [FromQuery(Name = "status")]
                        public string Status { get; init; } = string.Empty;
                    }
                    """),
            ],
            "Set [FromQuery(Name = \"status\")]",
            [],
            assemblyName: "Claimwick.Spending");

    /// <summary>Replace FromRoute swaps a route binding for a query binding in a QueryString record.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "Replace FromRoute swaps a route binding for a query binding in a QueryString record")]
    public Task ReplacesFromRouteWithFromQueryInAQueryStringRecord() =>
        Verify.CodeFixFilesAsync<WebApiBindingAnalyzer, WebApiBindingCodeFixProvider>(
            [
                ("Claimwick.Spending/WebApi/ListExpenses/HttpStubs.cs", BindingStubs),
                ("Claimwick.Spending/WebApi/ListExpenses/Requests/ListExpensesQueryString.cs", """
                    using Microsoft.AspNetCore.Mvc;

                    namespace Claimwick.Spending.WebApi.ListExpenses.Requests;

                    public sealed record ListExpensesQueryString
                    {
                        [FromRoute]
                        public string Status { get; init; } = string.Empty;
                    }
                    """),
            ],
            [
                ("Claimwick.Spending/WebApi/ListExpenses/HttpStubs.cs", BindingStubs),
                ("Claimwick.Spending/WebApi/ListExpenses/Requests/ListExpensesQueryString.cs", """
                    using Microsoft.AspNetCore.Mvc;

                    namespace Claimwick.Spending.WebApi.ListExpenses.Requests;

                    public sealed record ListExpensesQueryString
                    {
                        [FromQuery(Name = "status")]
                        public string Status { get; init; } = string.Empty;
                    }
                    """),
            ],
            "Replace [FromRoute] with [FromQuery(Name = \"status\")]",
            [],
            assemblyName: "Claimwick.Spending");

    /// <summary>Add FromRoute declares the route binding a Route property omits.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "Add FromRoute declares the route binding a Route property omits")]
    public Task AddsFromRouteToARouteProperty() =>
        Verify.CodeFixFilesAsync<WebApiBindingAnalyzer, WebApiBindingCodeFixProvider>(
            [
                ("Claimwick.Spending/WebApi/ReadExpense/HttpStubs.cs", BindingStubs),
                ("Claimwick.Spending/WebApi/ReadExpense/Requests/ReadExpenseRoute.cs", """
                    namespace Claimwick.Spending.WebApi.ReadExpense.Requests;

                    public sealed record ReadExpenseRoute
                    {
                        public string ExpenseId { get; init; } = string.Empty;
                    }
                    """),
            ],
            [
                ("Claimwick.Spending/WebApi/ReadExpense/HttpStubs.cs", BindingStubs),
                ("Claimwick.Spending/WebApi/ReadExpense/Requests/ReadExpenseRoute.cs", """
                    using Microsoft.AspNetCore.Mvc;

                    namespace Claimwick.Spending.WebApi.ReadExpense.Requests;

                    public sealed record ReadExpenseRoute
                    {
                        [FromRoute]
                        public string ExpenseId { get; init; } = string.Empty;
                    }
                    """),
            ],
            "Add [FromRoute]",
            [],
            assemblyName: "Claimwick.Spending");

    /// <summary>Add FromQuery declares the binding on a positional QueryString parameter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "Add FromQuery declares the binding on a positional QueryString parameter")]
    public Task AddsFromQueryToAPositionalQueryStringParameter() =>
        Verify.CodeFixFilesAsync<WebApiBindingAnalyzer, WebApiBindingCodeFixProvider>(
            [
                ("Claimwick.Spending/WebApi/ListExpenses/HttpStubs.cs", BindingStubs),
                ("Claimwick.Spending/WebApi/ListExpenses/Requests/ListExpensesQueryString.cs", """
                    namespace Claimwick.Spending.WebApi.ListExpenses.Requests;

                    public sealed record ListExpensesQueryString(string Status, int Page);
                    """),
            ],
            [
                ("Claimwick.Spending/WebApi/ListExpenses/HttpStubs.cs", BindingStubs),
                ("Claimwick.Spending/WebApi/ListExpenses/Requests/ListExpensesQueryString.cs", """
                    using Microsoft.AspNetCore.Mvc;

                    namespace Claimwick.Spending.WebApi.ListExpenses.Requests;

                    public sealed record ListExpensesQueryString([FromQuery(Name = "status")] string Status, int Page);
                    """),
            ],
            "Add [FromQuery(Name = \"status\")]",
            [],
            assemblyName: "Claimwick.Spending");

    /// <summary>Rename to QueryString renames a Filter query type and its use.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "Rename to QueryString renames a Filter query type and its use")]
    public Task RenamesAFilterTypeToItsQueryStringName() =>
        Verify.CodeFixFilesAsync<WebApiBindingAnalyzer, WebApiBindingCodeFixProvider>(
            [
                ("Claimwick.Spending/WebApi/ListExpenses/Requests/ListExpensesFilter.cs", """
                    namespace Claimwick.Spending.WebApi.ListExpenses.Requests;

                    public sealed record ListExpensesFilter(string Status);
                    """),
                ("Claimwick.Spending/WebApi/ListExpenses/ListExpensesEndpoint.cs", """
                    using Claimwick.Spending.WebApi.ListExpenses.Requests;

                    namespace Claimwick.Spending.WebApi.ListExpenses;

                    internal static class ListExpensesEndpoint
                    {
                        internal static string Get(ListExpensesFilter filter) => filter.Status;
                    }
                    """),
            ],
            [
                ("Claimwick.Spending/WebApi/ListExpenses/Requests/ListExpensesFilter.cs", """
                    namespace Claimwick.Spending.WebApi.ListExpenses.Requests;

                    public sealed record ListExpensesQueryString(string Status);
                    """),
                ("Claimwick.Spending/WebApi/ListExpenses/ListExpensesEndpoint.cs", """
                    using Claimwick.Spending.WebApi.ListExpenses.Requests;

                    namespace Claimwick.Spending.WebApi.ListExpenses;

                    internal static class ListExpensesEndpoint
                    {
                        internal static string Get(ListExpensesQueryString filter) => filter.Status;
                    }
                    """),
            ],
            "Rename to 'ListExpensesQueryString'",
            [],
            assemblyName: "Claimwick.Spending");

    /// <summary>A raw Guid with no typed identifier in reach offers no binding fix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "A raw Guid with no typed identifier in reach offers no binding fix")]
    public async Task OffersNoFixWhenNoTypedIdentifierMatches()
    {
        var titles = await Verify.CodeFixActionTitlesAsync<EndpointGuidParameterAnalyzer, WebApiBindingCodeFixProvider>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ReadExpenseEndpoint.cs", """
                    using System;

                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    public interface IEndpoint
                    {
                    }

                    internal sealed class ReadExpenseEndpoint : IEndpoint
                    {
                        internal string Get(Guid expenseId) => expenseId.ToString();
                    }
                    """),
            ],
            [],
            assemblyName: "Claimwick.Spending");

        Assert.Empty(titles);
    }

    /// <summary>WebApi binding fix offers Fix All.</summary>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "WebApi binding fix offers Fix All")]
    public void OffersFixAll()
    {
        Assert.NotNull(new WebApiBindingCodeFixProvider().GetFixAllProvider());
    }

    /// <summary>The provider fixes exactly the four WebApi binding diagnostics.</summary>
    /// <proves>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</proves>
    [Fact(DisplayName = "The provider fixes exactly the four WebApi binding diagnostics")]
    public void FixesExactlyTheFourBindingDiagnostics()
    {
        Assert.Equal(
            ["LS2057", "LS2058", "LS2059", "LS2060"],
            new WebApiBindingCodeFixProvider().FixableDiagnosticIds);
    }
}
