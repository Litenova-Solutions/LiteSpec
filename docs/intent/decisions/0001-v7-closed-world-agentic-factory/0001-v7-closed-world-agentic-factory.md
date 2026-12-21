# Establish the LiteSpec 7.0.0 Closed-World Agentic Factory Baseline

People who maintain LiteSpec and teams running AI coding agents on LiteSpec repositories need one unambiguous, mechanically checked contract with minimal context overhead. Earlier versions accumulated dialect knobs, gradual-adoption loopholes, competing test and persistence options, and 129 pre-v7 decisions that drifted across slices. This baseline decision establishes the LiteSpec 7.0.0 closed-world agentic software factory contract and starts the tracked decision log cleanly at 0001 while keeping earlier history in git.

## Context

LiteSpec operates as an agentic software factory where humans own business research, Intent records, product decisions, and factory standards while parallel AI agents produce Behavior, Implementation, and Proof artifacts. Whenever a standard offers two ways to express the same architectural role, leaves a folder root unchecked, or loads bloated instructions into agent context, parallel agents diverge across modules and route around checks.

Before releasing 7.0.0, LiteSpec consolidates its standards, schemas, sync generators, placement checkers, Roslyn analyzers, ESLint rules, CLI, MCP server, UI registry, and bootstrap templates into one closed-world contract with zero legacy compatibility shims.

## Options

LiteSpec compares 2 release postures for 7.0.0.

| Option | Strengths | Drawbacks |
|---|---|---|
| Closed-world 7.0.0 baseline reset | Removes dialect knobs, seals generated code outside 8 closed hand-written slots, closes all placement whitelists, shrinks CLI to 8 commands and MCP to 4 tools, and clears obsolete pre-7.0.0 records | Breaks pre-7.0.0 project configs, retired extensions, and legacy cutover codemods in one pre-release reset |
| Incremental deprecation with compatibility shims | Keeps pre-7.0.0 configs and codemods working during a migration window | Leaves dialect branches, silent-skip checks, and obsolete rationale in agent context |

Only the first option delivers a zero-dialect closed-world factory before 7.0.0 ships.

## Decision

LiteSpec 7.0.0 resets to a closed-world agentic software factory baseline:

