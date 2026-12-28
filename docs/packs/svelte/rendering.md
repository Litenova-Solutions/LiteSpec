# Web Rendering and Routes

**Stack:** svelte
**Concern:** frontend-ui

A Svelte route meets the reader through its link text and its search result. This page is for developers who define route titles and indexing for a Svelte frontend. A public route without a title shows a bare address, and a private console address in search results exposes what readers treat as private.

## Concepts

### How Routes Describe Themselves

A public route carries a title, a description, a canonical address, and an indexing policy. Search results and shared links read those four values. A console route carries a `noindex` marker, so search tools skip the address. A route drawn through a page template takes its document title from the template, which sets it from the page title or the `documentTitle` label, so the route writes no `<title>` of its own.

An uncaught load failure draws the shared problem state on the error surface. The Storefront expense list shows that state with its trace identifier when the list load fails uncaught. A query failure the page catches draws the page error state with its retry command instead, so the page keeps its frame and the reader retries in place. One surface for uncaught failures and one page state for caught failures keep each failure in the shape that matches its recovery.

### Stable Navigation in SvelteKit

A SvelteKit route keeps navigation stable with a browser query client that holds results for a stale time of about 30 seconds. Hover and focus prefetch reuses the screen's own query options without blocking, so moving back paints from cache. The page type and the header mount at once, and each reserved slot shows a geometry-matched skeleton after a short delay of about 120 ms instead of flashing on fast responses.

`onNavigate` wraps the swap in `document.startViewTransition` where the platform provides it. The wrapper stands down under reduced motion, on same-path changes, while a dialog is open, and while a transition is already running, so the move switches without animation there. Awaiting every query in the route `load` is not the recommended default: on slow networks the old page freezes behind the wait, and an inline retry card becomes a full-page error.

When `screen-data-slices` is active, generated `+page.ts` loaders validate UUID route parameters (`error(404)`), parse declared `searchParameters` with defaults, forward the frontend `audience` credentials, and call `queryClient.prefetchQuery(...).catch(() => undefined)` so a caught query failure draws the page error state. Generation is the default for every screen: a screen that cannot use its generated loader records a waiver or a decision record instead of naming an opt-out. A `static` frontend emits no generated `+page.ts` loader.

## Standards

### Declare Titles and Indexing Policy on Every Route

**ID:** `litespec/packs/svelte/rendering#declare-titles-and-indexing-policy-on-every-route`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A public route MUST define its title, its description, its canonical address, and its indexing policy, while a private route refuses indexing and a route drawn through a page template takes its title from the template.

**Rationale:** Link text and search results read the title, description, canonical address, and indexing policy. A bare address tells the reader nothing about the page behind it. An indexed console address puts a signed-in view in public search, so private routes carry `noindex`.

**Example:** A channel route states `og:*` tags and one alternate per language. A console route carries a `noindex` meta tag in its document and gets its title from `ListPage`, which sets the browser tab to the page title.

**Reviewed for:** Does every public route define its title, description, canonical address, and indexing policy, with every private route carrying a `noindex` marker? Check the route metadata.

### Show Route Failure on the Error Surface

**ID:** `litespec/packs/svelte/rendering#show-route-failure-on-the-error-surface`

**Strength:** required

**Applies to:** artifact: route

**Statement:** An uncaught route load failure MUST render on `+error.svelte`, which draws the shared problem state, while a query failure the page catches draws the page error state on the page itself with its retry command and never renders on the error surface.

**Rationale:** One error surface gives every uncaught failure the same problem state and the same recovery, so readers learn one shape and follow one path back to working state. A caught query failure recovers inside the page: the frame, the filters, and the retry command stay where the reader stands, so sending that failure to the error surface would take the reader out of a page that can recover in place.

**Example:** When the Storefront expense list load fails uncaught, `+error.svelte` shows the shared problem state with its trace identifier. The reader copies the identifier for support and follows the recovery action on the page. When the same list query fails and the page catches it, the list draws its error state with Try again and keeps its filters.

**Reviewed for:** Does every uncaught load failure render on the error surface, and does every caught query failure draw the page error state with its retry command instead? Check the error handling of each route.

## Conventions

None.
