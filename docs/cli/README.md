# CLI Reference

`litespec` is the NativeAOT command-line interface for consumer repositories. It exposes ten commands covering initialization, record management, code and agent sync, static checking, offline rule lookup, verification, UI Registry management, MCP serving, the warm workspace daemon, and editor hooks.

## Commands

| Command | Summary |
|:---|:---|
| [`init`](init.md) | Write `.litespec/project.yaml` and optional runnable starter from a preset. |
| [`record`](record.md) | Create, rename, query, inspect dependency edges, or list rules for records (`new`, `rename`, `query`, `edges`, `rules`). |
| [`sync`](sync.md) | Format YAML records, generate deterministic constant tables and typed IDs, refresh `AGENTS.md` and `.agents/rules/`, or scaffold a slice. |
| [`check`](check.md) | Run the closed-world static gate across schemas, record graph, placement, sync freshness, waivers, and prose review. |
| [`explain`](explain.md) | Print the compiled Rule-as-Code definition for any Roslyn rule (`LSxxxx`) or CLI finding code offline. |
| [`verify`](verify.md) | Run factory verification via LiteVerify and test suites, or run `--persistence` / `--production` lanes. |
| [`ui`](ui.md) | List, inspect, add, diff, and upgrade copy-in UI Registry items (`registry list\|show\|add\|diff\|upgrade`). |
| [`serve`](serve.md) | Serve the warm project model over MCP (`litespec_task_packet`, `litespec_check`, `litespec_impact`, `litespec_verify_slice`, `litespec_explain_rule`) or call a tool once (`serve call`). |
| [`daemon`](daemon.md) | Start, inspect, or stop a resident background daemon for sub-150 ms warm static checks. |
| [`hook`](hook.md) | Run coding-agent harness hooks (`post-edit` and `pre-stop`) against the warm model or cold fallback. |

## Global Flags

- `--version`: Print the LiteSpec release version carried by the binary.
- `--help`: Print command usage and exit with code 0.
- `--root <path>`: Target a consumer repository outside the current working directory.
