# UI Registry Commands

## Name

`litespec ui registry` lists, shows, adds, diffs, and upgrades UI Registry items offline: `list` names every item, `show <name>` prints one item page, `add <name>` copies the named item and every item it depends on into the consumer project, `diff [<name>]` compares the copied files with the copies this release carries, and `upgrade [<name>]` fast-forwards copied files that carry no local edits.

## Synopsis

```bash
litespec ui registry list [--root <folder>] [--format json|text] [--help]
litespec ui registry show <name> [--root <folder>] [--help]
litespec ui registry add <name> [--root <folder>] [--frontend <name>] [--force] [--format json|text] [--help]
litespec ui registry diff [<name>] [--all] [--root <folder>] [--frontend <name>] [--format json|text] [--help]
litespec ui registry upgrade [<name>] [--root <folder>] [--frontend <name>] [--format json|text] [--help]
litespec ui registry --help
```

## Description

The command reads the UI Registry this LiteSpec release carries, with no network access, and manages its items in the project Svelte frontends. The published item documents under `https://litespec.dev/7.0.0/r/` carry CORS headers and list each internal dependency as an absolute URL, so a browser or tool on another origin can fetch them directly; the command itself reads the release-pinned copy and writes no network request.

`list` names every UI Registry item with its regions and archetypes. `show` prints one item usage contract and provenance, including its page. `show` and `list` accept `--root` and otherwise ignore it. An extension can own UI Registry items: `list` and `show` name the extension of each item it owns.

`add` copies the named item together with every UI Registry item it depends on, transitively, in dependency order, and lists the upstream primitives and npm packages the consumer still has to add. It installs no package. It writes nothing when a file of the named item already holds different content, and names each such file. A file of a dependency with local edits does not stop the install: `add` writes the remaining files, skips that file, and lists every skipped file at the end; `--force` overwrites it instead. In `--format json`, `add` lists `added`, `unchanged`, `updated`, `skippedLocallyModified`, `needsPrimitives`, and `needsPackages`.

An item whose extension the project does not select installs nothing: `add`, `diff <name>`, and `upgrade <name>` refuse an item whose extension is absent from `selectedExtensions` in `.litespec/project.yaml`, with exit code 1. The refusal names the extension, its page, and the selection to add. `add` refuses a closure that reaches such an item before it writes any file, and `diff` without a name checks only the items the project may install.

`diff` compares the copied files with the copies this release carries. Without a name it compares only the items the lock file records; with `--all` it compares every applicable UI Registry item, and `--all` cannot combine with an item name. `upgrade` overwrites a copied file only when its on-disk hash still equals the hash recorded in `.litespec/ui-registry.lock.yaml`, leaving a file with local edits unchanged and printing how to compare and merge it. `upgrade` without a name upgrades every item the lock file records.

`add` and `upgrade` record the files they write in `.litespec/ui-registry.lock.yaml` with the SHA-256 hash of this release copy of each file. `--frontend <name>` selects the Svelte frontend, by the name `.litespec/project.yaml` declares, whose folder receives the copied files; it defaults to the first Svelte frontend the project declares, or to `--root` when it declares none.

## Arguments

| Argument | Required | Effect |
|:---|:---|:---|
| `<name>` | for `show` and `add` | The UI Registry item name, such as `litespec-data-table`. `diff` and `upgrade` without a name act on the items the lock file records. |
| `list`, `show`, `add`, `diff`, `upgrade` | one of the five | The registry operation to run. |

## Options

| Option | Default | Effect |
|:---|:---|:---|
| `--root <folder>` | the working directory | The consumer folder that holds `.litespec/project.yaml` and `.litespec/ui-registry.lock.yaml`. `list` and `show` accept it and otherwise ignore it. |
| `--frontend <name>` | the first Svelte frontend, or `--root` | `add`, `diff`, and `upgrade` only: the Svelte frontend whose folder receives the copied files. |
| `--all` | off | `diff` only: compare every applicable UI Registry item instead of only the recorded items. Cannot combine with an item name. |
| `--force` | off | `add` only: overwrite a dependency file with local edits instead of skipping it. |
| `--format <format>` | `text` | `text` or `json`. `add` in json lists the added, unchanged, updated, skipped, and needed package names. |
| `--help` | off | Prints the usage text and exits 0. |

## Exit Codes

| Code | Meaning |
|:--|:--|
| `0` | The operation succeeded. |
| `1` | A file differs or is absent, a UI Registry item file is missing from this release, a file of the named item already holds different content, the lock file cannot be read or written, or an item belongs to an extension the project does not select. |
| `2` | The options are invalid or combined wrongly, or the item is unknown. |

## Examples

List every UI Registry item of this release:

```bash
litespec ui registry list
```

Show one item page:

```bash
litespec ui registry show litespec-data-table
```

Add an item with every item it depends on:

```bash
litespec ui registry add litespec-data-table --root ../consumer
```

Compare the recorded items with this release, then upgrade the ones without local edits:

```bash
litespec ui registry diff --root ../consumer
litespec ui registry upgrade --root ../consumer
```

## Underneath

The command reads `registry/registry.json` from the release the tool carries, the same index the published `/r/index.json` document serves. Each item document lists its internal `registryDependencies` as absolute URLs under `https://litespec.dev/7.0.0/r/`, so an installer resolves each dependency with one fetch. `add` records each written file hash in `.litespec/ui-registry.lock.yaml`, and `diff` and `upgrade` compare on-disk hashes with the hashes the lock file recorded. Nothing beneath this command is separately runnable.
