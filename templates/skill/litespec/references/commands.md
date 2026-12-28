# LiteSpec Commands

The LiteSpec skill names several command forms, and this reference collects them in one place. Below, `litespec` stands for the project's command form from its `AGENTS.md` region: `dotnet litespec` or `litespec`. The eight user commands are `init`, `record`, `sync`, `check`, `verify`, `ui`, `book`, and `serve`, plus the internal `hook`.

## Bootstrap a Project

`litespec init --preset <name> --size <small|large> [--install tool|standalone] [--root <path>] [--name <project>] [--persistence marten|efcore|efcore-postgresql] [--bootstrap]` writes `.litespec/project.yaml` from the named preset, stamped with the carried release, beside the starting agent context, glossary, and cast. With `--install tool` it also writes `.config/dotnet-tools.json` pinning the tool at the release. With `--bootstrap` it also copies the preset's runnable starter into the root and runs `litespec sync`. It never overwrites an existing project file. The persistence pair is one of three closed bindings: `marten` (`postgresql` with `marten`, starter `dotnet-svelte`), `efcore` (`sqlite` with `efcore`, starter `dotnet-svelte-efcore`), or `efcore-postgresql` (`postgresql` with `efcore`, starter `dotnet-svelte-efcore-postgresql`); any other provider and ORM pair fails schema validation and fails loudly at sync time.

```bash
litespec init --preset dotnet-svelte --size small --root ../consumer
litespec init --preset records --size small --root ../consumer --name shop
```

## Create a Record

`litespec record new <type> <id> [--root <path>]` writes one record file from the template for its type, with the identifier filled in and reserved, so two authors working in parallel never mint the same identifier twice. A use case also takes `--kind command|query`. The command refuses an identifier a record already carries.

```bash
litespec record new use-case lending.borrow-copy --kind command --root ../consumer
litespec record new decision spending.receipt-threshold --root ../consumer
```

## Rename a Record

`litespec record rename <old> <new> [--move] [--root <path>]` renames one record identifier across the repository, moving the record file and its explanation file and rewriting every citation of the old identifier. Both arguments are full record identifiers. A plain rename keeps the record at its level and in its owner's folder; `--move` accepts a new identifier under a different owner and moves the record with it. The command refuses a taken new identifier and an old identifier no record carries.

```bash
litespec record rename use-case/lending.borrow-copy use-case/lending.borrow-item --root ../consumer
```

## Query a Record

`litespec record query <record-id>` prints one record with its links in both directions, showing its identifier and its folder path. Query the record before changing behavior it describes, and query again whenever a link leads further.

```bash
litespec record query use-case/spending.submit-expense
```

## Search Records

`litespec record query --search <text>` lists the written records whose identifier, title, summary or statement holds the text, case-insensitive, with an exact identifier match first. With no match it prints nothing and exits 0.

```bash
litespec record query --search "receipt threshold"
```

## List the Records of a Type

`litespec record query --list <type>` lists every written record of the type, one line each with identifier, title and path. Adding `--module <module>` narrows the list to the records of that module.

```bash
litespec record query --list use-case --module spending
```

## Report the Module Edges

`litespec record edges` prints each module's written record links to other modules, with counts per link kind and per module, followed by every pair of modules that link each other both ways. With `--module <module>` it prints only that module with the mutual pairs it belongs to. It is read-only.

```bash
litespec record edges
```

## List the Provisions for a File

`litespec record rules <path>` lists the provisions governing a file or folder before it is edited. The target is a path under the consumer root or a record identifier. Add `--full` to print each provision with its rationale and example, or `--all` for the full list with checked finding codes.

```bash
litespec record rules apps/api/src/Modules/Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs
```

## Read One Provision

`litespec record rules <provision-id>` prints one provision in full, with its strength, statement, rationale, example, and verification. It reads the carried release, so it works offline.

## Ask the Warm Model Service

