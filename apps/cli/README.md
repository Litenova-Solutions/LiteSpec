# LiteSpec CLI

`apps/cli/` holds the NativeAOT `litespec` command-line tool (`LiteSpec.Cli`), its `LiteSpec.Cli.Verification` suite, the frontend route reader (`fe-reader/`), and the standalone install scripts (`install/`).

## Quick Start

Run every command from the repository root:

```bash
dotnet build LiteSpec.slnx -v minimal
dotnet run --no-build --project apps/cli/tests/LiteSpec.Cli.Verification
dotnet run --no-build --project apps/cli/src/LiteSpec.Cli -- --help
```

## Architecture and Sibling Libraries

The CLI compiles on .NET 11 with NativeAOT (`IsAotCompatible`, zero reflection) across modular projects:

| Project | Responsibility |
|:---|:---|
| `apps/model/src/LiteSpec.Model/` | Record types, identifiers, compiled `RuleCatalog`, `FindingCodes`, layer classification, and canonical YAML formatting. |
| `apps/workspace/src/LiteSpec.Workspace/` | Consumer configuration, record graph, C#/TypeScript/proof readers, and file-watched warm snapshot builder. |
| `apps/checks/src/LiteSpec.Checks/` | Cross-repository static checks across Intent, Behavior, Implementation, Proof, Governance, and Svelte UI contracts. |
| `apps/codegen/src/LiteSpec.Codegen/` | Deterministic sync, constant generation, `AGENTS.md` / `.agents/` refresh, and slice scaffolding. |
| `apps/mcp/src/LiteSpec.Mcp/` | Warm MCP server (`litespec_task_packet`, `litespec_check`, `litespec_impact`, `litespec_verify_slice`, `litespec_explain_rule`) and resident workspace daemon over `.litespec/.serve.sock`. |
| `apps/cli/src/LiteSpec.Cli/` | Command dispatch (`init`, `record`, `sync`, `check`, `explain`, `verify`, `ui`, `serve`, `daemon`, `hook`). |

See [docs/cli/README.md](../../docs/cli/README.md) for full user-facing command contracts and exit codes (`0` clean, `1` finding or failed check, `2` usage or unreadable input).

## NativeAOT and Packing

Every JSON response builds an explicit `JsonNode` / `JsonObject` tree through `CliJson` (never reflection-based `JsonSerializer.Serialize`). `LiteSpecHome` locates the carried release from `LITESPEC_HOME` or by walking up from `AppContext.BaseDirectory`.

Pack platform tool packages or publish a local NativeAOT binary:

```bash
dotnet publish apps/cli/src/LiteSpec.Cli -c Release -r linux-x64 -o artifacts/native
LITESPEC_TEST_EXECUTABLE=artifacts/native/litespec dotnet run --no-build --project apps/cli/tests/LiteSpec.Cli.Verification
```

## Limits

The CLI validates the declared contract, generates derived files, runs configured verification commands, and exposes the warm model over stdio MCP or a local Unix/named-pipe daemon socket. It runs no public network server and applies no database migrations on its own.
