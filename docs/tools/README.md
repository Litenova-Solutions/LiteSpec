# Tools Overview

The `litespec` command line has seven user commands plus the internal `hook` callback: `init`, `record`, `sync`, `check`, `verify`, `ui`, and `serve`. Each command below does one job, and its page states the synopsis, options, exit codes, and examples for that job.

On a command page, Name and Synopsis give the quick form, and Description and Examples give the detail. The commands that maintain the standard itself live in the [Maintain overview](../maintain/README.md).

## Install the CLI

Each LiteSpec release ships the command line two ways: as the `LiteSpec.Cli` .NET tool and as a standalone archive per platform. The [Install the CLI](../guide/install-the-cli.md) guide covers every install method, the platform requirements, and continuous integration.

## Run the CLI

Run every command from the consumer root, the folder that holds `.litespec/project.yaml`. The command pages write the consumer form as `litespec <command>`; with the local .NET tool, type `dotnet litespec <command>`. In the LiteSpec repository itself, run `dotnet run --project apps/cli/src/LiteSpec.Cli -- <command>`.

A command that reads or changes a consumer starts at `--root`, or at the working directory when `--root` is absent, and uses the first folder at or above it that holds `.litespec/project.yaml`. `litespec init` is the exception: it writes into the `--root` folder as given, with no walk-up. A command exits with code 2 when the root or the project file is missing or invalid, and with code 1 when the records cannot be read.

Each CLI runs the LiteSpec release installed beside its executable. Set `LITESPEC_HOME` to make it use a copy installed elsewhere.

Every command accepts `--help`. `litespec check` also accepts `--format json`, which writes one JSON object for callers that read the result instead of the text.

## Consumer Repository

- [Initialize Consumer](init.md): writes `.litespec/project.yaml` for a new consumer from a preset, with an optional runnable starter.
- [Record Commands](record.md): creates a record with `record new`, renames one with `record rename`, and answers lookups with `record query`, `record edges`, and `record rules`.
- [Sync](sync.md): formats records, renders deterministic constant tables and frontend contracts, writes the thin `AGENTS.md` block and `.agents/rules/` files, and scaffolds one record slice with `--scaffold <id>`.
- [Check](check.md): runs the closed-world static gate over the records and code, with `--review` for prose findings.
- [Verify](verify.md): runs verification stages via LiteVerify or `dotnet test`, plus `--persistence` and `--production` lanes.
- [UI Registry Commands](ui.md): lists, shows, adds, diffs, and upgrades UI Registry items with `litespec ui registry ...`, offline.
- [Serve](serve.md): keeps the project model warm and answers the five MCP tools an agent calls (`litespec_task_packet`, `litespec_check`, `litespec_impact`, `litespec_verify_slice`, and `litespec_explain_rule`), including direct `serve call` IPC access.
- [Hook](hook.md): runs the agent harness hooks for one edit or the stop.
