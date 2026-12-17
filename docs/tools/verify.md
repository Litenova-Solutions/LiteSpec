# Verify

## Name

`litespec verify` runs every scenario probe against the running product and reports each failed expectation. With `--full` it runs the whole verification chain in stage order and writes one report for the run. With `--release` it runs the release sign-off: the full factory verification, then the persistence compatibility check, the production smoke, and the API explore walk.

## Synopsis

```bash
litespec verify [--root <consumer>] [--base-url <url>] [--use-case <id>] [--allow-empty]
litespec verify --adversarial [--root <consumer>] [--base-url <url>] [--use-case <id>] [--allow-empty]
litespec verify --full [--root <consumer>] [--base-url <url>] [--ui-url <url>] [--concurrency <n>] [--adversarial] [--allow-empty] [--factory] [--skip-ui] [--skip-filmstrip] [--skip-tests] [--skip-persistence] [--skip-withheld] [--format json]
litespec verify full [--root <consumer>] [--base-url <url>] [--ui-url <url>] [--concurrency <n>] [--adversarial] [--allow-empty] [--factory] [--skip-ui] [--skip-filmstrip] [--skip-tests] [--skip-persistence] [--skip-withheld] [--format json]
litespec verify --release [--root <consumer>] [--base-url <url>] [--ui-url <url>] [--concurrency <n>] [--format json]
litespec verify release [--root <consumer>] [--base-url <url>] [--ui-url <url>] [--concurrency <n>] [--format json]
```

## Description

The command loads the project model as `litespec model check` does and selects every scenario carrying `probe`. With `--use-case` it runs only the probes of that use case, such as `use-case/spending.submit-expense`.

Each probe names the caller in `as`, the request in `request`, and the expected response in `expect`. An omitted `as` means anonymous. The `request` names the HTTP `method`, the `path` with `{name}` placeholders resolved from `verify.values`, and the optional `body` with the same placeholders inside strings. The `expect` names the `status`, the optional `refusal` code, and the optional `fields` checks.

A probe may instead carry `steps`: a list of one or more steps that run in order as one probe. Each step names its own `request` and `expect`, and may name its own `as` to override the probe caller for that step; a step without `as` inherits the probe caller. The steps of one probe share one signed-in session per caller, so a cookie one step sets is present on the next step of the same probe and absent from every other probe.

A step may carry `save`: each entry maps a placeholder name to a JSON Pointer in that step response body, such as `/loanId` or `/lines/0/amount`. The command captures the value at that pointer and resolves the placeholder from it in the path and body of every later step of the same probe (a string substitutes as written, and a number or boolean as its JSON text). When a pointer holds no value or a step fails its expectations, the probe stops at that step with a `probe-failed` finding naming the step. A probe with `steps` runs alone in declared order and never beside sibling probes, because its steps share a session and may change host state.

The command follows no redirect. A sign-in step that answers a redirect has set its session cookie and counts as signed in, and a probe compares the answer the host gave, not the page a redirect leads to. Against a loopback address the command sends a secure session cookie back over plain http, as a browser does for localhost, so a host that marks its session cookie secure still signs in. Every sign-in and probe request carries the `verify.headers`, such as the marker header a cookie-authenticated write needs.

A `{name}` placeholder reads `verify.values`. When `verify.valuesFrom` names a command, the command runs it once from the consumer root before the first probe, and the JSON object it prints overlays the fixed values, so a probe can name the expense a fresh seed created. The command reads the base address the probes run against in the `LITESPEC_BASE_URL` environment variable, so it can create that expense through the same host. A values command that fails or prints no JSON object is one `probe-unreachable` finding that names `verify.valuesFrom` and carries the command error, every probe is unreachable, and no request is sent.

When the command collects 0 probes, including a `--use-case` filter that selects none, it exits 1 and reports that the run proves nothing. Pass `--allow-empty` to pass with no probes.

The command signs the cast person in fresh for each probe through the `verify.signIn` requests, in order, with an isolated cookie container per probe so session changes in one probe do not affect later probes. A sign-in path names the person as `{person}` without the `person/` prefix, such as `ava` for `person/ava`. An anonymous probe sends with no session. The request goes to `--base-url` when it is passed, else to `verify.baseUrl` of the project file. When `verify.cleanup` is configured, it runs after all probes complete (whether probes pass or fail) with `LITESPEC_BASE_URL` set in the environment, and a non-zero exit records `probe-cleanup-failed`.

