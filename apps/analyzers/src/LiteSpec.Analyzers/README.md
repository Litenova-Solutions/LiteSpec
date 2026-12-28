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

All 95 Roslyn rules compile from one C# catalog into the analyzer assembly, `.globalconfig`, `rules.json`, and the interactive Rules Explorer at [litespec.dev/7.0.0/rules/](https://litespec.dev/7.0.0/rules/):

| Category | ID Range | Scope |
|:---|:---|:---|
| `LiteSpec.Domain` | `LS1001`-`LS1028`, `LS2080`-`LS2095` | Domain purity, closed polymorphic states and value hierarchies, typed IDs, private value object factories, domain exceptions, domain events, and cohesion budgets. |
| `LiteSpec.Layers` | `LS2001`-`LS2105` | Layer direction, module and use-case boundaries, thin command handlers (`LS2100`), direct `IReadSession` queries (`LS2101`), banned technical buckets (`LS2103`), module-root `Options/` contracts (`LS2104`), provider-agnostic cores (`LS2105`), LitePersist concurrency, and Minimal API hygiene. |
| `LiteSpec.Style` | `LS3001`-`LS3011` | Async naming, cancellation token placement, file-to-type matching, sealed leaf types, constructor style, parameter budgets, and specific naming. |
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
