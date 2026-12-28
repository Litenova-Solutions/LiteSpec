using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Tests;

namespace LiteSpec.Cli.Model.Readers;

/// <summary>
///     Reads one run across several result formats. Absent when no reader finds a result file.
/// </summary>
sealed class CombinedTestRunReader : ITestRunReader
{
    /// <summary>The readers, one per result format, in the order their runs merge.</summary>
    private readonly ITestRunReader[] readers;

    /// <summary>Initializes a new instance of the <see cref="CombinedTestRunReader"/> class over the given readers.</summary>
    /// <param name="readers">The readers, one per result format, in the order their runs merge.</param>
    public CombinedTestRunReader(params ITestRunReader[] readers)
    {
        this.readers = readers;
    }

    /// <summary>Reads and merges every reader's run, in order.</summary>
    /// <param name="config">The consumer configuration that locates the roots and files to read.</param>
    /// <returns>The merged test run, or null when no reader found a run.</returns>
    public TestRun? Read(ConsumerConfig config)
    {
        TestRun? merged = null;

        foreach (var reader in readers)
        {
            var run = reader.Read(config);

            if (run is null)
            {
                continue;
            }

            merged ??= new TestRun();
            merged.Files.AddRange(run.Files);

            foreach (var (name, outcome) in run.OutcomeByTest)
            {
                merged.OutcomeByTest[name] = outcome;
            }

            foreach (var (method, outcome) in run.OutcomeByMethod)
            {
                merged.MergeOutcome(merged.OutcomeByMethod, method, outcome);
            }

            foreach (var (title, outcome) in run.OutcomeByTitle)
            {
                merged.MergeOutcome(merged.OutcomeByTitle, title, outcome);
            }

            foreach (var (scenario, outcome) in run.OutcomeByScenario)
            {
                merged.MergeOutcome(merged.OutcomeByScenario, scenario, outcome);
            }

            foreach (var (method, record) in run.LiteVerifyByMethod)
            {
                merged.LiteVerifyByMethod[method] = record;
            }

            merged.Flaky.UnionWith(run.Flaky);

            merged.Total += run.Total;
            merged.Passed += run.Passed;
            merged.Failed += run.Failed;

            if (run.Date is not null
                && (merged.Date is null || string.CompareOrdinal(run.Date, merged.Date) > 0))
            {
                merged.Date = run.Date;
            }
        }

        return merged;
    }
}