`litespec serve` keeps the project model warm and answers five tools over stdio JSON-RPC, so an agent session asks the service instead of rerunning the checks on every question. Start it once per session:

```bash
litespec serve --root ../consumer
```

The five tools are `litespec_task_packet(target, format?)`, `litespec_check(paths?)`, `litespec_impact(record_id)`, `litespec_verify_slice(use_case_id, execute?)`, and `litespec_explain_rule(rule_id)`. The packet names the records a path implements, the judgment provisions for it, and up to 20 neighboring files, capped at 40,000 characters (about 10,000 tokens). `litespec_impact` reports the blast radius and the conflict-free parallel slices with their exclusive paths and waves in dependency order. `litespec_explain_rule` returns the compiled Rule-as-Code definition for any Roslyn rule or CLI finding code without reading disk files.

## Explain an Executable Rule

`litespec explain <rule-id> [--format json]` prints the compiled Rule-as-Code definition for any Roslyn diagnostic (such as `LS2104`) or CLI finding code (such as `di-registration-missing`). Pass `--list [--engine roslyn|cli]` to list all executable rules.

```bash
litespec explain LS2104
litespec explain di-registration-missing --format json
```

## Run the Resident Workspace Daemon

`litespec daemon start|status|stop [--root <consumer>] [--module <module>]` manages a background workspace daemon backed by `FileSystemWatcher` and a local socket so repeated `litespec check` runs answer from memory in milliseconds.

```bash
litespec daemon start --module spending
litespec daemon status
litespec daemon stop
```

## Sync Derived Data and Scaffold

`litespec sync [--root <consumer>] [--check]` formats the records, writes the generated region in `AGENTS.md` and the `.agents/rules/` files, and generates the sealed backend and frontend code the records determine. With `--check` it lists each file that would change and exits 1 when any would.

```bash
litespec sync --root ../consumer
litespec sync --check
```

`litespec sync --scaffold <use-case-id> [--root <consumer>] [--diff]` writes the code files of one use-case slice from its record and never overwrites an existing file. With `--diff` it prints each file it would create instead of writing.

```bash
litespec sync --scaffold use-case/lending.borrow-copy --root ../consumer
```

## Check the Change Set

`litespec check --since <base>` runs the closed-world static gate over the records and code changed since `<base>`. Add `--review` for the prose review of the changed output.

```bash
litespec check --since origin/main
litespec check --review --since HEAD~1
```

Every finding about a missing, unknown or unused link blocks, and planned Intent blocks in every run, local or in the pull-request check. Only a live waiver covers one. An `AGENTS.md` over 120 total lines blocks as `agent-context-oversized`.

## Check One Module

`litespec check --module <module>` prints only the findings on the records and files of that module. The exit code follows those findings alone.

```bash
litespec check --module spending
```

## Verify the Factory Proof

`litespec verify` runs the full factory proof with zero skip flags. Each lane runs on its own: `--probes`, `--adversarial`, `--persistence`, `--production`, `--ui`, and `--explore`.

```bash
litespec verify
litespec verify --ui --root ../consumer
litespec verify --explore
```

`verify --ui` checks the rendered routes in headless Chromium for CDP errors, axe-core critical/serious violations, and the six DOM invariants.

## Manage UI Registry Items

`litespec ui registry list|show|add|diff|upgrade` manages the UI Registry items of the project.

```bash
litespec ui registry list
```

## Write the Project Book

`litespec book [--root <folder>] [--out <folder>]` generates the live or static project book from the records.

```bash
litespec book --root ../consumer
```

## Agent Hooks

The guide [Agent Hooks and MCP](https://litespec.dev/latest/guide/agent-hooks-and-mcp/) shows how the `PostToolUse` hook runs `litespec hook post-edit` after every edit and the `Stop` hook runs `litespec hook pre-stop` at the end of a turn. The same page as plain Markdown lives at `https://litespec.dev/latest/guide/agent-hooks-and-mcp.md`.
