namespace LiteSpec.Cli.Model.Proof;

/// <summary>One scenario's recorded proof: the commit its last passing run was read at, that run's outcome, the run, and the proof plane the confirming test proved at.</summary>
/// <param name="Commit">The source commit the passing run was read at, empty when the consumer is not a git checkout.</param>
/// <param name="Outcome">The outcome at the last passing run, as the test run writes it.</param>
/// <param name="Run">The run identity that recorded the commit.</param>
/// <param name="TreeHash">The digest of the git tree and the touched code and test paths at the run, or empty when the ledger recorded none.</param>
/// <param name="Plane">The proof plane of the confirming proves mark, one of domain, integration, http, or live, or null for a bare proves mark or a ledger entry written before planes.</param>
sealed record ProofEntry(string Commit, string Outcome, string Run, string TreeHash = "", string? Plane = null);
