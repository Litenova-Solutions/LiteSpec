using LiteSpec.Analyzers.Rules.Layers.Naming;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Naming;

/// <summary>Tests for LS2058, the hand-read session in an endpoint, on both endpoint shapes.</summary>
public sealed class EndpointSessionReadAnalyzerTests
{
    /// <summary>The stub session and workspace types the fixtures read.</summary>
    private const string Stubs = """
        namespace Claimwick.Platform.Access;

        public sealed class SessionRequest
        {
            public bool TryGetWorkspace(out string workspace)
            {
                workspace = string.Empty;
                return true;
            }
        }
        """;

    /// <summary>LS2058 reports an IEndpoint implementation extracting the workspace by hand.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-session-and-workspace-with-a-shared-parameter-binder</proves>
    [Fact(DisplayName = "LS2058 reports an IEndpoint implementation extracting the workspace by hand")]
    public Task ReportsAnIEndpointExtractingTheWorkspaceByHand() =>
        Verify.AnalyzerAsync<EndpointSessionReadAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/Stubs.cs", Stubs),
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/ApproveExpenseEndpoint.cs", """
                    using Claimwick.Platform.Access;

                    namespace Claimwick.Spending.WebApi.Expenses.ApproveExpense;

                    public interface IEndpoint
                    {
                    }

                    internal sealed class ApproveExpenseEndpoint : IEndpoint
                    {
                        internal string Decide(SessionRequest session) =>
                            session.{|LS2058:TryGetWorkspace|}(out var workspace) ? workspace : "none";
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2058 reports a static endpoint class extracting the workspace by hand.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-session-and-workspace-with-a-shared-parameter-binder</proves>
    [Fact(DisplayName = "LS2058 reports a static endpoint class extracting the workspace by hand")]
    public Task ReportsAStaticEndpointExtractingTheWorkspaceByHand() =>
        Verify.AnalyzerAsync<EndpointSessionReadAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/Stubs.cs", Stubs),
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/ApproveExpenseEndpoint.cs", """
                    using Claimwick.Platform.Access;

                    namespace Claimwick.Spending.WebApi.Expenses.ApproveExpense;

                    internal static class ApproveExpenseEndpoint
                    {
                        internal static string Decide(SessionRequest session) =>
                            session.{|LS2058:TryGetWorkspace|}(out var workspace) ? workspace : "none";
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2058 reports a static endpoint class reading the user principal directly.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-session-and-workspace-with-a-shared-parameter-binder</proves>
    [Fact(DisplayName = "LS2058 reports a static endpoint class reading the user principal directly")]
    public Task ReportsAStaticEndpointReadingTheUserPrincipalDirectly() =>
        Verify.AnalyzerAsync<EndpointSessionReadAnalyzer>(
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
                            context.{|LS2058:User|} is null ? "none" : "some";
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
