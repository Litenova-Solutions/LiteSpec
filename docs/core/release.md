# Product Release

**Stack:** any

**Concern:** operations

A product release is the verified behavior a team ships as one immutable artifact, a build output left unchanged after it is made. This page states what each release runs, what its record holds, and what its verification report shows. It is for the team cutting a release, and for the reviewer judging whether the evidence supports it. A project selecting the [Delivery extension](../ext/delivery.md) adds that extension's deployment and rollback rules on top.

## Concepts

### The Release Gate

A release passes its gate when its blocking checks are green, its scenarios are verified, and every waiver it relies on is live. Whether a finding blocks follows its level: a G finding blocks, an S finding blocks where the reader producing it is qualified, and an R finding blocks nothing. There is no advisory level: `litespec model check` prints findings that block, and `litespec model review` reports the prose quality a person weighs.

`litespec model check --release` makes `reader-missing` block for a claimed layer, so running that command applies the gate. Under `--release`, a claimed layer whose reader is missing or failing blocks, since the gate judges no evidence a reader it trusts failed to read. A project selecting the [Delivery extension](../ext/delivery.md) adds its formal readiness gate, deployment, and rollback rules on top of this gate.

Completion is computed from proof: code exists, tests exist, and scenarios pass. The builder computes it on every run, nobody types it, and the book leads with it.

### How Readers Earn Trust

A stack reader is qualified by fixtures: a known good tree it passes and a known bad tree where it reports each planted defect. The fixtures prove the reader sees what it claims before it blocks any change. The .NET reader passes the clean tree and reports the planted undeclared write before its S findings block.

A qualified reader gates its scope with S checks. Where the reader is unqualified, the same checks report without blocking, so an unproven reader blocks no release on findings it fails to prove, and passes no release whose defects it fails to see.

### Verified Behavior and Flow Evidence

A use case is coded when its handler exists, and verified when every one of its scenarios has a passing proof through the public boundary, as the [model page](model.md) states.

A flow test proves connected use cases producing one observable product outcome through the deployed public boundary. It catches the wiring, permission, and data defects narrower suites miss, since those defects live where use cases meet, not inside any one of them.

### What a Release Change Runs

Each changed boundary selects the checks written for it. A change touching several boundaries runs every check each one selects, since each boundary carries failures the others miss.

| Changed boundary | Checks the change runs |
|:---|:---|
| Backend | The release build and the backend test suites |
| Frontend | Frozen installation, lint, type checking, tests, and the production build |
| Flow | Its flow tests through the deployed boundary |
| Intent or Behavior | G checks with the book |
| Extension | The verification its extension states |

### The Release Record

Each release creates one release record for its immutable artifact. The record names the source commit and the immutable artifact reference, and lists the included flows, use cases, and extensions. It stays non-authoritative: specifications own behavior and scenarios, so the record links outward instead of restating them. Release records live under `.litespec/releases/` unless the project records another location. One release record binds every result to the exact output it proves, so each artifact carries its own evidence, and one reader judges one release from one page. A project selecting the [Delivery extension](../ext/delivery.md) adds the evidence and operating readiness lists that extension states.

### The Verification Report

Each change ships with a verification report beside it: the exact commands run, their outcomes, the evidence scope, skipped checks with reasons, generated differences, scope limits, and covered use cases. The report tells a reader precisely what the evidence covers and what it leaves out.

Before the first production release, the consumer keeps a readiness record instead, with dated rehearsals, green gates, and a backup and restore rehearsal. A release record binds evidence to one artifact, and a product with no artifact yet has nothing to record in one.

Accepted debt lives as a gap waiver with an expiry date, an exit, and closing records. Its findings stay covered until the date, and `waiver-expired` reports after it. The [waivers page](waivers.md) states the waiver shape. Governance is a group of records beside the four record layers, not a fifth layer.

### The Adopted LiteSpec Release

A consumer adopts one LiteSpec release by installing the `LiteSpec.Cli` tool package at that release version and recording the same version in `reviewedLiteSpecVersion`. The two move together: the tool carries the manifest, schemas, docs, and templates the version names, and the recorded version says which contract the project reviewed.

