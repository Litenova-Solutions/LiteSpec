# Record Commands

## Name

`litespec record` works with the record files of a consumer: `record new` scaffolds a record file and reserves its identifier, `record rename` renames an identifier and rewrites every link to it, `record query` prints a record or lists records, `record edges` prints the links between modules, and `record rules` lists the provisions that govern a path or record.

## Synopsis

```bash
litespec record new <type> <id> [--root <path>] [--help]
litespec record new <document-style> <name> [--root <path>]
litespec record new requirement <feature>.<name> [--root <path>]
litespec record new requirement <name> [--root <path>]
litespec record new rule <home>.<name> [--root <path>]
litespec record new setting <module>.<name> [--root <path>]
litespec record new domain-event <aggregate>.<name> [--root <path>]
litespec record new feature <problem>.<name> [--root <path>]
litespec record new decision <name> [--root <path>]
litespec record new result <use-case-id> <name> --outcome success|refusal [--code <code>] [--root <path>]
litespec record new use-case <id> --kind command|query [--root <path>]
litespec record new scenario <use-case-id> <name> --result <result-id> [--root <path>]
litespec record new entry <page-id> <type> <name> [--root <path>]
litespec record rename <old> <new> [--move] [--root <path>] [--help]
litespec record query [--root <consumer>] <id>
litespec record query [--root <consumer>] --search <text>
litespec record query [--root <consumer>] --list <type> [--module <module>]
litespec record edges [--root <consumer>] [--module <module>]
litespec record rules [--root <consumer>] <path or record id> [--full] [--all]
litespec record rules [--root <consumer>] --since <ref>
litespec record rules [--root <consumer>] <provision id or page id>
```

## Description

Run `record new` before writing any new record, as `litespec/core/model#scaffold-pages-and-reserve-identifiers` states. Run `record rename` for every identifier rename, as `litespec/core/model#rewrite-every-link-on-a-rename` states, and never rename by moving the file by hand. Run `record rules <path>` before editing a file, following `litespec/core/agent#load-applicable-provisions-before-editing`, and answer each judgment provision `record rules --since <base>` lists before reporting done.

### Create a Record with Record New

From the template for its type, `record new` creates one record file with every field of its type already present as a placeholder, and reserves the identifier before any prose exists. That reservation keeps two authors working in parallel from minting the same identifier twice: whoever creates second learns of the clash at creation and picks another name.

`<type>` names the record type or page style, such as `reaction`, `job`, or `use-case`, and `<id>` gives the `home.name` part of the identifier, such as `spending.send-approver-reminder-on-expense-submitted`. The full identifier is `<type>/<id>`. An identifier a record already carries is refused.

The record lands in its own folder named for it, as `<name>/<name>.yaml`, and the command writes this folder layout only. The YAML record holds the full specification and `litespec book` renders the human views from the records. An explanation file `<name>.md` beside the record is an optional human note, and the command writes one only for the article types `research` and `decision`. Each type has its home: a reaction under `.litespec/behavior/modules/<module>/reactions/<name>/`, a job under `.litespec/behavior/modules/<module>/jobs/<name>/`, a notification under `.litespec/behavior/modules/<module>/notifications/<name>/`, a read model under `.litespec/behavior/modules/<module>/read-models/<name>/`, a module event under `.litespec/behavior/modules/<module>/aggregates/<aggregates>/module-events/<name>/`, and a decision under `.litespec/intent/decisions/<number>-<name>/`.

A module is declared only in Behavior, so its file is `.litespec/behavior/modules/<module>/module.yaml`; an aggregate file is `.litespec/behavior/modules/<module>/aggregates/<aggregate>/aggregate.yaml`. A use-case folder starts under `.litespec/behavior/modules/<module>/use-cases/<name>/`; move it under its aggregate `use-cases/` folder once the use case names one.

