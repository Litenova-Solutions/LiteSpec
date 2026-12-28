# LiteSpec.Model

`apps/model/` holds the shared libraries used by the Roslyn analyzers, the NativeAOT CLI, the MCP server, and `litespec-maintain`.

## Quick Start

Run every command from the repository root:

```bash
dotnet build LiteSpec.slnx -v minimal
dotnet run --no-build --project apps/model/tests/LiteSpec.Model.Verification
```

## Projects

| Path | Target | Responsibility |
|:---|:---|:---|
| `src/LiteSpec.Model/` | `netstandard2.0` | Record vocabulary, identifier grammar, `FindingCodes`, compiled `RuleCatalog` (`RoslynRuleCatalog.generated.cs`), layer classification (`ArchitectureLayerResolver`), project file schema, and 88-column canonical YAML writer. |
| `src/LiteSpec.Model.Roslyn/` | `netstandard2.0` | Syntax-only C# mark, record-kind, raised-event, and state-change readers. |
| `src/LiteSpec.CommandLine/` | `net11.0` | NativeAOT-compatible option parser (`CliArgs`) and reflection-free JSON serializer (`CliJson`). |
| `src/LiteSpec.Standards/` | `net11.0` | Release locator (`LiteSpecHome`), page index loader, stack selection resolver, JSON Schema evaluator, and file/record readers. |
| `tests/LiteSpec.Model.Verification/` | `net11.0` | LiteVerify verification suite for model grammar, YAML formatting, rule catalog lookups, and layer resolution. |

## Limits

`LiteSpec.Model` and `LiteSpec.Model.Roslyn` perform pure in-memory parsing and rule lookups. They execute no processes and write no files; the CLI and maintainer tools own disk writes.
