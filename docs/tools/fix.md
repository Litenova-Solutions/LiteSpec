# Fix

## Name

`litespec fix` applies one deterministic Roslyn codemod to consumer C# files so existing hand-written code aligns with `litespec sync` output shapes.

## Synopsis

```bash
litespec fix --messages-to-init|--split-validators|--partialize-repositories|--extract-audit-hooks [--root <consumer>] [--module <module>] [--dry-run] [--help]
```

## Description

Reach for `litespec fix` when migrating hand-written C# code in an existing consumer onto generated `sync` shapes without rewriting every call site or companion file by hand. Each invocation runs exactly one mode across the declared .NET roots (`modules`, `webapi`, `worker`, `kernel`, `platform`, and `tests` for `--messages-to-init`), skipping `bin/`, `obj/`, `.git/`, `.litespec/`, `*.generated.cs`, and `*.g.cs` files.

The four modes are:

- `--messages-to-init`: rewrites positional message and result record constructions (such as `new SubmitExpenseCommand(a, b)`) into object initializers (`new SubmitExpenseCommand { ... }`) across source and test roots, matching `recordStyle: init-properties` on `use-case-messages`.
- `--split-validators`: moves custom `ValidateAsync` checks into `partial void ValidateAdditional` companions and deletes structural checks that generated `validators` render.
- `--partialize-repositories`: adds `partial` to concrete repository classes, renames each class and its `.cs` file to match the configured `sync` `classPrefix` (defaulting to `Marten` or `EfCore`), and deletes standard CRUD methods whose bodies match the generated repository patterns.
- `--extract-audit-hooks`: moves inline `_audit.WithProperty` calls out of command handlers into `partial void ConfigureAudit` companion files named `<Handler>.ConfigureAudit.cs`.

Pass `--module <module>` to restrict the scan to one module folder, and pass `--dry-run` to preview every file that would change, move, or be created without modifying disk.

## Arguments

None.

## Options

| Option | Default | Effect |
|:---|:---|:---|
| `--messages-to-init` | off | Rewrites positional message and result record constructions as object initializers across source and test roots. |
| `--split-validators` | off | Moves custom `ValidateAsync` checks into `partial void ValidateAdditional` companions and removes structural checks rendered by `validators`. |
| `--partialize-repositories` | off | Marks concrete repositories `partial`, renames them to the configured `sync` `classPrefix`, and deletes standard CRUD bodies. |
| `--extract-audit-hooks` | off | Moves inline `_audit.WithProperty` calls from command handlers into `partial void ConfigureAudit` companion files. |
| `--root <consumer>` | the working directory | The folder to start from. The command uses the first folder at or above it that holds `.litespec/project.yaml`. |
| `--module <module>` | all modules | Limits the scan to C# files under the named module folder. |
| `--dry-run` | off | Prints the files that would change, move, be created, or be skipped without writing. |
| `--help` | off | Prints the usage text and exits 0. |

## Exit Codes

| Code | Meaning |
|:--|:--|
| `0` | The codemod finished (or `--dry-run` reported changes). |
| `1` | A file could not be read or written. |
| `2` | Zero or more than one mode flag was passed, another option is invalid, or the project file is missing. |

## Examples

Preview converting positional message constructions to object initializers across Claimwick:

```bash
litespec fix --messages-to-init --root ../claimwick --dry-run
```

Split validators and extract audit hooks in the Claimwick spending module:

```bash
litespec fix --split-validators --root ../claimwick --module spending
litespec fix --extract-audit-hooks --root ../claimwick --module spending
```

Partialize concrete Marten or EF Core repositories before adopting generated repository files:

```bash
litespec fix --partialize-repositories --root ../claimwick --module spending
```

## Underneath

The command parses each scanned `.cs` file into a Roslyn `SyntaxTree` via `CSharpSyntaxTree.ParseText`, applies the selected `CSharpSyntaxRewriter`, and writes modified or companion files while preserving UTF-8 BOM settings. Nothing beneath this command is separately runnable.
