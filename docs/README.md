# LiteSpec Documentation

LiteSpec is a Rule-as-Code software factory for .NET 11, PostgreSQL 18, LitePersist, LiteBus, LiteVerify, and Svelte 5 projects. Every architectural rule lives in executable C# analyzers (`LSxxxx`) or cross-repository CLI checks (kebab-case finding codes), backed by compact YAML specification records under `.litespec/`.

## Start

- [Overview](start/overview.md): How records, Roslyn analyzers, the NativeAOT CLI, and MCP work together.
- [Install](start/install.md): Install the NativeAOT standalone CLI or the .NET local tool.
- [Quickstart](start/quickstart.md): Initialize a workspace, run `litespec sync`, and pass `litespec check` and `litespec verify`.
- [Golden Slice](start/golden-slice.md): Walk through one end-to-end Claimwick expense slice from YAML record to verified endpoint and Svelte screen.

## Architecture

- [Layers and Records](architecture/layers-and-records.md): The four layers (Intent, Behavior, Implementation, Proof) and `.litespec/` record layout.
- [Intent Layer](architecture/intent.md): Product, goals, problems, features, requirements, actors, roles, flows, and decisions.
- [Behavior Layer](architecture/behavior.md): Modules, aggregates, use cases, results, scenarios, domain events, and permissions.
- [Domain Layer](architecture/domain.md): Concept-first aggregates, sealed states, value objects, domain exceptions, and `LS1xxx` analyzer rules.
- [Application Layer](architecture/application.md): Flat aggregate-first use cases, thin command handlers, direct read-session queries, module options, and `LS2xxx` rules.
- [Persistence Layer](architecture/persistence.md): PostgreSQL 18 with LitePersist document and table maps, optimistic concurrency, and single-commit pipelines.
- [WebApi Layer](architecture/webapi.md): Vertical-slice ASP.NET Core Minimal API endpoints, dedicated request and response contracts, and refusal mapping.
- [Verification](architecture/verification.md): Co-located `*.Verification` suites with LiteVerify unit, property, Z3 theorem, PostgreSQL 18, and HTTP proofs.
- [Analyzers and CodeFixes](architecture/analyzers.md): Disjoint Roslyn enforcement, `LS3xxx`/`LS5xxx` rules, IDE CodeFixes, and `.globalconfig` defaults.
- [Svelte Frontend](architecture/svelte.md): Svelte 5, SvelteKit, HeyAPI OpenAPI clients, TanStack Query, and ESLint enforcement.
- [Svelte UI Package](architecture/svelte-ui-package.md): Upstream shadcn-svelte primitives, copy-in UI Registry blocks, design tokens, and responsive verification.
- [Extensions](architecture/extensions.md): Optional project and local extensions (`delivery`, `ai-mcp`, `realtime`, and `public-surfaces`).

## Svelte Stack Pack

- [Svelte Pack Index](packs/svelte/README.md): Detailed Svelte 5, SvelteKit, UI Registry, and testing rules.

## CLI and Agent

- [CLI Reference](cli/README.md): Every command (`init`, `record`, `sync`, `check`, `explain`, `verify`, `ui`, `serve`, `daemon`, `hook`).
- [Serve and MCP](cli/serve.md): Connect agents to the five warm MCP tools (`litespec_task_packet`, `litespec_check`, `litespec_impact`, `litespec_verify_slice`, `litespec_explain_rule`).
- [Workspace Daemon](cli/daemon.md): Resident background daemon for sub-150 ms warm static checks.

## Reference

- [Executable Rules](reference/rules.md): Complete generated catalog of every Roslyn analyzer rule and cross-repository CLI finding code.
- [Project File](reference/project-file.md): Schema and fields of `.litespec/project.yaml`.
- [Release Manifest](reference/manifest.md): Structure of `litespec.manifest.yaml`, stacks, shapes, extensions, and package pins.
- [Record Formats](reference/record-formats.md): YAML formatting rules, identifiers, and core record kinds.
- [Glossary](reference/glossary.md): Canonical LiteSpec terms used across records, analyzers, and docs.

## Maintain

- [Maintainer Guide](maintain/README.md): Regenerate Rule-as-Code artifacts, validate the repository, and publish local builds.