1. **Closed-World Doctrine and Eight Hand-Written Slots:** Generated structural code is emitted as non-partial `sealed` `*.generated.cs`, `*.generated.ts`, and `*.generated.svelte` files. Hand-written code lives exclusively in 4 explicit partial hook slots (aggregate root `{Act}Body`, validator `ValidateCrossFieldRules`, opt-in `customHandler: true` handler `ExecuteAsync`, and module `{Module}Module.cs` `ConfigureCustomAdapters`) and 4 pure hand-written slots (domain entities/values/policies/rare domain services, complex read-model projections and SQL readers, external adapters/migrations/upcasters, and custom UI domain widgets/non-declarative tests).
2. **Closed Whitelists and Sealed Generation:** Every solution `.csproj`, host project, module root (only the optional `{Module}Module.cs` partial hook file, its `{Module}Module.generated.cs` partial file, and the project file; the former module-root `Generated/` folder clause is superseded by the Wave 10B architectural homes: module wiring in `Application/Startup/`, telemetry wiring in `Application/Telemetry/`, permissions in `Application/Security/`, refusal codes in `Application/Refusals/`, refusal fields in `WebApi/Refusals/`, outbox wiring and event decisions in `Infrastructure/Messaging/`, the persistence registry and store JSON configuration in `Infrastructure/Persistence/`, transitions in `Domain/{Aggregates}/States/`, and closed sets in `Domain/Values/` or `Domain/Rulebooks/`), aggregate subfolder (`Policies/` added; `Events/Models/` removed), `Application/` tree (`Contexts/` retired in favor of per-slice generated LiteBus 8.3.0 `IMessageContextLoader`), singular `Ports/` suffix table, frontend `src/lib/` folder set, and explicit-plane test project (`xunit.v3` + `AwesomeAssertions` + `FakeTimeProvider` + `LiteBus.Testing.*` + `Testcontainers.PostgreSql` / `WireMock.Net`) is enforced as a closed whitelist.
3. **Zero-Dialect Configuration and Strict Governance:** `project.yaml` moves to `schemaVersion: 2` with convention-derived `SyncTarget`s, two persistence bindings (`postgresql`+`marten` or `sqlite`+`efcore`), XML doc marks only, blocking `sync-suppressed` and `generated-partial-unauthorized`, scoped waivers with a 30-day gap cap, and full `litespec verify` by default.
4. **Symmetric Analyzer and ESLint Enforcement:** Required provisions match Error-level analyzers (`LS1011`, `LS3005`-`LS3008`), aggregate cohesion (`LS1028`) and outer-layer SRP (`LS2078`) budgets, production banned vague names (`LS3010`), hardened `LS1014`/`LS1023`/`LS2061`/`LS5003`/`LS5015`/`LS5017`, removed obsolete partial-event and partial-exception rules, and matching ESLint rules (`closed-lib-folders`, `no-vague-names`, `component-size-budget`).
5. **Minimal Agent Surface:** The CLI exposes 8 user commands (`init`, `record`, `sync`, `check`, `verify`, `ui`, `book`, `serve` plus internal `hook`), MCP exposes 4 tools (`litespec_task_packet`, `litespec_check`, `litespec_impact`, `litespec_verify_slice`), and `litespec sync` emits one under-60-line universal `AGENTS.md` block plus `.agents/rules/` only.
6. **Clean Baseline Reset:** All 129 pre-7.0.0 decision folders, 5 stale research records, retired extensions (`plans`, `compat`, `check-in`), consumer-specific ticketing widgets, legacy `Upgrade/`/`Fix/` codemods, and pre-7.0.0 changelog history are removed from the working tree while remaining in git history.
7. **Sealed Class Data Carriers:** Every generated data carrier renders as a `sealed class` with an explicit constructor that assigns every property, documented `{ get; init; }` properties, and per-parameter XML docs carried from authored `meaning:`, with no class primary constructor (`LS3005`). This shape covers domain events and their payload and row types, contract events, commands, queries, results and hoisted parts, `*Parsed` types, `*Context` types, transport DTOs, Marten read-model documents and nested rows, state payload helpers, external wire models, notifications, and rule-table rows. Typed identifiers (`readonly record struct {Root}Id`), read-model composite keys (`readonly record struct {ReadModel}Key`), aggregate state base and cases (`abstract record` and `sealed record`), and EF Core read-model documents with private setters and `ApplyUpdate(...)` remain the stated exceptions to the sealed class shape.
8. **Trace Marks on Every Generated File:** Every generated C# file carries at least one machine-readable trace mark: `<implements>{recordId}</implements>` with the facet for its kind (such as `#payload`, `#parsed`, `#contract`, `#state`, `#transitions`, `#data`, `#identifier`, `#closed-set`, `#key`, `#row`, `#model`, `#outcome`, `#wiring`, `#refusals`, or `#permissions`), `<follows>{provisionId}</follows>` for wiring and catalogs, or `<proves>{scenarioOrRuleId}</proves>` for examples. Every generated frontend file carries `@implements` or `@proves` (`/** @implements {recordId} */` in TypeScript and `<!-- @implements {recordId} -->` in Svelte). A generated file without a trace mark fails verification instead of passing silently.
9. **Flat and Generated-Only Exceptions Folder:** `Domain/{Aggregates}/Exceptions/` stays flat and holds only sealed generated `{Root}{Refusal}DomainException.generated.cs` files, with zero subfolders and zero hand-written `.cs` files. A hand-written file in that folder never suppresses the generated exception; the generated file is still emitted and `litespec check` blocks until the hand-written file is removed.
10. **Comment-Only File Ban:** A non-generated `.cs` file in a claimed layer that declares zero types (a comment-only husk file) reports Error `LS3011` and the `comment-only-file` finding in `litespec check`. `AssemblyInfo.cs`, `GlobalUsings.cs`, assembly-attribute-only files, and global-using-only files declare no type by design and stay out; generated files stay out of `LS3011`.

## Consequences

Every standard page, schema, manifest entry, sync renderer, placement checker, Roslyn analyzer, ESLint rule, CLI command, MCP tool, UI registry item, and bootstrap template conforms to one closed-world 7.0.0 contract checked by `litespec-maintain validate` and `litespec check`. Future architectural changes append numbered decisions after `0001-v7-closed-world-agentic-factory`.

## Evidence

`research/agent-delivery-empirical-evidence` shows that small scoped context, thin universal protocols, a 4-tool MCP surface, and independent verification outperform large multi-file instruction sets. `research/agent-testing-evidence` supports deterministic mechanical verification across explicit test planes. `research/intent-hierarchy-evidence` establishes strict parent links and requirement citations. `research/native-command-line-evidence` confirms Native AOT delivery for the consolidated CLI. `research/comparable-rationale-practice` and `research/established-traceability-practice` ground the tracked decision and research record layout.

## Revisit Conditions

This decision reopens if LiteSpec adds a second official backend or frontend stack, changes the eight-slot hand-written code taxonomy, or introduces a new top-level CLI command or MCP tool.
