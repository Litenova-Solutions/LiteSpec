# Initialize Consumer

## Name

`litespec init` starts a consumer repository from a preset: a ready-made selection of shape, stacks, frontends, and layer claims. The `records` preset claims Intent and Behavior only, with no stacks.

## Synopsis

```bash
litespec init --preset <name> --size <small|large> [--install <tool|standalone>] [--root <path>] [--name <project>] [--persistence <marten|efcore|efcore-postgresql>] [--bootstrap] [--help]
```

## Description

Run this command once in an empty folder, then validate the new project with `litespec check` and write its derived files with `litespec sync`.

It writes `.litespec/project.yaml` into the consumer root with `schemaVersion: 2`: it reads the consumer template and the named preset from the release the tool carries, overlays the preset shape, stacks, frontends, and layers, then writes the project size, the name, and `reviewedLiteSpecVersion: 7.0.0`. The project file holds no target list: `litespec sync` derives every target from the name, stacks, persistence pair, selected extensions, and frontends.

When a preset lists no stacks or no frontends, the project file has neither: a server project without a frontend omits `frontends`. The command refuses to overwrite an existing project file.

Two presets ship with the release:

| Preset | Shape | Stacks | Frontend | Layers |
|:---|:---|:---|:---|:---|
| `dotnet-svelte` | `server` | `dotnet`, `svelte` | `web` at `apps/web` on `svelte` | `intent`, `behavior`, `implementation`, `proof` |
| `records` | `records-only` | none | none | `intent`, `behavior` |

The `records` preset claims `intent` and `behavior` in `layers` and lists no stacks and no frontends. Every other preset keeps the layers of the template, which claims all four. Every written project file validates against `schemas/litespec-project.schema.yaml`. With `--bootstrap`, the starter follows the persistence pair: `marten` copies the `dotnet-svelte` starter, `efcore` copies `dotnet-svelte-efcore`, and `efcore-postgresql` copies `dotnet-svelte-efcore-postgresql` from `templates/bootstrap/<starter>/` of the carried release.

Beyond the project file, the command copies the starting agent context, the glossary at `.litespec/glossary.yaml`, and the cast at `.litespec/cast.yaml`, and writes `.litespec/.gitignore` listing the generated `model/`, `book/`, `verify/`, `audit/`, and `explore/` folders. Files that already exist are left alone.

For a preset that writes the consumer scaffold, it also writes the UI quality requirements of the consumer preset, one folder each under `.litespec/intent/requirements/<name>/`: `ui-text-contrast`, `ui-control-boundary`, `ui-focus-indicator`, and `ui-chart-series`, which the token limit checks measure, plus `ui-reflow` and `ui-target-size`, which the rendered-page audit measures. Each names a constraint or goal the project cites, with the measure and target its check proves.

A fresh `AGENTS.md` carries the single `<!-- generated:litespec -->` region for the new project, under 60 lines. `litespec sync` owns that region afterwards and keeps it current with `.agents/rules/`; no second generated region exists. When an existing `AGENTS.md` holds no region, the command inserts one after its first heading, or at the end when it holds no heading. Text outside the region is never touched, and an existing region is left for `litespec sync` to rewrite.

`--install` states how the project installs the CLI, as the [Install the CLI](../guide/install-the-cli.md) guide describes. With `tool`, the default, the command writes `.config/dotnet-tools.json` pinning the `LiteSpec.Cli` tool at the release, unless a tool manifest already exists, and the agent context runs the CLI as `dotnet litespec <command>`. With `standalone`, the project runs the native binary from the GitHub release as `litespec <command>`: no tool manifest is written, and `reviewedLiteSpecVersion` alone pins the release for the install scripts in the project root to read.

`--persistence` selects the closed .NET persistence pair for a preset with a .NET backend: `marten`, the default, pairs PostgreSQL with Marten, `efcore` pairs SQLite with EF Core, and `efcore-postgresql` pairs PostgreSQL with EF Core. The pair is written under `stackConfig.dotnet.persistence` as `provider` and `orm` (`postgresql` with `marten`, `sqlite` with `efcore`, or `postgresql` with `efcore`). Any other provider and ORM pair fails schema validation and fails loudly at sync time. The option is refused for the `records` preset.

