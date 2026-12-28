# Extensions

Extensions activate optional architectural capabilities without burdening projects that do not need them. Declare project-scoped extensions under `selectedExtensions` in `.litespec/project.yaml`; local extensions activate on individual records.

## Delivery

Activation scope: `project`.

Select `delivery` when a repository manages deployment topology, container images, reverse proxies, alerts, or operational runbooks under `.litespec/behavior/runbooks/` and infrastructure paths declared in `.litespec/project.yaml`.

- Keep runbooks tied to concrete alerts, health checks, and recovery steps verified against the running service.
- Keep `Dockerfile`, `Caddyfile`, and deployment manifests synchronized with declared entry points and ports.

## AI MCP

Activation scope: `project`.

Select `ai-mcp` when a backend module exposes Model Context Protocol (MCP) tools to external AI clients using `ModelContextProtocol.AspNetCore`.

- Place MCP tool adapters and their input/output records in a dedicated `Mcp/` folder inside the owning module, never inside `WebApi/` (`LS2056`).
- Route every MCP tool invocation through LiteBus commands and queries so authorization, validation, auditing, and idempotency enforce identical guarantees to HTTP endpoints.

## Realtime

Activation scope: `local`. Applicable kinds: `use-case`, `flow`.

Activate `realtime` on use cases or flows that push live updates to connected clients over Server-Sent Events (SSE) or WebSockets.

- Declare the push channel, authorization boundary, and reconnect or resync strategy on the owning use case or flow record.
- Keep realtime transport adapters in `WebApi/` or `Infrastructure/`, driven by committed domain or integration events rather than ad-hoc handler side effects (`LS2022`).

## Public Surfaces

Activation scope: `project` (requires the `svelte` stack).

The `public-surfaces` extension governs unauthenticated marketing, storefront, and public-facing Svelte pages and owns the `litespec-public-shell` and `litespec-theme-contrast-helpers` UI Registry items. See the full [Public Surfaces Extension](../packs/svelte/ext/public-surfaces.md) specification for public shell, contrast, and SEO rules.
