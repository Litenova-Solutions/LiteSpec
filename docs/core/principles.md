# Principles

**Stack:** any

**Concern:** records

Principles states the ideas that settle choices the narrower pages leave open: how the record layers relate, where names come from, and what counts as evidence. It is for readers who meet a conflict between a rule and a product need. The record layers carry the obligations; these ideas only explain them.

## Concepts

### Top-Down Writing

Intent states the promises, Behavior states how the system keeps them, Implementation builds what Behavior states, and Proof shows that the behavior holds. Each layer is written from the one above it, so a reader traces code up to the promise it keeps. Code and tests point up to the record they serve through a mark naming that record.

Nothing above Implementation comes from code: a record derived from code turns whatever exists into what was promised. The [layers page](layers.md) states the translation rules at each boundary. Claimwick writes its receipt rule in Behavior from the reimbursement promise in Intent, and the handler carries a mark naming that rule. This covers decided promises only: an undocumented habit in code stays out of the records.

### Commitments Flow Down and Facts Flow Up

A commitment made in Intent travels down through Behavior and Implementation to Proof. Facts learned from the world travel the other way: a provider behavior, a regulation, or an incident enters Intent as research or as a constraint, cited and dated, as the [layers page](layers.md) states.

What a lower record layer needs, and the upper record layer leaves unsaid, goes to the owner as a question or to the backlog board outside the repository. It slips quietly into the lower record layer at no point, as the [layers page](layers.md#raise-open-needs-as-owner-questions-or-backlog-items) states, and nothing travels up from code. Claimwick's two-day settlement observation enters as research and flows down into a deadline rule, while a missing receipt threshold goes up as an owner question. Decided commitments flow down, and cited facts flow up.

### The Spec Wins Where Intent Has Spoken

Where Intent states a promise, the record wins over the code, and code that disagrees is the defect. Where Intent is silent, working code is evidence for a question to the owner, and the answer lands in Intent first. Silence is a gap to ask about: neither a defect to delete nor a source to copy quietly.

Claimwick code that reimburses without a stated promise keeps running while its owner question is open, and code that reimburses twice against a stated once-only promise is the defect. The record wins only where Intent has spoken, and nowhere else.

### Derivation Between Records Only

One record derives from another, and none derives from code. Generic refusals derive from access, input, and the rulebooks the use case reads, and read models derive from the records they list. Derivation runs one way, from the authored source to what cites it.

Claimwick's reporting read model derives its reimbursed-expense rows from the published expense events it lists, not from the spending store. Derivation copies values only, and invents no promise the source leaves unstated.

### Declared Edges, Not Mechanism Bans

LiteSpec declares edges instead of banning mechanisms. Each edge between use cases, reactions, jobs, notifications, integration events, and external systems is declared on the record holding it, and an undeclared edge is the defect, as the [system page](system.md#declare-every-edge-between-records) states.

The effect graph holds no cycle except through domain events with a stated end condition, and no edge shares a transaction: a use case commits its own writes, and what follows runs from a reaction to the fact it raised. A project that wants stricter rules keeps them as a cited convention. Claimwick's reimbursement commits the expense and raises its fact, and reporting follows through a reaction in its own transaction. Declared edges cover record edges only, and excuse no hidden call between handlers.

### Honest Opinion

LiteSpec openly favors modules, aggregates, domain events, use cases, reactions, and jobs over other mechanisms. Those other mechanisms live in extensions, and each extension states how its mechanism composes with the core fields. A project that needs one selects the extension that holds it.

Claimwick runs its nightly erasure as a job, and a project that needs durable dispatch uses the core outbox capability. Favored mechanisms cover the core only, and block no selected extension.

### One Source for Each Fact

Each fact is authored once, in its source home: a requirement on its requirement page, a rule on its home page, a use case on its page, a term in the glossary, and stack versions in the manifest. A record repeats a fact from another record only when a reader needs it there, and a check holds each stated copy equal to its source. Completion derives from the model, and nobody types it by hand. The [model page](model.md) defines the common fields and the computed links.

The library states the bound group once in its hold rule, and `atomicity-drift` reports a use case whose `writes` differ. One source covers authored facts only, and asks no reader to chase a value across pages.

### Mechanical Proof of Boundaries

A boundary stated only in prose holds until the first change that ignores it. Structural boundaries carry mechanical proof instead: a project or package reference, compiler visibility, an architecture test, a behavior test, a permission guard, a store constraint, or a lint rule. Specifications explain the decisions that need judgment, and tools prove the constraints that need none.

A project-reference test proves Claimwick's Domain has no Infrastructure reference, and fails the build the day one appears. Mechanical proof covers enforceable boundaries only, and replaces no judgment about product choices.

### A Green Proof Layer Guarantees the Spec

A passing proof suite proves the specification only when it runs the real behavior and asserts the ending the record states. Each proving test drives its use case at the fitting boundary and takes its expected ending from the scenario, so a green run means the built product behaved as recorded. A green run that only shows agent-authored code agreeing with agent-authored assertions proves nothing about the product, because one author can bend both sides together.

Claimwick proves a submitted expense by sending the command through the real handler and repository and asserting the stored expense and the staged outbox event. A Claimwick proof that asserted only an HTTP status, stubbed the expense repository, or skipped the outbox drain would stay green while the product broke, so none of those counts toward the guarantee. The guarantee covers recorded behavior only, and excuses no missing scenario.

### Four Planes of Proof

Proof runs on four planes. The Domain plane proves a rule or refusal from explicit inputs alone, with no database, host, or mock. The Integration plane proves a command, query, reaction, or job through the real mediator and database, with background processors off and one synchronous outbox drain where a follow-on effect is the claim. The HTTP Contract plane proves routing, authentication, authorization, validation, and Problem Details through the real host. The Live plane proves probes and browser journeys against the running product.

Each plane proves only the boundary it runs at. A Domain pass shows the rule, and only a higher plane shows that the rule survives wiring, persistence, delivery, and the offered route. The [testing page](../quality/testing.md) states which plane each scenario uses, and each stack testing page states its harness. Claimwick proves the missing-receipt refusal on the Domain plane and the submitted expense on the Integration plane, then proves the submit route on the Live plane. Plane choice covers where proof runs, and prose claims cover no plane.

### Proof Provisions in One Place

The binding proof provisions live in one home, the [testing page](../quality/testing.md), so each rule is authored once:

- `litespec/quality/testing#guarantee-the-spec-with-a-green-proof-layer`
- `litespec/quality/testing#separate-the-author-from-the-oracle`
- `litespec/quality/testing#bound-proof-execution-to-the-host`

### Author and Oracle Stay Separate

The author of the code is not the oracle for its proof. The oracle is the record above the code under test: the scenario ending, the rule and its examples table, the transitions table, or a withheld case held apart from the implementation. Expected values come from that oracle and never from the code under test or from values copied out of its output, so a change in the code cannot quietly change what counts as correct.

Changing the oracle beside a code change is a specification change, and it lands with its Intent or decision record, never as test maintenance alone. The library takes each expected loan fine from the scenario examples table its rules state, so a changed fine formula fails the proof until the examples change with the rule. Separation covers expected values only, and excuses no missing proof.

### Restraint About New Machinery

Each package, project, wrapper, background process, cache, queue, or distributed pattern adds maintenance, failure modes, and concepts each later reader learns. New machinery arrives only for a current documented requirement. Preference and possible future need justify nothing.

Claimwick adds no cache until a use case names the freshness it needs, and a direction toward future scale adds none. Restraint covers machinery only, and blocks no shaping of a record that keeps a later requirement reachable.

### Future-Driven Core

Restraint keeps premature behavior and machinery out of the product, and Future-Driven Core is its other half: shape the core model, stored documents, contracts, and rulebooks now so declared directions in `.litespec/intent/directions/` arrive by adding data, a variant set, a closed value, or a new record rather than by migrating stored history or patching around hardcoded defaults.

Taking no single-variant shortcut is not building from a direction. Storing an expense amount as `Money` with its currency code, resolving per-diem rates by country and date from a rulebook, keeping the applied rate and version on each recorded fact, or identifying a submitter as a `PersonId` rather than an employee number builds no unrequested feature and adds no extra machinery. It costs one typed field or lookup now and keeps `direction/contractor-expenses` or a second country reachable without rewriting stored records. Where a current requirement and a declared direction share a mechanism, prefer the general shape and populate only the values current requirements exercise.

### Naming Boundary Intent

Boundaries are where components meet, and where future readers orient themselves. Boundary names state the business action they guard, so a newcomer places the interaction without opening either side. Generic names gather unrelated responsibility behind them with each change.

Claimwick names its payout port for submitting payouts, not a generic sender, so a reader places it without opening either side. Boundary naming covers component edges only.

### Git Is the Decision Record

A record in the repository is decided, and the pull request changing it is its review. A record nobody wants leaves the repository through deletion, and git keeps who changed what and when, so records carry no history of their own.

A Claimwick feature nobody wants leaves the repository, and its past stays in git. Git holds history only, and decides no promise the records state.

### The Specification Is Closed

The specification is closed: an agent builds what the specification states and nothing more, as the [layers page](layers.md) states. What seems missing becomes a question to the owner or a backlog item, not code. Ideas live on the backlog board outside the repository until they are specified.

A Claimwick agent that needs an unstated receipt threshold asks the owner instead of picking EUR 25. Ideas stay outside the repository until they are specified.

### Every Record Is About the Software

Each record states behavior the application performs, data it holds, a refusal it raises at runtime, infrastructure it runs on, or a limit it enforces. Goals, problems, features, research, and constraints all qualify when they translate into code, results, tests, or infrastructure. Company business stays out: it enters solely as a constraint or as dated research.

A Claimwick goal that translates into payout code and tests qualifies, while a sales target stays out. Records cover the application only.

### Completion Is Computed

What a reader asks first is how much of a thing is coded and verified. The model computes that from code, tests, and passing scenarios, and nobody types it by hand. The book shows completion first, derived from the runs.

Claimwick's book marks a use case complete when its handler exists and its scenarios pass. Computed completion covers coded and verified work only.

### Guidance States Its Strength

The specification model is strict: a record follows its schema, links resolve, and code and tests mark the records they serve, so a violation is a defect. Each provision beside the model says whether it is required, a default, or advisory, and where it applies. A check is an aid where one is cheap and sure, not the condition for a provision to exist.

Claimwick treats an unmarked handler as a defect, while an advisory naming suggestion stays guidance with or without a check. A default covers only a narrow micro-default that cannot cause structural drift, and an advisory covers only a maintainer tip. Neither carries an open-ended `Replacement:` hatch. Stated strength covers provisions only, and grades no check result by itself.

### Tools Stay Small

A command, check, generated file, or package exists while the owner approves it and something uses it. Each tool adds maintenance, failure modes, and concepts each later reader learns, so preference and possible future need justify nothing.

A Claimwick check nobody runs goes away with its command. Small tools cover approved and used tooling only, and keep no spare command for a possible future.

### Work in Progress

Each link between records holds in each run: `litespec check` blocks on reachability locally and in the pull-request check alike. Work in progress that leaves a record unreached carries a gap waiver with `expiresOn` and `closedBy`, which parks reachability for that record until the waiver expires.

A Claimwick use case with no endpoint yet stays on its branch until the endpoint lands or a gap waiver parks it. Parking covers reachability only, and excuses no broken link elsewhere.

### Everything the Records Determine Is Generated

A code artifact whose shape the records fully determine has one source in the records and one writer in the tool. `litespec sync` or compile-time generation writes it continuously and a drift check compares the output with the records, so a hand edit or a stale copy fails the check instead of shipping beside its source.

Hand-written files hold only the eight closed slots: business behavior in a partial hook, a complex projection, external wire translation, and host composition. Claimwick's EF Core configurations, read models and contract events come from records through `litespec sync`, while its submit-expense handler stays hand-written because the reimbursement behavior lives in code the records cite but do not spell out. Generation covers record-determined shape only, and hand-writes no behavior the records state.

### Every Claimed Layer Enforced to Equal Depth

A live project claims each record layer as `litespec` in `.litespec/project.yaml`, and each claimed layer carries the same two kinds of mechanical check: placement, where a file or type belongs, and invariants, what holds inside it. Domain, Application, Infrastructure, Transport, Frontend Code and Proof each carry both kinds. Folder order and visual styling never stand in for a persistence, contract, client-data or runtime behavior check.

The library enforces loan placement and loan invariants in Domain, persistence mapping and store constraints in Infrastructure, route contracts in Transport, and query keys and refusal handling in Frontend Code, with the same blocking strength in each layer. Equal depth covers claimed layers only. A live project claims every layer as `litespec`; only a records-only project carries no Implementation or Proof layer.

### Proof Across Every Stack and Boundary

A stack or boundary that executes business behavior carries executable proof of that behavior, not only proof of the layer below it. Backend domain rules prove on the Domain plane, persistence proves the stored ending through the real store, HTTP transport proves routing and refusal through the real host, background delivery proves the follow-on effect after one drain, and frontend client logic proves the rendered or queried ending in the browser. Each proof takes its expected ending from the record above the code it runs.

Claimwick proves a submitted expense through the handler, repository and outbox drain and asserts the stored expense, then proves the submit route with a mutating probe on its declared route. The library proves a loan fine from the scenario examples table and a borrow screen from its rendered refusal. Proof across stacks covers executed behavior only, and a prose citation with no executable check proves no boundary.

### Agentic-Driven Software Factory

LiteSpec is an agentic-driven software factory. Humans own business research, Intent records, product decisions, and factory standards. Parallel AI agents produce Behavior, Implementation, and Proof artifacts from those decisions.

### Handover-Ready Generated Source Code

LiteSpec manufactures the same explicit, high-cohesion DDD, CQRS, and LiteBus source code that a disciplined engineering team writes by hand. Every generated file must remain readable, navigable, and maintainable if the software factory, AI agents, and network access disappear and the repository is handed over to another team. Generated output is never compressed into opaque code-generation blobs to shrink file counts or hide repetition. Generated data carriers are standalone `sealed class` files with explicit constructors and never class primary constructors, documented `{ get; init; }` properties, XML documentation from the authored field meanings, zero nested types, and a trace mark on every file, while typed identifiers, read-model composite keys, and aggregate state base and cases stay records.

Claimwick's reimbursement use case keeps its `Inputs/`, `Outputs/`, `Definitions/` (`Audit`, `Authorization`, `Tenancy`, `Idempotency`, `Hold`), `*Validator`, `*Parser`, `*Parsed`, and endpoint contract as separate explicit files, so a developer opening the solution offline reads every LiteBus pipeline boundary at a glance. Handover readiness governs structure only, and excuses no duplicated registration or inaccurate generated code.

### One Architectural Responsibility per File

Each generated file owns one architectural concern: one pipeline policy definition, one validation stage, one parsing boundary, one contract message, or one wiring concern (`ModuleWiring`, `OutboxWiring`, `StoreConfiguration`). Repetition across explicit files is cheap for the factory to maintain and keeps cohesion high, coupling low, and ownership obvious in diffs and reviews.

### Fix Precision, Never Collapse Structure

When generated code produces compiler errors, runtime regressions, or duplicated behavior, fix the YAML schema expressiveness or the renderer's precision rather than merging files or deleting a pipeline boundary. A noisy or overlapping stage is a defect in role separation, not a reason to weaken the architecture.

If `*Validator` and `*Parser` repeat the same checks on Claimwick's submit command, sharpen each stage to its distinct LiteBus role (shape and bounds validation vs conversion into strongly-typed domain values) instead of removing `*Parser`. If `ModuleWiring` and `OutboxWiring` register the same refusal catalog twice, assign refusal registration to one file instead of merging both files into one.

Explicit folder trees, verbose semantic suffixes, and single-responsibility files are deliberate navigation surfaces for agents, not human bureaucracy. A reader finds the one file for one role by its folder and suffix, without opening neighboring files to learn a local habit.

### Closed-World Whitelist by Default

Each solution project, module folder, layer folder, file suffix, port role, and test plane sits in a closed whitelist. Only the listed projects, folders, suffixes, roles, and planes are allowed.

Anything outside the whitelist fails `dotnet build` or `litespec check` at once, with zero silent skips and zero fallback to `None`. An unrecognized shape inside a claimed root is a blocking finding, never an unclassified pass. No module root holds a `Generated/` folder, Domain `Events/`, `Exceptions/`, `States/`, and `Identifiers/` folders are flat and generated-only with zero subfolders and zero handwritten files, a `Hosts/{Host}/` folder holds only its declared capability subfolders with files only inside each subfolder, and `apps/web/src/lib/components/product/` holds one level of kebab-case feature folders with files only inside each folder.

Folder structure is a core, non-negotiable contract of the software factory in LiteSpec v7, not a guideline or suggestion, and drift from declared folders, including placing domain exceptions outside their folder or nesting types, is a hard failure.

### Sealed Generation and Eight Hand-Written Slots

Generated structural code is sealed, non-partial `*.generated.*` code. Nobody hand-edits it, suppresses it, or extends it through an unauthorized partial class. Every generated file holds standalone top-level types only, with zero nested types.

Hand-written consumer code lives only inside the eight closed slots: four explicit partial hooks (Aggregate Root Behavior, Custom Cross-Field Validation, Custom Non-Declarative Handler, and Custom Module Adapter Wiring) and four pure hand-written slots (Domain Entities, Values, Policies, and Rare Domain Services; Complex Read-Model Projections and SQL Readers; External Adapters, Migrations, and Schema Upcasters; and Custom UI Domain Widgets and Non-Declarative Proofs).

Every `DomainException` subclass exists only as a top-level, non-partial, `sealed class` generated file in `Domain/{Aggregate}/Exceptions/{Root}{Refusal}DomainException.generated.cs`. `Exceptions/` is flat and generated-only with zero subfolders, zero hand-written exception files, and zero nested or inline `*DomainException` classes inside aggregates, builders, services, value objects, or transitions. `LS1006` and `ClosedFolderDomainChecks` enforce this contract.

### One Canonical Shape per Role

Each architectural role has one canonical shape. Two coexisting ways to express one role are a defect in the factory, not flexibility.

That defect covers XML marks beside attribute marks for one role, multiple persistence modes for one project, competing test frameworks, self-declared UI generation opt-outs, open-ended `Replacement:` hatches on default rules, nested payload types beside standalone payload files, and a module-root `Generated/` folder beside the architectural homes. The factory keeps one shape, removes the other in the same change, and adds a check so the old shape cannot return. In LiteSpec v7 strict canonical naming applies with no short-name or `clrType` override flexibility, naming and folder rules stay strict and rigid, and flexibility overrides are deferred to later versions once strict baselines prove out.

## Standards

### Take Every Name from the Intent Above It

**ID:** `litespec/core/principles#take-every-name-from-the-intent-above-it`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Every layer below a record MUST carry the name that record gives an act, a name chosen for what the act does in the business.

**Rationale:** A name states what happens, so the right name comes from asking what the act really does, including how it ends. The record that states the act decides the name, and the use case, the aggregate method, the event, the permission, the route, and the screen label repeat it. A check that reports two names for one act reports drift, not the answer: the fix brings each layer to the name the intent states, and the intent changes first when its own word is wrong. A rename that only clears the check finding leaves one act with two names, as does a name kept in one layer while the others move.

**Example:** In Claimwick, finance staff send an approved expense's payout to the bank, and the bank refuses it when the company account falls short. The act is a submission, not a payment, so the use case is `submit-payout`, the method `SubmitPayout`, the event `PayoutSubmitted`, the permission `submit-payout`, and the screen button reads "Submit payout". A later command records whether the bank paid or refused.

**Reviewed for:** Does every act carry the name the record above it states in its use case, method, event, permission, route, and screen label? Compare the names of one act across its record, its handler, its endpoint, and its screen.

### End Every Effect Cycle in a Domain Event

**ID:** `litespec/core/principles#end-every-effect-cycle-in-a-domain-event`

**Strength:** required

**Applies to:** artifact: any

**Statement:** An effect graph MUST NOT hold a cycle except through a domain event with a stated end condition.

**Rationale:** A cycle with no end condition runs until something outside the records stops it, so no reader says when the work finishes. Routing each cycle through a domain event with a stated end condition names the loop and its exit in the records the graph checks.

**Checked by:** `litespec check` reports no `effect-loop-invalid` finding on the changed records.

### Share No Transaction Across an Edge

**ID:** `litespec/core/principles#share-no-transaction-across-an-edge`

**Strength:** required

**Applies to:** artifact: any

**Statement:** An edge between records MUST NOT share a transaction, so each use case commits only its own writes.

**Rationale:** An edge that shares its caller's transaction makes two use cases one unit of work: the called use case depends on a commit it never owns, a failure in either rolls back both, and neither use-case record says what it commits anymore. Running each follow-on act from a reaction to the fact the first act raised gives each use case its own commit, its own failure handling, and its own record. The schema offers no field for transaction sharing, so a record declares no shared transaction.

**Example:** Claimwick's reimbursement commits the expense and raises its reimbursed fact, and a reaction in the reporting module answers the published fact in its own transaction.

**Checked by:** `litespec check` reports `record-invalid` for an effect entry that names `sharesTransaction` or a use case that `runs` another use case; `dotnet build` reports `LS2021` for a command or event mediator held outside an endpoint, event handler, or job, and `LS2022` for an event published by user code.

### Confine Atomic Consistency to One Use Case

**ID:** `litespec/core/principles#confine-atomic-consistency-to-one-use-case`

**Strength:** required

**Applies to:** artifact: record:use-case

**Statement:** Atomic consistency MUST cover only the writes of one use case, never an edge to another record.

**Rationale:** Each edge crosses a commit boundary, so work past it fails after the caller succeeded. Atomic consistency promises one shared outcome, and that promise holds only inside the single commit a use case owns. A rule that spans two use cases is held by a state guard instead: the later act refuses until the earlier fact arrived.

**Example:** The library's hold request waits for its copy in an awaiting-copy state, and lending the copy refuses until the hold fact arrives.

**Reviewed for:** Does every atomic use case rely only on its own writes, with every rule across use cases held by a state guard? Check the consistency field and the rules it cites beside the reactions that follow.

### Keep One Authored Source

**ID:** `litespec/core/principles#keep-one-authored-source`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A consumer MUST author each fact once as its source and state it elsewhere only under a check that compares the copy with the source.

**Rationale:** One source behind each fact lands each change in one place: the source changes once, and each stated copy follows under its check. A record repeats a fact from another record only when a reader needs it there, and the check reports a copy that drifts from its source. Judgments stay computed: completion derives from the model, and nobody types it by hand.

**Reviewed for:** Does every fact on the changed pages trace to one authored source, with every stated copy equal to its source under its check? Check the changed pages against their sources and checks.

### Locate Package Versions in the Manifest

**ID:** `litespec/core/principles#locate-package-versions-in-the-manifest`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A consumer MUST resolve the standards-selected stack versions from `litespec.manifest.yaml`.

**Rationale:** The manifest is the version authority for the stacks the standards select, so each consumer resolves the same tested combination. A version pinned in prose or remembered by an agent drifts from that authority with the next manifest change. Consumer dependencies still live in package manifests and lockfiles: only the standards-selected stack versions resolve from `litespec.manifest.yaml`.

**Checked by:** `litespec check` reports `dependency-version-drift` for a package whose version differs from its manifest pin, and `stack-invalid` for a named stack the manifest does not ship.

### Compute Completion from Code and Tests

**ID:** `litespec/core/principles#compute-completion-from-code-and-tests`

**Strength:** required

**Applies to:** artifact: any; layer: implementation; trace: yes

**Statement:** A consumer MUST NOT write completion by hand, because the model computes it from code, tests, and passing scenarios.

**Rationale:** A reader's first question is how much of a thing is coded and verified. Completion typed by hand answers with a report the next commit falsifies. The [model page](model.md) defines what the model computes.

**Example:** Claimwick's book marks a use case complete when its handler exists and its scenarios pass, with the model deriving that from the runs.

**Reviewed for:** Does any record state its own completion? Compare the record fields with the completion the model computes.

### State the Strength of Every Provision

**ID:** `litespec/core/principles#state-the-strength-of-every-provision`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Every provision MUST state whether it is required, a default, or advisory and where it applies, with a default covering only a narrow micro-default that cannot cause structural drift and an advisory covering only a maintainer or reviewer tip.

**Rationale:** Strength words work only when each one means exactly one thing. An open-ended `Replacement:` hatch on a default lets each project restate a structural rule locally, so the baseline stops deciding the shape. With the strength stated, an agent tells binding from advisory without a check existing, and a check stays an aid where one is cheap and sure, not the condition for a provision to exist.

**Reviewed for:** Does every added provision state its strength and scope? Check the provisions the change adds.

### Complete Work Before Merging

**ID:** `litespec/core/principles#complete-work-before-merging`

**Strength:** required

**Applies to:** artifact: any

**Statement:** What merges MUST be complete.

**Rationale:** A branch stays incomplete, but what merges is complete. A record that stays unreached past a merge carries a gap waiver with `expiresOn` and `closedBy`, which parks reachability for that record until the waiver expires.

**Example:** A Claimwick use case with no endpoint stays on its branch until the endpoint lands, or until a gap waiver with `expiresOn` and `closedBy` parks it.

**Checked by:** `litespec check` blocks on unreached records, such as `intent-unreached` and `constraint-unreached`, in every run, locally and in the pull-request check alike.

### Add New Machinery Only for a Current Requirement

**ID:** `litespec/core/principles#add-new-machinery-only-for-a-current-requirement`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A consumer MUST add packages, projects, wrappers, background processes, caches, queues, or distributed patterns only for a current documented requirement, and never for a direction alone.

**Rationale:** Each package, project, wrapper, background process, cache, queue, or distributed pattern adds maintenance, failure modes, and concepts each later reader learns. A current use case, decision, or requirement justifies that cost by naming the activation criterion. Preference and possible future need justify nothing, so speculative machinery stays out. A direction justifies the shape of a record or a model, such as a field that keeps a later way of growing reachable, but it activates no machinery: that cost waits for the requirement that cites the direction.

**Reviewed for:** Does each added package, project, wrapper, process, cache, queue, or pattern cite a current use case, decision, or requirement? Check the added machinery beside the use cases, decisions, and requirements it cites.

### Check Declared Directions on Core Changes

**ID:** `litespec/core/principles#weigh-declared-directions-on-core-changes`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Before adding or changing a core aggregate, stored document, contract, rulebook, or decision, an author MUST weigh the product's declared directions in `.litespec/intent/directions/` so the chosen shape still holds when each touched direction arrives, or record a decision naming the limit, what reopens it, and that direction in `basedOn`.

**Rationale:** `litespec/core/intent#build-nothing-from-a-direction` and `litespec/core/principles#add-new-machinery-only-for-a-current-requirement` keep unpromised features and speculative infrastructure out of the codebase, while this rule keeps core shapes open for declared growth. Weighing directions before fixing a stored shape or contract avoids costly data migrations later without adding unrequested behavior today. When keeping a direction open is not worth its cost, recording the limit with that direction in `basedOn` (as `litespec/core/intent#cite-the-direction-a-decision-keeps-open` requires) makes the trade-off explicit and revisitable.

**Example:** Claimwick weighs `direction/contractor-expenses` when modeling expenses and stores `SubmittedBy` as a `PersonId` instead of an employee number, while adding no contractor onboarding flow until a requirement cites that direction.

**Reviewed for:** Does any new or changed core aggregate, stored document, contract, rulebook, or decision introduce an assumption that breaks a declared direction without a decision naming that direction in `basedOn`? Compare the change against the `Directions:` list printed by `litespec record rules`.

### Keep Varying Facts in Data, Not Hardcoded Assumptions

**ID:** `litespec/core/principles#keep-varying-facts-in-data-not-hardcoded-assumptions`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A core model, stored record, or contract MUST store and read facts that vary across tenants, locales, jurisdictions, currencies, time zones, or declared directions as explicit data or rulebook lookups, never as implicit single-value constants in code.

**Rationale:** Hardcoding one country, one currency, one time zone, one language, or one actor kind into code, or omitting it from stored records because the first release serves only one value, forces a stored-data migration and code rewrites when a second variant arrives. Carrying the value in a typed field, tenant property, or dated rulebook lookup (under `litespec/core/rulebooks#read-rules-by-role-and-date`) keeps stored history self-contained and lets each later variant arrive as data.

**Example:** Claimwick stores every expense amount as `Money` (minor units plus currency code) and resolves per-diem rules by country and date from `Claimwick.Travel` even while its first release operates in one country; the library records the branch identifier on each loan even when only one branch is open.

**Reviewed for:** Does the change hardcode a country, currency, language, time zone, tenant, or actor kind that a declared direction or multi-variant requirement varies, or omit it from a stored record? Inspect new constants, value objects, and stored document shapes.

### Generate Everything the Records Determine

**ID:** `litespec/core/principles#generate-everything-the-records-determine`

**Strength:** required

**Applies to:** artifact: any; layer: implementation; trace: yes

**Statement:** Every code artifact whose shape the records fully determine MUST be continuously generated and drift-checked by `litespec sync` or compile-time generation, never hand-written or scaffolded once and left to drift.

**Rationale:** A record-determined artifact written by hand drifts from the record that determines it with the next record change, and nothing reports the drift. Continuous generation keeps the record as the one authored source under `litespec/core/principles#keep-one-authored-source`, and a drift check fails the build the day the copy and the record disagree. Hand-written files hold only the eight closed slots, because the records cite that behavior without spelling out its shape.

**Example:** Claimwick generates its EF Core configurations, read models, contract events and rule tables from records through `litespec sync --check`, while the submit-expense handler is hand-written only because its record sets `customHandler: true`. The library generates its loan contract events the same way and hand-writes only the lending behavior its rules state.

**Reviewed for:** Does any hand-written file hold a shape the records fully determine, or does any generated file lack a drift check? List hand-written files beside the records that determine them and run `litespec sync --check`.

### Enforce Every Claimed Layer to Equal Depth

**ID:** `litespec/core/principles#enforce-every-claimed-layer-to-equal-depth`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Every claimed layer MUST enforce both placement and layer invariants mechanically, covering Domain, Application, Infrastructure, Transport, Frontend Code, and Proof.

**Rationale:** A layer checked only by folder order or visual styling holds until the first change that ignores it. Placement without invariants lets a correctly placed file break its layer contract, and invariants without placement let the right code live where no check expects it. Mechanical checks in each claimed layer fail the build at the boundary that broke instead of at a later layer that inherited the defect.

**Example:** The library checks loan placement and rule invariants in Domain, store mapping and uniqueness in Infrastructure, route and refusal contracts in Transport, and query invalidation and refusal handling in Frontend Code. Claimwick checks reimbursement placement and invariants in Application with the same blocking strength.

**Checked by:** `dotnet build` reports `LS2068` and `LS2069` in claimed layers within the scope each descriptor states.

### Close the Proof Loop Across Every Stack and Boundary

**ID:** `litespec/core/principles#close-the-proof-loop-across-every-stack-and-boundary`

**Strength:** required

**Applies to:** artifact: any; layer: proof; trace: yes

**Statement:** Every stack and boundary that executes business behavior MUST prove its behavior against record-derived oracles with executable checks that verify both the act and the persisted or rendered outcome.

**Rationale:** Proof of a lower layer shows that layer only: a Domain pass leaves wiring, persistence, delivery and rendering unproven, and a status-only probe leaves the stored or rendered ending unasserted. Record-derived oracles keep expected endings fixed while code moves, under `litespec/quality/testing#separate-the-author-from-the-oracle`. Verifying the act and the ending at each executed boundary - backend domain, persistence, HTTP transport, background delivery, and frontend client logic - fails the build the day any boundary stops keeping the record.

**Example:** Claimwick proves submit-expense through the real handler and repository with one outbox drain, asserts the stored expense and staged event, and probes the submit route with its declared mutating method. The library proves the loan fine from its scenario examples table and the borrow screen refusal from the rendered page.

**Checked by:** `litespec check` reports `probe-assertion-vague` for a success proof that asserts only HTTP status, and `dotnet build` reports `LS4001` for a test with no real assertion.

### Run an Agentic-Driven Software Factory

**ID:** `litespec/core/principles#run-an-agentic-driven-software-factory`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Humans MUST own business research, Intent records, product decisions, and factory standards, while AI agents produce Behavior, Implementation, and Proof artifacts from those decisions.

**Rationale:** An agent that decides Intent spends authority nobody gave it, and a human hand-writing record-determined structure pays for work the factory generates. The split puts product judgment with the owner and production volume with parallel agents. Explicit folder trees, verbose semantic suffixes, and single-responsibility files are deliberate navigation surfaces for agents: a folder and suffix name the one file for one role, so a parallel agent finds its home without reading neighboring habits. Settled by `decision/0001-v7-closed-world-agentic-factory`.

**Example:** Claimwick owners decide the reimbursement promise and the receipt threshold in Intent. Agents then write the submit-expense Behavior records, handler, endpoint, and scenario proofs from that decision. The library product follows the same split for its loan promise.

**Reviewed for:** Does each Behavior, Implementation, and Proof artifact trace to a human-owned Intent record or decision, with no agent deciding a promise, figure, or limit? Trace the changed artifacts to their Intent records.

### Close Every Whitelist by Default

**ID:** `litespec/core/principles#close-every-whitelist-by-default`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Every solution project, module folder, layer folder, file suffix, port role, and test plane MUST sit in a closed whitelist, with anything outside the whitelist failing `dotnet build` or `litespec check`.

**Rationale:** An open folder or suffix list passes one placement at a time until no reader can state where a file belongs. A closed whitelist decides placement from the path alone. The factory allows zero silent skips and zero fallback to `None`: an unrecognized file inside a claimed root raises a blocking finding on resolved symbols, types, and syntax trees, never a substring guess; the same closure keeps Domain `Events/`, `Exceptions/`, `States/`, and `Identifiers/` flat and generated-only, `Hosts/{Host}/` interiors declared and files-only, and `apps/web/src/lib/components/product/` to one kebab-case level with files only inside each folder.

Folder structure is a core, non-negotiable contract in LiteSpec v7 and drift from declared folders is a hard failure. Every `DomainException` subclass exists only as a top-level, non-partial, `sealed class` generated file in `Domain/{Aggregate}/Exceptions/{Root}{Refusal}DomainException.generated.cs` with `Exceptions/` flat and generated-only, zero subfolders, zero hand-written files, and zero nested or inline `*DomainException` classes, enforced by `LS1006` and `ClosedFolderDomainChecks`. Settled by `decision/0001-v7-closed-world-agentic-factory`.

**Example:** Claimwick adds a folder outside its module whitelist. `dotnet build` and `litespec check` fail on that folder at once, and the fix names the folder in the whitelist with its reason or moves the file into a listed folder.

**Reviewed for:** Does every project, folder, suffix, port role, and test plane in the change appear in its whitelist, with each whitelist addition naming its reason? Compare the changed paths with the whitelist each page states.

### Keep Generated Code Sealed Outside the Eight Hand-Written Slots

**ID:** `litespec/core/principles#keep-generated-code-sealed-outside-the-eight-hand-written-slots`

**Strength:** required

**Applies to:** artifact: any; layer: implementation

**Statement:** Generated structural code MUST be emitted as non-partial sealed `*.generated.*` files, with hand-written consumer code living only inside the eight closed slots.

**Rationale:** A hand-edited generated file drifts from the record that determines it, and an unauthorized partial class extends a sealed type the factory owns. The eight slots hold everything the records leave open: four explicit partial hooks (Aggregate Root Behavior, Custom Cross-Field Validation, Custom Non-Declarative Handler, and Custom Module Adapter Wiring) and four pure hand-written slots (Domain Entities, Values, Policies, and Rare Domain Services; Complex Read-Model Projections and SQL Readers; External Adapters, Migrations, and Schema Upcasters; and Custom UI Domain Widgets and Non-Declarative Proofs). Every other generated type stays sealed and non-partial, so a hand-written companion fails the build. Settled by `decision/0001-v7-closed-world-agentic-factory`.

**Example:** Claimwick sets `customHandler: true` on submit-expense, so its generated handler exposes the Custom Non-Declarative Handler hook and the hand-written handler implements that hook. Its endpoint, result, and persistence types stay sealed generated files with no companion.

**Reviewed for:** Does each hand-written file sit in one of the eight closed slots, and does each generated type outside the four partial hooks stay sealed with no hand-written companion? List hand-written files beside the eight slots.

### Allow One Canonical Shape per Role

**ID:** `litespec/core/principles#allow-one-canonical-shape-per-role`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Each architectural role MUST have one canonical shape, with any second coexisting shape for the same role removed in the same change.

**Rationale:** Two shapes for one role force each reader to learn both and each agent to guess which one applies. The second shape also splits every check into two paths, so one path drifts past the other. The defect covers XML marks beside attribute marks for one role, multiple persistence modes in one project, competing test frameworks, self-declared UI generation opt-outs, and open-ended `Replacement:` hatches on default rules. One shape everywhere lets one check cover the role. In LiteSpec v7 no short-name or `clrType` override flexibility is introduced, naming and folder rules stay strict and rigid, and flexibility overrides are deferred to later versions once strict baselines prove out. Settled by `decision/0001-v7-closed-world-agentic-factory`.

**Example:** The library keeps XML doc marks for its locked persistence marks and no attribute marks for the same role. A change adding a second mark shape waits until the change removes one shape and updates every instance in docs, schemas, templates, CLI, and analyzers.

**Reviewed for:** Does any role in the change have two coexisting shapes? List roles beside their shapes across docs, schemas, templates, CLI, and analyzers.

### Generate Handover-Ready Enterprise Source Code

**ID:** `litespec/core/principles#generate-handover-ready-enterprise-source-code`

**Strength:** required

**Applies to:** artifact: any; layer: implementation

**Statement:** Generated code MUST preserve explicit, high-cohesion, single-responsibility DDD, CQRS, and LiteBus files (`Inputs/`, `Outputs/`, `Definitions/` per policy concern, `*Validator`, `*Parser`/`*Parsed`, and separated module, outbox, and store wiring) so a human engineering team can maintain the repository offline without LiteSpec or AI tooling.

**Rationale:** Compressing distinct architectural concerns into fewer mega-files or dropping explicit LiteBus pipeline stages hides boundaries, weakens cohesion, and turns generated code into opaque tooling output. Repetition across small explicit files is cheap for the factory to produce, and when a generated file causes a defect or overlap, the fix is sharper YAML primitives or renderer precision rather than collapsing the structure, and a payload that would sit nested inside its owner becomes its own standalone `sealed class` file with its trace mark.

**Example:** Claimwick keeps separate `Audit`, `Authorization`, `Tenancy`, `Idempotency`, and `Hold` definition files beside `*Validator` and `*Parser`/`*Parsed` on `SubmitExpense`, and separates `ModuleWiring` from `OutboxWiring` while registering each refusal entry in one place only.

**Reviewed for:** Does the change keep one architectural concern per generated file without merging pipeline definitions, dropping explicit validation or parsing stages, or collapsing wiring files to reduce file count? Inspect changed renderers and generated outputs against the handover test.

## Conventions

None.

## Reference Example

This informative example demonstrates `litespec/core/principles#take-every-name-from-the-intent-above-it` and `litespec/core/principles#keep-one-authored-source`.

Finance staff send an approved Claimwick expense payout to the bank, and the bank refuses it when the company account falls short. The act is a submission, so the use case is `submit-payout`, the method `SubmitPayout`, the event `PayoutSubmitted`, and the screen button reads "Submit payout": each layer below the record carries the name the record gives the act.

The once-only reimbursement rule lives in its rule record alone. The book, the handler mark, and the scenario cite that record instead of restating it, and the check holds each stated copy equal to its source.
