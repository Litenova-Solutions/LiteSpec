# Overview

LiteSpec baseline provisions cover every project. An extension is a further bundle of provisions that applies only when a specific need appears: delivery operations, model-assisted queries, live updates, or public pages. Each bundle stays inactive until its criterion holds, so a project carries no provision it does not need.

When the baseline does not cover a need, read the candidate page and select only the extensions whose criteria hold today.

## How to Select an Extension

Each extension page states its activation criterion and whether it applies to the whole project or to named records. Select every extension whose criteria hold, and none whose criteria do not.

List each selection in `selectedExtensions` in `.litespec/project.yaml`, with the criterion it met.

An extension with project activation can own UI Registry items, which it lists in `registryItems` in the manifest. `litespec ui registry add` installs those items only after the project selects the extension.

## Project Extensions

Selected once for the whole project:

- [AI and Model Context Protocol](ai-mcp.md): model-mediated queries with a closed tools set, structure-only scenarios, and a pinned stub, plus the server a product ships so an outside model can call its public API.
- [Delivery](delivery.md): release readiness gates, deployment and rollback, backup and restore, alerting and runbooks, and dependency pin and license checks for a product operated in production.
- [Public Surfaces](../packs/svelte/ext/public-surfaces.md): the public shell, hold timer, printable ticket, and tenant color check for Svelte pages a person reaches without signing in.

## Local Extensions

Selected per record, for the use cases, entry points, jobs, flows, modules, rules, or aggregates the criterion names:

- [Live Delivery](realtime.md): live transport for updates a measured target requires faster than polling.