Each LiteSpec release publishes the tool package and the site at the release version together. A consumer upgrades by changing the tool version and `reviewedLiteSpecVersion` together, after reading the contract the new release states. This model governs LiteSpec itself. A consumer product has its own users, so its API compatibility, migration, deprecation, and rollback provisions still apply.

### Release Access and Blockers

Restricted release paths carry authentication and authorization. Restricted behavior without authentication accepts callers nobody identified, and without authorization it accepts actions nobody permitted. Both decisions call for a trusted identity and a declared permission before the behavior ships.

A release settles every expired waiver and every external claim it depends on, or excludes the affected behavior from every owning record. An expired waiver is a promise past its date, and an unverified external claim behind released behavior is a promise with unsettled terms: a provider fact, a law text, or a term nobody rechecked. Settling each one, or excluding the affected behavior, keeps the Intent and release records agreeing on what shipped. `waiver-expired` reports every expired waiver.

Generated application contracts stay deterministic: no timestamps, machine paths, or nondeterministic ordering. Deterministic output keeps contract diffs reviewable, so a reviewer sees the changes that matter.

### How Stored Documents Stay Readable After Launch

A live product changes after launch: fields are added and renamed, routes move, permissions tighten, and modules grow until they split. The product keeps no compatibility layer between its own releases unless a reviewed step states one: a redirect, a converter window, or dual-version serving. Each change keeps old data readable and old addresses reachable by explicit steps the team reviews, not by hidden fallbacks.

Marten stores each aggregate root as document JSON, and EF Core stores the aggregate shape in a hybrid row's JSON document column. A code change rewrites neither form already on disk. Schema objects and stored JSON are two different things: the store applies reviewed migrations for tables, columns, indexes, and triggers, while old JSON stays as written until the code reads it. The [persistence page](backend-persistence.md) states the split and the provision `litespec/core/backend-persistence#evolve-stored-document-contracts-explicitly`.

A new optional field reads as missing on old rows, so the reader supplies its default. Claimwick adds an optional receipt note to its expense aggregate with a default old rows read as empty. A renamed field reads under two names for one release window, so a converter or an upcaster maps the old name to the new shape before deserialization finishes. Claimwick renames a flat amount field into a money value with its currency, and a converter reads both the old number and the new object during the release window.

A frozen JSON snapshot per aggregate root and outbox envelope, recorded at each consumer release, proves the mapping: the build deserializes every prior snapshot through the real serializer or JSON converter and fails when a change breaks a stored form without a registered step.

### How Routes Stay Stable After Launch

People save links, and other systems link to public addresses. A route move keeps the old address as a permanent redirect for at least one retention window, and the sitemap names the new address as the canonical one. The [information architecture page](ui-ia.md) states the sitemap and the jobs table each route is checked against.

A redirect names its source, its target, and its reason in one reviewed list, so a later cleanup removes the entries no traffic uses alone. The Claimwick expense detail keeps `/expenses/{id}` as its canonical address, and an older `/expense/{id}` address redirects to it with a permanent status until the access logs show no use.

### How Permission Tightening Rolls Out

Permissions name what a role does, and use cases declare the one grant they need. Adding a permission starts in audit mode: the pipeline logs which callers the new rule refuses while still allowing them, so the team sees the affected roles before enforcement starts. Tightening an existing permission follows the same path: log first, then enforce, with a named owner for each affected role. Claimwick tightens the approve-expense grant to managers in one workspace, logs the employees the new rule refuses for one week, updates their role assignments, and then enforces the rule.

The [access page](access.md) states actors, roles, permissions, and entry points. A permission change lists each affected role, the use cases declaring its grant, and the migration for existing assignments, so no active employee or manager loses access on deploy.

### How Modules Split After Launch

A module holds one business capability with its domain, its use cases, its infrastructure, and its entry points. A split moves whole aggregates with their use cases, reactions, jobs, read models, and contracts together, and leaves no shared table behind. The [backend architecture page](backend-architecture.md) states the module layout the split preserves. A split moving half an aggregate leaves shared tables and private calls across the new boundary, and the two modules then change together.

