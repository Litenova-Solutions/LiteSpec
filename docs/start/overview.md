# Overview

LiteSpec combines compact YAML specification records with compile-time Roslyn analyzers and a NativeAOT cross-repository CLI so human developers and coding agents build against one enforceable contract.

## How the Factory Works

Every change flows through four layers: Intent explains why a capability exists, Behavior defines the exact contract and scenarios, Implementation holds the production code, and Proof verifies each scenario through executable tests.

Enforcement splits cleanly across two disjoint engines with zero duplicate rules:

1. **Compile-time Roslyn analyzers (`LiteSpec.Analyzers`):** Inspect every C# file inside `dotnet build` and the IDE in milliseconds. Rules carry stable `LSxxxx` identifiers, default to `Error` through generated `.globalconfig`, and ship automated `CodeFixProvider` fixes for common mechanical violations.
2. **Cross-repository CLI (`litespec`):** Compiles ahead of time to a native binary and validates everything outside a single C# compilation, including `.litespec/` YAML schemas, cross-record graph links, module folder placement, DI registration, OpenAPI parity, Svelte routes, and proof coverage.

## Single Official Stack

LiteSpec standardizes on one backend and one frontend stack so every analyzer, template, and skill agrees without dialect switches:

- **Backend:** .NET 11, PostgreSQL 18, LitePersist for document and relational mapping, LiteBus 8.3+ for commands, queries, events, outbox, and HTTP integration, LiteVerify for proofs, and vertical-slice ASP.NET Core Minimal APIs.
- **Frontend:** Svelte 5, SvelteKit, Tailwind CSS v4, shadcn-svelte primitives, copy-in UI Registry blocks, TanStack Query, Zod, and `@hey-api/openapi-ts`.

## Agent Integration

Agents interact with the live project model through `litespec serve` (five MCP tools over a warm in-memory snapshot) and `litespec daemon` (a resident background process answering `litespec check` in under 150 ms). Any rule diagnostic can be looked up offline with `litespec explain <rule-id>` or the `litespec_explain_rule` MCP tool.

## Next Steps

- [Install the CLI](install.md) to put `litespec` on your machine or in a repository tool manifest.
- [Run the Quickstart](quickstart.md) to scaffold and verify a working Storefront project.
- [Walk the Golden Slice](golden-slice.md) to trace one Storefront use case end to end.