A rule, a setting, and a domain event each get their own folder. `record new rule <home>.<name>` writes `.litespec/behavior/modules/<module>/aggregates/<aggregates>/rules/<name>/<name>.yaml` when the home names an aggregate, `.litespec/behavior/modules/<module>/rules/<name>/<name>.yaml` when it names a module, and `.litespec/behavior/rules/<name>/<name>.yaml` when it names neither. `record new setting <module>.<name>` writes `.litespec/behavior/modules/<module>/settings/<name>/<name>.yaml`. `record new domain-event <aggregate>.<name>` writes `.litespec/behavior/modules/<module>/aggregates/<aggregates>/domain-events/<name>/<name>.yaml`. Write the aggregate or module record first so the tool can find its folder. None of these forms writes an explanation file beside the record.

Record and explanation share one Title Case title, such as `Decided Within Five Days`, written to the record YAML `title` and, for an article type, to the H1 of its explanation file. For a document style, the command writes the `.md` document from its template.

A requirement under a feature is scaffolded with `record new requirement <feature>.<name>`: its own named record in the feature `requirements/` folder, `.litespec/intent/problems/<problem>/features/<feature>/requirements/<name>/<name>.yaml`, with identifier `requirement/<feature>.<name>` and its title filled. The feature record must exist first. A feature is scaffolded with `record new feature <problem>.<name>` at `.litespec/intent/problems/<problem>/features/<name>/<name>.yaml`, with identifier `feature/<name>`; the problem record must exist first. A product-level requirement is scaffolded with `record new requirement <name>` at `.litespec/intent/requirements/<name>/<name>.yaml`, with identifier `requirement/<name>`. Neither form writes an explanation file beside the record.

`record new decision` takes only the kebab-case `<name>`. The number comes from the one decision sequence, so decision numbers stay unique without coordination: the full identifier is `decision/<number>-<name>`, written as `.litespec/intent/decisions/<number>-<name>/<number>-<name>.yaml` with its explanation file beside it. Before writing, the command prints the provisions whose statement matches the words of the name, so you follow a choice the standard already makes instead of recording it again.

`record new result` and `record new scenario` append one entry to a use-case file `records` list instead of scaffolding a file. The entry lands in house order: successes first, then refusals in precedence order, then scenarios. The entry id builds from the use case name as `result/<use-case>.<name>` or `scenario/<use-case>.<name>`. `--code` carries `<module>.<reason>`; it is required for a refusal, and on a success it becomes the first of `codes`. `--result` names the scenario result, written or derived. A duplicate id and an unknown use case are both refused.

`record new entry` appends one permission entry to a permission file `records` list instead of scaffolding a file. `<page-id>` is the file consumer-relative path, since permission files carry no record identifier, and the file must be a permission set. The entry id is `permission/<name>`, the entry lands last with every required field filled from its template, and the file is written back in canonical form. A requirement is no list entry: `record new entry` takes no `requirement`.

A release record starts from `templates/consumer/release-record.md`. Copy it to `.litespec/releases/<date>.md` and fill every placeholder: the source commit and artifact reference, the included flows, use cases, and extensions, the evidence results, and the operating readiness a release record holds.

### Rename a Record with Record Rename

Both arguments of `record rename` are full record identifiers, such as `use-case/lending.borrow-copy`. The command refuses a new identifier a record already carries, and an old identifier no record carries.

Without `--move`, the record keeps its level and its owner folder. A named record own folder takes the new name, so the folder name always equals the record file stem, and the record file and its explanation file take that stem inside it. The folder moves whole, carrying every supporting file the record folder holds. Use cases under an aggregate stay in that aggregate `use-cases/` folder, an aggregate stays in its module `aggregates/` folder with its use cases, and a requirement stays in its feature `requirements/` folder. A feature folder moves whole with its requirement folders, and every requirement identifier of the feature takes the new feature name. Renaming a problem carries its `features/` folder with it.

