# Layers and Records

LiteSpec organizes a software repository into four layers under `.litespec/` and verifies every cross-layer link statically with `litespec check`.

## The Four Layers

| Layer | Folder | Purpose | Verified By |
|:---|:---|:---|:---|
| Intent | `.litespec/intent/` | Product goals, problems, features, requirements, actors, roles, flows, and decisions | `litespec check` |
| Behavior | `.litespec/behavior/` | Modules, aggregates, use cases, results, scenarios, domain events, permissions, and screens | `litespec check` |
| Implementation | `apps/`, `packages/` | .NET 11 modules, hosts, LitePersist maps, Minimal API endpoints, and Svelte frontends | `LiteSpec.Analyzers` and `litespec check` |
| Proof | `*.Verification/`, Playwright suites | LiteVerify domain, property, Z3 theorem, PostgreSQL 18, HTTP, and UI proofs | `litespec verify` and `litespec check` |

A project claims which layers it enforces in `.litespec/project.yaml`. Claiming `behavior` requires `intent`; claiming `implementation` or `proof` requires `behavior` (`claim-incomplete`).

## Canonical Record Layout

Every record lives in a single YAML file under `.litespec/` formatted at 88 columns with folded block scalars (`>-`) via `litespec sync --kind format`.

- `.litespec/project.yaml`: Stack selection, paths, persistence settings, and pinned release version (`reviewedLiteSpecVersion`).
- `.litespec/product.yaml`: Product identity, summary, and brand voice used by agent rule files.
- `.litespec/glossary.yaml`: Canonical domain vocabulary enforced across record prose (`term-forbidden`).
- `.litespec/governance/waivers/`: Time-bounded waivers referencing specific finding codes or rules with explicit expiry dates (`waiver-expired`, `waiver-invalid`).
- `.litespec/governance/conventions/`: Optional project-specific Markdown conventions surfaced by `litespec record rules` and `litespec_task_packet`.

## Traceability Without Noise

Records link upward by canonical identifier (`feature/spending.expense-claims`, `use-case/spending.submit-expense-claim`, `scenario/submit-expense-claim.receipt-missing`). Every link target is validated against the closed record graph (`link-broken`, `id-duplicate`, `record-placement`).

Production code connects to Behavior records through deterministic names (aggregate roots, `*CommandHandler`, `*QueryHandler`, `*Endpoint`) and optional `<implements>` or `<proves>` marks where explicit disambiguation is needed (`mark-unknown`, `LS5011`).

## Disjoint Enforcement Model

Roslyn analyzers (`LSxxxx`) enforce every single-compilation C# architectural and style invariant inside `dotnet build`. The CLI checker (`litespec check`) enforces cross-file YAML schema validity, record-graph links, module folder placement, DI registration (`di-registration-missing`), OpenAPI parity, Svelte contracts, and proof freshness (`proof-stale`). Run `litespec explain <rule-id>` to inspect any rule from either engine.
