# User Interface Verification

**Stack:** any

**Concern:** tests

This page is for product teams who need to prove a frontend without judging pixels or keeping screenshot baselines. LiteSpec uses a three-tier verification pyramid: instant static gates, a fast Playwright accessibility and DOM sweep, and a deterministic Cast-seeded HTML filmstrip plus end-to-end journeys. Claimwick proves a new mileage claim route by checking generated contracts, testing its form and confirmation dialog, rendering it for review, and completing a real expense journey from a seeded workspace. The [information architecture page](ui-ia.md) states each route's one job and state set.

## Concepts

### Three-Tier Verification Pyramid

The verification stages are ordered by speed and signal. Tier 1 catches type, contract, generated-sync, dead-export, and lint defects before a browser starts. Tier 2 checks every rendered route in a real browser for runtime failures, accessibility violations, layout-breaking invariants, locale mismatches, and overlay dismissal. Tier 3 produces deterministic screenshots for human inspection without pixel-diff scoring and runs real user journeys.

Tier 1 does not replace Tier 2: a route can type-check and still leak raw keys, render two headings, or trap focus. Tier 2 does not replace Tier 3: a route can satisfy every invariant and still have poor hierarchy, weak grouping, or unclear copy. Tier 3 does not replace Tier 1 or Tier 2.

### Instant Static Gates

The instant static gates are:

- `svelte-check`, with strict TypeScript and typed `screen-contracts.generated.ts`.
- `dotnet litespec model check`.
- `dotnet litespec sync --check`.
- `dotnet litespec agent sync --check`.
- `knip`, reporting no unused files, dead exports, or orphaned module exports.
- `eslint`, with the twenty-two `@litespec` rules in the recommended config, each scoped to the files it governs: `no-raw-color` on `src/**/*.{svelte,ts}` except `app.css`; `route-imports` on `src/routes/**`; `no-non-const-assertions` on `src/routes/**`, `src/lib/modules/**`, and `src/lib/components/product/**` except generated files and `src/lib/app/api/**`; `no-style-element` on `src/routes/**`, `src/lib/components/blocks/**`, and `src/lib/components/product/**/*.svelte`; `no-unpaired-overflow-x` on `src/lib/components/blocks/**` and `src/lib/components/product/**/*.svelte`, passing `overflow-x-auto` paired with `overflow-y-hidden` on the same element or on a `role="region"` element with `tabindex="0"`; `no-sm-container-in-blocks` on `src/lib/components/blocks/**` and `src/lib/components/product/**/*.svelte`; `no-iso-date-constructor` on `src/**/*.{svelte,ts}`; `block-imports`, `no-block-outer-margin`, and `block-chrome` on `src/lib/components/blocks/**`; `logical-direction` on `src/lib/components/blocks/**` and `src/lib/components/product/**/*.svelte`; `route-layout-vocabulary` on `src/routes/**/*.svelte`; `route-template` on `src/routes/**/+page.svelte`; `no-raw-fetch` on `src/**/*.svelte` and `src/**/*.ts` except `src/lib/app/api/**` and generated files; `no-manual-query-keys` on `src/routes/**`, `src/lib/screens/**`, and `src/lib/modules/**` except generated files; `no-legacy-svelte-stores` on `src/**/*.svelte` and `src/**/*.ts`; `no-state-sync-effect` on `src/**/*.svelte` and `src/**/*.svelte.ts`; `module-entry-imports` on `src/lib/modules/**` and `src/lib/screens/**`; `use-shared-form-creator` on route, screen, and module components; `exhaustive-refusal-handling` on `src/routes/**`, `src/lib/screens/**`, and `src/lib/modules/**`; `route-permission-gate` on route and screen components; and `thin-route-script` on `src/routes/**/+page.svelte`.