With `--bootstrap`, valid only with a preset that carries a runnable starter, the command also copies the starter from `templates/bootstrap/<starter>/` in the carried release into the root after writing the project file, and runs `litespec sync` to generate the derived code files. It fills four tokens in file contents and in path segments: `__PROJECT__` with the project name, `__NAMESPACE__` with the PascalCase name with letters and digits only (`Team Expenses` becomes `TeamExpenses`), `__SCOPE__` with the lowercase package scope (`team-expenses`), and `__GAP_EXPIRES_ON__` with the date 90 days after the run. The starter gap waiver for the runs a fresh project has not made yet expires on that date, so a new project has 90 days to run its gates and record the first passing proofs.

Binary files are copied unchanged. The template file `.litespec/project.bootstrap.yaml` is not copied: its top-level keys are merged into the written project file after filling the tokens. The command checks every bootstrap target before writing anything and refuses with exit code 1 when any target file already exists; `--bootstrap` with another preset is a usage error.

A newly bootstrapped project then passes `litespec sync --check` and `litespec check` with no drift once its first sync has run.

## Arguments

None.

## Options

| Option | Default | Effect |
|:---|:---|:---|
| `--preset <name>` | required | Selects the preset: `dotnet-svelte` or `records`. |
| `--size <size>` | required | Sets the project size: `small` or `large`. |
| `--install <install>` | `tool` | States how the project installs the CLI: `tool`, a local .NET tool pinned in `.config/dotnet-tools.json`, or `standalone`, the native binary from the GitHub release. |
| `--root <path>` | the working directory | Selects the folder to write into. The command uses this folder as written, with no walk-up. |
| `--name <project>` | the root folder's name | Sets the project name. |
| `--persistence <pair>` | `marten` | Selects the persistence pair: `marten` (PostgreSQL with Marten), `efcore` (SQLite with EF Core), or `efcore-postgresql` (PostgreSQL with EF Core). Valid only with a preset that has a .NET backend. |
| `--bootstrap` | off | Copies the runnable starter of the preset from the carried release into the root, then runs `litespec sync`. |
| `--help` | off | Prints the synopsis, the options, and the exit codes, then exits zero. |

## Exit Codes

| Code | Meaning |
|:--|:--|
| `0` | The project file was written. |
| `1` | The release holds no readable template, preset, scaffold file, bootstrap file, or version, or a bootstrap target file already exists. |
| `2` | The root folder is missing or invalid, the project file already exists, the preset, size, install, or persistence value is invalid, `--bootstrap` names a preset with no starter, or an option is unknown, repeated, or empty. A usage error is reported before `--help` is honored. |

## Examples

Start a small Svelte consumer in a new folder:

```bash
litespec init --preset dotnet-svelte --size small --root ./shop
```

Start a small Svelte consumer that runs the standalone binary, with no .NET tool manifest:

```bash
litespec init --preset dotnet-svelte --size small --install standalone --root ./shop
```

Start a small records-only project with no stacks:

```bash
litespec init --preset records --size small --root ./shop
```

Start a small consumer on the EF Core persistence pair:

```bash
litespec init --preset dotnet-svelte --size small --persistence efcore --root ./shop
```

Start a small consumer on the PostgreSQL EF Core persistence pair:

```bash
litespec init --preset dotnet-svelte --size small --persistence efcore-postgresql --root ./shop
```

Start a small consumer with the runnable starter:

```bash
litespec init --preset dotnet-svelte --size small --name "Team Expenses" --bootstrap
```

## Underneath

The command merges `templates/consumer/project.yaml` with `templates/presets/<name>.yaml` from the release the tool carries and writes the result. The scaffold files come from `templates/consumer/`: the agent context as `AGENTS.md` with the `generated:litespec` region, the glossary as `.litespec/glossary.yaml`, and the cast as `.litespec/cast.yaml`. The command writes `.litespec/.gitignore` with literal content listing the generated `model/`, `book/`, `verify/`, `audit/`, and `explore/` folders. A tool install adds `.config/dotnet-tools.json`.

With `--bootstrap`, the starter copies come from `templates/bootstrap/<starter>/`, with the four tokens filled in contents and path segments, binary files passed through unchanged, and `.litespec/project.bootstrap.yaml` merged into the written project file instead of copied. `litespec sync` then generates the derived code, the `AGENTS.md` region, and `.agents/rules/`. Nothing beneath this command is separately runnable. Validate the written file with `litespec check`.
