# User Interface Verification

**Stack:** any

**Concern:** tests

This page states how a product proves its interface without asking an owner to judge spacing tokens or markup. It is for teams that ship browser or device frontends. A look that rests on taste drifts with each route, so a staged workflow carries every frontend from an approved sitemap to checked routes. The [information architecture page](ui-ia.md) states the sitemap, the decomposition table, the screen budgets, and the locked archetypes this workflow approves and checks.

## Concepts

### The Stages

Every consumer interface passes the required gates in order, with one optional visual gate between sitemap approval and golden calibration. Each gate produces an artifact the next gate consumes, so each route gains an approved job before it is built and checked geometry before it ships.

1. **Stage 1: Sitemap approval.** The agent produces one sitemap and jobs table from flows and use cases (`route`, `navGroup`, `section`, `archetype`, `job`, `commands` of 4 at most). The owner checks that every page carries one clear job and a sensible grouping: a short review of a readable table.
2. **Stage 1.5: Standalone visual reference mockup.** This gate is optional. A team may author one offline interactive HTML mockup covering palette, typography, radii, light and dark modes, and key archetype layouts. The owner approves it in a browser, and the agent promotes its CSS variables into `packages/ui/src/tokens.json` before calibrating the five live golden screens.
3. **Stage 2: Golden archetype calibration.** The agent builds five real browser-rendered interactive archetype screens: the app shell with navigation and workspace switcher, a list screen, a record detail with URL tabs, a settings screen with left sub-navigation, and a complex form or workbench. The owner opens these five live screens, gives plain visual feedback, and locks the rendered PNGs as the golden baseline.
4. **Stage 3: Constrained route implementation.** Workers build or migrate every route from the approved sitemap using locked archetypes and layout primitives alone, guarded by the route layout rule, the route line-count budget, and post-write checks.
5. **Stage 4: Geometry sensors and visual critic.** Deterministic Playwright sensors run on every route in its selected application states, and an independent vision-capable critic reviews each new or changed route against the golden baseline.

### Stage Gates

Each stage ends in an artifact the next stage consumes.

| Stage | Artifact | Approved By |
|:---|:---|:---|
| 1. Sitemap approval | Sitemap and jobs table with one job per page | Owner, in a short readable review |
| 1.5. Standalone visual mockup | Offline HTML reference with approved CSS variables | Owner, in a browser |
| 2. Golden calibration | Five rendered screens with locked PNGs | Owner, in plain visual words |
| 3. Constrained implementation | Every route built from locked archetypes | Layout rule, line budget, and post-write checks |
| 4. Sensors and critic | Sensor passes and critic scores for every route | Suite tolerances and defect tickets |

### The Five Golden Screens

The five calibration screens form the visual contract for the whole product. The owner reviews them rendered in a browser at `1440px`, `1280px`, and `390px` widths, in light and dark modes, and iterates on those five screens until they read as sharp. The locked PNGs sit under `.agents/ui-baseline/`, and each later route is judged against them. A team that ran Stage 1.5 calibrates against the tokens promoted from its approved mockup.

Claimwick locks its app shell with the workspace switcher, its expense list, its expense detail with URL tabs, its workspace settings with left sub-navigation, and its expense form. A later route that drifts from these five carries a defect in that route, with no sixth style behind it.

### Deterministic Geometry Sensors

The sensor suite runs on every route at `1440x900`, `1280x800`, and `390x844` viewports in light and dark modes. Each sensor states its pass condition, using a numeric tolerance where it measures geometry, so a run passes or fails without judgment. The suite reports each breach with its measured value, and the worker fixes the route or files a ticket.

