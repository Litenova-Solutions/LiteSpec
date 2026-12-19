# Verify

## Name

`litespec verify` runs the full factory verification by default and writes one report for the run. With `--probes` it runs only the scenario probes, with `--adversarial` it replays the probes through the access, race, and input matrices, with `--persistence` it checks stored snapshots, with `--production` it probes the production containers, with `--ui` it audits the routes of the running web UI in a browser, and with `--explore` it walks a running API from its OpenAPI document. No `--skip-*` flag exists.

## Synopsis

```bash
litespec verify [--root <consumer>] [--base-url <url>] [--ui-url <url>] [--concurrency <n>] [--adversarial] [--allow-empty] [--factory] [--format json] [--full]
litespec verify full [--root <consumer>] [--base-url <url>] [--ui-url <url>] [--concurrency <n>] [--adversarial] [--allow-empty] [--factory] [--format json]
litespec verify --release [--root <consumer>] [--base-url <url>] [--ui-url <url>] [--concurrency <n>] [--format json]
litespec verify release [--root <consumer>] [--base-url <url>] [--ui-url <url>] [--concurrency <n>] [--format json]
litespec verify --probes [--root <consumer>] [--base-url <url>] [--use-case <id>] [--allow-empty]
litespec verify --adversarial [--root <consumer>] [--base-url <url>] [--use-case <id>] [--allow-empty]
litespec verify --persistence [--root <consumer>] [--record --release <name>] [--allow-empty]
litespec verify --production [--root <consumer>] [--base-url <url>]
litespec verify --ui --base-url <url> [--root <folder>] [--routes <file>] [--widths <list>] [--schemes <list>] [--states <list>] [--storage-state <file>] [--out <dir>] [--fail-on blocking|none] [--browser <path>] [--concurrency <count>]
litespec verify --explore --base-url <url> [--openapi <path-or-url>] [--steps <n>] [--seed <n>] [--header "Name: value"]... [--cookie-file <file>] [--deny <method> <path-pattern>]... [--out <dir>] [--allow-delete] [--allow-remote]
```

## Description

The default form, and the `--full` and `full` forms, run every verification stage in a fixed order against the consumer and continue through every configured stage, so one run returns the complete failure list instead of stopping at the first failed stage. Full verification is factory verification by default: `verify.tests` must be configured, `verify.persistence` must be configured, and `verify.uiBaseUrl` must be configured. A `verify.withheld` command must be configured when money-risk rules exist, and scenario probes must exist when HTTP endpoints exist. No flag skips a stage: every `--skip-*` flag is refused as an unknown option with exit 2. `--factory` beside `--full` is accepted and changes nothing. `--allow-empty` beside the full run is accepted and never waives a required stage.

The stages are: `backend-tests`, which runs the `verify.tests` shell command from the consumer root before the model builds (10-minute timeout); `model-check`, which builds the project model and fails on any open blocking finding, including `withheld-proof-missing` and `withheld-execution-missing` for money-risk calculation or refusal rules; `sync-check`, which fails on any `sync-drift` finding; and `persistence-compat`, which runs the persistence lane against the configured harness.

`withheld-proofs` runs the `verify.withheld` shell command to execute held-back proofs under `.litespec/proof/withheld/` (5-minute timeout). `scenario-probes` runs the scenario probes when the base address is set and probes exist. `adversarial-probes` replays the probes through the three matrices.

`ui-audit` audits the routes of the running web UI when `--ui-url` or `verify.uiBaseUrl` is set and the project holds browser routes. `filmstrip` runs the `verify.filmstrip` command under a bounded timeout when the project file sets one. A stage whose key is absent records `skipped`, except the required factory keys above, whose absence fails the run.

`--release` (and the `release` form) is the release sign-off. It runs the full factory verification, then the persistence compatibility check, the production smoke, and the API explore walk in order, and writes the same full report with those stages appended. `--allow-empty` beside `--release` is refused with exit 2 when a prior release tag exists, because the persistence compatibility check must prove the stored snapshots of that release. An unconfigured persistence harness, production block, or base address fails its stage.

The command writes `.litespec/verify/full-report.json` with the overall `status` (`pass` or `fail`) and one entry per stage holding `name`, `status` (`pass`, `fail`, or `skipped`), `durationMs`, `blockingCount`, and `detail`. With `--format json` the command prints that report object on standard output instead of the text lines. `--base-url` overrides `verify.baseUrl` and `--ui-url` overrides `verify.uiBaseUrl` for one run. The optional `verify.ui` block names the UI audit options for the `ui-audit` stage: `states`, `storageState`, `widths`, `schemes`, and `routes`, forwarded to the `--ui` lane. A relative `storageState` or `routes` path resolves against the consumer root.

