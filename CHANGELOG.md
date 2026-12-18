# Changelog

All notable changes to LiteSpec are documented in this file. Pre-7.0.0 release history is preserved in git history.

## [7.0.0] - Unreleased

### Closed-World Agentic Factory Baseline

- Established the closed-world agentic software factory doctrine and the 8-slot hand-written code taxonomy (4 explicit partial hooks plus 4 pure hand-written slots) in `docs/core/principles.md` and `docs/intent/decisions/0001-v7-closed-world-agentic-factory/`.
- Slimmed LiteSpec's own `AGENTS.md` to under 120 lines and removed redundant multi-harness stubs while retaining `.claude/settings.json` and `.gemini/settings.json` for Fuse session isolation.
- Consolidated core, quality, dotnet, svelte, and extension standards, retired `plans`, `compat`, `check-in`, and venue/ticketing UI Registry items, removed `LightBDD.XUnit3`, `NSubstitute`, and `jsqr` from the manifest, promoted 49 drift-causing provisions to `required`, and aligned `Checked by:` lines with Error-level analyzers.
- Trimmed `project.yaml` to `schemaVersion: 2` with convention-derived `SyncTarget`s, two closed persistence bindings (`postgresql`+`marten`, `sqlite`+`efcore`), XML doc marks only, and locked layers outside `shape: records-only`.
- Updated sync renderers to emit non-partial `sealed` `*.generated.cs`, `*.generated.ts`, and `*.generated.svelte` outputs inside `Generated/`, per-slice LiteBus 8.3.0 `IMessageContextLoader`s, opt-in `customHandler: true` handler hooks, `ValidateCrossFieldRules` validator hooks, and blocking `sync-suppressed` and `generated-partial-unauthorized` findings.
- Closed solution `.csproj`, `Hosts/`, module root, `Domain/`, `Ports/`, frontend `src/lib/`, and explicit-plane test-project whitelists; tightened waiver scoping and made full `litespec verify` the default.
- Hardened Roslyn analyzers (`LS1014`, `LS1023`, `LS2061`, `LS5003`, `LS5015`, `LS5017`), promoted `LS1011` and `LS3005`-`LS3008` to Error, added `LS1028`, `LS2078`, and `LS3010`, deleted `LS5006` and `LS5013`, and added ESLint `closed-lib-folders`, `no-vague-names`, and `component-size-budget` rules.
- Collapsed the CLI from 22 to 8 user commands (`init`, `record`, `sync`, `check`, `verify`, `ui`, `book`, `serve` plus `hook`), collapsed MCP from 8 to 4 tools (`litespec_task_packet`, `litespec_check`, `litespec_impact`, `litespec_verify_slice`), unified consumer `AGENTS.md` into one under-60-line generated block with `.agents/rules/` only, and aligned bootstrap templates and maintainer parity checks.
