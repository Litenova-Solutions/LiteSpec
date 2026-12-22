using LiteSpec.Analyzers.Rules.Layers.Naming;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers;

/// <summary>Tests for LS2058, the hand-read session in an endpoint.</summary>
public sealed class EndpointSessionReadAnalyzerTests
{
    /// <summary>The stub session, principal and workspace types the fixtures read.</summary>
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

        public sealed class VerifiedWorkspace
        {
            public string Name { get; } = string.Empty;
        }
        """;

    /// <summary>LS2058 reports an endpoint extracting the workspace by hand.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-session-and-workspace-with-a-shared-parameter-binder</proves>
    [Fact(DisplayName = "LS2058 reports an endpoint extracting the workspace by hand")]
    public Task ReportsAnEndpointExtractingTheWorkspaceByHand() =>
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

    /// <summary>LS2058 reports an endpoint reading the user principal directly.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-session-and-workspace-with-a-shared-parameter-binder</proves>
    [Fact(DisplayName = "LS2058 reports an endpoint reading the user principal directly")]
    public Task ReportsAnEndpointReadingTheUserPrincipalDirectly() =>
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

                    public interface IEndpoint
                    {
                    }

                    internal sealed class ApproveExpenseEndpoint : IEndpoint
                    {
                        internal string Decide(HttpContext context) =>
                            context.{|LS2058:User|} is null ? "none" : "some";
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2058 reports an endpoint reading principal claims directly.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-session-and-workspace-with-a-shared-parameter-binder</proves>
    [Fact(DisplayName = "LS2058 reports an endpoint reading principal claims directly")]
    public Task ReportsAnEndpointReadingPrincipalClaimsDirectly() =>
        Verify.AnalyzerAsync<EndpointSessionReadAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/HttpStubs.cs", """
                    namespace EndpointStubs;

                    public class ClaimsPrincipal
                    {
                        public virtual System.Collections.Generic.IEnumerable<Claim> Claims { get; } =
                            System.Array.Empty<Claim>();
                    }

                    public sealed class Claim
                    {
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/ApproveExpenseEndpoint.cs", """
                    using EndpointStubs;

                    namespace Claimwick.Spending.WebApi.Expenses.ApproveExpense;

                    public interface IEndpoint
                    {
                    }

                    internal sealed class ApproveExpenseEndpoint : IEndpoint
                    {
                        internal int Count(ClaimsPrincipal principal)
                        {
                            var total = 0;
                            foreach (var claim in principal.{|LS2058:Claims|})
                            {
                                total++;
                            }

                            return total;
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2058 accepts an endpoint receiving the verified workspace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-session-and-workspace-with-a-shared-parameter-binder</proves>
    [Fact(DisplayName = "LS2058 accepts an endpoint receiving the verified workspace")]
    public Task AcceptsAnEndpointReceivingTheVerifiedWorkspace() =>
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
                        internal string Decide(VerifiedWorkspace workspace) => workspace.Name;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2058 ignores a session read in a class that serves no endpoint.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#bind-session-and-workspace-with-a-shared-parameter-binder</proves>
    [Fact(DisplayName = "LS2058 ignores a session read in a class that serves no endpoint")]
    public Task IgnoresASessionReadInAClassThatServesNoEndpoint() =>
        Verify.AnalyzerAsync<EndpointSessionReadAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/Stubs.cs", Stubs),
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/WorkspaceReader.cs", """
                    using Claimwick.Platform.Access;

                    namespace Claimwick.Spending.WebApi.Expenses.ApproveExpense;

                    internal sealed class WorkspaceReader
                    {
                        internal string Decide(SessionRequest session) =>
                            session.TryGetWorkspace(out var workspace) ? workspace : "none";
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
