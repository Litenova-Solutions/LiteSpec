# LiteSpec Commands

This reference lists every command exposed by the `litespec` CLI and its five MCP tools. Below, `litespec` stands for the project's command form (`litespec` standalone or `dotnet litespec` local tool). The ten commands are `init`, `record`, `sync`, `check`, `explain`, `verify`, `ui`, `serve`, `daemon`, and `hook`.

## Initialize a Project

`litespec init --preset <dotnet-svelte|records> --size <small|large> [--install tool|standalone] [--root <path>] [--name <project>] [--bootstrap]` writes `.litespec/project.yaml` stamped with the carried release, configured for `postgresql` with `litepersist` on the `dotnet-svelte` preset. With `--install tool` it also writes `.config/dotnet-tools.json`. With `--bootstrap` it copies the runnable starter into the root and runs `litespec sync`.

```bash
litespec init --preset dotnet-svelte --size small --bootstrap --root ../consumer
litespec init --preset records --size small --root ../consumer --name shop
```

## Create and Rename Records

`litespec record new <type> <id> [--root <path>]` creates one schema-valid YAML record in its canonical folder and reserves its identifier. A use case takes `--kind command|query`.

`litespec record rename <old> <new> [--move] [--root <path>]` renames one record identifier across the repository and rewrites every citation atomically.

```bash
litespec record new use-case spending.submit-expense-claim --kind command --root ../consumer
litespec record rename use-case/spending.submit-expense use-case/spending.submit-expense-claim --root ../consumer
```

## Query Records and Edges

`litespec record query <record-id>` prints one record with its incoming and outgoing links. Pass `--search <text>` to search record text or `--list <type> [--module <module>]` to list records by kind.

`litespec record edges [--module <module>]` prints cross-module and external-system dependency edges derived from the records.

```bash
litespec record query use-case/spending.submit-expense-claim
litespec record query --search "receipt threshold"
litespec record query --list use-case --module spending
litespec record edges
```

## Inspect Governing Rules for a Path or Record

`litespec record rules <path | record-id | rule-id> [--all] [--full]` resolves the owning architecture guide (`docs/architecture/*.md`), design skill, project conventions, live waivers, and active compiled Roslyn and CLI rules. Pass `--since <ref>` to summarize governing guides across changed files.

```bash
litespec record rules apps/api/Modules/Spending/Claimwick.Spending/Application/ExpenseClaims/SubmitExpenseClaim/SubmitExpenseClaimCommandHandler.cs
```

## Explain Any Executable Rule

`litespec explain <rule-id> [--format json]` prints the compiled Rule-as-Code definition for any Roslyn analyzer diagnostic (such as `LS2104`) or CLI finding code (such as `di-registration-missing`) directly from memory. Pass `--list [--engine roslyn|cli]` to list all executable rules.

```bash
litespec explain LS2104
litespec explain di-registration-missing --format json
litespec explain --list --engine roslyn
```

## Ask the Warm Model Service over MCP

`litespec serve` keeps one file-watched project model warm in memory and answers five tools over stdio JSON-RPC (or one call via `litespec serve call <tool>`):

```bash
litespec serve --root ../consumer
```

The five tools are `litespec_task_packet(target, format?)`, `litespec_check(paths?, strict?)`, `litespec_impact(record_id, format?, diff?)`, `litespec_verify_slice(use_case_id, execute?)`, and `litespec_explain_rule(rule_id)`. Each tool output is capped at 40,000 characters. `litespec_task_packet` returns target records, upstream intent, owned files, architecture guide, design skill, active compiled rules, conventions, waivers, neighbours, and cross-layer trace context. `litespec_explain_rule` returns the compiled rule metadata directly from memory.

## Run the Resident Workspace Daemon

`litespec daemon start|status|stop [--root <consumer>] [--module <module>]` manages a background workspace daemon over `.litespec/.serve.sock` so repeated `litespec check` calls answer from memory in under 150 ms.

```bash
litespec daemon start --module spending
litespec daemon status
litespec daemon stop
```

## Sync Derived Artifacts and Scaffold Slices

`litespec sync [--root <consumer>] [--check] [--kind <kind>] [--module <module>] [--clients] [--scaffold <id>]` formats YAML records at 88 columns, generates deterministic backend constant tables (refusal codes, permissions, typed IDs), refreshes `AGENTS.md`, `.agents/rules/`, `.agents/skills/`, and `.claude/settings.json`, or scaffolds a single use case without overwriting existing files.

```bash
litespec sync --root ../consumer
litespec sync --check
litespec sync --scaffold use-case/spending.submit-expense-claim --root ../consumer
```

## Check the Closed-World Gate

`litespec check [--since <ref>] [--module <module>] [--review] [--release] [--format json]` runs the closed-world static gate across schemas, record graph, placement, DI registrations, OpenAPI parity, Svelte contracts, and proof freshness.

```bash
litespec check --since origin/main
litespec check --module spending
litespec check --review --since HEAD~1
```

## Verify the Factory Proof

`litespec verify [--module <module>] [--persistence] [--production]` runs static checks, builds under `LiteSpec.Analyzers`, and executes `LiteVerify` suites and configured frontend checks.

```bash
litespec verify
litespec verify --persistence
```

## Manage UI Registry Items

`litespec ui registry list|show|add|diff|upgrade` manages copy-in Svelte UI Registry items offline.

```bash
litespec ui registry list
```

## Agent Harness Hooks

`litespec hook post-edit` prints the architecture guide, skill, conventions, waivers, and open findings for an edited file (40-line cap). `litespec hook pre-stop` gates turn completion on blocking findings across files changed since `HEAD` (fail-closed).