### Run Scenario Probes with Verify Probes

With `--probes`, the command loads the project model as `litespec check` does and selects every scenario carrying `probe`. With `--use-case` it runs only the probes of that use case, such as `use-case/spending.submit-expense`. When the command collects 0 probes, including a `--use-case` filter that selects none, it exits 1 and reports that the run proves nothing; `--allow-empty` passes with no probes.

Each probe names the caller in `as`, the request in `request`, and the expected response in `expect`. An omitted `as` means anonymous. The `request` names the HTTP `method`, the `path` with `{name}` placeholders resolved from `verify.values`, and the optional `body` with the same placeholders inside strings. The `expect` names the `status`, the optional `refusal` code, and the optional `fields` checks. A probe states its `method`, `path`, and expected `status` explicitly: a probe that omits any of the three is invalid, sends no request, and reports the missing field instead of applying a default.

A probe may instead carry `steps`: a list of one or more steps that run in order as one probe, each with its own `request` and `expect` and an optional per-step `as`. The steps of one probe share one signed-in session per caller, so a cookie one step sets is present on the next step of the same probe and absent from every other probe. A step may carry `save`, mapping a placeholder name to a JSON Pointer in that step response body, such as `/loanId` or `/lines/0/amount`; the captured value resolves in the path and body of every later step of the same probe.

When a pointer holds no value or a step fails, the probe stops at that step with a `probe-failed` finding. A probe with `steps` runs alone in declared order and never beside sibling probes.

A `{name}` placeholder reads `verify.values`. When `verify.valuesFrom` names a command, the command runs it once from the consumer root before the first probe, and the JSON object it prints overlays the fixed values. The command reads the base address from `--base-url`, else `verify.baseUrl`. It signs the cast person in fresh for each probe through the `verify.signIn` requests, in order, with an isolated cookie container per probe; the sign-in path names the person as `{person}` without the `person/` prefix. It follows no redirect, and against a loopback address it sends a secure session cookie back over plain http, as a browser does for localhost. Every request carries the `verify.headers`. When `verify.cleanup` is configured, it runs after all probes with `LITESPEC_BASE_URL` set, and a non-zero exit records `probe-cleanup-failed`.

The command compares the answered status with the expected status, the refusal with the problem the host answered, and each field with the response body. A refusal matches when the problem `code` equals the named code or the problem `type` ends with `/<code>`. Each field names a JSON Pointer `path` with either `equals` for the exact value or `present` for whether the path exists. A failed status, refusal, or field is a `probe-failed` finding; a host or sign-in the command cannot reach is a `probe-unreachable` finding. A probe `as` naming no cast person is a usage error reported before anything is sent.

Each finding prints as `path:line [S] [code] message`, with the scenario file, its line, and the scenario id as the subject. The command writes `.litespec/verify/report.json` with the base address, the probes run with their scenario, use case, caller, method, path, expected status, and result (`passed`, `failed`, or `unreachable`), each finding, and the run `date`. The model builder reads the report as a test run: a passed probe proves its scenario, and a passing probe records its run in the proof ledger like a passing test run.

In Claimwick, the submit-expense scenario that files a train fare carries a probe as `person/ava` posting to `/api/expenses` and expecting `201` with `/state` equal to `submitted`. A Claimwick scenario that files a receipt and then attaches it carries a two-step probe instead: the first step posts the expense as `person/ava`, expects `201`, and saves `expenseId` from `/expenseId`; the second step posts to `/api/expenses/{expenseId}/receipts` with the saved id and expects `201` with `/state` equal to `attached`.

### Replay Probes Adversarially with Verify Adversarial

With `--adversarial`, the command replays every collected probe through three hostile matrices, or only the probes of one `--use-case`.

Access replays every probe with `as` that expects 2xx with no session, and also signed in as a second cast person who holds no grant for the use case where the cast defines such a person; a 2xx reply to either caller is an `access-limit-failed` finding.

Race sends every write probe (any method but GET, HEAD, and OPTIONS) of a command use case whose `idempotency.mode` is `key` or `state` five times at once; any 5xx, or two 2xx replies with different bodies, is an `idempotency-failed` finding.

Input replays every probe with a JSON object body once per top-level property with that value JSON type swapped (text to `12345`, a number, true, or false to `"x"`, an object or array to `"x"`), and once with a 10,000-character string; a 5xx is an `input-handling-failed` finding and a 2xx to a swapped type is an `input-validation-failed` finding.