| Sensor | Tolerance | Scope |
|:---|:---|:---|
| Column edge alignment | Top-level sections in a column share identical `left` and `right` bounding-box edges within 1px | Every route |
| Control uniformity | Buttons, inputs, and selects inside one `ActionBar` or `FieldRow` share identical height with 0 variance and vertical center alignment within 1px | Every route |
| Grid symmetry | Multi-column `MetricGrid` or card grids produce balanced desktop rows with no orphan trailing cell | Routes with grids |
| Form width cap | Main form containers on `FormPage` and `SettingsPage` stay within 720px | Form and settings routes |
| Vertical bloat cap | Non-list, non-report screens stay within 2.2 times the viewport height at `1440x900` | Non-list screens |
| Surface discipline | 3 top-level sections, cards, or drawers at most on standard archetypes (5 flat top-level sections at most on HomePage and ReportPage), and 0 nested surfaces on every route | Every route |
| Archetype width consistency | 0px difference between routes of the same archetype at one viewport | Routes sharing an archetype |
| Standalone viewport padding | The approved outer padding stays inside the viewport on standalone `EmptyState`, `AuthPage`, and `OutcomePage` screens | Standalone edge screens |
| Baseline health | 0 console errors, 0 failed requests, 0 horizontal overflow, 4.5 to 1 text contrast, 3 to 1 control and focus contrast, exactly one `h1`, visible keyboard focus, and hidden unauthorized commands | Every route |

### Application States and Interactive Overlays

`litespec ui audit` accepts `--states` with `anonymous`, `authenticated`, and `no-workspace`. It runs each route in the states that apply and uses the named storage state for authenticated routes. A route that renders a different shell, empty state, or permission set in one state does not pass because another state passes.

For each dialog, drawer, or command palette, the audit opens the overlay, checks that its bounding box is centered and not at `(0,0)`, presses `Escape`, and checks that `document.body.style.overflow` returns to its prior value and focus returns to the opening control. An overlay that traps scroll or focus after dismissal fails the route.

### Cross-Route Widths and the Default Locale

The audit compares the main content width of routes that share an archetype and reports an audit finding when one route drifts. It also checks the outer viewport padding of standalone empty, authentication, and outcome screens, where no app shell supplies the usual content frame.

On a fresh anonymous load, the audit compares `document.documentElement.lang` with the first value in the entry point's `languages`. A mismatch reports `default-locale-mismatch`, so server markup and client localization start from the same declared locale.

### Calibration in Plain Words

The owner gives plain visual feedback on the five golden screens ("too cramped", "buttons misaligned", "too noisy"), and the agent iterates those five until they read as sharp. The owner reviews readable artifacts through the workflow: the jobs table, five rendered screens, and defect tickets written in plain words.

### How Requirements Name Their Measures

The six UI quality requirements init writes name two checks. The four contrast requirements name `token-limits`, which the model check runs itself: a requirement naming `token-limits` counts as measured when the token limit checks of the same run report no finding, and the token findings carry the failure when they report one, so no result file is needed.

The two layout requirements name `route-suite`, which the rendered-page audit measures: each `litespec ui audit` run writes `route-suite.json` under `paths.checkResults`, and a passing run measures every requirement naming `route-suite`.

Claimwick's text contrast requirement names `token-limits` and stays measured while the token file meets every limit, and its reflow requirement names `route-suite` and stays measured while the latest audit reports no findings.

## Standards

### Run Geometry Sensors on Every Route

**ID:** `litespec/core/ui-verification#run-geometry-sensors-on-every-route`

**Strength:** required

**Applies to:** artifact: route

**Statement:** Every route MUST pass the deterministic geometry and health sensor suite at `1440x900`, `1280x800`, and `390x844` in light and dark modes: column edges within 1px, control height with 0 variance and centers within 1px, balanced grids with no orphan cell, form containers within 720px, non-list screens within 2.2 viewport heights, 3 top-level sections, cards, or drawers at most on standard archetypes (5 flat top-level sections at most on HomePage and ReportPage), 0 nested surfaces, matching content widths across each archetype, approved outer padding on standalone edge screens, and the baseline health checks.

**Rationale:** Alignment, uniform controls, symmetric grids, capped widths, bounded length, flat surfaces, and consistent archetype widths are visible and measurable. Numeric tolerances turn each into a pass or fail, and the health checks ride in the same pass. An overview or report needs its extra flat sections for summary metrics, a grouped table, and a chart fallback; the higher cap stays flat and read-only.

**Example:** Claimwick's expense form passes with its `max-w-2xl` container, uniform 36px controls, and one `h1` at all three viewports in both modes, while its spending report passes with 5 flat sections and a table fallback for its chart. Every list route keeps the same content width, so none reports width drift.

