# Static Gate (`litespec check`)

`litespec check` runs the closed-world static gate over `.litespec/` records, source trees, OpenAPI contracts, Svelte frontends, and proof links. When a resident daemon (`litespec daemon start`) is listening, `check` queries the warm snapshot over its local socket and returns in under 150 ms.

## Usage

```bash
litespec check [--root <consumer>] [--format json] [--release] [--since <ref>] [--changed [<ref>]] [--module <module>] [--only-paths <paths...>] [--record-proof] [--review] [--intent] [--strict] [--verbose]
```

## Key Options

| Option | Meaning |
|:---|:---|
| `--format json` | Emits structured findings as JSON matching `schemas/check-result.schema.yaml`. |
| `--since <ref>` / `--changed [<ref>]` | Scopes the check to files changed since `<ref>` (default `HEAD`). |
| `--module <module>` | Limits backend and test analysis to a single module. |
| `--only-paths <paths...>` | Filters reported findings to explicit file or directory paths. |
| `--review` | Runs prose clarity (level `R`) and intent provenance advisories. |
| `--release` | Promotes release-gate checks (`proof-missing`, `proof-stale`, expired waivers) to blocking. |
| `--strict` | Treats review-level findings as blocking. |
| `--record-proof` | Records passing test run timestamps into proof freshness state. |

## Check Levels

- **Level `G` (Graph and Schema):** YAML syntax, schema conformance, duplicate IDs, broken record links, placement, and sync drift.
- **Level `S` (Structure and Contract):** DI registrations (`di-registration-missing`), module folder rules, OpenAPI parity, Svelte screen contracts, and proof confirmations.
- **Level `R` (Review):** Prose quality and advisory findings reported via `--review`.

## Exit Codes

- `0`: Zero open blocking findings.
- `1`: One or more open blocking findings.
- `2`: Usage error or unreadable record/project configuration.
- `3`: Zero blocking findings, but an optional reader could not inspect every configured root.