The split runs as a sequence the team reviews: declare the new module, move the records and code with their marks intact, point cross-module reads at the new public query or decision port, move the stored documents with a storage migration, and retire the old paths. Claimwick splits payouts out of spending by moving the payout aggregate with its issue and reimburse use cases, its contracts, and its jobs into the new module, while spending reads payout state through the new public query alone. Each step keeps `model check` green, so the split lands as no large unverified move.

### Operating Records

Each operating fact lives in one file with one writer. The operations log is append-only. Each month gets one file under `.litespec/implementation/operations/log/`, named `YYYY-MM.md`, with earlier entries left in place. The log holds branch-protection bypasses, runbook rehearsals, restores, production deployments, and incidents.

The secret inventory lives at `.litespec/implementation/operations/secrets.json`. Each entry names one secret, where it lives, and its next rotation date, with the value itself kept elsewhere. Each rotation date gets a review before it passes.

The sub-processor list answers which providers touch customer data. It names each provider that processes personal data for the product. The builder renders it from the provider actor records to `.litespec/implementation/operations/sub-processors.md`, so it takes no hand edits. Production values live on the host, and the repository example file holds placeholders only, so the values stay with the deployment that needs them and out of each clone. A release calls only the providers the generated sub-processor list names from the project provider actors.

### Execution Hosts

A product can run recurring jobs and outbox processing inside the HTTP WebApi host, run them in a separate Worker host, or use both for different work. A single-host deployment keeps one scheduler lifetime, one shutdown sequence, and one set of delivery metrics beside the API. A separate Worker host earns its place when background work needs an independent release, scaling boundary, or shutdown policy; both hosts use the same leases, fencing values, retries, and idempotency rules, as the [automation page](automation.md) states.

### Diagnostics, Health, and Tracing

Hosts emit structured logs, traces, and metrics. Logs and traces carry timestamp, level, service, environment, trace identifier, and span identifier, while metrics carry service and environment labels. Shared identifiers let you follow one request across each host it touched.

A pipeline stage reads the use-case identity from the generated registry once per message and stamps it on the span, the log scope, and the error report under one name: `litespec.use_case`. Reactions, jobs, and outbox consumers carry it alongside requests. Request metric instruments label by module instead, since a duration histogram labeled by each use case multiplies its series by hundreds.

When Claimwick receives a request to submit an expense, the span and the log scope carry `litespec.use_case = use-case/spending.submit-expense`. A failure inside that request reaches the error tracker with the same tag, so the trail stays joined.

Hosts read and write trace context as W3C Trace Context `traceparent` and `tracestate` headers, using one configured propagator. Two configured propagators produce two identifiers for one request, and the trace splits at the hop that reads the other one. The trace identifier in a Problem Details response is the `trace-id` field of the current `traceparent`.

Each host exposes `/health/live` with no dependency checks and `/health/ready` with its critical dependencies. When a required dependency fails, readiness fails so the orchestrator stops sending traffic, while liveness stays true so the orchestrator keeps a healthy process running. Each host that runs jobs or outbox processing publishes liveness, readiness, processing rate, failure count, retry count, oldest pending age, and shutdown behavior, so a growing queue shows before it turns into an incident.

An external-system record can set `optional: true` and state `whenDisabled` to permit an unconfigured capability. A production readiness body lists that capability under `disabledCapabilities`; `litespec verify production-smoke` accepts it only when it matches an optional external system. A required unconfigured capability still fails readiness, and an entry under `stubAdapters` still fails with `stub-adapter-shown` even when the system is optional.

Network calls declare an explicit timeout and a cancellation path. Retries stay bounded and cover idempotent operations only, since a repeated call that acted repeats the act. Each HTTP client registration carries its resilience policy.

### Compatibility Across Independent Consumer Releases

Some consumers ship on their own schedule: public clients, partner clients, mobile apps, and readers of published events. Each contract change reaching an independently deployed consumer gets a verdict of breaking, compatible, or needs review, and each release retains its OpenAPI document as a baseline artifact that local verification and continuous integration compare with the current document. A breaking contract ships behind a new route or a documented media-type version serving both contracts at once for the declared support window, with each removal announced by a deprecation signal and a consumer changelog entry. The [HTTP API page](backend-api.md) states the verdict sort, the retained baseline comparison, and the dual-version serving rules.

