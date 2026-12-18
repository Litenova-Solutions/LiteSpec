# Testing

**Stack:** any
**Concern:** tests

A Green Proof Layer Guarantees the Spec: a passing suite mechanically guarantees the built product satisfies the specification, and never merely shows agent-authored code agreeing with agent-authored assertions. Each stack proves its Behavior records the same way: each scenario through its narrowest fitting boundary tier, each rule through its scenarios, with expected values from the scenario Then. These are the cross-stack Proof rules, with the one mock rule and the mutation gate. Each stack testing page states how that stack runs them. The page applies to a project that claims the `proof` layer; a project that claims `proof` as `own` keeps its own test practice.

## Concepts

### Scenario Proof

A scenario states one behavior the product shows. It is written in `given`, `when`, `then`: the situation, the action, and the expected ending. A result names one way a use case ends: success, or a refusal carrying a stable code.

A test proves a scenario in three parts: it carries a proves mark naming the scenario, it drives the use case at the boundary its tier names, and it asserts the result the scenario names. A scenario points at a derived generic result where one fits.

The builder confirms the claim from the test body at that tier: a Domain unit test confirms a domain rule or refusal from explicit inputs alone, a one-hop integration test confirms a reaction or job from its trigger and its asserted effect, an HTTP contract test confirms the response through the real host, and a browser test confirms a screen scenario when its navigation reaches the route offering the use case and its assertion matches the refusal code or the result text the scenario names.

A rule claim confirms only through a scenario the same test proves. The model builder confirms each claim from the test body, and the latest test run marks it passing or failing. Test runs match results to tests by fully qualified name, so a renamed test matches nothing.

A test takes its expected values only from the Then of the scenario it proves. Expected values copied from the code under test restate what the code does, so the test passes with the code whatever the specification says. The Then of the scenario holds the expected ending, and the test asserts exactly that ending. A success proof asserts more than a status code: it asserts a result field, query state, or staged outbox event the scenario names, and a status-only assertion confirms nothing.

### Four Planes of Proof

The four planes are the Domain plane, the Integration plane, the HTTP Contract plane, and the Live plane. Each scenario is proved on the narrowest plane whose boundary can show the behavior it states. A higher plane repeats a lower proof only where the boundary itself is the claim, such as routing or delivery through the real host. The [principles page](../core/principles.md) states the same four planes as a principle.

The Domain plane runs explicit inputs alone. The Integration plane sends the message through the real mediator and database, with one outbox drain for a reaction or job effect and single-hop isolation for a use case. The HTTP Contract plane drives the endpoint through the real host. The Live plane drives probes and browser journeys against the running product. Claimwick proves the missing-receipt refusal on the Domain plane and asserts the staged expense event on the Integration plane after one drain.

### Author and Oracle Stay Separate

The oracle for a proof sits above the code under test: the scenario Then, the rule examples, the aggregate transitions, or a withheld case. A test takes expected values only from that oracle. Values copied from the code under test, or from running it once and recording its output, make the test pass with the code whatever the specification says.

An agent does not satisfy a proof gate by writing both sides of it. Skipping outbox delivery, stubbing own repositories or handlers, asserting a constant, probing a mutating command read-only, or citing a rule identifier in prose without an executable check leaves the oracle untested. The library reads each expected fine from its synced scenario examples, so the proof fails when the calculation changes until the examples change with a decision record.

### Bounded Proof Execution

Proof stays fast enough to run on every change by bounding its cost to the host. One migrated template database serves the run: PostgreSQL tests clone the template per test class or test, and SQLite tests copy the migrated file with `Pooling=False` so one test file closing never clears a shared pool. Background processors stay disabled during deterministic runs, and parallel execution stays within the CPU and memory the host has, never a container, host, or fresh database per test.

Waiting stays deterministic. A reaction or job effect appears through one synchronous outbox drain, a retry through envelope redelivery, and a time rule through a manual clock advance, never through polling loops or sleep waits. Claimwick clones its migrated SQLite template per integration test class and drains once, so the same proof observes the same delivery on every run.

### Protected Proofs

