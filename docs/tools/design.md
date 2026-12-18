# Design Check

## Name

`litespec design check` runs the pre-code design gate over the consumer's records: sixteen specification-smell checks, split-candidate recommendations, and projected sync readiness.

## Synopsis

```bash
litespec design check [--root <consumer>] [--format text|json] [--strict] [--help]
```

## Description

Reach for `litespec design check` after writing or editing Behavior and Screen records, before scaffolding or generating application code. Because the gate reads records only and writes nothing, it catches oversized aggregates, flat command inputs, missing display states, and unrenderable sync targets before any C# or TypeScript file exists.

The command runs sixteen records-only specification-smell checks across aggregates, commands, queries, rules, and screens. Records that exceed a breadth limit (more than 18 aggregate data fields, 1 root identity, 30 aggregate parts, 10 creation transitions, 12 flat command inputs, 20 `computedBy` rules, 4 inline effect queries, 600 characters in a rule statement, or 5 offered use cases on a non-workbench, non-home screen) emit concrete split-candidate recommendations (`aggregate-split`, `command-input-grouping`, or `process-extraction`).

It also runs a dry-run projection over every configured `sync` target in `.litespec/project.yaml` and reports the percentage of artifacts each kind can render together with blockers for anything unrenderable. Live waivers cover design findings the same way `litespec model check` does.

With `--strict`, review-level smells (such as transition guards, cross-module payloads, and unrenderable sync targets) promote to blocking level `G` findings. With `--format json`, the command writes one JSON object holding `findings`, `covered`, `splitCandidates`, `projectedSyncReadiness`, `strict`, and `blocking`.

When a warm model session is running via [Serve](serve.md), agents can run the same check in-process with `litespec_design_review`.

## Arguments

| Argument | Required | Effect |
|:---|:---|:---|
| `check` | yes | Runs the pre-code design gate over the consumer records. |

## Options

| Option | Default | Effect |
|:---|:---|:---|
| `--root <consumer>` | the working directory | The folder to start from. The command uses the first folder at or above it that holds `.litespec/project.yaml`. |
| `--format <text\|json>` | `text` | Prints human-readable lines and readiness counts, or one structured JSON object with `json`. |
| `--strict` | off | Promotes review-level smells (transition guards, cross-module payloads, and unrenderable sync targets) to blocking level `G` findings. |
| `--help` | off | Prints the usage text and exits 0. |

## Exit Codes

| Code | Meaning |
|:--|:--|
| `0` | No blocking finding was reported. |
| `1` | One or more blocking findings were reported. |
| `2` | The arguments are wrong, the root holds no project file, or a record file does not parse. |

## Examples

Run the pre-code design gate on a Claimwick workspace before scaffolding handlers:

```bash
litespec design check --root ../claimwick
```

Run the gate in strict mode and read the structured JSON projection:

```bash
litespec design check --root ../claimwick --strict --format json
```

## Underneath

The command opens the consumer through the same root walk `litespec model check` uses, builds `ProjectModel` from the records, and runs `DesignChecks.Run` in memory without reading code roots or writing any file. The `litespec_design_review` MCP tool in [Serve](serve.md) runs the same check against the warm snapshot. Nothing beneath this command is separately runnable.