The command compares the answered status with the expected status, the refusal with the problem the host answered, and each field with the response body. A refusal matches when the problem `code` equals the named code or the problem `type` ends with `/<code>`. Each field names a JSON Pointer `path` with either `equals` for the exact value or `present` for whether the path exists.

A failed status, refusal, or field is a `probe-failed` finding. A host or sign-in the command cannot reach is a `probe-unreachable` finding. A failing `verify.cleanup` hook is a `probe-cleanup-failed` finding. A probe `as` naming no cast person is a usage error the command reports before it sends anything.

A probe states its `method`, its `path`, and its expected `status` explicitly. A probe that omits any of the three is invalid: the command sends no request for it and reports the missing field instead of applying a default method or a default status.

The model builder checks each valid probe against its use case record and reports `probe-verb-drift` when the probe method disagrees with the HTTP method the use case declares, including a read-only probe on a mutating command; a multi-step probe satisfies the check when at least one step invokes the declared method. It reports `probe-path-unknown` when the probe path, with `{name}` placeholders and any query string normalized, matches neither the route the use case declares nor any endpoint route declared for it; a multi-step probe satisfies the check when at least one step targets such a route. A report entry with no `result` never counts as a passed probe.

In text, each finding prints as `path:line [S] [code] message`, the same shape `litespec model check` uses, with the scenario file, its line, and the scenario id as the subject. The command writes `.litespec/verify/report.json` with the base address, the probes run, and the findings. The report lists each probe with its scenario, use case, caller, method, path, expected status, and result (`passed`, `failed`, or `unreachable`), each finding with its code, message, path, line, and subject, and the run `date`.

The model builder reads the report as a test run: a passed probe proves its scenario, a failed probe fails it, and an unreachable probe is no run. A passing probe records its run in the proof ledger like a passing test run, so the proof goes stale when code outside the record paths changes.

In Claimwick, the submit-expense scenario that files a train fare carries a probe as `person/ava` posting to `/api/expenses` and expecting `201` with `/state` equal to `submitted`. The project file signs `ava` in through `GET /auth/development/{person}` at `http://localhost:5000` and fixes the expense id in `verify.values`. A Claimwick scenario that files a receipt and then attaches it carries a two-step probe instead: the first step posts the expense as `person/ava`, expects `201`, and saves `expenseId` from `/expenseId`; the second step posts to `/api/expenses/{expenseId}/receipts` with the saved id in the body and expects `201` with `/state` equal to `attached`. The saved id resolves only inside that probe, so the second step runs against the expense the first step created.

`litespec verify --adversarial` replays every scenario probe the command above collects through three hostile matrices and reports each weakness the replay exposes. With `--use-case` it replays only the probes of that use case, such as `use-case/spending.submit-expense`.

Access replays every probe with `as` that expects 2xx with no session. A 2xx reply is an `access-limit-failed` finding: the use case answers a caller it should refuse. Race sends every write probe (any method but GET, HEAD and OPTIONS) of a command use case whose `idempotency.mode` is `key` or `state` five times at once; a read probe on such a scenario reads back what the command left, so it is not raced. Any 5xx is an `idempotency-failed` finding, and so are two 2xx replies with different bodies: the repeat ran twice instead of returning one result.

Input replays every probe with a JSON object body once per top-level property with that value's JSON type swapped, and once with a 10,000-character string. Text swaps to `12345`, a number swaps to `"x"`, a true or false value swaps to `"x"`, and an object or array swaps to `"x"`. A 5xx is an `input-handling-failed` finding; a 2xx to a swapped type is an `input-validation-failed` finding. A property holding `null` does not stop the replay: it still takes part in the wrong-type variants that apply to it, and the same findings judge the answers.

Access also replays every probe that expects success signed in as a second cast person who holds no grant for the use case, where the cast defines such a person. A 2xx reply to that caller is an `access-limit-failed` finding, because the use case answers a signed-in caller its access declaration refuses. In Claimwick, a second cast person without the spending grant replaying the submit-expense probe must be refused; a `201` answer is `access-limit-failed` even though the signed-in claimant probe passes.

Each replay of a probe with `steps` first runs every step but the last one on its own session, capturing the values each setup step saves, and then applies its matrix to the final step with those values resolved. The access replay runs the final step with no session after the setup steps, the race matrix sends the final step five times at once, and the input matrix replays the setup steps fresh for each variant of the final step body. A setup step that fails its expectations or saves no value at a named pointer is a `probe-failed` finding, and that replay sends no final step.

