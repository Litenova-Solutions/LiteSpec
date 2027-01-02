# LiteSpec.Analyzers

Compile-time Roslyn analyzers and automated `CodeFixProvider`s for LiteSpec .NET 11 applications built with PostgreSQL 18, LitePersist, LiteBus 8.3+, LiteVerify, and ASP.NET Core Minimal APIs.

## Quick Start

Add `LiteSpec.Analyzers` to `Directory.Packages.props` and reference it once in `Directory.Build.props`:

```xml
<ItemGroup>
  <PackageReference Include="LiteSpec.Analyzers" Version="7.0.0" PrivateAssets="all" />
</ItemGroup>
```

`LiteSpec.Analyzers` is a development-only dependency (`PrivateAssets="all"`). It ships a generated `buildTransitive/LiteSpec.Analyzers.globalconfig` that sets every compiled `LSxxxx` rule to `Error` by default alongside automated IDE CodeFixes.

## Rule Categories

All 117 Roslyn rules compile from one C# catalog into the analyzer assembly, `.globalconfig`, `rules.json`, and the interactive Rules Explorer at [litespec.dev/7.0.0/rules/](https://litespec.dev/7.0.0/rules/):

| Category | ID Range | Scope |
|:---|:---|:---|
| `LiteSpec.Domain` | `LS1001`-`LS1040`, `LS2080`-`LS2095` | Domain purity, closed polymorphic states with throwing switch discard arms (`LS1013`), typed IDs, private value object factories, domain exceptions, domain events, cohesion budgets, no bare `DateTime` (`LS1029`), zero nullable properties (`LS1030`), value object equality (`LS1031`), no closed-code string checks (`LS1032`), primitive obsession warnings (`LS1033`), boolean property traps (`LS1034`), recursive concept-folder organization (`LS1035`), aggregate discriminator smells (`LS1036`), external enums in Domain (`LS1038`), unreachable aggregate mutations (`LS1039`), and cross-layer aggregate folder parity (`LS1040`). |
| `LiteSpec.Layers` | `LS2001`-`LS2110`, `LS1037` | Layer direction, module and use-case boundaries, thin command handlers with private-helper enforcement (`LS2100`), no Domain-invariant throws in command handlers (`LS2109`), single atomic mutation per aggregate instance (`LS2110`), single mutated aggregate type per command handler (`LS1037`), direct `IReadSession` queries (`LS2101`), banned technical buckets (`LS2103`), module-root `Options/` contracts (`LS2104`), provider-agnostic cores (`LS2105`), no host persistence maps or entities (`LS2106`), no command discriminator dispatch bags (`LS2107`), persistence map constants (`LS2108`), LitePersist concurrency, and Minimal API hygiene. |
| `LiteSpec.Style` | `LS3001`-`LS3012` | Async naming, cancellation token placement, file-to-type matching, sealed leaf types, constructor style, parameter budgets, specific naming, and no redundant `Utc` tokens on `DateTimeOffset`. |
| `LiteSpec.Tests` | `LS4001`-`LS4007` | Meaningful assertions and zero tautologies in verification suites. |
| `LiteSpec.Traceability` | `LS5009`-`LS5017` | Source-generated constants, unambiguous handler mapping, and classified module files. |

Inspect any rule offline from the terminal or through the MCP server:

```bash
litespec explain LS2104
litespec explain --list --engine roslyn
```

Browse every rule with before/after C# examples and filter by category or CodeFix support at [litespec.dev/7.0.0/rules/](https://litespec.dev/7.0.0/rules/).

## Layer Classification

Each rule runs only on source files whose layer matches its scope. Files classify by nearest module layer folder (`Domain/`, `Application/`, `Options/`, `Infrastructure/`, `Ports/`, `WebApi/`, `Mcp/`, with `Contracts/` and `{Product}.{Module}.Contracts` classified as `Application`), by role suffix (`Endpoint`, `Request`, `Response` for `WebApi`; `Command`, `Query`, `Result`, `Handler`, `Validator`, `Job`, `Worker` for `Application`), or by assembly role (`*.Kernel` as `Domain`, `*.Platform` as `Infrastructure`, `*.WebApi`/`*.Api` as `WebApi`, `*.Worker` as `Worker`, `*.Verification`/`*.Tests` as `Test`). Unclassified files inside claimed roots are reported by `LS5015`.

## Adjusting Severity and Coexistence with LiteBus.Analyzers

Override an individual rule severity in `.editorconfig` when covered by a live waiver in `.litespec/governance/waivers/`:

```ini
[*.cs]
dotnet_diagnostic.LS1011.severity = warning
```

Run `LiteSpec.Analyzers` alongside `LiteBus.Analyzers` `8.3.0+`: LiteSpec owns domain purity, layer boundaries, naming, and traceability, while LiteBus owns message contracts (`LB1007`, `LB1017`), idempotency replay (`LB1032`), and handler mediation checks.