## Standards

### Verify Connected Flows

**ID:** `litespec/core/release#verify-connected-flows`

**Strength:** required

**Applies to:** artifact: record:flow

**Statement:** A completed flow MUST connect verified use cases to one observable outcome through a deployed public boundary, proved by its flow tests.

**Rationale:** Use cases passing in isolation still fail together: wiring, permissions, and data cross boundaries the isolated tests touch not at all. A flow test running verified use cases to one observable outcome through the deployed public boundary proves the connected path customers actually take. A flow change alters the connected path, so a flow test through the deployed public boundary alone proves it still reaches its outcome; narrower suites keep passing while the flow itself breaks.

**Reviewed for:** Does every completed flow show a passing test through the deployed boundary, and every flow change its passing flow tests? Check the flow tests beside each included flow.

### Run Boundary-Selected Checks

**ID:** `litespec/core/release#run-boundary-selected-checks`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A release change MUST run every check selected by its changed backend, frontend, flow, Intent, Behavior, and extension boundaries.

**Rationale:** Each boundary carries failures the others miss: frontend checks say nothing about migrations, and backend suites say nothing about rendered screens. Running every check the changed boundaries select keeps each change evidenced where its failure lives. A narrow category passing alone certifies part of the change. The release build catches the conditional and optimization-gated breaks a debug build hides; frozen installation, lint, type checking, tests, and the production build each guard one failure class of a frontend; and an affected extension's stated verification is the written evidence for its surface.

**Reviewed for:** Does every change show a passing result for each check its boundaries select? Check the change report against the boundary table.

### Check Intent and Behavior Changes with the Book

**ID:** `litespec/core/release#check-intent-and-behavior-changes-with-the-book`

**Strength:** required

**Applies to:** artifact: any

**Statement:** An Intent or Behavior change MUST pass the G checks with the book.

**Rationale:** G checks read records alone: shape, references, links, reachability, coverage, and the Behavior rules the check list names. Without them, a renamed record or a moved file silently breaks the references other pages rely on, and the book renders a graph that no longer holds. The command `litespec model check --since <ref>` blocks on findings about records and code changed since `<ref>` and reports the rest, so an adopting project clears new findings first.

**Checked by:** `litespec model check` exits zero when it reports no G finding, such as `record-invalid`, and the inspection was complete.

### Run One LiteSpec Build

**ID:** `litespec/core/release#run-one-litespec-build`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A project MUST run one LiteSpec build at a time: the `LiteSpec.Cli` version the tool manifest pins, the `LiteSpec.Analyzers` version the build references, and the CLI running the checks name the same build.

**Rationale:** Checks written against one build misread code written against another. An old tool reports findings the current build fixed, and a lagging analyzer runs its newest rules at no point, so the team fixes findings that apply nowhere and misses the ones that do. Moving the tool manifest, the analyzer reference, and the running CLI together keeps every finding about the build the code follows.

**Example:** The Claimwick expense product pins `LiteSpec.Cli` 7.0.0 in `.config/dotnet-tools.json`, references `LiteSpec.Analyzers` 7.0.0 from its central package file, and runs the checks with the 7.0.0 CLI.

**Checked by:** `litespec model check` reports `toolchain-drift` when any two of the three name different builds.

### Regenerate Application Contracts

**ID:** `litespec/core/release#regenerate-application-contracts`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A source change MUST regenerate OpenAPI and frontend API types when it changes their source contract.

**Rationale:** OpenAPI and frontend API types derive from a source contract, and clients build against the committed copies. A source change leaving those copies stale ships clients built against a contract the server no longer honors.

**Reviewed for:** Does any committed contract differ from a fresh generation? Check the contract diff beside the source change.

### Qualify Each Stack Reader with Fixtures

**ID:** `litespec/core/release#qualify-each-stack-reader-with-fixtures`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A stack reader MUST pass its known good and known bad fixtures before it gates with S checks.

