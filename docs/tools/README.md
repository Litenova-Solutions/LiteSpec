# Overview

The `litespec` command line checks a consumer project, writes its scaffolded and synced files, keeps its agent files current, serves the warm model to agents, and answers lookups about its records. Each command below does one of those jobs: find the one that produces the check or file the task needs.

On a command page, Name and Synopsis give the quick form, and Description and Examples give the detail. The commands that maintain the standard itself live in the [Maintain overview](../maintain/README.md).

## Install the CLI

Each LiteSpec release ships the command line two ways: as the `LiteSpec.Cli` .NET tool and as a standalone archive per platform. The [Install the CLI](../guide/install-the-cli.md) guide covers every install method, the platform requirements, and continuous integration.

## Run the CLI

Run every command from the consumer root, the folder that holds `.litespec/project.yaml`. The command pages write the consumer form as `litespec <command>`; with the local .NET tool, type `dotnet litespec <command>`. In the LiteSpec repository itself, run `dotnet run --project apps/cli/src/LiteSpec.Cli -- <command>`.

A command that reads or changes a consumer starts at `--root`, or at the working directory when `--root` is absent, and uses the first folder at or above it that holds `.litespec/project.yaml`. `litespec init` is the exception: it writes into the `--root` folder as given, with no walk-up. A command exits with code 2 when the root or the project file is missing or invalid, and with code 1 when the records cannot be read.

Each CLI runs the LiteSpec release installed beside its executable. Set `LITESPEC_HOME` to make it use a copy installed elsewhere.

Every command accepts `--help`. `model check` also accepts `--format json`, which writes one JSON object for callers that read the result instead of the text.

## Consumer Repository

- [Initialize Consumer](init.md): writes `.litespec/project.yaml` for a new consumer from a preset.
- [Scaffold Record](new.md): creates a record file and reserves its identifier, allocates the next decision number, or appends a result, scenario, or list entry to its owning file.
- [Rename Record](rename.md): renames a record identifier and rewrites every link to it.
- [Model Builder](model.md): checks the project model with the consumer pass, reviews its prose, formats record files, renders generated outputs, answers record queries, and reports module edges.
- [Design Check](design.md): runs the pre-code design gate over the consumer's records (sixteen specification-smell checks, split-candidate recommendations, and projected sync readiness).
- [Scaffold](scaffold.md): writes the normal per-use-case code files for one use case record, or the starting route for one screen record, written from the page template its archetype maps to, and never overwrites an existing file.
- [Sync](sync.md): writes, audits, diffs, or adopts the pure data the records determine, from the `sync` targets and the frontend clients of the consumer declaration, and the typed screen contracts, navigation, and client tables of each frontend.
- [Fix](fix.md): applies deterministic Roslyn cutover codemods (`--messages-to-init`, `--split-validators`, `--partialize-repositories`, `--extract-audit-hooks`) to consumer C# files.
- [Serve](serve.md): keeps the project model warm and answers the eight MCP tools an agent calls (task packet, check, impact, slice verification, plan waves, trace, screen gaps, and design review), including direct `serve call` IPC access.
- [Agent Sync](agent-sync.md): writes the thin root agent context, the path-scoped rule files and the hook settings.
- [Hook](hook.md): runs the agent harness hooks for one edit or the stop.
- [Plan Waves](plan-waves.md): lists conflict-free parallel slices with their exclusive paths from the module graph.
- [Upgrade](upgrade.md): reports the release changes the project has not applied yet.
- [Docs Review and Render](docs.md): lints changed docs and records and writes a review packet, or re-renders the book pages of changed records.
- [Book](book.md): serves the project book live on localhost, or writes the static book with `--out`.
- [Rules Query](rules.md): lists the provisions that govern a path or record identifier, grouped by strength.
- [Skill](skill.md): installs or removes the litespec skill.
- [Context](context.md): writes the specification as one plain-text file for an AI chat.
- [Api Explore](api-explore.md): walks a running API from its OpenAPI document and reports server faults.
- [Verify](verify.md): runs the scenario probes against the running product, with `--adversarial` replays them through the access, race and input matrices, and with `--full` runs the six verification stages in order and writes `.litespec/verify/full-report.json`.
- [Verify Persistence Compat](verify-persistence-compat.md): records stored snapshots through the consumer harness, or checks that every earlier snapshot still reads.
- [Verify Production Smoke](verify-production-smoke.md): boots the production containers, waits for readiness, and requests the smoke paths behind a forwarded https scheme.
- [Audit Semantic](audit-semantic.md): writes one review packet per changed use case and reports stub markers on changed lines.
- [UI Audit](ui-audit.md): runs the runtime health sweep over each route of a running application in a browser and reports exceptions, failed requests, accessibility violations, and structural defects.
- [UI Registry](../reference/published-urls.md#ui-registry): lists, shows, adds, diffs, and upgrades UI Registry items offline with `litespec ui registry list`, `litespec ui registry show <name>`, `litespec ui registry add <name>`, `litespec ui registry diff [<name>]`, and `litespec ui registry upgrade [<name>]`. `add` copies the named item together with every UI Registry item it depends on, and lists the upstream primitives and npm packages the consumer still has to add. An extension can own UI Registry items. `list` and `show` name the extension of each item, and `show` prints its page. `add`, `diff <name>`, and `upgrade <name>` refuse an item whose extension the project does not select in `selectedExtensions` in `.litespec/project.yaml`, with exit code 1; the refusal names the extension, its page and the selection to add. `add` refuses a closure that reaches such an item before it writes any file, `diff` without a name checks only the items the project may install, and `upgrade` overwrites a copied file only when its on-disk hash still equals the hash recorded in `.litespec/ui-registry.lock.yaml`, leaving a file with local edits unchanged; `upgrade` without a name upgrades every item the lock file records.