Each replay of a probe with `steps` first runs every step but the last on its own session, capturing the values each setup step saves, then applies its matrix to the final step. A setup step that fails or saves no value at a named pointer is a `probe-failed` finding and that replay sends no final step. With 0 probes the command exits 1 unless `--allow-empty` is passed. It prints each finding as `path:line [S] [code] message` and writes `.litespec/verify/adversarial.json` with the base address, the probes replayed, and the findings. In Claimwick, five parallel replays of the reimburse-expense probe, whose command carries `key` idempotency, must answer one shared body; two different success bodies are `idempotency-failed`.

### Check Stored Snapshots with Verify Persistence

With `--persistence`, the command checks that every stored persistence snapshot still reads through the current serializer. It runs the persistence harness the project file names in `verify.persistence.command` from the consumer root through the platform shell with `record <folder>` or `check <folder>`, once per release folder on a check. Snapshots live at `.litespec/proof/persistence-snapshots/<release>/<name>.json`, one folder per release. Without `--record` the command checks every release folder; with `--record --release <name>` it records the snapshots of one release, creating the folder first.

The harness prints one JSON object per line with the snapshot file, whether it reads, and why not: `{"file": "<relative snapshot path>", "status": "ok" | "failed", "message": "<reason>"}`. A failed line is a `snapshot-read-failed` finding, and a release folder with no snapshot is a `snapshot-missing` finding. A check run with no release folder at all is also a `snapshot-missing` finding and exits 1, because it proves nothing; `--allow-empty` passes such a run. `--record` is not affected. A project file that states no `verify.persistence.command` is a usage error. The command writes its findings as a JSON report to `.litespec/verify/persistence-compat.json`. In Claimwick, after the team changes how the expense stores its amount, the check reports the v1 expense snapshot as incompatible until the converter that reads the earlier shape is added.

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

After a boot, the down command `docker compose -f <compose> --env-file <envFile> down -v` always runs, also after a failure. The command writes one JSON report to `.litespec/verify/production-smoke.json` with the probed address and the findings. For a Claimwick expense host whose readiness body lists `"stubAdapters": ["mail"]`, the smoke exits 1 and names the `mail` adapter.

### Audit Running Routes with Verify UI

With `--ui`, the command runs the runtime health sweep over each route of a running application in a browser and reports the defects the rendered pages show: uncaught page exceptions, console errors, and failed same-origin requests; critical and serious `axe-core` accessibility violations; and structural invariants on every route state, including exactly one visible `h1`, zero horizontal overflow, zero card-in-card nesting, zero leaked raw text, a document language matching the expected locale, `Escape` closing open dialogs and sheets with scroll unlock and focus restore, and no unintended inner vertical scrollbar.

A fourth group measures the rendered layout against the composition contract with eleven route health codes, including `command-missing`, `state-missing`, `frame-left-edge-drift`, `text-too-small`, `target-too-small`, `spacing-off-scale`, `chrome-doubled`, `fact-repeated`, `primary-action-count`, `command-zone`, and `card-row-height`. The level of a route-health code, the visible-focus sensor (`visibleFocus`), and the axe-core sensor (`axeCore`) reads from `ui.verification.checks` in the project file; a project cannot lower a blocking code below the level the table states.

Regions and layout primitives carry `data-region`, an offered command carries `data-command` with its use case identifier, and the root of each page state carries `data-state`. The audit visits each state a screen record declares at the first width and scheme with `litespec-state=<state>` added to the address. A check that cannot read a page, because it marks no command or no state, is written as a note in `route-suite.json` and is never counted as passed.

Without `--routes`, the routes come from the screen records, with each route parameter filled in order from the screen record `routeParameters`, the cast page `routeParameters`, `verify.values` and `verify.valuesFrom`, and matching cast entries. A route whose parameter no value fills is skipped, and the audit warns on stderr naming the screen, the route, and the parameter. With `--routes`, the routes come from the named YAML or JSON file instead, a list of entries with a `path` and an optional `name`.

Each route loads at each width with each scheme emulated, so the defaults visit every route four times: widths 390 and 1440 pixels, viewport height 844 pixels at phone widths (480 pixels or less) and 900 pixels above them, schemes light and dark. `--states` repeats the sweep once per application state (`anonymous`, `authenticated`, `no-workspace`), and `--storage-state` takes a Playwright storage state file.

