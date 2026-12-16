namespace LiteSpec.Cli.Model.Tests;

/// <summary>One acceptance scenario and what it claims.</summary>
sealed record CodeScenarioTest(
    string Name,
    string Class,
    string File,
    int Line,
    IReadOnlyList<string> Claims,
    IReadOnlyList<ScenarioStep> Steps,
    IReadOnlyList<string> Codes,
    IReadOnlyList<int> Statuses,
    IReadOnlySet<string> Identifiers,
    IReadOnlyList<string> Routes,
    IReadOnlyList<string> AssertedCodes,
    bool HasAssertion,
    IReadOnlySet<string> CreatedTypes,
    IReadOnlySet<string> ResolvedServices,
    IReadOnlySet<string> StaticCalls)
{
    /// <summary>
    ///     Gets the hash of the test method's own text, its attributes and body, with line endings normalised,
    ///     so an edit elsewhere in its file leaves it unchanged. The proof ledger records it per scenario.
    /// </summary>
    public string MethodHash { get; init; } = "";

    /// <summary>
    ///     Gets the transitive hash covering the test method plus every same-file and base-class helper it reaches,
    ///     so weakening a helper triggers proof-hash-drift.
    /// </summary>
    public string TransitiveHash { get; init; } = "";

    /// <summary>Gets the command or query type names actually passed to a dispatch/send/query invocation.</summary>
    public IReadOnlySet<string> DispatchedTypes { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Gets the route literals actually passed to HTTP request invocations (excluding unused constants).</summary>
    public IReadOnlyList<string> RequestedRoutes { get; init; } = [];

    /// <summary>Gets a value indicating whether the test contains a non-empty, non-tautological assertion.</summary>
    public bool HasNonTrivialAssertion { get; init; } = true;

    /// <summary>Gets a value indicating whether the test asserts at least one observable value beyond an HTTP status code.</summary>
    public bool HasNonStatusAssertion { get; init; } = true;

    /// <summary>Gets refusal codes appearing inside negated assertions (such as Assert.NotEqual).</summary>
    public IReadOnlySet<string> NegatedCodes { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Gets a value indicating whether the test invokes a deterministic outbox drain or single-hop delivery.</summary>
    public bool UsesOutboxDrain { get; init; }

    /// <summary>Gets a value indicating whether the test redelivers or requeues a real captured outbox envelope.</summary>
    public bool UsesEnvelopeRedelivery { get; init; }

    /// <summary>Gets a value indicating whether the test advances or sets a manual clock.</summary>
    public bool UsesClockAdvance { get; init; }

    /// <summary>Gets a value indicating whether the test inspects or asserts a dead-lettered outbox envelope.</summary>
    public bool AssertsDeadLetter { get; init; }

    /// <summary>Gets a value indicating whether the test binds to synced CalculationExamples data.</summary>
    public bool UsesSyncedExamples { get; init; }

    /// <summary>Gets a value indicating whether the test binds to synced AggregateTransitions data.</summary>
    public bool UsesSyncedTransitions { get; init; }

    /// <summary>Gets a value indicating whether the test uses the synced Given/When/Then scenario harness phases.</summary>
    public bool HasScenarioHarnessPhases { get; init; }

    /// <summary>Gets the proof plane declared on each proves mark keyed by bare record identifier.</summary>
    public IReadOnlyDictionary<string, string> ClaimPlanes { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);
}
