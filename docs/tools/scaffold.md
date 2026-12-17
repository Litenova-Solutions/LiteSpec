# Scaffold

## Name

`litespec scaffold` writes the code files of one use case from its record, into the folders the .NET pack states, the test files for a use case, reaction, job, or process, the orchestrator of one process from its record, or the starting route of one screen from its record.

## Synopsis

```bash
litespec scaffold <use-case-id> [--root <consumer>] [--diff] [--no-tests]
litespec scaffold reaction/<module>.<name> [--root <consumer>] [--diff] [--no-tests]
litespec scaffold job/<module>.<name> [--root <consumer>] [--diff] [--no-tests]
litespec scaffold process/<module>.<name> [--root <consumer>] [--diff] [--no-tests]
litespec scaffold screen/<id> [--root <consumer>] [--diff]
```

## Description

The command reads the built project model and writes normal, single-file, non-partial C# files for the one named use case. Names follow the record id: `use-case/books.post-entry` becomes `PostEntryCommand` in `Application/UseCases/{Aggregates}/PostEntry/Inputs/`, with its result in `Outputs/` and its pipeline definitions in `Definitions/`; a module-level use case takes the `Module` segment in `Application/UseCases/Module/{UseCase}/`. An existing file is never overwritten: it is skipped and listed. The command creates the folder for each file it writes when that folder does not exist.

For the use case the command writes the command or query message, its handler, a validator for a command with structural input rules, the result, and one definition file each for authorization, audit, tenancy and idempotency, filled from the record: the access grant, audit, tenant and idempotency fields. A concern the record does not state still gets its definition file, with an explicit exemption or none declaration.

A message with more than six fields takes init properties instead of a wide positional record. When a web entry point reaches the use case, it also writes the endpoint with its request and response models. A query with no output groups gets an empty result, and a command with no outputs gets a result carrying the aggregate identity.

Unless `--no-tests` is passed, the command also writes `{UseCase}ScenarioTests.cs` in `{Product}.Application.Tests/{Module}/{Aggregates}/{UseCase}/` or `{Module}/{UseCase}/`, and `{UseCase}HttpTests.cs` in `{Product}.WebApi.Tests/{Module}/{Aggregates}/{UseCase}/` when a web entry point reaches the use case. Both test files hold `ScenarioRunner` steps, `// Arrange`, `// Act`, and `// Assert` comments, `AwesomeAssertions` assertions, `<proves>` marks, and one PascalCase scenario-slug method for every scenario the record declares.

With `reaction/<module>.<name>`, the command writes `{Action}On{Fact}ReactionTests.cs` under `{Product}.Application.Tests/{Module}/Reactions/On{Fact}/`, unless `--no-tests` is passed. The file holds `ScenarioRunner` steps, `// Arrange`, `// Act`, and `// Assert` comments, `AwesomeAssertions` assertions, `<proves>` marks, and one PascalCase scenario-slug method for every scenario the reaction declares.

With `job/<module>.<name>`, the command writes `{Job}JobTests.cs` under `{Product}.Application.Tests/{Module}/Jobs/{Job}/`, unless `--no-tests` is passed. The file holds `ScenarioRunner` steps, `// Arrange`, `// Act`, and `// Assert` comments, `AwesomeAssertions` assertions, `<proves>` marks, and one PascalCase scenario-slug method for every scenario the job declares.

The definition files are starting copies. A consumer that configures the `pipeline-definitions` sync target regenerates the authorization, audit, tenancy and idempotency definitions from the record with `litespec sync` (see [Sync](sync.md)), so a later record change updates the declarations; a generated definitions file is never hand-edited.

Scaffolded files carry the `#facet` marks their record determines: pipeline definitions carry `#authorization`, `#audit`, `#tenancy`, `#idempotency`, and `#hold`; validators carry `#validation`; message and transport models carry `#inputs`, `#outputs`, `#request`, `#route`, `#query-string`, and `#response`; state and selection types carry `#state`, `#schedule`, and `#selection`. The dead `view.ts` mark is no longer emitted.

With `process/<module>.<name>`, the command writes the orchestrator of one process under the driving module's `Application/Processes/` folder: the orchestrator class driving the record steps through the saga contract, with one saga step per record step. Each step sends its participant public command and reports done, and the orchestrator sends the completion command last. The driving module needs a project under `stackConfig.dotnet.modules`; without one the command names the module and writes nothing, as it does for a use case without a project. When a step, the completion, the trigger, or the correlation key names nothing the records hold, the command names it and writes nothing.

Unless `--no-tests` is passed, `process/<module>.<name>` also writes `{Process}ProcessTests.cs` under `{Product}.Application.Tests/{Module}/Processes/{Process}/`. The file holds `ScenarioRunner` steps, `// Arrange`, `// Act`, and `// Assert` comments, `AwesomeAssertions` assertions, `<proves>` marks, and one PascalCase scenario-slug method for every scenario the process declares.

