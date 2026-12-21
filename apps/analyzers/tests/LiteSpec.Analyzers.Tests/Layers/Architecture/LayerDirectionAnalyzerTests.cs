using LiteSpec.Analyzers.Rules.Layers.Architecture;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Architecture;

/// <summary>Tests for LS2018: the Ports import ban on ReadModels types, the ban on Application result types in WebApi endpoints, and the ban on TypedResults.Problem in use-case endpoints.</summary>
public sealed class LayerDirectionAnalyzerTests
{
    /// <summary>LS2018 reports a Ports file naming a ReadModels type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2018 reports a Ports file naming a ReadModels type")]
    public Task ReportsAPortsFileNamingAReadModelsType() =>
        Verify.AnalyzerAsync<LayerDirectionAnalyzer>(
            [
                ("Claimwick.Spending/Ports/ReceiptPdf/IReceiptPdf.cs", """
                    using Claimwick.Spending.ReadModels.ExpenseSummaries;

                    namespace Claimwick.Spending.Ports.ReceiptPdf;

                    internal interface IReceiptPdf
                    {
                        void Render({|LS2018:ExpenseSummary|} summary);
                    }
                    """),
                ("Claimwick.Spending/ReadModels/ExpenseSummaries/ExpenseSummary.cs", """
                    namespace Claimwick.Spending.ReadModels.ExpenseSummaries;

                    internal sealed class ExpenseSummary
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2018 reports a WebApi endpoint naming an Application command result type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2018 reports a WebApi endpoint naming an Application command result type")]
    public Task ReportsAWebApiEndpointNamingACommandResult() =>
        Verify.AnalyzerAsync<LayerDirectionAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/SubmitExpense/SubmitExpenseEndpoint.cs", """
                    using Claimwick.Spending.Application.Expenses.SubmitExpense.Outputs;

                    namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseEndpoint
                    {
                        internal void Describe({|LS2018:SubmitExpenseCommandResult|} result)
                        {
                        }
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/Outputs/SubmitExpenseCommandResult.cs", """
                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense.Outputs;

                    internal sealed class SubmitExpenseCommandResult
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2018 reports a WebApi endpoint naming an Application query result type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2018 reports a WebApi endpoint naming an Application query result type")]
    public Task ReportsAWebApiEndpointNamingAQueryResult() =>
        Verify.AnalyzerAsync<LayerDirectionAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ReadExpense/ReadExpenseEndpoint.cs", """
                    using Claimwick.Spending.Application.Expenses.ReadExpense.Outputs;

                    namespace Claimwick.Spending.WebApi.Expenses.ReadExpense;

                    internal sealed class ReadExpenseEndpoint
                    {
                        internal {|LS2018:ReadExpenseQueryResult|} Load() => null!;
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/ReadExpense/Outputs/ReadExpenseQueryResult.cs", """
                    namespace Claimwick.Spending.Application.Expenses.ReadExpense.Outputs;

                    internal sealed class ReadExpenseQueryResult
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2018 reports a use-case endpoint calling TypedResults.Problem.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2018 reports a use-case endpoint calling TypedResults.Problem")]
    public Task ReportsAWebApiEndpointCallingTypedResultsProblem() =>
        Verify.AnalyzerAsync<LayerDirectionAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/SubmitExpense/SubmitExpenseEndpoint.cs", """
                    using Microsoft.AspNetCore.Http.HttpResults;

                    namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseEndpoint
                    {
                        internal object Post() => TypedResults.{|LS2018:Problem|}("The expense is unknown.", 404);
                    }
                    """),
                ("Stubs.cs", """
                    namespace Microsoft.AspNetCore.Http.HttpResults;

                    public static class TypedResults
                    {
                        public static object Problem(string title, int statusCode) => null!;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2018 accepts a WebApi endpoint naming its Application command and returning its transport response.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2018 accepts a WebApi endpoint naming its Application command and returning its transport response")]
    public Task AcceptsAWebApiEndpointNamingACommandAndAResponse() =>
        Verify.AnalyzerAsync<LayerDirectionAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/SubmitExpense/SubmitExpenseEndpoint.cs", """
                    using Claimwick.Spending.Application.Expenses.SubmitExpense.Inputs;
                    using Claimwick.Spending.WebApi.Expenses.SubmitExpense.Responses;
                    using Microsoft.AspNetCore.Http.HttpResults;

                    namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseEndpoint
                    {
                        internal object Post(SubmitExpenseCommand command) => TypedResults.Ok(new SubmitExpenseResponse());
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/Inputs/SubmitExpenseCommand.cs", """
                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense.Inputs;

                    internal sealed class SubmitExpenseCommand
                    {
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/SubmitExpense/Responses/SubmitExpenseResponse.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense.Responses;

                    internal sealed class SubmitExpenseResponse
                    {
                    }
                    """),
                ("Stubs.cs", """
                    namespace Microsoft.AspNetCore.Http.HttpResults;

                    public static class TypedResults
                    {
                        public static object Ok(object value) => null!;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2018 accepts a Ports exception naming a generated refusal-code catalog in Application/Refusals.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2018 accepts a Ports exception naming a generated refusal-code catalog")]
    public Task AcceptsAPortsExceptionNamingAGeneratedRefusalCodeCatalog() =>
        Verify.AnalyzerAsync<LayerDirectionAnalyzer>(
            [
                ("Library.Modules/Lending/Ports/Loans/LoanNotAvailableException.cs", """
                    using Library.Lending.Application.Refusals;
                    using System;

                    namespace Library.Lending.Ports.Loans;

                    internal sealed class LoanNotAvailableException : Exception
                    {
                        internal string Code => LendingRefusalCodes.CopyNotAvailable;
                    }
                    """),
                ("Library.Modules/Lending/Application/Refusals/LendingRefusalCodes.generated.cs", """
                    namespace Library.Lending.Application.Refusals;

                    internal static class LendingRefusalCodes
                    {
                        internal const string CopyNotAvailable = "copy-not-available";
                    }
                    """),
            ],
            assemblyName: "Library.Modules");

    /// <summary>LS2018 reports a Ports file naming a catalog-named type outside Application/Refusals.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2018 reports a Ports file naming a catalog-named type outside Application/Refusals")]
    public Task ReportsAPortsFileNamingACatalogNamedTypeOutsideApplicationRefusals() =>
        Verify.AnalyzerAsync<LayerDirectionAnalyzer>(
            [
                ("Library.Modules/Lending/Ports/Loans/LoanNotAvailableException.cs", """
                    using Library.Lending.Application.Loans;
                    using System;

                    namespace Library.Lending.Ports.Loans;

                    internal sealed class LoanNotAvailableException : Exception
                    {
                        internal string Code => LendingRefusalCodes.{|LS2018:CopyNotAvailable|};
                    }
                    """),
                ("Library.Modules/Lending/Application/Loans/LendingRefusalCodes.cs", """
                    namespace Library.Lending.Application.Loans;

                    internal static class LendingRefusalCodes
                    {
                        internal const string CopyNotAvailable = "copy-not-available";
                    }
                    """),
            ],
            assemblyName: "Library.Modules");
}