The `no-raw-color` rule exempts `app.css`. The `route-imports` rule allows `#lib/components/ui/`, `#lib/components/blocks/`, `#lib/components/product/`, `#lib/app/` helpers, `@sveltejs/kit`, and `#lib/modules/<m>/index.ts`, checks a dynamic `import()` with a static source the same way, and refuses `#lib/app/api/` in page files. The `no-non-const-assertions` rule rejects assertions except `as const`, exempting generated files and the API client folder. The `no-style-element` rule rejects `<style>` blocks in routes, blocks, and product components. The `block-imports` rule forbids a block from importing a module internal or a route file.

The `route-layout-vocabulary` rule rejects spacing, sizing, typography, color, border, radius, and shadow utilities, arbitrary values, and inline styles in route markup, and leaves arrangement classes such as `flex`, `grid`, and `items-center` open. The `no-block-outer-margin` rule rejects an outer margin, `mx-auto`, or a fixed width on the root of an item. The `block-chrome` rule rejects a frame on the root of an item whose usage contract says `ownsChrome` is false.

The `route-template` rule rejects a route that does not render the template its screen's contract names, and rejects a `+page.svelte` with no `litespec` screen mark when a generated screen contract file exists. The `logical-direction` rule rejects physical direction classes. A consumer may add rules for its own files beside the recommended config, such as `vitest/expect-expect` on test files for the test assertion standard in the Svelte pack testing page.

### Fast Playwright Structural and Accessibility Sweep

`litespec ui audit`, `route-health.spec.ts`, and `@axe-core/playwright` run against a seeded local stack. The matrix covers `light` and `dark`, `1440x900` and `390x844`, shared-component containers at `390px` and `768px`, a `prefers-reduced-motion: reduce` rendering, `en` and `nl`, a `TZ=America/New_York` rendering, `anonymous` and `authenticated`, and each applicable `no-workspace` state. Key/changed routes and every route state are checked in their real rendered form.

Runtime failures are:

- `page-exception-unhandled`: an uncaught page exception.
- `page-console-error`: a console error.
- `page-request-failed`: a failed same-origin 4xx or 5xx request.
- `page-accessibility-failed`: a `@axe-core/playwright` critical or serious violation.

The seven surgical DOM invariants are:

1. `heading-missing` or `heading-duplicate`: exactly one visible `<h1>` per route state.
2. `horizontal-overflow`: zero horizontal overflow.
3. `card-nesting-invalid`: zero Card-in-Card nesting, checked by `document.querySelectorAll('[data-slot="card"] [data-slot="card"]')`.
4. `raw-text-leak`: zero leaked raw i18n keys, raw UUIDs, `undefined`, `NaN`, or `[object Object]` in visible DOM text.
5. `default-locale-mismatch`: `document.documentElement.lang` matches the expected locale.
6. `overlay-escape-failed`, `overlay-scroll-locked`, `overlay-focus-lost`, `focus-visible-missing`: `Escape` closes open dialogs and sheets, unlocks body scroll, restores focus, and leaves visible focus.
7. No unintended inner vertical scrollbar: no element outside a `role="region"` scroll container shows a `scrollHeight` more than 1px above its `clientHeight`.

### Route Health Codes

Beyond the seven DOM invariants, the sweep measures the rendered page against the layout contract with eleven codes. Each code names what was measured, and a finding carries the number, the selector, and the route. A region is a template region or a layout primitive marked with `data-region`, and the page marks its state with `data-state` and each offered command with `data-command`.

| Code | Meaning | Level |
|:---|:---|:---|
| `frame-left-edge-drift` | A top-level region inside `main` starts more than 1 px from the content edge of its frame, which is the nearest element above it that the shell or the page marks with `data-frame`, or `main` when none is marked | Blocks |
| `text-too-small` | Visible text, other than text only a screen reader reads, is under 12 px | Blocks |
| `target-too-small` | An interactive element is under 24 px, or under 44 px below 40 rem; a checkbox, radio, or switch counts its label, and a link inside running text is exempt | Blocks |
| `command-missing` | A command the screen record offers has no visible control marked `data-command` with its use case identifier | Blocks |
| `state-missing` | A state the screen record declares is not drawn when the page is visited with `litespec-state=<state>` | Blocks |
| `spacing-off-scale` | The gap between the children of a region is not a spacing role | Warns |
| `chrome-doubled` | A framed region sits inside another framed region | Warns |
| `fact-repeated` | The same figure appears in two regions of one state, except in a document region or an alert | Warns |
| `primary-action-count` | A page, or a dialog, holds more than one primary button | Warns |
| `command-zone` | Offered commands appear in more than one top-level region, row and bulk commands excepted | Warns |
| `card-row-height` | Cards in one grid row differ in height by more than 1 px | Warns |

