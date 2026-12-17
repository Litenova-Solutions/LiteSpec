using LiteSpec.Analyzers.Rules.Layers.Naming;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers;

/// <summary>Tests for LS2059, the untyped endpoint result.</summary>
public sealed class EndpointUntypedResultAnalyzerTests
{
    /// <summary>The stub HTTP result types the fixtures return.</summary>
    private const string Stubs = """
        namespace Microsoft.AspNetCore.Http.HttpResults;

        public sealed class Ok<T>
        {
            public Ok(T value) { }
        }

        public sealed class NotFound<T>
        {
        }
        """;

    /// <summary>LS2059 reports an endpoint returning an untyped result.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#return-typed-results-from-each-endpoint</proves>
    [Fact(DisplayName = "LS2059 reports an endpoint returning an untyped result")]
    public Task ReportsAnEndpointReturningAnUntypedResult() =>
        Verify.AnalyzerAsync<EndpointUntypedResultAnalyzer>(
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

                    internal sealed class ReadExpenseEndpoint : IEndpoint
                    {
                        internal {|LS2059:IResult|} Get() => null!;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2059 reports an endpoint returning a task of an untyped result.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#return-typed-results-from-each-endpoint</proves>
    [Fact(DisplayName = "LS2059 reports an endpoint returning a task of an untyped result")]
    public Task ReportsAnEndpointReturningATaskOfAnUntypedResult() =>
        Verify.AnalyzerAsync<EndpointUntypedResultAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/HttpStubs.cs", """
                    namespace Microsoft.AspNetCore.Http;

                    public interface IResult
                    {
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ReadExpenseEndpoint.cs", """
                    using System.Threading.Tasks;
                    using Microsoft.AspNetCore.Http;

                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    public interface IEndpoint
                    {
                    }

                    internal sealed class ReadExpenseEndpoint : IEndpoint
                    {
                        internal {|LS2059:Task<IResult>|} GetAsync() => null!;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2059 accepts an endpoint returning a typed result.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#return-typed-results-from-each-endpoint</proves>
    [Fact(DisplayName = "LS2059 accepts an endpoint returning a typed result")]
    public Task AcceptsAnEndpointReturningATypedResult() =>
        Verify.AnalyzerAsync<EndpointUntypedResultAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/HttpStubs.cs", Stubs),
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ReadExpenseEndpoint.cs", """
                    using System.Threading.Tasks;
                    using Microsoft.AspNetCore.Http.HttpResults;

                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    public interface IEndpoint
                    {
                    }

                    internal sealed class ReadExpenseEndpoint : IEndpoint
                    {
                        internal Task<Ok<string>> GetAsync() => Task.FromResult(new Ok<string>("paid"));
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2059 ignores an untyped result in a class that serves no endpoint.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#return-typed-results-from-each-endpoint</proves>
    [Fact(DisplayName = "LS2059 ignores an untyped result in a class that serves no endpoint")]
    public Task IgnoresAnUntypedResultInAClassThatServesNoEndpoint() =>
        Verify.AnalyzerAsync<EndpointUntypedResultAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/HttpStubs.cs", """
                    namespace Microsoft.AspNetCore.Http;

                    public interface IResult
                    {
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ReadExpenseMapper.cs", """
                    using Microsoft.AspNetCore.Http;

                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    internal sealed class ReadExpenseMapper
                    {
                        internal IResult Map() => null!;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