**Rationale:** An unqualified reader blocks on noise or passes on silence, and each mistake trains the team to ignore its findings. Passing a known good tree and reporting each planted defect in a known bad tree proves the reader sees what it claims before it blocks any change.

**Example:** The .NET reader passes the clean tree and reports the planted undeclared write before its S findings block.

**Reviewed for:** Does every gating S reader show passing fixture runs? Check the fixture results beside the stack reader.

### Record the Release Artifact

**ID:** `litespec/core/release#record-the-release-artifact`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A release MUST create one release record for its immutable artifact.

**Rationale:** Evidence scattered across builds and reports leaves no one place saying what one artifact proved. One release record per immutable artifact binds every result to the exact output it proves, so each artifact carries its own evidence.

**Reviewed for:** Does every release show one record naming its immutable artifact? Check the release records beside each artifact.

### Report Verification Exactly

**ID:** `litespec/core/release#report-verification-exactly`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A completion report MUST name exact commands, outcomes, evidence scope, skipped checks, generated differences, scope limits, and covered use cases.

**Rationale:** A vague report lets unrun checks hide among completed ones. Naming exact commands, outcomes, scope, omissions, differences, limits, and covered use cases tells a reviewer precisely what the evidence covers and what it leaves out.

**Reviewed for:** Does every completion report name its commands, outcomes, scope, omissions, differences, limits, and covered use cases? Check the report beside the change.

### Boot the Production Configuration Before Release

**ID:** `litespec/core/release#boot-the-production-configuration-before-release`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Before a release, a server project MUST boot its production containers from the committed configuration against an empty database and confirm that the readiness path answers, each public path answers behind the forwarded https scheme, and no stub adapter serves traffic.

**Rationale:** A product that only ever ran with development settings fails in production on what development hides: a missing migration, a proxy that strips the scheme, or a stand-in adapter left bound. Booting the production configuration once before release finds those failures while they cost a rerun instead of an outage.

**Example:** Before the Claimwick release, the team boots the production compose file with the example environment file, migrates the empty database, and sees the readiness path answer and the expense API answer behind the proxy, with no stub mail sender bound.

**Checked by:** `litespec verify production-smoke` reports `production-readiness-failed`, `path-failed` and `stub-adapter-shown` for the project that names a production block in `verify`.

### Keep Old Routes Redirecting After a Move

**ID:** `litespec/core/release#keep-old-routes-redirecting-after-a-move`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A moved or renamed web route MUST keep its old address as a permanent redirect to the new canonical address for at least one retention window, recorded in one reviewed redirect list with its source, target, and reason, until access logs show no use.

**Rationale:** People save links, and other systems link to public addresses. A redirect list naming source, target, and reason lets a later cleanup remove the entries no traffic uses alone. The sitemap names the new address as the canonical one.

**Example:** The Claimwick expense detail keeps `/expenses/{id}` as its canonical address, and an older `/expense/{id}` address redirects to it with a permanent status until the access logs show no use.

**Reviewed for:** Does every moved or renamed route keep its old address as a permanent redirect in the reviewed redirect list, with the sitemap naming the new canonical address? Check the redirect list beside the routes and the sitemap.

### Stage Permission Tightening in Audit Mode

**ID:** `litespec/core/release#stage-permission-tightening-in-audit-mode`

**Strength:** required

**Applies to:** artifact: record:permission

**Statement:** A new or tightened permission MUST start in audit mode, logging the callers the new rule refuses while still allowing them, with a named owner for each affected role before enforcement starts.

**Rationale:** Enforcing a tightened grant on deploy locks out active employees or managers whose assignments the change has not reached. Logging first shows the team the affected roles while the calls still succeed, and a named owner carries each affected role to its updated assignment.

**Example:** Claimwick tightens the approve-expense grant to managers in one workspace, logs the employees the new rule refuses for one week, updates their role assignments, and then enforces the rule.

**Reviewed for:** Does every new or tightened permission start in audit mode with a named owner for each affected role, and list each affected role, its use cases, and its assignment migration? Check the permission change beside the audit logs and the role assignments.

