# Svelte Stack

LiteSpec pairs its behavioral specification and contract bridge with **LiteUI** for Svelte 5 applications, using Vite, TypeScript strict mode, `@hey-api/openapi-ts`, Zod, Vitest, and Playwright.

## Runtime and Tooling

- **Build and runtime:** Vite 8 with `@sveltejs/vite-plugin-svelte` and Svelte 5 runes (`$state`, `$derived`, `$props`). Legacy `svelte/store` imports are forbidden (`LU1011`).
- **UI library and shell:** Compose screens from sealed LiteUI page frames and primitives (`@liteui/svelte`) mounted inside `@liteui/app`. Applications do not maintain copy-in UI registries, Tailwind utility sheets, or ad-hoc `<style>` blocks inside screens (`LU1001`, `LU1002`).
- **API client:** Generate typed request and response functions from `packages/api/openapi/openapi.json` with `@hey-api/openapi-ts` into `packages/api/`.
- **Type checking:** Run `svelte-check` with `strict`, `noUncheckedIndexedAccess`, `noImplicitOverride`, `noFallthroughCasesInSwitch`, and `verbatimModuleSyntax` enabled. Avoid non-const type assertions (`LU1013`) and date-only `new Date('YYYY-MM-DD')` calls (`LU1012`).

## Verification Split

Frontend verification splits cleanly between behavioral traceability and visual/UI enforcement:

- **`litespec check` (LiteSpec):** Reads screen marks, generated OpenAPI operation calls, refusal codes, permission identifiers, and navigation records through `fe-reader` to verify every screen matches its YAML records.
- **`@liteui/analyzer` (LiteUI):** Enforces `LU1001`-`LU1013` over screen and source files (no raw HTML, no raw styling, no suppressions, no nested raised surfaces, single page frame, no raw `fetch()` or `$effect()`, exhaustive refusal copy, single primary CTA, explicit confirmation verbs, filtered table recovery, no legacy stores, no date-only `Date` constructors, and no non-const assertions).
- **`@liteui/verify` (LiteUI):** Runs Playwright across phone, tablet, and desktop viewports in light and dark themes to check zero console or page errors, zero horizontal overflow, WCAG 2.2 AA contrast, focus indicators, reduced motion, and layout symmetry.
- **`vitest` and Playwright (Application):** Cover pure view helpers and critical user journeys against the running API.
