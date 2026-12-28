# LiteSpec Maintain

`litespec-maintain` is the repository-internal .NET 11 maintainer tool (`IsPackable=false`) that compiles the Rule-as-Code catalog, validates repository authoring invariants, and publishes local toolchains to consumer repositories.

## Quick Start

Run every command from the repository root:

```bash
dotnet build LiteSpec.slnx -v minimal
dotnet run --no-build --project apps/maintain/src/LiteSpec.Maintain -- rules --check
dotnet run --no-build --project apps/maintain/src/LiteSpec.Maintain -- validate
dotnet run --no-build --project apps/maintain/tests/LiteSpec.Maintain.Verification
```

## Commands

| Command | Purpose |
|:---|:---|
| `rules [--check]` | Compiles Roslyn descriptors, CodeFixes, and CLI finding codes into `RoslynRuleCatalog.generated.cs`, `LiteSpec.Analyzers.globalconfig`, `docs/reference/rules.json`, `docs/reference/rules.md`, and `docs/reference/pages.json`. |
| `validate [--format json]` | Validates schemas, manifest pins, `templates/consumer/` parity, `templates/bootstrap/dotnet-svelte/` contract, UI Registry provenance and parity, plain ASCII and writing discipline, and zero legacy residue (`ResidueValidator`). |
| `publish-local --consumer <path>` | Packs `LiteSpec.Cli`, `LiteSpec.Analyzers`, and npm packages into a consumer local feed and updates tool manifests and package pins. |

See [docs/maintain/README.md](../../docs/maintain/README.md) for command flags and exit codes (`0` clean, `1` error or stale generated artifact, `2` usage or unreadable root).

## Layout

| Path | What It Owns |
|:---|:---|
| `src/LiteSpec.Maintain/Program.cs` | Top-level dispatch for `rules`, `validate`, and `publish-local`. |
| `src/LiteSpec.Maintain/Rules/` | `RulesCommand.cs` generating and verifying the five compiled Rule-as-Code artifacts. |
| `src/LiteSpec.Maintain/Validate/` | `StandardsValidator.cs`, `MaintainerDiagnostics.cs`, `Repository/BootstrapContractValidator.cs`, `Repository/RegistryValidator.cs`, `Repository/ResidueValidator.cs`, and page/schema checks. |
| `src/LiteSpec.Maintain/PublishLocal/` | `PublishLocalCommand.cs` local feed packing and consumer pinning. |
| `tests/LiteSpec.Maintain.Verification/` | LiteVerify verification suite covering repository validation, starter contract checks, and residue detection. |
