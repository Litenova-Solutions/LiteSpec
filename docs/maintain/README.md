# Maintainer Guide

`litespec-maintain` is the repository tool for developing and releasing LiteSpec itself (`apps/maintain/src/LiteSpec.Maintain/`). It exposes three commands covering Rule-as-Code generation, authoring validation, and local consumer publishing.

## Commands

| Command | Summary |
|:---|:---|
| [`rules`](rules.md) | Generate or `--check` `RoslynRuleCatalog.generated.cs`, `LiteSpec.Analyzers.globalconfig`, `docs/reference/rules.json`, `docs/reference/rules.md`, and `docs/reference/pages.json`. |
| [`validate`](validate.md) | Run the full LiteSpec repository authoring gate: generated freshness, links, prose rules, CLI/MCP parity, zero-residue guard, schemas, UI Registry, and starter contracts. |
| [`publish-local`](publish-local.md) | Pack the local checkout's NativeAOT CLI, `LiteSpec.Analyzers`, and npm packages into a consumer's local feed and pin the consumer in one step. |

## Standard Maintainer Verification Loop

```bash
dotnet build LiteSpec.slnx -v minimal
dotnet run --no-build --project apps/maintain/src/LiteSpec.Maintain -- rules --check
dotnet run --no-build --project apps/maintain/src/LiteSpec.Maintain -- validate
dotnet run --no-build --project apps/model/tests/LiteSpec.Model.Verification
dotnet run --no-build --project apps/analyzers/tests/LiteSpec.Analyzers.Verification
dotnet run --no-build --project apps/cli/tests/LiteSpec.Cli.Verification
dotnet run --no-build --project apps/maintain/tests/LiteSpec.Maintain.Verification
```