When the command collects 0 probes it exits 1 for the same reason the plain form does, unless `--allow-empty` is passed. The command prints each finding as `path:line [S] [code] message`, the same shape `litespec verify` uses, writes `.litespec/verify/adversarial.json` with the base address, the probes replayed, and the findings, and exits 0 when no replay exposed a weakness, 1 when one did, the host could not be reached, or no probes were collected without `--allow-empty`, and 2 on the same usage errors as `litespec verify`.

In Claimwick, the submit-expense probe files a train fare as `person/ava` and expects `201`. The adversarial run replays it with no session: a `201` reply is `access-limit-failed`, because an anonymous caller files the fare. The reimburse-expense command carries `key` idempotency that returns the first result, so five parallel replays must answer one shared body, and two different success bodies are `idempotency-failed`. An `amount` of `42.5` replayed as `"x"` must be refused: a `500` answer is `input-handling-failed` and a `200` answer is `input-validation-failed`.

`litespec verify --full` runs the verification stages in a fixed order against the consumer and continues through every configured stage, so one run returns the complete failure list instead of stopping at the first failed stage. Writing `full` as the first argument after `verify` runs the same stages. `--adversarial` may accompany `--full` or `full`: the full run already includes the adversarial stage, so the flag records that stage explicitly and changes nothing else. `--allow-empty` may also accompany `--full`; a stage with nothing to run still records `skipped`, so the flag changes no stage result. Optional stages (`backend-tests`, `persistence-compat`, `withheld-proofs`) appear in the report only when the project configures them; an unconfigured project reports the six core stages.

`--factory` beside `--full` or `full` runs the same stages with no stage skipped. Any `--skip-*` flag beside `--factory` is a usage error: the command reports it and exits 2 before any stage runs. The run also fails when `verify.tests` is not configured, when the project holds money-risk calculation or refusal rules and `verify.withheld` is not configured, and when the project declares HTTP endpoints but the `scenario-probes` stage collects 0 probes; in that case the stage fails instead of recording `skipped`. A factory run therefore proves a configured test suite, an executed withheld suite where money-risk rules exist, and at least one live probe where HTTP endpoints exist, or it fails.

`--release` (and the `release` form) is the release sign-off. It runs the full factory verification with no stage skipped, then runs the persistence compatibility check, the production smoke, and the API explore walk in order, and writes the same full report with those three stages appended. No `--skip-*` flag is accepted beside `--release`: the command reports the combination and exits 2 before any stage runs. An unconfigured `verify.persistence` harness, production block, or base address fails its stage. `--allow-empty` beside `--release` is refused with exit 2 when a prior release tag exists, because the persistence compatibility check must prove the stored snapshots of that release.

1. `backend-tests` (when `verify.tests` is set): runs the `verify.tests` shell command from the consumer root before the model builds, so test result files are current for `model-check` (10-minute timeout; `--skip-tests` records `skipped`).
2. `model-check`: builds the project model and collects the model findings; any open blocking finding fails the stage, including `withheld-proof-missing` (level S, Proof layer) when a money-risk calculation or refusal rule has no held-back proof citing it under `.litespec/proof/withheld/`, and `withheld-execution-missing` (level S, Proof layer) when a project with money-risk calculation or refusal rules holds no configured or executed withheld proof suite or no structured withheld cases.
3. `sync-check`: builds the sync plan and checks the synced files; any `sync-drift` finding fails the stage.
4. `persistence-compat` (when `verify.persistence` is set): runs `litespec verify persistence-compat` against the configured persistence harness (`--skip-persistence` records `skipped`).
5. `withheld-proofs` (when `verify.withheld` is set): runs the `verify.withheld` shell command from the consumer root to execute held-back proofs under `.litespec/proof/withheld/` (5-minute timeout; `--skip-withheld` records `skipped`).
6. `scenario-probes`: runs the scenario probes against `--base-url` or `verify.baseUrl` when the address is set and probes exist; with no probes the stage records `skipped` with that reason, and an unreachable host or a failed probe fails it.
7. `adversarial-probes`: replays the probes through the access, race, and input matrices when the base address is set and probes exist.
8. `ui-audit`: audits the routes of the running web UI in a browser when `--ui-url` or `verify.uiBaseUrl` is set and the project holds browser routes; `--skip-ui` records the stage `skipped`.
9. `filmstrip`: runs the `verify.filmstrip` command from the consumer root under a bounded timeout when the project file sets one; `--skip-filmstrip` records the stage `skipped`.

