using LiteSpec.Analyzers.Rules.Style;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Style;

/// <summary>Tests for LS3007, the nullable parameter budget on methods and constructors.</summary>
public sealed class NullableParameterBudgetAnalyzerTests
{
    /// <summary>LS3007 reports a method with three nullable parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3007 reports a method with three nullable parameters")]
    public Task ReportsAMethodWithThreeNullableParameters() =>
        Verify.AnalyzerAsync<NullableParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpensePolicies.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpensePolicies
                    {
                        public void {|LS3007:ApproveExpense|}(string? employee, string? department, string? project, string currency)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3007 counts nullable value types toward the budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3007 counts nullable value types toward the budget")]
    public Task CountsNullableValueTypesTowardTheBudget() =>
        Verify.AnalyzerAsync<NullableParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpensePolicies.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpensePolicies
                    {
                        public void {|LS3007:ApproveExpense|}(string? employee, int? amount, bool? receipted)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3007 accepts a method with two nullable parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3007 accepts a method with two nullable parameters")]
    public Task AcceptsAMethodWithTwoNullableParameters() =>
        Verify.AnalyzerAsync<NullableParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpensePolicies.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpensePolicies
                    {
                        public void ApproveExpense(string? employee, string? department, string currency)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3007 ignores a method with no nullable parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3007 ignores a method with no nullable parameters")]
    public Task IgnoresAMethodWithNoNullableParameters() =>
        Verify.AnalyzerAsync<NullableParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpensePolicies.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpensePolicies
                    {
                        public void ApproveExpense(string employee, string department, string project)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3007 reports a constructor with three nullable parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3007 reports a constructor with three nullable parameters")]
    public Task ReportsAConstructorWithThreeNullableParameters() =>
        Verify.AnalyzerAsync<NullableParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpenseReport.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpenseReport
                    {
                        public {|LS3007:ExpenseReport|}(string employee, string? department, int? amount, string? note)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3007 ignores a breach in a file the layer rules cannot place.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3007 ignores a breach in a file the layer rules cannot place")]
    public Task IgnoresABreachInAnUnplacedFile() =>
        Verify.AnalyzerAsync<NullableParameterBudgetAnalyzer>(
            [
                ("Claimwick.Unknown/Scratch/ExpensePolicies.cs", """
                    namespace Claimwick.Unknown.Scratch;

                    internal sealed class ExpensePolicies
                    {
                        public void ApproveExpense(string? employee, string? department, string? project)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Unknown");

    /// <summary>LS3007 ignores a constructor in an adapter Models folder, whose shape the card feed sets.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3007 ignores a wire type of an external system")]
    public Task IgnoresAWireTypeOfAnExternalSystem() =>
        Verify.AnalyzerAsync<NullableParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/CardFeed/Models/CardFeedRefund.cs", """
                    namespace Claimwick.Spending.Infrastructure.CardFeed;

                    internal sealed class CardFeedRefund
                    {
                        public CardFeedRefund(string? reason, string? reference, string? merchantNote)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3007 reports the same constructor outside Models, where the adapter owns its shape.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3007 reports the same constructor in an adapter Parts folder")]
    public Task ReportsTheSameConstructorInAnAdapterPartsFolder() =>
        Verify.AnalyzerAsync<NullableParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/CardFeed/Parts/CardFeedRefund.cs", """
                    namespace Claimwick.Spending.Infrastructure.CardFeed;

                    internal sealed class CardFeedRefund
                    {
                        public {|LS3007:CardFeedRefund|}(string? reason, string? reference, string? merchantNote)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

/// <summary>LS3007 counts a record primary constructor like any other constructor.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3007 counts a record primary constructor like any other constructor")]
    public Task ReportsARecordPrimaryConstructorWithThreeNullableParameters() =>
        Verify.AnalyzerAsync<NullableParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpenseReport.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed record {|LS3007:ExpenseReport|}(string? Employee, string? Department, int? Amount, string Currency);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3007 accepts a record primary constructor with two nullable parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3007 accepts a record primary constructor with two nullable parameters")]
    public Task AcceptsARecordPrimaryConstructorWithTwoNullableParameters() =>
        Verify.AnalyzerAsync<NullableParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpenseReport.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed record ExpenseReport(string? Employee, string? Department, string Project, string Currency);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3007 counts a private static helper like any other method.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3007 counts a private static helper like any other method")]
    public Task ReportsAPrivateStaticHelperWithThreeNullableParameters() =>
        Verify.AnalyzerAsync<NullableParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpensePolicies.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpensePolicies
                    {
                        private static void {|LS3007:Normalize|}(string? employee, string? department, string? project, string currency)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3007 accepts a private static helper with two nullable parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3007 accepts a private static helper with two nullable parameters")]
    public Task AcceptsAPrivateStaticHelperWithTwoNullableParameters() =>
        Verify.AnalyzerAsync<NullableParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpensePolicies.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpensePolicies
                    {
                        private static void Normalize(string? employee, string? department, string currency)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
