using LiteSpec.Analyzers.Rules.Style;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Style;

/// <summary>Tests for LS3006, the parameter budget on methods, constructors and records.</summary>
public sealed class ParameterBudgetAnalyzerTests
{
    /// <summary>LS3006 reports a method with six parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 reports a method with six parameters")]
    public Task ReportsAMethodWithSixParameters() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpensePolicies.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpensePolicies
                    {
                        public void {|LS3006:ApproveExpense|}(string employee, string department, string project, string currency, decimal amount, string note)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 reports the same breach in Application.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 reports the same breach in Application")]
    public Task ReportsTheSameBreachInApplication() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommand.cs", """
                    namespace Claimwick.Spending.Application.SubmitExpense;

                    internal sealed class ExpenseDrafts
                    {
                        public void {|LS3006:SaveDraft|}(string employee, string department, string project, string currency, decimal amount, string note)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 accepts a method with five parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 accepts a method with five parameters")]
    public Task AcceptsAMethodWithFiveParameters() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpensePolicies.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpensePolicies
                    {
                        public void ApproveExpense(string employee, string department, string project, string currency, decimal amount)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 excludes the cancellation token from the method count.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 excludes the cancellation token from the method count")]
    public Task ExcludesTheCancellationTokenFromTheMethodCount() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpensePolicies.cs", """
                    using System.Threading;
                    using System.Threading.Tasks;

                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpensePolicies
                    {
                        public Task ApproveExpenseAsync(string employee, string department, string project, string currency, decimal amount, CancellationToken cancellationToken) => Task.CompletedTask;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 reports a non-DI constructor with six parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 reports a non-DI constructor with six parameters")]
    public Task ReportsANonDependencyConstructorWithSixParameters() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpenseReport.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpenseReport
                    {
                        public {|LS3006:ExpenseReport|}(string employee, string department, string project, string currency, decimal amount, string note)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 ignores a dependency constructor with seven services.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 ignores a dependency constructor with seven services")]
    public Task IgnoresADependencyConstructorWithSevenServices() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    namespace Claimwick.Spending.Application.SubmitExpense;

                    internal interface IExpenseRepository;

                    internal interface IEmployeeDirectory;

                    internal interface IProjectLedger;

                    internal interface ICurrencyRates;

                    internal interface IReceiptStore;

                    internal interface IAuditLog;

                    internal interface INotificationCenter;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        public SubmitExpenseCommandHandler(
                            IExpenseRepository expenses,
                            IEmployeeDirectory directory,
                            IProjectLedger ledger,
                            ICurrencyRates rates,
                            IReceiptStore receipts,
                            IAuditLog audit,
                            INotificationCenter notifications)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 reports a record with seven positional parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 reports a record with seven positional parameters")]
    public Task ReportsARecordWithSevenPositionalParameters() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpenseReport.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed record {|LS3006:ExpenseReport|}(string Employee, string Department, string Project, string Currency, decimal Amount, string Note, string Reviewer);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 reports a record struct with seven positional parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 reports a record struct with seven positional parameters")]
    public Task ReportsARecordStructWithSevenPositionalParameters() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpenseTotal.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal readonly record struct {|LS3006:ExpenseTotal|}(string Employee, string Department, string Project, string Currency, decimal Amount, string Note, string Reviewer);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 accepts a record with six positional parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 accepts a record with six positional parameters")]
    public Task AcceptsARecordWithSixPositionalParameters() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpenseReport.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed record ExpenseReport(string Employee, string Department, string Project, string Currency, decimal Amount, string Note);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 ignores a breach in a file the layer rules cannot place.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 ignores a breach in a file the layer rules cannot place")]
    public Task IgnoresABreachInAnUnplacedFile() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Unknown/Scratch/ExpensePolicies.cs", """
                    namespace Claimwick.Unknown.Scratch;

                    internal sealed class ExpensePolicies
                    {
                        public void ApproveExpense(string employee, string department, string project, string currency, decimal amount, string note)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Unknown");
}