Each finding carries a code, the subject (the screen id, or the routes file name), and one present-tense fact, with the widths that showed it merged into one entry. `audit.json` in the output folder holds the base URL, the routes, the widths, the schemes, every finding, and the screenshot file names, which follow the pattern `{route}--{scheme}--{width}.png`, with the root route named `home`.

The audit also writes `route-suite.json` under the project `paths.checkResults` folder (`.litespec/proof/checks/` by default), holding `check`, `passed`, and `value` as `schemas/check-result.schema.yaml` states it. `passed` is true when the audit reports no findings across every route it visited; `--fail-on none` keeps the exit code zero but still records `passed` false when findings exist. The model check reads the file like any other check result, so a passing audit run measures every requirement naming `route-suite`.

### Walk a Running API with Verify Explore

With `--explore`, the command walks a running API from its OpenAPI document and reports server faults. The walk lists every operation the document holds except the OpenAPI document and health routes, which it never calls. It skips the deny list: by default nothing that deletes, signs out, or erases, which is every DELETE operation, every path holding `delete`, and every path holding `sign-out`, `signout`, `logout`, `log-out`, `erase`, or `erasure`. Each `--deny` adds one entry: a method, or `*` for every method, and a path substring, or `*` for every path. `--allow-delete` lifts the delete entries and walks DELETE operations and paths holding `delete`; the sign-out and erasure entries stay.

Without `--openapi`, the document comes from `/openapi/v1.json` under the base URL. With `--openapi`, it comes from the named source instead: a file when a file exists at that path, an absolute URL when the value is one, or a path under the base URL otherwise. The walk calls a base URL whose host is loopback only (`localhost`, `127.x.x.x`, or `::1`); any other host needs `--allow-remote`. Each call sends the `--header` headers and the `--cookie-file` cookies, one `name=value` cookie per line, sent as one `Cookie` header.

The walk makes valid-looking calls from the listed operations, reuses ids from earlier responses so later calls address real records, and reports every fault with its step number, which replays the call from the seed. The fault kinds are `server-error` (the call answered 5xx), `client-format` (the call answered 4xx with a body that is not problem details), and `timeout` (the call timed out after 30 seconds).

The command prints one line per fault, then the fault count and the report paths. `explore.json` in the output folder holds the base URL, the OpenAPI source, the seed, the calls, the operations listed, the skipped routes, the calls per status, and every fault with its request body, response excerpt, and problem detail; `explore.md` beside it reports the same run grouped by operation.

## Arguments

| Argument | Required | Effect |
|:---|:---|:---|
| `full` | alternative to `--full` | Runs the full factory verification stages in order. |
| `release` | alternative to `--release` | Runs the full factory verification, then the persistence check, production smoke, and API explore walk. |

## Options