A state root is an element with `data-state` and no `data-slot`, because UI primitives use `data-state` for open, closed, and checked. A page that offers commands and marks none with `data-command` gets a note for `command-missing` and `command-zone`, and a page whose default view marks no state gets one for `state-missing`, so a page that does not carry the markers is reported as not evaluated and never as passed. A project cannot lower a code's level through `ui.verification.checks`.

### Application States

`litespec ui audit` accepts `--states`. Applicable states are `anonymous`, `authenticated`, and `no-workspace`, each run with its matching setup: no stored session for a fresh anonymous load, matching storage state when authenticated, and an authenticated session without a selected or created workspace for no-workspace.
Anonymous, authenticated, and no-workspace renders can have different shells, data, empty states, permissions, and commands, so each applicable state is proved in its own rendered form and still carries exactly one visible `<h1>`.

### Interactive Overlay Dismissal

Dialogs, sheets, drawers, command palettes, and other open overlays are tested by opening the real overlay, pressing `Escape`, and checking dismissal, body scrolling, and focus; no pixel check asks whether an overlay is centered.
Claimwick's invite-member dialog opens from the members screen, closes with `Escape`, unlocks `document.body.style.overflow`, and returns focus to the invite button.

### Cast-Seeded HTML Filmstrip

`filmstrip.mjs` renders key or changed routes in `light` and `dark`, desktop, tablet, and mobile, using deterministic `.litespec/cast.yaml` seeding and a frozen `today:` clock. It writes one static HTML review page at `.agents/ui-preview/index.html`. The page lets a person inspect rendered output quickly; it is not a pixel-diff baseline.

In a starter consumer the command is `node tests/routes/filmstrip.mjs [route ...] [--base-url=<address>] [--out=<path>] [--states=<a,b>] [--today=<YYYY-MM-DD>]`: with no route it renders the routes of `route-health.spec.ts`, `--base-url` defaults to `PLAYWRIGHT_TEST_BASE_URL` or `http://localhost:5173`, `--out` defaults to `.agents/ui-preview/index.html`, `--states` adds each state as `?litespec-state=<state>`, and `--today` overrides the frozen date from `.litespec/cast.yaml`. An unknown option or a missing or malformed value exits 2 with the usage and writes nothing; a route that cannot be captured is named on stderr and in the page, and the command exits 1 after writing the page.

The desktop frames use `1280x900` and `1440x900`. The tablet frame uses `768px`. The mobile frame uses `390x844`, plus a `320px` check. Light and dark frames use the same seeded data, route, viewport, locale, and frozen time. The reviewer checks visual alignment, layout consistency, and zero jumping across sibling routes. Shared components can be included when a changed route does not isolate a component-level defect.

### End-to-End Flow Journeys

`journeys.spec.ts` runs six to eight real interactive Playwright user journeys against the seeded stack, covering a representative set of the product's critical work with deterministic data from `.litespec/cast.yaml`.
Journeys drive real controls, forms, dialogs, refusals, navigation, and settings changes; they are not screenshot checks.
Claimwick runs journeys such as drafting, editing, submitting, and correcting an expense; attaching a receipt; approving or rejecting an expense; filtering a list; inspecting a spending report; updating workspace settings; and switching theme, language, or detail level.

### Shared Component Stress Content

Shared components are checked with long content, empty content, a single item, narrow containers at `390px` and `768px`, a second language with a different date order, both color schemes, a `prefers-reduced-motion: reduce` rendering, and a `TZ=America/New_York` rendering in which calendar dates keep their stated day. Component checks show stress states once before those components spread across routes.

