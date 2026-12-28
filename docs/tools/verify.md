# Verify

## Name

`litespec verify` runs the verification stages in order by default and writes one report for the run. With `--persistence` it checks stored snapshots, and with `--production` it probes the production containers. No `--skip-*` flag exists.

## Synopsis

```bash
litespec verify [--root <consumer>] [--base-url <url>] [--allow-empty] [--format json] [--full] [--help]
litespec verify full [--root <consumer>] [--base-url <url>] [--allow-empty] [--format json] [--help]
litespec verify --release [--root <consumer>] [--base-url <url>] [--format json] [--help]
litespec verify release [--root <consumer>] [--base-url <url>] [--format json] [--help]
litespec verify --persistence [--root <consumer>] [--record --release <name>] [--allow-empty] [--help]
litespec verify --production [--root <consumer>] [--base-url <url>] [--help]
```

## Description

The default form, and the `--full` and `full` forms, run every configured verification stage in a fixed order against the consumer and continue through every stage, so one run returns the complete failure list instead of stopping at the first failed stage. No flag skips a stage: every `--skip-*` flag is refused as an unknown option with exit 2.

The stages are: `backend-tests`, which runs the `verify.tests` shell command from the consumer root before the model builds (10-minute timeout); `model-check`, which builds the project model and fails on any open blocking finding; `sync-check`, which fails on any `sync-drift` finding; and `persistence-compat`, which runs the persistence lane when `verify.persistence` names a harness.

`--release` (and the `release` form) is the release sign-off. It runs the full verification stages, then the persistence compatibility check and the production smoke check in order, and writes the same full report with those stages appended. `--allow-empty` beside `--release` is refused with exit 2 when a prior release tag exists, because the persistence compatibility check must prove the stored snapshots of that release.

The command writes `.litespec/verify/full-report.json` with the overall `status` (`pass` or `fail`) and one entry per stage holding `name`, `status` (`pass`, `fail`, or `skipped`), `durationMs`, `blockingCount`, and `detail`. With `--format json` the command prints that report object on standard output instead of the text lines. `--base-url` overrides `verify.baseUrl` for one run.

### Check Stored Snapshots with Verify Persistence

With `--persistence`, the command checks that every stored persistence snapshot still reads through the current serializer. It runs the persistence harness the project file names in `verify.persistence.command` from the consumer root through the platform shell with `record <folder>` or `check <folder>`, once per release folder on a check. Snapshots live at `.litespec/proof/persistence-snapshots/<release>/<name>.json`, one folder per release. Without `--record` the command checks every release folder; with `--record --release <name>` it records the snapshots of one release, creating the folder first.

The harness prints one JSON object per line with the snapshot file, whether it reads, and why not: `{"file": "<relative snapshot path>", "status": "ok" | "failed", "message": "<reason>"}`. A failed line is a `snapshot-read-failed` finding, and a release folder with no snapshot is a `snapshot-missing` finding. A check run with no release folder at all is also a `snapshot-missing` finding and exits 1, because it proves nothing; `--allow-empty` passes such a run. `--record` is not affected. A project file that states no `verify.persistence.command` is a usage error. The command writes its findings as a JSON report to `.litespec/verify/persistence-compat.json`.

### Probe Production Containers with Verify Production

With `--production`, the command boots the production containers and probes them, or with `--base-url` it probes an already-running host and boots nothing. The command reads the `production` block of the consumer `verify` block, which names the compose file, the env file, the base address, the readiness path, and the smoke paths:

```yaml
verify:
  production:
    compose: deploy/compose.yaml
    envFile: .env.example
    baseUrl: http://localhost:8080
    migrate: docker compose -f deploy/compose.yaml run --rm migrate
    health: /health/ready
    paths: [/api, /auth]
```

Without `--base-url` the smoke runs `docker compose -f <compose> --env-file <envFile> up -d --build`, then the `migrate` command when the block names one, then polls `baseUrl + health` for up to 120 seconds. With `--base-url` it runs no container command at all: no compose up, no `migrate`, and no compose down, so it never stops a host that someone else started.

A host that never answers 2xx is `production-readiness-failed`. Once the host is ready, the smoke requests each path with `X-Forwarded-Proto: https`; a path that answers 5xx or gives no answer is `path-failed`, and a 4xx answer is not a failure. The smoke reads the readiness body and reports `stub-adapter-shown` for each entry of a top-level `stubAdapters` array.

After a boot, the down command `docker compose -f <compose> --env-file <envFile> down -v` always runs, also after a failure. The command writes one JSON report to `.litespec/verify/production-smoke.json` with the probed address and the findings.

## Arguments

| Argument | Required | Effect |
|:---|:---|:---|
| `full` | alternative to `--full` | Runs the verification stages in order. |
| `release` | alternative to `--release` | Runs full verification, then the persistence check and production smoke. |

## Options

| Option | Default | Effect |
|:---|:---|:---|
| `--root <consumer>` | the working directory | The folder to start from. The command uses the first folder at or above it that holds `.litespec/project.yaml`. |
| `--persistence` | off | Checks every stored snapshot through the configured harness, or records one release with `--record --release <name>`. |
| `--production` | off | Boots the production containers and probes them, or with `--base-url` probes the already-running host and boots nothing. |
| `--full` | off | Runs every verification stage in order. The default form with no lane flag does the same. |
| `--release` | off | Release sign-off: the full run, then the persistence check and production smoke. `--allow-empty` is refused when a prior release tag exists. |
| `--base-url <url>` | `verify.baseUrl` | The API host address forwarded to production smoke. |
| `--allow-empty` | off | Passes when no persistence release folder exists. Refused under `--release` when a prior release tag exists. |
| `--record` | off | With `--persistence`: records the snapshots of one release instead of checking them. Needs `--release`. |
| `--release <name>` | none | With `--persistence --record`: the release folder the record writes, under `.litespec/proof/persistence-snapshots/`. |
| `--format json` | text lines | Only the full run reads it. Prints the full report object as JSON on standard output. |
| `--help` | off | Prints the usage text and exits 0. |

## Exit Codes

| Code | Meaning |
|:--|:--|
| `0` | Every stage that ran passed. |
| `1` | A stage failed, a snapshot is incompatible, or production smoke raised a finding. |
| `2` | The arguments are wrong, the root holds no project file, a record file does not parse, or a skip flag is passed. |

## Examples

Run the verification stages for the Claimwick consumer and read the stage results in `.litespec/verify/full-report.json`:

```bash
litespec verify --root ../consumer
litespec verify --full --root ../consumer --format json
```

Run the release sign-off:

```bash
litespec verify --release --root ../consumer
```

Check every stored release, and record the snapshots of the next release:

```bash
litespec verify --persistence --root ../consumer
litespec verify --persistence --record --release v2 --root ../consumer
```

Probe a production host that already runs, without stopping it:

```bash
litespec verify --production --root ../consumer --base-url http://localhost:8080
```

## Underneath

The command opens the consumer through the same root walk `litespec check` uses and builds the project model. The full run executes each stage in order and writes `.litespec/verify/full-report.json` from the stage results it collected; a failed stage does not stop the later stages. Nothing beneath this command is separately runnable.
