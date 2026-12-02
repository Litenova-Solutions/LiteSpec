using LiteSpec.Analyzers.Rules.Layers.Naming;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers;

/// <summary>Tests for LS2056, the MCP tool adapter under WebApi.</summary>
public sealed class McpToolPlacementAnalyzerTests
{
    /// <summary>LS2056 reports a WebApi class implementing the MCP tool contract.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder</proves>
    [Fact(DisplayName = "LS2056 reports a WebApi class implementing the MCP tool contract")]
    public Task ReportsAWebApiClassImplementingTheMcpToolContract() =>
        Verify.AnalyzerAsync<McpToolPlacementAnalyzer>(
            [
                ("Claimwick.Spending/Contracts/Mcp/IMcpTool.cs", """
                    namespace Claimwick.Spending.Contracts.Mcp;

                    internal interface IMcpTool
                    {
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/ReimburseExpense/SubmitExpenseMcpTool.cs", """
                    using Claimwick.Spending.Contracts.Mcp;

                    namespace Claimwick.Spending.WebApi.Expenses.ReimburseExpense;

                    internal sealed class {|LS2056:SubmitExpenseMcpTool|} : IMcpTool
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2056 reports a WebApi transport type carrying Mcp in its name.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder</proves>
    [Fact(DisplayName = "LS2056 reports a WebApi transport type carrying Mcp in its name")]
    public Task ReportsAWebApiTransportTypeCarryingMcpInItsName() =>
        Verify.AnalyzerAsync<McpToolPlacementAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ReimburseExpense/SubmitExpenseMcpInput.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.ReimburseExpense;

                    internal sealed class {|LS2056:SubmitExpenseMcpInput|}
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2056 accepts an MCP tool adapter in the module Mcp folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder</proves>
    [Fact(DisplayName = "LS2056 accepts an MCP tool adapter in the module Mcp folder")]
    public Task AcceptsAnMcpToolAdapterInTheModuleMcpFolder() =>
        Verify.AnalyzerAsync<McpToolPlacementAnalyzer>(
            [
                ("Claimwick.Spending/Contracts/Mcp/IMcpTool.cs", """
                    namespace Claimwick.Spending.Contracts.Mcp;

                    internal interface IMcpTool
                    {
                    }
                    """),
                ("Claimwick.Spending/Mcp/Expenses/ReimburseExpense/SubmitExpenseMcpTool.cs", """
                    using Claimwick.Spending.Contracts.Mcp;

                    namespace Claimwick.Spending.Mcp.Expenses.ReimburseExpense;

                    internal sealed class SubmitExpenseMcpTool : IMcpTool
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2056 ignores a WebApi endpoint with no tool code.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder</proves>
    [Fact(DisplayName = "LS2056 ignores a WebApi endpoint with no tool code")]
    public Task IgnoresAWebApiEndpointWithNoToolCode() =>
        Verify.AnalyzerAsync<McpToolPlacementAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/SubmitExpense/SubmitExpenseEndpoint.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseEndpoint
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