### Tag Each Span and Log with the Use Case

**ID:** `litespec/core/release#tag-each-span-and-log-with-the-use-case`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A pipeline stage MUST stamp the use-case identity on the span, the log scope, and the error report under `litespec.use_case`, read once per message from the generated registry.

**Rationale:** Shared identifiers let a reader follow one request across each host it touched. Reactions, jobs, and outbox consumers carry the same stamp alongside requests, and a failure reaches the error tracker tagged with the use case that ran it.

**Example:** When Claimwick receives a request to submit an expense, the span and the log scope carry `litespec.use_case = use-case/spending.submit-expense`. A failure inside that request reaches the error tracker with the same tag.

**Reviewed for:** Does every span, log scope, and error report carry `litespec.use_case` from the generated registry? Check the spans and log scopes beside the registry.

### Use One Trace Propagator Across Hosts

**ID:** `litespec/core/release#use-one-trace-propagator-across-hosts`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Hosts MUST propagate W3C Trace Context `traceparent` with one configured propagator.

**Rationale:** Two configured propagators produce two identifiers for one request, and the trace splits at the hop that reads the other one. One propagator keeps one trace identifier across each host the request touches.

**Example:** Claimwick hosts propagate `traceparent` with one configured propagator, so one expense submission keeps one trace identifier from the API host to the Worker host.

**Reviewed for:** Does every host propagate `traceparent` with one configured propagator? Check the propagator configuration on each host.

### Serve Liveness and Readiness Endpoints

**ID:** `litespec/core/release#serve-liveness-and-readiness-endpoints`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** Each host MUST expose `/health/live` answering with no dependency checks and `/health/ready` answering on its critical dependencies.

**Rationale:** When a required dependency fails, readiness fails so the orchestrator stops sending traffic, while liveness stays true so the orchestrator keeps a healthy process running.

**Example:** A Claimwick host answers `/health/live` with no checks and `/health/ready` only while its database answers.

**Checked by:** `litespec verify production-smoke` reports `production-readiness-failed` for the project that names a production block in `verify`.

### Publish Processing Signals for Jobs and Outbox Work

**ID:** `litespec/core/release#publish-processing-signals-for-jobs-and-outbox-work`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** A host running jobs or outbox processing MUST publish liveness, readiness, processing rate, failure count, retry count, oldest pending age, and shutdown behavior.

**Rationale:** A growing queue shows in the published processing signals before it turns into an incident, so an operator sees processing stall while liveness still answers.

**Example:** Claimwick outbox processing publishes the oldest pending age beside its failure count, so a growing backlog shows before payouts stall.

**Reviewed for:** Does every host running jobs or outbox processing publish its processing rate, failure count, retry count, oldest pending age, and shutdown behavior? Check the published signals beside each such host.

### Keep Each Operating Record in One File with One Writer

**ID:** `litespec/core/release#keep-each-operating-record-in-one-file-with-one-writer`

**Strength:** required

**Applies to:** artifact: any

**Statement:** The operations log, secret inventory, and sub-processor list MUST each live in one file with one writer: the log append-only by month, the secret inventory hand-edited with locations and rotation dates and no secret values, and the sub-processor list written by the builder from provider actor records.

**Rationale:** Each operating fact in one file with one writer keeps the record decidable: earlier log entries stay in place, secret values stay with the deployment that needs them, and the sub-processor list takes no hand edits because the builder renders it from the provider actors.

**Example:** Claimwick keeps one operations log file per month under `.litespec/implementation/operations/log/`, one secret inventory entry per secret with its next rotation date, and a builder-written sub-processor list naming each provider that processes personal data.

**Reviewed for:** Does each operating record live in one file with one writer, with the log append-only by month, the inventory holding no secret values, and the sub-processor list builder-written? Check the three operating files.

## Conventions

None.

## Reference Example

This informative example demonstrates `litespec/core/release#verify-connected-flows` and `litespec/core/release#record-the-release-artifact`.

A reimbursement release includes the verified submit, approve, and reimburse use cases. The submit-and-reimburse flow passes against the deployed API and database. The release record names the source commit and the image digest as the immutable artifact reference.