The command writes `.litespec/verify/full-report.json` with the overall `status` (`pass` or `fail`) and one entry per stage holding `name`, `status` (`pass`, `fail`, or `skipped`), `durationMs`, `blockingCount`, and `detail`. With `--format json` the command prints that report object on standard output instead of the text lines.

The project file sets the two full-verification keys beside the probe address: `verify.uiBaseUrl` names the web UI host the `ui-audit` stage opens, and `--ui-url` overrides it for one run. `verify.filmstrip` names the shell command the `filmstrip` stage runs from the consumer root to render the cast-seeded filmstrip.

Both keys are optional, and a stage whose key is absent records `skipped`. The optional `verify.ui` block names the UI audit options for the `ui-audit` stage: `states` lists the session states to audit in, `storageState` names the Playwright storage state file, `widths` lists the viewport widths in pixels, `schemes` lists the color schemes, and `routes` names a routes file. The stage forwards each set field to `litespec ui audit` as `--states`, `--storage-state`, `--widths`, `--schemes`, and `--routes`.

A relative `storageState` or `routes` path resolves against the consumer root. A parameterized screen route that no cast entry resolves is not audited: the stage prints a warning for it and records the warning count in its `detail`, instead of dropping the route silently.

In Claimwick, `verify.baseUrl` names the API host, `verify.uiBaseUrl` names the web host at `http://localhost:5173`, and `verify.filmstrip` names the command that renders the seeded expense screens, so one `--full` run checks the model, the synced files, the submit-expense probes, the adversarial replays, the expense routes in a browser, and the filmstrip, and writes every stage result to `.litespec/verify/full-report.json`.

`litespec model review --intent` prints only the intent provenance advisories for the Intent layer, and a plain `litespec model review --format json` run carries the same advisories under `intentProvenance`. Each advisory names one record by `id`, `file`, and `reason`. The advisories are level A and never block: the run exits 0 with advisories open, and no record field becomes required to satisfy them. The [Model Builder](model.md) page states the full `model review` contract.

The review flags a `research/*` record with no date (`dated` or `date`) and no external source or observation citation (`sources`, `source`, or a URL), a `problem/*`, `goal/*`, or `feature/*` record with no link to or from any behavior record (`use-case`, `screen`, `rule`, `aggregate`, or `flow`), and a `decision/*` record with no rationale and no alternatives that no code `<follows>` mark and no record cites. In Claimwick, a research record that states a fare policy with neither a cited source nor a date prints as one advisory, so the source is collected before the expense rules rely on it, and a feature no behavior record links to prints as orphaned intent until a use case, screen, rule, aggregate, or flow links to it.

## Arguments

None.

## Options

| Option | Default | Effect |
|:---|:---|:---|
| `--root <consumer>` | the working directory | The folder to start from. The command uses the first folder at or above it that holds `.litespec/project.yaml`. |
| `--base-url <url>` | `verify.baseUrl` | The API host address the probes run against. With `--full` it sets the address for the `scenario-probes` and `adversarial-probes` stages. |
| `--use-case <id>` | every probe | Run only the probes of this use case, such as `use-case/spending.submit-expense`. |
| `--adversarial` | off | Replays the probes through the access, race, and input matrices. Beside `--full` or `full` it is accepted and records the adversarial stage the full run already runs. |
| `--allow-empty` | off | Passes when no probes are collected. Without it, collecting 0 probes exits 1. Beside `--full` it is accepted; stages with nothing to run record `skipped`. |
| `--full` | off | Runs the configured stages described above in order and writes `.litespec/verify/full-report.json`, continuing through every configured stage after a failed one. The `full` form runs the same stages. |
| `--factory` | off | Only `--full` reads it. Runs the full stages with no stage skipped: it rejects any `--skip-*` flag with exit 2, and fails the run when `verify.tests` is unconfigured, when `verify.withheld` is unconfigured while money-risk rules exist, or when HTTP endpoints exist and no probes are collected. |
| `--release` | off | Release sign-off. Runs the full factory verification, then the persistence compatibility check, the production smoke, and the API explore walk in order. No `--skip-*` flag is accepted, `--allow-empty` is refused when a prior release tag exists, and an unconfigured persistence harness, production block, or base address fails its stage. The `release` form runs the same stages. |
| `--ui-url <url>` | `verify.uiBaseUrl` | Only `--full` reads it. The web UI host address the `ui-audit` stage opens, overriding `verify.uiBaseUrl` for one run. |
| `--concurrency <n>` | half the processor count, between 4 and 16 | Only `--full` reads it. The number of browser routes the `ui-audit` stage audits at one time. |
| `--skip-tests` | off | Only `--full` reads it. Records a configured `backend-tests` stage `skipped` for this run. |
| `--skip-persistence` | off | Only `--full` reads it. Records a configured `persistence-compat` stage `skipped` for this run. |
| `--skip-withheld` | off | Only `--full` reads it. Records a configured `withheld-proofs` stage `skipped` for this run. |
| `--skip-ui` | off | Only `--full` reads it. Records the `ui-audit` stage `skipped` for this run. |
| `--skip-filmstrip` | off | Only `--full` reads it. Records the `filmstrip` stage `skipped` for this run. |
| `--format json` | text lines | Only `--full` reads it. Prints the full report object as JSON on standard output. |
| `--help` | off | Prints the usage text and exits 0. |

