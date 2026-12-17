# Changelog

## v7.0.0

LiteSpec 7.0.0 moves the record model to explicit records held by checks. Field names read in the context of their record type, one concept keeps one name across types, and `migrations/7.0.0.yaml` lists each rename beside the record types that hold each field. Two isolated Stack Packs replace the five-target tree, the extension set folds into Core plus seven optional extensions, code generation splits into `litespec scaffold` for hand-edited files and `litespec sync` across 44 target kinds, `@litespec/eslint-plugin` enforces 22 rules, and `LiteSpec.Analyzers` ships 124 active diagnostics. Screens name a job and a page type, and proof comes from the running product with probes and measured UI requirements.

It is a major release: record fields, finding codes, analyzer IDs, commands, extensions and stack selection change, as the parts below state. Read the Upgrade Steps first, run the migration script, then run `litespec upgrade --check` until it reports no changes.

### Upgrade Steps

- Run `scripts/migrate-v7-records.mjs` with `--check` over each records folder, then without the flag to rewrite. The script applies the 54 field renames listed in `migrations/7.0.0.yaml`, writes deterministic two-space YAML, skips `project.yaml`, `glossary.yaml` and `ui-source-lock.yaml` files and `model/` and `book/` subtrees, leaves files that fail to parse unchanged, and leaves a migrated tree byte-identical on a second run.
- Update `.litespec/project.yaml`: select the `dotnet` or `svelte` stack, drop `blazor` and `react`, select only from `delivery`, `ai-mcp`, `compat`, `realtime` and `plans` (plus `public-surfaces` and `check-in` for `svelte`), and set `reviewedLiteSpecVersion` to `7.0.0`. Run `litespec upgrade --check --root <consumer>`; it exits 1 while changes apply and 0 when none do.
- Replace `litespec generate` with `litespec scaffold` for hand-edited files and `litespec sync` for record-determined code and data, and delete the `exposure` and `background` fields. Rename `carries` and `payload` to `fields`, `input` and `output` to `inputs` and `outputs`, `settles` to `tracksState`, the four preposition variants (`through`, `arrivesThrough`, `reachedThrough`, `deliveredThrough`) to `via`, `binds` to `governs`, `pageFrame` to `archetype` with `job`, and `view` to `read-model`.
- Move analyzer suppressions naming `LS2017` or a removed code into waivers: `analyzer-lowering-unrecorded` reports a rule lowered with no live waiver covering the provision it enforces. Part E and Part Q list the added, changed and removed analyzer IDs.
- Rerun `litespec model format`, `litespec sync`, `litespec agent sync` and `litespec model check` until the run reports no findings.

### Part A: Stack Packs and Extensions

- LiteSpec ships two Stack Packs: `dotnet` for the backend and `svelte` for the web frontend. Selecting a stack applies its folder with the shared folders above it. `blazor` and `react` leave the tree with their templates, guides and checks.
- Seven optional extensions remain: `delivery`, `ai-mcp`, `compat`, `realtime` and `plans` for any stack, and `public-surfaces` and `check-in` for the Svelte stack. Eight extensions fold into Core (`audit`, `tenancy`, `concurrency`, `jobs`, `outbox`, `integrations`, `locale`, `lifecycle`) and four retire (`cache`, `customer-rules`, `devices`, `queues`).
- A use case declaring an MCP tool mounts it from a declared MCP server; `mcp-tool-unmounted` reports one no server exposes.
- Rulebooks replace the knowledge layer: the `knowledge-area` record type is now `rulebook` with id `rulebook/<name>`, `reference-data` is now `rule-table` with id `rule-table/<rulebook>.<table>`, behavior folders move from `knowledge/` to `rulebooks/`, and typed folders move from `reference-data/` to `rule-tables/`.
- Rules and reference values live in one of four homes: universal structural primitives stay in `Kernel`, rules people edit while the product runs live on the owning aggregate root, tables read by one module live in that module's `Domain/Rulebooks/`, and compiled rules read by two or more modules live in `src/Rulebooks/` with one variant set project per variant, wired through `Platform/Rulebooks/` and the hosts. A rulebook model references only the base class library and the Kernel, and `LS1001` reports any other reference. Claimwick's travel rules ship as the `Claimwick.Travel` model with a `Germany` set and a `Netherlands` set. `LS2038` reports a module naming a variant set type, `LS2039` reports logic in a variant set, and `LS2040` reports a rulebook key built from a string literal.
- Decision 0122 and Decision 0126 record why.

### Part B: Contextual Field Names and the Migration Script

- A field name reads in the context of its record type: one concept keeps one name across types, a link verb holds links, and a date name holds a date. Outcome lists on use cases, refusal sets, permission sets and entry-point sets move out of `records` into `results`, `scenarios`, `refusals`, `permissions` and `entryPoints`; event field lists become `fields`; list fields take plural names (`inputs`, `outputs`, `channels`); and `answers` on a flow splits into `solves` for problems and `basedOn` for constraints.
- The remaining renames follow the same rule: reaction and job edges use `runs`; `recentSignInLimit` and `recentSignIn` become `recentSignInWindow`; `openPoints` becomes `openQuestions`; `variation` becomes `variesBy`; `partyOf` becomes `party`; decision `failureBehavior` becomes `onFailure`; goal and occasion dates become `observedOn` and `occursOn`; `changes` becomes `writes`; `cites` on requirements and rules becomes `basedOn`; `coverage` and `keyScope` shorten to `scope`; `action` becomes `direction` on external operations and integration events; `displayStates` becomes `states`; `sentence` and `sentences` become `message` and `translations`; `valueType` folds into `value`; `many` and `rowShape` become `type: list` with `items`; and `timezone` becomes `timeZone`.
- `litespec-maintain validate` holds the naming contract with six checks: strict camelCase with no abbreviations and American spelling; no `is` or `has` prefix on booleans; suffix-to-type invariants; the record-type noun guard; the link-verb guard; and the contextual catalog with the retired-synonym blocklist.
- The rule is `litespec/core/language#read-each-field-name-in-its-record-type`. Decision 0123, Name Fields in Record Context, records why.

### Part C: Flows, Features, Requirements and Waivers

- A flow serves one goal or rests on problems and constraints, and each step states what the person does and sees. `model check` reports `step-unreached` for a step no path reaches, `step-use-case-missing` for a step no use case, reaction or job serves, `step-screen-missing` for a step no screen serves, and `step-implementation-missing` for a served step with no code behind it. `use-case-journey-missing` is now `use-case-flow-missing`.
- A feature answers one problem and sits in that problem's folder; a product-level requirement states a commitment with no offer. Goal observations date their readings with `observedOn`, constraints list `openQuestions`, entry points reauthenticate with `reauthenticateWhen`, and rule tables state `variesBy`. Explanation files stay beside their record files for people: the record holds every fact, and the checks that block read the record, while prose findings report at level R in `litespec model review`. Decision 0121, Keep Explanation Mirrors Human Only, records why.
- The waiver sets a required provision, page or finding code aside. `model check` reports `waiver-invalid` for a waiver naming no shipped code, provision or page, `waiver-expired` past `expiresOn`, and `waiver-duplicate` for two live waivers covering the same finding on the same record or path.
- The rule is `litespec/core/scopes#set-a-rule-aside-only-through-a-recorded-waiver`.

### Part D: Read Models and Module Edges

- A read model is one module's copy of facts from other modules: it names the source aggregate in `keyedBy`, each field's published source in `from`, erasing events in `erasedBy`, removing events in `removedBy`, and how stale a row can read in `freshness`. `model check` reports `read-model-key-invalid` for a key on the module's own aggregate, `read-model-erasure-missing` for a personal or sensitive field with no erasing event, `read-model-unused` for a model no use case reads, and `event-field-uncarried` for a published field the domain event does not hold. The `view-*` codes are now `read-model-*`.
- A reaction answers its own module's domain event, a module event, or an inbound integration event; `reaction-trigger-foreign` reports a reaction on another module's domain event. Cross-module references travel as contract types, and only a typed identifier crosses in a result.
- A reaction or job runs one use case and names it in `runs`. A reaction that runs another module's command names the recording use case of its own module in `onRefusal`; a refusal commits nothing, so the recording run never follows a committed one. `model check` reports `record-invalid` for `onRefusal` beside no `runs`.
- A reaction or job running a use case that writes an aggregate names the pending, done and refused states in `tracksState`; `async-pending-missing` and `async-refused-unrecorded` report states a reader cannot tell apart. A use case a reaction or job runs admits the system identity with `system`, `anonymous`, or `runsAs: system`; `system-access-missing` reports one that does not.
- Outbox decisions are explicit: `outbox-decision-missing` reports a domain event type with no decision in code, `outbox-decision-drift` a decision the records contradict, `domain-event-outcome-missing` an event with no consumer and no `ignored`, and `domain-event-outcome-drift` an ignored event something consumes.
- Reaction and event wiring is checked in code: `model check` reports `event-producer-missing` for a module or outbound integration event a handler subscribes to with no producer in code, `reaction-handler-duplicate` for more than one concrete handler of one reaction and event, and `reaction-dispatch-duplicate` for one handler shape with its dispatched command repeated under distinct reactions. An effect whose consumer reads it before the command returns declares `timing: inline` on its `sends` or `calls` entry, and an inline effect that changes state the command leaves behind names its undo or reconciliation in `compensation` (`effect-compensation-missing`).
- Each message declares its pipeline positions beside it: authorization, audit, tenancy and idempotency definitions in the use case folder. Every use case declares `audit` or an explicit exemption (`audit-missing`), and every `none` or `cross` tenant scope states `access.tenantReason` (`tenant-reason-missing`). An exempt command declares `IdempotencyDeclaration.Exempt` with its rationale through `IIdempotencyDefinition<T>`; no definition implements the raw message definition interface for idempotency. `model check` also reports `input-claim-unverified`, `idempotency-replay-missing`, `tenant-setting-change-missing`, and `refusal-generic-written`.
- Decision 0127, Record a Refused Run on the Reacting Side, records why.

### Part E: Module Layout, Handlers and the Analyzers

- Each use case owns one folder per layer that serves it, and each message, result and transport model belongs to exactly one use case. Each aggregate holds its root file, its repository interface, and `States/`, `Entities/`, `Values/`, `Snapshots/`, `Policies/`, `Events/`, `Exceptions/` and `UseCases/{UseCase}/` folders under its `Domain/` folder; `Parts/` and `Facts/` are removed, and an aggregate of 10 or fewer files may omit `UseCases/`. LS1014 counts a type as an input when reachable transitively through a root signature, and allows a repository to construct its aggregate's own not-found exception. LS2019 reports a use case folder naming a type from another use case folder. Ports live in `Ports/` with one adapter folder each in `Infrastructure/`.
- An `Application` use case folder may hold `Models/` and `Definitions/` subfolders, and a `Contracts/` or `WebApi/` use case folder may hold a `Models/` subfolder. Non-HTTP agent and MCP tool adapters live in `Mcp/{Aggregate}/{UseCase}/` beside `WebApi/`, with shared plumbing in `Platform/Mcp/`; `LS2018` reads an `Mcp/` transport file as `WebApi/` and skips `Platform/Mcp/` as infrastructure. `Platform/Rulebooks/` groups rulebook types into one folder per sub-area of the project's own naming, like every other Platform capability.
- A command handler loads, calls one act and stages; it sends no command, query or event. LS2021 reports a mediator held by a type that is no endpoint, event handler or job, and LS2022 reports an event published by user code: only the pipeline publishes, staging each declared module event and integration event in the same commit.
- Domain holds state records for each aggregate lifecycle, closed sets as record hierarchies with stable codes, typed version 7 identifiers, domain exceptions for refused rules, and immutable domain facts. LS1018 reports a static helper class in Domain; only a class whose members are all extension methods is allowed. LS1019 reports an asynchronous member in Domain; only a repository interface declares asynchronous members. LS2041 reports a closed-set code compared or held as a string literal; its code fix replaces the literal with the typed case or its `CodeValue` constant so a renamed code fails the build.
- A result is named after its use case and message kind: the result of a `{UseCase}Command` is `{UseCase}CommandResult`, and of a `{UseCase}Query` is `{UseCase}QueryResult`. LS2042 reports a result named otherwise, including a framework type. The submit expense command returns `SubmitExpenseCommandResult`.
- The `LiteSpec.Analyzers` package ships 124 active diagnostics. Added (84): LS1014 through LS1026, LS2021 through LS2072, LS3002, LS3003, LS3005 through LS3008, LS4002 through LS4010, and LS5013 through LS5016. Changed: LS1001, LS1014, LS2007, LS2014, LS2018, LS2019, LS2021, LS2038, LS2039 and LS2040. Removed (5): LS2017, LS5001, LS5002, LS5007 and LS5008. Code fixes ship beside the rules they correct: closed-set code literals (LS2041), floating point in exact quantities (LS1008), async names (LS3001), cancellation token position (LS3002), internal sealed implementation types (LS2001), unsealed concrete and state types (LS1004, LS3004), partial declarations, mark style, and hand-written runtime values.
- Decision 0139 supersedes the no-mark rule for definitions and supporting artifacts: a primary implementation mark stays bare and asserts proof, a supporting artifact carries a facet-qualified mark from the closed facet vocabulary (`#authorization`, `#audit`, `#tenancy`, `#idempotency`, `#hold`, `#validation`, and the rest of the closed set), and an `IModule` entry class carries a bare `module/<id>` mark as `ModuleEntry`. `dotnet build` reports `LS5016` for a mark with an invalid or missing facet, and `litespec upgrade --apply` retags existing supporting files to the facet-qualified grammar and marks module entries. Decision 0139, Facet-Qualified Implements Marks Across Supporting Artifacts, records why.
- Finding codes merge and move with the model: `generated-drift` is now `sync-drift`; `atomic-group-*` is now `atomicity-*`; `constituent-parent-missing` is now `part-parent-missing`; `notification-sender-missing` is now `notification-effect-missing`; `permission-orphaned` and `role-orphaned` are now `permission-unused` and `role-unused`; `integration-event-field-uncarried` is now `event-field-uncarried`; `knowledge-reference-invalid` is now `rulebook-reference-invalid`; `knowledge-set-missing` is now `variant-set-missing`; `knowledge-variation-undeclared` is now `rulebook-variation-undeclared`; and the six `reference-data-*` codes are now `rule-table-*`. Removed: `decision-decides-duplicate`, `async-settles-missing`, `constraint-effect-unlisted` and `constraint-effect-uncited`.
- Parity checks compare code and contracts with the records: `audit-missing`, `tenant-reason-missing`, `refusal-catalog-drift`, `policy-undeclared`, `frontend-refusal-unknown`, `frontend-permission-unknown`, `openapi-contract-drift`, `operation-use-case-drift`, `client-drift`, `definition-drift`, `contract-break`, `screen-command-limit`, `screen-section-limit`, `route-line-limit`, `mcp-tool-unmounted`, and `analyzer-lowering-unrecorded`.

### Part F: Scaffold and Sync

- `litespec scaffold <use-case-id>` writes the normal single-file C# files for one use case: message, handler, validator, result, and one definition file each for authorization, audit, tenancy and idempotency, plus the endpoint with transport models when a web entry point reaches the use case. Existing files are never overwritten; `--diff` prints each file it would write. Names follow the record id, so `use-case/spending.submit-expense` becomes `SubmitExpenseCommand` in `Application/UseCases/Expenses/SubmitExpense/`.
- `litespec sync` writes the pure data and generated code files the records determine from the `sync` targets: refusal codes, permission lists, event decisions, frontend maps, and the backend and frontend code targets listed in Part P. `litespec sync --check` writes nothing and exits 1 when a file is missing, differs or is replaced. `sync-drift` reports the same in `model check`.
- `litespec sync` adds the `kind: persistence-registry` target, which writes `<Module>PersistenceRegistry.generated.cs` with typed identifiers, single-value wrappers, closed-set hierarchies with their case discriminators, executable `IStoreJsonConfiguration` (`CodedValueJsonConverter<T>` and `$kind` hierarchies), and partial `{Product}DbContext.generated.cs` wiring. The project file may name the derived not-found refusal code in `refusals.notFound`, and the result and refusal declaration checks read that code from the declaration instead of a fixed literal.
- A contract field takes `type: object` with `fields:` holding two or more scalar fields, so a query result or a list row groups related values into one nested record.
- Decision 0120, Scaffold Explicit Files and Sync Pure Data, records why.

### Part G: Warm Model, Agent Files and Plan Waves

- `litespec serve` keeps one unified warm project model over stdio and a local socket/named pipe, exposing seven MCP tools: `litespec_task_packet` for the packet before an edit, `litespec_check` for open findings on touched paths, `litespec_impact` before renaming a record, `litespec_verify_slice` after changing a use case, `litespec_plan_waves` for conflict-free parallel slices, `litespec_trace` for shortest cross-layer paths, and `litespec_screen_gaps` for structured screen fix packets. It owns the YAML graph and parity checks with code; compiler diagnostics stay with the analyzers.
- `litespec agent sync` writes the thin root agent context, the path-scoped rule files (`.claude/rules/`, `.cursor/rules/`, `.github/instructions/`) and the hook settings. `litespec hook` runs the harness hooks (`post-edit`, `pre-stop`). `litespec plan-waves` lists conflict-free parallel slices with their exclusive paths from the module graph. `litespec upgrade --check` diffs the consumer's `reviewedLiteSpecVersion` against embedded release manifests (`migrations/7.0.0.yaml`).
- Decision 0125, Deliver Standards Through Five Agent Layers, records why.

### Part H: Verify, Audit, Docs and UI Review

- `litespec verify` runs every scenario probe against the running product: `probe-failed` for a wrong status, refusal or field, and `probe-unreachable` when the host or sign-in is not reached. With `--adversarial` it replays probes with no session (`access-limit-failed` on a 2xx reply), five at once for write commands with idempotency (`idempotency-failed` on a 5xx reply or two differing 2xx replies), and with swapped or oversized input (`input-handling-failed` on a 5xx reply, `input-validation-failed` on a 2xx reply to a swapped type).
- `litespec verify persistence-compat` checks that stored snapshots still read: `snapshot-read-failed` on a line that no longer reads, and `snapshot-missing` when a release folder holds none. `litespec verify production-smoke` boots the production containers, polls the health path for up to 120 seconds, and requests each smoke path: `production-readiness-failed`, `path-failed`, and `stub-adapter-shown` for a readiness body listing a stand-in.
- The project file holds the `verify` block naming base URL, sign-in requests, values, headers, `valuesFrom`, the persistence harness and production, and the `tenancy` block stating why one deployment serves many customers.
- `litespec audit semantic` maps changed files to the use cases they touch and writes one review packet per use case, reporting `code-unimplemented` on changed lines holding stub markers. `litespec docs` reviews changed docs and records and re-renders book pages of changed records; `litespec ui audit` visits each route of the running application across configured widths, color schemes, and auth states, runs geometry and health sensors, and writes screenshots with `audit.json`; `litespec ui registry` lists, shows, copies, and diffs the bundled UI Registry items offline.
- Screens name one job and one page type, offer at most four commands outside a hub, and stay within the route line limit. Passing probes, token-limit checks, and `litespec ui audit` (`route-suite`) count as proof beside tests. Decision 0124, Organize UI Around Jobs and Visual Verification, records why.

### Part I: Presets, the Book and Publishing

- `litespec init` starts a consumer from a preset: `dotnet-svelte` for a server project with a Svelte web client, and `records` for Intent and Behavior only, with `--persistence <marten|efcore>` selecting the .NET persistence starter (defaulting to `marten`). `--bootstrap` copies the runnable starter for `dotnet-svelte` or `dotnet-svelte-efcore` from the carried release archive and runs `litespec sync` automatically after writing starter files.
- `litespec book` serves the book live on localhost, or writes the static book with `--out`. `litespec rules` lists the provisions governing a path or record grouped by strength. `litespec model` checks, reviews, formats, renders and queries the project model; `litespec context` writes the specification as one text file; `litespec api` walks a running API from its OpenAPI document and reports server faults.
- `litespec-maintain publish-local` hands the checkout's CLI and analyzers to a consumer through a local feed, building the frontend reader bundle from its sources first and stopping before the first pack when that build fails; `--fast` packs the analyzers and the framework-dependent tool only, and `--from-ci <run>` builds nothing and pins the consumer to the `release/*` build published to GitHub Packages.
- `litespec-maintain changelog`, `litespec-maintain provisions` and `litespec-maintain validate` keep this file, the provision index and the standard itself consistent; the generated provision list below enumerates every provision change since v6.0.0.

### Part J: Job-First Navigation, Hosted MCP, Plain Labels and Rule Provenance

- Navigation derives from user jobs, never from modules or aggregates (`litespec/core/ui-ia#derive-navigation-from-user-jobs-not-aggregates`). A browser entry point declares ordered `detailLevels` with `detailLevelStorage`, and navigation groups, items and screen states name their first level in `detailLevel`; a sidebar holds at most 3 groups and 10 items at the default level and 1 group added by higher levels, which `model check` reports as `record-invalid`, beside `detail-level-unknown`, `step-default-screen-missing`, `term-specialist-shown` and `term-plain-label-missing` (`litespec/core/ui-ia#keep-required-steps-on-the-default-level`, `litespec/core/ui-ia#use-plain-labels-on-default-level-screens`).
- A `WorkPage` screen declares `modes`, each offering at most the `ui.limits.offers` commands; `screen-command-limit` counts per mode and reads the limit from the project. `HomePage` and `ReportPage` hold up to 5 flat sections, which `screen-section-limit` reads from the marked screen. `ReportPage` and the first-run `HomePage` join the page types, and an overview screen reads module-owned summary queries (`litespec/core/ui-ia#read-dashboard-summaries-from-module-owned-queries`).
- `ai-mcp` covers hosted Streamable HTTP servers: `transport` is `stdio` or `streamable-http`, `protectedResourceMetadata` names the metadata path, and a tool declares `contentTrust` and `confirmation`. Two Standards require scoped OAuth 2.1 with PKCE and untrusted-content marking; `model check` reports a session-only MCP entry point and a read-only tool that declares confirmation.
- The marker header applies to cookie-authenticated writes only; Bearer, OAuth protocol and signed webhook endpoints pass without it.
- A glossary term carries `plainLabels` per language for non-specialist screens, and the wording-alias check accepts them.
- A rule-table row carries `citation`, `sourceUrl` and `explanations` per language; `rule-table-explanation-language-missing` reports a row that leaves out a language an entry point declares for a screen reading the table (`litespec/core/rulebooks#localize-explained-rule-table-rows`).
- A route reads its words in the reader's language through `readerWords()` and derives its screen dictionary from `words.current`, and `ui-i18n-key-unknown` checks keys read under `current` (`litespec/packs/svelte/data#read-route-words-in-the-readers-language`). A locale dictionary folder may hold one `screens/` folder with one dictionary file per screen record beside its module and frame area files; any other subfolder reports `code-placement-drift` (`litespec/packs/svelte/data#keep-dictionaries-in-one-folder-per-locale`). The translation key check skips a TypeScript `satisfies` or `as` operator and the type after it.
- `LS3006` counts a constructor as a dependency constructor when every parameter is a service: an interface, or a class that is not a record, a string, or a collection. `LS3006`, `LS3007` and `LS3008` ignore an external system's wire types in a `Models/` folder below an Infrastructure adapter or protocol folder, and the analyzer package keeps `LS3006`, `LS3007` and `LS3008` out of warnings-as-errors promotion so parameter budgets report as warnings.
- `LS2043` leaves an `IAuditScope` parameter out of a handler's dependency budget beside `IExecutionContext` and `IParsedMessage`. `LS2019` lets a reaction or job name the `Inputs/` rows of the command or query it sends while keeping the handler, validator and `Outputs/` rows private to that use case.
- Closed folders, suffix/prefix rules, and `structure.extensions` keep module, contracts, and aggregate files placed while allowing declared project-specific folders. Future-Driven Core (`decision/0135-future-driven-core`), `RulesDirections`, and `LS1022` through `LS1024` guide core models, stored documents, and contracts to weigh declared directions without building unrequested behavior.
- `paths.seeds` and `.svelte` scanning in `SeedMarkReader` let development projects and Svelte sources carry seeds marks; `litespec sync` adds `kind: cast` (`CastData.cs` under `#if DEBUG` for `.NET` and `cast.ts` for `svelte`); `AuditPolicy` merges cast party and person names into phrase-aware `properNouns` in `audit.js` without splitting multi-word names; `litespec verify` isolates sessions per probe and adds an optional `verify.cleanup` hook (`probe-cleanup-failed`); and `write-human-docs-for-the-cold-reader` uses consumer-neutral wording.
- Placement checks read a declared aggregate or part named like a message (`*Request`) as a Domain type, count the cases of a closed set a port returns as port types, read the use case below an aggregate folder in `Application/UseCases/` as the home of a shared Domain service consumer, and read a module `Mcp/` folder as the Mcp layer. `shared-type-placement-wide` leaves a Domain service spanning two or more aggregates in `Domain/Services/`, and `Domain/Services/` holds files plus one level of PascalCase concept folders with LS1014 reading their method inputs.
- A `list` input or output may hold items of type `file` (`items: {type: file, contentTypes, maxSize}`), and the model check accepts a list of scalar items such as files or text.
- The Svelte frontend reader records a navigation or screen link written through `resolve` from `$app/paths` when given a literal route id.

### Part K: Process Records and Tenant Erasure

- The `process` record type (`process/<module>.<name>`, at `behavior/modules/<module>/processes/<name>/<name>.yaml`) records a workflow that spans modules: its trigger in `triggeredBy`, its `correlationKey`, its `participants`, its `steps`, each running one participant command after the steps it names in `after`, its `completesWith`, its `onHeld` retry, its `erases`, the goals it `serves`, and its scenarios.
- A module record gains an optional `kind`: `domain` (the default), `composition` or `process`. A process module depends on every participant, holds no Contracts project, and runs each participant's public command in its own transaction; process and composition modules stay leaves that no other module depends on.
- Each module that erases tenant data offers one idempotent erase command that takes the tenant and orders its own aggregates, and every such module takes part in the project's tenant-erasure process (`erases: tenant`).
- `model check` reports `process-step-invalid` for a step waiting on a missing step, a cycle in the step order, a step running a record that is no command use case of a participant, or a run command whose `via` names no process module; `erasure-participant-missing` for an erasing module no tenant-erasure process lists, or two or more erasing modules with no such process; and `module-reference-undeclared` for a module project referencing another module's Contracts project or module project its `dependsOn` does not name. `module-dependency-invalid` also reports a process module missing a participant in `dependsOn`, a module depending on a process or composition module, and a process or composition module with a Contracts project.
- The analyzers read `Application/Processes/<ProcessName>/` as the home of a process orchestrator that carries the `process/` mark, and `LS2021` lets an orchestrator hold the command mediator while it still forbids it in a command or query handler.
- `model check` accepts a module `Application/Processes/` folder: each folder in it names a process record the module drives and holds files only, and `code-placement-drift` reports any other folder or a file directly in `Processes/`.
- `LS2043` raises a command handler's dependency budget by one for each aggregate beyond four that its use case record lists in `writes`, so the erase command a tenant-erasure step runs may take one repository per aggregate it erases.
- `litespec scaffold process/<module>.<name>` writes the orchestrator with one step per record step, and `litespec rules` shows the process contract for a process record and for files under `Application/Processes/`.
- A command writing one aggregate sits under that aggregate, and a command writing two or more aggregates sits at module level: `model check` reports `record-placement-invalid` for a single-aggregate command at module level and for a multi-aggregate command under one aggregate. Claimwick moves its attach-receipt command to module level with its handler, endpoint, tests and web slice.
- A use case that a step of the tenant-erasure process runs needs no marked act, since its handler erases through the repository: `model check` no longer reports `use-case-act-missing` for it. Its atomic group may also bind more than 4 aggregates, since the requesting state blocks new writes to the tenant before any step runs: `model check` no longer reports `atomicity-invalid` when every use case bound to the rule runs as such a step.
- A step whose command answers with a refusal holds the process: the step stays pending and the driver retries it after the `onHeld.retryAfter` of its process. A process with no `onHeld` faults on a refusal, and every other failure faults the step. Claimwick's spending erase command refuses with `tax-audit-hold` while the tax office audits the year, and account closure retries after `P7D`.
- An aggregate states whose data it holds in the optional `dataScope`: `tenant` for data of one tenant that goes with the tenant (an absent `dataScope` reads as `tenant`), `account` for data of one person or caller account across tenants that goes on a data-subject request and never with a tenant, or `product` for data the product keeps for every tenant. `erasure-participant-missing` counts only tenant-scoped aggregates, so account data never demands a tenant-erasure participant.
- `module-event-unused` counts a process whose `triggeredBy` names the module event as its consumer, so an event that only starts a process is no longer reported.
- A process states the reason it exists in exactly one of `serves` (a goal), `solves` (problems) or `basedOn` (constraints), as a flow does, so a process that a legal duty requires names its constraint instead of a goal; `record-invalid` reports a process stating none or more than one.
- A command at module level brings into a linked rule's reach only the written aggregate in that rule's own aggregate folder, so `rule-governs-drift` no longer reports every aggregate the command writes; a rule at module level, or one named in the command's `consistency.boundBy`, still reaches every aggregate the command writes.
- Claimwick adds the `closure` process module and its account-closure process, which erases one company's data in spending and reporting through their erase commands; its spending reminder preference carries `dataScope: account`.
- Decision 0134, Process Record and Module Kinds, records why and reopens decision 0015.

### Part L: Four-Layer Svelte UI, UI Registry, Page Layouts, and Lint Plugin

- The Svelte UI stack moves to four layers: upstream shadcn-svelte v1 primitives installed inline into `src/lib/components/ui/`, copy-in UI Registry items in `src/lib/components/blocks/`, product domain components in `src/lib/domain/`, and thin routes in `src/routes/`. The `@litespec/ui-svelte` wrapper package and generated Svelte route output are removed; `litespec sync` writes typed `screen-contracts.generated.ts`, navigation, permissions, refusals, capabilities, closed sets, event decisions, and cast data instead.
- `registry/registry.json` ships 104 items: 69 UI Registry items and 35 helper modules (`registry:lib`). The UI Registry items are 2 application shells (`AppShell`, `ShellTopbar`), `PageFrame`, the 11 page templates (`ListPage`, `HomePage`, `DetailPage`, `FormPage`, `WizardPage`, `SettingsPage`, `WorkbenchPage`, `ReportPage`, `AuthPage`, `OutcomePage`, `LandingPage`), `UnderlineTabs`, 5 layout primitives (`Stack`, `Cluster`, `Grid`, `Split`, `Section`), data display and workflow items (`DataTable`, `ChartCard`, `MetricStrip`, `BreakdownList`, `QueueList`, `EmptyState`, `StatusBadge`, `FactList`, `WizardStepper`, `ReadinessChecklist`, `AttentionChips`, `ActionBannerStrip`, `ErrorSummary`, `UnsavedChangesGuard`, `Money`, `DocumentViewer`, `Timeline`, `ReviewAndConfirm`, `PermissionMatrix`, `CapacityMeter`, `ConditionBuilder`, `CalendarView`, `ReportTree`, `ReconciliationMatcher`, `ImportMapper`, `TimeSeriesChart`, `FunnelChart`, `Sparkline`), input items (`TableToolbar`, `Combobox`, `MultiSelectCombobox`, `DateInput`, `DateRangePicker`, `FormFields`, `MoneyInput`, `LineItemsEditor`, `FileUpload`, `PeriodPicker`, `TimeInput`, `DateTimeInput`), and overlays (`ConfirmDialog`, `CompanionSheet`, `CommandPalette`, `DetailDrawer`), plus the five items that two extensions own (`HoldTimer`, `PublicShell`, `TicketView`, `CheckInPanel`, `SyncStatus`). The helper modules hold the pure logic of the items that share it: shell, overlay, combobox, chart, table, table toolbar, fact list, workflow, date input, list and detail layout, flow layout, layout primitive, page template, home page, money input, line items, file upload, document viewer, timeline, review and confirm, permission matrix, capacity, period, calendar, condition, report tree, import, reconciliation, chart recipe, date-time, report page, hold timer, theme contrast, check-in, and value format helpers.
- `DateInput` carries the calendar picker, so `DatePicker` is removed, and `TableToolbar` carries the filter tabs, facets and range presets, so `FilterBar` is removed. Each keeps every capability of both former items.
- Every UI Registry item records its pattern, its source and its departures in `meta`, and the pattern source was opened and read on the date it is recorded.
- `DataTable` and `table-helpers` give every column a required `kind` (`money`, `quantity`, `date`, `date-time`, `status`, `id` or `text`) that decides alignment, number rendering and truncation; money and quantity cells hold decimal text and the summary row sums them exactly. Row actions render inline up to two distinct actions and in a menu from three, and an action takes an optional icon.
- `PageFrame` splits the page header from the page-state surface, takes no `width` and has no centered variant, offers at most four header commands, and refuses a blank title. `PageFrame` and the three templates that draw their own h1 (`AuthPage`, `OutcomePage`, `LandingPage`) set the document title from the page title, or from `documentTitle` when a route needs a different tab text, so a route drawn through a template writes no `<title>`. `AppShell` owns the one `main` landmark and takes `currentPath`. `UnderlineTabs` in navigation mode renders links. `DetailDrawer` honors `size`, and `AttentionChips` "View all" navigates. `StatusBadge` takes `labelMode` and `EmptyState` takes `kind`.
- The options that let a route choose a layout are removed from the items: the settings page mobile navigation mode, the dashboard split ratio, the shell content width, the detail page sticky footer and badge snippet, and the centered and width variants of the page frame.
- `litespec ui registry` adds offline `list`, `show <name>`, `add <name>`, and `diff [<name>]` commands that read the bundled UI Registry without network access, and the standalone showcase in `apps/registry` publishes interactive previews at `/7.0.0/registry` with individual manifests at `/7.0.0/r/<name>.json`.
- The primitives are the 44 upstream shadcn-svelte primitives pinned at 1.8.2 in the `nova` style, each matching its upstream source with the registry command's substitutions applied; `card-header` is the one named exception, with a grid track of `minmax(0,1fr)`. The light `--input` border token reaches 3:1 contrast. The starter and the UI Registry Preview no longer depend on `@tanstack/table-core`, and the starter adds `svelte-sonner`.
- `@litespec/eslint-plugin` ships 22 rules and puts all 22 in `configs.recommended`, each at error level: the 13 layout, import, and style rules (`no-raw-color`, `route-imports`, `no-non-const-assertions`, `no-style-element`, `no-unpaired-overflow-x`, `no-sm-container-in-blocks`, `no-iso-date-constructor`, `block-imports`, `logical-direction`, `route-layout-vocabulary`, `no-block-outer-margin`, `block-chrome`, `route-template`) plus the 9 coding-discipline and contract rules listed in Part Q (`no-raw-fetch`, `no-manual-query-keys`, `no-legacy-svelte-stores`, `no-state-sync-effect`, `module-entry-imports`, `use-shared-form-creator`, `exhaustive-refusal-handling`, `route-permission-gate`, `thin-route-script`), with `createRecommendedConfig` and `recommendedWith` helpers.
- The Svelte pack adds UX Standards covering `@container` layout adaptation without `@sm:` breakpoints, paired sideways overflow and focusable scroll regions, line tabs versus toggle button groups, stock accessible progress bars, stable shell frames, multi-UX input variants, exact money sums, row actions per table, one command zone per screen state, and undo for reversible removals with a confirming dialog for irreversible commands, paired with synced consumer skills (`litespec-svelte-design`, `litespec-application-design`, `litespec-domain-design`).
- The application stylesheet carries one token block between `litespec-tokens:start` and `litespec-tokens:end`: spacing roles (`tight`, `group`, `section`, `page`), type roles (`page-title`, `section-title`, `body`, `meta`, `badge`, none under 12 px), content widths (`frame` 80 rem, `form-body` 40 rem), and a touch rule that gives every control a 44 px target below 40 rem and 16 px text entry. The starter and the UI Registry Preview carry the same block and `litespec-maintain validate` fails when they differ. The stress suite holds every UI Registry item to 44 px at phone width.
- `Stack`, `Cluster`, `Grid`, `Split`, and `Section` are the layout primitives. Their props are closed (a gap role, a justify value, an item width token, an aside side and width token, a section title, description, actions, and measure), every gap comes from a spacing role, and each carries `data-region`. `Section` sets its heading level from its nesting depth, from `h2` to `h6`.
- Each item in `registry/registry.json` states its usage contract in `meta`: `regions`, `minContainerWidth`, `ownsChrome`, `headingPolicy`, `states`, `archetypes`, `whenToUse`, and `whenNotToUse` (a helper module states the last two). `litespec-maintain validate` refuses a missing field or a value outside its vocabulary, `litespec ui registry list` prints the contracts, `litespec ui registry show <name>` prints one, and the task packet of a screen lists the items that serve its archetype.
- `litespec sync` writes the column kinds of a list query (`columns`, one kind for each output field) and the entry point's money and moment patterns (`entryPointFormats`) into `screen-contracts.generated.ts`, so a template reads them as typed data.
- `litespec ui audit` adds the route health codes `frame-left-edge-drift`, `text-too-small`, `target-too-small`, `command-missing`, and `state-missing`, which block, and `spacing-off-scale`, `chrome-doubled`, `fact-repeated`, `primary-action-count`, `command-zone`, and `card-row-height`, which warn. `command-missing` reads a `data-command` marker and `state-missing` a `data-state` marker on the page, and a route with none of either gets a note in the check result.
- A screen record's `states` take their names from nine display state tokens (`loading`, `empty`, `first-use`, `no-results`, `not-found`, `forbidden`, `error`, `submitting`, `refused`), and a screen may declare none. `litespec sync` writes each screen's `states`, and for a list screen its `columns` and a `list` block of `filters`, `identity`, `rowOpens`, and `defaultLimit` (`null` when the query is not paged), into `screen-contracts.generated.ts`.
- `ListPage` replaces `RichListLayout`. It draws the header with the page's one command zone, the toolbar with filters and the count, the results as a table, the bulk bar when one is given, and the pager, from the list screen's contract. It chooses each cell by column kind, links the whole row through its name column, and draws the state it is given.
- A page template marks its root `data-state` with the state it draws and draws the state named by `litespec-state` in the address when the template draws that state, so `litespec ui audit` reaches each declared state. Each offered command is a control marked `data-command` with its use case identifier.
- `value-format` writes money and moments from the entry point's pattern options, and money stays exact decimal text from the record to the cell. `template-helpers` holds the state tokens, the forced state read, and the command shape that the page templates share.
- The `archetype` field stays stack-neutral: `litespec/core/ui-page-types#keep-screen-archetype-stack-neutral` replaces the non-rendering rule, and each stack pack maps every archetype to its default page template.
- `litespec sync` writes a `detail` block for a detail screen (the read query, the route identity, and the query's scalar outputs as `facts` with column kinds) and a `form` block for a form screen (the command and its caller-origin inputs as `fields`, in record order, without the input that the created route names) into `screen-contracts.generated.ts`.
- `HomePage` replaces `DashboardLayout`: it draws the header with the one command zone, the attention items, the summary figures (money through the entry point's money pattern), and the rest of the content in cards of equal height. `DetailPage` replaces `DetailPageLayout` and `MasterDetailLayout`: it draws the header with status and commands, the facts of the read query as a description list, the document beside the facts, and the activity, and a `master` snippet draws the list pane beside the detail with the narrow-width switch between them.
- `FormPage` draws a form from the command's inputs: `controlOf` derives each control from the record type and the option count, the error summary (`ErrorSummary`, its own UI Registry item) takes focus after a refused submit and links each error to its field, a refusal sentence sits beside the field its rule governs, and a changed draft asks the person to stay or leave through `guard` while `beforeunload` covers closing the tab.
- `FormFields` draws the fields of a command's inputs and `UnsavedChangesGuard` asks before a changed draft is left; `FormPage` composes both, and the wizard, settings, workbench, sign-in and report pages use the same two items.
- `litespec sync` also writes `settings` (one section for each offered command), `report` (the query, its parameters and columns, and the export commands), `workbench` (the read facts and one decision for each offered command) and the `form` block for a wizard screen.
- `WizardPage` replaces `WizardPageLayout` and `SettingsPage` replaces `SettingsPageLayout`. `WizardPage` draws the step list, the current step's fields, the answers with a change link back to each step, and the one final command; Next validates only its step. `SettingsPage` draws a section rail and one form for each section with its own draft, Save and refusal; a Save is primary only while its section is changed.
- `WorkbenchPage` draws one record with the evidence beside the decision: the facts (through `FactList`), an optional document and modes, and one decision at a time with its fields and one primary button. `ReportPage` draws the parameters, the results table with an exact totals row and negative money in the destructive colour with a true minus, the sections a route passes, and the export commands.
- `AuthPage` replaces `ShellAuth`, `OutcomePage` draws what happened and the next step, and `LandingPage` draws the one next job. `FactList` draws record facts as a description list formatted by column kind, and `DetailPage` draws its facts through it.
- `litespec sync` writes `template` into each screen contract: the component name of the default page template of the screen's archetype, read from `defaultTemplateFor` in `registry/registry.json`, where exactly one item names each of the twelve archetypes (`litespec-maintain validate` checks it). The task packet prints it as `Page template`.
- `litespec scaffold screen/<id>` writes the route for that template, filled from the contract and the records it names: labels, columns, commands, state tokens and the leave guard where the template has one, with empty typed data constants that name the query to read and no placeholder text. A record that cannot fill the template, such as a list whose query returns no row identity, makes the command refuse the screen and write nothing.
- `litespec ui registry add <name>` writes the item and every UI Registry item it needs, in dependency order, and writes nothing when any target file holds different content. It lists the upstream primitives the consumer's `src/lib/components/ui/` lacks and the packages its `package.json` lacks as `needs primitive` and `needs package` lines, and installs neither; `--format json` carries `added`, `unchanged`, `needsPrimitives` and `needsPackages`.
- `Money` draws one exact amount with its currency code in the entry point's money pattern, and `MoneyInput` takes a typed amount in the locale's separators, refuses a value with more decimals than the currency has and never rounds it. `money-input-helpers` holds the parse, the edit text and the value comparison.
- `LineItemsEditor` edits the lines of an itemized expense or a journal in a native table, with one stock input per cell, a running total or a debit and credit balance computed with exact decimals, Remove with Undo, and each line drawn as a block of labeled cells on a phone. `line-items-helpers` holds the arithmetic and the cell checks.
- `FileUpload` holds one file per field: it checks the type and size before the upload starts, shows progress, keeps the previous file when a new one is refused, and offers Replace and Remove with Undo. `DocumentViewer` draws one document beside its record in a frame of constant height and embeds only listed image types and PDF from safe addresses. `Timeline` lists what happened to a record in time order with no control that edits an entry. `ReviewAndConfirm` draws the answers with a change link each, a declaration, one primary confirm command and a refusal alert before the heading.
- `FormFields` draws a `file` field with `FileUpload` and a list of objects with `LineItemsEditor` when the route supplies `uploads` or `lineItems`, as it draws a money field with the money control; the pages pass both through, the review step shows a file's name and size and a list's line count and total, and an error summary item for a failed line cell links to that cell. `FormValue` now also holds an uploaded file and the lines of a list, so a route that reads a money value narrows it with `moneyPartsOf`.
- `PeriodPicker` picks a month, quarter, fiscal year, year or custom range with previous and next steps and an optional comparison. A whole-month period compares with the same number of months before it and any other range with the same number of days before it, and the same period last year clamps 29 February to 28 February. `CapacityMeter` draws used, held and free capacity with the state as a word beside the bar. `ConditionBuilder` edits a nested all-or-any rule with limits on depth and conditions. `CalendarView` draws a month, week and agenda view and shows the agenda on a narrow container. `PermissionMatrix` draws roles against capabilities with row, column and locked cells.
- `ReportTree` draws indented report rows with exact subtotals, expand and collapse, and a drill link, `ReconciliationMatcher` pairs statement lines with ledger entries on exact amount and currency, and `ImportMapper` reads a CSV file by RFC 4180, maps its columns to fields and reviews the rows before the commit. `TimeInput` and `DateTimeInput` bind an instant with its offset, refuse a wall time the zone skips and ask which instant a repeated wall time means. `TimeSeriesChart`, `FunnelChart` and `Sparkline` draw a missing period as a gap, print every rate and value as text and name the first value, the last value and the direction of a sparkline.
- `ReportPage` takes `period` (the two date parameters are drawn by `PeriodPicker`, and `onApply` receives the comparison period), `tree` (the results draw as a `ReportTree` with exact subtotals, and a row whose parent is missing draws the error state with the reason) and `summary` (a snippet for charts between the parameters and the results). `WorkbenchPage` takes `workspace`, a snippet that replaces the record view, and `workspaceDirty` so unsaved work in it counts for the unsaved-changes guard. `SettingsPage` takes `sectionBody`, `discard` and `onDiscard` so a section can hold a `PermissionMatrix` or a `ConditionBuilder`, and a section without fields draws only its body. `HomePage` takes `figure`, a snippet drawn beside each figure, and `MetricStrip` takes the same snippet.
- `FormFields` draws a `date-time` field with `DateTimeInput` when the route supplies `dateTimes` (zones, labels, hour cycle); the draft holds the instant with its offset, a wall time that falls in a gap or repeats blocks submit until it is resolved, and a date without a time is invalid and never dropped. `TemplateCommand` takes `disabled`, and every template draws it.
- The shell, page frame, data table and report tree print without navigation, commands, selection controls or clipped tables: the sidebar, topbar, commands and skip link are hidden in print media, a table region shows all its rows with a repeated header row and no inner scroll, and a row does not break across pages.
- The UI Registry Preview gallery draws a page by its slug first and by its archetype otherwise, so an archetype can have more than one fixture screen; it gains a Claimwick reconciliation workbench, a spend report with category subtotals, and an import wizard.
- An extension can own UI Registry items: an extension entry in `litespec.manifest.yaml` may list `registryItems`, an item names its extension in `meta.extension`, `litespec ui registry list` and `show` print it, and `add` installs an extension item only when the project selects the extension. `litespec-maintain validate` reports `REGISTRY_EXTENSION_UNKNOWN`, `REGISTRY_EXTENSION_LISTING` and `REGISTRY_EXTENSION_DEPENDENCY`.
- `public-surfaces` and `check-in` are the first extensions that own UI Registry items. `public-surfaces` owns `HoldTimer` (a countdown that warns before expiry, speaks at four moments only, and offers an extend action only when the route supplies one), `PublicShell` (a skip link, one main region and a navigation that wraps below 40rem), `TicketView` (a printable ticket whose void state says so in words and draws no code graphic) and the contrast helpers that check tenant colors against the WCAG 2.2 minimums with the unrounded ratio. `check-in` owns `CheckInPanel` (manual search beside an optional camera scan) and `SyncStatus`, and draws a check made offline as queued, never as admitted. Both pages sit under `docs/packs/svelte/ext/`, and each ships its provisions, a Preview demo and stress rows.
- `FactList` draws its change links as one link button whether they leave the page or stay on it.
- `ListPage`, `ReportPage` and `WorkbenchPage` take `onRetry` and `labels.retry` and draw the retry button of their error state, as `HomePage` and `DetailPage` already did.
- An input of kind `id` that identifies an aggregate is route-bound when the screen's route has a `<aggregate>Id` parameter and the command takes exactly one input that identifies it. The screen contract carries `fromRoute` on that field, the form, workbench, settings and wizard templates draw no control for it, and the scaffold fills it from the route parameter.
- The route health sweep no longer reports `focus-visible-missing` for a disabled control, including one inside a disabled fieldset.
- `ListPage` draws every row and no pager for a list whose contract has `defaultLimit: null`, the paging mode `none`, and `showsPager` returns false for a page size of `null`.
- The stack page requires four strict TypeScript flags: `noUncheckedIndexedAccess`, `noImplicitOverride`, `noFallthroughCasesInSwitch` and `verbatimModuleSyntax`. `exactOptionalPropertyTypes` is no longer required, because nine verbatim upstream primitive files fail under it. The manifest records a second named local edit to the upstream primitives, a return in `chart-tooltip` that lets it compile under `noUncheckedIndexedAccess`.
- The starter's records declare the entry point `formats` and the `forbidden` and `not-found` states of its list and record screens, so its three routes draw each state from the contract.
- `@litespec/route-template` takes no options. It reads the route's `litespec` mark and the `template` line of that screen in `screen-contracts.generated.ts`, reports a route that does not render that template, and joins the recommended config.
- `pnpm --dir apps/registry test:pages` runs the page contracts over every Pages gallery page, state, width and theme: one visible `h1` in the one `main` landmark, a skip link as the first Tab stop that moves focus into `main`, a name on each repeated landmark, and a Tab order that follows the document with no stop hidden or covered.
- The `frame-left-edge-drift` sensor measures each region against the nearest `data-frame` element above it, so a page that draws its own content column, such as the centered sign-in card, marks it.
- `PageFrame` names its body region `body`, so `content` names only the home page's rest region. `QueueList` draws a lone section as a captioned group instead of a one-tab list. The `refusal` region joins the region vocabulary of the usage contract.
- `EmptyState` draws no border of its own, because the region it sits in supplies the frame.
- `litespec init --bootstrap` stamps the running LiteSpec package version (including release candidate suffixes) into `apps/api/Directory.Packages.props` and `apps/web/package.json` via `__LITESPEC_VERSION__` alongside `.config/dotnet-tools.json` and `.litespec/project.yaml`, preventing `toolchain-drift` on prerelease starters.

### Part M: Software Factory Sync Targets, Concurrent Serve IPC, Verification, and Iteration Speed

- `litespec sync` introduces code-generation targets `efcore-repositories`, `pipeline-definitions`, `use-case-messages`, `webapi-transport`, `svelte-use-case-hooks`, `typed-ids`, `aggregate-states`, `domain-events`, `domain-exceptions`, `marten-repositories`, and `module-wiring`. Generated and scaffolded use-case files align with `ClosedFolderLayerChecks` under `Application/UseCases/{Aggregates|Module}/{UseCase}/` and `WebApi/{Aggregates|Module}/{UseCase}/`.
- `litespec serve` adds concurrent IPC (`litespec serve call`) and `litespec_plan_waves` MCP tool support; `litespec verify --full` runs probes, adversarial checks, persistence compatibility, UI audit, and filmstrip in one command; `litespec model review --intent` audits intent provenance transitively through requirements; `litespec new process` scaffolds process records; and `rule-sibling-uncited` exempts tenant-erasure process step commands.
- `@litespec/eslint-plugin` scopes `route-layout-vocabulary` to `src/routes/**/*.svelte` (leaving product-specific `src/lib/domain/` components free to style themselves), fixes non-color utility false positives, supports trailing wildcard prefix patterns in `route-imports` `allow`, adds `allowFiles` on `no-raw-color` with glob and app-relative entries, and exposes `createRecommendedConfig` and `recommendedWith` helpers that build the recommended config with consumer overrides.
- `check-in` and `public-surfaces` UI Registry items add route-supplied camera decoder support, optional verified offline-manifest mode (`offlineMode: 'manifest'`), extensible outcome tones, `PublicShell` `embedded` mode with `banner`/`locale`/`footer` snippets, and explicit non-extendable `HoldTimer` copy.
- `litespec model check --verbose` prints per-phase load and top-8 slowest check timings in milliseconds, and `litespec-maintain publish-local` accepts repeatable `--consumer` flags (packing once and restoring consumers concurrently) with `corepack pnpm` fallback and elapsed phase timings.

### Part N: UI Registry Template and Item Upgrades

- Page templates forward the guard states `signedOut` and `noBusiness` to `PageFrame`, which draws them with the guard title, description and action a route passes through `guardTitle`, `guardDescription`, `guardActionHref` and `guardActionLabel`; `?litespec-state=` never forces a guard state, because the nine forced tokens stay the record state tokens. `PageFrame` counts its header commands by their `data-command` markers against its cap of four and warns in development only, so a production page never crashes over its header.
- `ListPage` pages by cursor through `onLoadMore` and `hasMore` and binds toolbar search through `searchValue` and `onSearch` or a route-drawn `search` snippet; `FormPage` and `WizardPage` draw one submitted command at a time from the contract `forms` through `commandId`; `WorkbenchPage` draws its modes as `aria-pressed` toggle buttons from its prop or the contract modes and draws no fact list for a decisions-only contract; `AuthPage` draws `providers` and `body` snippets above and in place of the credential form.
- `DataTable` takes `maxHeight`, a `no-data` or `no-match` `emptyMode` with `onClearFilters`, `countText`, and a `selectionBar` snippet; `TableToolbar` draws a route `chips` snippet and badges secondary filters through `activeSecondaryCount`, its `FacetPopover` searches by default past eight options or through `searchable`, its `ActiveFilterChips` collapse past `maxVisibleNarrow` at narrow widths, and its `PaginationBar` draws a page jump past twenty pages through `showPageJump`. `FileUpload` holds a multi-file queue the route owns through `files` and `onFilesSelected`, `DetailDrawer` steps a queue through `onPrevious`, `onNext` and `positionLabel` and holds dismissal through `preventClose`, and `ReportTree` hides zero leaves through `hideZeroRows` and states a caller-computed imbalance through `imbalanceMessage`.
- `DateInput` and `DateRangePicker` take a caller `error` over their own labels, `Combobox` reports its typed query through `onSearchChange`, `MultiSelectCombobox` collapses selected chips past `maxVisibleChips`, and `ReadinessChecklist` and `WizardStepper` take localized state words for blocking, ready and recommended steps and for completed, skipped and upcoming steps.

### Part O: Package Pins, Boundary Proof, Sync Completeness, and Tool Hardening

- The manifest pins the LiteBus packages to `8.2+`, including `LiteBus.Testing.Hosting` and `LiteBus.Analyzers`, and backend tests prove each boundary at its own tier of the Boundary-First Proof Pyramid: Domain rules with explicit inputs alone, use-case and reaction behavior through the real mediator and database, plumbing and persistence against the selected provider, HTTP contracts through the real host, and live verification against the running product. The build reports `LB1032` for a lowered LiteBus declaration.
- `litespec sync` writes the complete screen contracts the page templates read: every submitted command of a form or wizard screen, the report queries with their parameters, columns and exports, and the workbench facts, decisions and modes, so a scaffolded route fills its template from the contract alone.
- `litespec ui registry add` and `upgrade` keep `.litespec/ui-registry.lock.yaml` at the consumer root beside `.litespec/project.yaml`, whichever Svelte frontend folder receives the copied items, and record each written file with the SHA-256 hash of this release's copy.
- `litespec ui audit` reports an unintended inner vertical scrollbar as `inner-vertical-scrollbar`; the project file's optional `verify.ui` block forwards its states, storage state, widths, schemes and routes to the `ui-audit` stage of `litespec verify --full`; and the axe-core sensor finds its script through the consumer's `@axe-core/playwright` install, including a nested or pnpm-store `axe-core` copy, and fails naming `@axe-core/playwright` when the consumer holds none.
- `litespec serve` replaces its file watchers when a rebuild reads a changed configuration, so a root created after startup is watched from that rebuild on, and an MCP tool call returns a flagged error result when the last reload failed instead of answering from the stale model; `litespec_task_packet` refuses a format other than text or json.
- Analyzer calibrations land with the rules they correct: `LS1001` allows `System.Diagnostics.UnreachableException` and reads of `Type.Name` in Domain and treats a rulebook model namespace as the inner layer it is, the parameter-budget analyzers count the dependencies their budgets state, and the test-assertion analyzer accepts the assertions the boundary tiers state.
- `litespec-maintain validate` scans `AGENTS.md` as prose while skipping the tool-written Fuse region between its markers, `litespec model check` caches parsed syntax trees and skips checker layers a change does not claim, and `litespec init --bootstrap` preflights the skill folders it writes against the running release version before writing them, with the starter carrying the pinned LiteBus 8.2+ packages.

### Part P: High-Automation Sync Targets Across .NET and Svelte

- `litespec sync` dispatches 44 target kinds across `dotnet` and `svelte` (`refusal-codes`, `permissions`, `event-decisions`, `closed-sets`, `module-wiring`, `cast`, `typed-ids`, `aggregate-states`, `aggregate-transition-guards`, `domain-events`, `domain-exceptions`, `contract-events`, `rule-tables`, `persistence-registry`, `marten-repositories`, `efcore-repositories`, `marten-configurations`, `efcore-configurations`, `read-models`, `read-model-projectors`, `cross-module-readers`, `scope-lookups`, `outbox-wiring`, `pipeline-definitions`, `validators`, `settings-accessors`, `use-case-messages`, `command-handlers`, `query-handlers`, `reaction-dispatch`, `external-systems`, `notifications`, `webapi-transport`, `mcp-tools`, `telemetry-wiring`, `calculation-examples`, `aggregate-transitions`, `scenario-harness`, `scenario-tests`, `browser-scenario-harness`, `svelte-use-case-hooks`, `screen-data-slices`, `screen-forms`, `screen-shells`). Orphaned `*.generated.cs` files, `*.generated.ts` and `*.generated.svelte.ts` files under `src/lib/screens/`, and `*ScreenShell.generated.svelte` files are removed on subsequent sync runs.
- Domain and contract targets generate `typed-ids` (`<Aggregate>Id.generated.cs` as `public readonly record struct` in `Contracts/` or `internal readonly record struct` in `Domain/`, with `New()`, `From`, `Parse`, `TryParse`, and `allowNewInContracts`), `aggregate-states` (`<Aggregate>State.generated.cs` abstract partial records with `Code`, `FromCode`, and `TryFromCode`), `aggregate-transition-guards` (`{Root}.generated.cs` partial aggregate guards invoking `partial void {Act}Body`), `domain-events` (resolving cross-module `identifies` namespaces), `domain-exceptions` (`parameterless`, `message`, and `message-and-id` `exceptionConstructor` modes with `IsNotFound` and `IsUnprocessable`), `contract-events` (`[MessageContract(..., 1)]`, `IEvent` / `IIntegrationEvent`, `SchemaFingerprint`, and `From` factories), `rule-tables` (static dated tables with `TryFind`, `EffectiveOn`, and `RefersTo`), `closed-sets`, and `use-case-messages` (positional or init-property records, `placement: contracts`, and static cross-module dispatch factories).
- Application and pipeline targets generate `pipeline-definitions` (`<Message>Definitions.generated.cs` emitting LiteBus 8.2.0 `AuthorizationDeclaration.Authorized` via `AccessPolicies`, separate `IAuditDefinition<T>` and `IAuditTargetDefinition<T>`, `ITenancyDefinition<T>`, `ReplayResult = true` with `ReleaseClaimWhen`, and `HoldDeclaration`), `validators` (`ICommandValidator<T>` / `IQueryValidator<T>` checking scalar rules, `contentTypes`, `maxSize`, and nested lists with `partial void ValidateAdditional`), `settings-accessors` (`{Pascal}SettingAccessor.generated.cs` enforcing `default`, bounds, choices, and `outOfRange`), `command-handlers` (`{Message}Handler.generated.cs` honoring `clockAbstraction`, conditional persistence on `bool` acts, and sync or async partial hooks), `query-handlers` (`ReadById` and `ListPaged` with `offset` or `opaque-cursor` `pagingStyle`, `hybrid-sqlite` splitting, and `DocumentSql.StateIs*` filters), `reaction-dispatch` (reaction handlers, scheduled jobs, and process state/orchestrators), and `notifications` (`{Pascal}Notification.generated.cs`, `{Pascal}NotificationDeduplicationKey.generated.cs`, `{Pascal}NotificationDispatcher.generated.cs`, and `NotificationRegistry.generated.cs`).
- Persistence, read-model, and cross-module targets generate `efcore-configurations` (`relational` converters and `hybrid-sqlite` `MapHybridAggregate<T>` with shadow `Payload`, `Version`, and `ValueComparer` mappings), `efcore-repositories` (partial CRUD plus `hybrid-sqlite` `FindLocal<T>`, `LoadForWriteAsync`, `StageHybrid`, `RemoveHybrid`, and `EraseWorkspaceAsync`), `marten-configurations` (per-root or per-module `marten-module-store` configurations with `DocumentAlias`, optimistic concurrency, `martenTenancy: row-level|session`, `schemaPerModule`, and `indexStrategy`), `marten-repositories` (partial CRUD over `MartenDocumentRepository<T, TId>` with `LoadedAggregates`), `persistence-registry`, `read-models` (flat sealed records or EF Core partial classes in `ReadModels/` or `Contracts/`), `read-model-projectors` (partial `IEventHandler<TEvent>` handlers applying `from`, `accumulate`, `erasedBy`, and `removedBy`), `cross-module-readers` (`Contracts/{Plural}/I{Pascal}Reader.generated.cs` and `Infrastructure/Readers/` Marten or EF Core implementations), `scope-lookups` (`IScopeOwnerLookup<TId>` and `IScopeEventLookup<TId>`), `outbox-wiring` (`IDomainEventTranslator<T>` and `{Module}OutboxWiring.generated.cs` with `VerifyEventProducers`), and `module-wiring`.
- Transport, integration, proof, and telemetry targets generate `webapi-transport` (body `Request` or `[AsParameters]` `Route`/`QueryString`, `Response`, `EndpointContract`, and `Endpoint.generated.cs` with `{param:guid}` constraints, `Results<...>`, `LiteSpecEndpointMetadata`, `endpointStyle`, `sessionBinder`, and `moneyWireAmount`), `mcp-tools` (`{Stem}McpTool.generated.cs` for `ai-mcp`), `external-systems` (ports, models, adapters, `Add{Pascal}HttpClient`, and optional `{Pascal}PortStub.generated.cs`), `telemetry-wiring` (`{Module}TelemetryWiring.generated.cs` stamping `litespec.use_case`, `litespec.rules`, and `litespec.refusal`), `calculation-examples`, `aggregate-transitions`, `scenario-harness`, `scenario-tests` (probe, example theory, and `competesWith` concurrency race tests), and `browser-scenario-harness` (`scenarios.gen.ts`).
- Svelte targets generate `svelte-use-case-hooks` (`use-case-hooks.generated.ts` integrating HeyAPI SDK functions, `*Options`, `*Mutation`, `*QueryKey`, Zod edge parsing, `ApiProblem<UseCaseRefusalCode>`, query invalidation, and `audience` profiles), `screen-data-slices` (`queries.generated.ts`, `commands.generated.ts`, `prefetch.generated.ts`, and `+page.ts` loaders respecting `slices: custom`, `transport: server-session`, and `offlineCapable`), `screen-forms` (`forms.generated.svelte.ts` runes controllers over `@tanstack/svelte-form` and HeyAPI Zod schemas), and `screen-shells` (opt-in `ListScreenShell.generated.svelte`, `DetailScreenShell.generated.svelte`, `FormScreenShell.generated.svelte`, and `SettingsScreenShell.generated.svelte` when `shell: generated`).

### Part Q: Cross-Module Analyzers, ESLint Rules, Serve Traceability, and Starters

- Roslyn analyzer `LS2072` reports constructing another module's command directly with `new` outside its owning module, generated dispatch factories, and test projects so cross-module callers pass explicit tenant and idempotency settings via `{CommandName}Dispatch.ForSystem`.
- `@litespec/eslint-plugin` completes its 22-rule `configs.recommended` preset with 9 coding-discipline and contract rules: `no-raw-fetch`, `no-manual-query-keys`, `no-legacy-svelte-stores`, `no-state-sync-effect`, `module-entry-imports`, `use-shared-form-creator`, `exhaustive-refusal-handling`, `route-permission-gate`, and `thin-route-script`. `createRecommendedConfig` and `recommendedWith` omit undefined `files`, `ignores`, and `rules` entries when cloning for ESLint 10 flat config validation.
- `litespec serve` adds `litespec_trace` (shortest cross-layer paths across records, code, OpenAPI, screens, and tests), `litespec_screen_gaps` (structured file-and-line fix packets for `missing-query-call`, `missing-mutation-call`, `missing-permission-gate`, `missing-refusal-case`, `missing-invalidation`, and `uncaught-prefetch`), and `litespec_plan_waves --diff` (filtering waves to slices impacted by a git diff). One unified warm snapshot service backs `litespec serve` and `litespec book` with SSE freshness deltas and a Live Traceability Heatmap.
- `litespec init` adds `--persistence <marten|efcore>` and ships both `dotnet-svelte` (Marten) and `dotnet-svelte-efcore` (EF Core) runnable bootstrap starters with the full `sync` target set enabled, running `litespec sync` automatically at the end of `--bootstrap`.
- `litespec verify` and `litespec verify production-smoke` validate generated `telemetry-wiring` files and readiness `telemetry` payloads against the `litespec.use_case`, `litespec.rules`, and `litespec.refusal` attributes, reporting failures as `telemetry-wiring-failed`.
- `litespec model check` adds 13 semantic, choreography, and frontend contract finding codes: `frontend-hooks-disabled`, `event-resolution-unknown`, `webhook-event-unproduced`, `placeholder-probe-mismatch`, `frontend-refusal-unhandled`, `process-step-unreachable`, `process-step-duplicate`, `process-correlation-unscoped`, `compensation-missing`, `dead-letter-incomplete`, `contract-event-type-drift`, `integration-event-pii-undeclared`, and `integration-event-unused`.

<!-- generated:provision-diff -->
### Provision Changes Since v6.0.0

Added (640):

- `litespec/core/access#admit-the-system-identity-on-every-system-run-use-case`
- `litespec/core/access#authenticate-every-caller-through-a-declared-authentication-kind`
- `litespec/core/access#authorize-every-use-case-through-a-declared-grant`
- `litespec/core/access#describe-every-served-content-entry-with-its-serving-fields`
- `litespec/core/access#evaluate-access-in-one-order`
- `litespec/core/access#limit-the-age-of-a-sign-in`
- `litespec/core/access#model-a-hosted-sign-in-as-use-cases`
- `litespec/core/access#name-every-authorization-precondition`
- `litespec/core/access#name-the-caller-identity-of-a-self-scope`
- `litespec/core/agent#check-your-own-change-before-handing-it-back`
- `litespec/core/agent#exercise-changed-use-cases-through-the-running-stack`
- `litespec/core/agent#extend-closed-sets-only-by-justified-declaration`
- `litespec/core/agent#follow-the-record-not-the-neighbour`
- `litespec/core/agent#inspect-rendered-screens-before-a-sweep`
- `litespec/core/agent#prefer-globally-unambiguous-names`
- `litespec/core/agent#raise-a-spec-gap-instead-of-bending-the-code`
- `litespec/core/agent#review-changed-use-cases-from-an-independent-packet`
- `litespec/core/agent#scope-every-convention-to-files-it-governs`
- `litespec/core/agent#write-only-rules-you-have-seen-hold`
- `litespec/core/audit#audit-only-selected-commands`
- `litespec/core/audit#commit-a-success-record-with-its-business-change`
- `litespec/core/audit#correct-mistakes-with-a-new-record`
- `litespec/core/audit#declare-which-commands-are-audited`
- `litespec/core/audit#delete-expired-records-through-a-separate-operator-account`
- `litespec/core/audit#enforce-append-only-through-storage-privilege`
- `litespec/core/audit#keep-secrets-and-payment-data-from-the-trail`
- `litespec/core/audit#record-each-segment-deletion-in-the-following-segment`
- `litespec/core/audit#record-every-attempt-outcome`
- `litespec/core/audit#record-refused-authorization`
- `litespec/core/audit#record-the-audit-adoption-decision`
- `litespec/core/audit#scope-every-record-to-its-tenant`
- `litespec/core/audit#segment-the-audit-chain-by-category-and-calendar-year`
- `litespec/core/audit#write-an-unsuccessful-record-outside-the-failed-transaction`
- `litespec/core/authoring#keep-prose-paragraphs-short-and-plain`
- `litespec/core/authoring#open-each-page-with-a-lead`
- `litespec/core/authoring#validate-each-template-against-the-record-schema`
- `litespec/core/automation#decide-current-truth-in-the-owning-module`
- `litespec/core/automation#declare-each-read-model-field-from-a-published-field`
- `litespec/core/automation#declare-the-outcomes-of-each-reaction-and-job`
- `litespec/core/automation#end-reaction-and-job-scenarios-in-the-run-result`
- `litespec/core/automation#erase-a-read-model-personal-field-with-its-owner`
- `litespec/core/automation#keep-failure-handling-on-the-reaction-or-job`
- `litespec/core/automation#keep-validity-apart-from-storage`
- `litespec/core/automation#move-a-state-by-time-with-a-timed-transition`
- `litespec/core/automation#name-the-step-a-compensating-reaction-undoes`
- `litespec/core/automation#publish-every-module-event-from-the-event-it-translates`
- `litespec/core/automation#raise-completion-only-when-every-module-is-done`
- `litespec/core/automation#retry-a-refused-step-after-its-held-wait`
- `litespec/core/automation#run-at-most-one-use-case-from-a-reaction-or-job`
- `litespec/core/automation#run-each-effect-on-its-own`
- `litespec/core/automation#settle-every-async-outcome-in-visible-states`
- `litespec/core/automation#subscribe-to-every-module-event`
- `litespec/core/backend-api#authorize-every-file-download-through-its-owning-use-case`
- `litespec/core/backend-api#bind-route-identity-to-typed-identifiers`
- `litespec/core/backend-api#bound-collection-queries`
- `litespec/core/backend-api#bound-every-file-upload`
- `litespec/core/backend-api#declare-stable-operation-metadata-in-the-contract`
- `litespec/core/backend-api#keep-each-endpoint-to-one-operation-mapping`
- `litespec/core/backend-api#keep-numeric-transport-types-precise`
- `litespec/core/backend-api#keep-one-name-for-a-use-case-across-layers`
- `litespec/core/backend-api#model-a-monetary-value-as-one-object`
- `litespec/core/backend-api#name-the-use-case-on-every-published-operation`
- `litespec/core/backend-api#place-agent-tool-adapters-outside-webapi`
- `litespec/core/backend-api#prove-every-upload-type-from-its-content`
- `litespec/core/backend-api#publish-each-closed-set-as-a-contract-enumeration`
- `litespec/core/backend-api#publish-each-decimal-with-a-strict-schema-type`
- `litespec/core/backend-api#publish-each-typed-identifier-with-an-explicit-format`
- `litespec/core/backend-api#publish-empty-responses-as-no-content-or-concrete-models`
- `litespec/core/backend-api#require-the-marker-header-on-cookie-authenticated-writes`
- `litespec/core/backend-api#resolve-session-and-workspace-through-shared-binding`
- `litespec/core/backend-api#return-stable-problem-details`
- `litespec/core/backend-api#store-every-upload-through-infrastructure`
- `litespec/core/backend-application#ask-another-module-one-question-through-a-decision-port`
- `litespec/core/backend-application#build-collaborators-through-the-container`
- `litespec/core/backend-application#confirm-downstream-completion-through-an-upstream-command`
- `litespec/core/backend-application#declare-a-port-only-for-what-the-module-does-not-compute`
- `litespec/core/backend-application#declare-every-commands-edge-on-the-sender`
- `litespec/core/backend-application#declare-every-port-in-the-module-ports-folder`
- `litespec/core/backend-application#declare-shared-access-conditions-as-composable-policies`
- `litespec/core/backend-application#declare-the-audit-target-and-reason-beside-the-message`
- `litespec/core/backend-application#dispatch-only-declared-effect-edges`
- `litespec/core/backend-application#enforce-target-authorization-in-the-pipeline`
- `litespec/core/backend-application#implement-one-outcome-path-per-command`
- `litespec/core/backend-application#issue-per-record-work-from-a-job`
- `litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage`
- `litespec/core/backend-application#keep-query-handlers-free-of-writes`
- `litespec/core/backend-application#keep-repository-reads-out-of-loops`
- `litespec/core/backend-application#keep-use-case-folders-small`
- `litespec/core/backend-application#organize-application-by-use-case`
- `litespec/core/backend-application#parse-raw-input-with-a-pure-message-parser`
- `litespec/core/backend-application#project-non-trivial-results-with-a-pure-use-case-mapping`
- `litespec/core/backend-application#project-queries-directly`
- `litespec/core/backend-application#read-another-modules-state-through-a-read-model`
- `litespec/core/backend-application#read-time-from-the-scoped-clock`
- `litespec/core/backend-application#refuse-a-lost-race-as-a-conflict`
- `litespec/core/backend-application#return-only-declared-results-and-refusals`
- `litespec/core/backend-application#send-cross-module-queries-and-commands-through-the-mediator`
- `litespec/core/backend-application#send-public-commands-in-process`
- `litespec/core/backend-application#separate-input-validation-from-invariants`
- `litespec/core/backend-application#stage-declared-module-and-integration-events-in-the-commit`
- `litespec/core/backend-application#use-this-use-case-layout`
- `litespec/core/backend-application#validate-query-input`
- `litespec/core/backend-application#write-only-aggregates-the-record-names`
- `litespec/core/backend-architecture#give-each-use-case-its-own-models`
- `litespec/core/backend-architecture#give-every-module-relationship-one-direction`
- `litespec/core/backend-architecture#group-a-folder-that-holds-past-twelve-files`
- `litespec/core/backend-architecture#keep-composition-modules-as-leaves`
- `litespec/core/backend-architecture#keep-process-modules-as-leaves`
- `litespec/core/backend-architecture#merge-modules-that-need-each-others-model`
- `litespec/core/backend-architecture#organize-code-by-module-aggregate-and-use-case`
- `litespec/core/backend-architecture#own-each-layers-contract-types`
- `litespec/core/backend-architecture#place-a-type-at-the-lowest-folder-that-holds-its-consumers`
- `litespec/core/backend-architecture#point-dependencies-inward`
- `litespec/core/backend-architecture#produce-file-formats-in-infrastructure`
- `litespec/core/backend-architecture#read-another-module-only-through-its-contracts`
- `litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant`
- `litespec/core/backend-architecture#send-commands-and-queries-upstream`
- `litespec/core/backend-domain#change-each-aggregate-through-its-marked-act`
- `litespec/core/backend-domain#document-every-public-domain-contract`
- `litespec/core/backend-domain#give-each-use-case-its-own-act`
- `litespec/core/backend-domain#keep-binary-floating-point-out-of-exact-quantities`
- `litespec/core/backend-domain#model-money-with-exact-decimal-values`
- `litespec/core/backend-domain#organize-a-module-by-aggregate-and-concept`
- `litespec/core/backend-domain#pass-nondeterministic-values-into-domain`
- `litespec/core/backend-domain#place-every-part-type-in-its-aggregates-folder`
- `litespec/core/backend-domain#raise-the-declared-events-from-the-marked-act`
- `litespec/core/backend-domain#reach-an-aggregate-only-through-its-root`
- `litespec/core/backend-domain#reference-other-aggregates-by-id`
- `litespec/core/backend-domain#treat-aggregates-as-consistency-boundaries`
- `litespec/core/backend-domain#use-stateless-domain-services-for-ownerless-rules`
- `litespec/core/backend-persistence#add-read-documents-for-query-shaped-data`
- `litespec/core/backend-persistence#apply-reviewed-sqlite-migrations-on-single-instance-startup`
- `litespec/core/backend-persistence#assign-document-numbers-from-a-sequence`
- `litespec/core/backend-persistence#commit-each-command-pipeline-once`
- `litespec/core/backend-persistence#control-production-schema-changes`
- `litespec/core/backend-persistence#enforce-uniqueness-in-the-store`
- `litespec/core/backend-persistence#evolve-stored-document-contracts-explicitly`
- `litespec/core/backend-persistence#keep-uniqueness-out-of-handlers`
- `litespec/core/backend-persistence#page-and-filter-collection-queries-in-the-store`
- `litespec/core/backend-persistence#query-through-the-read-session`
- `litespec/core/backend-persistence#stage-aggregate-writes-through-domain-repositories`
- `litespec/core/backend-persistence#use-one-persistence-folder`
- `litespec/core/backend-persistence#use-one-session-per-command`
- `litespec/core/backend-persistence#version-every-aggregate`
- `litespec/core/backend-persistence#version-every-stored-aggregate`
- `litespec/core/concurrency#compare-caller-and-stored-versions-in-one-transaction`
- `litespec/core/concurrency#delay-irreversible-provider-calls`
- `litespec/core/concurrency#document-write-conflict-behavior`
- `litespec/core/concurrency#reject-conflicting-key-reuse`
- `litespec/core/concurrency#reject-silent-overwrites`
- `litespec/core/concurrency#replay-completed-results`
- `litespec/core/concurrency#store-idempotency-state-atomically`
- `litespec/core/designing#automate-every-deterministic-step-from-init-to-release-gate`
- `litespec/core/designing#build-extensible-mechanisms-and-populate-values-on-demand`
- `litespec/core/designing#change-every-instance-of-a-shape-in-one-change`
- `litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes`
- `litespec/core/designing#deliver-each-record-type-complete`
- `litespec/core/designing#give-a-record-with-its-own-reasoning-its-own-folder`
- `litespec/core/designing#give-every-type-field-and-value-a-reader`
- `litespec/core/designing#hold-one-thing-in-each-record`
- `litespec/core/designing#keep-generators-templates-and-analyzers-on-one-contract`
- `litespec/core/designing#shape-each-record-type-for-its-next-field`
- `litespec/core/designing#state-each-deviation-from-a-design-rule`
- `litespec/core/designing#update-a-design-rule-that-keeps-bending`
- `litespec/core/domain-model#bind-a-rule-table-table-to-an-external-pack`
- `litespec/core/domain-model#cite-varying-values-from-rule-tables`
- `litespec/core/domain-model#close-the-value-set-of-every-meaning-column`
- `litespec/core/domain-model#cover-every-date-in-use`
- `litespec/core/domain-model#date-every-rule-table-row`
- `litespec/core/domain-model#keep-each-rule-statement-short`
- `litespec/core/domain-model#keep-one-home-for-each-rule-calculation-and-projection`
- `litespec/core/domain-model#keep-rule-table-rows-from-overlapping`
- `litespec/core/domain-model#keep-technical-state-out-of-behavior`
- `litespec/core/domain-model#name-every-spanned-aggregate-in-binds`
- `litespec/core/domain-model#name-the-record-each-law-rule-restates`
- `litespec/core/domain-model#record-when-each-frozen-value-freezes-and-where-it-lives`
- `litespec/core/domain-model#state-each-rules-source`
- `litespec/core/domain-model#state-one-condition-per-rule`
- `litespec/core/domain-model#state-the-sign-of-every-amount`
- `litespec/core/domain-model#state-what-an-empty-table-will-hold`
- `litespec/core/domain-model#state-what-each-rule-governs`
- `litespec/core/edges#describe-every-integration-event-the-product-sends-or-receives`
- `litespec/core/edges#give-every-screen-a-route-or-a-host`
- `litespec/core/edges#limit-each-screen-to-steps-its-use-cases-serve`
- `litespec/core/edges#name-each-external-system-for-its-role`
- `litespec/core/edges#name-how-every-inbound-integration-event-arrives`
- `litespec/core/edges#name-the-actor-each-external-system-represents`
- `litespec/core/edges#publish-every-outbound-integration-event-from-the-event-it-translates`
- `litespec/core/edges#state-the-density-and-voice-of-each-entry-point`
- `litespec/core/edges#state-the-outcome-of-every-outside-call`
- `litespec/core/edges#state-the-vendor-of-each-external-system`
- `litespec/core/edges#write-the-sentence-a-person-reads-on-each-refusal`
- `litespec/core/integrations#process-duplicate-messages-safely`
- `litespec/core/integrations#protect-non-idempotent-calls`
- `litespec/core/integrations#reject-formula-leading-import-values`
- `litespec/core/integrations#verify-inbound-provider-messages`
- `litespec/core/intent#branch-a-flow-only-between-its-steps`
- `litespec/core/intent#build-nothing-from-a-direction`
- `litespec/core/intent#cite-the-direction-a-decision-keeps-open`
- `litespec/core/intent#keep-actors-to-people-organizations-and-systems`
- `litespec/core/intent#keep-dates-and-priorities-out-of-directions`
- `litespec/core/intent#lead-each-flow-toward-the-record-it-exists-for`
- `litespec/core/intent#move-every-goal-with-a-flow-or-a-quality-requirement`
- `litespec/core/intent#name-every-actor-from-a-flow-a-problem-or-an-access-position`
- `litespec/core/intent#perform-each-flow-step-with-an-actor`
- `litespec/core/intent#place-product-wide-commitments-as-product-requirements`
- `litespec/core/intent#reach-every-flow-step-by-a-path`
- `litespec/core/intent#record-goal-outcomes-as-observations`
- `litespec/core/intent#record-research-with-its-question-conclusion-and-sources`
- `litespec/core/intent#state-each-decision-with-context-and-choice`
- `litespec/core/intent#state-each-direction-in-its-statement`
- `litespec/core/intent#state-each-flow-blocker-as-a-step-failure`
- `litespec/core/intent#state-the-brand-on-the-product`
- `litespec/core/intent#state-when-each-flow-finishes`
- `litespec/core/intent#state-when-each-flow-starts`
- `litespec/core/intent#summarize-every-flow-before-its-steps`
- `litespec/core/intent#write-flow-steps-as-sentences-with-ids`
- `litespec/core/jobs#allow-completion-only-with-a-current-fencing-value`
- `litespec/core/jobs#escape-formula-leading-export-values`
- `litespec/core/jobs#name-a-varying-time-zone-by-its-source`
- `litespec/core/jobs#record-the-schedule-on-the-job-record`
- `litespec/core/jobs#resume-batch-work-from-its-cursor`
- `litespec/core/jobs#run-one-command-per-selected-item`
- `litespec/core/jobs#scope-command-idempotency-by-occurrence`
- `litespec/core/jobs#scope-export-output-to-the-tenant`
- `litespec/core/jobs#state-clock-behavior-for-business-local-schedules`
- `litespec/core/jobs#tolerate-duplicate-execution`
- `litespec/core/language#read-each-field-name-in-its-record-type`
- `litespec/core/lifecycle#default-to-hard-delete`
- `litespec/core/lifecycle#preserve-legal-hold-data`
- `litespec/core/locale#keep-stable-error-codes-locale-neutral`
- `litespec/core/locale#preserve-locale-neutral-business-data`
- `litespec/core/maintaining#derive-a-general-rule-from-a-consumer-need`
- `litespec/core/maintaining#keep-consumers-out-of-litespec`
- `litespec/core/maintaining#model-a-reported-spec-gap-before-more-code`
- `litespec/core/maintaining#propose-a-repeated-custom-intent-for-promotion`
- `litespec/core/model#cite-rule-table-instead-of-literal-values`
- `litespec/core/model#declare-cross-module-references-in-depends-on`
- `litespec/core/model#hold-module-rules-in-rule-folders`
- `litespec/core/model#keep-each-name-unique-in-its-record-type`
- `litespec/core/model#keep-one-records-own-reason-on-that-record`
- `litespec/core/model#keep-the-whole-specification-in-the-records`
- `litespec/core/model#make-explanation-files-optional-human-notes`
- `litespec/core/model#name-records-in-prose-by-their-identifiers`
- `litespec/core/model#name-the-field-to-use-instead-in-schema-errors`
- `litespec/core/model#place-a-record-by-its-content-and-link-it-by-its-reason`
- `litespec/core/model#point-every-link-up`
- `litespec/core/model#report-one-shape-in-schema-errors`
- `litespec/core/model#serve-every-flow-step`
- `litespec/core/model#state-what-a-reader-needs-on-the-record-and-check-each-copy`
- `litespec/core/model#sync-record-determined-code-from-the-records`
- `litespec/core/outbox#accept-repeated-delivery`
- `litespec/core/outbox#decide-every-domain-event-outcome`
- `litespec/core/outbox#deploy-readers-before-writers`
- `litespec/core/outbox#keep-published-events-available-for-read-model-rebuilds`
- `litespec/core/outbox#reject-independent-outbox-commits`
- `litespec/core/outbox#release-claim-transactions-before-calls`
- `litespec/core/outbox#retry-delivery-with-bounded-backoff-and-jitter`
- `litespec/core/outbox#stage-messages-with-business-work`
- `litespec/core/outbox#wait-for-target-acceptance-before-completing`
- `litespec/core/principles#add-new-machinery-only-for-a-current-requirement`
- `litespec/core/principles#bound-proof-execution-to-the-host`
- `litespec/core/principles#close-the-proof-loop-across-every-stack-and-boundary`
- `litespec/core/principles#confine-atomic-consistency-to-one-use-case`
- `litespec/core/principles#enforce-every-claimed-layer-to-equal-depth`
- `litespec/core/principles#generate-everything-the-records-determine`
- `litespec/core/principles#guarantee-the-spec-with-a-green-proof-layer`
- `litespec/core/principles#keep-varying-facts-in-data-not-hardcoded-assumptions`
- `litespec/core/principles#separate-the-author-from-the-oracle`
- `litespec/core/principles#share-no-transaction-across-an-edge`
- `litespec/core/principles#weigh-declared-directions-on-core-changes`
- `litespec/core/privacy#enforce-a-data-class-through-its-aggregate`
- `litespec/core/privacy#erase-tenant-data-inside-each-module`
- `litespec/core/privacy#name-every-erasing-module-in-the-tenant-erasure-process`
- `litespec/core/privacy#pause-deletion-while-a-hold-stands`
- `litespec/core/privacy#round-an-event-start-to-a-calendar-end`
- `litespec/core/release#boot-the-production-configuration-before-release`
- `litespec/core/release#run-one-litespec-build`
- `litespec/core/release#verify-connected-flows`
- `litespec/core/rulebooks#check-shape-at-compile-time-and-dates-at-startup`
- `litespec/core/rulebooks#give-each-rulebook-one-model`
- `litespec/core/rulebooks#keep-variant-sets-free-of-logic`
- `litespec/core/rulebooks#localize-explained-rule-table-rows`
- `litespec/core/rulebooks#name-a-role-not-a-row`
- `litespec/core/rulebooks#read-each-rulebook-through-its-model`
- `litespec/core/rulebooks#read-rules-by-role-and-date`
- `litespec/core/rulebooks#refuse-a-missing-rule-with-a-reason`
- `litespec/core/rulebooks#validate-rule-tables-before-serving`
- `litespec/core/scopes#set-a-rule-aside-only-through-a-recorded-waiver`
- `litespec/core/tenancy#define-tenant-isolation`
- `litespec/core/tenancy#isolate-administrative-cross-tenant-access`
- `litespec/core/tenancy#limit-every-delegation-in-time`
- `litespec/core/tenancy#reject-unrestricted-tenant-input`
- `litespec/core/tenancy#resolve-tenant-identity-from-trusted-context`
- `litespec/core/tenancy#scope-persistence-sessions-to-the-tenant`
- `litespec/core/tenancy#scope-tenant-owned-records`
- `litespec/core/tenancy#verify-actor-and-target-tenancy`
- `litespec/core/testing#mirror-production-module-names`
- `litespec/core/ui-content#draw-each-series-in-its-own-color`
- `litespec/core/ui-content#format-values-through-one-provided-locale`
- `litespec/core/ui-content#place-help-beside-the-subject-it-explains`
- `litespec/core/ui-content#receive-labels-and-formatted-values-from-the-caller`
- `litespec/core/ui-content#state-each-fact-once-per-screen`
- `litespec/core/ui-content#state-task-critical-facts-on-the-page`
- `litespec/core/ui-content#use-consistent-copy-casing`
- `litespec/core/ui-ia#add-detail-without-removing-default-content`
- `litespec/core/ui-ia#cap-each-non-hub-screen-at-four-offered-commands`
- `litespec/core/ui-ia#compose-each-screen-from-its-owners-queries`
- `litespec/core/ui-ia#declare-each-screen-job-and-page-type`
- `litespec/core/ui-ia#declare-navigation-on-each-browser-entry-point`
- `litespec/core/ui-ia#derive-navigation-from-user-jobs-not-aggregates`
- `litespec/core/ui-ia#follow-overview-section-list-detail-navigation`
- `litespec/core/ui-ia#give-each-record-kind-one-detail-page`
- `litespec/core/ui-ia#keep-required-steps-on-the-default-level`
- `litespec/core/ui-ia#name-each-display-state-with-one-of-the-nine-tokens`
- `litespec/core/ui-ia#offer-detail-in-place`
- `litespec/core/ui-ia#read-dashboard-summaries-from-module-owned-queries`
- `litespec/core/ui-ia#show-a-carried-document-beside-its-record`
- `litespec/core/ui-ia#store-the-detail-level-with-the-person`
- `litespec/core/ui-ia#use-plain-labels-on-default-level-screens`
- `litespec/core/ui-page-types#keep-screen-archetype-stack-neutral`
- `litespec/core/ui-page-types#match-archetype-to-behavioral-job`
- `litespec/core/ui-page-types#select-one-screen-archetype`
- `litespec/core/ui-patterns#decide-row-actions-per-table`
- `litespec/core/ui-patterns#document-defaults-and-alternatives-for-multi-option-patterns`
- `litespec/core/ui-patterns#keep-contracts-and-verification-independent-of-the-ui-registry`
- `litespec/core/ui-patterns#map-stack-ui-registry-items-to-core-patterns`
- `litespec/core/ui-patterns#place-each-feedback-message-beside-its-cause`
- `litespec/core/ui-patterns#record-the-pattern-source-of-each-ui-registry-item`
- `litespec/core/ui-patterns#undo-reversible-removals-and-confirm-irreversible-commands`
- `litespec/core/ui-patterns#verify-every-ui-registry-option`
- `litespec/core/ui-verification#audit-each-route-in-its-application-states`
- `litespec/core/ui-verification#match-the-default-locale-on-a-fresh-anonymous-load`
- `litespec/core/ui-verification#read-ui-settings-from-the-project-file`
- `litespec/core/ui-verification#render-cast-seeded-html-filmstrip`
- `litespec/core/ui-verification#render-shared-components-with-stress-content`
- `litespec/core/ui-verification#run-end-to-end-flow-journeys`
- `litespec/core/ui-verification#run-instant-static-gates`
- `litespec/core/ui-verification#run-route-health-on-every-route`
- `litespec/core/ui-verification#verify-interactive-overlay-dismissal`
- `litespec/core/use-cases#bind-every-keyed-setting-in-one-marked-element`
- `litespec/core/use-cases#carry-every-key-placeholder`
- `litespec/core/use-cases#change-one-aggregate-in-each-command`
- `litespec/core/use-cases#cite-the-invariants-most-writers-cite`
- `litespec/core/use-cases#declare-consistency-on-multi-aggregate-commands`
- `litespec/core/use-cases#declare-each-aggregates-refusals-once`
- `litespec/core/use-cases#declare-each-modules-refusals-once`
- `litespec/core/use-cases#declare-the-result-a-scenario-ends-in`
- `litespec/core/use-cases#give-each-rule-boundary-its-own-scenario`
- `litespec/core/use-cases#give-every-tenant-setting-a-change-use-case`
- `litespec/core/use-cases#hold-every-cross-aggregate-guard-until-commit`
- `litespec/core/use-cases#keep-each-scenario-inside-its-operation`
- `litespec/core/use-cases#list-the-consumer-modules-of-a-public-query`
- `litespec/core/use-cases#list-the-sending-modules-of-a-public-command`
- `litespec/core/use-cases#mark-every-provider-verified-input`
- `litespec/core/use-cases#name-every-aggregate-a-use-case-writes-or-reads`
- `litespec/core/use-cases#name-only-a-provided-way-out-in-each-refusal-sentence`
- `litespec/core/use-cases#name-the-idempotency-of-every-command`
- `litespec/core/use-cases#name-the-use-case-that-decides-a-stale-figure`
- `litespec/core/use-cases#prove-every-guard-against-a-competing-command`
- `litespec/core/use-cases#return-every-caller-supplied-identifier-from-a-reachable-query`
- `litespec/core/use-cases#run-follow-on-work-only-from-reactions-and-jobs`
- `litespec/core/use-cases#state-the-exposure-of-every-use-case`
- `litespec/core/use-cases#state-what-a-replay-does`
- `litespec/core/use-cases#summarize-every-use-case`
- `litespec/core/use-cases#tie-every-setting-default-to-a-requirement`
- `litespec/core/use-cases#type-every-output-field`
- `litespec/core/waivers#cover-each-finding-with-one-waiver`
- `litespec/core/waivers#name-the-records-that-close-a-gap`
- `litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver`
- `litespec/core/waivers#record-accepted-gaps-as-waivers`
- `litespec/core/waivers#state-the-kind-of-every-waiver`
- `litespec/core/writing#keep-raw-refusal-codes-out-of-product-copy`
- `litespec/core/writing#write-human-docs-for-the-cold-reader`
- `litespec/core/writing#write-machine-read-fields-in-present-tense`
- `litespec/ext/ai-mcp#authenticate-hosted-mcp-with-scoped-oauth`
- `litespec/ext/ai-mcp#mark-untrusted-content-and-bound-mcp-writes`
- `litespec/ext/delivery#link-each-operations-file-to-its-decision`
- `litespec/ext/delivery#link-every-runbook-to-its-caller`
- `litespec/packs/dotnet/api#bind-session-and-workspace-with-a-shared-parameter-binder`
- `litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes`
- `litespec/packs/dotnet/api#convert-money-with-the-platform-converter`
- `litespec/packs/dotnet/api#exclude-mvc-controllers-from-the-stack`
- `litespec/packs/dotnet/api#keep-domain-types-out-of-webapi`
- `litespec/packs/dotnet/api#keep-endpoint-models-in-requests-and-responses-folders`
- `litespec/packs/dotnet/api#map-failures-to-statuses-in-the-global-exception-handler`
- `litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder`
- `litespec/packs/dotnet/api#publish-every-client-read-operation-in-openapi`
- `litespec/packs/dotnet/api#refuse-empty-endpoint-marker-interfaces`
- `litespec/packs/dotnet/api#register-openapi-schema-transformers-in-platform`
- `litespec/packs/dotnet/api#return-typed-results-from-each-endpoint`
- `litespec/packs/dotnet/application#bind-command-handlers-to-load-call-and-stage`
- `litespec/packs/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis`
- `litespec/packs/dotnet/application#call-shared-logic-instead-of-copying-it`
- `litespec/packs/dotnet/application#declare-each-hold-beside-its-guarded-command`
- `litespec/packs/dotnet/application#declare-each-pipeline-position-beside-its-message`
- `litespec/packs/dotnet/application#dispatch-declared-effects-through-their-entry-points`
- `litespec/packs/dotnet/application#inject-the-execution-context-instead-of-reading-ambient-state`
- `litespec/packs/dotnet/application#keep-nested-types-in-models-and-definitions-folders`
- `litespec/packs/dotnet/application#parse-raw-input-with-a-pure-message-parser`
- `litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases`
- `litespec/packs/dotnet/application#project-non-trivial-results-with-a-pure-use-case-mapping`
- `litespec/packs/dotnet/application#stage-aggregates-through-single-capability-repository-verbs`
- `litespec/packs/dotnet/application#subscribe-each-reaction-handler-to-its-declared-triggers`
- `litespec/packs/dotnet/application#write-validators-only-for-messages-with-structural-rules`
- `litespec/packs/dotnet/architecture#compile-each-contracts-folder-as-its-own-project`
- `litespec/packs/dotnet/architecture#compile-each-rulebook-as-a-model-project-with-its-set-projects`
- `litespec/packs/dotnet/architecture#expose-only-contracts-and-the-entry-point`
- `litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file`
- `litespec/packs/dotnet/architecture#hold-each-layer-in-its-own-folder`
- `litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders`
- `litespec/packs/dotnet/architecture#keep-business-values-in-the-kernel`
- `litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level`
- `litespec/packs/dotnet/architecture#keep-composition-in-hosts`
- `litespec/packs/dotnet/architecture#keep-each-identifier-with-its-owner`
- `litespec/packs/dotnet/architecture#keep-host-endpoints-in-hosts`
- `litespec/packs/dotnet/architecture#keep-implementation-types-internal`
- `litespec/packs/dotnet/architecture#keep-technical-capabilities-in-the-platform`
- `litespec/packs/dotnet/architecture#keep-use-case-folders-isolated`
- `litespec/packs/dotnet/architecture#mirror-modules-aggregates-and-use-cases-in-one-namespace-tree`
- `litespec/packs/dotnet/architecture#name-no-business-identifier-in-the-platform`
- `litespec/packs/dotnet/architecture#place-each-process-orchestrator-in-application-processes`
- `litespec/packs/dotnet/architecture#place-each-read-model-in-its-top-level-read-models-folder`
- `litespec/packs/dotnet/architecture#plug-modules-into-the-platform-through-contributions`
- `litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project`
- `litespec/packs/dotnet/architecture#reach-another-module-only-through-contracts`
- `litespec/packs/dotnet/architecture#reference-rulebook-models-from-modules-and-sets-from-hosts`
- `litespec/packs/dotnet/architecture#register-each-module-through-its-entry-point`
- `litespec/packs/dotnet/architecture#separate-the-kernel-the-platform-and-the-modules`
- `litespec/packs/dotnet/config#bind-every-keyed-setting-in-one-options-class`
- `litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root`
- `litespec/packs/dotnet/domain#declare-shared-domain-contracts-once-in-the-kernel`
- `litespec/packs/dotnet/domain#define-the-shared-domain-contracts-once`
- `litespec/packs/dotnet/domain#implement-domain-services-as-stateless-classes`
- `litespec/packs/dotnet/domain#keep-asynchronous-reads-out-of-domain`
- `litespec/packs/dotnet/domain#keep-clock-reads-and-random-values-out-of-domain`
- `litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns`
- `litespec/packs/dotnet/domain#keep-double-and-float-out-of-exact-quantities`
- `litespec/packs/dotnet/domain#keep-repository-interfaces-in-domain`
- `litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain`
- `litespec/packs/dotnet/domain#mark-each-state-changing-root-method-with-its-use-case`
- `litespec/packs/dotnet/domain#model-child-entities-as-sealed-classes`
- `litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records`
- `litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums`
- `litespec/packs/dotnet/domain#name-aggregate-parts-after-their-root`
- `litespec/packs/dotnet/domain#offer-a-non-throwing-parse-on-validated-value-types`
- `litespec/packs/dotnet/domain#raise-immutable-domain-facts`
- `litespec/packs/dotnet/domain#reference-other-aggregates-by-typed-identifier`
- `litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions`
- `litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action`
- `litespec/packs/dotnet/domain#throw-only-refusal-codes-the-module-owns`
- `litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers`
- `litespec/packs/dotnet/naming#keep-implementation-style-consistent`
- `litespec/packs/dotnet/naming#match-c-files-and-primary-types`
- `litespec/packs/dotnet/naming#name-every-event-type-by-its-kind`
- `litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason`
- `litespec/packs/dotnet/naming#put-the-cancellation-token-last`
- `litespec/packs/dotnet/packages#run-litespec-analyzers-in-the-business-projects-and-hosts`
- `litespec/packs/dotnet/persistence#compare-typed-identifiers-by-their-underlying-values-in-queries`
- `litespec/packs/dotnet/persistence#keep-pipeline-owned-collaborators-out-of-handlers`
- `litespec/packs/dotnet/persistence#load-documents-keyed-by-typed-identifiers-one-at-a-time`
- `litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories`
- `litespec/packs/dotnet/persistence#store-each-aggregate-root-as-its-own-document`
- `litespec/packs/dotnet/stack#declare-marked-events-and-exceptions-as-partial-types`
- `litespec/packs/dotnet/stack#generate-runtime-values-from-the-records`
- `litespec/packs/dotnet/stack#generate-the-registry-permissions-and-roles-from-the-records`
- `litespec/packs/dotnet/stack#identify-an-aggregate-root-by-its-mark-and-state-record`
- `litespec/packs/dotnet/stack#read-every-declared-web-and-worker-host`
- `litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader`
- `litespec/packs/dotnet/stack#report-a-stack-root-that-matches-no-folder`
- `litespec/packs/dotnet/stack#write-each-mark-in-the-declared-style`
- `litespec/packs/dotnet/testing#keep-closed-test-folder-sets`
- `litespec/packs/dotnet/testing#keep-support-folders-free-of-tests`
- `litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test`
- `litespec/packs/dotnet/testing#name-scenario-methods-from-scenario-slugs`
- `litespec/packs/dotnet/testing#split-domain-tests-by-module-at-large-size`
- `litespec/packs/dotnet/testing#use-one-pinned-testing-library-stack`
- `litespec/packs/dotnet/testing#use-test-and-support-role-suffixes`
- `litespec/packs/dotnet/workspace#exclude-development-shortcuts-from-release-builds`
- `litespec/packs/svelte/components#enforce-trusted-types-on-raw-markup`
- `litespec/packs/svelte/components#keep-blocks-free-of-module-and-route-imports`
- `litespec/packs/svelte/components#keep-component-boundaries-typed`
- `litespec/packs/svelte/components#keep-unused-variable-checks-enabled`
- `litespec/packs/svelte/components#move-decision-logic-from-components-into-pure-modules`
- `litespec/packs/svelte/components#never-double-wrap-self-labeled-domain-inputs`
- `litespec/packs/svelte/components#never-place-a-button-link-inside-alert-description`
- `litespec/packs/svelte/components#place-each-feedback-message-beside-its-cause`
- `litespec/packs/svelte/components#refuse-non-const-assertions-in-page-code`
- `litespec/packs/svelte/components#render-closed-set-enums-as-localized-selects`
- `litespec/packs/svelte/components#render-raw-html-through-the-stack-sink`
- `litespec/packs/svelte/components#require-a-typed-name-for-permanent-deletion`
- `litespec/packs/svelte/components#reserve-tabs-for-panels-and-use-toggle-buttons-for-filters`
- `litespec/packs/svelte/components#type-a-known-past-date-without-a-calendar`
- `litespec/packs/svelte/components#undo-reversible-removals-and-confirm-irreversible-commands`
- `litespec/packs/svelte/components#use-links-with-aria-current-for-navigation-rows`
- `litespec/packs/svelte/components#wrap-registry-input-items-in-field`
- `litespec/packs/svelte/data#add-the-stack-query-plugin-to-the-client-generator`
- `litespec/packs/svelte/data#bind-form-controllers-to-generated-schemas-and-field-problems`
- `litespec/packs/svelte/data#build-a-web-form-on-the-shared-form-entry-point`
- `litespec/packs/svelte/data#derive-synced-values-from-source-state`
- `litespec/packs/svelte/data#export-the-generated-route-helpers-from-the-module-entry-point`
- `litespec/packs/svelte/data#expose-generated-schemas-and-query-options-from-the-product-package`
- `litespec/packs/svelte/data#keep-dictionaries-in-one-folder-per-locale`
- `litespec/packs/svelte/data#keep-generated-screen-data-slices-authoritative`
- `litespec/packs/svelte/data#keep-request-state-in-svelte-context`
- `litespec/packs/svelte/data#name-every-filter-axis-in-query-keys`
- `litespec/packs/svelte/data#page-a-list-on-the-server-or-in-the-client-never-both`
- `litespec/packs/svelte/data#prefetch-route-data-without-failing-the-load`
- `litespec/packs/svelte/data#read-route-words-in-the-readers-language`
- `litespec/packs/svelte/data#read-server-state-through-app-state-getters`
- `litespec/packs/svelte/data#resolve-copy-through-the-stack-dictionary-library`
- `litespec/packs/svelte/data#supply-the-idempotency-key-value-in-generated-routes`
- `litespec/packs/svelte/data#use-generated-contracts-directly-in-routes-and-modules`
- `litespec/packs/svelte/ext/check-in#announce-only-the-sync-state-word`
- `litespec/packs/svelte/ext/check-in#draw-an-offline-check-as-queued-until-the-server-admits-it`
- `litespec/packs/svelte/ext/check-in#offer-manual-entry-beside-scan`
- `litespec/packs/svelte/ext/check-in#state-each-outcome-in-words-and-an-icon`
- `litespec/packs/svelte/ext/check-in#supply-the-online-flag-from-the-routes-own-probe`
- `litespec/packs/svelte/ext/check-in#take-the-online-flag-and-the-clock-as-arguments`
- `litespec/packs/svelte/ext/public-surfaces#announce-a-hold-only-at-its-thresholds`
- `litespec/packs/svelte/ext/public-surfaces#check-tenant-colors-before-a-theme-is-saved`
- `litespec/packs/svelte/ext/public-surfaces#draw-one-main-region-and-a-skip-link-in-a-public-shell`
- `litespec/packs/svelte/ext/public-surfaces#draw-the-reference-code-as-selectable-text`
- `litespec/packs/svelte/ext/public-surfaces#hide-ticket-actions-when-it-prints`
- `litespec/packs/svelte/ext/public-surfaces#keep-public-navigation-visible-on-narrow-screens`
- `litespec/packs/svelte/ext/public-surfaces#mark-a-void-ticket-in-words-and-draw-no-code`
- `litespec/packs/svelte/ext/public-surfaces#show-a-holds-phase-as-a-word`
- `litespec/packs/svelte/ext/public-surfaces#show-a-warning-before-a-hold-expires`
- `litespec/packs/svelte/ext/public-surfaces#use-the-frame-width-tokens-in-a-public-shell`
- `litespec/packs/svelte/rendering#declare-titles-and-indexing-policy-on-every-route`
- `litespec/packs/svelte/rendering#show-route-failure-on-the-error-surface`
- `litespec/packs/svelte/stack#keep-route-group-names-in-router-syntax`
- `litespec/packs/svelte/stack#resolve-imports-through-the-lib-alias`
- `litespec/packs/svelte/stack#write-components-in-runes-mode`
- `litespec/packs/svelte/stack#write-the-file-extension-in-each-import`
- `litespec/packs/svelte/structure#apply-strict-typescript-flags`
- `litespec/packs/svelte/structure#check-locale-dictionaries-against-entry-points`
- `litespec/packs/svelte/structure#expose-one-public-entry-point-per-module`
- `litespec/packs/svelte/structure#generate-the-records-file-into-the-frame`
- `litespec/packs/svelte/structure#group-the-web-frame-by-capability`
- `litespec/packs/svelte/structure#keep-one-fixed-file-name-per-module-role`
- `litespec/packs/svelte/structure#keep-routes-thin`
- `litespec/packs/svelte/structure#keep-web-layouts-error-surfaces-and-route-groups-unmarked`
- `litespec/packs/svelte/structure#locate-the-frame-in-the-app-folder`
- `litespec/packs/svelte/structure#mark-each-use-case-module-with-its-use-case`
- `litespec/packs/svelte/structure#mark-each-web-route-entry-with-its-screen`
- `litespec/packs/svelte/structure#name-route-variables-apart-from-rune-names`
- `litespec/packs/svelte/structure#reach-other-modules-only-through-entry-points`
- `litespec/packs/svelte/structure#refuse-generic-utility-folder-names`
- `litespec/packs/svelte/structure#refuse-stack-specific-folder-names`
- `litespec/packs/svelte/structure#report-dead-exports-with-knip`
- `litespec/packs/svelte/structure#separate-use-case-api-slices-from-component-folders`
- `litespec/packs/svelte/structure#use-the-frontend-application-tree`
- `litespec/packs/svelte/structure#use-the-generated-route-tree`
- `litespec/packs/svelte/structure#use-the-stack-file-extension`
- `litespec/packs/svelte/testing#keep-web-test-mocks-to-the-stack-libraries`
- `litespec/packs/svelte/testing#refuse-a-test-without-an-assertion`
- `litespec/packs/svelte/ui-package#ask-before-a-changed-form-is-left`
- `litespec/packs/svelte/ui-package#bind-a-moment-as-an-instant-with-its-offset`
- `litespec/packs/svelte/ui-package#carry-the-token-block-in-the-application-stylesheet`
- `litespec/packs/svelte/ui-package#check-a-chosen-file-before-it-uploads-and-keep-the-previous-one-on-a-refusal`
- `litespec/packs/svelte/ui-package#commit-an-import-only-when-its-review-lists-no-row-error`
- `litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-blocks`
- `litespec/packs/svelte/ui-package#compose-regions-from-the-layout-primitives`
- `litespec/packs/svelte/ui-package#compute-money-totals-exactly`
- `litespec/packs/svelte/ui-package#decide-row-actions-per-table`
- `litespec/packs/svelte/ui-package#declare-the-usage-contract-of-each-ui-registry-item`
- `litespec/packs/svelte/ui-package#define-the-theme-once-in-the-application-stylesheet`
- `litespec/packs/svelte/ui-package#deliver-each-ui-registry-item-complete`
- `litespec/packs/svelte/ui-package#derive-each-form-control-from-the-field-type`
- `litespec/packs/svelte/ui-package#draw-a-section-save-as-primary-only-while-its-section-has-changes`
- `litespec/packs/svelte/ui-package#draw-exact-totals-for-the-summable-columns-of-a-report`
- `litespec/packs/svelte/ui-package#draw-only-the-documents-the-viewer-lists-as-safe`
- `litespec/packs/svelte/ui-package#draw-part-to-whole-quantities-as-bars-never-as-a-pie-or-donut`
- `litespec/packs/svelte/ui-package#draw-the-state-a-template-is-given-and-mark-it`
- `litespec/packs/svelte/ui-package#fill-the-container-without-margin-or-fixed-width`
- `litespec/packs/svelte/ui-package#give-every-column-one-kind`
- `litespec/packs/svelte/ui-package#hide-chrome-when-each-page-template-prints`
- `litespec/packs/svelte/ui-package#hide-mode-controls-when-no-row-can-act`
- `litespec/packs/svelte/ui-package#install-registry-blocks-as-editable-source`
- `litespec/packs/svelte/ui-package#install-upstream-primitives-inline-from-the-registry`
- `litespec/packs/svelte/ui-package#keep-a-draft-a-save-and-a-refusal-for-each-settings-section`
- `litespec/packs/svelte/ui-package#keep-a-typed-amount-exact-and-refuse-extra-decimals`
- `litespec/packs/svelte/ui-package#keep-contextual-help-out-of-critical-work-paths`
- `litespec/packs/svelte/ui-package#keep-core-ui-registry-items-free-of-extension-dependencies`
- `litespec/packs/svelte/ui-package#keep-layout-choices-out-of-item-options`
- `litespec/packs/svelte/ui-package#keep-non-crud-and-bespoke-screens-on-custom-composition`
- `litespec/packs/svelte/ui-package#keep-one-stable-shell-frame-width`
- `litespec/packs/svelte/ui-package#keep-route-imports-inside-the-boundary`
- `litespec/packs/svelte/ui-package#keep-route-markup-to-the-layout-vocabulary`
- `litespec/packs/svelte/ui-package#keep-row-links-active-on-custom-first-cells`
- `litespec/packs/svelte/ui-package#keep-visible-text-at-12-pixels-or-larger`
- `litespec/packs/svelte/ui-package#leave-the-frame-to-the-template-region`
- `litespec/packs/svelte/ui-package#mark-destructive-single-row-actions`
- `litespec/packs/svelte/ui-package#mark-each-region-and-primitive-with-its-data-region`
- `litespec/packs/svelte/ui-package#move-focus-to-an-error-summary-that-links-each-field-error`
- `litespec/packs/svelte/ui-package#name-one-default-page-template-for-each-archetype`
- `litespec/packs/svelte/ui-package#name-rows-from-readable-text`
- `litespec/packs/svelte/ui-package#one-primary-cta-per-screen-view`
- `litespec/packs/svelte/ui-package#pair-horizontal-overflow-with-hidden-vertical-overflow`
- `litespec/packs/svelte/ui-package#pass-the-page-contracts-on-every-page-template`
- `litespec/packs/svelte/ui-package#place-pagination-outside-the-scroll-container`
- `litespec/packs/svelte/ui-package#prioritize-table-columns-and-outer-pagination`
- `litespec/packs/svelte/ui-package#reach-44-pixels-at-phone-width-through-the-touch-rule`
- `litespec/packs/svelte/ui-package#record-the-pattern-source-and-departures-of-each-ui-registry-item`
- `litespec/packs/svelte/ui-package#refuse-a-control-that-ignores-its-query`
- `litespec/packs/svelte/ui-package#refuse-a-skipped-wall-time-and-ask-which-instant-a-repeated-one-means`
- `litespec/packs/svelte/ui-package#refuse-raw-colors-outside-the-stylesheet`
- `litespec/packs/svelte/ui-package#refuse-thin-wrappers-around-upstream-primitives`
- `litespec/packs/svelte/ui-package#render-each-offered-command-with-its-use-case-marker`
- `litespec/packs/svelte/ui-package#scaffold-the-mapped-page-template-filled-from-the-record`
- `litespec/packs/svelte/ui-package#set-row-height-by-density`
- `litespec/packs/svelte/ui-package#show-a-records-activity-as-read-only-entries-in-time-order`
- `litespec/packs/svelte/ui-package#show-each-fact-once-with-one-command-zone`
- `litespec/packs/svelte/ui-package#show-progress-through-the-progress-primitive`
- `litespec/packs/svelte/ui-package#show-the-answers-with-a-change-link-before-the-final-wizard-command`
- `litespec/packs/svelte/ui-package#smart-default-workbench-mode-and-honest-controls`
- `litespec/packs/svelte/ui-package#solve-layout-with-stock-primitives-before-customizing`
- `litespec/packs/svelte/ui-package#switch-block-layout-at-container-breakpoints`
- `litespec/packs/svelte/ui-package#use-logical-direction-classes`
- `litespec/packs/svelte/ui-package#verify-every-registry-block-and-its-configurable-options`
- `litespec/packs/svelte/ui-package#write-money-and-moments-through-the-value-format-helper`
- `litespec/quality/development#add-a-missing-example-fact-to-the-cast-not-to-the-seed`
- `litespec/quality/development#check-seeded-figures-against-the-cast`
- `litespec/quality/development#keep-development-shortcuts-out-of-release-builds`
- `litespec/quality/development#run-the-api-walker-after-api-boundary-changes`
- `litespec/quality/development#seed-only-development-and-test-environments`
- `litespec/quality/development#show-failure-causes-in-development`
- `litespec/quality/development#start-the-stack-with-one-local-command`
- `litespec/quality/testing#bound-proof-execution-to-the-host`
- `litespec/quality/testing#guarantee-the-spec-with-a-green-proof-layer`
- `litespec/quality/testing#separate-the-author-from-the-oracle`
- `litespec/workspace/design#declare-each-pipeline-concern-in-its-own-class`
- `litespec/workspace/design#give-each-class-one-responsibility`
- `litespec/workspace/design#implement-one-capability-per-class`
- `litespec/workspace/design#name-each-definition-after-its-message-and-concern`
- `litespec/workspace/design#take-shared-behavior-through-composition`
- `litespec/workspace/naming#avoid-primary-constructors-on-classes-and-structs`
- `litespec/workspace/naming#name-every-result-after-its-use-case-and-message-kind`
- `litespec/workspace/naming#place-each-trigger-with-what-it-runs`

Removed (1408):

- `litespec/backend/api#apply-only-coarse-policies-at-the-endpoint`
- `litespec/backend/api#apply-patch-to-a-partial-update`
- `litespec/backend/api#authorize-every-file-download-through-its-owning-use-case`
- `litespec/backend/api#avoid-noise-words-in-field-names`
- `litespec/backend/api#bound-collection-queries`
- `litespec/backend/api#bound-every-file-upload`
- `litespec/backend/api#commit-the-generated-contract-its-consumers-read`
- `litespec/backend/api#declare-a-smaller-collection-maximum`
- `litespec/backend/api#declare-stable-operation-metadata-in-the-contract`
- `litespec/backend/api#defer-error-mapping-to-the-global-handler`
- `litespec/backend/api#expose-development-tooling-in-development-only`
- `litespec/backend/api#generate-the-contract-without-hosted-dependencies`
- `litespec/backend/api#keep-endpoint-dependencies-transport-focused`
- `litespec/backend/api#keep-numeric-transport-types-precise`
- `litespec/backend/api#keep-one-name-for-a-use-case-across-layers`
- `litespec/backend/api#keep-routes-resource-oriented`
- `litespec/backend/api#map-one-operation-per-endpoint`
- `litespec/backend/api#mark-polymorphic-models-with-discriminators`
- `litespec/backend/api#mirror-a-domain-closed-set-as-a-transport-model-of-the-same-shape`
- `litespec/backend/api#model-a-monetary-value-as-one-object`
- `litespec/backend/api#name-boolean-fields-as-conditions`
- `litespec/backend/api#name-failure-pairs-code-and-reason`
- `litespec/backend/api#name-path-parameters-per-resource`
- `litespec/backend/api#name-routes-from-resources`
- `litespec/backend/api#name-the-use-case-on-every-published-operation`
- `litespec/backend/api#name-time-fields-with-at`
- `litespec/backend/api#name-transport-types-by-their-boundary-role`
- `litespec/backend/api#prove-every-upload-type-from-its-content`
- `litespec/backend/api#publish-label-only-sets-as-string-enums`
- `litespec/backend/api#publish-precise-complete-schemas`
- `litespec/backend/api#reflect-enforced-authentication-in-the-contract`
- `litespec/backend/api#reject-a-collapsed-or-borrowed-wire-contract`
- `litespec/backend/api#require-the-marker-header-on-cookie-authenticated-writes`
- `litespec/backend/api#return-stable-problem-details`
- `litespec/backend/api#shape-command-routes-from-the-aggregate-and-the-verb`
- `litespec/backend/api#store-every-upload-through-infrastructure`
- `litespec/backend/api#treat-openapi-as-a-generated-contract`
- `litespec/backend/api#use-consistent-status-codes`
- `litespec/backend/api#use-offsets-for-proven-bounded-datasets`
- `litespec/backend/api#use-opaque-cursors-for-collection-paging`
- `litespec/backend/api#use-standard-field-vocabulary`
- `litespec/backend/api#use-this-endpoint-layout`
- `litespec/backend/api#version-cursors-with-stable-sort-values`
- `litespec/backend/application#build-collaborators-through-the-container`
- `litespec/backend/application#call-external-systems-through-their-ports`
- `litespec/backend/application#declare-a-port-where-its-consumers-meet`
- `litespec/backend/application#declare-audit-values-beside-the-message`
- `litespec/backend/application#declare-every-pipeline-position-beside-the-message`
- `litespec/backend/application#declare-exclusive-holds-beside-the-message`
- `litespec/backend/application#define-narrow-external-ports`
- `litespec/backend/application#dispatch-commands-and-queries-through-separate-entry-points`
- `litespec/backend/application#dispatch-only-declared-effect-edges`
- `litespec/backend/application#emit-declared-integration-events-after-commit`
- `litespec/backend/application#enforce-target-authorization-in-the-pipeline`
- `litespec/backend/application#expose-store-state-through-ports`
- `litespec/backend/application#implement-one-outcome-path-per-command`
- `litespec/backend/application#issue-per-record-work-from-a-job`
- `litespec/backend/application#keep-command-handlers-to-load-call-and-stage`
- `litespec/backend/application#keep-mappings-at-the-owning-boundary`
- `litespec/backend/application#keep-messages-immutable`
- `litespec/backend/application#keep-query-handlers-free-of-writes`
- `litespec/backend/application#keep-reaction-implementations-explicit`
- `litespec/backend/application#load-a-required-record-or-refuse-it`
- `litespec/backend/application#mirror-a-domain-closed-set-in-the-result`
- `litespec/backend/application#model-expected-use-case-refusals-explicitly`
- `litespec/backend/application#organize-application-by-use-case`
- `litespec/backend/application#parse-input-in-the-validator`
- `litespec/backend/application#project-queries-directly`
- `litespec/backend/application#read-no-repository-inside-a-loop`
- `litespec/backend/application#read-settings-through-typed-options`
- `litespec/backend/application#record-a-decision-for-closed-set-narrowing`
- `litespec/backend/application#refuse-a-lost-race-as-a-conflict`
- `litespec/backend/application#report-input-problems-as-validity-findings`
- `litespec/backend/application#return-only-declared-results-and-refusals`
- `litespec/backend/application#return-use-case-results`
- `litespec/backend/application#run-each-job-within-its-declared-selection`
- `litespec/backend/application#run-heavy-work-as-a-request-then-a-build`
- `litespec/backend/application#send-messages-after-commit`
- `litespec/backend/application#send-notifications-through-the-messenger-port`
- `litespec/backend/application#separate-input-validation-from-invariants`
- `litespec/backend/application#shape-query-results-from-declared-output`
- `litespec/backend/application#take-one-timestamp-per-message`
- `litespec/backend/application#take-repositories-from-declared-changes-and-reads`
- `litespec/backend/application#use-this-use-case-layout`
- `litespec/backend/application#validate-query-input`
- `litespec/backend/architecture#compose-each-process-explicitly`
- `litespec/backend/architecture#create-a-worker-project-when-background-work-needs-its-own-process`
- `litespec/backend/architecture#declare-the-execution-host-for-work-that-outlives-a-request`
- `litespec/backend/architecture#keep-business-invariants-in-domain`
- `litespec/backend/architecture#keep-implementation-types-hidden`
- `litespec/backend/architecture#keep-service-registration-in-hosts`
- `litespec/backend/architecture#organize-code-by-module-aggregate-and-use-case`
- `litespec/backend/architecture#own-each-layers-contract-types`
- `litespec/backend/architecture#place-a-type-at-the-lowest-folder-that-holds-its-consumers`
- `litespec/backend/architecture#point-dependencies-inward`
- `litespec/backend/architecture#read-another-module-only-through-its-contracts`
- `litespec/backend/architecture#restrict-commands-to-their-own-module-aggregates`
- `litespec/backend/architecture#separate-command-and-query-behavior`
- `litespec/backend/architecture#subscribe-across-modules-only-to-integration-events`
- `litespec/backend/architecture#test-structural-boundaries`
- `litespec/backend/domain#align-id-representations-at-every-boundary`
- `litespec/backend/domain#call-the-marked-act-from-each-command-handler`
- `litespec/backend/domain#create-valid-aggregates-through-named-factories`
- `litespec/backend/domain#declare-cross-record-keys-on-the-aggregate`
- `litespec/backend/domain#define-collection-value-semantics-explicitly`
- `litespec/backend/domain#describe-every-public-domain-contract-in-documentation`
- `litespec/backend/domain#expose-repositories-for-one-aggregate-only`
- `litespec/backend/domain#express-transitions-through-business-methods`
- `litespec/backend/domain#give-each-use-case-its-own-act`
- `litespec/backend/domain#identify-aggregates-with-strongly-typed-version-7-values`
- `litespec/backend/domain#keep-binary-floating-point-out-of-exact-quantities`
- `litespec/backend/domain#keep-child-entities-inside-the-aggregate-boundary`
- `litespec/backend/domain#keep-domain-independent-of-outer-layers`
- `litespec/backend/domain#model-every-aggregate-lifecycle-with-state-types`
- `litespec/backend/domain#model-every-closed-set-of-domain-values-as-a-closed-type-hierarchy`
- `litespec/backend/domain#model-money-with-exact-decimal-values`
- `litespec/backend/domain#organize-a-module-by-aggregate-and-concept`
- `litespec/backend/domain#pass-nondeterministic-values-into-domain`
- `litespec/backend/domain#place-every-constituent-type-in-its-aggregates-folder`
- `litespec/backend/domain#raise-immutable-facts-as-domain-events`
- `litespec/backend/domain#raise-the-declared-events-from-the-marked-act`
- `litespec/backend/domain#raise-the-past-tense-of-a-methods-own-verb`
- `litespec/backend/domain#reference-other-aggregates-by-id`
- `litespec/backend/domain#reject-business-violations-with-dedicated-refusals`
- `litespec/backend/domain#reuse-the-shared-domain-contracts-across-modules`
- `litespec/backend/domain#take-identity-and-events-from-the-project-root-contract`
- `litespec/backend/domain#treat-aggregates-as-consistency-boundaries`
- `litespec/backend/domain#use-immutable-value-objects-for-domain-concepts`
- `litespec/backend/domain#use-one-ubiquitous-language`
- `litespec/backend/domain#use-stateless-domain-services-for-ownerless-rules`
- `litespec/backend/domain#use-these-domain-names`
- `litespec/backend/dotnet/api#declare-operation-metadata-in-the-contract`
- `litespec/backend/dotnet/api#derive-http-statuses-from-refusal-codes`
- `litespec/backend/dotnet/api#exclude-mvc-controllers-from-the-stack`
- `litespec/backend/dotnet/api#keep-programcs-as-composition`
- `litespec/backend/dotnet/api#mark-polymorphic-transport-models-with-discriminators`
- `litespec/backend/dotnet/api#place-endpoints-in-their-use-case-folders`
- `litespec/backend/dotnet/api#use-one-endpoint-per-operation`
- `litespec/backend/dotnet/application#bind-command-handlers-to-load-call-and-stage`
- `litespec/backend/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis`
- `litespec/backend/dotnet/application#dispatch-declared-effects-through-their-entry-points`
- `litespec/backend/dotnet/application#keep-query-handlers-free-of-repositories`
- `litespec/backend/dotnet/application#report-input-problems-as-validity`
- `litespec/backend/dotnet/application#run-reactions-in-dedicated-handlers`
- `litespec/backend/dotnet/application#run-scheduled-jobs-as-hosted-operations`
- `litespec/backend/dotnet/application#use-the-pinned-mediator-entry-points`
- `litespec/backend/dotnet/application#use-the-use-case-folder-layout`
- `litespec/backend/dotnet/architecture#follow-declared-module-dependencies`
- `litespec/backend/dotnet/architecture#follow-layer-direction-in-every-file`
- `litespec/backend/dotnet/architecture#keep-application-types-in-their-layer-folders`
- `litespec/backend/dotnet/architecture#keep-closed-folder-sets-at-every-level`
- `litespec/backend/dotnet/architecture#keep-composition-in-hosts`
- `litespec/backend/dotnet/architecture#keep-host-endpoints-in-hosts`
- `litespec/backend/dotnet/architecture#keep-implementation-types-internal`
- `litespec/backend/dotnet/architecture#keep-use-case-folders-isolated`
- `litespec/backend/dotnet/architecture#mirror-modules-aggregates-and-use-cases-in-one-namespace-tree`
- `litespec/backend/dotnet/architecture#reach-another-module-only-through-contracts`
- `litespec/backend/dotnet/architecture#separate-the-shared-kernel-from-the-modules`
- `litespec/backend/dotnet/architecture#use-one-public-assembly-marker`
- `litespec/backend/dotnet/config#centralize-net-build-settings`
- `litespec/backend/dotnet/config#centralize-nuget-versions`
- `litespec/backend/dotnet/config#commit-the-tool-manifest`
- `litespec/backend/dotnet/config#set-the-sdk-floor-at-the-workspace-root`
- `litespec/backend/dotnet/domain#define-the-shared-domain-contracts-once`
- `litespec/backend/dotnet/domain#document-every-public-domain-contract`
- `litespec/backend/dotnet/domain#implement-domain-services-as-stateless-classes`
- `litespec/backend/dotnet/domain#keep-clock-reads-and-random-values-out-of-domain`
- `litespec/backend/dotnet/domain#keep-domain-free-of-outer-layer-concerns`
- `litespec/backend/dotnet/domain#keep-double-and-float-out-of-exact-quantities`
- `litespec/backend/dotnet/domain#keep-id-representations-aligned-at-every-boundary`
- `litespec/backend/dotnet/domain#keep-repository-interfaces-in-domain`
- `litespec/backend/dotnet/domain#make-money-and-decimal-rules-explicit`
- `litespec/backend/dotnet/domain#mark-each-changing-root-method-with-one-use-case`
- `litespec/backend/dotnet/domain#model-child-entities-as-sealed-classes`
- `litespec/backend/dotnet/domain#model-every-aggregate-lifecycle-with-state-records`
- `litespec/backend/dotnet/domain#model-every-closed-set-of-domain-values-without-enums`
- `litespec/backend/dotnet/domain#model-value-objects-as-records`
- `litespec/backend/dotnet/domain#raise-immutable-domain-facts`
- `litespec/backend/dotnet/domain#reject-business-violations-with-domain-exceptions`
- `litespec/backend/dotnet/domain#use-strongly-typed-version-7-identifiers`
- `litespec/backend/dotnet/domain#use-the-domain-layer-folder-layout`
- `litespec/backend/dotnet/domain#use-the-project-aggregate-root-contract`
- `litespec/backend/dotnet/ext/bdd#assert-observable-outcomes`
- `litespec/backend/dotnet/ext/bdd#avoid-routine-scenario-duplication`
- `litespec/backend/dotnet/ext/bdd#drive-public-behavior`
- `litespec/backend/dotnet/ext/bdd#exclude-production-internals`
- `litespec/backend/dotnet/ext/bdd#group-feature-files-by-module`
- `litespec/backend/dotnet/ext/bdd#isolate-scenario-execution`
- `litespec/backend/dotnet/ext/bdd#keep-steps-vocabulary-scoped`
- `litespec/backend/dotnet/ext/bdd#limit-database-assertions`
- `litespec/backend/dotnet/ext/bdd#limit-scenario-context`
- `litespec/backend/dotnet/ext/bdd#mark-pull-request-scenarios`
- `litespec/backend/dotnet/ext/bdd#own-scenario-data`
- `litespec/backend/dotnet/ext/bdd#preserve-scenario-failures`
- `litespec/backend/dotnet/ext/bdd#prove-a-scenario-from-every-bdd-scenario`
- `litespec/backend/dotnet/ext/bdd#select-shared-critical-examples`
- `litespec/backend/dotnet/ext/bdd#translate-business-phrases`
- `litespec/backend/dotnet/ext/layer-projects#keep-application-dependencies-narrow`
- `litespec/backend/dotnet/ext/layer-projects#keep-domain-package-free`
- `litespec/backend/dotnet/ext/layer-projects#keep-net-production-and-test-projects-separate`
- `litespec/backend/dotnet/ext/layer-projects#keep-one-application-assembly`
- `litespec/backend/dotnet/ext/layer-projects#keep-the-test-projects-the-size-requires`
- `litespec/backend/dotnet/ext/layer-projects#mirror-modules-in-folders-and-namespaces`
- `litespec/backend/dotnet/ext/layer-projects#run-litespecanalyzers-in-every-application-project`
- `litespec/backend/dotnet/ext/layer-projects#use-five-application-projects`
- `litespec/backend/dotnet/ext/layer-projects#use-the-domain-module-layout`
- `litespec/backend/dotnet/ext/layer-projects#use-the-endpoint-folder-layout`
- `litespec/backend/dotnet/ext/layer-projects#use-the-operation-folder-layout`
- `litespec/backend/dotnet/ext/layer-projects#use-the-project-reference-graph`
- `litespec/backend/dotnet/ext/layer-projects#use-this-baseline-package-ownership`
- `litespec/backend/dotnet/ext/layer-projects#use-this-infrastructure-layout`
- `litespec/backend/dotnet/naming#check-architectural-role-suffixes`
- `litespec/backend/dotnet/naming#check-repository-variable-names`
- `litespec/backend/dotnet/naming#check-result-part-names`
- `litespec/backend/dotnet/naming#keep-implementation-style-consistent`
- `litespec/backend/dotnet/naming#match-c-files-and-primary-types`
- `litespec/backend/dotnet/naming#name-no-folder-or-type-for-the-absence-of-a-reason`
- `litespec/backend/dotnet/packages#raise-the-litebus-handler-analyzers-to-errors`
- `litespec/backend/dotnet/packages#reference-only-the-litebus-module-required`
- `litespec/backend/dotnet/packages#run-litespec-analyzers-in-the-business-projects-and-hosts`
- `litespec/backend/dotnet/persistence#apply-optimistic-concurrency-to-every-aggregate-document`
- `litespec/backend/dotnet/persistence#claim-cross-record-keys-with-a-claims-document`
- `litespec/backend/dotnet/persistence#commit-once-in-the-command-pipeline`
- `litespec/backend/dotnet/persistence#enforce-uniqueness-with-marten-unique-indexes`
- `litespec/backend/dotnet/persistence#keep-pipeline-owned-collaborators-out-of-handlers`
- `litespec/backend/dotnet/persistence#map-constraint-violations-with-the-postgresql-refusal-classifier`
- `litespec/backend/dotnet/persistence#map-marten-concurrency-faults-to-conflict-refusals`
- `litespec/backend/dotnet/persistence#query-through-iquerysession`
- `litespec/backend/dotnet/persistence#register-one-scoped-session`
- `litespec/backend/dotnet/persistence#stage-aggregate-writes-through-repositories`
- `litespec/backend/dotnet/persistence#use-the-persistence-layer-folder-layout`
- `litespec/backend/dotnet/stack#declare-dotnet-as-the-backend-stack`
- `litespec/backend/dotnet/stack#declare-marked-events-and-exceptions-as-partial-types`
- `litespec/backend/dotnet/stack#generate-runtime-values-from-the-records`
- `litespec/backend/dotnet/stack#generate-the-registry-permissions-and-roles-from-the-records`
- `litespec/backend/dotnet/stack#identify-an-aggregate-root-by-its-mark-and-state-record`
- `litespec/backend/dotnet/stack#pin-the-test-packages-in-the-manifest`
- `litespec/backend/dotnet/stack#read-every-declared-web-and-worker-host`
- `litespec/backend/dotnet/stack#read-net-code-through-the-stack-reader`
- `litespec/backend/dotnet/stack#report-a-stack-root-that-matches-no-folder`
- `litespec/backend/dotnet/stack#run-mutation-testing-with-stryker-net`
- `litespec/backend/dotnet/stack#start-the-integration-database-in-a-container`
- `litespec/backend/dotnet/stack#test-with-xunit-v3-on-microsoft-testing-platform`
- `litespec/backend/dotnet/stack#write-each-mark-in-the-declared-style`
- `litespec/backend/dotnet/stack#write-test-results-the-model-builder-reads`
- `litespec/backend/dotnet/workspace#keep-one-workspace-solution-beside-the-api-solution`
- `litespec/backend/dotnet/workspace#place-a-workspace-apphost-beside-the-applications-it-runs`
- `litespec/backend/persistence#add-read-documents-for-query-shaped-data`
- `litespec/backend/persistence#assign-document-numbers-from-a-sequence`
- `litespec/backend/persistence#bound-aggregate-document-growth`
- `litespec/backend/persistence#claim-a-cross-record-key-at-commit`
- `litespec/backend/persistence#collect-events-without-a-public-unit-of-work`
- `litespec/backend/persistence#commit-each-command-pipeline-once`
- `litespec/backend/persistence#control-production-schema-changes`
- `litespec/backend/persistence#enforce-uniqueness-in-the-store`
- `litespec/backend/persistence#evolve-stored-document-contracts-explicitly`
- `litespec/backend/persistence#honor-the-declared-consistency-mode`
- `litespec/backend/persistence#keep-mappings-and-aliases-explicit`
- `litespec/backend/persistence#keep-serialization-behavior-out-of-domain`
- `litespec/backend/persistence#keep-uniqueness-out-of-handlers`
- `litespec/backend/persistence#map-a-constraint-violation-to-its-refusal`
- `litespec/backend/persistence#model-a-once-only-rule-as-aggregate-state`
- `litespec/backend/persistence#persist-one-explicit-state-object`
- `litespec/backend/persistence#query-through-the-read-session`
- `litespec/backend/persistence#read-collection-queries-in-the-store-with-paging-and-filters`
- `litespec/backend/persistence#review-query-plans-for-new-indexes`
- `litespec/backend/persistence#stage-aggregate-writes-through-domain-repositories`
- `litespec/backend/persistence#test-persistence-against-the-pinned-database`
- `litespec/backend/persistence#use-database-naming-conventions`
- `litespec/backend/persistence#use-one-persistence-folder`
- `litespec/backend/persistence#use-one-session-per-command`
- `litespec/backend/persistence#version-every-aggregate`
- `litespec/backend/testing#isolate-integration-state`
- `litespec/backend/testing#keep-assertions-focused`
- `litespec/backend/testing#keep-the-test-suites-the-size-requires`
- `litespec/backend/testing#match-tests-by-fully-qualified-name`
- `litespec/backend/testing#mirror-production-module-names`
- `litespec/backend/testing#name-tests-by-observable-behavior`
- `litespec/backend/testing#prove-every-aggregate-with-a-model-based-test`
- `litespec/backend/testing#prove-every-calculation-with-property-tests`
- `litespec/backend/testing#share-one-production-faithful-integration-harness`
- `litespec/backend/testing#test-domain-in-isolation`
- `litespec/backend/testing#test-http-integration-through-the-real-application-host`
- `litespec/backend/testing#use-builders-for-valid-defaults`
- `litespec/core/access#authenticate-every-caller-through-a-declared-auth-kind`
- `litespec/core/access#cite-the-setting-or-plan-behind-every-entitlement`
- `litespec/core/access#describe-every-served-content-entry-point-with-its-serving-fields`
- `litespec/core/access#grant-every-use-case-through-a-declared-grant`
- `litespec/core/access#keep-access-records-in-their-homes`
- `litespec/core/access#keep-permission-lists-to-entries`
- `litespec/core/access#prove-hierarchies-derived-trust-and-delegation-with-scenarios`
- `litespec/core/access#record-a-delegated-grant-inside-one-tenant-as-a-role-assignment`
- `litespec/core/access#remove-a-target-that-must-be-the-caller`
- `litespec/core/access#use-three-conventional-scope-levels`
- `litespec/core/access#write-a-summary-on-every-actor-and-role-page`
- `litespec/core/access#write-a-summary-on-every-external-system-page`
- `litespec/core/agent#advise-without-gating`
- `litespec/core/agent#escalate-decisions-that-specify-forbids`
- `litespec/core/agent#follow-the-local-pattern-before-the-model-query`
- `litespec/core/agent#raise-open-figures-to-the-owner`
- `litespec/core/agent#take-expected-values-from-the-scenario`
- `litespec/core/agent#verify-refusals-and-calculations-against-held-back-examples`
- `litespec/core/agent#write-pages-below-decided-intent`
- `litespec/core/authoring#cite-owned-content-instead-of-copying-it`
- `litespec/core/authoring#copy-each-template-from-the-example`
- `litespec/core/authoring#define-each-glossary-term-under-its-heading`
- `litespec/core/authoring#exclude-a-sequence-number-from-the-identifier`
- `litespec/core/authoring#exclude-generated-regions-from-prose-checks`
- `litespec/core/authoring#give-one-observable-fact-one-mark-across-pages`
- `litespec/core/authoring#keep-a-pinned-release-for-as-long-as-it-serves`
- `litespec/core/authoring#keep-principle-pages-free-of-stack-detail`
- `litespec/core/authoring#limit-each-intent-to-three-sentences`
- `litespec/core/authoring#name-the-tool-rather-than-the-mechanism`
- `litespec/core/authoring#record-a-setting-as-reference`
- `litespec/core/authoring#split-extension-dependencies-into-three-labeled-lines`
- `litespec/core/authoring#validate-current-standards-material`
- `litespec/core/automation#guard-every-manual-job`
- `litespec/core/automation#point-reaction-and-job-scenarios-at-the-run-result`
- `litespec/core/automation#write-no-aggregate-directly-from-a-reaction-or-job`
- `litespec/core/behavior#group-cross-aggregate-rules-by-theme`
- `litespec/core/behavior#illustrate-pages-with-examples-from-the-cast`
- `litespec/core/behavior#keep-design-choices-out-of-the-records`
- `litespec/core/departures#depart-from-advice-without-a-record`
- `litespec/core/departures#record-a-project-wide-lowering-as-a-departure`
- `litespec/core/departures#record-accepted-gaps-as-departures`
- `litespec/core/domain-model#declare-the-kind-of-every-aggregate`
- `litespec/core/domain-model#define-every-behavior-term-in-the-glossary`
- `litespec/core/domain-model#freeze-every-commercial-data-value`
- `litespec/core/domain-model#keep-cross-aggregate-rules-on-a-rule-page`
- `litespec/core/domain-model#keep-model-invariants-in-rules`
- `litespec/core/domain-model#leave-states-off-every-store`
- `litespec/core/domain-model#name-each-module-after-its-capability`
- `litespec/core/domain-model#name-every-event-in-the-past-tense`
- `litespec/core/domain-model#name-the-owner-of-every-store`
- `litespec/core/domain-model#name-the-refusal-a-broken-rule-produces`
- `litespec/core/domain-model#raise-every-event-through-its-aggregate-root`
- `litespec/core/domain-model#state-every-module-dependency`
- `litespec/core/edges#claim-every-notification-promise-from-a-requirement`
- `litespec/core/edges#describe-every-integration-event-for-its-direction`
- `litespec/core/edges#give-every-screen-an-address-or-a-host`
- `litespec/core/edges#publish-every-outbound-integration-event-from-effects`
- `litespec/core/edges#reach-every-inbound-integration-event-through-a-webhook`
- `litespec/core/edges#serve-only-the-steps-a-screens-use-cases-serve`
- `litespec/core/edges#serve-static-content-through-served-content`
- `litespec/core/edges#show-every-refusal-a-screen-can-reach`
- `litespec/core/intent#add-no-behavior-in-an-explanation-file`
- `litespec/core/intent#branch-a-journey-only-between-its-steps`
- `litespec/core/intent#build-nothing-from-a-vision`
- `litespec/core/intent#cite-each-applying-constraint-from-a-requirement`
- `litespec/core/intent#cite-the-vision-a-decision-keeps-open`
- `litespec/core/intent#describe-every-journey`
- `litespec/core/intent#explain-each-requirement-in-one-line`
- `litespec/core/intent#group-product-records-by-problem`
- `litespec/core/intent#keep-actors-to-people-and-organizations`
- `litespec/core/intent#keep-behavior-out-of-intent`
- `litespec/core/intent#keep-company-operation-out-of-intent`
- `litespec/core/intent#keep-dates-and-priorities-out-of-visions`
- `litespec/core/intent#keep-intent-in-its-homes`
- `litespec/core/intent#move-every-goal-with-a-journey-or-a-quality-requirement`
- `litespec/core/intent#name-every-actor-from-a-journey-a-problem-or-an-access-position`
- `litespec/core/intent#name-product-decisions-in-one-numbered-sequence`
- `litespec/core/intent#order-each-journey-toward-one-goal`
- `litespec/core/intent#perform-each-journey-step-with-an-actor-or-a-system`
- `litespec/core/intent#record-research-with-read-sources`
- `litespec/core/intent#resolve-every-failure-case-with-an-outcome`
- `litespec/core/intent#shape-each-decision-page`
- `litespec/core/intent#state-each-journey-blocker-as-a-step-failure`
- `litespec/core/intent#state-each-problem-with-its-evidence`
- `litespec/core/intent#state-each-vision-in-its-fields`
- `litespec/core/intent#state-when-each-journey-finishes`
- `litespec/core/intent#state-when-each-journey-starts`
- `litespec/core/intent#treat-tenant-set-values-as-data`
- `litespec/core/intent#write-journey-steps-as-sentences-with-ids`
- `litespec/core/language#exclude-declared-content-paths-from-the-ascii-check`
- `litespec/core/language#exclude-the-compound-that-names-another-concept`
- `litespec/core/language#follow-the-identifier-form-of-each-record-type`
- `litespec/core/language#name-each-record-by-its-types-name-form`
- `litespec/core/language#name-records-with-one-to-six-words`
- `litespec/core/language#reject-a-recorded-synonym-inside-its-scope`
- `litespec/core/language#review-each-term-for-its-lookalikes`
- `litespec/core/language#state-mannered-terms-literally`
- `litespec/core/language#write-each-kind-of-text-in-its-form`
- `litespec/core/language#write-quantities-in-standard-units`
- `litespec/core/layers#build-ahead-of-a-regulation-only-under-its-constraint`
- `litespec/core/layers#enter-world-facts-as-cited-research-or-constraints`
- `litespec/core/layers#record-changed-provider-behavior-as-observed-research`
- `litespec/core/layers#send-commercial-and-observable-figures-to-the-owner`
- `litespec/core/maintaining#keep-provision-identifiers-stable-within-a-major-version`
- `litespec/core/maintaining#publish-each-release-candidate-from-its-release-branch`
- `litespec/core/maintaining#state-the-provision-lifecycle`
- `litespec/core/model#author-one-slice-at-a-time`
- `litespec/core/model#hold-module-rules-in-rule-sets`
- `litespec/core/model#keep-each-name-unique-in-the-product`
- `litespec/core/model#require-an-explanation-file-for-article-types`
- `litespec/core/model#require-explanation-files-on-the-layers-a-project-names`
- `litespec/core/model#serve-every-journey-step`
- `litespec/core/model#start-each-explanation-file-with-its-title`
- `litespec/core/model#use-one-metadata-carrier`
- `litespec/core/model#validate-a-single-page-before-committing`
- `litespec/core/principles#avoid-generic-boundary-names`
- `litespec/core/principles#compute-nothing-above-implementation-from-code`
- `litespec/core/principles#confine-atomic-consistency-to-synchronous-edges`
- `litespec/core/principles#cover-other-mechanisms-with-extensions`
- `litespec/core/principles#derive-records-only-from-records`
- `litespec/core/principles#follow-intent-where-it-has-spoken`
- `litespec/core/principles#keep-git-as-the-decision-record`
- `litespec/core/principles#keep-tools-small`
- `litespec/core/principles#name-boundary-intent`
- `litespec/core/principles#prefer-direct-owned-dependencies`
- `litespec/core/principles#prefer-local-code-until-reuse-is-real`
- `litespec/core/principles#prove-enforceable-boundaries-mechanically`
- `litespec/core/principles#record-stricter-edge-rules-as-conventions`
- `litespec/core/principles#require-current-complexity-activation`
- `litespec/core/principles#state-transaction-sharing-on-every-inline-edge`
- `litespec/core/principles#treat-code-beyond-silent-intent-as-evidence-for-an-owner-question`
- `litespec/core/principles#write-every-record-about-the-software`
- `litespec/core/privacy#accept-every-retained-personal-data-class-in-intent`
- `litespec/core/privacy#complete-the-subject-export-before-erasure`
- `litespec/core/privacy#discard-rows-that-leave-no-trace`
- `litespec/core/privacy#keep-a-tombstone-where-deletion-stays-visible`
- `litespec/core/privacy#keep-tombstone-fields-minimal`
- `litespec/core/privacy#move-data-to-its-next-controller-instead-of-erasing`
- `litespec/core/privacy#record-which-duty-wins-each-conflict`
- `litespec/core/privacy#remove-child-rows-through-their-parent-only`
- `litespec/core/privacy#require-a-fresh-export-after-changes`
- `litespec/core/privacy#route-every-external-erasure-through-an-operation-or-event`
- `litespec/core/privacy#run-one-sweep-job-per-data-class`
- `litespec/core/privacy#schedule-every-data-class-for-retention`
- `litespec/core/privacy#state-the-erasure-sentence-in-intent`
- `litespec/core/release#apply-release-access-controls`
- `litespec/core/release#identify-immutable-release-artifacts`
- `litespec/core/release#keep-generated-contracts-stable`
- `litespec/core/release#keep-release-records-non-authoritative`
- `litespec/core/release#list-included-release-behavior`
- `litespec/core/release#record-accepted-debt-as-a-departure`
- `litespec/core/release#resolve-release-blockers`
- `litespec/core/release#run-backend-release-checks`
- `litespec/core/release#run-extension-checks`
- `litespec/core/release#run-frontend-release-checks`
- `litespec/core/release#run-journey-checks`
- `litespec/core/release#state-each-release-as-a-complete-record`
- `litespec/core/release#store-release-records-together`
- `litespec/core/release#verify-connected-journeys`
- `litespec/core/scope#answer-the-constraints-question`
- `litespec/core/scope#claim-conformance-only-when-every-applicable-provision-holds`
- `litespec/core/scope#measure-capacity-before-expansion`
- `litespec/core/scope#record-unsupported-scope-decisions`
- `litespec/core/scope#start-with-one-api-and-database`
- `litespec/core/scopes#depart-from-a-rule-only-through-a-recorded-departure`
- `litespec/core/stacks#declare-replacements`
- `litespec/core/stacks#keep-the-stack-visible`
- `litespec/core/stacks#use-manifest-version-pins`
- `litespec/core/system#drive-work-from-records`
- `litespec/core/system#group-module-use-case-files-by-aggregate`
- `litespec/core/system#keep-decision-authority-with-accountable-people`
- `litespec/core/system#keep-operational-and-security-references-under-operations`
- `litespec/core/system#use-established-technical-terms`
- `litespec/core/system#use-ordinary-capitalization-in-prose`
- `litespec/core/system#use-the-docs-layout-on-the-model-page`
- `litespec/core/use-cases#bind-every-keyed-setting-in-one-marked-options-class`
- `litespec/core/use-cases#bound-every-caller-supplied-input-value`
- `litespec/core/use-cases#connect-each-use-case-to-intent`
- `litespec/core/use-cases#grant-each-use-case-scoped-access`
- `litespec/core/use-cases#hold-every-setting-default-to-a-requirement`
- `litespec/core/use-cases#keep-the-effect-graph-free-of-cycles`
- `litespec/core/use-cases#list-recorded-outcomes-inside-success-codes`
- `litespec/core/use-cases#mark-every-lagging-query-as-built-asynchronously`
- `litespec/core/use-cases#name-a-use-case-for-the-act-its-aggregate-performs`
- `litespec/core/use-cases#name-each-refusal-code-for-the-state-that-refuses`
- `litespec/core/use-cases#name-every-aggregate-a-use-case-changes-or-reads`
- `litespec/core/use-cases#name-the-events-each-use-case-raises`
- `litespec/core/use-cases#name-the-idempotency-of-every-use-case`
- `litespec/core/use-cases#order-every-refusal-list-by-precedence`
- `litespec/core/use-cases#record-attempts-behind-recorded-refusals`
- `litespec/core/use-cases#retire-refusal-codes-with-their-replacements`
- `litespec/core/use-cases#state-the-consistency-of-every-use-case`
- `litespec/core/use-cases#state-the-transaction-sharing-of-every-inline-call`
- `litespec/core/use-cases#write-prose-on-every-use-case`
- `litespec/core/writing#apply-plain-mechanics`
- `litespec/core/writing#comment-on-why-not-what`
- `litespec/core/writing#compare-real-options-in-each-decision-record`
- `litespec/core/writing#give-each-explanation-file-its-fixed-sections`
- `litespec/core/writing#give-each-paragraph-one-idea`
- `litespec/core/writing#keep-each-record-sentence-within-twenty-five-words`
- `litespec/core/writing#keep-release-phases-and-plans-out-of-records`
- `litespec/core/writing#keep-the-conditions-when-shortening`
- `litespec/core/writing#name-observable-behavior-instead-of-intensifiers`
- `litespec/core/writing#open-each-explanation-file-with-a-paragraph`
- `litespec/core/writing#open-each-summary-with-who-and-what-is-at-stake`
- `litespec/core/writing#put-the-actor-first`
- `litespec/core/writing#state-each-statement-without-modal-words`
- `litespec/core/writing#take-each-example-detail-from-the-cast-or-a-cited-record`
- `litespec/core/writing#use-literal-words`
- `litespec/core/writing#write-each-changelog-as-a-release-comparison`
- `litespec/core/writing#write-each-documentation-page-as-one-kind`
- `litespec/core/writing#write-every-record-title-in-title-case`
- `litespec/core/writing#write-for-the-reader-who-arrives-cold`
- `litespec/ext/ai#assert-structure-and-never-wording`
- `litespec/ext/ai#bound-tool-calls-per-query`
- `litespec/ext/ai#name-the-closed-tool-set`
- `litespec/ext/ai#pin-a-deterministic-stub-in-proof`
- `litespec/ext/ai#record-every-model-run`
- `litespec/ext/ai#record-provenance-in-the-output`
- `litespec/ext/ai#refuse-unknown-tools`
- `litespec/ext/audit#add-a-correcting-record`
- `litespec/ext/audit#anchor-the-audit-chain-outside-its-own-store`
- `litespec/ext/audit#audit-async-work-at-request-time`
- `litespec/ext/audit#audit-reads-of-the-trail`
- `litespec/ext/audit#commit-a-success-record-with-its-business-change`
- `litespec/ext/audit#cover-the-required-audit-categories`
- `litespec/ext/audit#declare-audit-selection-beside-the-command`
- `litespec/ext/audit#declare-audit-selection-on-every-command`
- `litespec/ext/audit#emit-audit-records-at-the-mediation-boundary`
- `litespec/ext/audit#enforce-append-only-through-storage-privilege`
- `litespec/ext/audit#exclude-derived-audit-trails`
- `litespec/ext/audit#exclude-indiscriminate-auditing`
- `litespec/ext/audit#exclude-personal-data-beyond-actor-identity`
- `litespec/ext/audit#exclude-secrets-and-payment-data`
- `litespec/ext/audit#exclude-state-snapshots`
- `litespec/ext/audit#give-the-trail-a-read-path`
- `litespec/ext/audit#keep-audit-infrastructure-in-one-location`
- `litespec/ext/audit#provide-tamper-evidence`
- `litespec/ext/audit#publish-a-copy-to-the-security-platform`
- `litespec/ext/audit#publish-unsuccessful-write-failures`
- `litespec/ext/audit#record-a-bulk-read-inside-its-own-boundary`
- `litespec/ext/audit#record-bulk-export`
- `litespec/ext/audit#record-delegated-administrative-access`
- `litespec/ext/audit#record-every-attempt-outcome`
- `litespec/ext/audit#record-failed-audited-attempts`
- `litespec/ext/audit#record-personal-data-reads`
- `litespec/ext/audit#record-refused-authorization`
- `litespec/ext/audit#record-the-audit-adoption-decision`
- `litespec/ext/audit#record-the-operation-trace-identity`
- `litespec/ext/audit#record-the-refusal-code-on-an-unsuccessful-attempt`
- `litespec/ext/audit#record-the-request-origin`
- `litespec/ext/audit#record-the-required-audit-fields`
- `litespec/ext/audit#reject-an-undeclared-command`
- `litespec/ext/audit#remove-the-identity-mapping-on-erasure`
- `litespec/ext/audit#restrict-handler-contribution-to-determined-values`
- `litespec/ext/audit#retain-each-category-for-its-declared-period`
- `litespec/ext/audit#scope-every-record-to-its-tenant`
- `litespec/ext/audit#stage-the-audit-write-before-the-business-commit`
- `litespec/ext/audit#state-the-action-as-use-case-identity`
- `litespec/ext/audit#store-the-trail-beside-the-business-data`
- `litespec/ext/audit#use-a-closed-actor-set`
- `litespec/ext/audit#use-a-fixed-category-vocabulary`
- `litespec/ext/audit#verify-the-integrity-chain-on-a-schedule`
- `litespec/ext/audit#version-the-audit-record-shape`
- `litespec/ext/audit#write-an-unsuccessful-record-outside-the-failed-transaction`
- `litespec/ext/cache#avoid-unbounded-key-locks`
- `litespec/ext/cache#bound-cache-refresh-work`
- `litespec/ext/cache#compose-cache-keys-from-result-inputs`
- `litespec/ext/cache#define-cache-invalidation`
- `litespec/ext/cache#define-cache-outage-behavior`
- `litespec/ext/cache#emit-a-signal-for-each-degraded-cache-path`
- `litespec/ext/cache#exclude-unsafe-cache-key-material`
- `litespec/ext/cache#keep-source-data-authoritative`
- `litespec/ext/cache#place-cache-access-at-an-outer-boundary`
- `litespec/ext/cache#prefer-bounded-staleness`
- `litespec/ext/cache#record-a-manual-cache-invalidation`
- `litespec/ext/cache#record-accepted-cache-staleness`
- `litespec/ext/cache#record-measured-cache-need`
- `litespec/ext/cache#remove-unjustified-caches`
- `litespec/ext/compat#assign-operation-ids`
- `litespec/ext/compat#assign-versioned-operation-ids`
- `litespec/ext/compat#classify-breaking-contract-changes`
- `litespec/ext/compat#classify-compatible-additions`
- `litespec/ext/compat#classify-independent-consumer-changes`
- `litespec/ext/compat#classify-integration-event-changes`
- `litespec/ext/compat#diff-release-contracts`
- `litespec/ext/compat#exercise-generated-consumers`
- `litespec/ext/compat#gate-new-error-outcomes`
- `litespec/ext/compat#keep-baseline-references-immutable`
- `litespec/ext/compat#keep-problem-details-codes-stable`
- `litespec/ext/compat#preserve-stable-error-codes`
- `litespec/ext/compat#publish-deprecation-context`
- `litespec/ext/compat#record-breaking-behavior-changes-as-decisions`
- `litespec/ext/compat#record-deprecation-conditions`
- `litespec/ext/compat#record-version-retirement`
- `litespec/ext/compat#reject-breaking-diffs-without-authorization`
- `litespec/ext/compat#resolve-uncertain-classifications-safely`
- `litespec/ext/compat#retain-compatible-operation-ids`
- `litespec/ext/compat#retain-release-baselines`
- `litespec/ext/compat#retain-supported-versions`
- `litespec/ext/compat#retire-integration-events-with-notice`
- `litespec/ext/compat#review-exhaustive-consumer-changes`
- `litespec/ext/compat#signal-planned-public-removal`
- `litespec/ext/compat#store-current-openapi-source`
- `litespec/ext/compat#treat-errors-as-contracts`
- `litespec/ext/compat#treat-removed-behavior-fields-as-breaking`
- `litespec/ext/compat#use-one-diff-tool`
- `litespec/ext/compat#version-breaking-contracts`
- `litespec/ext/compat#version-breaking-integration-events`
- `litespec/ext/concurrency#apply-http-version-preconditions`
- `litespec/ext/concurrency#bound-expired-record-cleanup`
- `litespec/ext/concurrency#canonicalize-request-fingerprints`
- `litespec/ext/concurrency#compare-expected-aggregate-versions`
- `litespec/ext/concurrency#declare-applicable-headers`
- `litespec/ext/concurrency#declare-replayed-transport-outcomes`
- `litespec/ext/concurrency#define-concurrent-retry-behavior`
- `litespec/ext/concurrency#delay-irreversible-provider-calls`
- `litespec/ext/concurrency#discard-failed-replay-state`
- `litespec/ext/concurrency#document-write-conflict-behavior`
- `litespec/ext/concurrency#enforce-key-uniqueness`
- `litespec/ext/concurrency#exclude-unsafe-replay-outcomes`
- `litespec/ext/concurrency#hide-provider-version-values`
- `litespec/ext/concurrency#keep-idempotency-persistence-in-infrastructure`
- `litespec/ext/concurrency#limit-version-checks`
- `litespec/ext/concurrency#map-failed-expected-versions`
- `litespec/ext/concurrency#map-replay-responses-at-the-api-boundary`
- `litespec/ext/concurrency#protect-fingerprint-source-data`
- `litespec/ext/concurrency#reject-conflicting-key-reuse`
- `litespec/ext/concurrency#reject-silent-overwrites`
- `litespec/ext/concurrency#reload-concurrent-winners`
- `litespec/ext/concurrency#replay-completed-results`
- `litespec/ext/concurrency#restrict-replay-data`
- `litespec/ext/concurrency#retain-safe-retry-keys`
- `litespec/ext/concurrency#return-precondition-outcomes`
- `litespec/ext/concurrency#route-required-external-effects-durably`
- `litespec/ext/concurrency#run-idempotency-in-the-pipeline`
- `litespec/ext/concurrency#scope-client-keys`
- `litespec/ext/concurrency#set-key-retention`
- `litespec/ext/concurrency#store-idempotency-state-atomically`
- `litespec/ext/concurrency#use-the-standard-idempotency-header`
- `litespec/ext/customer-rules#bound-tenant-rule-runs-per-period`
- `litespec/ext/customer-rules#isolate-hook-failures-from-the-trigger`
- `litespec/ext/customer-rules#record-the-customer-rules-catalog`
- `litespec/ext/customer-rules#refuse-unknown-catalog-entries`
- `litespec/ext/customer-rules#state-what-a-hook-may-not-assume`
- `litespec/ext/customer-rules#state-what-a-hook-may-rely-on`
- `litespec/ext/customer-rules#treat-tenant-rules-as-data`
- `litespec/ext/customer-rules#version-catalog-entries`
- `litespec/ext/delivery#apply-oci-release-labels`
- `litespec/ext/delivery#apply-the-documented-defaults`
- `litespec/ext/delivery#ask-only-unanswered-questions`
- `litespec/ext/delivery#attach-dashboard-links-to-production-objectives`
- `litespec/ext/delivery#build-from-the-workspace-root`
- `litespec/ext/delivery#build-release-images-in-stages`
- `litespec/ext/delivery#close-incident-departures-within-seven-days`
- `litespec/ext/delivery#copy-only-runtime-files`
- `litespec/ext/delivery#cover-the-baseline-alert-set`
- `litespec/ext/delivery#declare-writable-paths-and-limits`
- `litespec/ext/delivery#define-actionable-baseline-alerts`
- `litespec/ext/delivery#define-backup-and-restore-behavior`
- `litespec/ext/delivery#enforce-the-supply-chain-gate`
- `litespec/ext/delivery#exclude-build-material-from-runtime-images`
- `litespec/ext/delivery#exclude-build-timestamps-from-contracts`
- `litespec/ext/delivery#exclude-environment-configuration-from-images`
- `litespec/ext/delivery#exclude-insecure-frontend-secret-carriers`
- `litespec/ext/delivery#exercise-a-restore-before-the-first-production-data`
- `litespec/ext/delivery#exercise-every-runbook-before-release`
- `litespec/ext/delivery#hold-back-example-rows-from-the-implementing-worker`
- `litespec/ext/delivery#keep-a-canonical-job-graph`
- `litespec/ext/delivery#keep-a-first-release-readiness-record`
- `litespec/ext/delivery#keep-deployment-descriptors-together`
- `litespec/ext/delivery#keep-mutable-data-external`
- `litespec/ext/delivery#keep-rollback-executable`
- `litespec/ext/delivery#keep-scripts-at-the-root`
- `litespec/ext/delivery#limit-container-privileges`
- `litespec/ext/delivery#name-every-runbook-from-an-alert-job-reaction-or-failure-policy`
- `litespec/ext/delivery#place-dockerfiles-beside-deployables`
- `litespec/ext/delivery#point-each-operations-file-at-its-decision`
- `litespec/ext/delivery#promote-verified-artifacts`
- `litespec/ext/delivery#protect-the-default-branch`
- `litespec/ext/delivery#provide-release-data-recovery`
- `litespec/ext/delivery#provide-release-delivery-controls`
- `litespec/ext/delivery#provide-release-operating-visibility`
- `litespec/ext/delivery#publish-a-book-preview-for-every-change`
- `litespec/ext/delivery#record-every-branch-protection-bypass`
- `litespec/ext/delivery#record-image-digests`
- `litespec/ext/delivery#record-operating-readiness`
- `litespec/ext/delivery#record-release-evidence`
- `litespec/ext/delivery#report-liveness-from-every-recurring-job`
- `litespec/ext/delivery#review-schema-artifacts`
- `litespec/ext/delivery#route-each-severity-to-a-declared-destination`
- `litespec/ext/delivery#run-images-as-non-root`
- `litespec/ext/delivery#run-the-application-as-pid-1`
- `litespec/ext/delivery#separate-frontend-configuration-classes`
- `litespec/ext/delivery#set-sufficient-shutdown-time`
- `litespec/ext/delivery#state-availability-objectives-as-openslo-files`
- `litespec/ext/delivery#supply-runtime-configuration-externally`
- `litespec/ext/delivery#test-released-traffic`
- `litespec/ext/delivery#treat-check-warnings-as-failures`
- `litespec/ext/delivery#use-a-repeatable-deployment`
- `litespec/ext/delivery#use-protected-frontend-secret-delivery`
- `litespec/ext/delivery#use-stable-service-names`
- `litespec/ext/delivery#verify-before-accepting-worker-output`
- `litespec/ext/delivery#wait-for-replica-readiness`
- `litespec/ext/delivery#write-a-brief-before-handing-off`
- `litespec/ext/delivery#write-runtime-logs-to-streams`
- `litespec/ext/devices#apply-forced-uploads-over-newer-state`
- `litespec/ext/devices#describe-device-messages-as-a-channel-fragment`
- `litespec/ext/devices#identify-retries-with-a-nonce`
- `litespec/ext/devices#replay-uploads-in-queue-order`
- `litespec/ext/devices#simulate-offline-uploads-before-applying`
- `litespec/ext/devices#state-client-rules-with-scenarios`
- `litespec/ext/devices#version-protocols-by-date`
- `litespec/ext/devices#version-the-device-protocol`
- `litespec/ext/integrations#bind-client-configuration`
- `litespec/ext/integrations#bound-transient-retries`
- `litespec/ext/integrations#call-only-declared-operations`
- `litespec/ext/integrations#cover-provider-failure-modes`
- `litespec/ext/integrations#define-business-action-ports`
- `litespec/ext/integrations#exclude-provider-internals`
- `litespec/ext/integrations#group-provider-code`
- `litespec/ext/integrations#isolate-provider-implementations`
- `litespec/ext/integrations#keep-ports-near-use-cases`
- `litespec/ext/integrations#keep-provider-components-together`
- `litespec/ext/integrations#process-duplicate-messages-safely`
- `litespec/ext/integrations#protect-non-idempotent-calls`
- `litespec/ext/integrations#record-each-provider-as-an-external-system`
- `litespec/ext/integrations#reject-formula-leading-import-values`
- `litespec/ext/integrations#reject-per-request-http-clients`
- `litespec/ext/integrations#run-provider-calls-from-event-handlers-or-jobs`
- `litespec/ext/integrations#simulate-integration-boundaries`
- `litespec/ext/integrations#translate-provider-failure-outcomes`
- `litespec/ext/integrations#trust-inbound-integration-events-by-declared-trust`
- `litespec/ext/integrations#use-managed-http-clients`
- `litespec/ext/integrations#verify-inbound-provider-messages`
- `litespec/ext/jobs#apply-item-read-authorization`
- `litespec/ext/jobs#audit-export-reads`
- `litespec/ext/jobs#audit-manual-replay`
- `litespec/ext/jobs#avoid-speculative-reporting-systems`
- `litespec/ext/jobs#bound-job-duration`
- `litespec/ext/jobs#bound-job-retries`
- `litespec/ext/jobs#carry-the-schedule-on-the-job-record`
- `litespec/ext/jobs#confirm-bulk-money-actions-out-of-band`
- `litespec/ext/jobs#declare-export-paging`
- `litespec/ext/jobs#define-business-local-clock-behavior`
- `litespec/ext/jobs#define-export-encoding-and-columns`
- `litespec/ext/jobs#define-misfire-recovery`
- `litespec/ext/jobs#define-report-limits`
- `litespec/ext/jobs#derive-stable-occurrence-identity`
- `litespec/ext/jobs#dispatch-application-behavior`
- `litespec/ext/jobs#escape-formula-leading-export-values`
- `litespec/ext/jobs#exclude-direct-storage-and-http-execution`
- `litespec/ext/jobs#exclude-machine-local-time`
- `litespec/ext/jobs#generate-monotonic-fencing-values`
- `litespec/ext/jobs#keep-raw-sql-in-infrastructure`
- `litespec/ext/jobs#keep-report-definitions-in-application`
- `litespec/ext/jobs#keep-report-providers-in-infrastructure`
- `litespec/ext/jobs#observe-job-cancellation`
- `litespec/ext/jobs#order-queue-items-by-score`
- `litespec/ext/jobs#order-unscored-queues-by-age`
- `litespec/ext/jobs#parameterize-report-sql`
- `litespec/ext/jobs#persist-occurrence-recovery-points`
- `litespec/ext/jobs#persist-occurrence-state`
- `litespec/ext/jobs#place-handlers-with-owned-behavior`
- `litespec/ext/jobs#prefer-utc-schedules`
- `litespec/ext/jobs#prevent-duplicate-completion`
- `litespec/ext/jobs#protect-export-output`
- `litespec/ext/jobs#provide-operational-recovery-procedures`
- `litespec/ext/jobs#record-reporting-need`
- `litespec/ext/jobs#release-claims-past-their-lease`
- `litespec/ext/jobs#remove-occurrences-past-retention`
- `litespec/ext/jobs#renew-only-owned-leases`
- `litespec/ext/jobs#restrict-completion-by-fencing-value`
- `litespec/ext/jobs#resume-driven-work-through-the-cursor`
- `litespec/ext/jobs#review-report-plans`
- `litespec/ext/jobs#run-budget-exceeding-exports-in-worker`
- `litespec/ext/jobs#run-manual-jobs-under-their-guard`
- `litespec/ext/jobs#run-one-command-per-item-in-selection`
- `litespec/ext/jobs#run-scheduled-jobs-in-worker`
- `litespec/ext/jobs#scope-command-idempotency-by-occurrence`
- `litespec/ext/jobs#scope-export-output-to-the-tenant`
- `litespec/ext/jobs#scope-occurrences-and-leases-by-tenant`
- `litespec/ext/jobs#separate-schedule-definitions`
- `litespec/ext/jobs#separate-worker-orchestration`
- `litespec/ext/jobs#show-a-preview-before-bulk-money-actions`
- `litespec/ext/jobs#show-the-score-beside-each-item`
- `litespec/ext/jobs#state-the-claim-mode`
- `litespec/ext/jobs#stop-jobs-during-graceful-shutdown`
- `litespec/ext/jobs#store-execution-leases`
- `litespec/ext/jobs#support-report-cancellation`
- `litespec/ext/jobs#test-time-transitions`
- `litespec/ext/jobs#tolerate-duplicate-execution`
- `litespec/ext/jobs#treat-unavailable-schedule-stores-as-outages`
- `litespec/ext/jobs#use-execution-scopes`
- `litespec/ext/lifecycle#align-backup-deletion-behavior`
- `litespec/ext/lifecycle#audit-lifecycle-changes`
- `litespec/ext/lifecycle#authorize-lifecycle-access-paths`
- `litespec/ext/lifecycle#authorize-lifecycle-changes`
- `litespec/ext/lifecycle#bound-purge-and-archive-work`
- `litespec/ext/lifecycle#default-to-hard-delete`
- `litespec/ext/lifecycle#define-post-deletion-references`
- `litespec/ext/lifecycle#define-relational-lifecycle-behavior`
- `litespec/ext/lifecycle#define-storage-lifecycle-behavior`
- `litespec/ext/lifecycle#exclude-inactive-records-from-normal-reads`
- `litespec/ext/lifecycle#exclude-persistence-only-lifecycle-behavior`
- `litespec/ext/lifecycle#keep-archive-records-module-owned`
- `litespec/ext/lifecycle#model-lifecycle-operations-in-domain`
- `litespec/ext/lifecycle#model-retained-lifecycle-states`
- `litespec/ext/lifecycle#name-soft-delete-timestamps`
- `litespec/ext/lifecycle#preserve-legal-hold-data`
- `litespec/ext/lifecycle#record-lifecycle-scope`
- `litespec/ext/lifecycle#record-retention-progress`
- `litespec/ext/lifecycle#record-the-release-of-a-legal-hold`
- `litespec/ext/lifecycle#reject-hidden-lifecycle-flags`
- `litespec/ext/lifecycle#separate-query-shaped-history`
- `litespec/ext/lifecycle#test-provider-lifecycle-paths`
- `litespec/ext/locale#avoid-catalog-only-locale-claims`
- `litespec/ext/locale#avoid-duplicate-localized-urls`
- `litespec/ext/locale#complete-or-fall-back-catalog-values`
- `litespec/ext/locale#define-one-locale-route-shape`
- `litespec/ext/locale#follow-the-validation-message-grammar`
- `litespec/ext/locale#format-values-with-active-locale`
- `litespec/ext/locale#handle-unavailable-locale-segments`
- `litespec/ext/locale#keep-locale-selection-explicit`
- `litespec/ext/locale#keep-stable-error-codes-locale-neutral`
- `litespec/ext/locale#localize-public-presentation-content`
- `litespec/ext/locale#name-messages-by-meaning`
- `litespec/ext/locale#preserve-locale-neutral-business-data`
- `litespec/ext/locale#record-supported-locale-behavior`
- `litespec/ext/locale#resolve-every-shown-identifier`
- `litespec/ext/locale#split-catalogs-by-module-when-needed`
- `litespec/ext/locale#store-user-facing-copy-in-catalogs`
- `litespec/ext/locale#use-bcp-47-identifiers`
- `litespec/ext/locale#use-one-catalog-root`
- `litespec/ext/mcp#confirm-every-writing-tool`
- `litespec/ext/mcp#exclude-secrets-and-personal-data`
- `litespec/ext/mcp#pass-server-instructions-at-initialize`
- `litespec/ext/mcp#record-the-server-as-an-entry-point`
- `litespec/ext/mcp#scope-each-tool-to-named-use-cases`
- `litespec/ext/mcp#state-the-distribution-and-update-path`
- `litespec/ext/mcp#state-the-refusing-side-on-each-refusal`
- `litespec/ext/mcp#write-one-tool-description-for-one-decision`
- `litespec/ext/outbox#accept-repeated-delivery`
- `litespec/ext/outbox#audit-outbox-replay`
- `litespec/ext/outbox#avoid-automatic-durable-bus-adoption`
- `litespec/ext/outbox#await-target-acceptance`
- `litespec/ext/outbox#back-off-unavailable-store-polling`
- `litespec/ext/outbox#bound-delivery-retries`
- `litespec/ext/outbox#classify-message-kinds`
- `litespec/ext/outbox#classify-permanent-delivery-failure`
- `litespec/ext/outbox#declare-published-facts-as-integration-events`
- `litespec/ext/outbox#define-claim-ownership`
- `litespec/ext/outbox#deliver-each-event-to-each-handler-separately`
- `litespec/ext/outbox#deploy-readers-before-writers`
- `litespec/ext/outbox#dispatch-claimed-records-in-worker`
- `litespec/ext/outbox#dispatch-journey-step-commands-in-a-new-scope`
- `litespec/ext/outbox#distinguish-dependency-outage`
- `litespec/ext/outbox#emit-excluded-reactions-and-jobs-after-commit`
- `litespec/ext/outbox#exclude-manually-repeatable-reactions-and-jobs`
- `litespec/ext/outbox#exclude-request-transaction-dispatch`
- `litespec/ext/outbox#gate-dispatch-on-readiness`
- `litespec/ext/outbox#group-outbox-infrastructure`
- `litespec/ext/outbox#identify-repeated-delivery`
- `litespec/ext/outbox#isolate-the-worker-host`
- `litespec/ext/outbox#keep-provider-mapping-with-integration`
- `litespec/ext/outbox#model-outbox-lifecycle-states`
- `litespec/ext/outbox#plan-undispatched-rollback-records`
- `litespec/ext/outbox#preserve-message-identity-during-retry`
- `litespec/ext/outbox#protect-active-worker-compatibility`
- `litespec/ext/outbox#publish-backlog-indicators`
- `litespec/ext/outbox#record-durable-delivery-behavior`
- `litespec/ext/outbox#reject-independent-outbox-commits`
- `litespec/ext/outbox#release-claim-transactions-before-calls`
- `litespec/ext/outbox#requeue-expired-claims`
- `litespec/ext/outbox#restrict-completion-to-current-lease-owners`
- `litespec/ext/outbox#restrict-message-retry-to-claimed-records`
- `litespec/ext/outbox#serialize-durable-messages`
- `litespec/ext/outbox#set-delivery-alerts`
- `litespec/ext/outbox#stage-after-commit-effects-in-the-outbox`
- `litespec/ext/outbox#stage-messages-with-business-work`
- `litespec/ext/outbox#store-failure-and-completion-evidence`
- `litespec/ext/outbox#store-required-message-fields`
- `litespec/ext/outbox#support-coexisting-message-producers`
- `litespec/ext/outbox#version-message-types`
- `litespec/ext/plans#bound-plan-amounts-in-settings`
- `litespec/ext/plans#gate-behavior-through-permissions`
- `litespec/ext/plans#hide-unentitled-actions-on-screens`
- `litespec/ext/plans#record-each-plan-once`
- `litespec/ext/plans#refuse-runs-beyond-entitlement`
- `litespec/ext/plans#resolve-the-acting-plan-from-trusted-context`
- `litespec/ext/plans#resolve-the-acting-plan-in-the-authorization-pipeline`
- `litespec/ext/realtime#authenticate-and-authorize-subscriptions`
- `litespec/ext/realtime#bound-realtime-resources`
- `litespec/ext/realtime#declare-realtime-freshness`
- `litespec/ext/realtime#place-realtime-code-at-outer-boundaries`
- `litespec/ext/realtime#reconnect-and-refresh-authoritative-state`
- `litespec/ext/realtime#record-realtime-need`
- `litespec/ext/realtime#record-transport-support`
- `litespec/ext/realtime#reject-cosmetic-realtime-adoption`
- `litespec/ext/realtime#reject-unbounded-slow-client-buffering`
- `litespec/ext/realtime#revalidate-long-lived-access`
- `litespec/ext/realtime#subscribe-through-narrow-functions`
- `litespec/ext/realtime#tolerate-notification-ordering-differences`
- `litespec/ext/realtime#use-server-sent-events-for-notifications`
- `litespec/ext/realtime#use-signalr-for-interactive-messaging`
- `litespec/ext/stage#declare-the-release-stage`
- `litespec/ext/stage#defer-named-provisions-until-promotion`
- `litespec/ext/stage#promote-through-a-recorded-decision`
- `litespec/ext/tenancy#apply-cross-tenant-disclosure-policy`
- `litespec/ext/tenancy#audit-actions-taken-under-delegation`
- `litespec/ext/tenancy#avoid-unplanned-isolation-models`
- `litespec/ext/tenancy#bound-every-delegation-in-time`
- `litespec/ext/tenancy#declare-delegation-grants-on-both-sides`
- `litespec/ext/tenancy#define-tenant-isolation`
- `litespec/ext/tenancy#isolate-administrative-cross-tenant-access`
- `litespec/ext/tenancy#pass-tenant-scope-explicitly`
- `litespec/ext/tenancy#protect-tenant-diagnostics`
- `litespec/ext/tenancy#prove-delegated-calls-with-scenarios`
- `litespec/ext/tenancy#record-an-all-tenant-operation`
- `litespec/ext/tenancy#record-delegation-grants-with-roles`
- `litespec/ext/tenancy#record-the-tenant-adoption-decision`
- `litespec/ext/tenancy#reject-unrestricted-tenant-input`
- `litespec/ext/tenancy#resolve-tenant-identity-from-trusted-context`
- `litespec/ext/tenancy#scope-delegated-grants-to-named-permissions`
- `litespec/ext/tenancy#scope-every-use-case-to-its-tenant-reach`
- `litespec/ext/tenancy#scope-tenant-operations`
- `litespec/ext/tenancy#scope-tenant-owned-records`
- `litespec/ext/tenancy#use-one-tenant-accessor`
- `litespec/ext/tenancy#use-selected-tenant-storage-support`
- `litespec/ext/tenancy#use-typed-tenant-identities`
- `litespec/ext/tenancy#verify-actor-and-target-tenancy`
- `litespec/frontend/blazor/stack#bind-blazor-routes-to-their-address`
- `litespec/frontend/blazor/stack#build-blazor-forms-on-the-shared-form-entry-point`
- `litespec/frontend/blazor/stack#declare-blazor-outside-the-controlled-ui-contract`
- `litespec/frontend/blazor/stack#keep-blazor-test-mocks-to-the-owned-boundaries`
- `litespec/frontend/blazor/stack#keep-class-and-style-bindings-out-of-blazor-page-code`
- `litespec/frontend/blazor/stack#keep-layouts-and-error-components-unmarked`
- `litespec/frontend/blazor/stack#keep-the-blazor-frame-routes-and-modules`
- `litespec/frontend/blazor/stack#load-blazor-route-data-before-its-view-renders`
- `litespec/frontend/blazor/stack#localize-blazor-copy-through-a-pinned-dictionary-library`
- `litespec/frontend/blazor/stack#mark-each-blazor-route-entry-with-its-screen`
- `litespec/frontend/blazor/stack#name-blazor-drawings-with-the-visual-suffix`
- `litespec/frontend/blazor/stack#render-raw-html-only-through-markupstring`
- `litespec/frontend/blazor/stack#run-blazor-logic-tests-on-xunitv3`
- `litespec/frontend/blazor/stack#show-route-failure-in-the-frames-route-error-component`
- `litespec/frontend/blazor/stack#use-a-layout-for-the-blazor-shell`
- `litespec/frontend/blazor/stack#validate-blazor-route-parameters-before-loading`
- `litespec/frontend/components#add-a-missing-composite-to-the-shared-package`
- `litespec/frontend/components#compose-composites-in-page-code`
- `litespec/frontend/components#expose-card-and-section-titles-as-headings`
- `litespec/frontend/components#keep-component-inputs-narrow`
- `litespec/frontend/components#keep-domain-values-typed-until-display`
- `litespec/frontend/components#keep-error-boundaries-scoped`
- `litespec/frontend/components#keep-shared-ui-in-one-package`
- `litespec/frontend/components#make-touch-targets-fit-a-finger`
- `litespec/frontend/components#name-components-for-their-role`
- `litespec/frontend/components#place-a-drawing-no-composite-makes-in-an-exception-file`
- `litespec/frontend/components#prefer-a-composite-over-a-primitive`
- `litespec/frontend/components#render-control-states`
- `litespec/frontend/components#render-data-states`
- `litespec/frontend/components#sanitize-untrusted-rich-content`
- `litespec/frontend/components#show-a-focus-indicator-that-stands-out`
- `litespec/frontend/components#support-keyboard-focus-labels-and-announcements`
- `litespec/frontend/components#use-a-composite-for-a-content-image`
- `litespec/frontend/components#use-composites-for-layout-and-interaction-in-page-code`
- `litespec/frontend/components#use-declared-visual-variants`
- `litespec/frontend/components#write-no-class-name-in-page-code`
- `litespec/frontend/data#announce-the-outcome-of-an-optimistic-update`
- `litespec/frontend/data#assign-state-to-the-narrowest-owner`
- `litespec/frontend/data#build-a-form-on-the-shared-form-library`
- `litespec/frontend/data#classify-state`
- `litespec/frontend/data#generate-the-client-from-the-published-contract`
- `litespec/frontend/data#keep-a-calendar-date-free-of-a-time-zone`
- `litespec/frontend/data#keep-schemas-use-case-specific`
- `litespec/frontend/data#keep-secrets-out-of-browser-storage`
- `litespec/frontend/data#keep-the-client-boundary-in-the-frame`
- `litespec/frontend/data#keep-the-session-in-an-api-owned-cookie`
- `litespec/frontend/data#localize-copy-through-locale-dictionaries`
- `litespec/frontend/data#make-optimistic-behavior-recoverable`
- `litespec/frontend/data#map-every-failure-to-one-problem-type`
- `litespec/frontend/data#name-the-zone-for-every-timestamp`
- `litespec/frontend/data#place-a-field-refusal-on-its-field`
- `litespec/frontend/data#place-a-refusal-beside-what-was-refused`
- `litespec/frontend/data#read-a-permission-from-the-session`
- `litespec/frontend/data#regenerate-the-client-rather-than-editing-it`
- `litespec/frontend/data#route-a-personal-value-in-a-header`
- `litespec/frontend/data#route-use-cases-through-application`
- `litespec/frontend/data#set-the-write-marker-on-every-request`
- `litespec/frontend/data#update-the-cache-a-command-changed`
- `litespec/frontend/data#use-one-configured-client-per-application`
- `litespec/frontend/data#validate-a-form-with-the-generated-schema`
- `litespec/frontend/mobile/android/stack#accept-app-links-in-the-host-activity`
- `litespec/frontend/mobile/android/stack#apply-system-insets-to-each-screen`
- `litespec/frontend/mobile/android/stack#declare-android-outside-the-controlled-ui-contract`
- `litespec/frontend/mobile/android/stack#hold-one-navigation-controller-in-the-platform-project`
- `litespec/frontend/mobile/android/stack#keep-android-core-test-mocks-to-the-owned-boundaries`
- `litespec/frontend/mobile/android/stack#keep-hosts-and-failure-views-unmarked`
- `litespec/frontend/mobile/android/stack#keep-screen-styles-in-resources`
- `litespec/frontend/mobile/android/stack#keep-the-android-frame-routes-and-modules`
- `litespec/frontend/mobile/android/stack#mark-each-android-screen-with-its-screen-record`
- `litespec/frontend/mobile/android/stack#read-android-copy-through-the-generated-resource-class`
- `litespec/frontend/mobile/android/stack#request-audio-focus-before-playing-sound`
- `litespec/frontend/mobile/android/stack#request-permissions-at-the-point-of-use`
- `litespec/frontend/mobile/android/stack#route-the-back-gesture-through-the-activity-dispatcher`
- `litespec/frontend/mobile/android/stack#run-android-core-tests-on-xunitv3`
- `litespec/frontend/mobile/android/stack#store-navigation-state-in-the-activity-bundle`
- `litespec/frontend/mobile/android/stack#store-persisted-state-in-app-private-storage`
- `litespec/frontend/mobile/android/stack#use-the-system-pickers-for-media`
- `litespec/frontend/mobile/data#call-the-server-only-through-the-generated-client`
- `litespec/frontend/mobile/data#copy-picked-media-into-the-app`
- `litespec/frontend/mobile/data#keep-persisted-state-in-app-private-storage`
- `litespec/frontend/mobile/data#load-persisted-state-once`
- `litespec/frontend/mobile/data#make-refusals-explicit`
- `litespec/frontend/mobile/data#refuse-commands-while-offline`
- `litespec/frontend/mobile/device#declare-only-used-permissions`
- `litespec/frontend/mobile/device#hold-audio-focus-while-playing-sound`
- `litespec/frontend/mobile/device#keep-device-work-in-the-foreground`
- `litespec/frontend/mobile/device#pause-media-in-the-background`
- `litespec/frontend/mobile/device#prefer-permissionless-system-pickers`
- `litespec/frontend/mobile/device#request-a-permission-at-the-point-of-use`
- `litespec/frontend/mobile/screens#draw-edge-to-edge-with-insets`
- `litespec/frontend/mobile/screens#follow-the-system-back-gesture`
- `litespec/frontend/mobile/screens#honor-reduced-motion`
- `litespec/frontend/mobile/screens#meet-touch-and-text-accessibility`
- `litespec/frontend/mobile/screens#own-navigation-in-one-controller`
- `litespec/frontend/mobile/screens#release-media-with-its-screen`
- `litespec/frontend/mobile/screens#render-with-the-platforms-own-views`
- `litespec/frontend/mobile/screens#restore-the-users-place`
- `litespec/frontend/mobile/screens#route-app-links-to-journey-entry-screens`
- `litespec/frontend/mobile/structure#hold-the-domain-in-the-app-only-without-a-server`
- `litespec/frontend/mobile/structure#keep-core-projects-platform-free`
- `litespec/frontend/mobile/structure#organize-screens-by-module`
- `litespec/frontend/mobile/structure#place-platform-adapters-in-the-platform-project`
- `litespec/frontend/mobile/structure#use-the-mobile-solution-tree`
- `litespec/frontend/mobile/testing#prove-screens-on-a-device-or-emulator`
- `litespec/frontend/mobile/testing#prove-touch-and-text-accessibility-on-a-device`
- `litespec/frontend/mobile/testing#run-the-release-build-before-a-release`
- `litespec/frontend/mobile/testing#test-the-core-as-plain-net`
- `litespec/frontend/patterns#declare-the-compact-behavior`
- `litespec/frontend/patterns#implement-a-chosen-pattern-once`
- `litespec/frontend/patterns#keep-a-visual-registry`
- `litespec/frontend/patterns#keep-one-pattern-catalog`
- `litespec/frontend/patterns#keep-the-catalog-platform-neutral`
- `litespec/frontend/patterns#promote-pattern-improvements`
- `litespec/frontend/patterns#record-every-option-considered`
- `litespec/frontend/patterns#record-who-chose`
- `litespec/frontend/patterns#report-pattern-feedback-after-the-work`
- `litespec/frontend/patterns#start-from-a-litespec-pattern`
- `litespec/frontend/patterns#state-the-implementation-status`
- `litespec/frontend/patterns#update-the-catalog-with-the-code`
- `litespec/frontend/patterns/admin-screens#api-keys-and-webhooks`
- `litespec/frontend/patterns/admin-screens#budget-limits-and-advances`
- `litespec/frontend/patterns/admin-screens#connecting-the-payment-account`
- `litespec/frontend/patterns/admin-screens#importing-data-from-a-file`
- `litespec/frontend/patterns/admin-screens#show-a-new-secret-once`
- `litespec/frontend/patterns/admin-screens#show-what-a-role-allows-before-granting-it`
- `litespec/frontend/patterns/admin-screens#subscription-invoices`
- `litespec/frontend/patterns/admin-screens#team-members-and-their-roles`
- `litespec/frontend/patterns/create-edit-remove#changing-a-record-that-already-exists`
- `litespec/frontend/patterns/create-edit-remove#changing-something-that-has-already-happened`
- `litespec/frontend/patterns/create-edit-remove#confirm-or-undo-every-removal`
- `litespec/frontend/patterns/create-edit-remove#creating-a-record-and-then-filling-it-in`
- `litespec/frontend/patterns/create-edit-remove#creating-one-record`
- `litespec/frontend/patterns/create-edit-remove#duplicating-a-record`
- `litespec/frontend/patterns/create-edit-remove#inviting-a-team-member`
- `litespec/frontend/patterns/create-edit-remove#publishing-and-unpublishing-a-draft`
- `litespec/frontend/patterns/create-edit-remove#putting-a-list-in-order-by-hand`
- `litespec/frontend/patterns/create-edit-remove#refuse-a-second-send-while-one-is-in-flight`
- `litespec/frontend/patterns/create-edit-remove#removing-several-at-once`
- `litespec/frontend/patterns/create-edit-remove#removing-something`
- `litespec/frontend/patterns/create-edit-remove#restoring-an-archived-record`
- `litespec/frontend/patterns/create-edit-remove#scheduling-a-change-for-later`
- `litespec/frontend/patterns/create-edit-remove#show-the-created-record`
- `litespec/frontend/patterns/dialogs-and-overlays#bar-that-stays-while-the-reader-works`
- `litespec/frontend/patterns/dialogs-and-overlays#confirming-a-command-that-cannot-be-taken-back`
- `litespec/frontend/patterns/dialogs-and-overlays#context-menu-where-the-pointer-is`
- `litespec/frontend/patterns/dialogs-and-overlays#dialog-with-a-long-body-and-a-sticky-footer`
- `litespec/frontend/patterns/dialogs-and-overlays#drawer-beside-the-list`
- `litespec/frontend/patterns/dialogs-and-overlays#hold-a-toast-while-a-modal-is-open`
- `litespec/frontend/patterns/dialogs-and-overlays#keep-tab-free-to-leave-a-menu-or-popover`
- `litespec/frontend/patterns/dialogs-and-overlays#keep-the-page-behind-a-modal-still`
- `litespec/frontend/patterns/dialogs-and-overlays#keep-unsaved-input-through-a-dismissal`
- `litespec/frontend/patterns/dialogs-and-overlays#keyboard-shortcut-help-overlay`
- `litespec/frontend/patterns/dialogs-and-overlays#menu-of-a-rows-commands`
- `litespec/frontend/patterns/dialogs-and-overlays#name-the-command-on-a-confirm-action`
- `litespec/frontend/patterns/dialogs-and-overlays#pause-a-timed-toast-while-it-is-in-use`
- `litespec/frontend/patterns/dialogs-and-overlays#place-initial-focus-on-the-safe-action`
- `litespec/frontend/patterns/dialogs-and-overlays#return-focus-when-an-overlay-closes`
- `litespec/frontend/patterns/dialogs-and-overlays#short-panel-that-opens-beside-a-control`
- `litespec/frontend/patterns/dialogs-and-overlays#short-task-in-a-dialog`
- `litespec/frontend/patterns/dialogs-and-overlays#toast-at-the-edge-of-the-screen`
- `litespec/frontend/patterns/feedback-and-states#announce-each-status-by-its-urgency`
- `litespec/frontend/patterns/feedback-and-states#back-office-is-down-for-a-short-while`
- `litespec/frontend/patterns/feedback-and-states#command-that-worked`
- `litespec/frontend/patterns/feedback-and-states#command-the-api-refused`
- `litespec/frontend/patterns/feedback-and-states#connection-is-gone`
- `litespec/frontend/patterns/feedback-and-states#fact-somebody-has-to-read-before-acting`
- `litespec/frontend/patterns/feedback-and-states#keep-the-readers-input-through-a-failure`
- `litespec/frontend/patterns/feedback-and-states#keep-unsent-input-when-the-connection-drops`
- `litespec/frontend/patterns/feedback-and-states#loading`
- `litespec/frontend/patterns/feedback-and-states#mark-a-loading-region-busy`
- `litespec/frontend/patterns/feedback-and-states#move-focus-to-a-refusal`
- `litespec/frontend/patterns/feedback-and-states#nothing-has-ever-existed`
- `litespec/frontend/patterns/feedback-and-states#nothing-matches-what-was-asked-for`
- `litespec/frontend/patterns/feedback-and-states#reader-may-not-do-this`
- `litespec/frontend/patterns/feedback-and-states#sign-in-ran-out`
- `litespec/frontend/patterns/feedback-and-states#somebody-else-saved-first`
- `litespec/frontend/patterns/feedback-and-states#something-went-wrong-on-our-side`
- `litespec/frontend/patterns/feedback-and-states#state-what-failed-and-the-next-step`
- `litespec/frontend/patterns/feedback-and-states#this-record-does-not-exist`
- `litespec/frontend/patterns/feedback-and-states#too-many-tries`
- `litespec/frontend/patterns/feedback-and-states#work-that-runs-without-you`
- `litespec/frontend/patterns/forms-and-fields#address-field`
- `litespec/frontend/patterns/forms-and-fields#capacity-field`
- `litespec/frontend/patterns/forms-and-fields#choosing-a-record`
- `litespec/frontend/patterns/forms-and-fields#choosing-one-of-a-few-options`
- `litespec/frontend/patterns/forms-and-fields#color-field`
- `litespec/frontend/patterns/forms-and-fields#date-and-time-field`
- `litespec/frontend/patterns/forms-and-fields#email-body-editor`
- `litespec/frontend/patterns/forms-and-fields#expose-a-field-error-to-assistive-technology`
- `litespec/frontend/patterns/forms-and-fields#keep-submit-enabled-to-reveal-errors`
- `litespec/frontend/patterns/forms-and-fields#mark-every-required-field`
- `litespec/frontend/patterns/forms-and-fields#match-the-keyboard-to-the-value`
- `litespec/frontend/patterns/forms-and-fields#money-field`
- `litespec/frontend/patterns/forms-and-fields#name-every-field-with-a-visible-label`
- `litespec/frontend/patterns/forms-and-fields#picking-a-period`
- `litespec/frontend/patterns/forms-and-fields#refuse-enter-while-text-is-being-composed`
- `litespec/frontend/patterns/forms-and-fields#repeatable-group`
- `litespec/frontend/patterns/forms-and-fields#reporting-a-refused-submit`
- `litespec/frontend/patterns/forms-and-fields#show-a-field-error-after-the-field-is-left`
- `litespec/frontend/patterns/forms-and-fields#slug-or-url-field-with-a-preview`
- `litespec/frontend/patterns/forms-and-fields#state-each-fields-purpose`
- `litespec/frontend/patterns/forms-and-fields#switch-or-a-checkbox`
- `litespec/frontend/patterns/forms-and-fields#tag-input`
- `litespec/frontend/patterns/forms-and-fields#take-a-name-in-one-field-of-any-script`
- `litespec/frontend/patterns/forms-and-fields#text-field-and-its-states`
- `litespec/frontend/patterns/forms-and-fields#upload-field`
- `litespec/frontend/patterns/forms-and-fields#work-that-is-not-saved`
- `litespec/frontend/patterns/lists-and-tables#align-money-to-the-right-with-its-currency`
- `litespec/frontend/patterns/lists-and-tables#announce-a-lists-result-count`
- `litespec/frontend/patterns/lists-and-tables#bulk-action-bar`
- `litespec/frontend/patterns/lists-and-tables#choosing-the-columns`
- `litespec/frontend/patterns/lists-and-tables#exporting-the-list`
- `litespec/frontend/patterns/lists-and-tables#filters`
- `litespec/frontend/patterns/lists-and-tables#grouped-rows`
- `litespec/frontend/patterns/lists-and-tables#inline-row-expansion`
- `litespec/frontend/patterns/lists-and-tables#keep-a-lists-view-in-its-address`
- `litespec/frontend/patterns/lists-and-tables#keep-the-header-row-in-view`
- `litespec/frontend/patterns/lists-and-tables#make-a-scrolling-table-a-named-region`
- `litespec/frontend/patterns/lists-and-tables#mark-the-sorted-column`
- `litespec/frontend/patterns/lists-and-tables#money-column`
- `litespec/frontend/patterns/lists-and-tables#pagination`
- `litespec/frontend/patterns/lists-and-tables#pinned-and-resizing-columns`
- `litespec/frontend/patterns/lists-and-tables#row-actions`
- `litespec/frontend/patterns/lists-and-tables#row-density`
- `litespec/frontend/patterns/lists-and-tables#searching-with-highlighted-matches`
- `litespec/frontend/patterns/lists-and-tables#shape-a-list-by-its-container`
- `litespec/frontend/patterns/lists-and-tables#sorting`
- `litespec/frontend/patterns/lists-and-tables#status-in-a-column`
- `litespec/frontend/patterns/lists-and-tables#tables-own-states`
- `litespec/frontend/patterns/lists-and-tables#the-layout-of-a-short-list`
- `litespec/frontend/patterns/money-time-density#align-figures-in-a-column`
- `litespec/frontend/patterns/money-time-density#choosing-a-period`
- `litespec/frontend/patterns/money-time-density#counting-things`
- `litespec/frontend/patterns/money-time-density#figure-against-an-earlier-period`
- `litespec/frontend/patterns/money-time-density#how-much-fits-before-it-breaks`
- `litespec/frontend/patterns/money-time-density#mark-a-moment-with-its-machine-value`
- `litespec/frontend/patterns/money-time-density#numbers-at-phone-width`
- `litespec/frontend/patterns/money-time-density#show-the-currency-of-every-amount`
- `litespec/frontend/patterns/money-time-density#showing-an-identifier`
- `litespec/frontend/patterns/money-time-density#spend-against-the-budget`
- `litespec/frontend/patterns/money-time-density#spending-by-expense-kind`
- `litespec/frontend/patterns/money-time-density#spending-over-time`
- `litespec/frontend/patterns/money-time-density#state-the-time-zone-of-a-shared-moment`
- `litespec/frontend/patterns/money-time-density#statement-that-adds-up`
- `litespec/frontend/patterns/money-time-density#two-vat-rates-on-one-page`
- `litespec/frontend/patterns/money-time-density#vendors-invoice-to-the-company`
- `litespec/frontend/patterns/money-time-density#when-the-money-arrives`
- `litespec/frontend/patterns/money-time-density#writing-a-moment`
- `litespec/frontend/patterns/money-time-density#writing-an-amount`
- `litespec/frontend/patterns/navigation#account-menu`
- `litespec/frontend/patterns/navigation#breadcrumb`
- `litespec/frontend/patterns/navigation#command-palette`
- `litespec/frontend/patterns/navigation#draw-sibling-pages-as-links-not-tabs`
- `litespec/frontend/patterns/navigation#give-every-page-its-own-address`
- `litespec/frontend/patterns/navigation#header-bar`
- `litespec/frontend/patterns/navigation#help-and-support`
- `litespec/frontend/patterns/navigation#icons-in-the-frame`
- `litespec/frontend/patterns/navigation#language-and-theme`
- `litespec/frontend/patterns/navigation#mark-the-current-section`
- `litespec/frontend/patterns/navigation#notification-inbox`
- `litespec/frontend/patterns/navigation#sidebar`
- `litespec/frontend/patterns/navigation#tabs-within-a-page`
- `litespec/frontend/patterns/navigation#workspace-switcher`
- `litespec/frontend/patterns/page-frames#calendar-or-schedule-page`
- `litespec/frontend/patterns/page-frames#editor-page`
- `litespec/frontend/patterns/page-frames#error-or-not-found-page`
- `litespec/frontend/patterns/page-frames#form-page`
- `litespec/frontend/patterns/page-frames#home-page`
- `litespec/frontend/patterns/page-frames#list-page`
- `litespec/frontend/patterns/page-frames#live-operations-page`
- `litespec/frontend/patterns/page-frames#name-the-page-in-one-heading`
- `litespec/frontend/patterns/page-frames#onboarding-or-setup-page`
- `litespec/frontend/patterns/page-frames#outcome-page`
- `litespec/frontend/patterns/page-frames#queue`
- `litespec/frontend/patterns/page-frames#record-page`
- `litespec/frontend/patterns/page-frames#report-page`
- `litespec/frontend/patterns/page-frames#settings-home`
- `litespec/frontend/patterns/record-detail#keep-destructive-commands-out-of-the-primary-place`
- `litespec/frontend/patterns/record-detail#previous-and-next-record`
- `litespec/frontend/patterns/record-detail#property-list-with-copy`
- `litespec/frontend/patterns/record-detail#record-aside`
- `litespec/frontend/patterns/record-detail#record-attachments`
- `litespec/frontend/patterns/record-detail#record-change-history`
- `litespec/frontend/patterns/record-detail#record-header`
- `litespec/frontend/patterns/record-detail#record-notes`
- `litespec/frontend/patterns/record-detail#record-summary`
- `litespec/frontend/patterns/record-detail#record-tabs`
- `litespec/frontend/patterns/record-detail#record-the-reader-may-not-change`
- `litespec/frontend/patterns/record-detail#record-timeline`
- `litespec/frontend/patterns/record-detail#related-records`
- `litespec/frontend/patterns/record-detail#show-one-primary-action-in-a-record-header`
- `litespec/frontend/patterns/record-detail#whole-record-screen`
- `litespec/frontend/rendering#build-the-server-data-cache-per-request`
- `litespec/frontend/rendering#keep-address-parameters-validated-by-a-schema`
- `litespec/frontend/rendering#keep-authenticated-caching-explicit`
- `litespec/frontend/rendering#keep-layouts-stable`
- `litespec/frontend/rendering#keep-proxy-behavior-at-the-edge`
- `litespec/frontend/rendering#keep-server-only-code-identifiable`
- `litespec/frontend/rendering#load-each-route-and-each-language-separately`
- `litespec/frontend/rendering#load-route-data-before-rendering`
- `litespec/frontend/rendering#move-focus-on-a-route-change`
- `litespec/frontend/rendering#prefetch-a-route-on-intent`
- `litespec/frontend/rendering#read-route-data-from-the-route-cache`
- `litespec/frontend/rendering#represent-route-states`
- `litespec/frontend/rendering#split-long-client-work`
- `litespec/frontend/rendering#use-a-shared-layout-for-a-shell`
- `litespec/frontend/structure#keep-a-route-entry-thin`
- `litespec/frontend/structure#keep-a-use-case-folder-flat`
- `litespec/frontend/structure#keep-applications-independent`
- `litespec/frontend/structure#keep-shared-packages-non-application-specific`
- `litespec/frontend/structure#locate-cross-route-values-in-the-frame`
- `litespec/frontend/structure#mark-each-route-with-its-screen`
- `litespec/frontend/structure#mirror-the-backend-use-case-path-in-kebab-case`
- `litespec/frontend/structure#order-imports-from-routes-to-shared-packages`
- `litespec/frontend/structure#organize-a-frontend-into-frame-routes-and-modules`
- `litespec/frontend/structure#place-a-shared-file-in-the-folder-that-owns-it`
- `litespec/frontend/structure#place-tests-at-their-ownership-boundary`
- `litespec/frontend/structure#reject-a-folder-name-that-owns-nothing`
- `litespec/frontend/structure#use-explicit-public-entry-points-for-shared-packages`
- `litespec/frontend/testing#assert-each-declared-refusal-by-its-code`
- `litespec/frontend/testing#assert-the-result-a-scenario-ends-in`
- `litespec/frontend/testing#isolate-browser-tests`
- `litespec/frontend/testing#keep-test-support-narrow`
- `litespec/frontend/testing#mark-the-scenario-a-browser-test-proves`
- `litespec/frontend/testing#match-test-level-to-risk`
- `litespec/frontend/testing#name-the-journey-a-journey-test-covers`
- `litespec/frontend/testing#prove-each-scenario-at-one-boundary`
- `litespec/frontend/testing#prove-the-module-mirror-in-a-structure-test`
- `litespec/frontend/testing#reach-a-screen-that-offers-the-scenarios-use-case`
- `litespec/frontend/testing#read-the-deployment-for-its-identifiers`
- `litespec/frontend/testing#run-browser-checks-through-the-command-line`
- `litespec/frontend/testing#test-observable-states`
- `litespec/frontend/testing#use-network-mocks-for-component-tests`
- `litespec/frontend/ui#check-every-route`
- `litespec/frontend/ui#compose-each-route-from-one-floorplan`
- `litespec/frontend/ui#declare-a-closed-floorplan-set`
- `litespec/frontend/ui#derive-each-page-type-from-a-named-reference`
- `litespec/frontend/ui#give-every-input-a-visible-boundary`
- `litespec/frontend/ui#govern-behavior-packages`
- `litespec/frontend/ui#hold-the-declared-base-color`
- `litespec/frontend/ui#keep-a-blocked-command-visible-with-its-reason`
- `litespec/frontend/ui#keep-layout-inside-floorplans`
- `litespec/frontend/ui#keep-separators-at-the-subtle-step`
- `litespec/frontend/ui#keep-tokens-in-one-definition`
- `litespec/frontend/ui#pin-the-baseline-in-the-shared-package`
- `litespec/frontend/ui#prove-ui-behavior-and-appearance`
- `litespec/frontend/ui#publish-a-design-contract`
- `litespec/frontend/ui#record-a-freestyle-route`
- `litespec/frontend/ui#record-a-frontend-outside-the-controlled-contract`
- `litespec/frontend/ui#restrict-styling-to-semantic-tokens`
- `litespec/frontend/ui#select-a-command-surface-by-size`
- `litespec/frontend/ui#select-a-tone-from-the-closed-set`
- `litespec/frontend/ui#select-one-visual-authority`
- `litespec/frontend/ui#show-the-trace-id-in-error-detail`
- `litespec/frontend/ui#use-the-product-profiles`
- `litespec/frontend/web/components#enforce-trusted-types-on-raw-markup`
- `litespec/frontend/web/components#keep-component-boundaries-typed`
- `litespec/frontend/web/components#refuse-page-code-violations-with-eslint`
- `litespec/frontend/web/react/stack#add-the-tanstack-query-plugin-to-the-client-generator`
- `litespec/frontend/web/react/stack#apply-the-page-code-lint-to-route-and-module-code`
- `litespec/frontend/web/react/stack#declare-route-search-parameters-in-validatesearch`
- `litespec/frontend/web/react/stack#hold-a-routes-parts-in-its-route-file`
- `litespec/frontend/web/react/stack#keep-layouts-error-components-and-route-groups-unmarked`
- `litespec/frontend/web/react/stack#keep-react-test-mocks-to-the-owned-libraries`
- `litespec/frontend/web/react/stack#keep-the-react-frame-routes-and-modules`
- `litespec/frontend/web/react/stack#keep-the-tone-table-in-one-states-file`
- `litespec/frontend/web/react/stack#load-intent-targets-before-navigation`
- `litespec/frontend/web/react/stack#mark-each-react-route-entry-with-its-screen`
- `litespec/frontend/web/react/stack#meet-the-locale-dictionary-contract-with-the-dictionary-library`
- `litespec/frontend/web/react/stack#name-drawings-with-the-visual-suffix`
- `litespec/frontend/web/react/stack#prefetch-route-reads-in-the-loader`
- `litespec/frontend/web/react/stack#read-route-data-with-usesuspensequery`
- `litespec/frontend/web/react/stack#render-raw-html-only-through-dangerouslysetinnerhtml`
- `litespec/frontend/web/react/stack#run-the-registry-build-command`
- `litespec/frontend/web/react/stack#show-route-failure-in-the-route-error-component`
- `litespec/frontend/web/react/stack#use-named-props-for-class-and-style-bindings`
- `litespec/frontend/web/react/stack#use-the-shared-package-form-hook`
- `litespec/frontend/web/react/stack#use-the-tsx-extension-on-shared-files`
- `litespec/frontend/web/rendering#define-route-metadata-deliberately`
- `litespec/frontend/web/structure#generate-the-records-file-into-the-frame`
- `litespec/frontend/web/structure#locate-the-frame-in-the-app-folder`
- `litespec/frontend/web/structure#mark-each-use-case-module-with-its-use-case`
- `litespec/frontend/web/structure#refuse-stack-specific-folder-names`
- `litespec/frontend/web/structure#use-the-frontend-application-tree`
- `litespec/frontend/web/structure#use-the-generated-route-tree`
- `litespec/frontend/web/svelte/stack#add-the-tanstack-query-plugin-to-the-client-generator`
- `litespec/frontend/web/svelte/stack#apply-the-page-code-lint-to-route-and-module-code`
- `litespec/frontend/web/svelte/stack#declare-route-parameters-in-a-schema`
- `litespec/frontend/web/svelte/stack#hold-a-routes-parts-in-its-folder`
- `litespec/frontend/web/svelte/stack#keep-layout-files-error-pages-and-route-groups-unmarked`
- `litespec/frontend/web/svelte/stack#keep-route-group-names-in-router-syntax`
- `litespec/frontend/web/svelte/stack#keep-svelte-test-mocks-to-the-owned-libraries`
- `litespec/frontend/web/svelte/stack#keep-the-svelte-frame-routes-and-modules`
- `litespec/frontend/web/svelte/stack#keep-the-tone-table-in-one-states-file`
- `litespec/frontend/web/svelte/stack#load-intent-targets-before-navigation`
- `litespec/frontend/web/svelte/stack#mark-svelte-route-entries`
- `litespec/frontend/web/svelte/stack#meet-the-locale-dictionary-contract-with-the-dictionary-library`
- `litespec/frontend/web/svelte/stack#name-drawings-with-the-visual-suffix`
- `litespec/frontend/web/svelte/stack#name-the-module-extension-on-each-import`
- `litespec/frontend/web/svelte/stack#prefetch-route-reads-in-the-load`
- `litespec/frontend/web/svelte/stack#read-route-data-with-a-query-creator`
- `litespec/frontend/web/svelte/stack#render-raw-html-only-through-one-template-tag`
- `litespec/frontend/web/svelte/stack#resolve-imports-through-the-lib-alias`
- `litespec/frontend/web/svelte/stack#run-the-registry-build-command`
- `litespec/frontend/web/svelte/stack#show-route-failure-in-the-route-error-page`
- `litespec/frontend/web/svelte/stack#use-named-attributes-for-class-and-style-bindings`
- `litespec/frontend/web/svelte/stack#use-the-shared-package-form-creator`
- `litespec/frontend/web/svelte/stack#use-the-svelte-extension-on-shared-files`
- `litespec/frontend/web/svelte/stack#write-components-in-runes-mode`
- `litespec/frontend/web/testing#refuse-a-test-without-an-assertion`
- `litespec/frontend/web/ui#build-within-the-browser-support-target`
- `litespec/frontend/web/ui#give-moving-content-a-pause-control`
- `litespec/frontend/web/ui#honor-reduced-motion`
- `litespec/frontend/web/ui#mark-the-route-suite-and-goldens-with-what-they-prove`
- `litespec/frontend/web/ui#publish-one-registry-item-per-floorplan`
- `litespec/frontend/web/ui#render-each-declared-color-scheme`
- `litespec/frontend/web/ui#restrict-css-decisions`
- `litespec/frontend/web/ui#set-text-sizes-in-relative-units`
- `litespec/frontend/web/ui#track-source-changes`
- `litespec/frontend/web/ui#use-the-source-update-procedure`
- `litespec/quality/ci#assert-loading-stability-and-blocking-time-per-route`
- `litespec/quality/ci#keep-generated-contracts-fresh`
- `litespec/quality/ci#refuse-backend-calls-outside-the-generated-client`
- `litespec/quality/operations#bound-external-calls`
- `litespec/quality/operations#emit-correlated-diagnostics`
- `litespec/quality/operations#keep-production-secrets-out-of-the-repository`
- `litespec/quality/operations#keep-runbooks-near-project-documentation`
- `litespec/quality/operations#list-every-sub-processor`
- `litespec/quality/operations#operate-background-work-independently`
- `litespec/quality/operations#pass-trace-context-in-the-w3c-format`
- `litespec/quality/operations#point-every-runtime-record-at-its-use-case`
- `litespec/quality/operations#separate-liveness-and-readiness`
- `litespec/quality/operations#start-the-stack-with-one-local-command`
- `litespec/quality/security#apply-erasure-and-export-to-every-store`
- `litespec/quality/security#keep-a-personal-data-inventory-per-store`
- `litespec/quality/security#keep-backend-authentication-provider-neutral`
- `litespec/quality/security#keep-one-limit-store-across-replicas`
- `litespec/quality/security#keep-secure-headers-in-host-configuration`
- `litespec/quality/security#minimize-sensitive-data`
- `litespec/quality/security#protect-live-data-at-rest`
- `litespec/quality/security#record-security-audit-events`
- `litespec/quality/security#report-a-breach-within-its-deadline`
- `litespec/quality/security#restrict-cross-origin-access`
- `litespec/quality/security#rotate-production-secrets`
- `litespec/quality/security#scan-every-pull-request-with-a-free-static-analyzer`
- `litespec/quality/security#scan-every-release-with-the-zap-baseline`
- `litespec/quality/security#set-an-asvs-level-as-the-security-target`
- `litespec/quality/security#test-the-resource-authorization-matrix`
- `litespec/quality/security#treat-an-unsalted-digest-as-personal-data`
- `litespec/quality/security#use-one-current-actor-abstraction`
- `litespec/quality/testing#derive-expected-values-from-the-scenario`
- `litespec/quality/testing#keep-the-test-projects-the-size-requires`
- `litespec/quality/testing#prove-each-rule-through-its-scenarios`
- `litespec/quality/testing#use-evidence-rather-than-one-coverage-target`
- `litespec/workspace/config#keep-documentation-directories-out-of-build-artifact-ignore-rules`
- `litespec/workspace/config#keep-environment-examples-beside-applications`
- `litespec/workspace/config#keep-local-overrides-untracked`
- `litespec/workspace/config#keep-logging-configuration-provider-neutral`
- `litespec/workspace/config#keep-secrets-outside-source-control`
- `litespec/workspace/config#pin-the-javascript-toolchain`
- `litespec/workspace/config#pin-the-react-version-in-the-eslint-flat-config`
- `litespec/workspace/config#use-one-frontend-dependency-graph`
- `litespec/workspace/config#validate-backend-configuration-at-startup`
- `litespec/workspace/config#validate-frontend-environment-access`
- `litespec/workspace/dependencies#assign-each-baseline-package-to-its-owning-layer`
- `litespec/workspace/dependencies#follow-the-declared-dependency-graph`
- `litespec/workspace/dependencies#keep-application-free-of-provider-packages`
- `litespec/workspace/dependencies#keep-domain-dependency-free`
- `litespec/workspace/dependencies#keep-frontend-applications-isolated`
- `litespec/workspace/dependencies#keep-generated-packages-dependency-light`
- `litespec/workspace/dependencies#keep-providers-in-infrastructure`
- `litespec/workspace/dependencies#keep-test-dependencies-in-test-projects`
- `litespec/workspace/dependencies#keep-the-approved-web-ui-dependency-boundary`
- `litespec/workspace/naming#align-business-names-across-layers`
- `litespec/workspace/naming#anchor-aggregate-owned-types-on-the-aggregate-root`
- `litespec/workspace/naming#avoid-generic-type-names`
- `litespec/workspace/naming#derive-boundary-names-from-the-ubiquitous-term`
- `litespec/workspace/naming#group-event-handlers-by-the-fact-they-handle`
- `litespec/workspace/naming#keep-namespaces-aligned-with-folders`
- `litespec/workspace/naming#name-exceptions-by-failed-rule`
- `litespec/workspace/naming#use-current-language-features`
- `litespec/workspace/naming#use-intent-revealing-boolean-names`
- `litespec/workspace/naming#use-predictable-frontend-names`
- `litespec/workspace/structure#declare-size-and-application-stacks-in-project-config`
- `litespec/workspace/structure#keep-consumer-documentation-at-the-root`
- `litespec/workspace/structure#keep-generated-api-contracts-in-packages`
- `litespec/workspace/structure#keep-orientation-documents-separate-from-canonical-records`
- `litespec/workspace/structure#keep-production-and-test-code-separate`
- `litespec/workspace/structure#keep-runnable-applications-under-apps`
- `litespec/workspace/structure#keep-the-generated-model-out-of-source-control`
- `litespec/workspace/structure#limit-shared-typescript-packages`
- `litespec/workspace/structure#name-frontends-by-audience`
- `litespec/workspace/structure#use-the-canonical-root-tree`

Renamed (14):

- `litespec/core/access#scope-every-role` to `litespec/core/access#scope-every-role-to-its-one-reach`
- `litespec/core/authoring#identify-actionable-conventions` to `litespec/core/authoring#write-each-convention-with-a-default-and-a-replacement`
- `litespec/core/authoring#map-provisions-to-evidence` to `litespec/core/authoring#end-each-provision-with-one-verification-line`
- `litespec/core/authoring#mark-every-provision-checkable-or-guidance` to `litespec/core/authoring#mark-each-provision-as-checked-or-reviewed`
- `litespec/core/authoring#name-the-escape-from-every-abstraction` to `litespec/core/authoring#state-what-the-command-runs-underneath`
- `litespec/core/authoring#write-atomic-standards-provisions` to `litespec/core/authoring#keep-each-standard-to-one-obligation`
- `litespec/core/edges#keep-notification-templates-and-the-template-store-one-set` to `litespec/core/edges#match-notification-templates-to-the-template-store`
- `litespec/core/intent#state-requirement-kind-and-statement` to `litespec/core/intent#state-each-requirement-with-kind-and-statement`
- `litespec/core/model#declare-structured-specification-metadata` to `litespec/core/model#hold-every-record-file-and-frontmatter-block-to-the-schema`
- `litespec/core/model#show-only-computed-judgements-in-the-book` to `litespec/core/model#show-only-computed-judgments-in-the-book`
- `litespec/core/release#qualify-the-reader-with-known-good-and-known-bad-fixtures` to `litespec/core/release#qualify-each-stack-reader-with-fixtures`
- `litespec/core/release#run-consistency-checks` to `litespec/core/release#check-intent-and-behavior-changes-with-the-book`
- `litespec/ext/delivery#keep-each-alert-threshold-to-its-requirements-measure` to `litespec/ext/delivery#tie-alert-thresholds-to-requirement-measures`
- `litespec/workspace/naming#name-asynchronous-operations-completely` to `litespec/workspace/naming#reveal-asynchrony-and-cancellation-in-operation-names`

Extensions added (3):

- `ai-mcp`
- `check-in`
- `public-surfaces`

Extensions removed (19):

- `ai`
- `audit`
- `bdd`
- `cache`
- `compat`
- `concurrency`
- `customer-rules`
- `devices`
- `integrations`
- `jobs`
- `layer-projects`
- `lifecycle`
- `locale`
- `mcp`
- `outbox`
- `plans`
- `realtime`
- `stage`
- `tenancy`

<!-- /generated:provision-diff -->

## v6.0.0

LiteSpec 6.0.0 gives constraints their sources, scope and rules, and gives journeys a start, steps and branches. It also moves each feature into the problem it answers, declares modules only in Behavior, puts each child record in a typed folder, ties each research finding to its source, and publishes release candidates from release branches. It adds the vision record, puts each named record and each requirement in its own folder, gives every explanation file plain sections behind an opening paragraph, states each problem by its failure cases, and has each feature state its boundaries for the people who build and test it. It is a major release: it changes the record layout, renames and retires the provision IDs that Part H lists, and removes fields, so a consumer moves its records, rewrites its explanation files and follows Part I. It also adds three guides: Write a Constraint, Write a Journey and Write a Research Record.

### Part A: The Vision Record

- A `vision` record lives at `.litespec/intent/visions/<name>/<name>.yaml`, at product level only, with `summary` and `statement` and no date, priority or status. `litespec new vision <name>` scaffolds it. When the project lists `intent` in `explanations.layers`, its explanation file carries the sections Direction, Effect on Current Design and Trigger.
- A decision names a vision in `basedOn`, and a requirement names one in `cites`. Nothing else links to a vision, and a vision links to nothing.
- A vision reaches no Behavior by design: no reach check reads it, so it raises no `intent-unreached` or other planned-Intent finding. `litespec/core/intent#reach-every-intent-record-with-behavior` now excepts it.
- `litespec/core/principles#require-current-complexity-activation` states that a vision never justifies a package, project, wrapper, process, cache, queue or distributed pattern on its own. A vision may justify the shape of a record or model.
- The book lists visions beside goals in the Why group, under the product. `prose-missing` covers a vision with no `statement`.
- Claimwick carries `vision/contractor-expenses`.

The four rules are `litespec/core/intent#state-each-vision-in-its-fields`, `litespec/core/intent#keep-dates-and-priorities-out-of-visions`, `litespec/core/intent#build-nothing-from-a-vision`, and `litespec/core/intent#cite-the-vision-a-decision-keeps-open`. Decision 0041, Record Product Vision as a Vision Record, records why.

### Part B: The Book on Narrow Screens

- Below 1024 pixels the navigation becomes a drawer: a menu button in the top bar opens it, and choosing a record, the backdrop or Escape closes it and returns focus to the button. The page behind an open drawer is inert. Above 1024 pixels the columns stand side by side as before.
- The top bar drops the test run and completion widgets below 1280 pixels, and the button labels, the book label and the shortcut hint below 768 pixels. The search box placeholder reads "Find a record".
- Record pages fit a 320-pixel screen with no sideways scroll: long identifiers, paths and refusal codes wrap, label and value grids stack, and wide tables scroll inside their own frame.
- The Intent tree and the trace rail show visions under the product, each with the decisions based on it and the requirements citing it.

### Part C: Named Records in Their Own Folders

- Each named record lives in its own folder named for it, `<container>/<name>/<name>.yaml`, and its explanation file `<name>.md` sits in that folder beside the record file. The folder name equals the file stem. `litespec/core/model#write-every-record-in-its-home` and `litespec/core/model#explain-each-record-beside-its-record-file` state the rule.
- A named record placed flat in its type's folder is a `record-placement-invalid` finding. A named record whose folder name differs from its file stem is a `record-folder-drift` finding, a level G finding.
- Fixed-name files keep their places: `product.yaml`, `module.yaml`, `aggregate.yaml`, `entry-point.yaml`, `permissions.yaml`, `glossary.yaml`, rule sets, settings, events and the list files. A result or scenario sits in its use-case file, and a requirement sits in its own folder inside its feature's folder, as Part F states.
- `litespec new` writes a named record in the folder layout, and `litespec rename` moves a record with its folder.
- No migration tool ships. Part I lists the move each consumer makes.

Decision 0042, Keep Each Named Record in Its Own Folder, records why.

### Part D: Explanation Files with Plain Sections

- Each record type has one fixed list of plain noun sections, in the order the section table on the writing page gives. The table covers every type with an explanation file, including the container pages: permission lists, setting sets, rule sets, retention schedules, runbooks and departures. A section is named by one or two plain nouns, such as Cost, Evidence or Revisit Conditions.
- Each explanation file opens with one paragraph of prose between its H1 and its first H2. `explanation-opening-missing` reports an explanation with no such paragraph, at level A.
- `explanation-missing` reports a missing fixed section, and it now also reports sections that come out of order. Its message names the section.
- The old headings, such as What It Means, Who Has It, Answer and Known Limits, are invalid in 6.0.0. The generic explanation template is removed. `litespec new` writes each type's own explanation template, with the title filled in.
- The book shows the opening paragraph above the sections, and it sets Limits apart as risks, Example as an example and Open Points as questions. It no longer moves a Why section out of the body.

Decision 0043, Use Plain Noun Sections and an Opening Paragraph, records why.

### Part E: Problems Stated by Failure Case

- A problem explanation carries Affected Users, Failure Cases, Example (optional), Current Workaround, Cost, Evidence and Resolution Criteria, in that order. `explanation-missing` reports a problem explanation that still carries Resolution, or that has no Failure Cases.
- The opening paragraph states what the sufferer cannot reliably do, the gap that causes it, and what they lose or risk. Failure Cases gives each failure that can happen on its own its own entry, with how the sufferer finds it and what follows when they do not.
- Each claim stays within its evidence, and an estimate is named as an estimate. An evidence entry shows that the sufferer has the pain; a file format, an API or another product only shows that a solution can be built, and it belongs in research that a feature cites.
- Resolution Criteria gives one observable outcome for each failure case and names no feature or implementation. The feature that delivers it sits in the folder of the problem it answers.
- Current Workaround names the burden of the workaround, and Cost keeps time, money and risk apart.
- A problem title names the failure or its consequence, never a theme or a feature.
- `litespec new problem` writes the new sections, and the Claimwick problem follows them.
- The new how-to [Write a Problem](docs/guide/write-a-problem.md) walks through each section with a weak and a strong Claimwick example.

The five new rules are `litespec/core/intent#open-each-problem-with-its-gap-and-consequence`, `litespec/core/intent#state-each-failure-case-on-its-own`, `litespec/core/intent#claim-no-more-than-the-evidence-shows`, `litespec/core/intent#keep-feasibility-out-of-problem-evidence` and `litespec/core/intent#resolve-every-failure-case-with-an-outcome`. `litespec/core/intent#explain-every-problem-in-four-sections` becomes `litespec/core/intent#explain-every-problem-in-its-fixed-sections`, under the heading Explain Every Problem in Its Fixed Sections. Decision 0044, State Each Problem by Its Failure Cases, records why.

### Part F: Requirements in Their Own Folders

- Each requirement lives in its own folder inside its feature's folder: `.litespec/intent/modules/<module>/features/<feature>/<name>/<name>.yaml`. Its identifier stays `requirement/<feature>.<name>`, and its feature segment names the feature whose folder holds it; `identifier-invalid` reports one that differs.
- A feature record file holds no requirement entries. A requirement entry left in a feature file is a `record-invalid` finding.
- A requirement's explanation file `<name>.md` is optional on every layer, even when the project lists `intent` in `explanations.layers`. When it exists, it opens with a paragraph and may carry an Example; acceptance stays in the Behavior scenarios that fulfill the requirement.
- `litespec new requirement <feature>.<name>` writes the requirement's folder inside the feature's folder, with no explanation file. `litespec new entry` no longer takes a requirement. `litespec rename` moves a requirement's folder, and renaming a feature moves its folder with the requirement folders inside.
- The book brings a feature's requirements together on the feature's page, as before.
- Claimwick, the templates and the test fixtures hold each requirement in its own folder.

Decision 0045, Keep Each Requirement in Its Own Folder, records why.

### Part G: Features Written for the Builder and the Tester

- A feature explanation carries Capabilities, Success Criteria, Boundaries and an optional Example. Boundaries is required: what the feature leaves to other features, the features it depends on, and each open question its owner has not decided. `explanation-missing` reports a feature explanation without it, or one that still carries Limits.
- Success Criteria lists only outcomes the feature brings about on its own and a tester can check.
- A feature or requirement explanation describes only behavior that the feature's requirements state.
- A requirement statement states one behavior a tester can pass or fail on its own, with each condition, date and amount its result depends on. A rationale states why the requirement exists, adds no behavior, and claims no more than its reason supports. A requirement title names the specific behavior or fact it requires.
- Every record names the operation it describes instead of a loose verb such as handles, holds, touches or lands, and states the observable behavior or the measured target instead of an intensifier such as seamlessly, instantly or at once.
- The feature template and the Claimwick approval feature follow, and [Write a Feature Under a Problem](docs/guide/write-a-feature-under-a-problem.md) walks through the requirement and explanation steps with a weak and a strong Claimwick example.

The six new rules are `litespec/core/intent#state-the-boundaries-of-every-feature`, `litespec/core/intent#state-success-criteria-the-feature-controls`, `litespec/core/intent#add-no-behavior-in-an-explanation-file`, `litespec/core/intent#state-one-testable-behavior-in-each-requirement`, `litespec/core/intent#keep-each-rationale-to-its-reason` and `litespec/core/writing#name-observable-behavior-instead-of-intensifiers`. `litespec/core/writing#use-literal-words` also refuses loose verbs. Decision 0046, Write Features for the Builder and the Tester, records why.

### Part H: Provision Changes Since v5.2.0

The generated list below compares the provision index at v5.2.0 with this release. The comparison matches a provision by its page and statement, so a renamed or moved identifier appears as one removal and one addition. These identifiers changed in 6.0.0:

- `litespec/core/access#record-every-role-hold-with-its-scope` is renamed to `litespec/core/access#record-every-role-an-actor-holds`.
- `litespec/core/access#state-the-scope-of-every-permission` is retired. The role holds the one scope, so no permission states one.
- `litespec/core/intent#explain-every-problem-in-four-sections` is renamed to `litespec/core/intent#explain-every-problem-in-its-fixed-sections`.
- `litespec/core/intent#group-product-records-by-module` is replaced by `litespec/core/intent#group-product-records-by-problem`.
- `litespec/core/intent#name-each-sibling-problem-or-merge-it` is retired, and `litespec/core/intent#answer-one-problem-with-each-feature` replaces it.
- `litespec/core/intent#shape-each-module-page` moves to `litespec/core/behavior#shape-each-module-page`.
- `litespec/frontend/testing#name-the-journey-a-journey-test-walks` is renamed to `litespec/frontend/testing#name-the-journey-a-journey-test-covers`.

Six finding codes are new in the schema or the model check: `constraint-effect-uncited`, `constraint-effect-unlisted`, `finding-source-missing`, `permission-verb-unknown`, `scope-term-missing` and `template-value-unchanged`. The rest of the new codes are listed below.

- New: `constraint-effect-uncited`, `constraint-effect-unlisted`, `explanation-opening-missing`, `explanation-section-unknown`, `finding-source-missing`, `identifier-title-invalid`, `permission-verb-unknown`, `record-folder-drift`, `record-key-duplicate`, `scope-term-missing`, `source-links-drift`, `source-links-missing`, `template-value-unchanged`, `term-meaning-invalid`, `term-verb-duplicate`, `use-case-verb-invalid` and `use-case-verb-unknown`.
- New provision `litespec/core/model#name-each-identifier-from-its-title`, checked as `identifier-title-invalid`: every page record takes its identifier name from the words of its title in title order, and names its record file for its identifier name or for the fixed file name of its type. Decision 0061, Name Each Identifier from Its Title, records why.

<!-- generated:provision-diff -->
### Provision Changes Since v5.2.0

Added (41):

- `litespec/core/access#define-each-scope-level-in-the-glossary`
- `litespec/core/access#name-each-permission-by-a-use-case-verb`
- `litespec/core/access#record-every-role-an-actor-holds`
- `litespec/core/authoring#copy-each-template-from-the-example`
- `litespec/core/behavior#shape-each-module-page`
- `litespec/core/intent#add-no-behavior-in-an-explanation-file`
- `litespec/core/intent#answer-one-problem-with-each-feature`
- `litespec/core/intent#branch-a-journey-only-between-its-steps`
- `litespec/core/intent#build-nothing-from-a-vision`
- `litespec/core/intent#cite-a-source-for-each-constraint-rule`
- `litespec/core/intent#cite-the-vision-a-decision-keeps-open`
- `litespec/core/intent#claim-no-more-than-the-evidence-shows`
- `litespec/core/intent#explain-every-problem-in-its-fixed-sections`
- `litespec/core/intent#group-product-records-by-problem`
- `litespec/core/intent#keep-dates-and-priorities-out-of-visions`
- `litespec/core/intent#keep-each-rationale-to-its-reason`
- `litespec/core/intent#keep-feasibility-out-of-problem-evidence`
- `litespec/core/intent#open-each-problem-with-its-gap-and-consequence`
- `litespec/core/intent#reach-each-finish-condition-through-a-step`
- `litespec/core/intent#resolve-every-failure-case-with-an-outcome`
- `litespec/core/intent#split-records-whose-parts-change-separately`
- `litespec/core/intent#state-each-constraint-rule-with-its-condition`
- `litespec/core/intent#state-each-failure-case-on-its-own`
- `litespec/core/intent#state-each-journey-blocker-as-a-step-failure`
- `litespec/core/intent#state-each-research-finding-with-its-source`
- `litespec/core/intent#state-each-vision-in-its-fields`
- `litespec/core/intent#state-one-testable-behavior-in-each-requirement`
- `litespec/core/intent#state-success-criteria-the-feature-controls`
- `litespec/core/intent#state-the-boundaries-of-every-feature`
- `litespec/core/intent#state-what-the-product-assumes-each-actor-knows`
- `litespec/core/intent#state-when-each-journey-starts`
- `litespec/core/maintaining#publish-each-release-candidate-from-its-release-branch`
- `litespec/core/model#keep-shape-rules-in-the-schema`
- `litespec/core/model#name-each-identifier-from-its-title`
- `litespec/core/model#place-child-records-in-typed-folders`
- `litespec/core/writing#keep-release-phases-and-plans-out-of-records`
- `litespec/core/writing#keep-the-conditions-when-shortening`
- `litespec/core/writing#name-observable-behavior-instead-of-intensifiers`
- `litespec/core/writing#open-each-explanation-file-with-a-paragraph`
- `litespec/core/writing#take-each-example-detail-from-the-cast-or-a-cited-record`
- `litespec/frontend/testing#name-the-journey-a-journey-test-covers`

Removed (7):

- `litespec/core/access#record-every-role-hold-with-its-scope`
- `litespec/core/access#state-the-scope-of-every-permission`
- `litespec/core/intent#explain-every-problem-in-four-sections`
- `litespec/core/intent#group-product-records-by-module`
- `litespec/core/intent#name-each-sibling-problem-or-merge-it`
- `litespec/core/intent#shape-each-module-page`
- `litespec/frontend/testing#name-the-journey-a-journey-test-walks`

Renamed (0):

None.

Extensions added (0):

None.

Extensions removed (0):

None.

<!-- /generated:provision-diff -->

### Part I: Upgrading a Consumer

LiteSpec does no migration. Each step below is a manual edit, in the order given, because later steps depend on earlier moves.

1. Install `LiteSpec.Cli` 6.0.0 (`dotnet tool update LiteSpec.Cli --version 6.0.0`) or rerun the install script, and set `reviewedLiteSpecVersion: 6.0.0` in `.litespec/project.yaml`. To test first, install the candidate `6.0.0-rc.<n>` and set the same field to it.
2. Move each module from `.litespec/intent/modules/<module>/` to `.litespec/behavior/modules/<module>/`: move its `module.yaml` and its explanation with it. Move each goal, constraint, decision and research record that sat under an Intent module to product level, under `.litespec/intent/`.
3. Move each feature folder into the folder of the one problem it answers, `.litespec/intent/problems/<problem>/features/<feature>/`, and remove its `solves` field. A feature that answers two problems becomes two features, or its two problems merge into one. A feature that answers no problem gets the problem its evidence supports, or its requirements move into the features that need them.
4. Move each requirement entry out of its feature file into its own folder under the feature's `requirements/` folder: `requirement/approval.nobody-approves-own-expense` in `features/approval/approval.yaml` becomes `features/approval/requirements/nobody-approves-own-expense/nobody-approves-own-expense.yaml`, with `type`, `id` and `title` first and the entry's other fields after them. Remove the moved entries from the feature file.
5. Move each aggregate folder under its module's `aggregates/` folder, each use case under its aggregate's `use-cases/` folder, and each aggregate's event and rule files under the aggregate's `events/` and `rules/` folders. A use case that belongs to no aggregate moves to `behavior/modules/<module>/use-cases/<use-case>/`. No tool moves them, so move each one by hand.
6. Move each named record and its explanation file into the record's own folder: `<container>/<name>/<name>.yaml` and `<container>/<name>/<name>.md`. For example, `.litespec/intent/goals/decided-in-days.yaml` moves to `.litespec/intent/goals/decided-in-days/decided-in-days.yaml`.
7. Give each constraint a `sources` list, one entry per source with its `key`, `url` and `readOn`, and remove the record-level `readOn`. Add `effectiveFrom` where the rule starts on a date, and `basedOn` where the rule rests on research. Rewrite its explanation to Scope, Rules, Effect on the Product and Open Points: state each Rules paragraph's condition and cite its source key, and name in Effect on the Product each requirement that cites the constraint. Remove the Source section.
8. Give each journey `startedWhen`, and replace `betweenSteps` with `branches`, one entry for each path that leaves the order of the steps, with its `step`, `condition` and `nextStep`. Move any action that sat in `betweenSteps` into the step list. Remove a step that serves another journey, and split a journey that takes two actors or two goals. Rewrite the explanation to Example and Branches: rename Variations to Branches, and move Preconditions into the Example. Make each clause of `finishedWhen` reached by a step, and remove a clause that no step reaches.
9. Give each research record's Findings paragraph a source key as a reference link, and say in the sentence whether the source states the claim or the writer infers it. Remove the high, medium and low confidence labels. Move each point the sources do not establish from Source Notes into Open Questions, each as a question. Shorten the `conclusion` to what the sources establish, with its conditions, and remove what follows for the product. Add `publishedOn` where the source states its publication date.
10. Give each actor explanation a Knowledge section in place of Access. Move the product rules out of the actor, into the requirements they belong to. Remove the Access section.
11. Remove `scope` from each `holds` entry and from each permission entry. A role that one actor holds at two levels becomes one role per level. Add a glossary term titled with each role's scope level and "Scope", stating what the level covers in the product. Rename each permission whose leading verb is not in the use-case verb table of the Use Cases page, a glossary verb of kind command or either, or `manage`, and update each `allows` list, each `grant` and each code mark that names it. In each permission-list explanation, replace Future Roles with Boundaries.
12. Move each project use-case verb from its convention page into the glossary as a verb term: the term names the verb, `verbKind` names the kind it opens (`command`, `query`, or `either`), and `meaning` states the act in one sentence. Then delete the convention page. A verb term that restates a baseline verb is removed instead, since a project never redefines one.
13. Rewrite each explanation file to the fixed sections of its record type, as Parts D, E, G, J, K, P and R and the section table on the writing page state. Keep the H1, write one opening paragraph, and keep each free section after the fixed sections. The old headings are invalid, and no tool converts them. `litespec new` shows the template for each type. In a problem, give each failure its own entry under Failure Cases, give each failure case one outcome under Resolution Criteria, and move an evidence entry that only shows a solution can be built into research. In a feature, replace Limits with Boundaries, and add the features it depends on and its open questions.
14. Remove each release phase and each future plan from every explanation: a destination becomes a vision, an open choice becomes an owner question or a backlog item, and a limit of the current product stays a stated limit.
15. Replace each citation of a retired or renamed provision with its new identifier, including `follows` and `proves` marks in code and tests: `litespec/core/intent#explain-every-problem-in-four-sections` becomes `litespec/core/intent#explain-every-problem-in-its-fixed-sections`, `litespec/core/intent#name-each-sibling-problem-or-merge-it` becomes `litespec/core/intent#answer-one-problem-with-each-feature`, `litespec/core/access#record-every-role-hold-with-its-scope` becomes `litespec/core/access#record-every-role-an-actor-holds`, `litespec/core/intent#group-product-records-by-module` becomes `litespec/core/intent#group-product-records-by-problem`, `litespec/core/intent#shape-each-module-page` becomes `litespec/core/behavior#shape-each-module-page`, and `litespec/frontend/testing#name-the-journey-a-journey-test-walks` becomes `litespec/frontend/testing#name-the-journey-a-journey-test-covers`. Drop each citation of `litespec/core/access#state-the-scope-of-every-permission`, which is retired.
16. To record where the product is heading, run `litespec new vision <name>` and name the vision in `basedOn` on each decision made to keep it open.
17. Run `litespec model render`, which writes each source-links region and the consumer's agent protocol, and then `litespec model check`. Fix each finding, including `record-placement-invalid`, `record-parent-missing`, `record-folder-drift`, `record-invalid`, `field-invalid`, `identifier-invalid`, `identifier-title-invalid`, `record-key-duplicate`, `explanation-missing`, `explanation-opening-missing`, `explanation-section-unknown`, `finding-source-missing`, `source-links-missing`, `source-links-drift`, `constraint-effect-unlisted`, `constraint-effect-uncited`, `scope-term-missing`, `permission-verb-unknown`, `template-value-unchanged`, `use-case-verb-unknown`, `use-case-verb-invalid` and `term-verb-duplicate`. A value a template copied and you kept is a finding, so write the value you decided.
18. Rename each record the new `identifier-title-invalid` finding reports with `litespec rename`, or retitle it when the title is the wrong one.

### Part J: Constraints with Sources, Scope and Rules

- A constraint carries `sources`, one entry per source with its `key`, `url` and `readOn`, in the shape research uses. The record-level `readOn` is removed. Each source may carry `publishedOn`, the date the source states it was published.
- A constraint carries `effectiveFrom`, the date its rule starts to bind, and `basedOn`, the research the rule rests on. `authority` names the issuing body in a few words, and `summary` states the rule, its condition and whom it binds.
- A constraint explanation holds Scope, Rules, Effect on the Product and Open Points (optional), in that order. Source is removed. Each Rules paragraph keeps its condition and cites a source key as a reference link `[text][key]`.
- Effect on the Product names by identifier each requirement that holds the rule's effect. `model check` reports `constraint-effect-unlisted` for a requirement that cites the constraint but is not named there, and `constraint-effect-uncited` for a requirement named there that does not cite it.
- `model render` writes a `source-links` region at the end of each research and constraint explanation, one link definition per source with its read date. `model check` reports `source-links-missing` and `source-links-drift`, so each citation resolves in a plain Markdown preview.
- The source checks `source-key-unknown`, `source-link-bare` and `source-unused` read constraint explanations as well as research. `record-invalid` reports a constraint with no source, and `field-invalid` reports a `basedOn` that names no research record.
- New provisions `litespec/core/intent#cite-a-source-for-each-constraint-rule` and `litespec/core/intent#state-each-constraint-rule-with-its-condition`. `litespec/core/intent#answer-every-constraint`, `litespec/core/layers#enter-world-facts-as-cited-research-or-constraints` and `litespec/core/layers#build-ahead-of-a-regulation-only-under-its-constraint` are reworded for the fields. Decision 0047, Cite a Source for Each Constraint Rule, records why.
- Claimwick's constraint `tax-receipt-retention` states its source with a key, a URL and its read date, and its Effect on the Product names the two requirements that hold it.

### Part K: Journeys with a Start, Steps and Branches

- A journey carries `startedWhen`, the observable state in which it starts, in one sentence. The Preconditions section is removed, and any detail of one occasion moves to the Example.
- `betweenSteps` is removed. A journey carries `branches`, a list where each entry names the `step` it leaves, the `condition` under which it leaves, and the `nextStep` it continues at, or `end`. A branch states no action of its own, so an action on a path is a step.
- A blocker is the `failure` of the step it blocks, with the requirement that holds it cited. A step names one act of its performer, may name the product's observable response after that act, and a second act of a person is a second step.
- `record-invalid` reports a journey without `startedWhen`, a journey still holding `betweenSteps`, or a branch missing `step`, `condition` or `nextStep`. `field-invalid` reports a branch whose `step` or `nextStep` names no step of its journey. `record-key-duplicate` reports two branches that repeat a step and next step.
- The journey explanation sections are Example and Branches. Variations is renamed to Branches, which explains when each branch happens and why, with an occasion.
- The book renders `startedWhen` before the steps, and each branch as a sentence after them.
- New provisions `litespec/core/intent#state-when-each-journey-starts`, `litespec/core/intent#branch-a-journey-only-between-its-steps`, `litespec/core/intent#reach-each-finish-condition-through-a-step` and `litespec/core/intent#state-each-journey-blocker-as-a-step-failure`. Decision 0048, State the Start and Branches of Each Journey, records why.
- Claimwick's reference journey is split by actor and goal, as the plan's review asked. `journey/submit-and-reimburse` keeps the employee's path from submission to reimbursement, with handoffs to the manager and finance. The threshold step moves to `journey/set-receipt-threshold`, taken by the manager, and the export step moves to `journey/export-approved-expenses`, taken by finance. The erasure step leaves every journey, and its use case fulfills its requirement without serving a step, as a scheduled promise does.

### Part L: Literal Journey Words and Concrete Consequences

- An actor takes a journey, and nothing walks. The Links table reads "is taken by" and "takes", and the journey sense of "walk" is gone from the records, templates, glossary and standards pages.
- `litespec/frontend/testing#name-the-journey-a-journey-test-walks` is renamed to `litespec/frontend/testing#name-the-journey-a-journey-test-covers`, and every citation and `follows` mark moves with it.
- Record openings state the consequence at stake and for whom, not "why it matters" followed by a general reason. The opening prompts of the actor, goal, notification, product and README templates change, and `explanation-opening-missing` names the consequence in its fix text. Documentation pages keep their Intent sections, since those describe LiteSpec pages rather than records.
- `litespec/core/writing#use-literal-words` gains a weak and strong example: "It matters because the figures must be correct" against "A wrong box amount means a correction return, and a late return means a fine." Decision 0049, Use Literal Journey Words and Concrete Consequences, records why.

### Part M: Features Inside the Problem They Answer

- A feature sits in the folder of the one problem it answers: `.litespec/intent/problems/<problem>/features/<feature>/<feature>.yaml`, with its explanation beside it. The `solves` field is removed, because the folder names the problem.
- Each requirement sits in the `requirements/` folder of its feature, as Part X states. Identifiers do not change, because `feature/<name>` and `requirement/<feature>.<name>` name no problem, so moving a feature to another problem moves its folder and changes no citation.
- `advances` stays a list, since one feature can move several goals.
- `record-invalid` reports a feature that still carries `solves`. `record-placement-invalid` reports a feature outside a problem's `features/` folder, and `record-parent-missing` reports a feature in the folder of no problem record.
- Retired: `litespec/core/intent#name-each-sibling-problem-or-merge-it`. New: `litespec/core/intent#answer-one-problem-with-each-feature`. Two pains that one offer answers are one problem, and an offer that answers two pains is two features.
- The Links table reads "answers" and "is answered by" for the folder parent. The book's Intent tree shows each problem with its features, and `litespec new feature` takes the problem the feature answers.
- The guide `docs/guide/write-a-feature-under-a-module.md` is renamed to `docs/guide/write-a-feature-under-a-problem.md`. Decision 0050, Put Each Feature Inside the Problem It Answers, records why.

### Part N: Modules Declared Only in Behavior

- A module is declared in Behavior: `.litespec/behavior/modules/<module>/module.yaml`, with its explanation beside it. Its fields are unchanged. The module sections are Responsibilities, Boundaries and Example, and they sit under Behavior.
- `.litespec/intent/modules/` is removed. Goals, problems, constraints, decisions, research and features sit at product level, under their problems where they belong. `record-placement-invalid` reports any file under `intent/modules/`.
- The Intent tree groups by problem. The Behavior tree keeps grouping aggregates by module. `litespec new module` writes into `behavior/modules/<module>/`.
- The provision `litespec/core/intent#shape-each-module-page` moves to `litespec/core/behavior#shape-each-module-page`, and `litespec/core/intent#group-product-records-by-module` is replaced by `litespec/core/intent#group-product-records-by-problem`.
- Decision 0051, Declare Modules Only in Behavior, records why.

### Part O: Research Findings Tied to Their Sources

- `readOn` states when someone read a source. The date a rule takes effect and the period a figure covers are claims a finding states with its source. `publishedOn` carries the date the source states, and the book shows it beside `readOn`.
- Each paragraph under Findings states one claim with its conditions, cites its source key as a reference link, and says whether the source states the claim or the writer infers it. The high, medium and low confidence labels are removed.
- `model check` reports `finding-source-missing` for a Findings paragraph with no source link. The existing source checks cover the keys.
- The research sections are Findings, Open Questions (optional) and Source Notes (optional). Open Questions holds what the sources do not establish, each as a question that names what to investigate. Source Notes holds what each source covers and where sources disagree.
- The `conclusion` states in one sentence what the sources establish, with the conditions the findings carry, and leaves out what follows for the product.
- Findings answer only the record's `question`. The shared split rule in Part Q applies, so a record that answers two questions becomes two records.
- New provision `litespec/core/intent#state-each-research-finding-with-its-source`. Decision 0052, Tie Each Research Finding to Its Source, records why.

### Part P: Actors by Responsibility and Knowledge

- The actor sections are Responsibilities, Knowledge and Example (optional). Access is removed. The actor's record names its role in `holds`, and the role's own files state the permissions and why that scope fits.
- Responsibilities states the tasks and decisions the actor answers for, and no product rule. Knowledge states what the product assumes the actor knows, as an assumption of the product and not a fact about every user.
- New provision `litespec/core/intent#state-what-the-product-assumes-each-actor-knows`. Decision 0053, Describe Actors by Responsibility and Knowledge, records why.

### Part Q: Rules Shared by Every Record Type

- `litespec/core/intent#add-no-behavior-in-an-explanation-file` applies to every Intent explanation file, not only features and requirements. An explanation describes only what its record's fields and the records it cites state.
- `litespec/core/writing#keep-the-conditions-when-shortening` (new): a summary, conclusion, statement or opening paragraph keeps each condition of the claim it shortens.
- `litespec/core/writing#take-each-example-detail-from-the-cast-or-a-cited-record` (new): each name, date and number in an Example comes from the example cast or from a record the example's own record cites.
- `litespec/core/intent#split-records-whose-parts-change-separately` (new): a constraint or research record holds claims that share one question or source, one scope and one rate of change, so a claim verified or changed separately sits in its own record.
- `litespec/core/writing#keep-release-phases-and-plans-out-of-records` (new): a record states the product as it stands. A destination is a vision, an open choice is an owner question or a backlog item, and a limit stays a limit.
- The Example prompt of each template becomes one sentence in the same form, and no prompt opens with "Walk" or asks for numbers "worked through". Decision 0054, Write Each Shared Record Rule Once, records why.

### Part R: Access Records with One Scope and Literal Permissions

- A role's `scope` is the one scope of its grant. `scope` is removed from each `holds` entry and from each permission, so `holds` is a list of role identifiers. Which tenant or team a person holds a role for is runtime data held by role assignments. A permission that two roles allow at different scopes takes its reach from the role the caller holds.
- Each scope level a role names needs a glossary term titled with the level and "Scope", stating what the level covers in this product. `model check` reports `scope-term-missing` for a role scope with no such term. A role held at two levels becomes one role per level.
- Each permission name opens with a verb from the use-case verb table or with `manage`. `model check` reports `permission-verb-unknown` for any other. Claimwick's `submit-expense` is now `request-expense`, `reimburse-expense` is `post-reimbursement`, and `erase-personal-data` is `remove-personal-data`.
- The permission-list explanation sections are Risk and Boundaries (optional). Boundaries states what a reader might assume a permission allows but it does not. Future Roles is removed.
- `litespec/core/access#record-every-role-hold-with-its-scope` is renamed to `litespec/core/access#record-every-role-an-actor-holds`, and `litespec/core/access#state-the-scope-of-every-permission` is retired. `litespec/core/access#define-each-scope-level-in-the-glossary` and `litespec/core/access#name-each-permission-by-a-use-case-verb` are new.
- The Access page states once that a permission allows a call and the call still meets every rule, so holding a permission never bypasses a refusal. Decision 0055, State Each Access Scope Once, records why.

### Part S: Templates Copied from Claimwick

- Each YAML template is a copy of one Claimwick record. `litespec-maintain validate` reports a template that differs from its source (`TEMPLATE_SOURCE_DIFFERS`) or names none (`TEMPLATE_SOURCE_MISSING`), so every link in a template resolves in one coherent product. Claimwick gains the records the templates copy: an approver reminder requirement, a retention schedule and an expense-submitted integration event.
- `litespec new` writes a marker line that names its template. `model check` reports `template-value-unchanged` for a scaffolded record that still keeps a template's text or number, so a copied value never passes for a decision.
- The use-case template splits into a command template and a query template. `litespec new use-case <id> --kind command|query` chooses one. The command template keys its idempotency on a request identifier declared in its input, so two expenses of one amount do not collide.
- Explanation prompts follow the record's kind. Aggregate Lifecycle covers states for an entity and creation, change and removal for a store. The job section becomes Invocation, covering scheduled, one-off and manual runs. The retention schedule's Legal Basis becomes Basis, covering statute, business and engineering. Entry point Authentication asks how callers prove identity, and setting set Defaults asks for the default, range, setter and when a change applies.
- The product's Direction section is optional and points to vision records. The goal prompt asks for the population, the start and end events, the measurement window and the exclusions. The decision template drops the date, which Git holds. The README's actor row drops "or system".
- The design contract states the accessible rule: buttons for actions, links for navigation, native controls for input, and `role=alert` only for failures that need attention. Motion timings are defaults, not a rule that every state change takes 0 ms. Decision 0056, Copy Each Template from Claimwick, records why.

### Part T: CLI and Check Fixes

- `litespec new` writes one Title Case title to the YAML `title` and to the explanation H1 for every type. A test runs `new` for every listed type.
- `new aggregate` has a scaffold home, and `new journey` has a template. `new use-case` takes `--kind`.
- `litespec rename` keeps a record at its level and in its owner's folder. A new identifier that names another owner is refused unless `--move` is given. A record folder moves whole with its supporting files, and every destination is checked before anything moves.
- The explanation checks read the Markdown block structure. A comment or a code fence no longer counts as the opening paragraph, a heading inside a fence is not a section, and section findings point at the explanation file. `explanation-section-unknown` reports an H2 outside the type's section table ahead of a fixed section, and a free section after the fixed sections passes.
- Claimwick renames five requirements to take their names from their titles: `requirement/approval.erase-after-retention` becomes `requirement/approval.erased-after-retention`, `requirement/approval.no-self-approval` becomes `requirement/approval.nobody-approves-own-expense`, `requirement/approval.receipt-over-threshold` becomes `requirement/approval.above-threshold-receipt`, `requirement/approval.single-reimbursement` becomes `requirement/approval.expense-reimbursed-at-most-once`, and `requirement/approval-reminders.month-end-submissions` becomes `requirement/approval-reminders.month-end-submission`.
- The LiteSpec workflow checks pushes to `release/*`, the branch a release is prepared on.
- In the book, choosing a record in the narrow-screen drawer closes it, including the record already selected, and focus returns to the menu button.
- `docs/core/maintaining.md` no longer promises that a pinned consumer keeps resolving old schema `$id` URLs. The site serves one release, and the CLI carries its schemas offline.

### Part U: Writing Rules Narrowed to Where They Improve Meaning

- `litespec/core/writing#put-the-actor-first` applies to a sentence that describes an action. A sentence that states a fact, a state or a calculation may take its object or its condition as the subject. Passive voice that hides who acts is still a finding.
- `litespec/core/writing#write-for-the-reader-who-arrives-cold` applies to the opening paragraph of a record, an explanation file or a page, and each section answers its own question without repeating it.
- `litespec/core/writing#keep-each-record-sentence-within-twenty-five-words` is advisory. A longer sentence in a `statement` or `summary` that keeps a condition is not a defect. A glossary meaning longer than the bound reports `term-meaning-invalid` at the same strength, where it used to report `field-invalid`.
- The rationales of the twenty-five-word and eight-word bounds state them as house limits, not as facts about readers or screens. The eight-word title bound stays required, and so does the one-sentence rule for a `statement`.
- `use-literal-words` states that a word is loose when it leaves the act unclear, so a domain term used in its defined sense is not loose. Decision 0057, Narrow the Writing Rules to Meaning, records why.

### Part V: Schema and Model Check Parity

- Shape rules live in `schemas/record.schema.yaml`: required properties, minimum counts, conditional requirements and allowed values. Rules about the record graph stay in the model check. New provision `litespec/core/model#keep-shape-rules-in-the-schema` states the split.
- Five local requirements now appear in the schema as well as the check: role `allows`, decision `choice`, research `sources`, module `dependsOn` and policy `values`. An editor that validates against the schema refuses the same records the CLI does.
- `uniqueItems` is removed from every array of objects, because it compares whole objects. The model check reports `record-key-duplicate` for a repeated source key, journey step id, external operation name or field name in one record.
- A parity test runs both validators over invalid records and fails where they disagree on a rule both carry. Decision 0058, Keep Shape Rules in the Schema, records why.

### Part W: Release Candidates from Release Branches

- A tag `v<version>-rc.<n>` on `release/<version>` publishes a release candidate: `LiteSpec.Cli` and `LiteSpec.Analyzers` at `<version>-rc.<n>` as prerelease packages on nuget.org, the same standalone archives, checksums and attestations, and a GitHub release marked prerelease, with the changelog section for the version as its notes.
- A plain tag `v<version>` still publishes only from `main`. The workflow refuses a candidate whose base version differs from the manifest, whose number is not digits, or whose commit is not on the matching release branch.
- The committed files keep the plain version. The workflow stamps the suffix at build time, and the tool reads the full version from its assembly, so `init` and `model render` write `6.0.0-rc.1` into a consumer's `reviewedLiteSpecVersion`, tool manifest and analyzer pin. Links the tool writes keep the base version, because a candidate publishes no site. The reviewed-release comparison uses the base version.
- `reviewedLiteSpecVersion` accepts a `-rc.<n>` suffix. `docs/guide/install-the-cli.md` shows how to install a candidate, and `docs/reference/published-urls.md` says a candidate publishes no site.
- New provision `litespec/core/maintaining#publish-each-release-candidate-from-its-release-branch`, and `litespec/core/maintaining#publish-a-litespec-release-from-a-tag` states both tag forms. Decision 0059, Publish Release Candidates from Release Branches, records why.

### Part X: Child Records in Typed Folders

- A child record stored as its own file sits in its own folder, inside a folder named for its type in the plural, inside its parent's folder. A child stored as an entry stays in its parent's file. `litespec/core/model#place-child-records-in-typed-folders` states the rule.
- The homes are `intent/problems/<problem>/features/<feature>/requirements/<requirement>/`, `behavior/modules/<module>/aggregates/<aggregate>/` with `use-cases/<use-case>/`, `events/` and `rules/` folders inside it, and `intent/requirements/<requirement>/` for a product-level quality requirement.
- A use case that belongs to no aggregate keeps the module-level home `behavior/modules/<module>/use-cases/<use-case>/`.
- The flat module homes are removed, so every module has one layout. An unknown subfolder of a module is a `record-placement-invalid` finding, not an aggregate. Identifiers do not change, because none names a type folder.
- `new`, `rename`, the folder and locality checks, the book outline and the folder reference page follow the table, and the reference page is generated from the same table the checks read. Decision 0060, Put Child Records in Typed Folders, records why.

### Part Y: Project Verbs in the Glossary

- A project declares each use-case verb beyond the baseline vocabulary as a verb term in its glossary: the term names the verb, the new `verbKind` field names the kind it opens (`command`, `query`, or `either`), and `meaning` states the act in one sentence. The glossary schema carries the field, and the consumer glossary template shows it.
- `model check` reports `use-case-verb-unknown` for a use-case name opening with a verb neither the table nor the glossary declares, `use-case-verb-invalid` for a use case opening with a verb of the other kind, and `term-verb-duplicate` for a verb term restating a baseline verb. `permission-verb-unknown` now also accepts a glossary verb of kind `command` or `either`.
- Reworded: `litespec/core/use-cases#start-every-use-case-with-a-declared-verb` and `litespec/core/use-cases#keep-one-kind-per-verb` are checked instead of reviewed, and `litespec/core/access#name-each-permission-by-a-use-case-verb` accepts glossary verbs. A convention states a judgment rule, never a list of words.
- Claimwick declares `submit`, `attach`, `reimburse` and `erase` as glossary verb terms. Decision 0062, Declare Project Verbs in the Glossary, records why.

## v5.2.0

LiteSpec 5.2.0 generates the agent instructions in a consumer's `AGENTS.md` from one template and reports when they drift, narrows `rules` to the provisions that apply to the edited file or the change set, ships a LiteSpec skill for Claude Code and OpenCode, and requires a technical decision only for a choice of one of six named kinds. It is a minor release: no provision ID is removed or renamed. A consumer runs `model render`, moves provision-shaped conventions into the conventions folder, and may give each technical decision its kind, as Part H describes.

### Part A: Generated Agent Protocol in AGENTS.md

- `templates/consumer/project-agents.md` is the only source of the consumer protocol. Its LiteSpec part sits inside a generated region, `<!-- generated:agent-protocol -->` ... `<!-- /generated:agent-protocol -->`, opening with the precedence sentence: when the file disagrees with tool output or a record, the tool output and the record win. The `## Project Commands` part stays outside the region, written by the project.
- `init` writes the region into a fresh `AGENTS.md`, and inserts it into an existing one that holds none, after the first heading or at the end. It never touches text outside the region, and it never rewrites a region that is already there.
- `model render` rewrites the region from the carried release and the project file: release, size, shape, stacks, layers, extensions, selection key, and command form.
- `model check` reports `agent-protocol-drift` when the region differs from what `render` would write, and `agent-protocol-missing` when `AGENTS.md` holds no region. Both block.
- The region holds 40 lines or fewer: commands and the rules an agent cannot guess, and no description of LiteSpec. It states one order: query the model for the records, run `rules <path>` for each file to edit, read the pages `rules` cites, then read neighboring code. The phrase "generated agent context" is gone; the query output is the task context. The `rules` lines cite `load-applicable-provisions-before-editing`.
- The site selection page renders the same template, filled for the chosen selection, through one shared generated module. `/llms.txt` embeds the filled template under "Agent Protocol" instead of this repository's `AGENTS.md`.

The rule is `litespec/core/agent#keep-the-agent-protocol-current`. Decision 0037, Generate the Agent Protocol, records why.

### Part B: Narrower Rules Output, Change Sets and Lookup by ID

- When the target is code, provisions matched only through a marked record print as one line per record: `use-case/spending.approve-expense: <n> provisions about the record; model check checks <m>; run rules use-case/spending.approve-expense for the rest`. A record path or record ID still prints them in full.
- `rules --since <ref>` takes every file changed since `<ref>`, returns the union with duplicates removed, leaves out the tool-checked provisions, and prints a report skeleton: one line per judgment provision with its Reviewed for question and an empty `How judged:` line.
- `rules <provision-id>` prints that provision in full: strength, statement, rationale, example, Reviewed for or Checked by, and page. `rules <page-id>` prints the page's provision list. Both read the carried `provisions.json`, so they work offline.
- The duty is reworded: `litespec/core/agent#load-applicable-provisions-before-editing` runs `rules <path>` before editing a file, and answers each judgment provision `rules --since <base>` lists before reporting done. The stale provision count is gone from its rationale.
- A provision that holds only in some situations states a `when` key on its `**Applies to:**` line: `query`, `command`, `upload`, `document-number`, `erasure`, `project`, or `audit-adoption`. `rules` returns it on a code path only when the condition holds for the record the file marks; a record path prints it with its condition shown.
- When the target is code, a `Decided:` group prints first: each decision the file follows with its `choice` and `reopenedWhen`, then each departure covering a provision in the result with its `reason` and, for a gap, its `expiresOn`.
- The stage provision carries `when: project`, so it applies once to the project and never per record. The audit adoption provision carries `when: audit-adoption`, so it applies only to the decision the `audit` extension selection names in its new `decision` field in `.litespec/project.yaml`.
- The site serves `/5.2.0/provisions.json`, one object per provision, outside search results. The [published URLs](docs/reference/published-urls.md) page states the ID-to-URL rule: `litespec/<page>#<slug>` is `https://litespec.dev/<release>/<page>/#<slug>` as HTML and `<page>.md` as Markdown.

Decision 0038, Narrow Rules Output per File and Change Set, records why.

### Part C: The LiteSpec Skill

- `templates/skill/litespec/` holds `SKILL.md` with `references/commands.md` and `references/report.md`. The frontmatter names `litespec`, with a description that triggers on work in a repository holding `.litespec/project.yaml`. The body stays under 200 lines and carries the procedure, not the provisions: read the protocol region and the project file, query the model, run `rules` per file, stop on unresolved conflict, check the change set, and write the completion report.
- `litespec skill add [--agent claude|opencode|agents]... [--global]` installs one generated copy per target; `litespec skill remove` deletes them. Without `--agent`, `add` installs for `agents` and `claude`, which together reach Claude Code and OpenCode. Each target gets its own copy, never a link, so it works in git and on Windows without Developer Mode.
- Every copy carries `metadata.generated-by: litespec`. A project-scope copy is also stamped with the release; a global copy names no release, so one global skill serves projects on different releases. `add` replaces a copy it wrote and refuses a folder without its marker, with exit 1; `remove` deletes only a folder carrying the marker. Global scope writes under the user's home and needs no project file.
- `init --skill <agent>[,<agent>]` installs the skill at project scope during setup, and `--skill-global` installs it at global scope instead. Without `--skill`, `init` prints the `skill add` command as its last line.
- `model render` rewrites project-scope copies that carry the marker. `model check` reports `skill-drift` when a project copy differs from what the carried release generates. Global copies live outside the project and stay outside the check.

The rule is `litespec/core/agent#keep-the-agent-protocol-current`, which also names the skill. The [skill page](docs/tools/skill.md) states the full syntax. Decision 0039, Ship a LiteSpec Skill, records why.

### Part D: Decision Kinds, Convention Marks and Decision Indexes

- A technical decision carries an optional `kind`: `provider`, `package`, `format`, `boundary`, `topology`, or `replacement`. A product decision takes none. `litespec/core/model#record-each-technical-choice-as-a-decision` requires a decision only for a choice of one of the six kinds; otherwise the class documentation states the reason, and the mark names the record the class serves. Claimwick's `0005-render-receipts-as-pdf` reads `package`.
- `model check` reports `decision-kind-missing` for a technical decision with no `kind`, and `decision-scope-invalid` for a technical decision whose followers all sit in one module and each already carry an `implements` mark. Both are advisory.
- The default `litespec/core/agent#search-the-provisions-before-recording-a-decision` queries `rules` for the decision's subject first: where a provision makes the choice, the code follows that provision instead. `litespec new decision <name>` prints the provisions whose statement matches the name's words before it writes the files.
- A `follows` or `proves` mark may name a project convention as `<project>/conventions#<slug>`. An unknown convention ID reports `mark-unknown`, as an unknown decision does. Claimwick gains one convention that a class follows.
- A decision chooses between options at one moment, and its `reopenedWhen` names what would reopen it. A convention is a standing rule every change follows, and its `Reviewed for` question names how a reviewer finds a breach. `model check` reports `convention-folder-invalid` for a convention-shaped file under `.litespec/` outside `governance/conventions/`, where `rules` never reads it. A convention's `Applies to` takes a path glob or the scope keys provisions use, such as `stack: dotnet; artifact: command-handler`, and anything neither reports `convention-scope-invalid`. Both are advisory. `model check` accepts `.litespec/governance/conventions/` and the convention files in it, which the folder and page checks refused although `rules` reads them there.
- Folders carry ownership and layer only. A decision's concern is computed from its followers' paths, so it cannot drift. `model render` writes a `decision-index` region into the README of each decisions folder that carries the fence, grouped by `kind`, then by concern, with the choice, follower count and modules, `reopenedWhen`, and markers for `decision-unimplemented`, `decision-basis-missing` and `decision-scope-invalid`. It writes a `departure-index` region grouped by gap or permanent, ordered by `expiresOn`, with the provisions each departure covers.
- The book's decision chapter groups by kind, then by concern; each decision page lists its followers by module; and an external-system page shows the decision that chooses its provider. `model check` reports `decision-home-drift` for a module-level decision followed from more than one module, or a product-level decision followed only from one module. It is advisory.

Decision 0040, Require Decisions Only for Six Kinds of Choice, records why.

### Part E: Strength and Modal Word Agree

- The rule is `litespec/core/authoring#match-strength-to-the-modal-word`: a `required` statement holds MUST or MUST NOT, an `advisory` statement holds neither, and a permission on its own joins the provision it relaxes or becomes an obligation. `litespec-maintain validate` enforces it as `STANDARD_STRENGTH_MODAL`, and reports `TEMPLATE_CITATION_UNKNOWN` for a `litespec/...` citation in `templates/` that resolves to no provision.
- Nine provisions are reworded, each keeping its ID:
  - Required, now obliging: `core/agent#follow-the-local-pattern-before-the-model-query`, `core/agent#replace-only-declared-conventions`, `core/authoring#keep-a-pinned-release-for-as-long-as-it-serves`, `core/use-cases#exercise-rules-from-scenarios`, `core/use-cases#share-scenario-setup-in-background`, `frontend/components#place-a-drawing-no-composite-makes-in-an-exception-file`.
  - Advisory, now suggesting with a Deviation: `frontend/testing#test-observable-states`, `workspace/naming#use-current-language-features`, `workspace/naming#use-intent-revealing-boolean-names`.
- For `follow-the-local-pattern-before-the-model-query`, the statement reads "An agent MUST run the model query before a change that touches a permission carrying `risk`, and MAY rely on neighboring code otherwise." Its heading, and its rename, wait for 6.0.

### Part F: The Documentation and litespec.dev

- Selection indexes describe each page with its Intent's first sentence, with links rewritten the way page bodies are. They leave out the maintainer-only `core/maintaining` page and list the `rules`, `model`, `new` and `skill` tool pages with the Published URLs page. A "By Artifact" section names, for each artifact kind, the pages of the selection that carry provisions for it. Each index stays under 25 KB.
- `/<version>/llms-full.txt` is removed: Cloudflare analytics recorded no request for it in the 29 days before this release, while the indexes kept their readers. The layer bundles stay, and each section heading of a selection index links the bundle that carries the same text.
- The "Use with Agents" page shows the full generated block and a third step, "Install the Skill", with the `skill add` command.
- The guide [Run Rules After Every Edit](docs/guide/run-rules-after-every-edit.md) runs `rules` after every file edit: a Claude Code `PostToolUse` hook on `Edit|Write` that returns the short `rules` output as added context, a `Stop` hook running `model check --since <base>`, and an OpenCode plugin doing the same after each edit. `skill add` writes Markdown files only and installs no hooks.
- [Work with agents](docs/learn/working-with-agents.md) names the entry file each agent reads: Claude Code reads `CLAUDE.md` else the nearest `AGENTS.md`, and the rest read the nearest `AGENTS.md` except Gemini CLI with `GEMINI.md`. `init` prints a line when a `CLAUDE.md` does not import `AGENTS.md`, and `model check` reports `agent-protocol-unreached` as advisory for the same gap.

### Part G: Provision Changes Since v5.1.0

<!-- generated:provision-diff -->
### Provision Changes Since v5.1.0

Added (3):

- `litespec/core/agent#keep-the-agent-protocol-current`
- `litespec/core/agent#search-the-provisions-before-recording-a-decision`
- `litespec/core/authoring#match-strength-to-the-modal-word`

Removed (0):

None.

Renamed (0):

None.

Extensions added (0):

None.

Extensions removed (0):

None.

<!-- /generated:provision-diff -->

### Part H: Upgrading a Consumer

1. Install `LiteSpec.Cli` 5.2.0 (`dotnet tool update LiteSpec.Cli --version 5.2.0`) or rerun the install script, and set `reviewedLiteSpecVersion: 5.2.0` in `.litespec/project.yaml`.
2. Run `litespec model render`. It inserts or rewrites the `agent-protocol` region in `AGENTS.md` and rewrites each project-scope skill copy. Without it, `model check` reports `agent-protocol-missing`, `agent-protocol-drift`, or `skill-drift`. `render` leaves text outside the region alone, so delete the `## LiteSpec` section an earlier `init` wrote into `AGENTS.md`: the region replaces it.
3. Move each provision-shaped convention to `.litespec/governance/conventions/`, where `rules` reads it. A convention-shaped file anywhere else under `.litespec/` reports `convention-folder-invalid`.
4. Add the `decision-index` fence to the README of each decisions folder to index, and the `departure-index` fence to the README of each departures folder, then run `litespec model render` to fill them.
5. A project that selects the `audit` extension names its audit adoption decision in the selection's `decision` field. A project holding a `CLAUDE.md` adds the line `@AGENTS.md`, so Claude Code reads the protocol.
6. A technical decision may take its `kind`: `provider`, `package`, `format`, `boundary`, `topology`, or `replacement`. A decision with none reports `decision-kind-missing` as advisory.
7. A project that references `LiteSpec.Analyzers` updates it to 5.2.0.
8. Run `litespec model check` and fix each finding.

## v5.1.0

LiteSpec 5.1.0 lets a project require an explanation file for every record on the layers it names, and adds behavior Standards for keyboards, screen readers, reduced motion, color schemes and older browsers. It pins third-party packages to their major version, so a consumer takes patch and minor releases without waiting for LiteSpec. `model check` is several times faster on large projects. It is a minor release: no provision ID is removed or renamed. A consumer with a shared UI package adds a Browser Support section to its design contract, as Part H describes.

### Part A: Explanation Files a Project Requires

- `explanations.layers` in `.litespec/project.yaml` names the layers whose records must each carry an explanation file. It takes `intent`, `behavior` or both. Every page record on a named layer then needs its `<name>.md` beside its record file, with the sections its record type defines. Projects that leave the key out are unaffected.
- `model check` reports `explanation-missing` for a missing file or a missing required section, and `project-invalid` when `explanations.layers` names a layer the project does not claim in `layers`.
- `litespec new` writes the explanation file from `templates/consumer/<type>.md` when the new record's layer is listed, and from `templates/consumer/explanation.md` for a type with no template of its own.
- `litespec new feature <module>.<name>` writes the record `feature/<name>` in the module's folder. In 5.0.0 it refused every name: without a module it asked for one, and with one it rejected the identifier.

The rule is `litespec/core/model#require-explanation-files-on-the-layers-a-project-names`, and the [project file reference](docs/reference/project-file.md) lists the field.

### Part B: How a Screen Behaves

- Controlled UI Governance names three layers of a screen: product, behavior and parts. The parts never lower the behavior: a baseline component that closes a modal on an outside press, or traps Tab in a menu, is overridden.
- The pattern and foundation pages gain behavior Standards drawn from WCAG 2.2. They cover overlay dismissal and initial focus, live regions by urgency, when a field error appears and how assistive technology reads it, one send in flight, sortable and scrolling tables, aligned figures, calendar dates without a time zone, sibling pages as links, 3:1 focus indicators and input boundaries, color schemes, reduced motion, pause controls, text sizes in `rem`, and focus on a route change.
- The route suite checks focus after a route change, every declared color scheme and reduced motion.
- The pattern pages state what they contradicted before:
  - Amounts show the decimals each currency defines, and money fields are text inputs.
  - The session warning no longer expires.
  - The theme follows the device by default.
  - Every Compact line states its pattern's narrow behavior.

### Part C: Packages Pinned to Their Major

- `litespec.manifest.yaml` pins each third-party package to its major, written `N.x`, such as `Marten: 9.x`. The consumer's central version file or lockfile holds the exact version, so a consumer takes a patch or minor release of a baseline package without waiting for a LiteSpec release.
- Three packages stay exact: `LiteSpec.Analyzers`, which matches the CLI release, and the `shadcn` and `shadcn-svelte` CLIs, whose exact version the UI source lock records. The `node` and `pnpm` entries under `stack` stay exact too.
- `dependency-version-drift` reports a direct package outside its pin: another major, or a prerelease inside the pinned major. Its message reads `... is outside its manifest pin '9.x'.` for a major pin and keeps `... differs from its manifest pin ...` for an exact pin.

Decision 0036, Pin Third-Party Packages to Their Major, records why.

### Part D: The Book

- A use case shows its Kind once, and a scenario shows Given, When, Then and Result in their own sections only.
- The `norun` proof state reads "Not run".
- A page record no longer lists its own entries as links. In 5.0.0 they appeared under raw keys such as `use-case.records.id`.
- The top bar carries the Litenova family mark.

### Part E: Faster Model Check

On a project of 3,142 records and 19,334 files, `litespec model check` took 195 s in 5.0.0 and takes about 18 s in 5.1.0, with the same output. The checks run in parallel, the schema evaluator stops at the first failing shape, and record lookups use indexes built once per run. A run also reads the release's provision pages and schemas once, where 5.0.0 read the provision pages three times and could parse a schema once per parallel worker.

### Part F: The Documentation and litespec.dev

- `learn/README.md` is the starting page: what LiteSpec is, a five-minute picture, then five pages in reading order. Each concept is explained on one page, and the others link to it.
- `learn/reading-tracks.md` and `guide/folder-reference.md` are removed. Their content is in `learn/how-litespec-works.md` and the [folder reference](docs/reference/folders.md).
- On litespec.dev:
  - The sidebar is one tree in five groups, in reading order: Learn, Tutorial, Guides, Standard and Reference. Every area and folder opens and closes, starts open when it holds the current page, and lists its overview first.
  - Breadcrumbs show every level, and every breadcrumb entry in the page's structured data links its page.
  - A folder's overview page is titled by its folder, such as "CLI Commands Overview".
  - The Standard has an index page of linked cards, and "On this page" opens the section in view.
  - A pattern lists its facts with each label beside its value, and its Default links to the option it names.
  - The landing page is the opening title and the release badge, which links to this changelog.
  - Screens 1600px and wider get a wider column and larger type, and muted text reads at 6:1 or more in light mode.
  - Pages animate only when the reader's system allows motion.
  - On a phone, the page browser has a filter.

### Part G: Provision Changes Since v5.0.0

<!-- generated:provision-diff -->
### Provision Changes Since v5.0.0

Added (41):

- `litespec/core/model#require-explanation-files-on-the-layers-a-project-names`
- `litespec/frontend/components#make-touch-targets-fit-a-finger`
- `litespec/frontend/components#show-a-focus-indicator-that-stands-out`
- `litespec/frontend/data#keep-a-calendar-date-free-of-a-time-zone`
- `litespec/frontend/patterns/create-edit-remove#refuse-a-second-send-while-one-is-in-flight`
- `litespec/frontend/patterns/dialogs-and-overlays#hold-a-toast-while-a-modal-is-open`
- `litespec/frontend/patterns/dialogs-and-overlays#keep-tab-free-to-leave-a-menu-or-popover`
- `litespec/frontend/patterns/dialogs-and-overlays#keep-the-page-behind-a-modal-still`
- `litespec/frontend/patterns/dialogs-and-overlays#keep-unsaved-input-through-a-dismissal`
- `litespec/frontend/patterns/dialogs-and-overlays#pause-a-timed-toast-while-it-is-in-use`
- `litespec/frontend/patterns/dialogs-and-overlays#place-initial-focus-on-the-safe-action`
- `litespec/frontend/patterns/feedback-and-states#announce-each-status-by-its-urgency`
- `litespec/frontend/patterns/feedback-and-states#keep-unsent-input-when-the-connection-drops`
- `litespec/frontend/patterns/feedback-and-states#mark-a-loading-region-busy`
- `litespec/frontend/patterns/feedback-and-states#move-focus-to-a-refusal`
- `litespec/frontend/patterns/forms-and-fields#expose-a-field-error-to-assistive-technology`
- `litespec/frontend/patterns/forms-and-fields#keep-submit-enabled-to-reveal-errors`
- `litespec/frontend/patterns/forms-and-fields#mark-every-required-field`
- `litespec/frontend/patterns/forms-and-fields#match-the-keyboard-to-the-value`
- `litespec/frontend/patterns/forms-and-fields#refuse-enter-while-text-is-being-composed`
- `litespec/frontend/patterns/forms-and-fields#show-a-field-error-after-the-field-is-left`
- `litespec/frontend/patterns/forms-and-fields#state-each-fields-purpose`
- `litespec/frontend/patterns/forms-and-fields#take-a-name-in-one-field-of-any-script`
- `litespec/frontend/patterns/lists-and-tables#announce-a-lists-result-count`
- `litespec/frontend/patterns/lists-and-tables#keep-the-header-row-in-view`
- `litespec/frontend/patterns/lists-and-tables#make-a-scrolling-table-a-named-region`
- `litespec/frontend/patterns/lists-and-tables#mark-the-sorted-column`
- `litespec/frontend/patterns/lists-and-tables#shape-a-list-by-its-container`
- `litespec/frontend/patterns/money-time-density#align-figures-in-a-column`
- `litespec/frontend/patterns/money-time-density#mark-a-moment-with-its-machine-value`
- `litespec/frontend/patterns/navigation#draw-sibling-pages-as-links-not-tabs`
- `litespec/frontend/rendering#move-focus-on-a-route-change`
- `litespec/frontend/rendering#split-long-client-work`
- `litespec/frontend/ui#give-every-input-a-visible-boundary`
- `litespec/frontend/web/components#enforce-trusted-types-on-raw-markup`
- `litespec/frontend/web/ui#build-within-the-browser-support-target`
- `litespec/frontend/web/ui#give-moving-content-a-pause-control`
- `litespec/frontend/web/ui#honor-reduced-motion`
- `litespec/frontend/web/ui#render-each-declared-color-scheme`
- `litespec/frontend/web/ui#set-text-sizes-in-relative-units`
- `litespec/quality/ci#assert-loading-stability-and-blocking-time-per-route`

Removed (0):

None.

Renamed (0):

None.

Extensions added (0):

None.

Extensions removed (0):

None.

<!-- /generated:provision-diff -->

### Part H: Upgrading a Consumer

1. Install `LiteSpec.Cli` 5.1.0 (`dotnet tool update LiteSpec.Cli --version 5.1.0`) or rerun the install script, and set `reviewedLiteSpecVersion: 5.1.0` in `.litespec/project.yaml`.
2. A project with a shared UI package adds a `## Browser Support` section to its design contract, naming the browser target, as `templates/consumer/design-contract.md` shows. Without it, `model check` reports `ui-design-contract-invalid` with `missing required section 'Browser Support'`.
3. A project that references `LiteSpec.Analyzers` updates it to 5.1.0.
4. Run `litespec model check` and fix each finding.


## v5.0.0

LiteSpec 5.0.0 lets a project claim only the record layers it uses, writes every file a person edits in YAML, replaces exceptions with departures, and ships the `litespec` command line as a native executable for Windows, Linux and macOS. It is a major release: a consumer upgrades by following the steps in Part H, then running `litespec model check` until it is clean.

### Part A: Claim the Record Layers the Project Uses

- `layers` in the project file replaces the conformance level. A project names each record layer it claims, `intent`, `behavior`, `implementation` and `proof`, leaving layers out only from the bottom; `implementation` and `proof` each take `litespec`, LiteSpec's practice for the layer, or `own`, which keeps the team's practice and checks only that code and tests mark their records.
- Every provision and every finding code carries the record layer it governs and whether it ties that layer to the records (`trace`). `model check`, `rules`, the book and the analyzers report only what the claim covers, and the book shows an unclaimed layer as not claimed.
- A page's Scope block names its `Concern`; a provision's Applies to line may name its `layer` and `trace`.
- The operations alert and runbook checks belong to the `delivery` extension.
- The analyzers read the claim: the traceability rules run when Implementation is claimed, the architecture rules when it follows `litespec`, and LS4001 when Proof is claimed.

### Part B: People Write YAML, Programs Exchange JSON

- `.litespec/project.yaml`, `litespec.manifest.yaml`, the schemas (`schemas/<name>.schema.yaml`), the pattern catalog (`.litespec/implementation/patterns/catalog.yaml`), the UI source lock (`ui-source-lock.yaml`) and the presets are YAML that states its `schemaVersion` and names its schema in a first-line `# yaml-language-server: $schema=<url>` comment. Check results, `--format json` output, the book data and the provision index stay JSON.
- The project file holds `frontends` and `ui.package` at the top level, `stackConfig.dotnet.webapi` and `worker` as lists, and no `conformance`, `$schema`, `unstructuredDocs`, `paths.records`, `surfaces`, `sites`, `apiSolution` or `refusals.prefixes`.
- The schemas publish at `https://litespec.dev/5.0.0/schemas/<name>.schema.yaml`, including the new `check-result.schema.yaml`; a harness result that fails it reports `proof-invalid`.
- `litespec model render` writes the UI source lock: each component's digest, the preset and the CLI pin.

### Part C: One Departure Record

- The departure record replaces the exception record. It covers provisions, pages or finding codes on its `subject` or `paths`, with a reason; a gap the team means to close carries `expiresOn` and `exit`, and a lasting choice carries neither. It lives in `.litespec/governance/departures/`.
- `departure-expired` and `departure-invalid` replace the exception codes. No departure covers the findings the model needs to load.

### Part D: One Name per Concept

- A finding's `outcome` is `blocking`, `reported` or `covered`; `severity` leaves the JSON, and `model check` ends with `N findings, M blocking, K covered.`
- Completion stages read `unfulfilled`, `specified`, `coded` and `verified`.
- The qualified identifier is gone; a record shows its folder path and its module.
- Provision strengths read `required`, `default` and `advisory`.

### Part E: A Smaller, Bound Standard

- Near-duplicate provisions keep one home, and every citation follows it. Departures, testing and formats each have one page; how-to guides live under `docs/guide/`.
- Each UI pattern offers its Default and at most two other options.
- The `jobs` extension is cut to what a small team follows; `realtime` and `customer-rules` are extensions; tenant delegation is part of `tenancy`; sagas and workflow engines leave the standard.
- `litespec-maintain validate` reports a cited finding code, template or example record that does not exist, a `Checked by` line for the model check that names no code, a page the index does not reach, and a pattern with more than three options. The finding-code, folder and pin tables are generated.
- `quality/testing.md` holds one mock rule for every stack: a test substitutes only what the code under test does not own and what is not deterministic.
- An agent never weakens a test that proves a scenario, and `model check --since` reports `proof-hash-drift` for a proving test that changed while its scenario did not.

### Part F: A Native Command Line on Every Platform

- The CLI compiles ahead of time with .NET Native AOT for `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `linux-musl-x64`, `linux-musl-arm64`, `osx-x64` and `osx-arm64`, and needs no .NET runtime.
- `LiteSpec.Cli` on NuGet is a per-platform tool package, so `dotnet tool install`, `dotnet tool restore` and `dotnet litespec` work unchanged; every GitHub release carries a standalone archive per platform, `SHA256SUMS`, `install.sh` and `install.ps1`, each with a build provenance attestation.
- `litespec init --install standalone` writes a project that runs the CLI as `litespec`; in a consumer root, the install scripts install the release that `.litespec/project.yaml` reviews.
- The Linux glibc binaries run on glibc 2.28 and later and the musl binaries on Alpine 3.21 and later; the CLI computes SHA-256 itself.
- The CLI and the maintainer tool check every schema with LiteSpec's own JSON Schema evaluator, draft 2020-12 without dynamic references, anchors, `unevaluatedProperties`, `unevaluatedItems` and `contentSchema`.
- Every archive and package ships `THIRD-PARTY-NOTICES.md`.

### Part G: Provision Changes Since v4.0.0

<!-- generated:provision-diff -->
### Provision Changes Since v4.0.0

Added (145):

- `litespec/backend/domain#raise-the-past-tense-of-a-methods-own-verb`
- `litespec/backend/dotnet/domain#keep-clock-reads-and-random-values-out-of-domain`
- `litespec/backend/dotnet/domain#keep-double-and-float-out-of-exact-quantities`
- `litespec/backend/dotnet/domain#mark-each-changing-root-method-with-one-use-case`
- `litespec/backend/dotnet/naming#check-architectural-role-suffixes`
- `litespec/backend/dotnet/naming#check-repository-variable-names`
- `litespec/backend/dotnet/naming#check-result-part-names`
- `litespec/backend/dotnet/persistence#keep-pipeline-owned-collaborators-out-of-handlers`
- `litespec/backend/dotnet/stack#identify-an-aggregate-root-by-its-mark-and-state-record`
- `litespec/backend/dotnet/stack#pin-the-test-packages-in-the-manifest`
- `litespec/backend/dotnet/stack#run-mutation-testing-with-stryker-net`
- `litespec/backend/dotnet/stack#start-the-integration-database-in-a-container`
- `litespec/backend/dotnet/stack#test-with-xunit-v3-on-microsoft-testing-platform`
- `litespec/backend/persistence#test-persistence-against-the-pinned-database`
- `litespec/core/agent#protect-proofs-from-implementation-edits`
- `litespec/core/departures#depart-from-advice-without-a-record`
- `litespec/core/departures#record-a-project-wide-lowering-as-a-departure`
- `litespec/core/departures#record-accepted-gaps-as-departures`
- `litespec/core/language#cite-shared-provisions-in-their-published-form`
- `litespec/core/language#exclude-declared-content-paths-from-the-ascii-check`
- `litespec/core/language#exclude-the-compound-that-names-another-concept`
- `litespec/core/language#follow-the-identifier-form-of-each-record-type`
- `litespec/core/language#keep-wire-codes-stable`
- `litespec/core/language#name-records-with-one-to-six-words`
- `litespec/core/language#record-the-project-vocabulary-as-data`
- `litespec/core/language#reject-a-recorded-synonym-inside-its-scope`
- `litespec/core/language#resolve-every-identifier-citation`
- `litespec/core/language#review-each-term-for-its-lookalikes`
- `litespec/core/language#state-mannered-terms-literally`
- `litespec/core/language#use-every-identifier-once`
- `litespec/core/language#use-the-declared-record-identifier-grammar`
- `litespec/core/model#classify-every-specification-file`
- `litespec/core/model#declare-structured-specification-metadata`
- `litespec/core/model#derive-a-computed-fact-instead-of-restating-it`
- `litespec/core/model#keep-code-out-of-intent-and-behavior-fields`
- `litespec/core/model#rewrite-every-link-on-a-rename`
- `litespec/core/model#scaffold-pages-and-reserve-identifiers`
- `litespec/core/model#start-each-explanation-file-with-its-title`
- `litespec/core/model#state-what-happens-in-every-behavior-statement`
- `litespec/core/model#use-one-metadata-carrier`
- `litespec/core/model#validate-a-single-page-before-committing`
- `litespec/core/release#record-accepted-debt-as-a-departure`
- `litespec/core/scope#claim-the-record-layers-the-project-uses`
- `litespec/core/scope#write-every-hand-written-litespec-file-in-yaml`
- `litespec/core/scopes#depart-from-a-rule-only-through-a-recorded-departure`
- `litespec/core/scopes#give-every-provision-its-layer-and-trace`
- `litespec/ext/customer-rules#bound-tenant-rule-runs-per-period`
- `litespec/ext/customer-rules#isolate-hook-failures-from-the-trigger`
- `litespec/ext/customer-rules#record-the-customer-rules-catalog`
- `litespec/ext/customer-rules#refuse-unknown-catalog-entries`
- `litespec/ext/customer-rules#state-what-a-hook-may-not-assume`
- `litespec/ext/customer-rules#state-what-a-hook-may-rely-on`
- `litespec/ext/customer-rules#treat-tenant-rules-as-data`
- `litespec/ext/customer-rules#version-catalog-entries`
- `litespec/ext/delivery#ask-only-unanswered-questions`
- `litespec/ext/delivery#close-incident-departures-within-seven-days`
- `litespec/ext/delivery#cover-every-quality-requirement-with-an-alert-or-a-check`
- `litespec/ext/delivery#hold-back-example-rows-from-the-implementing-worker`
- `litespec/ext/delivery#name-every-runbook-from-an-alert-job-reaction-or-failure-policy`
- `litespec/ext/delivery#name-the-requirement-and-runbook-on-every-alert`
- `litespec/ext/delivery#point-each-operations-file-at-its-decision`
- `litespec/ext/delivery#restrict-a-worker-to-its-paths`
- `litespec/ext/delivery#verify-before-accepting-worker-output`
- `litespec/ext/delivery#write-a-brief-before-handing-off`
- `litespec/ext/realtime#authenticate-and-authorize-subscriptions`
- `litespec/ext/realtime#bound-realtime-resources`
- `litespec/ext/realtime#declare-realtime-freshness`
- `litespec/ext/realtime#place-realtime-code-at-outer-boundaries`
- `litespec/ext/realtime#reconnect-and-refresh-authoritative-state`
- `litespec/ext/realtime#record-realtime-need`
- `litespec/ext/realtime#record-transport-support`
- `litespec/ext/realtime#reject-cosmetic-realtime-adoption`
- `litespec/ext/realtime#reject-unbounded-slow-client-buffering`
- `litespec/ext/realtime#revalidate-long-lived-access`
- `litespec/ext/realtime#subscribe-through-narrow-functions`
- `litespec/ext/realtime#tolerate-notification-ordering-differences`
- `litespec/ext/realtime#use-server-sent-events-for-notifications`
- `litespec/ext/realtime#use-signalr-for-interactive-messaging`
- `litespec/frontend/blazor/stack#bind-blazor-routes-to-their-address`
- `litespec/frontend/blazor/stack#build-blazor-forms-on-the-shared-form-entry-point`
- `litespec/frontend/blazor/stack#declare-blazor-outside-the-controlled-ui-contract`
- `litespec/frontend/blazor/stack#keep-blazor-test-mocks-to-the-owned-boundaries`
- `litespec/frontend/blazor/stack#keep-class-and-style-bindings-out-of-blazor-page-code`
- `litespec/frontend/blazor/stack#keep-layouts-and-error-components-unmarked`
- `litespec/frontend/blazor/stack#keep-the-blazor-frame-routes-and-modules`
- `litespec/frontend/blazor/stack#load-blazor-route-data-before-its-view-renders`
- `litespec/frontend/blazor/stack#localize-blazor-copy-through-a-pinned-dictionary-library`
- `litespec/frontend/blazor/stack#mark-each-blazor-route-entry-with-its-screen`
- `litespec/frontend/blazor/stack#name-blazor-drawings-with-the-visual-suffix`
- `litespec/frontend/blazor/stack#render-raw-html-only-through-markupstring`
- `litespec/frontend/blazor/stack#run-blazor-logic-tests-on-xunitv3`
- `litespec/frontend/blazor/stack#show-route-failure-in-the-frames-route-error-component`
- `litespec/frontend/blazor/stack#use-a-layout-for-the-blazor-shell`
- `litespec/frontend/blazor/stack#validate-blazor-route-parameters-before-loading`
- `litespec/frontend/web/react/stack#add-the-tanstack-query-plugin-to-the-client-generator`
- `litespec/frontend/web/react/stack#apply-the-page-code-lint-to-route-and-module-code`
- `litespec/frontend/web/react/stack#declare-route-search-parameters-in-validatesearch`
- `litespec/frontend/web/react/stack#hold-a-routes-parts-in-its-route-file`
- `litespec/frontend/web/react/stack#keep-layouts-error-components-and-route-groups-unmarked`
- `litespec/frontend/web/react/stack#keep-react-test-mocks-to-the-owned-libraries`
- `litespec/frontend/web/react/stack#keep-the-react-frame-routes-and-modules`
- `litespec/frontend/web/react/stack#keep-the-tone-table-in-one-states-file`
- `litespec/frontend/web/react/stack#load-intent-targets-before-navigation`
- `litespec/frontend/web/react/stack#mark-each-react-route-entry-with-its-screen`
- `litespec/frontend/web/react/stack#meet-the-locale-dictionary-contract-with-the-dictionary-library`
- `litespec/frontend/web/react/stack#name-drawings-with-the-visual-suffix`
- `litespec/frontend/web/react/stack#prefetch-route-reads-in-the-loader`
- `litespec/frontend/web/react/stack#read-route-data-with-usesuspensequery`
- `litespec/frontend/web/react/stack#render-raw-html-only-through-dangerouslysetinnerhtml`
- `litespec/frontend/web/react/stack#run-the-registry-build-command`
- `litespec/frontend/web/react/stack#show-route-failure-in-the-route-error-component`
- `litespec/frontend/web/react/stack#use-named-props-for-class-and-style-bindings`
- `litespec/frontend/web/react/stack#use-the-shared-package-form-hook`
- `litespec/frontend/web/react/stack#use-the-tsx-extension-on-shared-files`
- `litespec/frontend/web/svelte/stack#add-the-tanstack-query-plugin-to-the-client-generator`
- `litespec/frontend/web/svelte/stack#apply-the-page-code-lint-to-route-and-module-code`
- `litespec/frontend/web/svelte/stack#declare-route-parameters-in-a-schema`
- `litespec/frontend/web/svelte/stack#hold-a-routes-parts-in-its-folder`
- `litespec/frontend/web/svelte/stack#keep-layout-files-error-pages-and-route-groups-unmarked`
- `litespec/frontend/web/svelte/stack#keep-route-group-names-in-router-syntax`
- `litespec/frontend/web/svelte/stack#keep-svelte-test-mocks-to-the-owned-libraries`
- `litespec/frontend/web/svelte/stack#keep-the-svelte-frame-routes-and-modules`
- `litespec/frontend/web/svelte/stack#keep-the-tone-table-in-one-states-file`
- `litespec/frontend/web/svelte/stack#load-intent-targets-before-navigation`
- `litespec/frontend/web/svelte/stack#mark-svelte-route-entries`
- `litespec/frontend/web/svelte/stack#meet-the-locale-dictionary-contract-with-the-dictionary-library`
- `litespec/frontend/web/svelte/stack#name-drawings-with-the-visual-suffix`
- `litespec/frontend/web/svelte/stack#name-the-module-extension-on-each-import`
- `litespec/frontend/web/svelte/stack#prefetch-route-reads-in-the-load`
- `litespec/frontend/web/svelte/stack#read-route-data-with-a-query-creator`
- `litespec/frontend/web/svelte/stack#render-raw-html-only-through-one-template-tag`
- `litespec/frontend/web/svelte/stack#resolve-imports-through-the-lib-alias`
- `litespec/frontend/web/svelte/stack#run-the-registry-build-command`
- `litespec/frontend/web/svelte/stack#show-route-failure-in-the-route-error-page`
- `litespec/frontend/web/svelte/stack#use-named-attributes-for-class-and-style-bindings`
- `litespec/frontend/web/svelte/stack#use-the-shared-package-form-creator`
- `litespec/frontend/web/svelte/stack#use-the-svelte-extension-on-shared-files`
- `litespec/frontend/web/svelte/stack#write-components-in-runes-mode`
- `litespec/quality/testing#derive-expected-values-from-the-scenario`
- `litespec/quality/testing#keep-the-test-projects-the-size-requires`
- `litespec/quality/testing#prove-each-rule-through-its-scenarios`
- `litespec/quality/testing#prove-each-scenario-through-the-public-boundary`
- `litespec/quality/testing#refuse-surviving-mutants-on-changed-lines`
- `litespec/quality/testing#use-evidence-rather-than-one-coverage-target`
- `litespec/quality/testing#use-one-mock-rule-for-every-stack`

Removed (114):

- `litespec/backend/dotnet/domain#expose-cross-record-keys-from-the-aggregate`
- `litespec/backend/dotnet/domain#raise-the-past-tense-of-a-methods-own-verb`
- `litespec/backend/dotnet/stack#identify-an-aggregate-root-by-its-mark-and-state-record-at-traced`
- `litespec/backend/identifiers#cite-shared-provisions-in-their-published-form`
- `litespec/backend/identifiers#follow-the-identifier-form-of-each-record-type`
- `litespec/backend/identifiers#keep-wire-codes-stable`
- `litespec/backend/identifiers#name-records-with-one-to-six-words`
- `litespec/backend/identifiers#resolve-every-identifier-citation`
- `litespec/backend/identifiers#use-every-identifier-once`
- `litespec/backend/persistence#test-persistence-against-postgresql`
- `litespec/backend/testing#derive-expected-values-from-the-scenario`
- `litespec/backend/testing#mark-the-test-that-proves-each-scenario`
- `litespec/backend/testing#prove-each-rule-through-its-scenarios`
- `litespec/backend/testing#refuse-surviving-mutants-on-changed-lines`
- `litespec/backend/testing#test-application-coordination`
- `litespec/backend/testing#use-evidence-rather-than-one-coverage-target`
- `litespec/core/access#declare-every-operation-on-every-external-system`
- `litespec/core/access#name-every-entry-point-with-its-kind`
- `litespec/core/authoring#classify-every-specification-file`
- `litespec/core/authoring#declare-structured-specification-metadata`
- `litespec/core/authoring#derive-a-computed-fact-instead-of-restating-it`
- `litespec/core/authoring#exclude-declared-content-paths-from-the-ascii-check`
- `litespec/core/authoring#exclude-the-compound-that-names-another-concept`
- `litespec/core/authoring#keep-code-out-of-intent-and-behavior-fields`
- `litespec/core/authoring#record-the-project-vocabulary-as-data`
- `litespec/core/authoring#reject-a-recorded-synonym-inside-its-scope`
- `litespec/core/authoring#review-each-term-for-its-lookalikes`
- `litespec/core/authoring#rewrite-every-link-on-a-rename`
- `litespec/core/authoring#scaffold-pages-and-reserve-identifiers`
- `litespec/core/authoring#start-each-explanation-file-with-its-title`
- `litespec/core/authoring#state-mannered-terms-literally`
- `litespec/core/authoring#state-what-happens-in-every-behavior-statement`
- `litespec/core/authoring#use-one-metadata-carrier`
- `litespec/core/authoring#use-the-declared-record-identifier-grammar`
- `litespec/core/authoring#validate-a-single-page-before-committing`
- `litespec/core/layers#close-incident-exceptions-within-seven-days`
- `litespec/core/model#give-every-use-case-its-results`
- `litespec/core/model#reach-behavior-from-every-intent-record`
- `litespec/core/model#record-a-project-wide-lowering-as-an-exception`
- `litespec/core/model#record-accepted-gaps-as-exceptions`
- `litespec/core/principles#build-only-what-the-specification-states`
- `litespec/core/principles#declare-every-edge`
- `litespec/core/principles#enter-facts-from-the-world-as-research-or-constraints`
- `litespec/core/principles#map-each-engine-step-to-one-use-case`
- `litespec/core/principles#prove-scenarios-with-tests`
- `litespec/core/principles#raise-what-a-lower-layer-needs-to-the-owner`
- `litespec/core/principles#write-each-layer-from-the-layer-above`
- `litespec/core/release#record-accepted-debt-as-an-exception`
- `litespec/core/scope#declare-the-conformance-level`
- `litespec/core/scope#keep-every-record-about-the-software`
- `litespec/core/scopes#depart-from-a-rule-only-through-a-recorded-exception`
- `litespec/core/scopes#give-every-provision-a-conformance-level`
- `litespec/core/writing#keep-company-facts-out-of-intent-prose`
- `litespec/core/writing#name-each-title-in-its-record-type-form`
- `litespec/ext/automation#bound-tenant-rule-runs-per-period`
- `litespec/ext/automation#isolate-hook-failures-from-the-trigger`
- `litespec/ext/automation#record-the-automation-catalog`
- `litespec/ext/automation#refuse-unknown-catalog-entries`
- `litespec/ext/automation#state-what-a-hook-may-not-assume`
- `litespec/ext/automation#state-what-a-hook-may-rely-on`
- `litespec/ext/automation#treat-tenant-rules-as-data`
- `litespec/ext/automation#version-catalog-entries`
- `litespec/ext/compat#declare-published-facts-as-integration-events`
- `litespec/ext/delegation#ask-only-unanswered-questions`
- `litespec/ext/delegation#hold-back-example-rows-from-the-implementing-worker`
- `litespec/ext/delegation#restrict-a-worker-to-its-paths`
- `litespec/ext/delegation#verify-before-accepting-worker-output`
- `litespec/ext/delegation#write-a-brief-before-delegating`
- `litespec/ext/delivery#apply-schema-work-before-traffic`
- `litespec/ext/delivery#keep-schema-work-out-of-startup`
- `litespec/ext/jobs#bound-the-ingest-buffer`
- `litespec/ext/jobs#declare-ingest-steps-in-order`
- `litespec/ext/jobs#declare-the-engine-carrier`
- `litespec/ext/jobs#define-the-closed-drop-reason-set`
- `litespec/ext/jobs#discard-poison-records-after-three-attempts`
- `litespec/ext/jobs#expose-drop-counts-per-reason`
- `litespec/ext/jobs#keep-engine-retry-configuration-in-implementation`
- `litespec/ext/jobs#map-each-engine-step-to-one-use-case`
- `litespec/ext/jobs#name-engine-steps-after-use-cases`
- `litespec/ext/jobs#read-enrichment-data-from-declared-sources`
- `litespec/ext/jobs#record-one-drop-reason-per-dropped-record`
- `litespec/ext/jobs#reject-unmapped-engine-steps`
- `litespec/ext/jobs#state-each-step-compensation`
- `litespec/ext/jobs#state-the-freshness-consequence`
- `litespec/ext/outbox#authenticate-and-authorize-subscriptions`
- `litespec/ext/outbox#bound-realtime-resources`
- `litespec/ext/outbox#declare-realtime-freshness`
- `litespec/ext/outbox#place-realtime-code-at-outer-boundaries`
- `litespec/ext/outbox#reconnect-and-refresh-authoritative-state`
- `litespec/ext/outbox#record-realtime-need`
- `litespec/ext/outbox#record-transport-support`
- `litespec/ext/outbox#reject-cosmetic-realtime-adoption`
- `litespec/ext/outbox#reject-unbounded-slow-client-buffering`
- `litespec/ext/outbox#revalidate-long-lived-access`
- `litespec/ext/outbox#subscribe-through-narrow-functions`
- `litespec/ext/outbox#tolerate-notification-ordering-differences`
- `litespec/ext/outbox#use-server-sent-events-for-notifications`
- `litespec/ext/outbox#use-signalr-for-interactive-messaging`
- `litespec/frontend/patterns/dialogs-and-overlays#bottom-sheet-on-a-phone`
- `litespec/frontend/patterns/forms-and-fields#keep-entered-values-after-a-refused-submit`
- `litespec/frontend/patterns/lists-and-tables#list-on-a-phone`
- `litespec/frontend/patterns/navigation#phone-navigation`
- `litespec/frontend/patterns/page-frames#record-drawer`
- `litespec/frontend/patterns/page-frames#show-one-primary-action-in-a-page-frame`
- `litespec/frontend/patterns/record-detail#hold-built-record-headers-to-one-primary-action`
- `litespec/frontend/patterns/record-detail#record-header-on-a-phone`
- `litespec/frontend/testing#keep-mocks-at-owned-boundaries`
- `litespec/frontend/ui#prove-every-result-a-route-calls`
- `litespec/frontend/web/svelte/components#write-components-in-runes-mode`
- `litespec/quality/operations#apply-schema-changes-outside-request-startup`
- `litespec/quality/operations#cover-every-quality-requirement-with-an-alert-or-a-check`
- `litespec/quality/operations#name-every-runbook-from-an-alert-job-reaction-or-failure-policy`
- `litespec/quality/operations#name-the-requirement-and-runbook-on-every-alert`
- `litespec/quality/operations#point-each-operations-file-at-its-decision`

Renamed (13):

- `litespec/backend/dotnet/application#keep-command-handlers-to-load-call-and-stage` to `litespec/backend/dotnet/application#bind-command-handlers-to-load-call-and-stage`
- `litespec/backend/dotnet/application#keep-query-handlers-free-of-writes` to `litespec/backend/dotnet/application#keep-query-handlers-free-of-repositories`
- `litespec/core/authoring#state-one-layer-per-page` to `litespec/core/authoring#state-one-tier-per-page`
- `litespec/core/release#qualify-the-checker-with-known-good-and-known-bad-fixtures` to `litespec/core/release#qualify-the-reader-with-known-good-and-known-bad-fixtures`
- `litespec/frontend/mobile/screens#restore-the-visitors-place` to `litespec/frontend/mobile/screens#restore-the-users-place`
- `litespec/frontend/patterns/admin-screens#bringing-data-from-spreadsheets` to `litespec/frontend/patterns/admin-screens#importing-data-from-a-file`
- `litespec/frontend/patterns/admin-screens#budget-codes-and-advances` to `litespec/frontend/patterns/admin-screens#budget-limits-and-advances`
- `litespec/frontend/patterns/admin-screens#supplier-invoice` to `litespec/frontend/patterns/admin-screens#subscription-invoices`
- `litespec/frontend/patterns/create-edit-remove#publishing-and-unpublishing-a-policy` to `litespec/frontend/patterns/create-edit-remove#publishing-and-unpublishing-a-draft`
- `litespec/frontend/patterns/forms-and-fields#color-field-for-the-mail-accent` to `litespec/frontend/patterns/forms-and-fields#color-field`
- `litespec/frontend/patterns/forms-and-fields#repeatable-group-for-budget-codes` to `litespec/frontend/patterns/forms-and-fields#repeatable-group`
- `litespec/frontend/patterns/lists-and-tables#trips-as-a-grid` to `litespec/frontend/patterns/lists-and-tables#the-layout-of-a-short-list`
- `litespec/frontend/patterns/record-detail#expense-record` to `litespec/frontend/patterns/record-detail#whole-record-screen`

Extensions added (2):

- `customer-rules`
- `realtime`

Extensions removed (2):

- `automation`
- `delegation`

<!-- /generated:provision-diff -->

### Part H: Upgrading a Consumer

1. Install `LiteSpec.Cli` 5.0.0 (`dotnet tool update LiteSpec.Cli --version 5.0.0`) or rerun the install script.
2. Rename `.litespec/project.json` to `.litespec/project.yaml` and write it as YAML: add the schema comment and `schemaVersion: 1`, set `reviewedLiteSpecVersion: 5.0.0`, and replace `conformance` with `layers`: `records` becomes `intent` and `behavior`; `traced` becomes all four with `implementation: own` and `proof: own`; `full` becomes all four with `litespec`, plus the `delivery` extension when the project runs alerts and runbooks.
3. Move `paths.frontends` to `frontends` and `paths.uiPackage` to `ui.package`, make `webapi` and `worker` lists, and delete the removed fields Part B names.
4. Convert the pattern catalog and the UI source lock to YAML at their 5.0.0 paths, drop `kind` and `shell` from the `DESIGN.md` metadata, and run `litespec model render` to rewrite the lock.
5. Rewrite each exception record as a departure under `.litespec/governance/departures/`: `kind: gap` keeps `expiresOn` and `exit`; `kind: departure` drops `expiresOn` when the choice is lasting; `covers` becomes a list.
6. Rename the code citations and marks of every provision the Part G list renames, and read `--format json` output for `outcome` instead of `severity` and `known`.
7. Run `litespec model check` and fix each finding.

## v4.0.0

LiteSpec 4.0.0 is a standard for specification-driven development of one bounded-context business application by people and coding agents. It defines a strict specification model of linked records beside graded engineering provisions, with git as the decision record. A consumer pins this release in `reviewedLiteSpecVersion`. The release takes effect as the `v4.0.0` tag.

### Part A: The Nature of LiteSpec

- The specification model is strict: a record follows its schema, links resolve, and code and tests mark the records they serve; a violation is a defect.
- Each provision states its strength, rule, default or advice, and where it applies; a check exists where one is cheap and sure.
- Git is the decision record: a record in the repository is decided, and the pull request that changes it is its review.
- The specification is closed: an agent builds what the specification states and takes anything missing to the owner or the backlog board.
- Every record is about the software: what the application does, holds, refuses at runtime or runs on.

### Part B: Git Is the Decision Record

- Records carry no history of their own; git carries who changed what and when.
- Completion is computed from code, tests and passing scenarios, and the book shows it first.
- An exception carries reason, exit and expiry; an expired exception is a blocking finding.
- A date about the outside world sits with its source as `readOn`.

### Part C: Eight Commands

- The CLI has eight commands: `init`, `new`, `rename`, `model check`, `model format`, `model query`, `book` and `rules`.
- `model check` is the one command CI runs: schema, folders, names, links, locality, reachability, marks and exceptions.
- `model render` has three regions: `alert-inventory`, `runbook-index` and `operations-log`.
- An additional command, finding code, analyzer rule or generated file needs an owner decision that records it.

### Part D: Provisions by Situation

- Each page declares its stack and layer; a provision adds `Applies to` only when narrower than its page.
- Every provision states `Strength`: rule, default or advice.
- The provision index carries scope and strength; the site groups Standard, Reference, Learn and LiteSpec's own records.

### Part E: Rules for the File at Hand

- `litespec rules <path or record id>` lists the applying provisions grouped by strength, with why each was retrieved; `--full` adds rationale and example.
- Project conventions and departures merge into the result; a departure shows in place of the provision it replaces.
- A retrieval evaluation with a precision target proves the command.

### Part F: The Consumer Uses the Same Structure

- Layer and artifact derive from the stack structure and the records a file marks.
- Project conventions live in `.litespec/governance/conventions/` in provision shape.
- A departure names the provision it replaces and a scope.
- Records use the same layer and artifact terms, so one query answers file, records and provisions together.

### Part G: Surfaces That State the Nature

- The README, AGENTS.md, the core pages, the command pages, the templates and this changelog state the nature above.
- The docs index groups pages with generated counts; the site navigation follows the same groups.

### Part H: Consumers Adopt the Whole Contract

- A consumer pins one release and adopts a later release by accepting its whole contract.
- A consumer declares the conformance level it claims in `.litespec/project.json`: `records`, `traced` or `full`. The levels nest, and `model check`, the book, `rules` and the analyzers report only the part of the contract the level claims.
- At `records` a project keeps its own code layout and needs no stack; at `traced` its code and tests mark their records and its test runs prove scenarios, in its own layout; at `full` it takes the selected stacks, the code layout, the analyzers and the operations provisions.
- Provision identifiers stay stable within a major version; the changelog of each release lists the provision changes since the previous tag, generated by `litespec-maintain changelog`.

### Part I: Every Record Is About the Software

- Intent reads module, then feature, then requirement; Behavior reads module, then aggregate, then use case.
- Features sit under `intent/modules/<module>/features/` with their requirements as entries; a requirement identifier has the form `requirement/<feature>.<name>`.
- A folder under `intent/modules/` that names no declared module is a blocking finding.
- Reachability blocks: a goal reaches a journey or a quality requirement, a problem reaches a feature or requirement, a feature or requirement reaches Behavior, a constraint is answered, research is cited, and a decision decides a record that reaches Behavior.
- Identifiers are short and unique in the product; the qualified identifier is computed from identifier segments plus placement, never written.

### Part J: One Placement Model for Every Layer

- Every record has one parent; the container is the parent; product, module, aggregate and entry point are the only folder nodes.
- Behavior, Implementation and Governance place each type per the placement table in the model page; Proof holds no authored records.
- Code and tests match the qualified identifier of the record they mark in folder and namespace, including frontend module folders.
- Module `dependsOn` holds no cycle; an integration event has one publishing module.

### Part K: Fields That State the Product

- Every record carries type, id, title, terms and records plus its type fields; every record carries one `summary`, and a record that makes a testable claim carries one `statement`.
- The project file carries project, size, shape, stacks, stackConfig, paths, marks, proof, dependencies, screenshots, refusals, selectedExtensions and `reviewedLiteSpecVersion`.
- `risk` sits on permission only; `setBy` uses product, operator or tenant; a rule names where retained facts live in `retainedIn`; a use case states its field read and write lifecycle.

### Part L: Complete Work Before Merging

- A branch may be incomplete; what merges is complete. `model check` reports reachability locally and blocks in the pull-request check; an exception with `expiresOn` parks one record.
- The folder wins: an identifier whose home segment disagrees with its folder is a blocking finding; each name segment is unique in the product.
- Tiers: G reads records and always blocks, S reads code and blocks where qualified, A reports and never blocks.
- An exception is live when present and unexpired.

### Part M: The Module Layout as the Default Architecture

- Layers are roles: Domain, Application, Infrastructure and WebApi with the reference table the architecture page states.
- One application project holds every module; hosts hold composition and HTTP plumbing.
- The folder tree uses closed folder sets per level; use case folders are flat; cross-module access runs only through `Contracts/` along `dependsOn`.
- The `layer-projects` extension holds the five-project layout for consumers that select it.

### Part N: Gaps Closed in the Standard

- A deviation is an exception of kind departure whose `covers` names the provision it replaces.
- Product patterns live in `implementation/patterns/`; product copy rules live in `implementation/writing/`; document pages may sit at a layer root.
- Module rules live in `behavior/modules/<module>/rules/`; adapter tests sit under the adapter's `Infrastructure/` path.
- Guidance precedence lives in one provision on the agent page.

### Part O: Checks a Partial Adopter Can Read

- Findings about Intent that no Behavior reaches yet report locally and block in the pull-request check, so Intent can run ahead of Behavior.
- The .NET reader reads several web and worker hosts, reports a default project root that matches nothing as `reader-missing`, and at `traced` finds an aggregate root by its mark and its state record.
- A JUnit test case proves a Behavior scenario through a `litespec.proves` property, so a runner whose steps carry no mark, or a stack with no code reader, still proves its scenarios.
- `model check` lists level A findings as a summary by code unless `--all` is given, and its JSON output maps G, S and A to error, warning and note.
- `init` writes a project file the schema accepts for every preset, including the `records` preset, and no size requires an exception record.

### Part P: Analyzers as Proof and a Smaller Rules Output

- A structural boundary needs an architecture test only where no analyzer or `model check` finding covers it; `analyzer-lowering-unrecorded` reports an analyzer rule lowered or switched off without an exception, so an analyzer can stand as the proof.
- LS1013 reports a switch over a state or closed-set record hierarchy that leaves a sealed case to its discard arm; the tests, not the compiler, catch a new case.
- LS2012 also reports a handler that takes the authorization guard.
- `litespec rules` prints statements only for the provisions that need judgment, the checked provisions as one line with their codes, and the layer-wide provisions by identifier; every provision on a page that names kinds of file names its own.

<!-- generated:provision-diff -->
### Provision Changes Since v3.0.0

Added (223):

- `litespec/backend/architecture#organize-code-by-module-aggregate-and-use-case`
- `litespec/backend/architecture#read-another-module-only-through-its-contracts`
- `litespec/backend/architecture#restrict-commands-to-their-own-module-aggregates`
- `litespec/backend/architecture#subscribe-across-modules-only-to-integration-events`
- `litespec/backend/dotnet/api#place-endpoints-in-their-use-case-folders`
- `litespec/backend/dotnet/application#use-the-use-case-folder-layout`
- `litespec/backend/dotnet/architecture#follow-declared-module-dependencies`
- `litespec/backend/dotnet/architecture#follow-layer-direction-in-every-file`
- `litespec/backend/dotnet/architecture#keep-application-types-in-their-layer-folders`
- `litespec/backend/dotnet/architecture#keep-closed-folder-sets-at-every-level`
- `litespec/backend/dotnet/architecture#keep-host-endpoints-in-hosts`
- `litespec/backend/dotnet/architecture#keep-use-case-folders-isolated`
- `litespec/backend/dotnet/architecture#mirror-modules-aggregates-and-use-cases-in-one-namespace-tree`
- `litespec/backend/dotnet/architecture#reach-another-module-only-through-contracts`
- `litespec/backend/dotnet/architecture#separate-the-shared-kernel-from-the-modules`
- `litespec/backend/dotnet/architecture#use-one-public-assembly-marker`
- `litespec/backend/dotnet/domain#use-the-domain-layer-folder-layout`
- `litespec/backend/dotnet/ext/layer-projects#keep-application-dependencies-narrow`
- `litespec/backend/dotnet/ext/layer-projects#keep-domain-package-free`
- `litespec/backend/dotnet/ext/layer-projects#keep-net-production-and-test-projects-separate`
- `litespec/backend/dotnet/ext/layer-projects#keep-one-application-assembly`
- `litespec/backend/dotnet/ext/layer-projects#keep-the-test-projects-the-size-requires`
- `litespec/backend/dotnet/ext/layer-projects#mirror-modules-in-folders-and-namespaces`
- `litespec/backend/dotnet/ext/layer-projects#run-litespecanalyzers-in-every-application-project`
- `litespec/backend/dotnet/ext/layer-projects#use-five-application-projects`
- `litespec/backend/dotnet/ext/layer-projects#use-the-domain-module-layout`
- `litespec/backend/dotnet/ext/layer-projects#use-the-endpoint-folder-layout`
- `litespec/backend/dotnet/ext/layer-projects#use-the-operation-folder-layout`
- `litespec/backend/dotnet/ext/layer-projects#use-the-project-reference-graph`
- `litespec/backend/dotnet/ext/layer-projects#use-this-baseline-package-ownership`
- `litespec/backend/dotnet/ext/layer-projects#use-this-infrastructure-layout`
- `litespec/backend/dotnet/packages#run-litespec-analyzers-in-the-business-projects-and-hosts`
- `litespec/backend/dotnet/persistence#use-the-persistence-layer-folder-layout`
- `litespec/backend/dotnet/stack#identify-an-aggregate-root-by-its-mark-and-state-record-at-traced`
- `litespec/backend/dotnet/stack#read-every-declared-web-and-worker-host`
- `litespec/backend/dotnet/stack#report-a-stack-root-that-matches-no-folder`
- `litespec/core/access#keep-permission-lists-to-entries`
- `litespec/core/agent#load-applicable-provisions-before-editing`
- `litespec/core/agent#name-judged-provisions-in-the-completion-report`
- `litespec/core/agent#raise-open-figures-to-the-owner`
- `litespec/core/authoring#generate-the-provision-diff-for-each-release`
- `litespec/core/domain-model#name-each-module-after-its-capability`
- `litespec/core/intent#admit-only-outside-pains-as-problems`
- `litespec/core/intent#define-each-recurring-capitalized-phrase`
- `litespec/core/intent#describe-every-journey`
- `litespec/core/intent#explain-every-problem-in-four-sections`
- `litespec/core/intent#grade-problem-evidence-by-kind`
- `litespec/core/intent#group-product-records-by-module`
- `litespec/core/intent#keep-actors-to-people-and-organizations`
- `litespec/core/intent#keep-company-operation-out-of-intent`
- `litespec/core/intent#move-every-goal-with-a-journey-or-a-quality-requirement`
- `litespec/core/intent#name-each-sibling-problem-or-merge-it`
- `litespec/core/intent#name-every-actor-from-a-journey-a-problem-or-an-access-position`
- `litespec/core/intent#name-no-solution-in-a-problem-statement`
- `litespec/core/intent#perform-each-journey-step-with-an-actor-or-a-system`
- `litespec/core/intent#reach-every-intent-record-with-behavior`
- `litespec/core/intent#shape-each-module-page`
- `litespec/core/intent#state-each-feature-with-its-offering`
- `litespec/core/intent#state-the-cost-and-workaround-of-every-problem`
- `litespec/core/layers#raise-open-needs-as-owner-questions-or-backlog-items`
- `litespec/core/layers#send-commercial-and-observable-figures-to-the-owner`
- `litespec/core/maintaining#keep-provision-identifiers-stable-within-a-major-version`
- `litespec/core/model#compute-completion-in-the-builder`
- `litespec/core/model#connect-across-modules-only-through-declared-dependencies`
- `litespec/core/model#declare-size-and-stacks`
- `litespec/core/model#hold-module-rules-in-rule-sets`
- `litespec/core/model#keep-each-name-unique-in-the-product`
- `litespec/core/model#keep-module-dependencies-free-of-cycles`
- `litespec/core/model#move-each-identifier-with-its-module`
- `litespec/core/model#publish-each-integration-event-from-one-module`
- `litespec/core/model#reach-behavior-from-every-intent-record`
- `litespec/core/model#record-each-screens-captures-from-the-gallery`
- `litespec/core/model#take-decision-numbers-from-one-sequence`
- `litespec/core/principles#build-only-what-the-specification-states`
- `litespec/core/principles#complete-work-before-merging`
- `litespec/core/principles#compute-completion-from-code-and-tests`
- `litespec/core/principles#keep-git-as-the-decision-record`
- `litespec/core/principles#keep-tools-small`
- `litespec/core/principles#raise-what-a-lower-layer-needs-to-the-owner`
- `litespec/core/principles#state-the-strength-of-every-provision`
- `litespec/core/principles#treat-code-beyond-silent-intent-as-evidence-for-an-owner-question`
- `litespec/core/principles#write-every-record-about-the-software`
- `litespec/core/privacy#complete-the-subject-export-before-erasure`
- `litespec/core/privacy#discard-rows-that-leave-no-trace`
- `litespec/core/privacy#keep-a-tombstone-where-deletion-stays-visible`
- `litespec/core/privacy#keep-tombstone-fields-minimal`
- `litespec/core/privacy#move-data-to-its-next-controller-instead-of-erasing`
- `litespec/core/privacy#purge-erased-data-from-restored-backups`
- `litespec/core/privacy#record-which-duty-wins-each-conflict`
- `litespec/core/privacy#remove-child-rows-through-their-parent-only`
- `litespec/core/privacy#require-a-fresh-export-after-changes`
- `litespec/core/privacy#run-one-sweep-job-per-data-class`
- `litespec/core/privacy#scope-erasure-to-what-the-subject-requested`
- `litespec/core/privacy#state-the-erasure-sentence-in-intent`
- `litespec/core/scope#declare-the-conformance-level`
- `litespec/core/scope#keep-every-litespec-file-under-one-folder`
- `litespec/core/scope#keep-every-record-about-the-software`
- `litespec/core/scopes#declare-the-page-scope`
- `litespec/core/scopes#depart-from-a-rule-only-through-a-recorded-exception`
- `litespec/core/scopes#give-every-provision-a-conformance-level`
- `litespec/core/scopes#name-the-artifact-of-every-provision-on-a-page-that-names-one`
- `litespec/core/scopes#record-each-replaced-default`
- `litespec/core/scopes#state-applies-to-only-when-narrower`
- `litespec/core/scopes#use-only-declared-scope-values`
- `litespec/core/system#drive-work-from-records`
- `litespec/core/use-cases#write-prose-on-every-use-case`
- `litespec/core/writing#apply-plain-mechanics`
- `litespec/core/writing#comment-on-why-not-what`
- `litespec/core/writing#compare-real-options-in-each-decision-record`
- `litespec/core/writing#give-each-explanation-file-its-fixed-sections`
- `litespec/core/writing#give-each-paragraph-one-idea`
- `litespec/core/writing#keep-company-facts-out-of-intent-prose`
- `litespec/core/writing#keep-each-record-sentence-within-twenty-five-words`
- `litespec/core/writing#name-each-title-in-its-record-type-form`
- `litespec/core/writing#open-each-summary-with-who-and-what-is-at-stake`
- `litespec/core/writing#put-the-actor-first`
- `litespec/core/writing#state-each-statement-without-modal-words`
- `litespec/core/writing#use-literal-words`
- `litespec/core/writing#write-each-changelog-as-a-release-comparison`
- `litespec/core/writing#write-each-documentation-page-as-one-kind`
- `litespec/core/writing#write-every-record-title-in-title-case`
- `litespec/core/writing#write-for-the-reader-who-arrives-cold`
- `litespec/ext/automation#record-the-automation-catalog`
- `litespec/ext/compat#record-breaking-behavior-changes-as-decisions`
- `litespec/ext/compat#reject-breaking-diffs-without-authorization`
- `litespec/ext/delivery#accept-every-shipped-package-license-explicitly`
- `litespec/ext/delivery#apply-oci-release-labels`
- `litespec/ext/delivery#apply-schema-work-before-traffic`
- `litespec/ext/delivery#apply-the-documented-defaults`
- `litespec/ext/delivery#attach-dashboard-links-to-production-objectives`
- `litespec/ext/delivery#build-from-the-workspace-root`
- `litespec/ext/delivery#build-release-images-in-stages`
- `litespec/ext/delivery#copy-only-runtime-files`
- `litespec/ext/delivery#cover-the-baseline-alert-set`
- `litespec/ext/delivery#declare-writable-paths-and-limits`
- `litespec/ext/delivery#define-actionable-baseline-alerts`
- `litespec/ext/delivery#define-backup-and-restore-behavior`
- `litespec/ext/delivery#enforce-the-supply-chain-gate`
- `litespec/ext/delivery#exclude-build-material-from-runtime-images`
- `litespec/ext/delivery#exclude-build-timestamps-from-contracts`
- `litespec/ext/delivery#exclude-environment-configuration-from-images`
- `litespec/ext/delivery#exclude-insecure-frontend-secret-carriers`
- `litespec/ext/delivery#exercise-a-restore-before-the-first-production-data`
- `litespec/ext/delivery#exercise-every-runbook-before-release`
- `litespec/ext/delivery#keep-a-canonical-job-graph`
- `litespec/ext/delivery#keep-a-first-release-readiness-record`
- `litespec/ext/delivery#keep-deployment-descriptors-together`
- `litespec/ext/delivery#keep-each-alert-threshold-to-its-requirements-measure`
- `litespec/ext/delivery#keep-mutable-data-external`
- `litespec/ext/delivery#keep-rollback-executable`
- `litespec/ext/delivery#keep-schema-work-out-of-startup`
- `litespec/ext/delivery#keep-scripts-at-the-root`
- `litespec/ext/delivery#limit-container-privileges`
- `litespec/ext/delivery#match-every-shipped-package-to-its-pin`
- `litespec/ext/delivery#meet-release-readiness-gates`
- `litespec/ext/delivery#place-dockerfiles-beside-deployables`
- `litespec/ext/delivery#promote-verified-artifacts`
- `litespec/ext/delivery#protect-the-default-branch`
- `litespec/ext/delivery#provide-release-data-recovery`
- `litespec/ext/delivery#provide-release-delivery-controls`
- `litespec/ext/delivery#provide-release-operating-visibility`
- `litespec/ext/delivery#publish-a-book-preview-for-every-change`
- `litespec/ext/delivery#record-each-drill-run-as-a-check-result`
- `litespec/ext/delivery#record-every-branch-protection-bypass`
- `litespec/ext/delivery#record-image-digests`
- `litespec/ext/delivery#record-operating-readiness`
- `litespec/ext/delivery#record-release-evidence`
- `litespec/ext/delivery#report-liveness-from-every-recurring-job`
- `litespec/ext/delivery#review-schema-artifacts`
- `litespec/ext/delivery#route-each-severity-to-a-declared-destination`
- `litespec/ext/delivery#run-images-as-non-root`
- `litespec/ext/delivery#run-the-application-as-pid-1`
- `litespec/ext/delivery#separate-frontend-configuration-classes`
- `litespec/ext/delivery#set-sufficient-shutdown-time`
- `litespec/ext/delivery#state-availability-objectives-as-openslo-files`
- `litespec/ext/delivery#supply-runtime-configuration-externally`
- `litespec/ext/delivery#test-released-traffic`
- `litespec/ext/delivery#treat-check-warnings-as-failures`
- `litespec/ext/delivery#use-a-repeatable-deployment`
- `litespec/ext/delivery#use-protected-frontend-secret-delivery`
- `litespec/ext/delivery#use-stable-service-names`
- `litespec/ext/delivery#wait-for-replica-readiness`
- `litespec/ext/delivery#write-runtime-logs-to-streams`
- `litespec/ext/jobs#apply-item-read-authorization`
- `litespec/ext/jobs#audit-export-reads`
- `litespec/ext/jobs#avoid-speculative-reporting-systems`
- `litespec/ext/jobs#bound-the-ingest-buffer`
- `litespec/ext/jobs#confirm-bulk-money-actions-out-of-band`
- `litespec/ext/jobs#declare-export-paging`
- `litespec/ext/jobs#declare-ingest-steps-in-order`
- `litespec/ext/jobs#declare-the-engine-carrier`
- `litespec/ext/jobs#define-export-encoding-and-columns`
- `litespec/ext/jobs#define-report-limits`
- `litespec/ext/jobs#define-the-closed-drop-reason-set`
- `litespec/ext/jobs#discard-poison-records-after-three-attempts`
- `litespec/ext/jobs#escape-formula-leading-export-values`
- `litespec/ext/jobs#expose-drop-counts-per-reason`
- `litespec/ext/jobs#keep-engine-retry-configuration-in-implementation`
- `litespec/ext/jobs#keep-raw-sql-in-infrastructure`
- `litespec/ext/jobs#keep-report-definitions-in-application`
- `litespec/ext/jobs#keep-report-providers-in-infrastructure`
- `litespec/ext/jobs#map-each-engine-step-to-one-use-case`
- `litespec/ext/jobs#name-engine-steps-after-use-cases`
- `litespec/ext/jobs#order-queue-items-by-score`
- `litespec/ext/jobs#order-unscored-queues-by-age`
- `litespec/ext/jobs#parameterize-report-sql`
- `litespec/ext/jobs#protect-export-output`
- `litespec/ext/jobs#read-enrichment-data-from-declared-sources`
- `litespec/ext/jobs#record-one-drop-reason-per-dropped-record`
- `litespec/ext/jobs#record-reporting-need`
- `litespec/ext/jobs#reject-unmapped-engine-steps`
- `litespec/ext/jobs#release-claims-past-their-lease`
- `litespec/ext/jobs#review-report-plans`
- `litespec/ext/jobs#run-budget-exceeding-exports-in-worker`
- `litespec/ext/jobs#scope-export-output-to-the-tenant`
- `litespec/ext/jobs#separate-worker-orchestration`
- `litespec/ext/jobs#show-a-preview-before-bulk-money-actions`
- `litespec/ext/jobs#show-the-score-beside-each-item`
- `litespec/ext/jobs#state-each-step-compensation`
- `litespec/ext/jobs#state-the-claim-mode`
- `litespec/ext/jobs#state-the-freshness-consequence`
- `litespec/ext/jobs#support-report-cancellation`
- `litespec/ext/outbox#authenticate-and-authorize-subscriptions`
- `litespec/ext/outbox#bound-realtime-resources`
- `litespec/ext/outbox#declare-realtime-freshness`
- `litespec/ext/outbox#place-realtime-code-at-outer-boundaries`
- `litespec/ext/outbox#reconnect-and-refresh-authoritative-state`
- `litespec/ext/outbox#record-realtime-need`
- `litespec/ext/outbox#record-transport-support`
- `litespec/ext/outbox#reject-cosmetic-realtime-adoption`
- `litespec/ext/outbox#reject-unbounded-slow-client-buffering`
- `litespec/ext/outbox#revalidate-long-lived-access`
- `litespec/ext/outbox#subscribe-through-narrow-functions`
- `litespec/ext/outbox#tolerate-notification-ordering-differences`
- `litespec/ext/outbox#use-server-sent-events-for-notifications`
- `litespec/ext/outbox#use-signalr-for-interactive-messaging`
- `litespec/frontend/web/components#keep-component-boundaries-typed`
- `litespec/quality/operations#name-every-runbook-from-an-alert-job-reaction-or-failure-policy`

Removed (439):

- `litespec/backend/api#state-an-unexpressible-transition-as-a-custom-method`
- `litespec/backend/api#use-put-for-a-whole-replacement`
- `litespec/backend/architecture#keep-one-application-part`
- `litespec/backend/architecture#organize-every-layer-by-module-and-use-case`
- `litespec/backend/architecture#use-five-application-parts`
- `litespec/backend/dotnet/api#use-the-endpoint-folder-layout`
- `litespec/backend/dotnet/application#use-the-operation-folder-layout`
- `litespec/backend/dotnet/architecture#keep-one-application-assembly`
- `litespec/backend/dotnet/architecture#mirror-modules-in-folders-and-namespaces`
- `litespec/backend/dotnet/architecture#use-five-application-projects`
- `litespec/backend/dotnet/architecture#use-one-public-assembly-marker-per-scanned-project`
- `litespec/backend/dotnet/config#bind-setting-records-to-options`
- `litespec/backend/dotnet/config#validate-backend-options-at-startup`
- `litespec/backend/dotnet/domain#use-the-domain-module-layout`
- `litespec/backend/dotnet/ext/efcore#apply-migrations-as-release-work`
- `litespec/backend/dotnet/ext/efcore#avoid-per-aggregate-read-stores`
- `litespec/backend/dotnet/ext/efcore#commit-ef-core-command-work-once`
- `litespec/backend/dotnet/ext/efcore#configure-ef-core-mappings-in-infrastructure`
- `litespec/backend/dotnet/ext/efcore#configure-optimistic-tokens`
- `litespec/backend/dotnet/ext/efcore#configure-relational-details-explicitly`
- `litespec/backend/dotnet/ext/efcore#define-ef-core-query-roots`
- `litespec/backend/dotnet/ext/efcore#exclude-direct-handler-commits`
- `litespec/backend/dotnet/ext/efcore#generate-migrations-for-schema-changes`
- `litespec/backend/dotnet/ext/efcore#implement-query-roots-in-infrastructure`
- `litespec/backend/dotnet/ext/efcore#keep-migration-files-together`
- `litespec/backend/dotnet/ext/efcore#map-ef-core-concurrency-conflict`
- `litespec/backend/dotnet/ext/efcore#map-stable-relational-state-shape`
- `litespec/backend/dotnet/ext/efcore#map-unique-constraint-violations-to-their-refusals`
- `litespec/backend/dotnet/ext/efcore#map-unsupported-state-shapes-in-infrastructure`
- `litespec/backend/dotnet/ext/efcore#process-changed-aggregate-events`
- `litespec/backend/dotnet/ext/efcore#project-ef-core-queries-directly`
- `litespec/backend/dotnet/ext/efcore#record-ef-core-replacement-scope`
- `litespec/backend/dotnet/ext/efcore#record-provider-selection`
- `litespec/backend/dotnet/ext/efcore#register-one-command-post-handler`
- `litespec/backend/dotnet/ext/efcore#reject-automatic-command-retry`
- `litespec/backend/dotnet/ext/efcore#reject-cross-provider-outbox-storage`
- `litespec/backend/dotnet/ext/efcore#reject-mixed-provider-writes`
- `litespec/backend/dotnet/ext/efcore#reject-startup-schema-mutation`
- `litespec/backend/dotnet/ext/efcore#resolve-cross-provider-invariants`
- `litespec/backend/dotnet/ext/efcore#resolve-the-tenant-at-context-creation`
- `litespec/backend/dotnet/ext/efcore#retain-domain-state-values`
- `litespec/backend/dotnet/ext/efcore#retain-marten-query-boundary`
- `litespec/backend/dotnet/ext/efcore#retain-unaffected-baseline-persistence`
- `litespec/backend/dotnet/ext/efcore#review-migration-effects`
- `litespec/backend/dotnet/ext/efcore#review-new-persisted-states`
- `litespec/backend/dotnet/ext/efcore#stage-aggregate-writes-in-repositories`
- `litespec/backend/dotnet/ext/efcore#stage-ef-core-outbox-records-together`
- `litespec/backend/dotnet/ext/efcore#test-migration-starting-states`
- `litespec/backend/dotnet/ext/efcore#use-direct-state-mapping-only-when-supported`
- `litespec/backend/dotnet/ext/efcore#use-durable-outbox-delivery`
- `litespec/backend/dotnet/ext/efcore#use-one-write-provider`
- `litespec/backend/dotnet/ext/efcore#use-snake-case-relational-names`
- `litespec/backend/dotnet/ext/efcore#use-the-ef-core-infrastructure-layout`
- `litespec/backend/dotnet/naming#group-event-handlers-by-the-fact-they-handle`
- `litespec/backend/dotnet/naming#name-asynchronous-methods-completely`
- `litespec/backend/dotnet/naming#name-repository-variables-after-their-interface`
- `litespec/backend/dotnet/naming#name-result-parts-after-their-result`
- `litespec/backend/dotnet/packages#keep-application-dependencies-narrow`
- `litespec/backend/dotnet/packages#keep-domain-package-free`
- `litespec/backend/dotnet/packages#pin-every-dependency-centrally`
- `litespec/backend/dotnet/packages#run-litespecanalyzers-in-every-application-project`
- `litespec/backend/dotnet/packages#use-the-project-reference-graph`
- `litespec/backend/dotnet/packages#use-this-baseline-package-ownership`
- `litespec/backend/dotnet/persistence#use-this-infrastructure-layout`
- `litespec/backend/dotnet/testing#enforce-architecture-rules`
- `litespec/backend/dotnet/testing#gate-changed-lines-with-mutation-testing`
- `litespec/backend/dotnet/testing#generate-model-tests-from-declared-transitions`
- `litespec/backend/dotnet/testing#keep-the-test-projects-the-size-requires`
- `litespec/backend/dotnet/testing#prove-each-scenario-with-a-test-that-calls-its-use-case`
- `litespec/backend/dotnet/testing#seed-property-tests-from-example-tables`
- `litespec/backend/dotnet/testing#test-http-integration-through-the-real-host`
- `litespec/backend/dotnet/testing#use-one-production-faithful-integration-harness`
- `litespec/backend/dotnet/workspace#declare-size-and-stacks-in-project-config`
- `litespec/backend/dotnet/workspace#keep-net-production-and-test-projects-separate`
- `litespec/backend/identifiers#keep-aggregate-names-unique-across-the-project`
- `litespec/backend/identifiers#keep-use-case-names-unique-across-the-project`
- `litespec/backend/testing#assert-architecture-boundaries-with-tests`
- `litespec/core/access#keep-permission-and-entry-point-lists-to-entries`
- `litespec/core/access#name-the-actor-for-every-external-system`
- `litespec/core/access#route-cross-tenant-access-through-the-security-queue`
- `litespec/core/agent#mark-transcribed-records-during-adoption`
- `litespec/core/agent#raise-questions-in-ballots-with-recommendations`
- `litespec/core/authoring#check-the-vocabulary-on-every-surface-a-reader-meets`
- `litespec/core/domain-model#close-every-saga-with-named-exits-and-a-driver`
- `litespec/core/domain-model#prove-every-saga-guard-and-exit-with-a-scenario`
- `litespec/core/domain-model#state-each-saga-step-with-its-compensation`
- `litespec/core/intent#group-product-records-by-area`
- `litespec/core/intent#group-questions-into-ballots`
- `litespec/core/intent#leave-business-choices-to-the-decider`
- `litespec/core/intent#name-the-person-who-approved-a-decision`
- `litespec/core/intent#replace-a-decision-with-a-new-record`
- `litespec/core/intent#shape-each-topic-page`
- `litespec/core/intent#state-each-feature-with-its-lifecycle`
- `litespec/core/language#name-each-change-code-with-a-past-participle`
- `litespec/core/layers#flag-records-when-a-parent-record-changes`
- `litespec/core/layers#raise-commercial-and-observable-figures-as-questions`
- `litespec/core/layers#raise-open-needs-as-draft-questions`
- `litespec/core/model#answer-each-question-on-its-record`
- `litespec/core/model#apply-guidance-precedence`
- `litespec/core/model#approve-tier-1-records-by-a-person`
- `litespec/core/model#declare-size-stacks-and-optional-types`
- `litespec/core/model#derive-generic-refusals`
- `litespec/core/model#end-transcription-at-the-named-decision`
- `litespec/core/model#flag-every-record-whose-parent-changed`
- `litespec/core/model#hold-approval-behind-draft-decisions`
- `litespec/core/model#hold-approval-behind-open-questions`
- `litespec/core/model#hold-each-finding-to-its-own-status`
- `litespec/core/model#hold-transcribed-records-in-draft`
- `litespec/core/model#keep-one-owner-and-status-on-every-record`
- `litespec/core/model#record-approval-as-data`
- `litespec/core/model#resolve-ties-by-the-later-decision`
- `litespec/core/model#retire-records-with-replaces`
- `litespec/core/model#use-the-layer-status-vocabulary`
- `litespec/core/principles#classify-record-authority`
- `litespec/core/principles#locate-record-status-in-frontmatter`
- `litespec/core/principles#raise-what-a-lower-layer-needs-as-a-question`
- `litespec/core/principles#refuse-approval-behind-a-draft-decision`
- `litespec/core/principles#render-consequences-as-context-outside-approval`
- `litespec/core/principles#retire-public-behavior-deliberately`
- `litespec/core/principles#separate-authority-from-implementation`
- `litespec/core/principles#treat-code-beyond-silent-intent-as-evidence-for-a-question`
- `litespec/core/privacy#review-every-erasure-exemption-before-its-date`
- `litespec/core/release#advise-without-gating-as-an-agent`
- `litespec/core/release#approve-drafts-in-bounded-batches`
- `litespec/core/release#compute-the-review-queue-from-the-model`
- `litespec/core/release#draw-each-tier-3-sample-from-the-semantic-hash`
- `litespec/core/release#hold-only-the-blocked-records-of-a-type-batch`
- `litespec/core/release#keep-a-first-release-readiness-record`
- `litespec/core/release#keep-unfinished-behavior-in-draft`
- `litespec/core/release#meet-release-readiness-gates`
- `litespec/core/release#name-the-security-reviewer-in-the-project-file`
- `litespec/core/release#provide-release-data-recovery`
- `litespec/core/release#provide-release-delivery-controls`
- `litespec/core/release#provide-release-operating-visibility`
- `litespec/core/release#record-operating-readiness`
- `litespec/core/release#record-release-evidence`
- `litespec/core/release#refuse-a-batch-holding-an-open-question`
- `litespec/core/release#refuse-a-batch-without-a-named-approver`
- `litespec/core/release#refuse-a-record-whose-effective-status-stays-draft`
- `litespec/core/release#refuse-self-review-alone-for-tier-1-behavior`
- `litespec/core/release#require-passing-scenarios-and-advisory-review-for-tier-1-behavior`
- `litespec/core/release#review-behavior-changes-through-the-behavior-diff`
- `litespec/core/release#review-intent-changes-through-the-intent-diff-and-ballots`
- `litespec/core/release#review-the-security-queue-separately-from-reviewed`
- `litespec/core/release#sample-tier-3-behavior-reviews`
- `litespec/core/release#treat-check-warnings-as-failures`
- `litespec/core/release#write-a-manifest-for-every-batch-approval`
- `litespec/core/scope#record-the-review-configuration`
- `litespec/core/scope#record-the-transcription-endpoint`
- `litespec/core/system#drive-work-from-approved-records`
- `litespec/core/use-cases#write-prose-on-significant-use-cases`
- `litespec/ext/automation#review-the-automation-catalog`
- `litespec/ext/compat#raise-breaking-behavior-changes-as-intent-questions`
- `litespec/ext/compat#reject-unapproved-breaking-diffs`
- `litespec/ext/containers#apply-oci-release-labels`
- `litespec/ext/containers#apply-schema-work-before-traffic`
- `litespec/ext/containers#build-from-the-workspace-root`
- `litespec/ext/containers#build-release-images-in-stages`
- `litespec/ext/containers#copy-only-runtime-files`
- `litespec/ext/containers#declare-writable-paths-and-limits`
- `litespec/ext/containers#exclude-build-material-from-runtime-images`
- `litespec/ext/containers#exclude-build-timestamps-from-contracts`
- `litespec/ext/containers#exclude-environment-configuration-from-images`
- `litespec/ext/containers#exclude-insecure-frontend-secret-carriers`
- `litespec/ext/containers#keep-mutable-data-external`
- `litespec/ext/containers#keep-schema-work-out-of-startup`
- `litespec/ext/containers#limit-container-privileges`
- `litespec/ext/containers#place-dockerfiles-beside-deployables`
- `litespec/ext/containers#record-image-digests`
- `litespec/ext/containers#retain-rollback-material`
- `litespec/ext/containers#run-images-as-non-root`
- `litespec/ext/containers#run-the-application-as-pid-1`
- `litespec/ext/containers#separate-frontend-configuration-classes`
- `litespec/ext/containers#set-sufficient-shutdown-time`
- `litespec/ext/containers#supply-runtime-configuration-externally`
- `litespec/ext/containers#test-released-traffic`
- `litespec/ext/containers#use-protected-frontend-secret-delivery`
- `litespec/ext/containers#wait-for-replica-readiness`
- `litespec/ext/containers#write-runtime-logs-to-streams`
- `litespec/ext/pipeline#bound-the-ingest-buffer`
- `litespec/ext/pipeline#declare-ingest-steps-in-order`
- `litespec/ext/pipeline#define-the-closed-drop-reason-set`
- `litespec/ext/pipeline#discard-poison-records-after-three-attempts`
- `litespec/ext/pipeline#expose-drop-counts-per-reason`
- `litespec/ext/pipeline#read-enrichment-data-from-declared-sources`
- `litespec/ext/pipeline#record-one-drop-reason-per-dropped-record`
- `litespec/ext/pipeline#state-the-freshness-consequence`
- `litespec/ext/plans#record-plan-prices-as-business-requirement-values`
- `litespec/ext/privacy#approve-the-erasure-sentence-in-intent`
- `litespec/ext/privacy#complete-the-subject-export-before-erasure`
- `litespec/ext/privacy#discard-rows-that-leave-no-trace`
- `litespec/ext/privacy#keep-a-tombstone-where-deletion-stays-visible`
- `litespec/ext/privacy#keep-tombstone-fields-minimal`
- `litespec/ext/privacy#move-data-to-its-next-controller-instead-of-erasing`
- `litespec/ext/privacy#purge-erased-data-from-restored-backups`
- `litespec/ext/privacy#record-which-duty-wins-each-conflict`
- `litespec/ext/privacy#remove-child-rows-through-their-parent-only`
- `litespec/ext/privacy#require-a-fresh-export-after-changes`
- `litespec/ext/privacy#run-one-sweep-job-per-data-class`
- `litespec/ext/privacy#scope-erasure-to-what-the-subject-requested`
- `litespec/ext/queues#confirm-bulk-money-actions-out-of-band`
- `litespec/ext/queues#order-queue-items-by-score`
- `litespec/ext/queues#order-unscored-queues-by-age`
- `litespec/ext/queues#release-claims-past-their-lease`
- `litespec/ext/queues#show-a-preview-before-bulk-money-actions`
- `litespec/ext/queues#show-the-score-beside-each-item`
- `litespec/ext/queues#state-the-claim-mode`
- `litespec/ext/realtime#authenticate-and-authorize-subscriptions`
- `litespec/ext/realtime#bound-realtime-resources`
- `litespec/ext/realtime#declare-realtime-freshness`
- `litespec/ext/realtime#place-realtime-code-at-outer-boundaries`
- `litespec/ext/realtime#reconnect-and-refresh-authoritative-state`
- `litespec/ext/realtime#record-realtime-need`
- `litespec/ext/realtime#record-transport-support`
- `litespec/ext/realtime#reject-cosmetic-realtime-adoption`
- `litespec/ext/realtime#reject-unbounded-slow-client-buffering`
- `litespec/ext/realtime#revalidate-long-lived-access`
- `litespec/ext/realtime#subscribe-through-narrow-functions`
- `litespec/ext/realtime#tolerate-notification-ordering-differences`
- `litespec/ext/realtime#use-server-sent-events-for-notifications`
- `litespec/ext/realtime#use-signalr-for-interactive-messaging`
- `litespec/ext/report#apply-item-read-authorization`
- `litespec/ext/report#audit-export-reads`
- `litespec/ext/report#avoid-speculative-reporting-systems`
- `litespec/ext/report#declare-export-paging`
- `litespec/ext/report#define-export-encoding-and-columns`
- `litespec/ext/report#define-report-limits`
- `litespec/ext/report#escape-formula-leading-export-values`
- `litespec/ext/report#keep-raw-sql-in-infrastructure`
- `litespec/ext/report#keep-report-definitions-in-application`
- `litespec/ext/report#keep-report-providers-in-infrastructure`
- `litespec/ext/report#parameterize-report-sql`
- `litespec/ext/report#protect-export-output`
- `litespec/ext/report#record-reporting-need`
- `litespec/ext/report#review-report-plans`
- `litespec/ext/report#run-budget-exceeding-exports-in-worker`
- `litespec/ext/report#scope-export-output-to-the-tenant`
- `litespec/ext/report#separate-worker-orchestration`
- `litespec/ext/report#support-report-cancellation`
- `litespec/ext/site#avoid-client-scripts-without-a-named-interactive-need`
- `litespec/ext/site#declare-each-static-site-in-the-project-record`
- `litespec/ext/site#default-to-a-light-scheme-with-a-reader-chosen-dark-scheme`
- `litespec/ext/site#generate-a-sitemap-covering-every-page`
- `litespec/ext/site#generate-the-site-with-astro`
- `litespec/ext/site#give-every-page-one-main-heading-and-landmark-elements`
- `litespec/ext/site#keep-each-repeated-fact-in-one-data-source`
- `litespec/ext/site#list-every-page-for-language-models`
- `litespec/ext/site#load-every-script-from-the-site-origin`
- `litespec/ext/site#load-nothing-from-a-third-party-origin`
- `litespec/ext/site#mark-pages-with-json-ld-structured-data`
- `litespec/ext/site#mark-unfinished-facts-with-visible-placeholders`
- `litespec/ext/site#name-every-page-with-a-title-and-a-description`
- `litespec/ext/site#point-crawler-rules-at-the-sitemap`
- `litespec/ext/site#point-every-page-at-its-absolute-canonical-address`
- `litespec/ext/site#publish-a-markdown-copy-beside-every-page`
- `litespec/ext/site#publish-full-page-text-for-language-models`
- `litespec/ext/site#read-prices-and-claims-from-brief-and-business-requirements`
- `litespec/ext/site#read-site-prices-and-claims-from-consumer-records`
- `litespec/ext/site#reference-language-alternates-from-every-translated-page`
- `litespec/ext/site#reject-a-release-build-carrying-a-placeholder`
- `litespec/ext/site#render-components-on-the-server-with-astro-or-svelte`
- `litespec/ext/site#render-every-language-from-one-page-structure`
- `litespec/ext/site#render-every-page-to-static-files`
- `litespec/ext/site#state-allowed-sources-in-a-content-security-policy`
- `litespec/ext/site#use-tailwind-for-site-styles`
- `litespec/ext/stage#end-transcription-at-the-named-decision`
- `litespec/ext/stage#hold-transcribed-records-in-draft`
- `litespec/ext/stage#record-rested-on-draft-intent`
- `litespec/ext/stage#resolve-rested-on-draft-intent-at-promotion`
- `litespec/ext/tenancy#review-delegated-cross-tenant-grants-through-the-security-queue`
- `litespec/ext/workflow-engine#declare-the-engine-carrier`
- `litespec/ext/workflow-engine#keep-engine-retry-configuration-in-implementation`
- `litespec/ext/workflow-engine#map-each-engine-step-to-one-use-case`
- `litespec/ext/workflow-engine#name-engine-steps-after-use-cases`
- `litespec/ext/workflow-engine#reject-unmapped-engine-steps`
- `litespec/ext/workflow-engine#state-each-step-compensation`
- `litespec/frontend/blazor/browser#bound-what-is-stored`
- `litespec/frontend/blazor/browser#keep-a-stable-serialization-contract`
- `litespec/frontend/blazor/browser#own-storage-in-infrastructure`
- `litespec/frontend/blazor/browser#provide-a-migration-for-every-changed-shape`
- `litespec/frontend/blazor/browser#provide-export-and-import`
- `litespec/frontend/blazor/browser#record-the-classification`
- `litespec/frontend/blazor/browser#select-the-storage-mechanism-per-shape`
- `litespec/frontend/blazor/browser#treat-reads-as-fallible`
- `litespec/frontend/blazor/browser#version-and-scope-every-storage-key`
- `litespec/frontend/blazor/components#apply-one-styling-system`
- `litespec/frontend/blazor/components#declare-every-parameter-type`
- `litespec/frontend/blazor/components#keep-accessibility-in-the-component`
- `litespec/frontend/blazor/components#keep-components-presentational`
- `litespec/frontend/blazor/components#name-for-the-boundary-role`
- `litespec/frontend/blazor/components#own-the-layer-contract`
- `litespec/frontend/blazor/components#place-one-component-per-file`
- `litespec/frontend/blazor/components#raise-events-rather-than-mutating`
- `litespec/frontend/blazor/components#resolve-browser-behavior-through-an-interface`
- `litespec/frontend/blazor/data#classify-state`
- `litespec/frontend/blazor/data#keep-derived-values-single-sourced`
- `litespec/frontend/blazor/data#keep-forms-typed`
- `litespec/frontend/blazor/data#load-persisted-state-once`
- `litespec/frontend/blazor/data#make-refusals-explicit`
- `litespec/frontend/blazor/data#prefer-explicit-refresh`
- `litespec/frontend/blazor/data#route-use-cases-through-application`
- `litespec/frontend/blazor/data#validate-at-the-boundary`
- `litespec/frontend/blazor/rendering#declare-routes-on-pages`
- `litespec/frontend/blazor/rendering#give-every-route-explicit-states`
- `litespec/frontend/blazor/rendering#keep-navigation-state-in-the-url`
- `litespec/frontend/blazor/rendering#keep-the-acquisition-surface-static`
- `litespec/frontend/blazor/rendering#name-routes-for-the-reader`
- `litespec/frontend/blazor/rendering#operate-offline-after-first-load`
- `litespec/frontend/blazor/rendering#render-on-the-client-only`
- `litespec/frontend/blazor/stack#keep-blazor-outside-the-ui-contract`
- `litespec/frontend/blazor/stack#publish-static-webassembly-output`
- `litespec/frontend/blazor/stack#record-a-first-load-budget`
- `litespec/frontend/blazor/stack#verify-with-the-net-toolchain`
- `litespec/frontend/blazor/structure#isolate-module-internals`
- `litespec/frontend/blazor/structure#keep-domain-free-of-browser-concerns`
- `litespec/frontend/blazor/structure#keep-imports-directional`
- `litespec/frontend/blazor/structure#keep-static-content-out-of-the-assembly`
- `litespec/frontend/blazor/structure#organize-features-by-module-and-use-case`
- `litespec/frontend/blazor/structure#place-interop-adapters-together`
- `litespec/frontend/blazor/structure#use-the-client-solution-tree`
- `litespec/frontend/blazor/testing#enforce-the-first-load-budget`
- `litespec/frontend/blazor/testing#keep-browser-capability-tests-honest`
- `litespec/frontend/blazor/testing#keep-end-to-end-tests-few`
- `litespec/frontend/blazor/testing#prove-each-scenario-with-a-test`
- `litespec/frontend/blazor/testing#replace-interop-in-component-tests`
- `litespec/frontend/blazor/testing#test-the-core-without-a-browser`
- `litespec/frontend/blazor/testing#use-the-four-client-test-projects`
- `litespec/frontend/blazor/testing#verify-real-browser-behavior-end-to-end`
- `litespec/frontend/mobile/data#classify-state`
- `litespec/frontend/mobile/data#route-use-cases-through-application`
- `litespec/frontend/mobile/data#update-the-store-from-command-results`
- `litespec/frontend/mobile/structure#keep-imports-directional`
- `litespec/frontend/testing#query-by-accessible-behavior`
- `litespec/frontend/web/components#compose-class-names-in-the-shared-package`
- `litespec/frontend/web/components#give-card-and-section-titles-heading-semantics`
- `litespec/frontend/web/components#keep-primitives-and-composites-in-one-shared-package`
- `litespec/frontend/web/components#meet-accessibility-requirements`
- `litespec/frontend/web/components#place-a-drawing-no-composite-makes-in-a-visual-file`
- `litespec/frontend/web/components#protect-rich-content-boundaries`
- `litespec/frontend/web/components#use-no-raw-element-in-page-code`
- `litespec/frontend/web/data#assign-state-to-the-narrowest-owner`
- `litespec/frontend/web/data#build-a-form-on-the-shared-form-library`
- `litespec/frontend/web/data#generate-the-client-from-the-published-contract`
- `litespec/frontend/web/data#keep-the-client-boundary-in-the-frame`
- `litespec/frontend/web/data#localize-copy-through-locale-dictionaries`
- `litespec/frontend/web/data#map-every-failure-to-one-problem-type`
- `litespec/frontend/web/data#place-a-refusal-beside-what-was-refused`
- `litespec/frontend/web/data#regenerate-the-client-rather-than-editing-it`
- `litespec/frontend/web/data#update-the-cache-a-command-changed`
- `litespec/frontend/web/data#validate-a-form-with-the-generated-schema`
- `litespec/frontend/web/patterns#implement-a-chosen-pattern-once`
- `litespec/frontend/web/patterns#keep-a-visual-registry`
- `litespec/frontend/web/react/components#keep-component-boundaries-typed`
- `litespec/frontend/web/react/components#write-components-as-functions`
- `litespec/frontend/web/react/stack#build-a-device-client-as-one-static-page`
- `litespec/frontend/web/react/stack#select-a-rendering-mode-by-audience`
- `litespec/frontend/web/rendering#build-the-server-query-cache-per-request`
- `litespec/frontend/web/rendering#keep-authenticated-caching-explicit`
- `litespec/frontend/web/rendering#keep-proxy-behavior-at-the-edge`
- `litespec/frontend/web/rendering#keep-search-parameters-validated-by-a-schema`
- `litespec/frontend/web/rendering#load-a-route-on-intent`
- `litespec/frontend/web/rendering#load-route-data-in-the-loader`
- `litespec/frontend/web/rendering#read-route-data-with-a-suspense-query`
- `litespec/frontend/web/rendering#split-one-chunk-per-route-and-per-language`
- `litespec/frontend/web/rendering#use-a-pathless-layout-route-for-a-shell`
- `litespec/frontend/web/structure#keep-a-route-file-thin`
- `litespec/frontend/web/structure#keep-imports-directional`
- `litespec/frontend/web/structure#keep-tests-near-their-ownership-boundary`
- `litespec/frontend/web/structure#use-explicit-public-entry-points-for-workspace-packages`
- `litespec/frontend/web/svelte/components#keep-component-boundaries-typed`
- `litespec/frontend/web/svelte/stack#build-a-device-client-as-one-static-page`
- `litespec/frontend/web/svelte/stack#select-a-rendering-mode-by-audience`
- `litespec/frontend/web/testing#assert-each-declared-refusal-by-its-code`
- `litespec/frontend/web/testing#gate-changed-lines-with-mutation-testing`
- `litespec/frontend/web/testing#keep-mocks-at-owned-boundaries`
- `litespec/frontend/web/testing#match-test-level-to-risk`
- `litespec/frontend/web/testing#prove-the-module-mirror-in-a-structure-test`
- `litespec/frontend/web/testing#query-by-accessible-behavior`
- `litespec/frontend/web/testing#run-browser-checks-through-the-playwright-cli`
- `litespec/frontend/web/testing#seed-property-tests-from-example-tables`
- `litespec/frontend/web/testing#use-network-mocks-for-component-tests`
- `litespec/frontend/web/ui#check-every-route-in-a-browser`
- `litespec/frontend/web/ui#compose-each-route-from-one-floorplan`
- `litespec/frontend/web/ui#derive-each-page-type-from-a-named-reference`
- `litespec/frontend/web/ui#hold-the-declared-base-color`
- `litespec/frontend/web/ui#keep-layout-inside-floorplans`
- `litespec/frontend/web/ui#keep-tokens-in-one-stylesheet`
- `litespec/frontend/web/ui#pin-the-baseline-in-the-shared-package`
- `litespec/frontend/web/ui#prove-every-result-a-route-calls`
- `litespec/frontend/web/ui#prove-ui-behavior-and-appearance`
- `litespec/frontend/web/ui#refuse-token-violations-with-stylelint`
- `litespec/frontend/web/ui#select-a-tone-from-the-closed-set`
- `litespec/quality/ci#apply-the-documented-defaults`
- `litespec/quality/ci#approve-breaking-changes-by-the-highest-record-owner`
- `litespec/quality/ci#enforce-the-supply-chain-gate`
- `litespec/quality/ci#keep-a-canonical-job-graph`
- `litespec/quality/ci#map-record-areas-to-owners`
- `litespec/quality/ci#promote-verified-artifacts`
- `litespec/quality/ci#protect-the-default-branch`
- `litespec/quality/ci#publish-a-book-preview-for-every-change`
- `litespec/quality/ci#publish-the-intent-diff-on-every-pull-request`
- `litespec/quality/ci#record-every-branch-protection-bypass`
- `litespec/quality/ci#require-zero-surviving-mutants-on-changed-lines`
- `litespec/quality/ci#review-schema-artifacts`
- `litespec/quality/ci#show-intent-counts-in-the-job-summary`
- `litespec/quality/operations#attach-dashboard-links-to-production-objectives`
- `litespec/quality/operations#cover-the-baseline-alert-set`
- `litespec/quality/operations#define-actionable-baseline-alerts`
- `litespec/quality/operations#define-backup-and-restore-behavior`
- `litespec/quality/operations#exercise-a-restore-before-the-first-production-data`
- `litespec/quality/operations#exercise-every-runbook-before-release`
- `litespec/quality/operations#keep-deployment-descriptors-together`
- `litespec/quality/operations#keep-each-alert-threshold-to-its-requirements-measure`
- `litespec/quality/operations#keep-rollback-executable`
- `litespec/quality/operations#record-each-drill-run-as-a-check-result`
- `litespec/quality/operations#report-liveness-from-every-recurring-job`
- `litespec/quality/operations#route-each-severity-to-a-declared-destination`
- `litespec/quality/operations#state-availability-objectives-as-openslo-files`
- `litespec/quality/operations#use-a-repeatable-deployment`
- `litespec/quality/operations#use-stable-service-names`
- `litespec/quality/security#route-tier-1-access-and-data-changes-through-the-security-reviewer`
- `litespec/workspace/dependencies#accept-every-shipped-package-license-explicitly`
- `litespec/workspace/dependencies#match-every-shipped-package-to-its-pin`
- `litespec/workspace/structure#keep-scripts-at-the-root`

Renamed (2):

- `litespec/core/model#connect-every-use-case-to-intent` to `litespec/core/model#connect-every-behavior-record-to-intent`
- `litespec/core/system#use-this-consumer-documentation-layout` to `litespec/core/system#use-the-docs-layout-on-the-model-page`

Extensions added (2):

- `delivery`
- `layer-projects`

Extensions removed (8):

- `containers`
- `pipeline`
- `privacy`
- `queues`
- `realtime`
- `report`
- `site`
- `workflow-engine`

<!-- /generated:provision-diff -->

## v3.0.0

LiteSpec 3.0.0 is a top-down specification standard for one bounded-context business application, written by agents and judged by machines, so people review only what is theirs to decide. A consumer installs this release as the `LiteSpec.Cli` local .NET tool at the release version and records it in `reviewedLiteSpecVersion`. The release takes effect as the `v3.0.0` tag.

### Layers

- Four layers: Intent (why and what we promise; product people review it), Behavior (how the system behaves; developers review it), Implementation (code) and Proof (tests, checks, computed statuses and the book).
- Each layer is written from the one above. Nothing above Implementation is computed from code; code and tests point up. Facts from the world enter Intent as research or constraints, and what a lower layer needs travels up as a question with a decider.
- The translation rules Specify, Implement and Verify state what each boundary receives, must add, may not decide, and checks.
- Consumer docs sit in one folder per layer: `docs/intent`, `docs/behavior`, `docs/implementation`, `docs/proof` and `docs/governance`.

### Records

- Each record page is a YAML record file holding one mapping with its entries in `records`; an optional explanation file beside it holds Markdown under H2 sections.
- A module page is `module.yaml` in its module folder and an aggregate page is `aggregate.yaml` in its aggregate folder; the glossary is `docs/glossary.yaml`.
- Anything a check reads or a reviewer approves is a record field; the explanation file only helps a reader understand. Product, constraint, rule set, actor, role and external system hold `summary`; goal holds `whyItMatters`; problem holds `situation`; feature holds `offering`; decision holds `consequences`; topic holds `summary`, `position` and `refusals`; journey holds `betweenSteps`.
- Use cases hold `purpose`, `whatHappens` and `exposure`; reactions, jobs, notifications and setting sets hold `purpose` and `whatHappens`; screens hold `summary`; integration events hold `summary` and `delivery`; runbooks hold `impact`, `prerequisites`, `procedure`, `verification`, `recovery` and `escalation`; exceptions hold `exit` and `consequences`; research sources carry a `key`.
- Prose cites a record by its identifier, such as `[the refund rule](rule/refund.within-window)`; research cites a source as `[text][key]`.
- A Markdown page that holds no record is a document with an optional frontmatter block holding only its page style and common fields.
- Journeys are product sentences with step ids, `finishedWhen` and a per-step `failure`; use cases point up with `serves`.
- Requirements state exceptions with `except` and a `fallback`, and carry `risk` and `setBy`.
- Use cases are commands or queries with `access` (`grant` and `tenant`; `auth` sits on the entry point), `changes`, `reads`, `consistency`, `effects` (`runs`, `sends`, `emits`, `calls`), `idempotency`, `audit`, typed query output in `include` groups, freshness and paging. Generic refusals are derived.
- Record types include reaction, job, notification, setting and integration event. Aggregates have `entity`, `saga` and `store` kinds, and data classes with erasure positions. A retention schedule page holds retention rows.
- Reactions and jobs declare edges in `effects` with the same verb grammar as use cases; a reaction may omit `timing`, which reads as `async`, and a top-level verb beside `effects` is refused.
- An idempotency `key` templates `{field}` placeholders over the record's `input` fields, and `scope` is `tenant`, `account`, `login` or `global`; reaction and job placeholders name triggering event or run window fields and are not checked.
- Reaction and job `onFailure` is a structured policy: `mode` is `retry`, `skip-and-log` or `discard`; a `retry` policy holds `maxAttempts`, `initialDelay`, `maxDelay` and `backoff`; `then` is `dead-letter`, with `deadLetter`, `surfacesIn` and `runbook`, with ISO 8601 durations.
- Approval is data: `approvedBy`, `approvedOn` and a semantic `approvedHash`, written by `litespec model approve`.

### Review and checks

- Product people read journey chapters and ballots; developers review Behavior diffs; a named security reviewer sees tier 1 access and data changes. Tier 3 questions auto-approve after a veto window.
- Every check has a level: G (record graph, blocking), S (stack reader, blocking where qualified) and A (advisory).
- Every edge between use cases, reactions, jobs, notifications, integration events and external systems is declared and checked. A calls edge counts only through a port anchored to an external-system record.
- A refusal proof confirms from the asserted code, a client code `refusals.aliases` translates, or the HTTP status `refusals.statuses` maps to the code.
- An integration fact that drives a use case or rule confirms its scenario or rule claim from inside the host.
- An `effect-undeclared` finding names a one-hop helper as `via 'Type.Method'`.
- A term's `labels` sit outside the approval hash, so adding a language reopens no approval.
- A project declares its use-case verb vocabulary in `vocabulary`: `verbs`, `phrasal` verbs counted as one, and `retired` synonyms with their replacement, checked by `use-case-verb-unknown`.
- `effect-timing-invalid` (level S) reports a command whose `sends` or `calls` effect runs inline; consequences run from an event handler or a job after the commit.
- `event-tense-invalid` accepts a past tense followed by a prepositional complement and a mark method naming its state, and `term-clash` skips a hyphenated pair opening with a function word.
- `state-unreached` (level G) reports every state no transition enters. An aggregate writes its creation as a transition from `-` in its `transitions` field, so its first state is reached too.
- The approval hash covers every written record field except the identity, workflow and approval fields the guide lists, and compares numbers by value, so `50.00` and `50` hash alike. For research, decision and topic pages it also covers the explanation file.
- `prose-missing` reports a significant use case with no `purpose` field and a significant command with no `whatHappens` field.
- `explanation-orphaned`, `explanation-missing`, `format-drift`, `source-link-bare`, `source-key-unknown` and `source-unused` (level A) report an orphaned explanation, a missing article explanation, a record outside canonical form, and a research source linked directly, cited by an unknown key, or never cited.
- `record-invalid` reports a record file that does not parse, with the parser message and line.
- `reader-missing` (level S) also reports a .NET file that cannot be read or parsed, a declared stack root that resolves to no folder, a `server` project with no backend reader, and a configured bill of materials that cannot be read, is not SPDX or CycloneDX, or yields no packages.
- A test proves a scenario across machines: the proof ledger hashes each test file by its path relative to the project root and its text with normalized line endings.

### Application Layer

- A command handler loads or creates one aggregate, calls one domain method, stages it and returns; validation, authorization, idempotency, audit, the timestamp, holds, the commit and fault classification are pipeline stages, and a change to another aggregate is a consequence. A record declaring `consistency: atomic` is the one exception.
- Each command implements one use case with one success path; a find-or-create flow is two use cases the owning boundary chooses between, and a lost race ends with the use case's conflict refusal at commit.
- Uniqueness is enforced by the store: a unique index, an identity derived from the owner, aggregate state for a once-only rule, or a key the aggregate declares and persistence claims at commit. Each constraint maps by name to its conflict refusal, and no handler reserves or checks a key.
- A refusal code built at run time from a key, such as the conflict for a lost uniqueness key, declares its template in the project file `refusals.composed`, and `refusal-unimplemented` reads the code as raised where its key is a literal in the code.
- Every aggregate carries a version the store compares at commit.
- A message whose target must be the caller carries no target or declares a self grant the guard enforces.
- Audit targets and reasons the message carries are declared beside it; the handler adds only values it learns while running.
- Messages, provider calls and changes to other aggregates run in event handlers after the commit; the outbox delivers each event to each handler separately.
- Query handlers take no repository and never write. Work over many records is a job issuing one command per record, each in its own unit of work.
- Result parts are named `{UseCase}QueryResult{Part}` or `{UseCase}CommandResult{Part}`, event handlers are `{Action}On{Fact}Handler` in an `On{Fact}` folder of the subscriber's aggregate, and repository variables are named after their interface.

### Tools

- `litespec model diff` has `--intent` and `--behavior` views with a security queue, and `litespec book` renders journey chapters and a ballots page.
- `litespec new` scaffolds a record file with its explanation file for an article type, `litespec rename` rewrites an id in record files, explanation files and documents, and `litespec model approve` records approval in the record file.
- `litespec new result` and `litespec new scenario` append one entry to a use-case record file in house order: successes, refusals, then scenarios.
- `litespec model format` rewrites every record file and the glossary file into canonical form; `--check` writes nothing, lists each file that would change, and exits 1 when any would. It exits 2 when a file does not parse.
- `litespec append` adds an entry to a record file; `litespec init` writes `docs/glossary.yaml`.
- Consumer templates ship as `<type>.yaml` record files, with `<type>.md` explanation files for article types and `<type>.md` documents for document styles.
- `litespec model check --staged` reports only staged records, their direct links, and the records staged code implements.
- `litespec model approve --dry-run` prints which records would be stamped and which would be reopened, without writing.
- The `litespec-maintain` tool checks the standard's own pages, schemas, manifest, and provision index from `apps/maintain/` with `validate` and `provisions`; the `litespec` tool serves consumers only.
- Extensions added: privacy, devices, automation, workflow-engine, pipeline, queues and ai. LS2002 is retired.
- `litespec model check` prints each finding once, the blocking ones first, then a count per finding code and level, and ends with the number of findings, blocking findings and known findings. `--level` limits the findings and counts to the named levels, such as `--level G,S`.
- `litespec model check --since` and `--staged` leave out files under `.litespec/model/`, which the tool writes itself.
- `litespec model approve --all --dry-run` lists exactly the records `litespec model approve --all` stamps.
- Every command reports an unexpected failure as one line and exit code 1; with `--format json` the line is a JSON object with an `error` field. A repeated option, an empty value, and an unknown option given with `--help` are usage errors.
- The book links only `http`, `https`, `mailto`, in-page fragments, relative paths, record identifiers and the configured editor scheme, and renders any other link target as text. `litespec book` exits with code 2 when the carried release is missing.
- A project that opts out of the analyzers with `LiteSpecLayer=None` gets no diagnostics and no generated code from the analyzer package.
- The navigation and page-frame patterns draw their wireframes on the Claimwick cast. Their option ids follow the option names: `cost-centre-sections-as-tabs-on-the-cost-centre-page`, `no-switcher-back-to-the-cost-centre-list`, `the-count-the-cost-centres-the-exceptions`, `per-cost-centre-cards-with-a-rate`, `payouts-as-a-timeline`, `split-payouts-left-incidents-right`, `month-grid-with-trips-marked`, `week-lanes-per-cost-centre` and `receipt-scanner-is-offline`.
- Provisions cover file uploads and the `429` status on the API. The shared frontend data rules live on the frontend data page for every stack, and the `jobs` extension runs scheduled jobs in a Worker. FsCheck is pinned for property-based Domain tests.
- Record files use a strict YAML subset in canonical key order with two-space indentation; `litespec model format` owns the layout.
- The YAML block at the top of a document is called frontmatter throughout the standard.

### Record Hierarchy

- Every record has exactly one parent: by identifier containment, by one required written up-link, or, for a type with no record above it, its layer list under the product. A record whose required parent is missing is an error at level G, reported even when the record is a draft. Every inverse link is computed, never written.
- A feature names at least one problem in `solves`; its parent is the first entry. Every non-refused feature names at least one goal in `advances`. A refused feature names `refusedBecause` and the problem it declines in `solves`, and carries no `advances`.
- Every journey names its goal record in a required single link `serves`, which is its parent. A use case, reaction, job or screen serves journey steps; a journey serves one goal, and a use case never serves a goal directly.
- Every requirement names its parent: a carrying feature, a constraint or research in `basedOn`, or a decision naming it in `decides`, in that precedence.
- Written result and scenario identifiers use the `result/<use-case>.<name>` and `scenario/<use-case>.<name>` form, and derived generic results take the same form. A written result no scenario shows is reported: level G for a success result, level A for a refusal, on large projects.
- Structural parents are level G for all records; other required links are level A for tier 3 records and level G for tier 1 records.
- Field names follow one grammar: a classifier is `kind`; a link is a present-tense verb, plural when it holds a list; a deadline is `<verb>By`, a recorded date `<verb>On`; a reason is `reason` or `<verb>Because`. Feature `lifecycle`, goal and requirement `dueBy`, feature `plannedFor`, decision `approvedOn`, and constraint `authority` and `kind` follow it, checked by `litespec-maintain validate`. Glossary terms carry `layer` and `aliases`.
- Use cases list the settings they read in `reads`; a setting's readers are computed, never written. The Links table carries a "reads as" phrase in both directions for every link, and the book takes its connection labels from it. A follows edge marks export beside implements in the built model.
- Research states its `conclusion`, and LiteSpec keeps its own research and decision records under `docs/intent/`.
- `litespec book` is one offline shell with sharded data, generated from the model, with the outline from the parent table and the labels from the Links table and the glossary.
- Approval batches a journey with the goal it serves, keeps each entry a page stamp did not hold at the page's former status, refuses a decision naming no chosen option, and keeps a transcribed record serving a draft journey in draft. Screens are Behavior, and reaction and job scenarios carry their own stamp.