A component reviewed only with short sample values fails where values vary: a long name wraps, an empty list has no content, a single row changes alignment, a narrow container clips content, and a second language reorders the date.

### UI Settings

A project can tune copy casing, breadcrumbs, and screen composition limits. How a page is drawn, including header anatomy, surface style, dialog button order, and motion, is fixed by the shared component package. Each `ui` setting is optional; a value in the project file wins over its default. The table below lists every setting with its values and its default.

| Setting | Values | Default |
|:---|:---|:---|
| `ui.copy.casing` | `title-case`, `sentence-case`, `none` | `sentence-case` |
| `ui.copy.buttons` | `title-case`, `sentence-case`, `none`, or unset | Unset, so it inherits `casing` |
| `ui.copy.headings` | `title-case`, `sentence-case`, `none`, or unset | Unset, so it inherits `casing` |
| `ui.copy.tabs` | `title-case`, `sentence-case`, `none`, or unset | Unset, so it inherits `casing` |
| `ui.copy.breadcrumbs` | `title-case`, `sentence-case`, `none`, or unset | Unset, so it inherits `casing` |
| `ui.copy.acronyms` | An acronym list | An empty list |
| `ui.copy.properNouns` | A proper noun list | An empty list |
| `ui.breadcrumbs.mode` | `rooted-at-home`, `section-only`, `back-link`, `off` | `rooted-at-home` |
| `ui.breadcrumbs.includeActiveTab` | `true`, `false` | `true` |
| `ui.limits.sections` | A number | `3` |
| `ui.limits.formFields` | A number | `6` |
| `ui.limits.offers` | A number | `4` |

Only `ui.limits.offers` is enforced by `model check`. No check reads `ui.limits.sections` or `ui.limits.formFields`, so setting either one bounds nothing.

## Standards

### Run Instant Static Gates

**ID:** `litespec/core/ui-verification#run-instant-static-gates`

**Strength:** required

**Applies to:** artifact: any; when: project

**Statement:** Every frontend change MUST pass `svelte-check`, `dotnet litespec model check`, `dotnet litespec sync --check`, `dotnet litespec agent sync --check`, `knip`, and `eslint`, which runs every `@litespec` rule in the recommended configuration of `@litespec/eslint-plugin`, with `no-raw-color` exempting `app.css`.

**Rationale:** Static checks catch type drift, stale generated contracts, model drift, agent instruction drift, dead exports, and forbidden styling or import patterns before a slower browser run.

**Example:** Claimwick changes a screen record, runs generated sync, and fails `svelte-check` until a generated route parameter is supplied; `knip` then reports a dead module export left by an old table component.

**Checked by:** `svelte-check`, `dotnet litespec model check`, `dotnet litespec sync --check`, `dotnet litespec agent sync --check`, `knip`, and `eslint` exit zero on the changed project.

### Run Route Health on Every Route

**ID:** `litespec/core/ui-verification#run-route-health-on-every-route`

**Strength:** required

**Applies to:** artifact: route

**Statement:** Every route MUST pass `route-health.spec.ts`, which checks runtime failures, `@axe-core/playwright` critical or serious violations, seven DOM invariants, the eleven route health codes, `light` and `dark`, `1440x900` and `390x844`, shared-component containers at `390px` and `768px`, a `prefers-reduced-motion: reduce` rendering, `en` and `nl`, a `TZ=America/New_York` rendering, `anonymous` and `authenticated`, and every applicable route state.

**Rationale:** The checks read observable browser health rather than pixel accuracy, so they catch broken pages, inaccessible controls, raw leaks, duplicate headings, overflow, unintended inner scrollbars, invalid nesting, locale mismatches, motion under reduced-motion rendering, dates that shift with the time zone, and broken overlays without brittle visual noise.