A new identifier that names another owner, such as a use case under a different module or a requirement under a different feature, is refused without `--move`. With `--move`, the record moves to the folder that owner holds. An aggregate carries the use cases in its folder with it, while a use case moves alone into its new owner `use-cases/` folder.

Every destination is checked before anything moves, and the command refuses when a folder or file already exists. When a move fails part way, the error is reported and nothing is rolled back. The record fields are updated, and every citation of the old identifier is rewritten in record files, explanation files, documents, and the code marks that name it. Record files are written back in canonical form.

### Query a Record with Record Query and Record Edges

`record query <id>` prints one record with its links in both directions, showing its identifier and its folder path. Agents use it to load a record context. For a `step/<flow>.<act>` id it prints the step `title`, `statement`, and `failure` fields and branches, the screens and use cases serving it, the requirements it carries with the use cases fulfilling them, and for each serving or fulfilling record the code files whose marks name it and the tests proving its scenarios. Its completion block carries the stage with three counts, `inScope`, `parked`, and `total`: `heldBy` lists only the in-scope records holding the stage back, and `parkedBy` lists each parked record with the waiver parking it and its `expiresOn`.

For a `process/<module>.<name>` id, `record query` prints the process with its trigger, correlation key, participants, steps, and completion command, as the record states them. With `--search <text>`, it lists the written records and flow steps whose identifier, title, summary, or statement holds the text, case-insensitive, one line each with identifier, title, and path; an exact identifier match comes first, then other identifier matches, then title, summary, and statement matches, each group by identifier. With `--list <type>`, it lists every written record of the type, one line each with identifier, title, and path, by identifier, or only those of one module with `--module <module>`. With `--search` or `--list`, no match prints nothing and exits 0. An unknown list type or module name is a usage error.

`record edges` prints the written record links between modules, per module: the outgoing and incoming counts with counts per link kind and per other module, then every pair of modules that link each other both ways. With `--module <module>` it prints only that module with the mutual pairs it belongs to. It reads the built model only and writes nothing.

### List Governing Provisions with Record Rules

`record rules` lists the provisions that govern a path, a record identifier, a change set, or one provision or page identifier, filtered to the record layers the project claims in `layers` in `.litespec/project.yaml`.

The command works out the target stack, concern, and artifact, and returns only the provisions that fit: a layer of `any` or a claimed layer, and, for Implementation and Proof, a trace of `yes` or a layer the project claims with `litespec`. The target is a file or folder path under the consumer root, or a record identifier such as `use-case/spending.submit-expense`. To look up the standard itself, pass a provision identifier or a page identifier such as `litespec/backend/application`. For a path, the command reads the file marks `implements`, `follows`, and `proves`, in XML, attribute, typed-constant, and `proves()` call form.

When the target is a use case, reaction, job, or process record id, or a code file implementing one, a contract card prints first, one card per record in file order. The card names the record, then states one line per contract item: the kind and access, each input field with its type and whether it is required, each output field with its group, each result with its outcome and, for a refusal, its code and sentence, the raised events, the read and written records, each effect with its timing, the rules it computes by, and each scenario title.

A reaction prints its trigger and outcomes where a use case prints results and raised events. A process card prints its trigger with its correlation key, its participants, one line per step with the command it runs and the steps it waits for, its completion command, and each scenario title.

A provision applies when its scope meets the target. An artifact-scoped provision matches the target artifact and each marked record of its artifact. A page-scope provision, one without an artifact, matches the target layer.

A provision with a `when` condition needs its condition met by the marked record on a code path. The conditions are `query` for a use case with kind `query`, `command` for kind `command`, `upload` for a use case taking a file from the caller, `document-number` for a use case issuing a legal document number, and `erasure` for a use case or job erasing personal data.

Two further conditions are `cross-module` for a use case, reaction, or job declaring a `queries` edge to another module public query or a `commands` edge to another module public command, and `audit-adoption` for the decision the audit extension selection names in its `decision` field. `project` meets no record, so a project provision never returns on a code path.

