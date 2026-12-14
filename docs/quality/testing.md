# Testing

**Stack:** any
**Concern:** tests

Each stack proves its Behavior records the same way: each scenario through its narrowest fitting boundary tier, each rule through its scenarios, with expected values from the scenario Then. These are the cross-stack Proof rules, with the one mock rule and the mutation gate. Each stack testing page states how that stack runs them. The page applies to a project that claims the `proof` layer; a project that claims `proof` as `own` keeps its own test practice.

## Concepts

### Scenario Proof

A scenario states one behavior the product shows. It is written in `given`, `when`, `then`: the situation, the action, and the expected ending. A result names one way a use case ends: success, or a refusal carrying a stable code.

A test proves a scenario in three parts: it carries a proves mark naming the scenario, it drives the use case at the boundary its tier names, and it asserts the result the scenario names. A scenario points at a derived generic result where one fits.

The builder confirms the claim from the test body at that tier: a Domain unit test confirms a domain rule or refusal from explicit inputs alone, a one-hop integration test confirms a reaction or job from its trigger and its asserted effect, an HTTP contract test confirms the response through the real host, and a browser test confirms a screen scenario when its navigation reaches the route offering the use case and its assertion matches the refusal code or the result text the scenario names.

A rule claim confirms only through a scenario the same test proves. The model builder confirms each claim from the test body, and the latest test run marks it passing or failing. Test runs match results to tests by fully qualified name, so a renamed test matches nothing.

A test takes its expected values only from the Then of the scenario it proves. Expected values copied from the code under test restate what the code does, so the test passes with the code whatever the specification says. The Then of the scenario holds the expected ending, and the test asserts exactly that ending.

### Protected Proofs

Proofs stay protected from casual edits: an agent that changes code leaves each proving test unchanged unless its scenario changed in the same change. A scenario with no proving test is recorded as a gap waiver with its reason, exit, closing records, and expiry date. Project size decides how much scenario coverage the project owes: at large, each use case carries at least one scenario, and at either size each recorded scenario carries a passing proof at the narrowest fitting tier, from Domain inputs for a rule or refusal to a played browser journey for a screen. LightBDD-style acceptance classes stay optional at both sizes, and each stack testing page names the test projects its tiers run in.

Line and branch numbers serve as review input, with no value treated as sufficient. Mutation results on changed lines form the gate instead, as the convention below states.

## Standards

### Prove Each Scenario Through the Public Boundary

**ID:** `litespec/quality/testing#prove-each-scenario-through-the-public-boundary`

**Strength:** required

**Statement:** Each scenario MUST be proved by a test carrying its proves mark, driving its use case at the narrowest fitting boundary tier, and asserting the result the scenario names.

**Rationale:** A scenario states one behavior the product shows, and the proves mark is the test claim that it shows it. The tier decides what driving the use case means: explicit inputs for a domain rule or refusal, the mediator message against the real database for a command or query, the trigger plus one outbox drain for a reaction or job, the endpoint through the real host for an HTTP contract, and the offered route for a screen. A test reaching past its tier boundary proves nothing at any tier. The assertion names the result: the success fields for a success, the refusal code for a refusal.

**Example:** A Domain test for submitting an expense without a receipt carries the mark for `scenario/submit-expense.submitting-without-a-receipt-is-refused` and asserts `spending.receipt-missing` from explicit inputs alone. An integration test for submitting with a receipt builds the submit-expense message, sends it through the mediator against the real database, drains the outbox, and asserts the submitted expense. A browser test for the same scenario opens the submit route and asserts the refusal the scenario names. In each case the mark names the scenario, and the model builder confirms the claim from the test body at its tier.

**Reviewed for:** Does every scenario have a proving test with its mark, a call at its fitting tier, and a passing run? Look at the book beside the test bodies.

### Use One Mock Rule for Every Stack

**ID:** `litespec/quality/testing#use-one-mock-rule-for-every-stack`

**Strength:** required

**Statement:** A test MUST substitute only what the code under test does not own and what is not deterministic, and never the code's own repositories, handlers, or modules.

**Rationale:** Each substitute replaces behavior the test runs nowhere with its author guess. A test that stubs its own repositories, handlers, or modules proves the guess instead of the code. A substitute belongs only where the code under test reaches nothing real: an outside provider it controls nowhere, another deployable it calls over the network such as the API a frontend calls, or a value that changes between runs such as the clock or randomness. Settled by decision/0032-one-mock-rule-for-every-stack.

**Example:** To test payment, the test substitutes the card provider and a fixed clock, and runs the expense handler against the real expense repository. A Claimwick web component test answers its API calls with network mocks generated from the published API document.

**Reviewed for:** Does any test double replace the project's own repositories, handlers, modules, or generated contract types instead of an outside provider or a non-deterministic value? Look at each test double and the mocks each test file imports.

## Conventions

### Refuse Surviving Mutants on Changed Lines

**ID:** `litespec/quality/testing#refuse-surviving-mutants-on-changed-lines`

**Strength:** default

**Default:** Gate each change on the project's recorded mutation threshold over its changed lines, starting at zero surviving mutants; each equivalent mutant is recorded as a lasting waiver covering the mutation finding.

**Replacement:** A project records its own mutation threshold and gate in its testing documentation.

**Rationale:** Mutation testing seeds small faults into the changed lines and runs the suite against them. Each killed mutant is a fault the tests catch, and each survivor is a fault they miss. The gate counts survivors on changed lines only, so each change arrives proven.

**Example:** A change touching the receipt check runs mutation over those lines with the scenario suite. Survivors at or below the recorded threshold let the change land, and the rest send the change back for a stronger assertion, or into a waiver when the mutant is equivalent.

**Reviewed for:** Did any change land with survivors above the recorded threshold and no covering waiver? Look at the mutation report beside the waiver records.
