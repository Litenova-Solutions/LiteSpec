using LiteSpec.Analyzers.Rules.Layers.Architecture;
using LiteSpec.Analyzers.Rules.Layers.Naming;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Naming;

/// <summary>Tests for LS2006, the endpoint suffix and PascalCase operation name, and for LS2001 on endpoint types.</summary>
public sealed class EndpointNamingAnalyzerTests
{
    /// <summary>The stub route builder types the fixtures map on.</summary>
    private const string Stubs = """
        namespace EndpointStubs;

        public interface IEndpointRouteBuilder
        {
        }

        public sealed class RouteBuilder : IEndpointRouteBuilder
        {
            public RouteBuilder MapGet(string route, System.Func<string> handler) => this;

            public RouteBuilder WithName(string name) => this;
        }
        """;

    /// <summary>LS2006 reports an IEndpoint implementation without its suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2006 reports an IEndpoint implementation without its suffix")]
    public Task ReportsAnIEndpointImplementationWithoutItsSuffix() =>
        Verify.AnalyzerAsync<EndpointNamingAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/Stubs.cs", Stubs),
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ReadExpenseRoute.cs", """
                    using EndpointStubs;

                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    public interface IEndpoint
                    {
                        void Map(IEndpointRouteBuilder group);
                    }

                    internal sealed class {|LS2006:ReadExpenseRoute|} : IEndpoint
                    {
                        public void Map(IEndpointRouteBuilder group) { }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2006 reports a kebab-case WithName on an IEndpoint implementation.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2006 reports a kebab-case WithName on an IEndpoint implementation")]
    public Task ReportsAKebabCaseWithNameOnAnIEndpointImplementation() =>
        Verify.AnalyzerAsync<EndpointNamingAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/Stubs.cs", Stubs),
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ReadExpenseEndpoint.cs", """
                    using EndpointStubs;

                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    public interface IEndpoint
                    {
                        void Map(IEndpointRouteBuilder group);
                    }

                    internal sealed class ReadExpenseEndpoint : IEndpoint
                    {
                        public void Map(IEndpointRouteBuilder group)
                        {
                            new RouteBuilder().MapGet("/expenses", Handle).WithName({|LS2006:"read-expense"|});
                        }

                        private string Handle() => "none";
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2006 reports a kebab-case WithName on a static endpoint class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2006 reports a kebab-case WithName on a static endpoint class")]
    public Task ReportsAKebabCaseWithNameOnAStaticEndpoint() =>
        Verify.AnalyzerAsync<EndpointNamingAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/Stubs.cs", Stubs),
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ReadExpenseEndpoint.cs", """
                    using EndpointStubs;

                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    internal static class ReadExpenseEndpoint
                    {
                        internal static void Map(RouteBuilder builder)
                        {
                            builder.MapGet("/expenses", Handle).WithName({|LS2006:"read-expense"|});
                        }

                        private static string Handle() => "none";
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2006 accepts a PascalCase WithName on both endpoint shapes.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2006 accepts a PascalCase WithName on both endpoint shapes")]
    public Task AcceptsAPascalCaseWithNameOnBothEndpointShapes() =>
        Verify.AnalyzerAsync<EndpointNamingAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/Stubs.cs", Stubs),
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ReadExpenseEndpoint.cs", """
                    using EndpointStubs;

                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    public interface IEndpoint
                    {
                        void Map(IEndpointRouteBuilder group);
                    }

                    internal sealed class ReadExpenseEndpoint : IEndpoint
                    {
                        public void Map(IEndpointRouteBuilder group)
                        {
                            new RouteBuilder().MapGet("/expenses", Handle).WithName("ReadExpense");
                        }

                        private string Handle() => "none";
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/ListExpenses/ListExpensesEndpoint.cs", """
                    using EndpointStubs;

                    namespace Claimwick.Spending.WebApi.Expenses.ListExpenses;

                    internal static class ListExpensesEndpoint
                    {
                        internal static void Map(RouteBuilder builder)
                        {
                            builder.MapGet("/expenses", Handle).WithName("ListExpenses");
                        }

                        private static string Handle() => "none";
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2001 reports a public IEndpoint implementation.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-implementation-types-internal</proves>
    [Fact(DisplayName = "LS2001 reports a public IEndpoint implementation")]
    public Task ReportsAPublicIEndpointImplementation() =>
        Verify.AnalyzerAsync<ImplementationVisibilityAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ReadExpenseEndpoint.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    public interface IEndpoint
                    {
                    }

                    public sealed class {|LS2001:ReadExpenseEndpoint|} : IEndpoint
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2001 reports a static endpoint class under WebApi.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-implementation-types-internal</proves>
    [Fact(DisplayName = "LS2001 reports a static endpoint class under WebApi")]
    public Task ReportsAStaticEndpointUnderWebApi() =>
        Verify.AnalyzerAsync<ImplementationVisibilityAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ReadExpenseEndpoint.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    internal static class {|LS2001:ReadExpenseEndpoint|}
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2001 accepts an internal sealed IEndpoint implementation.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-implementation-types-internal</proves>
    [Fact(DisplayName = "LS2001 accepts an internal sealed IEndpoint implementation")]
    public Task AcceptsAnInternalSealedIEndpointImplementation() =>
        Verify.AnalyzerAsync<ImplementationVisibilityAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ReadExpenseEndpoint.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    public interface IEndpoint
                    {
                    }

                    internal sealed class ReadExpenseEndpoint : IEndpoint
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
