# Generate Rule-as-Code Artifacts (`litespec-maintain rules`)

`litespec-maintain rules` parses every Roslyn diagnostic descriptor (`Descriptors.cs`, `GeneratorDiagnostics.cs`), every `CodeFixProvider`, every CLI `FindingCode`, and the active `docs/` pages, then writes all five derived artifacts deterministically.

## Usage

```bash
dotnet run --project apps/maintain/src/LiteSpec.Maintain -- rules [--check] [--root <path>]
```

## Generated Artifacts

| Artifact | Consumer |
|:---|:---|
| `apps/model/src/LiteSpec.Model/Rules/RoslynRuleCatalog.generated.cs` | Compiled into `LiteSpec.Model` for `litespec explain`, `litespec record rules`, and `litespec_explain_rule`. |
| `apps/analyzers/src/LiteSpec.Analyzers/buildTransitive/LiteSpec.Analyzers.globalconfig` | Packaged inside `LiteSpec.Analyzers` so every `LSxxxx` rule defaults to `error`. |
| `docs/reference/rules.json` | Machine-readable catalog powering the website Rules Explorer and `/7.0.0/rules.json`. |
| `docs/reference/rules.md` | Human-readable Markdown index of every executable rule. |
| `docs/reference/pages.json` | Documentation page and layer index consumed by `apps/site/`. |

## Drift Check

Pass `--check` in CI or before committing to fail with exit code 1 whenever any generated artifact differs from the C# rule definitions or docs tree.
