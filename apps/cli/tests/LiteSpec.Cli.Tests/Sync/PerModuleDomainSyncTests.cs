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
        AppendDomainSyncTargets(temp.Path);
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
        Assert.Contains("LendingAggregateTransitions.generated.cs", drift.Stdout);

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);

        var calculationFile = Path.Combine(
            temp.Path,
            "apps", "api", "tests", "Library.Lending.Domain.Tests", "Generated", "LendingCalculationExamples.generated.cs");
        var transitionsFile = Path.Combine(
            temp.Path,
            "apps", "api", "tests", "Library.Lending.Domain.Tests", "Generated", "LendingAggregateTransitions.generated.cs");
        Assert.True(File.Exists(calculationFile), "lending calculation examples file");
        Assert.True(File.Exists(transitionsFile), "lending aggregate transitions file");

        var calculation = File.ReadAllText(calculationFile);
        Assert.Contains("namespace Library.Lending.Domain.Tests.Generated;", calculation);
        Assert.Contains("public static class LendingCalculationExamples", calculation);
        Assert.Contains("public sealed record BorrowCopyLateFeeExamplesHoldRow(int DaysOverdue, decimal DailyRate, decimal Fee);", calculation);
        Assert.Contains("Fee: 1.5m", calculation);
        Assert.Contains("Fee: 5.25m", calculation);
        Assert.DoesNotContain('\r', calculation);
        Assert.EndsWith("}\n", calculation);

        var transitions = File.ReadAllText(transitionsFile);
        Assert.Contains("namespace Library.Lending.Domain.Tests.Generated;", transitions);
        Assert.Contains("public static class LendingAggregateTransitions", transitions);
        Assert.Contains("public static class Copy", transitions);
        Assert.Contains("public static class Hold", transitions);
        Assert.Contains("public static class Loan", transitions);
        Assert.Contains("public static readonly IReadOnlyList<string> States = [\"active\", \"returned\", \"overdue\"];", transitions);
        Assert.DoesNotContain('\r', transitions);
        Assert.EndsWith("}\n", transitions);

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path, "--check").Status);
    }

    /// <summary>Appends the per-module Domain test sync targets to the prepared project declaration.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    static void AppendDomainSyncTargets(string root) =>
        File.AppendAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            """

            sync:
            - kind: calculation-examples
              stack: dotnet
              path: apps/api/tests/Library.{Module}.Domain.Tests/Generated
              namespace: Library.{Module}.Domain.Tests.Generated
            - kind: aggregate-transitions
              stack: dotnet
              path: apps/api/tests/Library.{Module}.Domain.Tests/Generated
              namespace: Library.{Module}.Domain.Tests.Generated
            """);
}
