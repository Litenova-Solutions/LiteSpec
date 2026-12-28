# Glossary

Canonical terms used across LiteSpec records, analyzers, CLI commands, and documentation.

- **Aggregate:** One transaction boundary inside a module's Domain layer, rooted at an `AggregateRoot<TId>` with a single `I*Repository` port.
- **Behavior Layer:** The `.litespec/behavior/` records defining modules, aggregates, use cases, results, scenarios, permissions, and screens.
- **Closed Set:** A fixed set of domain values modeled as an abstract record with sealed cases (and `Code`/`FromCode` when payload-free) rather than a C# `enum` (`LS1002`).
- **CodeFix:** An automated Roslyn refactoring in `LiteSpec.Analyzers.CodeFixes` that repairs a diagnostic inside the IDE or `dotnet format`.
- **Executable Rule:** One entry in `RuleCatalog`, enforced either by a compile-time Roslyn analyzer (`LSxxxx`) or a cross-repository CLI check (kebab-case finding code).
- **Extension:** An optional capability declared in `litespec.manifest.yaml` (`delivery`, `ai-mcp`, `realtime`, `public-surfaces`) activated per project or per record.
- **Finding Code:** A kebab-case identifier emitted by `litespec check` (for example `di-registration-missing` or `sync-drift`).
- **Implementation Layer:** Production C# and Svelte code implementing Behavior contracts under `apps/` and `packages/`.
- **Intent Layer:** The `.litespec/intent/` records capturing product purpose, goals, problems, features, requirements, actors, roles, flows, and decisions.
- **LiteBus:** The .NET mediator, outbox, inbox, auditing, and ASP.NET Core integration pipeline (`8.3+`).
- **LitePersist:** The PostgreSQL 18 document and relational persistence library with compile-time source-generated JSON codecs (`IDocumentMap<T>`, `ITableMap<T>`, `IReadSession`).
- **LiteVerify:** The .NET verification framework uniting `[Test]`, `[Case]`, `[Property]`, `[Simulation]`, and Z3 `[Theorem]` proofs inside co-located `*.Verification` executables.
- **Proof Layer:** Executable verification suites (`*.Verification` and Playwright tests) proving Behavior scenarios and recording freshness.
- **Rule-as-Code:** The single-source model where executable C# rules generate `RoslynRuleCatalog.generated.cs`, `.globalconfig`, `docs/reference/rules.json`, `docs/reference/rules.md`, and the website Rules Explorer.
- **UI Registry:** The offline catalog (`registry/registry.json` and `registry/blocks/`) of source-owned Svelte page templates and composable blocks installed via `litespec ui registry add`.
- **UI Registry Item:** One installable page template, block, or helper entry in the UI Registry with declared regions, archetypes, dependencies, and pattern provenance.
- **Vertical Slice:** One cohesive feature folder (`Application/<Aggregate>/<UseCase>/` or `WebApi/<Aggregate>/<UseCase>/`) holding a single operation's message, handler, validator, endpoint, and transport models.
- **Waiver:** A governed record under `.litespec/governance/waivers/` setting aside a named finding code or rule for specific records or paths with a documented reason and optional expiry date.