With `screen/<id>`, the command writes the page template that the screen's archetype maps to, filled from the screen's record. The `screen/` prefix is optional: a bare id that names a screen record scaffolds that screen. The template is the `template` the screen's contract in `screen-contracts.generated.ts` names: `ListPage` for `list`, `FormPage` for `form`, and `PageFrame` for `custom` or for a screen with no archetype. The command prints the template name as `Template: <name>` and writes the route file at `src/routes/<route>/+page.svelte`.

The route imports only that template, reads its contract from `screens["<screen id>"]`, and passes the entry point formats when the template takes them. The labels hold the screen title, the column, filter, fact, field, section and step names written as words (`submittedAt` becomes `Submitted at`), the state copy for each state the screen declares, and the page commands labelled by their use case titles. A form, wizard, workbench or settings route fills each route-bound field from the route parameter it names. The fill goes into the submitted values of the command the field belongs to, and the route draws no control for the field.

The data the page draws stays as typed empty constants, with a comment that names the query that fills it, so the route holds no sample data. A Claimwick expense list therefore starts with `ListPage`, its six columns and its `Submit Expense` command, and an empty row list.

The labels are English words so that the route type-checks before any dictionary entry exists; a project that reads its words through `readerWords()` moves them into its locale dictionaries and passes `words.current.screens["<screen-name>"]` as the labels, as the [Read Route Words in the Reader's Language](../packs/svelte/data.md#read-route-words-in-the-readers-language) convention states.

The command refuses a screen whose route it cannot draw. It names the gap and writes nothing when the screen states no route, when its entry point declares no money and moment formats, or when its archetype needs a query or command the record does not offer: a list without a row identity, a detail or workbench without a read of one record, a form or wizard without a submitted command, or a report without a report query. It never overwrites an existing file.

The bodies are minimal: a command handler loads the aggregate, calls the act named after the use case verb, and stages it per [Application Layer](../packs/dotnet/application.md), and the command prints the aggregate act it expects. The files compile once that act exists.

Rendering is deterministic: files order by layer and concern, so two runs write byte-identical files. With `--diff` the command writes nothing and prints each file it would create with its full content, one `---` header line per file.

When a record file does not parse, the command writes nothing, names each invalid file, and exits 2, so a scaffolded file is never quietly short. When the use case id lists no use case, the reaction id lists no reaction, the job id lists no job, the process id lists no process, or the consumer declares no module project for the module, the command writes nothing and exits 1.

## Arguments

| Argument | Required | Effect |
|:---|:---|:---|
| `<use-case-id>` | yes | The use case to scaffold, with or without the `use-case/` prefix. |
| `reaction/<module>.<name>` | yes | The reaction whose test file to write, with or without the `reaction/` prefix when the id names a reaction. |
| `job/<module>.<name>` | yes | The job whose test file to write, with or without the `job/` prefix when the id names a job. |
| `process/<module>.<name>` | yes | The process whose orchestrator and test file to write. |
| `screen/<id>` | yes | The screen whose starting route to write, with or without the `screen/` prefix. |

## Options

| Option | Default | Effect |
|:---|:---|:---|
| `--root <consumer>` | the working directory | The folder to start from. The command uses the first folder at or above it that holds `.litespec/project.yaml`. |
| `--diff` | off | Writes nothing, prints each file it would create with its full content, and exits 0. |
| `--no-tests` | off | Skips generating test files when scaffolding a use case, reaction, job, or process. |
| `--help` | off | Prints the usage text and exits 0. |

## Exit Codes

| Code | Meaning |
|:--|:--|
| `0` | The files are written, or `--diff` printed the files it would create. A second run skips every file and exits 0. |
| `1` | The target names no use case, reaction, job, process or screen, the consumer declares no module project for the module, a step names no command use case, a screen cannot be drawn from its record (including a screen whose archetype no UI Registry item maps to a default page template), or a file cannot be written. |
| `2` | The arguments are wrong, the root holds no project file, or a record file does not parse. |

## Examples

Scaffold one use case from its record:

```bash
litespec scaffold use-case/lending.borrow-copy --root ../consumer
```

Print the files a scaffold would create, without writing:

```bash
litespec scaffold use-case/lending.borrow-copy --root ../consumer --diff
```

Scaffold one use case and its scenario and HTTP test files from its record. The library example names the module `library`:

```bash
litespec scaffold use-case/library.borrow-copy --root ../consumer
```

Scaffold one use case without its test files:

```bash
litespec scaffold use-case/lending.borrow-copy --root ../consumer --no-tests
```

Scaffold the test file of one reaction from its record:

```bash
litespec scaffold reaction/spending.schedule-payout --root ../consumer
```

Scaffold the test file of one job from its record:

```bash
litespec scaffold job/spending.expire-pending-approvals --root ../consumer
```

Scaffold one process orchestrator and its test file from its record. The driving module needs a project under `stackConfig.dotnet.modules`:

```bash
litespec scaffold process/closure.account-closure --root ../consumer
```

Scaffold the starting route of one screen:

```bash
litespec scaffold screen/claimwick-app.expense-decision --root ../consumer
```

## Underneath

The command opens the consumer through the same root walk `litespec model check` uses, builds the project model, and renders the one use case or screen in memory. Nothing beneath this command is separately runnable.