| Option | Default | Effect |
|:---|:---|:---|
| `--root <consumer>` | the working directory | The folder to start from. The command uses the first folder at or above it that holds `.litespec/project.yaml`. |
| `--probes` | off | Runs only the scenario probes against the running product. |
| `--adversarial` | off | Replays the probes through the access, race, and input matrices. Beside the full run it is accepted and records the adversarial stage the full run already runs. |
| `--persistence` | off | Checks every stored snapshot through the configured harness, or records one release with `--record --release <name>`. |
| `--production` | off | Boots the production containers and probes them, or with `--base-url` probes the already-running host and boots nothing. |
| `--ui` | off | Runs the browser route audit of the running web UI. |
| `--explore` | off | Walks a running API from its OpenAPI document and reports server faults. |
| `--full` | off | Runs every verification stage in order. The default form with no lane flag does the same. |
| `--factory` | off | Accepted beside `--full`. Full verification is factory verification by default, so this flag changes nothing. |
| `--release` | off | Release sign-off: the full factory run, then the persistence check, production smoke, and API explore walk. `--allow-empty` is refused when a prior release tag exists. |
| `--base-url <url>` | `verify.baseUrl` | The API host address. The probes, persistence, production, and explore lanes use it; the full run uses it for the probe stages. |
| `--ui-url <url>` | `verify.uiBaseUrl` | Only the full run reads it. The web UI host address the `ui-audit` stage opens. |
| `--use-case <id>` | every probe | With `--probes` or `--adversarial`: run only the probes of this use case, such as `use-case/spending.submit-expense`. |
| `--allow-empty` | off | Passes when no probes (or, for `--persistence`, no release folder) are collected. Beside the full run it never waives a required stage. |
| `--record` | off | With `--persistence`: records the snapshots of one release instead of checking them. Needs `--release`. |
| `--release <name>` | none | With `--persistence --record`: the release folder the record writes, under `.litespec/proof/persistence-snapshots/`. |
| `--concurrency <n>` | half the processor count, between 4 and 16 | The number of browser routes the UI audit audits at one time. |
| `--format json` | text lines | Only the full run reads it. Prints the full report object as JSON on standard output. |
| `--openapi <path-or-url>` | `/openapi/v1.json` | With `--explore`: the OpenAPI document, a file, an absolute URL, or a path under the base URL. |
| `--steps <n>` | `200` | With `--explore`: how many calls the walk makes. |
| `--seed <n>` | `1` | With `--explore`: the seed that replays the same calls. |
| `--header "Name: value"` | none | With `--explore`: a request header sent on every call. Repeat for each header. |
| `--cookie-file <file>` | none | With `--explore`: a file with one `name=value` cookie per line, sent as the `Cookie` header. |
| `--deny <method> <path-pattern>` | the safe list | With `--explore`: a method and a path pattern the walk never calls. Repeat for each entry. |
| `--out <dir>` | `.litespec/explore` in the working directory | With `--explore`: the folder receiving `explore.md` and `explore.json`. With `--ui`: the folder receiving the screenshots and `audit.json`. |
| `--allow-delete` | off | With `--explore`: walk DELETE operations and paths holding `delete`. |
| `--allow-remote` | off | With `--explore`: walk a base URL that is not loopback. |
| `--routes <file>` | the screen records | With `--ui`: a YAML or JSON file listing the routes, entries with a `path` and an optional `name`. |
| `--widths <list>` | `390,1440` | With `--ui`: comma list of viewport widths in pixels. |
| `--schemes <list>` | `light,dark` | With `--ui`: comma list of `light` and `dark`, run through color-scheme emulation. |
| `--states <list>` | none | With `--ui`: comma list of `anonymous`, `authenticated`, and `no-workspace`; runs one pass per state. |
| `--storage-state <file>` | none | With `--ui`: a Playwright storage state file for signed-in pages. |
| `--fail-on <mode>` | `blocking` | With `--ui`: `blocking` exits 1 on any finding, `none` always passes the exit code. |
| `--browser <path>` | the installed browser | With `--ui`: the browser executable to audit with; without it, the installed Chrome, then Edge, then Chromium. |
| `--help` | off | Prints the usage text and exits 0. |

## Exit Codes

| Code | Meaning |
|:--|:--|
| `0` | Every probe passed, every snapshot read, the production smoke and explore walk raised no finding, the UI audit reported no finding (or `--fail-on none`), or with the full run every stage that ran passed. |
| `1` | A probe failed, the host could not be reached, 0 probes were collected without `--allow-empty`, a snapshot is incompatible, the smoke raised a finding, a 5xx was found by the walk, the UI audit reported a finding with `--fail-on blocking`, or with the full run any stage failed. |
| `2` | The arguments are wrong, the root holds no project file, a record file does not parse, a probe names no cast person, no base address is set, a skip flag is passed, or a lane configuration value is invalid. |

## Examples

Run the full factory verification for the Claimwick consumer and read the stage results in `.litespec/verify/full-report.json`:

```bash
litespec verify --root ../consumer
litespec verify --full --root ../consumer --format json
```

Run the release sign-off: the full factory run, then the persistence compatibility check, the production smoke, and the API explore walk:

```bash
litespec verify --release --root ../consumer
```

Run only the submit-expense probes, or every probe against another host:

```bash
litespec verify --probes --root ../consumer --use-case use-case/spending.submit-expense
litespec verify --probes --root ../consumer --base-url http://localhost:5001
```

Replay the probes through the hostile matrices:

```bash
litespec verify --adversarial --root ../consumer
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

Audit every screen route of the running application:

```bash
litespec verify --ui --root ../consumer --base-url http://localhost:4173
```

Walk the local API with the defaults, and replay a reported fault from its seed:

```bash
litespec verify --explore --base-url http://localhost:5000
litespec verify --explore --base-url http://localhost:5000 --seed 7 --steps 50
```

## Underneath

The command opens the consumer through the same root walk `litespec check` uses and builds the project model. The probe lanes collect the scenario records holding `probe`, check each `as` against the cast `people` ids before sending anything, sign the cast person in with an isolated cookie container for each probe, resolve each request through the shared resolver, and evaluate the response with the shared evaluator. The model builder reads the written probe report through the probe run reader beside the TRX and JUnit readers. The full run executes its stages through the same lane implementations and writes `.litespec/verify/full-report.json` from the stage results it collected; a failed stage does not stop the later stages. Nothing beneath this command is separately runnable.
