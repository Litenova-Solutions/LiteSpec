using LiteSpec.Analyzers.Rules.Layers.Naming;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Naming;

/// <summary>Tests for LS2059, the untyped endpoint result, on both endpoint shapes.</summary>
public sealed class EndpointUntypedResultAnalyzerTests
{
    /// <summary>LS2059 reports an IEndpoint implementation returning an untyped result.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#return-typed-results-from-each-endpoint</proves>
    [Fact(DisplayName = "LS2059 reports an IEndpoint implementation returning an untyped result")]
    public Task ReportsAnIEndpointReturningAnUntypedResult() =>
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

    /// <summary>LS2059 reports a static endpoint class returning an untyped result.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#return-typed-results-from-each-endpoint</proves>
    [Fact(DisplayName = "LS2059 reports a static endpoint class returning an untyped result")]
    public Task ReportsAStaticEndpointReturningAnUntypedResult() =>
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

                    internal static class ReadExpenseEndpoint
                    {
                        internal static {|LS2059:IResult|} Get() => null!;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2059 reports a static endpoint class returning a task of an untyped result.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#return-typed-results-from-each-endpoint</proves>
    [Fact(DisplayName = "LS2059 reports a static endpoint class returning a task of an untyped result")]
    public Task ReportsAStaticEndpointReturningATaskOfAnUntypedResult() =>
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

                    internal static class ReadExpenseEndpoint
                    {
                        internal static {|LS2059:Task<IResult>|} GetAsync() => null!;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
