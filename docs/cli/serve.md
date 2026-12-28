# Warm Model Server and MCP (`litespec serve`)

`litespec serve` keeps one warm, file-watched project model in memory and serves five Model Context Protocol (MCP) tools over stdio (or executes one warm tool call via `litespec serve call`). Every tool output is capped at 40,000 characters so agent context stays bounded.

## Usage

```bash
litespec serve [--root <consumer>] [--module <module>]
litespec serve call <tool-name> [--args <json>] [--root <consumer>]
```

## Five MCP Tools

| Tool | Required Input | What It Returns |
|:---|:---|:---|
| `litespec_task_packet` | `target` (file path or record ID) | Owning records, upstream intent, owned implementation and test files, architecture guide, design skill, active compiled Roslyn/CLI rules, project conventions, live waivers, neighbours, and cross-layer trace context. |
| `litespec_check` | none (`paths`, `strict` optional) | Open static findings and screen gaps for the requested paths or the whole workspace. |
| `litespec_impact` | `record_id` (`format`, `diff` optional) | Outgoing and incoming record links, implementing code, proving tests, calling screens, and impacted slices. |
| `litespec_verify_slice` | `use_case_id` (`execute` optional) | Use-case findings, scenario proof states, code/test files, and optional live sync-drift and probe execution. |
| `litespec_explain_rule` | `rule_id` | Full compiled Rule-as-Code metadata (engine, category, severity, CodeFix status, analyzer class, guide link, summary, guidance, and examples) directly from memory. |

## Client MCP Configuration

Add one entry to your coding agent's MCP configuration:

```json
{
  "mcpServers": {
    "litespec": {
      "command": "litespec",
      "args": ["serve"]
    }
  }
}
```

File watchers settle edits after 300 ms and publish an immutable snapshot atomically, so concurrent tool calls never block on stale disk scans.
