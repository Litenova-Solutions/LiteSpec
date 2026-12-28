# Serve

## Name

`litespec serve` runs a stdio MCP server over the warm project model: it loads the model once, keeps it warm, and answers the five MCP tools agents use instead of shelling out to `litespec check` and `litespec record rules` on every question. It also listens on a local socket for the hook commands and for `litespec serve call`, so several workers query one warm model at the same time without rebuilding it.

## Synopsis

```bash
litespec serve [--root <consumer>]
litespec serve call <tool-name> [--root <consumer>] [--args <json>] [--verbose]
```

## Description

The server speaks JSON-RPC 2.0 on standard input and output, one message per line. It answers `initialize`, `notifications/initialized`, `tools/list`, `tools/call`, and `ping`. A request carries an `id` and gets a response with the same `id`; a notification carries no `id` and gets no answer. An unknown method or tool returns a JSON-RPC error: `-32601` for an unknown name, `-32602` for a missing name, `-32600` for a message that is not a request, and `-32700` for a line that is not JSON.

The server builds the project model once at startup, then watches `.litespec/` and the code roots with a `FileSystemWatcher`. After a change settles for 300 ms, the next tool call reloads the consumer configuration from `.litespec/project.yaml`, rebuilds the model, recomputes the open findings, and refreshes the watched roots when the reloaded configuration names different ones; until then the tools answer from cache.

Changes inside `bin/`, `obj/`, `node_modules/`, `.svelte-kit/`, `.vite/`, and `.git/` do not mark the model dirty, so a build never triggers a reload. A failed reload keeps the last good model in memory, but tool calls answer with the reload error and the error flag instead of serving the stale snapshot as fresh, and the next call retries the reload once the file is fixed.

The session also listens for other processes on a local socket and a Windows named pipe, keyed by the consumer root, under the operating system temp folder and at `.litespec/.serve.sock` in the consumer. Each connection runs apart from the others, held to a bound of parallel connections at one time, so 20 to 50 workers query one warm session at the same time. A caller that finds the model clean reads the snapshot the session already holds and waits for no other caller; when a watched change has settled, one caller rebuilds the model and swaps the snapshot, and the rest read the new snapshot. The socket carries the hook operations and the `tool-call` operation described below.

`litespec serve call <tool-name>` calls one tool in a separate process and prints the tool text on standard output, so a shell worker asks the warm session without opening an MCP session of its own. The call sends one JSON line, `{"op":"tool-call","tool":"<tool-name>","args":{...}}`, and the session answers one JSON line holding `ok`, `isError`, and `text`. The tool arguments go in `--args` as one JSON object. When no session listens for the root, the call builds a one-shot local model and answers from it, so the call still returns the tool result cold. With `--verbose`, that fallback prints one note to standard error naming the root and the tool; without `--verbose`, the fallback stays silent.

`litespec serve` owns the YAML graph and the spec-to-code parity checks. It never reports C# compiler diagnostics: Fuse owns those, and the server duplicates none of them.

The five tools are:

