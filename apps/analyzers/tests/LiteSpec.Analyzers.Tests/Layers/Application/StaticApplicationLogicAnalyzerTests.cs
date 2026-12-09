using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Application;

/// <summary>Tests for LS2045, the static Application logic rule.</summary>
public sealed class StaticApplicationLogicAnalyzerTests
{
    /// <summary>LS2045 reports a procedural static class in Application.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS2045 reports a procedural static class in Application")]
    public Task ReportsAProceduralStaticClassInApplication() =>
        Verify.AnalyzerAsync<StaticApplicationLogicAnalyzer>("""
            namespace Claimwick.Spending;

            public static class {|LS2045:ExpenseTotals|}
            {
                public static int Total(int first, int second) => first + second;
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/ExpenseTotals.cs");

    /// <summary>LS2045 reports a static-only class in Application.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS2045 reports a static-only class in Application")]
    public Task ReportsAStaticOnlyClassInApplication() =>
        Verify.AnalyzerAsync<StaticApplicationLogicAnalyzer>("""
            namespace Claimwick.Spending;

            public class {|LS2045:ExpenseRounding|}
            {
                public static int Round(int amount) => amount;
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/ExpenseRounding.cs");

    /// <summary>LS2045 accepts a mappings class in Application.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS2045 accepts a mappings class in Application")]
    public Task AcceptsAMappingsClassInApplication() =>
        Verify.AnalyzerAsync<StaticApplicationLogicAnalyzer>("""
            namespace Claimwick.Spending;

            public static class SubmitExpenseMappings
            {
                public static string Describe(int amount) => amount.ToString();
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseMappings.cs");

    /// <summary>LS2045 accepts a cursor class in Application.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS2045 accepts a cursor class in Application")]
    public Task AcceptsACursorClassInApplication() =>
        Verify.AnalyzerAsync<StaticApplicationLogicAnalyzer>("""
            namespace Claimwick.Spending;

            public static class ExpenseCursor
            {
                public static string Encode(int position) => position.ToString();
            }
            """, path: "Claimwick.Spending/Application/ListExpenses/ExpenseCursor.cs");

    /// <summary>LS2045 accepts a schedule class in Application.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS2045 accepts a schedule class in Application")]
    public Task AcceptsAScheduleClassInApplication() =>
        Verify.AnalyzerAsync<StaticApplicationLogicAnalyzer>("""
            namespace Claimwick.Spending;

            public static class EraseExpiredPersonalDataSchedule
            {
                public static string Cron() => "0 0 * * *";
            }
            """, path: "Claimwick.Spending/Application/EraseExpiredPersonalData/EraseExpiredPersonalDataSchedule.cs");

    /// <summary>LS2045 accepts a static class holding only extension methods.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS2045 accepts a static class holding only extension methods")]
    public Task AcceptsAStaticClassHoldingOnlyExtensionMethods() =>
        Verify.AnalyzerAsync<StaticApplicationLogicAnalyzer>("""
            namespace Claimwick.Spending;

            public sealed class Expense
            {
            }

            public static class ExpenseExtensions
            {
                public static bool IsEmpty(this Expense expense) => true;
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/ExpenseExtensions.cs");

    /// <summary>LS2045 accepts an instance class in Application.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS2045 accepts an instance class in Application")]
    public Task AcceptsAnInstanceClassInApplication() =>
        Verify.AnalyzerAsync<StaticApplicationLogicAnalyzer>("""
            namespace Claimwick.Spending;

            internal sealed class SubmitExpenseCommandHandler
            {
                public int Handle(int amount) => amount;
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2045 stays silent for a procedural static class in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS2045 stays silent for a procedural static class in Domain")]
    public Task StaysSilentInDomain() =>
        Verify.AnalyzerAsync<StaticApplicationLogicAnalyzer>("""
            namespace Claimwick.Spending;

            public static class ExpenseTotals
            {
                public static int Total(int first, int second) => first + second;
            }
            """, path: "Claimwick.Spending/Domain/Expenses/ExpenseTotals.cs");
}