## Exit Codes

| Code | Meaning |
|:--|:--|
| `0` | Every probe passed, or with `--full` every non-skipped stage passed. |
| `1` | A probe failed, the host could not be reached, or 0 probes were collected without `--allow-empty`, or with `--full` any stage failed. |
| `2` | The arguments are wrong, the root holds no project file, a record file does not parse, a probe names no cast person, no base address is set, a `--full` run holds an invalid configuration value, or `--factory` stands beside a `--skip-*` flag. |

## Examples

Run every probe against the address the project file names:

```bash
litespec verify --root ../consumer
```

Run only the submit-expense probes:

```bash
litespec verify --root ../consumer --use-case use-case/spending.submit-expense
```

Run every probe against another host:

```bash
litespec verify --root ../consumer --base-url http://localhost:5001
```

Run every full-verification stage for the Claimwick consumer and read the stage results in `.litespec/verify/full-report.json`:

```bash
litespec verify --full --root ../consumer
```

Run the full chain without the browser stages, and print the report as JSON for a caller that reads the result:

```bash
litespec verify --full --root ../consumer --skip-ui --skip-filmstrip --format json
```

Run every full-verification stage with none skipped. The run fails until the project file configures `verify.tests` and, while money-risk rules exist, `verify.withheld`:

```bash
litespec verify --full --factory --root ../consumer
```

Run the release sign-off for the Claimwick consumer: the full factory run, then the persistence compatibility check, the production smoke, and the API explore walk:

```bash
litespec verify --release --root ../consumer
```

Set the full-verification keys in `.litespec/project.yaml`:

```yaml
verify:
  baseUrl: http://localhost:5005
  uiBaseUrl: http://localhost:5173
  ui:
    states: [anonymous, authenticated]
    storageState: .litespec/proof/storage-state.json
    widths: [390, 1440]
    schemes: [light, dark]
    routes: routes.yaml
  filmstrip: pnpm --filter web filmstrip
```

Print only the intent provenance advisories:

```bash
litespec model review --intent --root ../consumer
```

## Underneath

The command opens the consumer through the same root walk `litespec model check` uses and builds the project model. It collects the scenario records holding `probe`, checks each `as` against the cast `people` ids before it sends anything, signs the cast person in with an isolated cookie container for each probe, resolves each request through the shared resolver, sends it with the probe's client, evaluates the response with the shared evaluator, and runs any configured `verify.cleanup` hook afterward. The resolver, the signed-in client, and the evaluator live in `Verify/Probes` as shared types, so the adversarial run replays probes through them. The model builder reads the written report through the probe run reader beside the TRX and JUnit readers, merged by the combined test-run reader.

With `--adversarial` the command skips the status, refusal, and field checks and replays each probe through the access, race, and input matrices through the same sessions and the same resolver. The race matrix reads the `idempotency.mode` of the use case each probe belongs to.

With `--full` the command runs the stages in their fixed order through the commands above: the model collection for `model-check`, the sync plan checks for `sync-check`, the probe run and the adversarial matrices for the two probe stages, the browser route audit at the stated concurrency for `ui-audit`, and the `verify.filmstrip` command under a timeout for `filmstrip`. A failed stage does not stop the later stages, and the command writes `.litespec/verify/full-report.json` from the stage results it collected. Nothing beneath this command is separately runnable.
