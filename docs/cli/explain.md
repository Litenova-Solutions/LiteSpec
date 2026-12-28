# Explain Any Rule (`litespec explain`)

`litespec explain` prints the compiled Rule-as-Code metadata for any Roslyn analyzer rule (`LSxxxx`) or cross-repository CLI finding code directly from memory with zero disk reads or network calls.

## Usage

```bash
litespec explain <rule-id> [--format json]
litespec explain --list [--engine roslyn|cli] [--format json]
```

## Examples

Inspect a Roslyn analyzer rule (case-insensitive):

```bash
litespec explain LS2104
```

Inspect a cross-repository CLI finding code in JSON format:

```bash
litespec explain di-registration-missing --format json
```

List every active Roslyn analyzer rule and whether it ships an automated CodeFix:

```bash
litespec explain --list --engine roslyn
```

## Output Fields

Every rule entry includes its `id`, `engine` (`roslyn` or `cli`), `category`, `severity`, `title`, `hasCodeFix`, `analyzerClass` (for Roslyn rules), owning `docPage` guide, `summary`, `guidance`, and compact `invalid`/`valid` examples where registered.

## Exit Codes

- `0`: Rule found or list printed.
- `1`: Unknown rule identifier.
- `2`: Usage error (missing ID or unknown `--engine` value).
