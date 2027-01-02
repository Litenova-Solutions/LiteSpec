# Run Verification (`litespec verify`)

`litespec verify` runs the project's verification suites (LiteVerify `*.Verification` executables, frontend Vitest and Playwright suites) or executes targeted persistence and production smoke lanes.

## Usage

```bash
litespec verify [--root <consumer>] [--module <module>] [--persistence] [--production]
```

## Lanes

- **Default (`litespec verify`):** Runs static checks, builds the backend under `LiteSpec.Analyzers` (`LS1xxx`-`LS5xxx`) and `LiteVerify.SourceGen` (`LV1xxx`), executes every `*.Verification` suite via LiteVerify emitting `*.liteverify.json` reports into `TestResults/` (or `.litespec/verify/`), verifies Contract-to-Primitive fit (`calculation-proof-weak`, `concurrency-proof-sequential`, `invariant-proof-example-only`), and runs configured frontend verification suites.
- **Persistence compatibility (`--persistence`):** Verifies LitePersist schema mappings and PostgreSQL 18 compatibility against clean and migrated database states.
- **Production smoke (`--production`):** Runs read-only health, OpenAPI, and smoke checks against a deployed target URL.

## Structured Report Output

Run any single module suite directly and emit a machine-readable JSON report for `litespec check`:

```bash
dotnet run --project apps/api/Modules/Ordering/Storefront.Ordering.Verification -- --report-json TestResults/ordering.liteverify.json --output Detailed
```

## Exit Codes

- `0`: Every executed verification suite passed.
- `1`: One or more verification assertions or probes failed.
- `2`: Usage error or missing build/test prerequisites.