**Example:** Claimwick's mileage claim form passes in light and dark modes, at desktop and mobile widths, in `390px` and `768px` containers, under reduced-motion rendering and `TZ=America/New_York`, and in English and Dutch, with one `<h1>`, no raw i18n keys, no Card-in-Card nesting, no horizontal overflow, no unintended inner vertical scrollbar, and no console or request errors; its confirmation dialog also restores scroll and focus after `Escape`.

**Checked by:** `route-health.spec.ts` and `litespec ui audit` report each failed runtime check, accessibility violation, DOM invariant, route health code, viewport, container width, color scheme, motion rendering, locale, time-zone rendering, and route state for every route.

### Audit Each Route in Its Application States

**ID:** `litespec/core/ui-verification#audit-each-route-in-its-application-states`

**Strength:** required

**Applies to:** artifact: route

**Statement:** Every route MUST pass Tier 1 and Tier 2 verification in each applicable state named by `litespec ui audit --states`.

**Rationale:** Anonymous, authenticated, and no-workspace states can render different shells, data, empty states, and commands. A pass in one state leaves the other applicable states unproved, so the audit runs each applicable state with its matching setup.

**Example:** Claimwick's expense list passes with an authenticated workspace and also renders its no-workspace empty state without overflow, a second `<h1>`, or raw status text.

**Checked by:** `litespec ui audit` reports each failing route and application state with its measured check result.

### Verify Interactive Overlay Dismissal

**ID:** `litespec/core/ui-verification#verify-interactive-overlay-dismissal`

**Strength:** required

**Applies to:** artifact: route

**Statement:** Each interactive overlay MUST close on `Escape`, unlock body scrolling, restore focus to the opening control, and leave a visible focus indicator.

**Rationale:** An overlay can look correct while it leaves body scrolling locked, moves focus away from the control that opened it, or hides the visible focus indicator; opening and dismissing the real overlay proves the interaction a screenshot cannot.

**Example:** Claimwick's invite-member dialog opens centered, closes with `Escape`, unlocks `document.body.style.overflow`, returns focus to the invite button, and shows a visible focus ring on that button.

**Checked by:** `route-health.spec.ts` opens each dialog, sheet, drawer, palette, and other overlay, presses `Escape`, checks body scroll restoration and focus restoration, and reports `overlay-escape-failed`, `overlay-scroll-locked`, `overlay-focus-lost`, or `focus-visible-missing`.

### Match the Default Locale on a Fresh Anonymous Load

**ID:** `litespec/core/ui-verification#match-the-default-locale-on-a-fresh-anonymous-load`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A fresh anonymous page load MUST set `document.documentElement.lang` to the first locale in the browser entry point's `languages`.

**Rationale:** Server markup, browser language behavior, and client dictionaries need one starting locale. A mismatch makes assistive technology and the rendered copy disagree before the reader chooses a language.

**Example:** A browser entry point whose first language is `en` renders a fresh anonymous Claimwick page with `<html lang="en">`, and the audit reads `document.documentElement.lang` as `en`.

**Checked by:** `litespec ui audit` reports `default-locale-mismatch` when a fresh anonymous load has no matching `document.documentElement.lang` value.

### Render Cast-Seeded HTML Filmstrip

**ID:** `litespec/core/ui-verification#render-cast-seeded-html-filmstrip`

**Strength:** required

**Applies to:** artifact: route

**Statement:** The `filmstrip.mjs` command MUST render every key or changed route in `light` and `dark` across desktop (`1440x900`), tablet (`768px`), and mobile (`390x844` plus a `320px` check) into one static HTML filmstrip at `.agents/ui-preview/index.html`, using deterministic `.litespec/cast.yaml` seeding and frozen `today:`.

**Rationale:** A reproducible seeded render gives a person a fast visual review packet without brittle pixel-diff baselines or generated screenshot drift. Checking visual alignment, layout consistency, and zero jumping across sibling routes catches width and frame shifts that a single viewport misses.

**Example:** Claimwick renders a new mileage claim route from its Cast seed with `today:` frozen, then a reviewer compares light, dark, desktop, tablet, and mobile frames at `.agents/ui-preview/index.html` and checks visual alignment, layout consistency, and zero jumping across sibling routes.

