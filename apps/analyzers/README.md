# LiteSpec.Analyzers Maintainer Guide

`apps/analyzers/` holds the compile-time Roslyn analyzers (`LiteSpec.Analyzers`), automated IDE CodeFixes (`LiteSpec.Analyzers.CodeFixes`), and LiteVerify verification suite (`LiteSpec.Analyzers.Verification`).

## Quick Start

Run every command from the repository root:

```bash
dotnet build LiteSpec.slnx -v minimal
dotnet run --no-build --project apps/analyzers/tests/LiteSpec.Analyzers.Verification
dotnet run --no-build --project apps/maintain/src/LiteSpec.Maintain -- rules --check
dotnet pack apps/analyzers/src/LiteSpec.Analyzers -c Release -o artifacts
```

## Layout

| Path | What It Owns |
|:---|:---|
| `src/LiteSpec.Analyzers/Rules/Descriptors.cs` | Canonical `DiagnosticDescriptor` declarations (`LS1001`-`LS5017`) with categories, messages, summaries, and `RuleGuide` URLs. |
| `src/LiteSpec.Analyzers/Rules/RuleGuide.cs` | Maps each `LSxxxx` rule ID to its owning `docs/architecture/*.md` guide and canonical `https://litespec.dev/<version>/rules/<id>/` help link. |
| `src/LiteSpec.Analyzers/Rules/RuleExamples.cs` | Curated invalid/valid Storefront C# examples compiled into `docs/reference/rules.json`. |
| `src/LiteSpec.Analyzers/Rules/LayerAnalyzer.cs` | Base class that checks layer claims and gates per-file analysis via `FileScope`. |
| `src/LiteSpec.Analyzers/Rules/{Domain,Layers,Style,Tests,Traceability}/` | Individual sealed `[DiagnosticAnalyzer(LanguageNames.CSharp)]` implementations. |
| `src/LiteSpec.Analyzers/Generation/` | `LiteSpecGenerator` and `GeneratorDiagnostics` (`LS5009`, `LS5011`, `LS5012`). |
| `src/LiteSpec.Analyzers/buildTransitive/` | `.props`, `.targets`, and generated `LiteSpec.Analyzers.globalconfig` (written by `litespec-maintain rules`). |
| `src/LiteSpec.Analyzers.CodeFixes/` | Automated Roslyn `CodeFixProvider` implementations shipped inside the analyzer package. |
| `tests/LiteSpec.Analyzers.Verification/` | LiteVerify verification suite exercising diagnostics, layer gating, source generation, and CodeFixes. |

## Adding or Changing a Rule

1. Pick the next free `LSxxxx` ID in the owning category range (`LS1xxx` Domain, `LS2xxx` Layers, `LS3xxx` Style, `LS4xxx` Tests, `LS5xxx` Traceability) and confirm it is unused in `Descriptors.cs`, `GeneratorDiagnostics.cs`, and `AnalyzerReleases.Shipped.md`.
2. Add the descriptor in `Descriptors.cs`, register its architecture guide in `RuleGuide.cs`, add an invalid/valid Storefront example in `RuleExamples.cs` when helpful, and update `AnalyzerReleases.Shipped.md` (or `Unshipped.md`).
3. Implement the `sealed` analyzer extending `LayerAnalyzer` using the narrowest Roslyn action (`Symbol`, `SyntaxNode`, `Operation`, or `SyntaxTree`) and close over `FileScope`, `CodeMap`, and well-known symbols built once in `Register`.
4. Add verification proofs in `tests/LiteSpec.Analyzers.Verification/` covering the violation span, compliant shape, and silent outer layer.
5. Run `dotnet run --project apps/maintain/src/LiteSpec.Maintain -- rules` to regenerate `RoslynRuleCatalog.generated.cs`, `LiteSpec.Analyzers.globalconfig`, `docs/reference/rules.json`, `docs/reference/rules.md`, and `docs/reference/pages.json`.
6. Run `dotnet build LiteSpec.slnx -v minimal`, `LiteSpec.Analyzers.Verification`, and `litespec-maintain validate`.

## Compiler Target

`LiteSpec.Analyzers` and `LiteSpec.Analyzers.CodeFixes` target `netstandard2.0` against `Microsoft.CodeAnalysis.CSharp` `4.14.0` (`VersionOverride`) so they load in every .NET SDK and IDE host. Keep analyzer code restricted to the Roslyn `4.14.0` API surface with `EnforceExtendedAnalyzerRules` and `TreatWarningsAsErrors` enabled.