- `litespec_task_packet(target, format?, depth?, facet?, plane?)`: the record or records the target implements, their fields, the judgment provisions `record rules` returns for the path, the neighbouring files, and the trace context. The target is a file path under the consumer root or a record id. When the target names a screen, a route address, or a route file, the packet prints that one screen with its archetype, route, and offered use cases, instead of the whole set of records the target implements. Checked provisions are left to the checks: the packet names how many apply and says `litespec check` enforces them. The packet is capped at 40,000 characters, about 10,000 tokens; a longer packet is cut with the cut stated. A screen packet with its judgment provisions and record fields runs to about 20,000 characters, so the cap cuts only a target that implements many records. The packet also carries the upstream intent that governs the target: the direct Intent records its `solves`, `advances`, `fulfills`, `enforcedBy`, `decidedBy`, and `basedOn` fields name, each with its title, id, and status or summary. It lists the owned files beside them: every code file whose implements mark names a target record, every test file that proves one, and every matching synced generated contract file. The packet also carries the shortest cross-layer trace context from the first target record across records, code, OpenAPI contracts, screens, and tests. The optional `depth` argument sets the maximum trace hop depth (default 4), `facet` filters the trace by implements facet (such as `query`, `mutation`, `form`, `route`, `translation`), and `plane` filters the proves proof plane (`domain`, `integration`, `http`, or `live`). The optional `format` argument selects the shape: `"text"` is the default and prints the packet as text, and `"json"` prints one structured JSON object holding the same sections for a caller that reads the result instead of the text. Any other format value is an error naming the supported formats. When the cap cuts a packet, the summary, the upstream intent, the owned files, and the judgment provisions stay, and the raw record fields are cut last. A cut JSON packet drops whole sections or entries, sets `"truncated": true`, and stays valid JSON inside the cap.
- `litespec_check(paths?, strict?)`: the open findings for the given file or folder paths, or for every path when `paths` is omitted, from the warm model, plus the design smells of the warm model and the screen gaps of the screens on the kept paths. The screen gaps section covers query calls, mutation calls, permission gates, refusal cases, cache invalidations, and route prefetches as a structured file-and-line fix packet. The design smells are the pre-code design review findings of the warm model, matching `litespec check --design`. Pass `"strict": true` to promote review-level design smells to blocking level G findings; it defaults to `false`.
- `litespec_impact(record_id, format?, diff?)`: the records, code, and tests linked to the record in both directions: outgoing and incoming record links, implementing and followed code paths, proving tests, and calling screens. It also carries the wave partitioning of the project slices computed from the warm model: the conflict-free parallel slices, each with its `id`, `wave`, `depends`, exclusive `owns` path globs, and the `frozen` shared paths every wave leaves alone. Wave numbers are 1-based in text and in JSON: the first wave is wave 1. The optional `diff` argument takes a git base revision to filter the wave partitioning to slices transitively impacted by changed records. The optional `format` argument accepts `"text"` (the default) and `"json"`, which prints one JSON object a scheduler reads.
- `litespec_verify_slice(use_case_id, execute?)`: the use case open findings, its scenarios with proof state, and its code and test files. The optional `execute` argument defaults to `false` and reads only the warm model. With `"execute":true`, the slice also runs live checks for that use case: it runs the sync checks on the use case owned files and collects the live findings for the slice from that run, and when `verify.baseUrl` is set and the use case has probes, it runs those probes against the running host under a 60-second bound. It appends an `Execution verification:` block with the drift and probe results, and it sets the tool error flag when the execution finds blocking drift or a failed probe. An unreachable host reports as a failed execution in that block instead of holding the session open.
- `litespec_explain_rule(rule_id)`: returns the compiled Rule-as-Code metadata (engine, category, severity, CodeFix availability, summary, guidance, and linked provision) for any Roslyn analyzer rule (such as `LS2104`) or CLI finding code (such as `di-registration-missing`) directly from memory without touching disk.

## Arguments

| Argument | Required | Effect |
|:---|:---|:---|
| `<tool-name>` | for `serve call` | The MCP tool the call runs, such as `litespec_check`. The `serve` session form takes no argument. |

## Options

| Option | Default | Effect |
|:---|:---|:---|
| `--root <consumer>` | the working directory | The folder to start from. The command uses the first folder at or above it that holds `.litespec/project.yaml`. `serve call` uses it to find the warm session listening for that root. |
| `--args <json>` | none | Only `serve call` reads it. The JSON object of tool arguments, such as `{"target":"use-case/spending.submit-expense","format":"json"}`. |
| `--verbose` | off | Only `serve call` reads it. Prints one note to standard error when no warm session answers and the call runs against a one-shot local model. |
| `--help` | off | Prints the usage text and exits 0. |

## Exit Codes

| Code | Meaning |
|:--|:--|
| `0` | The session ended at end of input, or the `serve call` tool call succeeded. |
| `1` | Only `serve call` exits 1: the tool reported an error. |
| `2` | The arguments are wrong, the root or the project file is missing or invalid, the model cannot be built, or the carried release cannot be read. |

