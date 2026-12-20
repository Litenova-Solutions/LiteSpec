using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.RecordEditing;

/// <summary>Parallel <c>litespec new</c> runs cannot overwrite each other, and parallel appends cannot lose an update.</summary>
public sealed class AtomicCreateTests
{
    const string UseCase = "use-case/lending.borrow-copy";

    /// <summary>The use-case record page of the small fixture.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <returns>The absolute use-case file path.</returns>
    static string UseCasePage(string root) =>
        Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");

    /// <summary>Two parallel runs for one requirement: one writes it, the other reports the identifier taken, and the file stands once.</summary>
    /// <proves>litespec/core/model#scaffold-pages-and-reserve-identifiers</proves>
    /// <returns>A task that completes when both parallel runs finish.</returns>
    [Fact(DisplayName = "parallel new for one requirement writes it once")]
    public async Task ParallelNewSameRequirementHasOneWinner()
    {
        using var fixture = ModelFixture.Prepare("small");

        var first = Task.Run(() => TestCli.Run("record", "new", "requirement", "atomic-probe", "--root", fixture.Path));
        var second = Task.Run(() => TestCli.Run("record", "new", "requirement", "atomic-probe", "--root", fixture.Path));
        var results = await Task.WhenAll(first, second);

        Assert.Equal([0, 2], results.Select(result => result.Status).Order().ToArray());
        var page = Path.Combine(fixture.Path, ".litespec", "intent", "requirements", "atomic-probe", "atomic-probe.yaml");
        Assert.Contains("requirement/atomic-probe", File.ReadAllText(page), StringComparison.Ordinal);
    }

    /// <summary>Two parallel decision runs take distinct numbers from the one sequence.</summary>
    /// <proves>litespec/core/model#scaffold-pages-and-reserve-identifiers</proves>
    /// <returns>A task that completes when both parallel runs finish.</returns>
    [Fact(DisplayName = "parallel new decision runs take distinct numbers")]
    public async Task ParallelNewDecisionGetsDistinctNumbers()
    {
        using var consumer = TestCli.Temp("new-decision-parallel");
        File.WriteAllText(Path.Combine(consumer.Path, ".litespec/project.yaml"), "{}");

        var first = Task.Run(() => TestCli.Run("record", "new", "decision", "alpha-probe", "--root", consumer.Path));
        var second = Task.Run(() => TestCli.Run("record", "new", "decision", "beta-probe", "--root", consumer.Path));
        var results = await Task.WhenAll(first, second);

        Assert.All(results, result => Assert.Equal(0, result.Status));
        var decisions = Path.Combine(consumer.Path, ".litespec", "intent", "decisions");
        var folders = Directory.GetDirectories(decisions);
        Assert.Equal(2, folders.Length);
        Assert.Equal(
            ["0001", "0002"],
            folders.Select(folder => Path.GetFileName(folder)[..4]).Order().ToArray());
    }

    /// <summary>Two parallel appends of different results both land in the use-case file.</summary>
    /// <proves>litespec/core/model#scaffold-pages-and-reserve-identifiers</proves>
    /// <returns>A task that completes when both parallel runs finish.</returns>
    [Fact(DisplayName = "parallel appends both land in the use-case file")]
    public async Task ParallelAppendsBothLand()
    {
        using var fixture = ModelFixture.Prepare("small");
        var page = UseCasePage(fixture.Path);

        var first = Task.Run(() => TestCli.Run(
            "record", "new", "result", UseCase, "renewed", "--outcome", "success", "--root", fixture.Path));
        var second = Task.Run(() => TestCli.Run(
            "record", "new", "result", UseCase, "copy-on-loan", "--outcome", "refusal", "--code", "lending.copy-on-loan", "--root", fixture.Path));
        var results = await Task.WhenAll(first, second);

        Assert.All(results, result => Assert.Equal(0, result.Status));
        var after = File.ReadAllText(page);
        Assert.Equal(1, CountOccurrences(after, "result/borrow-copy.renewed"));
        Assert.Equal(1, CountOccurrences(after, "result/borrow-copy.copy-on-loan"));
    }

    /// <summary>Two parallel appends of one result: one lands it, the other reports the identifier taken, and the entry stands once.</summary>
    /// <proves>litespec/core/model#scaffold-pages-and-reserve-identifiers</proves>
    /// <returns>A task that completes when both parallel runs finish.</returns>
    [Fact(DisplayName = "parallel duplicate appends land the entry once")]
    public async Task ParallelDuplicateAppendHasOneWinner()
    {
        using var fixture = ModelFixture.Prepare("small");
        var page = UseCasePage(fixture.Path);

        var first = Task.Run(() => TestCli.Run(
            "record", "new", "result", UseCase, "renewed", "--outcome", "success", "--root", fixture.Path));
        var second = Task.Run(() => TestCli.Run(
            "record", "new", "result", UseCase, "renewed", "--outcome", "success", "--root", fixture.Path));
        var results = await Task.WhenAll(first, second);

        Assert.Equal([0, 2], results.Select(result => result.Status).Order().ToArray());
        Assert.Equal(1, CountOccurrences(File.ReadAllText(page), "result/borrow-copy.renewed"));
    }

    /// <summary>Counts the needle's non-overlapping occurrences in the text.</summary>
    /// <param name="text">The file text to search.</param>
    /// <param name="needle">The entry identifier to count.</param>
    /// <returns>The occurrence count.</returns>
    static int CountOccurrences(string text, string needle)
    {
        var count = 0;
        var index = 0;

        while ((index = text.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += needle.Length;
        }

        return count;
    }
}
