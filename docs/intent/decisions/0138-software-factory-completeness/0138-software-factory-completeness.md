# Software Factory Completeness Across Generators, Layers and Proof

Every artifact the records determine is generated and drift-checked, every claimed layer carries placement and invariant checks, every executed stack and boundary carries proof of its act and ending, and generators, templates and analyzers share one contract, with D1 to D10 as the single spelling for the shapes they emit.

## Context

LiteSpec requires computed completion under `litespec/core/principles#compute-completion-from-code-and-tests`, one authored source for each fact under `litespec/core/principles#keep-one-authored-source`, and a green proof layer under `litespec/core/principles#guarantee-the-spec-with-a-green-proof-layer`. It states no rule requiring every artifact the records determine to stay generated, no rule applying placement and invariant checks to every claimed layer at equal depth, and no rule closing proof across persistence, transport, delivery and frontend client logic.

Generators, templates and analyzers therefore drift from each other across stack options, blocking checks scan raw text instead of resolved symbols, unclassified files resolve silently, and deterministic steps from bootstrap to release gate stay manual. The same shapes also carry conflicting spellings for endpoint discovery, operation naming, repository verbs, port names, typed identifiers, use-case paths, frontend folders, dictionary layout and persistence folders, so each consumer chooses between two answers. A shape changed in some places and not others leaves two answers to one question, against `litespec/core/designing#change-every-instance-of-a-shape-in-one-change`.

## Options

LiteSpec compared 3 options for making generation, layer enforcement and proof complete. The table sets each option against the same two points: what it gains and what it costs.

| Option | Gains | Costs |
|:---|:---|:---|
| Adopt the six factory provisions and lock D1 to D10 in this release | Every generated artifact, claimed layer and executed boundary gains one binding rule, generators templates and analyzers share one tested contract, and each unified shape has one spelling across tools and pages. | Adds six provisions and D1 to D10 lock-in across tools, templates and pages in one release. |
| Leave generation, layer enforcement and proof depth to consumer convention | No change to principles, designing standards or unified shapes. | Each consumer repeats the same prose, generated files drift from records unchecked, frontend and transport behavior stay unproven, and generators keep emitting shapes analyzers reject. |
| Adopt the six provisions without locking D1 to D10 | Pieces gain binding rules while endpoint, repository, identifier and folder spellings stay open for separate decisions. | Tools keep two spellings for one shape, checks must accept both, and no single contract settles which spelling generators and analyzers enforce. |

## Decision

Add three required standards to `docs/core/principles.md`, each with a Concept that explains it: `litespec/core/principles#generate-everything-the-records-determine`, `litespec/core/principles#enforce-every-claimed-layer-to-equal-depth`, and `litespec/core/principles#close-the-proof-loop-across-every-stack-and-boundary`. Together they require every record-determined artifact to stay generated and drift-checked, every claimed layer to carry mechanical placement and invariant checks, and every executed stack and boundary to prove its act and its persisted or rendered ending against record-derived oracles.

Add `litespec/core/designing#keep-generators-templates-and-analyzers-on-one-contract` (required), `litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes` (required), and `litespec/core/designing#automate-every-deterministic-step-from-init-to-release-gate` (advisory) to `docs/core/designing.md`, each with a Concept that explains it. Summarize all six provisions in `AGENTS.md` under Principles and Designing LiteSpec with their exact IDs, and sync `templates/skill/litespec/SKILL.md` and `templates/skill/litespec/references/commands.md` to the five serve tools and the 40,000-character cap in `ServeTools.cs`.

Lock D1 to D10 as the single spelling for the shapes generators, templates, checks and pages share:

1. D1 endpoint shape: `internal sealed class {UseCase}Endpoint : IEndpoint` with `public void Map(IEndpointRouteBuilder group)`, discovered automatically by Platform composition, with checks scanning both `IEndpoint` implementations and stray static endpoint classes under `WebApi/`.
2. D2 operation naming: PascalCase in .NET and OpenAPI, with `.WithName("{PascalUseCase}")` equal to the OpenAPI `operationId`, and camelCase only on generated TypeScript SDK function exports.
3. D3 repository verbs: provider-neutral `void Store({Root} root)` and `void Remove({Root} root)` on `I{Root}Repository` for Marten and EF Core alike, with EF Core staging through tracking state.
4. D4 port names: `I{Port}` such as `IReceiptPdf`, with no `Port` suffix required or stripped.
5. D5 typed identifiers: `{Root}Id` under `Domain/{Aggregates}/Identifiers/` implementing `ITypedId` and `IParsable<TId>`, with no duplicate under `Values/`.
6. D6 use-case paths: `Application/UseCases/{Aggregates|Module}/{UseCase}/`, `WebApi/{Aggregates|Module}/{UseCase}/`, `Mcp/{Aggregates|Module}/{UseCase}/`, and `Contracts/{Aggregates|Module}/{UseCase}/`.
7. D7 use-case parts: explicit `Inputs/`, `Outputs/`, `Requests/`, `Responses/` and `Definitions/` subfolders holding top-level `{Owner}{Part}.cs` files.
8. D8 frontend folders: shared product components under `src/lib/components/product/` and screen slices under `src/lib/screens/{screen}/` with unprefixed `commands.ts`, `queries.ts`, `view.ts`, `state.svelte.ts`, `prefetch.ts` and `{part}-cell.svelte`.
9. D9 dictionary layout: flat `src/lib/app/i18n/<locale>.ts` plus `reader-words.svelte.ts`, with an optional `<locale>/<area>.ts` split only past 200 keys.
10. D10 persistence folders: `Ports/` and `ReadModels/` at module top level, `Infrastructure/Persistence/ReadModelMappings/`, `{Module}DbContext.cs`, `Upgrades/`, `Infrastructure/Pipeline/`, no `Parts/`, and `{Root}Configuration.cs` for EF Core configurations.

## Consequences

Consumers generate every record-determined artifact through sync or compile-time generation and hand-write only behavior, queries, wire translation and host composition. Every claimed layer carries mechanical placement and invariant checks, and every executed backend or frontend boundary proves its act and ending against record oracles. Generators, templates and analyzers compile and pass together with meta-tests, unknown code shapes block instead of resolving silently, and deterministic steps run through one command.

Claimwick generates its EF Core configurations, read models and contract events from records and proves submit-expense through persistence and HTTP, while the library proves loan rules on the Domain plane and loan screens through browser checks, with neither product hand-writing a generated artifact or accepting an unclassified file.

## Revisit Conditions

This decision reopens when a claimed layer or stack boundary proves unable to carry mechanical checks at equal depth, resolved-symbol inspection proves unreliable for a blocking check, or a D1 to D10 shape blocks a consumer unlike the products the examples draw from.