**Checked by:** `litespec ui audit` reports the failing sensor with its measured value for every route outside tolerance.

### Audit Each Route in Its Application States

**ID:** `litespec/core/ui-verification#audit-each-route-in-its-application-states`

**Strength:** required

**Applies to:** artifact: route

**Statement:** Every route MUST pass the sensor suite in each applicable state named by `litespec ui audit --states`.

**Rationale:** Anonymous, authenticated, and no-workspace states can render different shells, data, empty states, and commands. A pass in one state leaves the other states unproved, so the audit runs each applicable state with its matching storage state.

**Example:** Claimwick's expense list passes with an authenticated workspace and also renders its no-workspace empty state without overflow or a second `h1`.

**Checked by:** `litespec ui audit --states anonymous,authenticated,no-workspace` reports each failing route and state with its measured sensor result.

### Verify Interactive Overlay Dismissal

**ID:** `litespec/core/ui-verification#verify-interactive-overlay-dismissal`

**Strength:** required

**Applies to:** artifact: route

**Statement:** Each interactive overlay MUST center its rendered bounding box and restore body scrolling and focus after `Escape`.

**Rationale:** An overlay can look correct while it sits at the viewport origin, leaves the body scroll locked, or moves focus away from the control that opened it. Opening and dismissing the real overlay proves the interaction a screenshot cannot.

**Example:** Claimwick's invite-member dialog opens centered, closes with `Escape`, unlocks `document.body.style.overflow`, and returns focus to the invite button.

**Checked by:** `litespec ui audit` opens each dialog, drawer, and palette, checks its bounding box, presses `Escape`, and reports any overlay that leaves scrolling locked or focus outside the opening control.

### Match the Default Locale on a Fresh Anonymous Load

**ID:** `litespec/core/ui-verification#match-the-default-locale-on-a-fresh-anonymous-load`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A fresh anonymous page load MUST set `document.documentElement.lang` to the first locale in the browser entry point's `languages`.

**Rationale:** Server markup, browser language behavior, and client dictionaries need one starting locale. A mismatch makes assistive technology and the rendered copy disagree before the reader chooses a language.

**Example:** A browser entry point whose first language is `en` renders a fresh anonymous Claimwick page with `<html lang="en">`, and the audit reads `document.documentElement.lang` as `en`.

**Checked by:** `litespec ui audit` reports `default-locale-mismatch` when a fresh anonymous load has no matching `document.documentElement.lang` value.

### Review Changed Routes with an Independent Visual Critic

**ID:** `litespec/core/ui-verification#review-changed-routes-with-an-independent-visual-critic`

**Strength:** required

**Applies to:** artifact: route

**Statement:** Every new or changed route MUST be reviewed by an isolated vision-capable critic context that never built the route, scoring alignment, spacing rhythm, visual hierarchy, symmetry, golden archetype consistency, and single-job focus, with `litespec ui review --since <base>` capturing fresh screenshots beside the locked golden archetype screenshots.

**Rationale:** The builder reads intent instead of pixels. An isolated critic sees the screenshots and the golden baseline, so it reports what a person sees. Six named dimensions keep the review on the product look. A failing score produces concrete defect tickets that agents fix before the owner reviews anything. Settled by [decision/0119-audit-the-rendered-page](decision/0119-audit-the-rendered-page).

**Example:** The critic scores Claimwick's new mileage claim route against the locked expense form baseline and files "primary and cancel buttons differ in height by 4px."

**Checked by:** `litespec ui review --since <base>` records the critic score per dimension for every changed route and files defect tickets for failing scores.

## Conventions

None.

## Reference Example

This informative example demonstrates `litespec/core/ui-verification#run-geometry-sensors-on-every-route` and `litespec/core/ui-verification#review-changed-routes-with-an-independent-visual-critic`.

Claimwick adds a mileage claim route from the sitemap row for "Claim mileage for one trip." The route composes the locked `FormPage`, passes the sensor suite at all three viewports in both modes, and the independent critic scores it against the locked expense form baseline. The critic files one ticket, "cancel action sits 8px below the primary action baseline," the worker fixes the `ActionBar`, and the route ships without owner review of its pixels.
