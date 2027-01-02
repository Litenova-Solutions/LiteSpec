# Sync Derived Artifacts (`litespec sync`)

`litespec sync` formats `.litespec/` YAML records, generates deterministic C# and frontend contract tables, refreshes `AGENTS.md`, `.agents/rules/`, `.agents/skills/`, and Claude hooks, and optionally scaffolds a new vertical slice.

## Usage

```bash
litespec sync [--root <consumer>] [--check] [--kind <kind>] [--module <module>] [--clients] [--scaffold <record-id>]
```

## Options

| Option | Meaning |
|:---|:---|
| `--check` | Writes nothing; lists every file that would change and exits with code 1 on drift. |
| `--kind <kind>` | Runs only one sync slice (`format`, `model-bridge`, `agent`, `refusal-codes`, `permissions`, `typed-ids`). |
| `--module <module>` | Scopes sync to a single module. |
| `--clients` | Refreshes frontend generated contract slices and client hooks from the OpenAPI specification. |
| `--scaffold <id>` | Scaffolds starter C# or Svelte files for a declared aggregate, use case, reaction, or screen. |
| `--root <consumer>` | Target consumer repository root. Defaults to the current working directory. |

## What Sync Generates

- **YAML Formatting (`--kind format`):** Wraps prose cleanly at 88 columns using folded block scalars (`>-`) with idempotent round-trips.
- **Deterministic Backend Constants:** Refusal code tables, permission constants, and `readonly record struct` typed aggregate IDs. Imperative handlers, repositories, and endpoints remain hand-written.
- **Agent Context (`--kind agent`):** Updates the `<!-- generated:litespec -->` region in `AGENTS.md`, writes compact `<40`-line rule files under `.agents/rules/` from the compiled `RuleCatalog`, copies the design skills into `.agents/skills/`, and ensures `.claude/settings.json` hooks are registered.

## Exit Codes

- `0`: Sync succeeded, or `--check` found zero drift.
- `1`: Drift detected under `--check` or a managed file could not be read or written.
- `2`: Usage error or unreadable project configuration.
