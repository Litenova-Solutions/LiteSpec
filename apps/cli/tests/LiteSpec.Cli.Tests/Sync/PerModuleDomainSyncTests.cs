using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> renders calculation examples and aggregate transitions into the per-module Domain test folders.</summary>
public sealed class PerModuleDomainSyncTests
{
    /// <summary>Both kinds emit one file per module into its Domain test folder, report drift before the files exist, and pass a check run once written.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncWritesPerModuleDomainFilesAndCheckPasses()
    {
        using var temp = ModelFixture.Prepare("small");
        RestoreOverdueLoanState(temp.Path);
        File.Delete(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Generated", "AggregateTransitions.generated.cs"));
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
        Assert.Contains("LendingCalculationExamples.generated.cs", drift.Stdout);
        Assert.Contains("Generated/AggregateTransitions.generated.cs", drift.Stdout);

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);

        var calculationFile = Path.Combine(
            temp.Path,
            "apps", "api", "tests", "Library.Lending.UnitTests", "Generated", "LendingCalculationExamples.generated.cs");
        var transitionsFile = Path.Combine(
            temp.Path,
            "apps", "api", "src", "Modules", "Library.Lending", "Generated", "AggregateTransitions.generated.cs");
        Assert.True(File.Exists(calculationFile), "lending calculation examples file");
        Assert.True(File.Exists(transitionsFile), "lending aggregate transitions file");

        var calculation = File.ReadAllText(calculationFile);
        Assert.Contains("namespace Library.Lending.UnitTests.Generated;", calculation);
        Assert.Contains("public static class LendingCalculationExamples", calculation);
        Assert.Contains("public sealed record BorrowCopyLateFeeExamplesHoldRow(int DaysOverdue, decimal DailyRate, decimal Fee);", calculation);
        Assert.Contains("Fee: 1.5m", calculation);
        Assert.Contains("Fee: 5.25m", calculation);
        Assert.DoesNotContain('\r', calculation);
        Assert.EndsWith("}\n", calculation);

        var transitions = File.ReadAllText(transitionsFile);
        Assert.Contains("public static class LendingAggregateTransitions", transitions);
        Assert.Contains("public static class Copy", transitions);
        Assert.Contains("public static class Hold", transitions);
        Assert.Contains("public static class Loan", transitions);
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