**Checked by:** `filmstrip.mjs` writes `.agents/ui-preview/index.html`; inspect light, dark, desktop, tablet, and mobile frames, including the `320px` check, for every key or changed route.

### Run End-to-End Flow Journeys

**ID:** `litespec/core/ui-verification#run-end-to-end-flow-journeys`

**Strength:** required

**Applies to:** artifact: any; when: project

**Statement:** Every product MUST run six to eight real interactive Playwright user journeys against a deterministic Cast-seeded stack in `journeys.spec.ts`.

**Rationale:** Real journeys prove that screens compose into working user work, not only that isolated routes render without a measured defect.

**Example:** Claimwick runs journeys for drafting, editing, submitting, and correcting an expense, approving or rejecting an expense, attaching a receipt, filtering a list, inspecting a report, updating settings, and switching theme or language.

**Checked by:** `journeys.spec.ts` runs six to eight Cast-driven interactive flows against the seeded stack and reports each failed user step.

### Read UI Settings from the Project File

**ID:** `litespec/core/ui-verification#read-ui-settings-from-the-project-file`

**Strength:** required

**Applies to:** artifact: any; when: project

**Statement:** The audit and the static checks MUST read each `ui` setting from the explicit project file value when one is stated and from its default otherwise, and read no project setting for header anatomy, surface style, dialog button order or motion, which the shared component package fixes.

**Rationale:** A project states what its pages say and which composition limits its screens keep; the package states how pages are drawn. A drawing setting per project would let two projects on one package disagree about the same component, and would make the audit prove a choice the package already made.

**Example:** Claimwick states `ui.copy.casing: sentence-case`, so the casing check reads sentence case for its labels. It states no header setting, because its headers come from shared components.

**Checked by:** `litespec ui audit` reads explicit `ui` values from `.litespec/project.yaml`, uses documented defaults when none are stated, and tags each finding with its check id.

### Render Shared Components with Stress Content

**ID:** `litespec/core/ui-verification#render-shared-components-with-stress-content`

**Strength:** required

**Applies to:** artifact: component

**Statement:** Every shared component MUST render a long value, an empty value, a single item, a narrow container at `390px` and at `768px`, a second language with a different date order, both color schemes, a `prefers-reduced-motion: reduce` rendering with no non-essential motion, and a `TZ=America/New_York` rendering in which calendar dates keep their stated day.

**Rationale:** A component reviewed only with short sample values fails where values vary, while checking each stress state once before spreading the component keeps one defect from reaching every route.

**Example:** Claimwick's component checks render its fact list with a long project name, an empty receipts list, a single payment row, narrow containers at `390px` and `768px`, German date order, both color schemes, no motion under reduced-motion rendering, and the submitted date on its stated day under `TZ=America/New_York`.

**Checked by:** `component-stress.spec.ts` exercises a long value, an empty value, a single item, narrow containers at `390px` and `768px`, a second language with a different date order, both color schemes, reduced-motion rendering, and `TZ=America/New_York` date fidelity.

## Conventions

None.

## Reference Example

This informative example demonstrates `litespec/core/ui-verification#run-instant-static-gates`, `litespec/core/ui-verification#run-route-health-on-every-route`, `litespec/core/ui-verification#render-cast-seeded-html-filmstrip`, `litespec/core/ui-verification#run-end-to-end-flow-journeys`, and `litespec/core/ui-verification#render-shared-components-with-stress-content`.

Claimwick adds a mileage claim route from the sitemap row for "Claim mileage for one trip." The route uses generated screen-contract types, composes shared components, passes `svelte-check`, `knip`, `eslint`, model checks, and generated sync checks, passes `route-health.spec.ts` in light and dark modes at `1440x900` and `390x844`, in `390px` and `768px` containers, under reduced-motion rendering and `TZ=America/New_York`, and in English and Dutch, renders a Cast-seeded filmstrip, runs a real interactive expense journey, and checks its shared fact list with stress content.
