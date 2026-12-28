# Check

## Name

`litespec check` runs the full closed-world static gate over a consumer: schema, graph, placement whitelists, sync freshness, waivers, and traceability. With `--review` it reports the prose findings a person weighs.

## Synopsis

```bash
litespec check [--root <consumer>] [--format json] [--release] [--since <ref>] [--changed [<ref>]] [--module <module>] [--only-paths <paths...>] [--record-proof] [--strict] [--verbose] [--help]
litespec check --review [--root <consumer>] [--intent] [--format json]
```

## Description

The command builds the project model from the written records, the code, the routes, the tests, and the latest test run, and reports every finding with its level, code, message, path, and line. Every finding carries a code, a level, an outcome, a message, a path, a line, and a subject. It runs only the findings of the layers the project claims in `layers`, in both the model checks and the consumer pass over the project file, the record pages, the glossary, and the controlled UI, so one command and one CI step check the whole consumer.

It reports `toolchain-drift` when the tool manifest, the analyzer reference, and the running CLI name different LiteSpec builds. When the installed release differs from the release the project reviewed, the `release-drift` finding prints before every other finding: it names both releases and the command that installs the reviewed one, because every finding after it may not apply.

In text, `check` lists every finding in full, the open blocking findings first, then one line per finding code with its count and level, ordered by level (G, then S) and then by count, and then the totals line. With `--format json`, it writes one JSON object: the `findings` array holds every finding the run shows, and the `covered` array holds every finding a live waiver covers.

| Field | Holds |
|:---|:---|
| `code` | The finding code, such as `record-invalid`. |
| `level` | The finding level: G, S, R, or A. |
| `outcome` | What the run does with the finding: `blocking` when it fails the run, `reported` when it prints and the run passes, and `covered` when a live waiver covers it. |
| `reason` | `unchanged` when `--since` reported a finding already present at `<ref>`, and `null` otherwise. |
| `message` | What is wrong, in one sentence. |
| `path` | The path of the finding, relative to the consumer root. |
| `line` | The line number of the finding, counting from one. |
| `subject` | The identifier of the record the finding is about, and `null` when the finding concerns no record. |

When a live waiver covers a finding, the finding is reported as covered and the run exits zero. A waiver on a use case also covers the findings about the scenarios and results the use case holds. An expired waiver fails the check. Every code is tabulated on the [finding codes](../reference/finding-codes.md) page: its check level, its record layer, its trace, the extension that adds it, its meaning, and its fix.

With `--release`, `reader-missing` blocks for a claimed layer. With `--since <ref>`, the command checks the tree at `<ref>` and the working tree, and blocks every finding present now and absent at `<ref>`. Findings match by code, subject identifier, and message, never by line. When the base tree cannot be built or checked, every finding blocks and the output says why. The run also reports every client-breaking contract change since `<ref>` as a `contract-break` finding of level S, which always blocks at the level that runs it: a removed result, a removed refusal code, and a changed integration event.

With `--changed [<ref>]`, the command scopes the checks that read a changed-file scope to the working tree diff against the base plus untracked files; `--changed` alone reads against `HEAD`. With `--module <module>`, the command prints only the findings on the records and files of that module, the exit code follows those findings alone, and only that module backend projects are read. With `--only-paths <paths...>`, the command reports only the findings on the named paths and their records, and the exit code follows those findings alone, so parallel workers check only their owned slice. The two scopes combine.

`check` writes nothing to the repository, except with `--record-proof`, which writes `.litespec/proof/proofs.json` from the run. Continuous integration runs the check with `--record-proof` on the pull request head, after the test run in the same job, so a merged pull request carries fresh proofs. With `--verbose`, the run lists every rejected shape behind each schema error instead of the selected one, and prints collection timings in text mode.

### Review Prose Findings with Check Review

With `--review`, the command reports the level R findings the check sets aside: prose quality only a person can weigh, such as a missing summary, a vague word, a leaked refusal code, or a banned marketing or stilted phrase in a machine-read field. It prints in the same shape as `check`, with the same counts and totals, and it always exits zero: its findings never block, and agents are not asked to clear them.

Pass `--intent` beside `--review` to print only the advisory intent provenance findings, which `--format json` also includes under `intentProvenance`. Each advisory names one record by `id`, `file`, and `reason`, is level A, and never blocks. The review flags a `research/*` record with no date and no external source or observation citation, a `problem/*`, `goal/*`, or `feature/*` record with no link to or from any behavior record, and a `decision/*` record with no rationale and no alternatives that no code mark and no record cites.