A marked provision identifier always comes back. Project conventions print beside the LiteSpec provisions when their scope glob matches the path, or their scope vocabulary matches the target stack, concern, and artifact. A live waiver takes the place of the provision its `waives` names; an expired waiver changes nothing. For a code target, provisions matched only through a marked record collapse to one line per record naming the counts; a record path or record ID still prints them in full, each conditional provision with its condition shown.

`record rules --since <ref>` gathers every file changed since the git revision and returns the union with duplicates removed, ordered by how many changed files each provision governs, most first. Tool-checked provisions are left out, and what prints is a report skeleton: one line per judgment provision with its file count, its Reviewed for question, and an empty `How judged:` line.

`record rules <provision-id>` prints one provision in full: strength, statement, rationale, example, Reviewed for or Checked by, and page. `record rules <page-id>` prints the page provision list. Both read the carried provisions file, so both work offline.

A project that claims only `intent` and `behavior` gets no provisions for a code path, and the command prints why. A record identifier and a record file still return the provisions about records. For a code target, a `Decided:` group prints before the provisions, listing each decision the file follows with its `choice` and `reopenedWhen`, then each waiver covering a provision in the result with its `reason` and, for a gap, its `expiresOn`. When the target names a screen, a `Screen:` card prints before the Decided group, naming the screen record, its file, its job, its archetype, and its route, then one line per offered use case with the route that serves it.

Without `--full`, the provisions print in two parts after the card. First come the judgment provisions that match the file kind or its record, as statements grouped in strength order: Required, Defaults, Advisory, then Patterns, each with its identifier, statement, and reasons. Then the checked provisions collapse into one line naming their count and the command that lists them. With `--all`, they print under `Checked by a tool:` instead, one line per provision with its finding codes and analyzer IDs. The concern-wide provisions stay out of the default output; with `--all` they print by identifier only under `Concern-wide:`. With `--full`, every returned provision prints as a statement grouped by strength, with rationale and example under each item and no shortening.

The layer is read from the layout: the top folder of the module, one of `Domain`, `Application`, `Ports`, `Infrastructure`, or `WebApi`, with `Contracts`, `Notifications`, `ExternalSystems`, and `ReadModels` read under their parent layer. A frontend route, module, or frame maps to its frontend layer, a test file to tests, a record file to records, and an operations file to operations. The artifact is read from the file role suffix, its folder, and the records it marks. The result holds only provisions on pages the consumer stacks, shape, and selected extensions apply, minus the provisions a selected extension replaces.

## Arguments

| Argument | Meaning |
|:---|:---|
| `<type>` | For `record new`: the record type or page style to scaffold; for `entry`, the entry type to append. |
| `<id>` | For `record new`: the `home.name` part of the identifier to reserve. For `record query`: the full record identifier to print. |
| `<old>` and `<new>` | For `record rename`: the full identifier the record carries today, and the full identifier it takes. |
| `<use-case-id>` | For `record new result` and `record new scenario`: the use case holding the new entry, with or without the `use-case/` prefix. |
| `<page-id>` | For `record new entry`: the owning permission file consumer-relative path. |
| `<name>` | For `decision`, `result`, `scenario`, and `entry`: the kebab-case name of the new record or entry. |
| `<path or record id>` | For `record rules`: the file, folder, or record identifier to list provisions for, or a provision id or page id. |

## Options

