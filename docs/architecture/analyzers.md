# Analyzers and CodeFixes

`LiteSpec.Analyzers` and `LiteSpec.Analyzers.CodeFixes` enforce every single-compilation C# architectural, style, naming, and verification rule during `dotnet build` and inside the IDE. Every rule compiles into `RuleCatalog`, `LiteSpec.Analyzers.globalconfig`, `docs/reference/rules.json`, and `docs/reference/rules.md` via `litespec-maintain rules`.

## Diagnostic Series

| Series | Category | Scope |
|:---|:---|:---|
| `LS1001`-`LS1040`, `LS2080`-`LS2095` | `LiteSpec.Domain` | Pure domain modeling, sealed state unions with throwing discard arms (`LS1013`), private value object constructors, typed IDs, domain exceptions, domain events, cohesion budgets, no bare `DateTime` (`LS1029`), zero nullable Domain properties (`LS1030`), value object equality (`LS1031`), no raw closed-code string checks (`LS1032`), format-invariant value object checks (`LS1033`), boolean property traps (`LS1034`), recursive concept-folder organization (`LS1035`), aggregate discriminator smells (`LS1036`), external enums in Domain (`LS1038`), unreachable aggregate mutations (`LS1039`), and aggregate-to-folder plural naming parity plus `WebApi/` endpoint placement (`LS1040`). |
| `LS2001`-`LS2107`, `LS1037` | `LiteSpec.Layers` | Vertical slices, thin handlers, single mutated aggregate per command handler (`LS1037`), query read-session purity, module contracts, persistence single-commit, WebApi minimal endpoints, Options contracts, provider-agnostic core (`LS2105`), no host persistence maps or entities (`LS2106`), and no command discriminator dispatch bags (`LS2107`). |
| `LS3001`-`LS3012` | `LiteSpec.Style` | Async naming (`LS3001`), trailing `CancellationToken` (`LS3002`), one primary type per file (`LS3003`), sealed concrete classes (`LS3004`), no primary constructors on any type including records and verification code (`LS3005`), parameter budgets (`LS3006`-`LS3008`), literal names (`LS3010`), no empty comment husks (`LS3011`), and no redundant `Utc` tokens on `DateTimeOffset` identifiers (`LS3012`). |
| `LS4001`-`LS4007` | `LiteSpec.Tests` | Real test assertions (`LS4001`) and non-tautological positive refusal checks (`LS4007`) in LiteVerify suites. |
| `LS5009`-`LS5017` | `LiteSpec.Traceability` | Permission/role source-generator collisions (`LS5009`, `LS5012`), unique message-to-use-case mapping (`LS5011`), fail-loud layer classification (`LS5015`), and recognized Application roles (`LS5017`). |

## Default Severity and Globalconfig

`LiteSpec.Analyzers` ships a generated `buildTransitive/LiteSpec.Analyzers.globalconfig` that sets every active `LSxxxx` rule to `error` by default. Consumer builds fail immediately when any architectural boundary or anti-cheat rule breaks, with zero manual `.editorconfig` boilerplate.

## Automated CodeFixes

`LiteSpec.Analyzers.CodeFixes` registers IDE and `dotnet format analyzers` CodeFix providers for mechanical violations, including:

- `LS1004`: Seal derived state record cases.
- `LS1007`: Convert domain event records to immutable sealed classes.
- `LS1011`: Insert multi-line 4-space XML documentation scaffolds.
- `LS1012`: Seal typed ID structs and add private constructors.
- `LS2001` / `LS3004`: Make implementation types `internal sealed` or seal concrete classes.
- `LS2076`: Replace `InvalidOperationException` switch fallbacks with `UnreachableException`.
- `LS2104`: Make module `*Options` classes `public sealed` and add `public const string SectionName`.
- `LS3001` / `LS3002`: Append `Async` and move `CancellationToken` to the final parameter slot.

## Inspecting Any Rule

Run `litespec explain <id>` (for example `litespec explain LS2104`) or call the `litespec_explain_rule` MCP tool to view the rule's category, severity, analyzer class, CodeFix availability, summary, guidance, and valid/invalid code examples. See [Executable Rules](../reference/rules.md) for the complete generated list.
