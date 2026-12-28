# Svelte Frontend

LiteSpec frontends use Svelte 5 with runes (`$state`, `$derived`, `$props`), SvelteKit, TypeScript strict mode, Tailwind CSS v4, `@hey-api/openapi-ts`, TanStack Query (`@tanstack/svelte-query`), and Zod. Detailed stack rules live in the [Svelte Pack](../packs/svelte/README.md).

## Route and Contract Architecture

Every route under `src/routes/` serves one screen record declared under `.litespec/behavior/entry-points/<app>/screens/`.

- **Generated API client:** Generate typed SDK functions, Zod response/request schemas, and TanStack Query keys directly from the backend OpenAPI document into `packages/api/`. Never hand-write `fetch` calls or manual query-key arrays in routes.
- **Generated screen contracts:** `litespec sync` emits screen contract metadata, navigation items, and permission gates so renamed use cases, permissions, or route parameters fail `svelte-check` at compile time.
- **Thin routes, pure helpers:** Keep `+page.svelte` files focused on composing page templates, UI Registry blocks, and feature components. Place formatting, refusal-code translation, and state derivation in pure TypeScript modules rather than `$effect` sync loops.
- **Localized copy:** Keep all user-visible labels, error messages, and refusal translations in per-locale dictionaries (`svelte-i18n`) with zero hardcoded UI strings.

## ESLint Enforcement (`@litespec/eslint-plugin`)

LiteSpec ships `@litespec/eslint-plugin` to catch Svelte and TanStack Query anti-patterns automatically during `pnpm lint`:

- `@litespec/no-legacy-svelte-stores`: Use Svelte 5 runes and `$app/state` instead of `svelte/store` or `$app/stores`.
- `@litespec/no-state-sync-effect`: Use `$derived` instead of `$effect` blocks that copy state into `$state`.
- `@litespec/no-manual-query-keys`: Always read query keys from the generated API package.
- `@litespec/use-shared-form-creator`: Build forms through the shared form entry point.
- `@litespec/route-permission-gate` and `@litespec/route-template`: Keep every route bound to its declared permission gate and page template.
- `@litespec/route-layout-vocabulary`, `@litespec/block-chrome`, `@litespec/no-block-outer-margin`, and `@litespec/logical-direction`: Keep layout primitives, block margins, and RTL-safe spacing consistent.

See the [Svelte Pack](../packs/svelte/README.md) for data loading, rendering, structure, and Playwright verification rules.
