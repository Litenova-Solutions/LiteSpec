# Svelte Golden Slice

**Stack:** svelte

**Concern:** frontend-ui

A new Svelte frontend starts from one small working slice with two addresses and real data. This page is for teams who copy that slice for each new job instead of inventing a second layout. A slice outside the locked page types splits the product before it grows.

## Concepts

### What the Slice Contains

The slice shows the health entries of the backend golden slice through a list at `/health` and a record at `/health/[id]`. The list fills the list page type slots with header, filter bar, table, and pagination. The record fills the record page type slots with header, URL-backed tabs, main, and aside.

```text
src/lib/app/navigation.generated.ts
src/lib/app/tokens.generated.css
src/lib/app/ui/states.ts
src/lib/modules/health/entries/list-entries/queries.ts
src/lib/modules/health/entries/read-entry/queries.ts
src/lib/modules/health/index.ts
src/routes/health/+page.svelte
src/routes/health/+page.ts
src/routes/health/[id]/+page.svelte
src/routes/health/[id]/+page.ts
packages/api/src/litespec/health.ts
```

The file set above holds the two generated app files, the frame states, the module slices with their entry point, the two loaders and pages, and the contract source. `litespec sync` writes the four route files from the two health screen records, and writes the navigation and token files from the entry point record and the token file. Each generated route file opens with the generated header naming its screen record, and `sync-drift` blocks any hand edit to it. The module slices and the contract stay hand-written. Both routes read through the same query client the root layout provides. The stack page states the alias and rendering modes, and the UI package page states the page type slots each route fills.

### How Data Flows Through the Slice

The list loader prefetches the health entries into the query cache before the page draws. The page reads back the key the loader filled. The record loader prefetches one entry by identifier, and its tabs share that cached entry instead of fetching again.

A submit on the record invalidates the list key, so the list shows the new state on return. Hovering a list row preloads the record cache, so the target draws from data it holds. The health list prefetches its entries in `+page.ts` and reads them back over the same key in `+page.svelte`.

### How the Slice Is Proved

The slice keeps one route test with the real query library and a replaced network call. One probe opens the list and follows one row to its record. Playwright captures each changed route beside the locked page type images, and the visual critic scores alignment, spacing rhythm, hierarchy, symmetry, and single-job focus.

A generated route stays small, so review checks slot filling instead of layout code. The health list test renders with the real query client, and `litespec ui review` captures the list beside the locked list baseline. The information architecture page states the sitemap and the page types, and the verification page states the workflow and the critic.

## Standards

None.

## Conventions

None.
