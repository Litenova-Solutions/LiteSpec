# Svelte Frontend

LiteSpec owns the behavioral contract between the backend and Svelte 5 frontends, while delegating UI primitives, design tokens, static UI rules, and browser layout verification to **LiteUI** (`@liteui/svelte`, `@liteui/app`, `@liteui/analyzer`, and `@liteui/verify`). Detailed stack and contract rules live in the [Svelte Pack](../packs/svelte/README.md).

## Ownership Split

Keep product behavior in LiteSpec records and delegate presentation mechanics to LiteUI:

- **LiteSpec owns behavioral contracts:** Screen records under `.litespec/behavior/entry-points/<app>/screens/`, typed OpenAPI client generation (`@hey-api/openapi-ts`), deterministic refusal and permission tables, navigation metadata, screen contracts (`litespec sync`), and cross-layer traceability checks (`litespec check` via `fe-reader`).
- **LiteUI owns the UI surface:** Sealed page frames (`DashboardPage`, `ListPage`, `DetailPage`, `SettingsPage`, `WorkbenchPage`), composable primitives (`@liteui/svelte`), application routing and loaders (`@liteui/app`), static AST enforcement (`@liteui/analyzer` `LU1001`-`LU1013`), and headless browser geometry, contrast, reflow, and motion checks (`@liteui/verify`).

## Screen and Contract Architecture

Every screen component (`src/screens/*Screen.svelte` or `src/generated/screens/*Screen.generated.svelte`) binds to one declared screen record through a module-script mark (`export const litespec = { implements: 'screen/<id>' } as const satisfies LiteSpecMark;`).

- **Generated API client:** Generate typed SDK functions and request/response types directly from the backend OpenAPI document into `packages/api/`. Never hand-write raw `fetch` calls inside screens (`LU1006`).
- **Generated screen contracts:** `litespec sync` emits `litespec-records.ts`, `navigation.generated.ts`, `screen-contracts.generated.ts`, `refusals.ts`, and `permissions.ts` so renamed use cases, permissions, or refusal codes fail `svelte-check` at compile time.
- **Locked page frames:** Each screen archetype maps statically to its LiteUI page frame (`DashboardPage`, `ListPage`, `DetailPage`, `SettingsPage`, or `WorkbenchPage`) so layout spacing, hierarchy, and responsiveness stay consistent without custom CSS.
- **Static and browser verification:** Run `@liteui/analyzer` for AST hygiene (`LU1001`-`LU1013`), `svelte-check` for TypeScript strictness, `@liteui/verify` for browser geometry, WCAG contrast, overflow, and stress states, and `litespec check` for behavioral traceability.

See the [Svelte Pack](../packs/svelte/README.md) for stack pins and contract wiring details.