## Arguments

None.

## Options

| Option | Default | Effect |
|:---|:---|:---|
| `--root <consumer>` | the working directory | Selects the consumer repository to read. The command uses the first folder at or above it that holds `.litespec/project.yaml`. |
| `--format <name>` | human lines | Accepts `json`: one JSON object holding the `findings` and `covered` arrays (and `intentProvenance` on `--review`). |
| `--review` | off | Reports only the level R prose findings, and with `--intent` only the advisory intent provenance findings. Always exits zero. |
| `--intent` | off | Only `--review` reads it. Prints only the advisory intent provenance findings and exits 0. |
| `--strict` | off | Promotes review-level design smells to blocking level G findings. |
| `--release` | off | Makes `reader-missing` block for a claimed layer. |
| `--since <ref>` | off | Checks the tree at `<ref>` and the working tree, and blocks every finding present now and absent at `<ref>`. |
| `--changed [<ref>]` | `HEAD` when present | Scopes the checks that read a changed-file scope to the files changed against the base, plus untracked files. |
| `--module <module>` | off | Reports only the findings on the records and files of the module, and reads only that module backend projects. |
| `--only-paths <paths...>` | off | Reports only the findings on the named paths and their records. Paths resolve under the consumer root. |
| `--record-proof` | off | Writes `.litespec/proof/proofs.json` from the run, holding for each scenario the run commit and the outcome of the last passing run. |
| `--verbose` | off | Lists every rejected shape behind each schema error instead of the selected one, and prints collection timings. |
| `--help` | off | Prints the usage text and exits 0. |

## Exit Codes

| Code | Meaning |
|:--|:--|
| `0` | No open blocking finding and a complete inspection, or `--review` finished (it always exits 0). |
| `1` | An open blocking finding or an expired waiver. |
| `2` | The arguments are wrong, the root holds no project record, the `--since` revision matches no commit, or a record file does not parse. |
| `3` | No open blocking finding but the inspection was incomplete: a reader was missing, so some level S findings report without blocking. The last line prints `inspection incomplete: reader for <frontend> missing, <N> findings not blocking`, one clause per frontend. |

## Examples

Check the model and read the findings from another program:

```bash
litespec check --root ../consumer --format json
```

Review the prose quality a person weighs, or pass `--intent` for the intent provenance advisories:

```bash
litespec check --review --root ../consumer
litespec check --review --intent --root ../consumer
```

Check only one module, or only the owned paths of one worker slice:

```bash
litespec check --root ../consumer --module spending
litespec check --root ../consumer --only-paths .litespec/behavior/modules/spending apps/api/src/Modules/Claimwick.Spending
```

Block every finding the change introduced since the main branch, and check for release with a missing reader blocking:

```bash
litespec check --root ../consumer --since main
litespec check --root ../consumer --release
```

Check the model and record the proof for the merge:

```bash
litespec check --root ../consumer --record-proof
```

## Underneath

The model holds every record with its identifier, its folder path, and its resolved links, and names the code, screens, tests, and test runs it read. Computed states such as `coded`, `verified`, `stale`, and `reachable` are never written on a record. A proof is fresh when its run commit is HEAD, or when every path changed since the run commit is a record or documentation path; otherwise the proof is `stale`. Only `check --record-proof` writes `.litespec/proof/proofs.json`; a check without the flag reads it.

Every check has a level. G reads records only and always blocks. S reads code through a stack reader: it blocks where the reader that produced the finding is qualified, and reports otherwise. R reads prose quality a person weighs: `check --review` reports it, and it never blocks. A reader qualifies when it ran and its handshake matched. The .NET Roslyn reader stays qualified, and a finding no reader produced, a record finding, is qualified. A missing or mismatched frontend reader produces the single `reader-missing` finding for that frontend instead of passing silently.

Every finding code also states the record layer it governs and whether it ties that layer to the records. A code runs when its layer is `any` or a layer the project claims, and a code in the Implementation or Proof layer also needs its trace to be `yes`, or the project to claim that layer with `litespec`. A `--since` base is read through an archive (`git archive`) into a temporary folder, which is removed after the check. Nothing beneath this command is separately runnable.
