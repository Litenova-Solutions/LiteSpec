# Run Verification (`litespec verify`)

`litespec verify` runs the project's verification suites (LiteVerify `*.Verification` executables, frontend Vitest and Playwright suites) or executes targeted persistence and production smoke lanes.

## Usage

```bash
litespec verify [--root <consumer>] [--module <module>] [--persistence] [--production]
```

## Lanes

- **Default (`litespec verify`):** Runs static checks, builds the backend under `LiteSpec.Analyzers`, executes every `*.Verification` suite via LiteVerify, and runs configured frontend verification suites.
- **Persistence compatibility (`--persistence`):** Verifies LitePersist schema mappings and PostgreSQL 18 compatibility against clean and migrated database states.
- **Production smoke (`--production`):** Runs read-only health, OpenAPI, and smoke checks against a deployed target URL.

## Exit Codes

- `0`: Every executed verification suite passed.
- `1`: One or more verification assertions or probes failed.
- `2`: Usage error or missing build/test prerequisites.