## Examples

Start the server for the consumer and send it one tools/list call:

```bash
litespec serve --root ../consumer
{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2024-11-05","capabilities":{}}}
{"jsonrpc":"2.0","method":"notifications/initialized"}
{"jsonrpc":"2.0","id":2,"method":"tools/list"}
```

Read the packet for a handler before editing it:

```json
{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"litespec_task_packet","arguments":{"target":"apps/api/src/Modules/Library.Lending/Application/Loans/BorrowCopy/BorrowCopyCommandHandler.cs"}}}
```

Read the open findings for the touched paths:

```json
{"jsonrpc":"2.0","id":4,"method":"tools/call","params":{"name":"litespec_check","arguments":{"paths":["apps/api/src/Modules/Library.Lending/Application/Loans/BorrowCopy"]}}}
```

Read what a record reaches before renaming it:

```json
{"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"litespec_impact","arguments":{"record_id":"use-case/lending.borrow-copy"}}}
```

Verify one use case after the change:

```json
{"jsonrpc":"2.0","id":6,"method":"tools/call","params":{"name":"litespec_verify_slice","arguments":{"use_case_id":"use-case/lending.borrow-copy"}}}
```

Read the conflict-free wave partitioning with the impact of one record:

```json
{"jsonrpc":"2.0","id":7,"method":"tools/call","params":{"name":"litespec_impact","arguments":{"record_id":"use-case/lending.borrow-copy","format":"json"}}}
```

Call one tool through the warm socket from a shell worker, without opening an MCP session:

```bash
litespec serve call litespec_check --root ../consumer --args '{"paths":["apps/api/src/Modules/Claimwick.Spending"]}'
```

Read the Claimwick submit-expense packet as JSON and verify its slice with live execution:

```bash
litespec serve call litespec_task_packet --root ../consumer --args '{"target":"use-case/spending.submit-expense","format":"json"}'
litespec serve call litespec_verify_slice --root ../consumer --args '{"use_case_id":"use-case/spending.submit-expense","execute":true}'
litespec serve call litespec_check --root ../consumer --args '{"paths":["apps/api/src/Modules/Claimwick.Spending"],"strict":true}'
```

Add the server to `.mcp.json` in the consumer root so Claude Code starts it beside the project:

```json
{
  "mcpServers": {
    "litespec": {
      "command": "litespec",
      "args": ["serve", "--root", "${workspaceFolder}"]
    }
  }
}
```

Claude Code runs the server with the consumer root as its working directory, so `"args": ["serve"]` reads the same. With the local .NET tool, the command is `dotnet` and the first two arguments are `litespec` and `serve`.

## Underneath

Task packets, impact, and `record rules` join on the bare record id while grouping supporting files by their `#facet`. The warm model is the built project model from the model builder with the open findings `litespec check` collects, minus the JSON envelope.

The task packet resolves its target the way `record rules` resolves its own: a record id reads the record, a file path reads the records its implements marks name, and a screen id, a route address, or a route file reads the one screen record, which the packet prints with its archetype, route, and offered use cases. The judgment provisions come from the same retrieval `record rules` prints, filtered to the provisions that need judgment. The neighbours are the files beside the packet records, at most 20 in path order. The trace context section answers from the same cross-layer trace the packet depth, facet, and plane arguments filter.

The IPC listener answers each `tool-call` request through the same tool dispatch the MCP session calls, against the warm snapshot. A clean read takes the snapshot without the rebuild path, so parallel callers do not serialize on the model; one caller reloads the consumer configuration and rebuilds after a watched change settles, swaps the snapshot, and refreshes the watched roots, and a failed rebuild keeps the last good snapshot while the next tool call reports the reload error.

Each accepted socket and pipe connection runs on its own task under a bound, so one slow caller does not hold the accept loop. A `serve call` that finds no listening session builds a one-shot local model over the same dispatch and prints the same tool text.

Nothing beneath this command is separately runnable.