Proofs stay protected from casual edits: an agent that changes code leaves each proving test unchanged unless its scenario changed in the same change. A scenario with no proving test is recorded as a gap waiver with its reason, exit, closing records, and expiry date. Project size decides how much scenario coverage the project owes: at large, each use case carries at least one scenario, and at either size each recorded scenario carries a passing proof at the narrowest fitting tier, from Domain inputs for a rule or refusal to a played browser journey for a screen, and each stack testing page names the test projects its tiers run in.

Line and branch numbers serve as review input, with no value treated as sufficient. Mutation results on changed lines form the gate instead, as the standard below states.

A scenario whose expectations changed beside implementation code with no Intent or decision change in the same change is `scenario-expectation-drift`, and `litespec model check` reports it instead of confirming the weakened proof. Restoring the expectation, or recording the specification change in Intent first, closes the finding.

## Standards

### Prove Each Scenario Through the Public Boundary

**ID:** `litespec/quality/testing#prove-each-scenario-through-the-public-boundary`

**Strength:** required

**Statement:** Each scenario MUST be proved by a test carrying its proves mark, driving its use case at the narrowest fitting boundary tier, and asserting the result the scenario names.

**Rationale:** A scenario states one behavior the product shows, and the proves mark is the test claim that it shows it. The plane decides what driving the use case means: explicit inputs on the Domain plane, the mediator message or trigger plus one outbox drain against the real database on the Integration plane, the endpoint through the real host on the HTTP Contract plane, and the offered route on the Live plane. A test reaching past its tier boundary proves nothing at any tier. The assertion names the result: the success fields for a success, the refusal code for a refusal.

**Example:** A Domain test for submitting an expense without a receipt carries the mark for `scenario/submit-expense.submitting-without-a-receipt-is-refused` and asserts `spending.receipt-missing` from explicit inputs alone. An integration test for submitting with a receipt builds the submit-expense message, sends it through the mediator against the real database, drains the outbox, and asserts the submitted expense. A browser test for the same scenario opens the submit route and asserts the refusal the scenario names. In each case the mark names the scenario, and the model builder confirms the claim from the test body at its tier.

**Checked by:** `dotnet build` reports `LS4001` for a test with no assertion, `LS4002` for a scenario phase doing work its role excludes, `LS4003` for a `When` phase executing more than one proved act, `LS4004` for a test constructing or resolving a handler or repository directly, `LS4005` for a scenario test accessing a persistence context directly, `LS4006` for a test polling or sleeping instead of draining deterministically, and `LS4007` for a tautological or negated refusal assertion.

### Use One Mock Rule for Every Stack

**ID:** `litespec/quality/testing#use-one-mock-rule-for-every-stack`

**Strength:** required

**Statement:** A test MUST substitute only what the code under test does not own and what is not deterministic, and never the code's own repositories, handlers, or modules.

**Rationale:** Each substitute replaces behavior the test runs nowhere with its author guess. A test that stubs its own repositories, handlers, or modules proves the guess instead of the code. A substitute belongs only where the code under test reaches nothing real: an outside provider it controls nowhere, another deployable it calls over the network such as the API a frontend calls, or a value that changes between runs such as the clock or randomness.

**Example:** To test payment, the test substitutes the card provider and a fixed clock, and runs the expense handler against the real expense repository. A Claimwick web component test answers its API calls with network mocks generated from the published API document.

**Reviewed for:** Does any test double replace the project's own repositories, handlers, modules, or generated contract types instead of an outside provider or a non-deterministic value? Look at each test double and the mocks each test file imports.

### Guarantee the Spec with a Green Proof Layer

**ID:** `litespec/quality/testing#guarantee-the-spec-with-a-green-proof-layer`

**Strength:** required

**Statement:** A green proof suite MUST mechanically guarantee that the built product satisfies the specification, never merely that agent-authored code agrees with agent-authored assertions.

**Rationale:** A proof earns its pass only by running the real behavior the scenario claims and asserting the ending the scenario states. Skipping outbox delivery, stubbing own repositories or handlers, asserting a constant tautology, reading a mutating command with a read-only probe, or citing a rule identifier in prose without an executable check all pass while the product breaks. Each shortcut fails a check beside this rule, so the suite rejects the proof instead of confirming it.

