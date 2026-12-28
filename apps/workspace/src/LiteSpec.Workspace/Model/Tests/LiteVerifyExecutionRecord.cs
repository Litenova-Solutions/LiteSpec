namespace LiteSpec.Cli.Model.Tests;

/// <summary>Structured execution metadata captured for one LiteVerify verification item.</summary>
/// <param name="Id">The stable LiteVerify descriptor identifier.</param>
/// <param name="Kind">The verification primitive kind (<c>Test</c>, <c>Property</c>, <c>Simulation</c>, or <c>Theorem</c>).</param>
/// <param name="IsolationMode">The fixture isolation mode (<c>Savepoint</c>, <c>ClonedDatabase</c>, <c>TableReset</c>, or <c>ReadOnly</c>).</param>
/// <param name="FixtureType">The simple fixture type name, or null when no fixture was leased.</param>
/// <param name="Runs">The number of property cases or simulation runs executed.</param>
/// <param name="MaxSteps">The logical step budget for simulations.</param>
/// <param name="RootSeed">The hexadecimal root seed when applicable.</param>
/// <param name="Outcome">The exact LiteVerify terminal outcome (<c>Passed</c>, <c>Failed</c>, <c>Skipped</c>, <c>Falsified</c>, or <c>Refuted</c>).</param>
/// <param name="ShrinkSteps">Number of counterexample shrink steps performed on falsification.</param>
/// <param name="CounterexampleCount">Number of SMT counterexample variable assignments on refutation.</param>
/// <param name="DurationMs">Wall-clock execution duration in milliseconds.</param>
sealed record LiteVerifyExecutionRecord(
    string Id,
    string Kind,
    string IsolationMode,
    string? FixtureType,
    int Runs,
    int MaxSteps,
    string? RootSeed,
    string Outcome,
    int ShrinkSteps,
    int CounterexampleCount,
    double DurationMs);
