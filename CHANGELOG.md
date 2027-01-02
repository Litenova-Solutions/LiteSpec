# Changelog

All notable changes to LiteSpec are documented in this file.

## [7.0.0] - Unreleased

### Rule-as-Code Software Factory Baseline

- **Unified Rule-as-Code catalog:** Compile-time Roslyn analyzers (`LS1xxx`-`LS5xxx`), automated Roslyn `CodeFixProvider`s, and cross-repository CLI finding codes compile from one C# source into `RoslynRuleCatalog.generated.cs`, `LiteSpec.Analyzers.globalconfig`, `docs/reference/rules.json`, `docs/reference/rules.md`, and `docs/reference/pages.json`.
- **Single official .NET 11 backend stack:** Standardizes on PostgreSQL 18 or SQLite with LitePersist (`IDocumentMap<T>`, `ITableMap<T>`, `IReadSession`, `LitePersist.SourceGen`), LiteBus 8.4+ (`Commands`, `Queries`, `Events`, `Messaging`, `Outbox`, `Extensions.AspNetCore`), vertical-slice ASP.NET Core Minimal APIs, and co-located `*.Verification` suites powered by LiteVerify (unit, PCG64 property, Z3 theorem, PostgreSQL 18, and HTTP proofs).
- **Concept-first module architecture and `ModuleApi/` boundary:** Enforces concept-first Domain folders (`States/`, `Events/`, `Exceptions/`), cohesive internal `Application/<Aggregate>/<UseCase>/` slices, data-only `*.Contracts` (`*Operation`/`*OperationResult`, `LiteBus.Messaging.Abstractions` + `LiteBus.Events.Abstractions` only), vertical-slice `ModuleApi/<Aggregate>/<UseCase>/` adapters mediated via `IMessageMediator` (`LS2029`), thin orchestration handlers (`LS2100`), direct `IReadSession` query handlers (`LS2101`), module-root `Options/` contracts with `SectionName` (`LS2104`), co-located LitePersist maps and repositories (`LS2103`), and provider-agnostic Domain and Application layers (`LS2105`).
- **NativeAOT CLI, warm daemon, and five MCP tools:** Delivers nine consumer commands (`init`, `record`, `sync`, `check`, `explain`, `verify`, `serve`, `daemon`, `hook`), a file-watched resident workspace daemon (`litespec daemon`) for sub-150 ms warm checks, and five warm MCP tools (`litespec_task_packet`, `litespec_check`, `litespec_impact`, `litespec_verify_slice`, `litespec_explain_rule`).
- **Svelte 5 behavioral bridge with LiteUI delegation:** Keeps screen YAML records, OpenAPI clients, refusal and permission tables, navigation metadata, and `fe-reader` behavioral traceability in LiteSpec while delegating UI primitives, design tokens, static AST rules (`@liteui/analyzer`), and browser layout verification (`@liteui/verify`) to LiteUI (`@liteui/svelte`, `@liteui/app`).
- **Lean documentation and Rules Explorer:** Consolidates documentation into `docs/start/`, `docs/architecture/`, `docs/cli/`, `docs/reference/`, `docs/maintain/`, and `docs/packs/svelte/`, backed by the interactive Rules Explorer on `litespec.dev`.
