# LiteSpec

[![CI](https://github.com/Litenova-Solutions/LiteSpec/actions/workflows/ci.yml/badge.svg)](https://github.com/Litenova-Solutions/LiteSpec/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/LiteSpec.Cli)](https://www.nuget.org/packages/LiteSpec.Cli)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![Documentation](https://img.shields.io/badge/docs-litespec.dev-blue.svg)](https://litespec.dev/7.0.0/)

LiteSpec is a Rule-as-Code software factory for .NET 11, PostgreSQL 18 / SQLite with LitePersist, LiteBus 8.4+, LiteVerify, and Svelte 5 applications. Specifications live as compact 88-column YAML records under `.litespec/`, compile-time Roslyn analyzers (`LSxxxx`) enforce architectural and code-quality invariants inside `dotnet build` with automated CodeFixes, and a NativeAOT CLI (`litespec`) validates cross-repository graphs, placement, and proof coverage in milliseconds.

## How It Works

Every product change moves across four linked layers:

| Layer | Folder | Role |
|:---|:---|:---|
| Intent | `.litespec/intent/` | Product goals, problems, features, requirements, actors, roles, flows, and decisions. |
| Behavior | `.litespec/behavior/` | Modules, aggregates, use cases, results, scenarios, domain events, permissions, and screens. |
| Implementation | `apps/`, `packages/` | .NET 11 modules, LitePersist persistence maps, Minimal API vertical slices, and Svelte 5 frontends. |
| Proof | `*.Verification/`, Playwright | Co-located LiteVerify unit, property, Z3 theorem, PostgreSQL 18, HTTP, and UI verification suites. |

Enforcement splits across two disjoint engines compiled from one Rule-as-Code source (`docs/reference/rules.json`):

- **`LiteSpec.Analyzers` (Roslyn):** Enforces `LS1xxx`-`LS5xxx` rules during compilation with `.globalconfig` defaulting every rule to `Error` and shipping automated CodeFixes.
- **`litespec` (NativeAOT CLI):** Validates YAML schemas, record links, module structure, DI registration, OpenAPI parity, Svelte contracts, and proof freshness.

## Installation

Install as a standalone NativeAOT binary (requires no .NET runtime):

```bash
curl -fsSL https://github.com/Litenova-Solutions/LiteSpec/releases/latest/download/install.sh | sh
litespec --version
```

Or install as a pinned .NET local tool inside your repository:

```bash
dotnet new tool-manifest
dotnet tool install LiteSpec.Cli --version 7.0.0
dotnet litespec --version
```

Initialize a workspace with the Storefront starter:

```bash
litespec init --preset dotnet-svelte --size small --bootstrap --name Storefront
litespec sync
litespec check
litespec verify
```

See [Install](docs/start/install.md) and [Quickstart](docs/start/quickstart.md) for details.

## CLI Commands

| Command | What It Does |
|:---|:---|
| [`litespec init`](docs/cli/init.md) | Writes `.litespec/project.yaml` and optional runnable starter from a preset (`dotnet-svelte`, `records`). |
| [`litespec record`](docs/cli/record.md) | Creates, renames, queries, traces edges, or lists governing rules (`new`, `rename`, `query`, `edges`, `rules`). |
| [`litespec sync`](docs/cli/sync.md) | Formats YAML records at 88 columns, generates deterministic constant tables and typed IDs, updates `AGENTS.md` and `.agents/rules/`, or scaffolds a slice. |
| [`litespec check`](docs/cli/check.md) | Runs the closed-world static gate across records, links, placement, sync freshness, waivers, and `--review` prose checks. |
| [`litespec explain`](docs/cli/explain.md) | Prints compiled Rule-as-Code metadata for any Roslyn rule (`LSxxxx`) or CLI finding code offline. |
| [`litespec verify`](docs/cli/verify.md) | Runs LiteVerify and frontend verification suites, or targeted `--persistence` / `--production` lanes. |
| [`litespec ui`](docs/cli/ui.md) | Lists, inspects, installs, diffs, and upgrades copy-in Svelte UI Registry items. |
| [`litespec serve`](docs/cli/serve.md) | Serves the warm project model over MCP or executes a single warm tool call (`serve call`). |
| [`litespec daemon`](docs/cli/daemon.md) | Runs a resident workspace daemon (`start`, `status`, `stop`) for sub-150 ms warm static checks. |
| [`litespec hook`](docs/cli/hook.md) | Executes coding-agent harness callbacks (`post-edit` and `pre-stop`). |

## MCP Tools for Coding Agents

Start `litespec serve` once per session to expose five warm MCP tools (each capped at 40,000 characters):

- `litespec_task_packet`: Target records, upstream intent, owned files, architecture guide, design skill, compiled rules, conventions, waivers, and trace context.
- `litespec_check`: Open findings and screen gaps for selected paths or the full workspace.
- `litespec_impact`: Incoming and outgoing record links, implementing code, proving tests, and calling screens.
- `litespec_verify_slice`: Findings, scenario proof states, and optional live verification for one use case.
- `litespec_explain_rule`: Instant in-memory lookup for any Roslyn rule or CLI finding code.

## Documentation and Stacks

LiteSpec ships two stacks in [litespec.manifest.yaml](litespec.manifest.yaml): `dotnet` (`.NET 11`, `PostgreSQL 18` / `SQLite`, `LitePersist`, `LiteBus 8.4+`, `ModuleApi/`, `LiteVerify`) under `docs/architecture/` and `svelte` (`Svelte 5`, `SvelteKit`, `Tailwind CSS v4`, `shadcn-svelte`, `UI Registry`) under `docs/packs/svelte/`.

Read the full documentation at [litespec.dev/7.0.0](https://litespec.dev/7.0.0/), browse [docs/README.md](docs/README.md), or inspect every compiled rule in [docs/reference/rules.md](docs/reference/rules.md).

## Repository Layout

| Path | Holds |
|:---|:---|
| `docs/` | Architecture guides, CLI docs, Svelte pack, and generated rule catalogs (`rules.json`, `rules.md`, `pages.json`). |
| `schemas/` | YAML schemas for `litespec.manifest.yaml`, `.litespec/project.yaml`, records, and check results. |
| `apps/model/` | Shared Rule-as-Code catalog (`LiteSpec.Model`), Roslyn helpers, CLI argument helpers, and `LiteSpec.Standards`. |
| `apps/analyzers/` | `LiteSpec.Analyzers`, `LiteSpec.Analyzers.CodeFixes`, and `LiteSpec.Analyzers.Verification`. |
| `apps/workspace/`, `apps/codegen/`, `apps/checks/`, `apps/mcp/`, `apps/cli/` | Modular NativeAOT CLI, workspace reader, deterministic sync, checker, MCP server, and workspace daemon. |
| `apps/maintain/` | `litespec-maintain` (`rules`, `validate`, `publish-local`). |
| `apps/eslint-plugin/` | `@litespec/eslint-plugin` for Svelte 5 and TanStack Query enforcement. |
| `apps/registry/` and `registry/` | Copy-in Svelte UI Registry manifest, blocks, and interactive Preview app. |
| `apps/site/` | Astro documentation website and interactive Rules Explorer (`litespec.dev`). |
| `templates/` | Runnable Storefront starter (`templates/bootstrap/dotnet-svelte/`), consumer templates, presets, and skills. |

## Contributing and License

See [CONTRIBUTING.md](CONTRIBUTING.md), [AGENTS.md](AGENTS.md), and [SECURITY.md](SECURITY.md). LiteSpec is released under the [MIT License](LICENSE).
