# Validate Standards

## Name

`litespec-maintain validate` checks the LiteSpec repository against its own authoring contract.

## Synopsis

```bash
litespec-maintain validate [--root <path>] [--format json] [--verbose] [--help]
```

## Description

This command gates the repository: every page, template, and identifier under `docs/` passes through it. It checks page contracts and section order, one-obligation Standards and Convention blocks, provision identity, inline verification lines, the page type definitions against the generated page type file and the region tables, normative-language placement, strength and wording agreement, heading capitalization, and ASCII prose. It also checks internal links, manifest paths, extension declarations, and the generated tables.

Citations stay inside what each file may name. A page may cite only a finding code the finding code table holds, a template under `templates/`, and a record of the Claimwick example. A `Checked by` line naming `litespec check` must name a finding code, and a template under `templates/` may cite only a provision the index holds.

A required Statement carries the capitalized obligation word or its negation, while an advisory Statement carries neither. A provision with Strength default holds a Default line.

A page under `docs/` counts as indexed when following links from `docs/README.md` reaches it. Generated pages are exempt, as is a record's explanation file beside its record, which the record reaches.

Analyzer parity is exact across the descriptor sources, the shipped release list, the analyzer README tables, and one page per diagnostic under `docs/analyzers/rules/`: each page states the descriptor category and severity, each rule is listed in the rule pages index through a link to its page or a table entry, and a missing descriptor source, rule pages folder, page, or index entry, a misnamed file in the rule pages folder, an orphan page, or a differing statement reports `ANALYZER_METADATA_DRIFT`.

Decision links resolve after the clean reset: a decision `basedOn` or `supersedes` entry, a cited decision, and each provision Rationale citation name a record the repository holds, so zero broken decision links remain (`RECORD_UNKNOWN_REFERENCE`, `RECORD_DECISION_UNCITED`).

Bootstrap parity has zero exemptions for both templates: the trimmed `schemaVersion: 2` shape with no obsolete sync knob, sealed generated health files in their architectural homes with no module `Generated/` folder and no retired bare module file name, an `AGENTS.md` of fewer than 60 lines with `.agents/rules/` only, and the closed test layout on `xunit.v3` and `AwesomeAssertions` report `BOOTSTRAP_CONTRACT_DRIFT` when they differ, and a missing template folder, Modules folder, `AGENTS.md`, or tests folder reports the same code.

Checked share is recomputed over all provisions, and a standards page that declares Standards or Conventions sections holds a checked-share row even at zero provisions, reported as `PROVISION_PAGE_UNLISTED` when the row is absent.

A named product example outside the Claimwick example and the library product example reports `EXAMPLE_PRODUCT_UNKNOWN`.

Run it after changing any page, any template, or any authoring rule.

## Arguments

None.

## Options

| Option | Default | Effect |
|:---|:---|:---|
| `--root <path>` | the LiteSpec checkout | Selects the LiteSpec repository to read. |
| `--format json` | off | Writes one JSON object on standard output instead of human-readable lines, with `tool`, `root`, `ok`, and an `errors` array whose entries carry `file`, `line`, `code`, and `message`. |
| `--verbose` | off | Prints per-phase timings to standard error. |
| `--help` | off | Prints the synopsis, the options, and the exit codes, then exits zero. |

## Exit Codes

| Code | Meaning |
|:--|:--|
| `0` | Every authoring check passed. |
| `1` | At least one check reported a defect. |
| `2` | The usage is invalid, or an input file is unreadable. |

## Examples

Validate the repository from its root:

```bash
litespec-maintain validate
```

Validate another checkout and write the result as JSON:

```bash
litespec-maintain validate --root ../standards --format json
```

## Underneath

The analyzer metadata checks live in `AnalyzerMetadataValidator.cs` and the bootstrap contract checks in `BootstrapContractValidator.cs`, both under `apps/maintain/src/LiteSpec.Maintain/Validate/Repository/`.

One part is separately runnable: the generated-file comparison. It reports a stale provision index, provision data, finding code table, record folder table, or manifest pin table, the condition this command reports as `PROVISIONS_STALE`:

```bash
litespec-maintain provisions --check
```

The remaining checks have no separate entry point; they run only as part of this command.
