using LiteSpec.Analyzers.Rules.Style;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Style;

/// <summary>Tests for LS3008, the boolean trap on methods and constructors.</summary>
public sealed class BooleanTrapParameterAnalyzerTests
{
    /// <summary>LS3008 reports a method with two boolean parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3008 reports a method with two boolean parameters")]
    public Task ReportsAMethodWithTwoBooleanParameters() =>
        Verify.AnalyzerAsync<BooleanTrapParameterAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpensePolicies.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpensePolicies
                    {
                        public void {|LS3008:Warning:ApproveExpense|}(string employee, bool urgent, bool receipted)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3008 reports the same trap in Application.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3008 reports the same trap in Application")]
    public Task ReportsTheSameTrapInApplication() =>
        Verify.AnalyzerAsync<BooleanTrapParameterAnalyzer>(
            [
                ("Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommand.cs", """
                    namespace Claimwick.Spending.Application.SubmitExpense;

                    internal sealed class ExpenseDrafts
                    {
                        public void {|LS3008:Warning:SaveDraft|}(string employee, bool urgent, bool receipted)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3008 accepts a method with one boolean parameter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3008 accepts a method with one boolean parameter")]
    public Task AcceptsAMethodWithOneBooleanParameter() =>
        Verify.AnalyzerAsync<BooleanTrapParameterAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpensePolicies.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpensePolicies
                    {
                        public void ApproveExpense(string employee, bool urgent)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3008 counts a nullable boolean toward the trap.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3008 counts a nullable boolean toward the trap")]
    public Task CountsANullableBooleanTowardTheTrap() =>
        Verify.AnalyzerAsync<BooleanTrapParameterAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpensePolicies.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpensePolicies
                    {
                        public void {|LS3008:Warning:ApproveExpense|}(string employee, bool urgent, bool? receipted)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3008 reports a constructor with two boolean parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3008 reports a constructor with two boolean parameters")]
    public Task ReportsAConstructorWithTwoBooleanParameters() =>
        Verify.AnalyzerAsync<BooleanTrapParameterAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpenseReport.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpenseReport
                    {
                        public {|LS3008:Warning:ExpenseReport|}(string employee, bool urgent, bool receipted)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3008 ignores a trap in a file the layer rules cannot place.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3008 ignores a trap in a file the layer rules cannot place")]
    public Task IgnoresATrapInAnUnplacedFile() =>
        Verify.AnalyzerAsync<BooleanTrapParameterAnalyzer>(
            [
                ("Claimwick.Unknown/Scratch/ExpensePolicies.cs", """
                    namespace Claimwick.Unknown.Scratch;

                    internal sealed class ExpensePolicies
                    {
                        public void ApproveExpense(string employee, bool urgent, bool receipted)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Unknown");
}