| Option | Default | Effect |
|:---|:---|:---|
| `--root <path>` | the working directory | The folder to start from. The command uses the first folder at or above it that holds `.litespec/project.yaml`. |
| `--kind command` or `query` | `command` | For `record new use-case`: whether the file is written from the command template or the query template. |
| `--outcome success` or `refusal` | none | For `record new result`: whether the entry ends in success or refusal. |
| `--code <code>` | none | For `record new result`: the refusal code as `<module>.<reason>`; required for a refusal, the first of `codes` on a success. |
| `--result <result-id>` | none | For `record new scenario`: the written or derived result the scenario ends in. |
| `--move` | off | For `record rename`: accepts a new identifier that names another owner and moves the record into the folder that owner holds. |
| `--search <text>` | off | Only `record query` reads it. Lists records and flow steps whose identifier, title, summary, or statement holds the text. |
| `--list <type>` | off | Only `record query` reads it. Lists every written record of the type, ordered by identifier. |
| `--module <module>` | off | Only `record query --list` and `record edges` read it. Lists only the records of that module, or only that module edges and mutual pairs. |
| `--full` | off | Only `record rules` reads it. Prints every returned provision with rationale and example, instead of the checked and concern-wide shortening. |
| `--all` | off | Only `record rules` reads it. Prints each checked provision with its finding codes and analyzer IDs, and the concern-wide provisions by identifier. |
| `--since <ref>` | off | Only `record rules` reads it. Prints the report skeleton over the files changed since the git revision, instead of one target. |
| `--help` | off | Prints the synopsis, the options, and the exit codes, then exits zero. |

## Exit Codes

| Code | Meaning |
|:--|:--|
| `0` | The record was created, renamed, queried, or listed; the provisions are listed; or `record query --search` or `--list` matched nothing. |
| `1` | The records cannot be read, a release template is missing, `record query` found no record with the id, `record rules` matched no target, or a rename destination already exists or could not be made. |
| `2` | The root or project file is missing or invalid, an identifier is taken or carried by no record, an owner change lacks `--move`, a use case, file, type, module, or option is unknown or invalid, or the `--since` revision matches no commit. |

## Examples

Scaffold a reaction and reserve its identifier:

```bash
litespec record new reaction spending.send-approver-reminder-on-expense-submitted
```

Scaffold a decision with the next number:

```bash
litespec record new decision receipt-kept-once
```

Append a refusal result to the cancel-order page:

```bash
litespec record new result use-case/orders.cancel-order already-shipped --code orders.already-shipped --outcome refusal
```

Rename a use case and rewrite every citation together:

```bash
litespec record rename use-case/lending.borrow-copy use-case/lending.lend-copy
```

Move a use case to the module that now owns it:

```bash
litespec record rename use-case/lending.borrow-copy use-case/billing.borrow-copy --move
```

Print one record with its links, find records by text, and list one type:

```bash
litespec record query --root ../consumer use-case/orders.cancel-order
litespec record query --root ../consumer --search "receipt threshold"
litespec record query --root ../consumer --list use-case --module spending
```

Report the links between modules:

```bash
litespec record edges --root ../consumer
```

List the provisions that govern a handler before editing it:

```bash
litespec record rules --root ../consumer apps/api/src/Modules/Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs
```

## Underneath

The record file for `record new` comes from `templates/consumer/<type>.yaml` in the release the tool carries; a use case reads `use-case-command.yaml` or `use-case-query.yaml` by its `--kind`. It opens with a marker line naming its template, and `litespec check` reports `template-value-unchanged` for a scaffold that keeps a placeholder the template shipped. The `result`, `scenario`, and `entry` forms read the owning file instead and write one entry into its `records` list in canonical form. The `decision` path allocates the next number from the one decision sequence and prints matching provisions in identifier order before writing.

`record query` and `record edges` read the built project model: every record with its identifier, folder path, and resolved links, plus the computed `implements`, `calls`, and `proves` links. `record rules` reads the provisions, with each provision layer, trace, and verification mark, from the generated `docs/reference/provisions.json` in the carried release when it exists, and parses the standards pages themselves otherwise, so it works with or without the generated file. Project conventions come from `.litespec/governance/conventions/` and waiver records from the waivers folders under `.litespec/governance/`. Nothing beneath this command is separately runnable. Validate a written record with `litespec check` before committing it.


