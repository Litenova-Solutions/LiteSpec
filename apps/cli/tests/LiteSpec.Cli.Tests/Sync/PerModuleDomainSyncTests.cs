using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> renders per-scenario calculation example row and examples files into the module UnitTests Calculations folder and one aggregate transition matrix per aggregate beside its states.</summary>
public sealed class PerModuleDomainSyncTests
{
    /// <summary>The calculation examples emit one row file and one examples file per scenario into the UnitTests Calculations folder, sync emits one transition matrix file per aggregate beside its states, and both report drift before the files exist and pass a check run once written.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncWritesPerModuleDomainFilesAndCheckPasses()
    {
        using var temp = ModelFixture.Prepare("small");
        RestoreOverdueLoanState(temp.Path);
        File.Delete(Path.Combine(
            temp.Path,
            "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Loans", "States", "LoanTransitions.generated.cs"));
        var useCase = Path.Combine(
            temp.Path,
            ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");
        File.AppendAllText(useCase, """
            scenarios:
            - id: scenario/borrow-copy.late-fee-examples-hold
              title: Late fee examples hold
              given: A loan stands overdue.
              when: The fee is totaled.
              then: The fee matches the table.
              result: result/borrow-copy.borrowed
              examples:
              - days-overdue: 3
                daily-rate: 0.5
                fee: 1.5
              - days-overdue: 10
                daily-rate: 0.5
                fee: 5.25
            """);

        var drift = TestCli.Run("sync", "--root", temp.Path, "--check");

        Assert.Equal(1, drift.Status);
        Assert.Contains("BorrowCopyLateFeeExamplesHoldRow.generated.cs", drift.Stdout);
        Assert.Contains("BorrowCopyLateFeeExamplesHoldExamples.generated.cs", drift.Stdout);
        Assert.Contains("Domain/Loans/States/LoanTransitions.generated.cs", drift.Stdout);

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);

        var calculationRowFile = Path.Combine(
            temp.Path,
            "apps", "api", "tests", "Library.Lending.UnitTests", "Calculations", "BorrowCopyLateFeeExamplesHoldRow.generated.cs");
        var calculationExamplesFile = Path.Combine(
            temp.Path,
            "apps", "api", "tests", "Library.Lending.UnitTests", "Calculations", "BorrowCopyLateFeeExamplesHoldExamples.generated.cs");
        var transitionsFile = Path.Combine(
            temp.Path,
            "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Loans", "States", "LoanTransitions.generated.cs");
        var copyTransitionsFile = Path.Combine(
            temp.Path,
            "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Copies", "States", "CopyTransitions.generated.cs");
        var holdTransitionsFile = Path.Combine(
            temp.Path,
            "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Holds", "States", "HoldTransitions.generated.cs");
        Assert.True(File.Exists(calculationRowFile), "lending calculation example row file");
        Assert.True(File.Exists(calculationExamplesFile), "lending calculation examples file");
        Assert.True(File.Exists(transitionsFile), "loan transitions file");
        Assert.True(File.Exists(copyTransitionsFile), "copy transitions file");
        Assert.True(File.Exists(holdTransitionsFile), "hold transitions file");
        Assert.False(File.Exists(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Generated", "AggregateTransitions.generated.cs")), "module generated transitions file");

        var calculationRow = File.ReadAllText(calculationRowFile);
        var calculationExamples = File.ReadAllText(calculationExamplesFile);
        Assert.Contains("namespace Library.Lending.UnitTests.Calculations;", calculationRow);
        Assert.Contains("namespace Library.Lending.UnitTests.Calculations;", calculationExamples);
        Assert.Contains("public sealed class BorrowCopyLateFeeExamplesHoldRow", calculationRow);
        Assert.DoesNotContain("public sealed record BorrowCopyLateFeeExamplesHoldRow", calculationRow);
        Assert.Contains("public BorrowCopyLateFeeExamplesHoldRow(", calculationRow);
        Assert.Contains("int daysOverdue,", calculationRow);
        Assert.Contains("decimal dailyRate,", calculationRow);
        Assert.Contains("decimal fee)", calculationRow);
        Assert.Contains("public int DaysOverdue { get; init; }", calculationRow);
        Assert.Contains("public decimal DailyRate { get; init; }", calculationRow);
        Assert.Contains("public decimal Fee { get; init; }", calculationRow);
        Assert.DoesNotContain("public static class", calculationRow);
        Assert.Contains("public static class BorrowCopyLateFeeExamplesHoldExamples", calculationExamples);
        Assert.Contains("public const string ScenarioId = \"scenario/borrow-copy.late-fee-examples-hold\";", calculationExamples);
        Assert.Contains("new BorrowCopyLateFeeExamplesHoldRow(3, 0.5m, 1.5m),", calculationExamples);
        Assert.Contains("new BorrowCopyLateFeeExamplesHoldRow(10, 0.5m, 5.25m),", calculationExamples);
        Assert.DoesNotContain('\r', calculationRow);
        Assert.DoesNotContain('\r', calculationExamples);
        Assert.EndsWith("}\n", calculationRow);
        Assert.EndsWith("}\n", calculationExamples);

        var transitions = File.ReadAllText(transitionsFile);
        Assert.Contains("namespace Library.Lending.Domain.Loans.States;", transitions);
        Assert.Contains("internal static class LoanTransitions", transitions);
        Assert.DoesNotContain("LendingAggregateTransitions", transitions);
        Assert.Contains("internal static class CopyTransitions", File.ReadAllText(copyTransitionsFile));
        Assert.Contains("internal static class HoldTransitions", File.ReadAllText(holdTransitionsFile));
        Assert.Contains("public static readonly IReadOnlyList<string> States = [\"active\", \"returned\", \"overdue\"];", transitions);
        Assert.DoesNotContain('\r', transitions);
        Assert.EndsWith("}\n", transitions);

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path, "--check").Status);
    }

    /// <summary>Adds the overdue state and its transitions to the temp loan aggregate, which the small fixture no longer declares, so the guarded lifecycle under test exists.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    private static void RestoreOverdueLoanState(string root)
    {
        var aggregate = Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml");
        var text = File.ReadAllText(aggregate);
        Assert.Contains("- name: Returned\n  meaning: The copy came back.\n", text);
        Assert.Contains("- from: Active\n  to: Returned\n", text);
        text = text.Replace(
            "- name: Returned\n  meaning: The copy came back.\n",
            "- name: Returned\n  meaning: The copy came back.\n- name: Overdue\n  meaning: The loan passed its due date.\n",
            StringComparison.Ordinal);
        text = text.Replace(
            "- from: Active\n  to: Returned\n  movedBy: use-case/lending.return-copy\n",
            "- from: Active\n  to: Overdue\n- from: Active\n  to: Returned\n  movedBy: use-case/lending.return-copy\n- from: Overdue\n  to: Returned\n  movedBy: use-case/lending.return-copy\n",
            StringComparison.Ordinal);
        File.WriteAllText(aggregate, text);
    }
}
