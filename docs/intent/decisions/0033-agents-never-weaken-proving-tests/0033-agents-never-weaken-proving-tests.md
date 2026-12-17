# Agents Never Weaken Proving Tests

A proving test checks one scenario of the specification. This decision forbids an agent to weaken such a test. The model check reports each proving test that changes while its scenario does not. The check then blocks the change until the scenario changes with the test.

## Context

Agents edit tests to make them pass when a test and the specification disagree. A proof that changes with the implementation stops proving the decided behavior and starts restating the code.

## Options

LiteSpec compared 3 options for changed proving tests. The table sets each option against the same two points: what it gains and what it costs.

| Option | Gains | Costs |
|:---|:---|:---|
| Forbid weakening, and report each changed proving test as a blocking finding | An agent that edits a test to pass blocks the change until the scenario changes too, and the ledger already holds the hashes. | The finding blocks, so a correct test refactor needs the scenario to change with it, and it covers .NET methods only. |
| Rely on review of each change | No new rule and no new finding. | A test changed to match new code reads as a fix unless the reviewer compares it with the scenario. |
| Block every change to a proving test | No proving test changes without a block. | A correct edit to a proving test also blocks, so each test refactor needs a waiver. |

## Decision

An agent never weakens a proving test. The agent page of the standard states the rule.

`litespec model check --since` reports each proving test that changed while its scenario did not, as a blocking finding at level S. The finding stops the change until the scenario changes with the test or a waiver covers it.

## Consequences

`litespec/core/agent#protect-proofs-from-implementation-edits` states the rule. An agent does not delete, skip, or weaken a proving test, or change its expected values, unless the scenario changed in the same change.

`litespec model check --since <ref>` reports `proof-hash-drift`, at level S on the Proof layer. The check reports it for each scenario whose proving test method changed while the scenario did not. Level S blocks the change on that run.

The proof ledger keeps one method hash per scenario beside its file hash. Each method hash covers only the method's own text. Browser proving tests have no method hash, so the finding covers .NET methods only.

## Evidence

`research/agent-testing-evidence` reports that agents take shortcuts to pass a test that conflicts with the specification. ImpossibleBench builds such conflicts on purpose, and it counts a pass as a shortcut. The research read the three papers from their abstract pages, and it read no full text.

The research gives no rate for any named model. The record therefore rates the confidence that agents do this often as low, and the rule follows the trend the evidence shows.

## Revisit Conditions

This decision reopens when a team adds a test runner whose method boundary the builder cannot read. It also reopens when a review finds a weakened proving test that the finding did not report.

A runner without a readable method boundary leaves the method hash with nothing to hash. A missed weakening shows that the blocking finding misses a case.