**Example:** Claimwick proves a submitted expense on the Integration plane by sending the command through the real handler and repository, draining the outbox once, and asserting the stored expense and staged event. A Claimwick proof that asserted only HTTP 200, stubbed the expense repository, or probed the submit route read-only would stay green while reimbursement broke, so the model treats each version as unproved.

**Checked by:** `litespec model check` reports `then-assertion-vague` for a success proof asserting only a status code, `probe-verb-drift` and `probe-path-unknown` for a probe that does not invoke the declared use case on its declared route, and `scenario-expectation-drift` for expectations changed beside code with no Intent or decision change; `dotnet build` reports `LS4001` for a test with no real assertion, `LS4004` for direct handler or repository access, and `LS4007` for a tautological assertion.

### Separate the Author from the Oracle

**ID:** `litespec/quality/testing#separate-the-author-from-the-oracle`

**Strength:** required

**Statement:** Each proof MUST take its expected values from the scenario, rule, synced examples or transitions, or withheld case above the code under test, and never from that code or its observed output.

**Rationale:** Expected values copied from the implementation restate what the code does, so the test passes with the code whatever the specification says. An oracle recorded apart from the code stays fixed while the code moves: the scenario Then for a result, the examples table for a calculation, the transitions table for a lifecycle, and withheld cases for money-risk rules. Changing the oracle beside the code is a specification change, and it lands with its Intent or decision record or the change reads as expectation drift.

**Example:** The library calculates a loan fine from the rulebook rate its scenario examples state. The test reads each expected amount from the synced examples table, so editing the fine formula without the examples fails the proof, and editing both together without a decision record reports `scenario-expectation-drift`.

**Checked by:** `litespec model check` reports `scenario-expectation-drift` for expectations changed beside implementation code with no Intent or decision change, and `withheld-execution-missing` for money-risk rules with no configured withheld suite or structured cases; `dotnet build` reports `LS4007` for a tautological or negated refusal assertion.

### Bound Proof Execution to the Host

**ID:** `litespec/quality/testing#bound-proof-execution-to-the-host`

**Strength:** required

**Statement:** Proof execution MUST stay fast and bounded to the host CPU and memory, with test isolation from cloned state and deterministic delivery instead of fresh infrastructure and waiting loops.

**Rationale:** Verification accelerates iteration only when the suite runs in seconds on the machine at hand. One migrated template database serves the run: PostgreSQL tests clone the template, SQLite tests copy the migrated file with `Pooling=False`, background processors stay disabled during deterministic runs, a use-case test proves one hop and drains the outbox synchronously where a follow-on effect is the claim, and parallel execution stays within the CPU and memory the host has. Polling, sleeping, and a container or host per test buy no proof and cost the run its speed.

**Example:** Claimwick integration tests clone one migrated SQLite template per test class with `Pooling=False`, disable background processors, and drain once, so a reaction proof observes the same delivery on every run with no polling loop and no container start.

**Checked by:** `dotnet build` reports `LS4006` for a test that polls or sleeps instead of draining the outbox deterministically.

### Refuse Surviving Mutants on Changed Lines

**ID:** `litespec/quality/testing#refuse-surviving-mutants-on-changed-lines`

**Strength:** required

**Statement:** Each change MUST pass the recorded mutation threshold over its changed lines, starting at zero surviving mutants, with each equivalent mutant recorded as a lasting waiver covering the mutation finding.

**Rationale:** Mutation testing seeds small faults into the changed lines and runs the suite against them. Each killed mutant is a fault the tests catch, and each survivor is a fault they miss. The gate counts survivors on changed lines only, so each change arrives proven.

**Example:** A change touching the receipt check runs mutation over those lines with the scenario suite. Survivors at or below the recorded threshold let the change land, and the rest send the change back for a stronger assertion, or into a waiver when the mutant is equivalent.

**Reviewed for:** Did any change land with survivors above the recorded threshold and no covering waiver? Look at the mutation report beside the waiver records.

## Conventions

None.
