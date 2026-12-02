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
5. **Stage 4: Geometry, craft, and accessibility sensors plus visual critic.** Deterministic Playwright geometry, craft contract, and `axe-core` accessibility sensors run on every route in its selected application states, and an independent vision-capable critic reviews each new or changed route against the golden baseline.

### Stage Gates

Each stage ends in an artifact the next stage consumes.

| Stage | Artifact | Approved By |
|:---|:---|:---|
| 1. Sitemap approval | Sitemap and jobs table with one job per page | Owner, in a short readable review |
| 1.5. Standalone visual mockup | Offline HTML reference with approved CSS variables | Owner, in a browser |
| 2. Golden calibration | Five rendered screens with locked PNGs | Owner, in plain visual words |
| 3. Constrained implementation | Every route built from locked archetypes | Layout rule, line budget, and post-write checks |
| 4. Sensors and critic | Geometry, craft, and `axe-core` passes and critic scores for every route | Suite tolerances and defect tickets |

### The Three-Tier Verification Model

Three tiers decide what blocks a route. Tier 1 applies to every consumer by default; tiers 2 and 3 let a consumer tune strictness without weakening tier 1.

Tier 1 is Universal Visual Physics, and every check in it defaults to `block`. A route ships with zero element overlaps, zero horizontal overflow, control and border contrast at 3 to 1 or better, reliable overlay `Escape` dismissal with no scroll lock leak, exactly one `h1`, zero raw i18n keys in the rendered copy, total layout shift per navigation within the project limit, no raw identifiers in visible copy, and focus on the main region at the top after navigation. A Claimwick route that overlaps two controls or leaks `body` scroll after `Escape` fails regardless of profile.

Tier 2 is Density Profiles under `ui.verification.profile`. A consumer selects `compact`, `standard`, `spacious`, or `custom`. The profile states its default `minControlGapPx`, its `controlHeightPx`, and its `cardInCard` level, so one named choice moves spacing, control height, and nesting tolerance together. Claimwick ships on `standard`, and a dense operations console selects `compact` for tighter gaps at the same contrast floor.

Tier 3 is Per-Sensor Overrides. A consumer sets each named sensor to `block`, `warn`, or `off` under `ui.verification.checks`, and excludes named routes under `ui.verification.exceptRoutes` with a reason. An override never weakens tier 1 physics on a covered route; it tunes a density or contract sensor where the product can prove the exception. A Claimwick read-only page excludes the card nesting sensor for its hero while its expense routes keep the default.

### The Five Golden Screens

The five calibration screens form the visual contract for the whole product. The owner reviews them rendered in a browser at `1440px`, `1280px`, and `390px` widths, in light and dark modes, and iterates on those five screens until they read as sharp. The locked PNGs sit under `.agents/ui-baseline/`, and each later route is judged against them. A team that ran Stage 1.5 calibrates against the tokens promoted from its approved mockup.

Claimwick locks its app shell with the workspace switcher, its expense list, its expense detail with URL tabs, its workspace settings with left sub-navigation, and its expense form. A later route that drifts from these five carries a defect in that route, with no sixth style behind it.

### Deterministic Geometry Sensors

The sensor suite runs on every route at desktop (`1440x900` and `1280x800`), narrow-desktop (`1120px` and `1024px` widths), and mobile (`390x844`) in light and dark modes. Each sensor states its pass condition, using a numeric tolerance where it measures geometry, so a run passes or fails without judgment. The suite reports each breach with its measured value, and the worker fixes the route or files a ticket. Geometry sensors check layout physics, craft contract sensors check the [craft contracts](ui-craft.md), and the `axe-core` sensor checks accessibility in the same pass.

| Sensor | Tolerance | Scope |
|:---|:---|:---|
| Column edge alignment | Top-level sections in a column share identical `left` and `right` bounding-box edges within 1px | Every route |
| Control uniformity | Buttons, inputs, and selects inside one `ActionBar` or `FieldRow` share identical height with 0 variance and vertical center alignment within 1px, measuring a field drawn by a wrapper (an amount beside its currency) by that wrapper | Every route |
| Grid symmetry | Multi-column `MetricGrid` or card grids produce balanced desktop rows with no orphan trailing cell | Routes with grids |
| Form width cap | Main form containers on `FormPage` and `SettingsPage` stay within 720px | Form and settings routes |
| Vertical bloat cap | Non-list, non-report screens stay within 2.2 times the viewport height at `1440x900` | Non-list screens |
| Surface discipline | 3 top-level sections, cards, or drawers at most on standard archetypes (5 flat top-level sections at most on HomePage and ReportPage) read through the `surfaceCount` policy sensor, and 0 nested surfaces on every route as a universal rule; a surface needs its own fill and a frame (a border on three sides or rounded corners), so a band joined into a card, a part inside a control, a badge, a box narrower than 48px, and a frame around a picture are not surfaces | Every route |
| Archetype width consistency | 0px difference between routes of the same archetype at one viewport | Routes sharing an archetype |
| Standalone viewport padding | The approved outer padding stays inside the viewport on standalone `EmptyState`, `AuthPage`, and `OutcomePage` screens | Standalone edge screens |
| Baseline health | 0 console errors, 0 failed requests, 0 horizontal overflow, 4.5 to 1 text contrast, 3 to 1 control and focus contrast, exactly one `h1`, visible keyboard focus, and hidden unauthorized commands | Every route |

The twenty-seven browser sensors below give each check a stable id that `ui.verification.checks` and `ui.verification.exceptRoutes` cite for tier 3 overrides. Each row states the sensor id, the finding code the audit reports, whether the sensor is universal (Tier 1) or policy (Tier 2), and the `ui` knob that governs a policy sensor. A consumer sets each sensor to `block`, `warn`, or `off` under `ui.verification.checks` and excludes named routes under `ui.verification.exceptRoutes` with a reason, exactly like a geometry sensor.

The `axe-core` sensor runs the `axe-core` ruleset against the rendered page in each state and mode and fails the route on any critical or serious violation. A Claimwick expense route that passes geometry but renders a destructive delete as a gray outline fails `destructive-action-tone-invalid`, and a route with an `axe-core` serious violation fails before the critic scores it. A Claimwick mileage claim route that moves its heading after a click fails `route-shift-failed`, and an expense detail that shows a raw identifier in its visible copy fails `raw-identifier-shown`.

| Sensor ID | Finding Code | Kind | Governed By | What Fails |
|:---|:---|:---|:---|:---|
| `overlap` | `element-overlap-shown` | universal | `none` | The header title and controls, or two header controls, intersect by more than 1px |
| `svgLabelCollision` | `chart-label-overlap-shown` | universal | `none` | Two visible SVG `text` boxes in one `svg` intersect |
| `minControlGap` | `control-gap-failed` | universal | `none` | A control sits less than the profile `ControlGapPx` from a `thead` or `hr` it overlaps horizontally, skipping a control in a fixed layer that floats over the page |
| `radiusConsistency` | `surface-radius-invalid` | universal | `none` | Top-level framed surfaces (border on 4 sides, radius at least 6px, at least 200 by 60) use more than one radius |
| `buttonContrast` | `button-contrast-failed` | universal | `none` | A labelled button whose fill differs from its background but by less than 1.15 contrast while its border stays below 2.5, or an unframed button sits in a header or toolbar; a fill equal to its background is an outline button, read by its border |
| `cursorPointer` | `control-cursor-missing` | universal | `none` | An enabled button or `[role=tab]` does not compute `cursor: pointer` |
| `noDoubleBorders` | `tab-border-duplicate` | universal | `none` | A tablist with an inset shadow sits in a parent with a bottom border |
| `noTableBottomGap` | `table-footer-gap-invalid` | universal | `none` | A table inside a surface with no footer leaves more than 6px below it |
| `tabLayoutJump` | `tab-position-invalid` | universal | `none` | Clicking a tab moves the first page-level tablist by more than 2px, or changes the header actions text list |
| `routeStability` | `route-shift-failed` | universal | `ui.verification.checks.routeStability.maxShift` | Total layout shift per navigation above `maxShift` (default `0.02`), main column drift over 1px, missing stable scrollbar gutter, heading move across font ready, or a replaced sub-navigation node (checks `litespec/core/ui-stability#preserve-frame-stability-during-navigation`, `litespec/core/ui-stability#keep-the-shell-and-column-geometry-across-screens`, and `litespec/core/ui-stability#self-host-fonts-with-metric-fallbacks`) |
| `rawIdentifierLeak` | `raw-identifier-shown` | universal | `none` | Visible copy in main or an open dialog shows a raw UUID or GUID outside `code`, `pre`, `kbd`, closed `details`, inputs, and `[data-allow-identifier]` (checks `litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing`) |
| `navigationFocusContinuity` | `navigation-focus-lost` | universal | `none` | Focus is not on `main h1` or the main region, or scroll is not at the top, after navigation (checks `litespec/core/ui-stability#preserve-frame-stability-during-navigation`) |
| `formGridParity` | `form-row-invalid` | policy | `none` | Same-row inputs differ in height by more than 2px, an unexplained gap wider than 25 percent of the form appears, or a submit button wider than 320px appears from a 640px viewport up (on a phone a full-width submit is expected) |
| `breadcrumbContract` | `breadcrumb-invalid` | policy | `ui.breadcrumbs` | No link home, or the active tab is missing from the trail when `includeActiveTab` is true |
| `noUncardedContent` | `section-surface-missing` | policy | `none` | A `dl` or record section sits on the page canvas outside a surface while the surfaces style is `carded` |
| `destructiveActionTone` | `destructive-action-tone-invalid` | policy | `ui.actions` | A button whose label is a destructive verb followed by the thing it acts on (`Delete Expense`, not a bare `Cancel`) does not match the danger selector |
| `overlayButtonOrder` | `overlay-button-order-invalid` | policy | `none` | In an open dialog footer, Cancel is not on the configured side of the primary |
| `headerAnatomy` | `header-anatomy-invalid` | policy | `none` | The header actions cluster holds a badge, `role=status`, `aria-haspopup=dialog`, or `role=radiogroup` (when `actionsOnlyRight`), heights differ by more than 2px (when `uniformActionHeight`), the primary is not at `primaryPosition`, or more than `maxActions` labelled actions appear |
| `casingConsistency` | `copy-casing-invalid` | policy | `ui.copy` | A button, tab, `h1` or `h2`, or breadcrumb label breaks its role casing, skipping acronyms, record names marked `data-name`, dates in a `time` element, text hidden from assistive technology, the description a control names in `aria-describedby`, numbers, dates, amounts, file names, strings over 50 characters, and strings ending in `.`, `?`, or `!`; a hyphenated word is judged by its first part |
| `headerGeometry` | `page-header-height-invalid` | policy | `none` | Routes of one `(archetype, headerVariant)` group differ by more than 2px from the group median in header height or `h1` top at desktop, or in `h1` top at mobile (checks `litespec/core/ui-stability#keep-the-shell-and-column-geometry-across-screens`) |
| `surfaceCount` | `surface-count-exceeded` | policy | `ui.verification.checks` | More top-level sections, cards, or drawers than the archetype budget allows: 3 at most on standard archetypes, 5 at most on `HomePage` and `ReportPage` |
| `loadingFrameStability` | `loading-frame-collapsed` | policy | `none` | A frame after navigation lacks the floorplan header, shows a busy status element while the header is absent, or renders the `h1` at an unsettled size (checks `litespec/core/ui-stability#preserve-frame-stability-during-navigation`) |
| `amountTypographyConsistency` | `amount-typography-inconsistent` | policy | `none` | Amount elements (default `[data-amount]`) use more than one font family or miss `tabular-nums` in `font-variant-numeric` (checks `litespec/core/ui-craft#place-list-counts-and-pagination-in-the-table-footer`) |
| `duplicateMetricOrAction` | `duplicate-metric-or-action` | policy | `none` | One non-zero amount appears in two top-level surfaces, or a header action label equals the selected tab label or an empty-state button label (checks `litespec/core/ui-craft#enforce-top-down-tab-authority-and-header-anatomy` and `litespec/core/ui-craft#contain-record-detail-sections-in-surfaces`) |
| `textWrapsPerCharacter` | `text-wrap-invalid` | universal | `none` | A value wraps mid-word instead of at word boundaries (checks `litespec/core/ui-craft#choose-layout-from-the-container-not-the-content`) |
| `repeatedStatusText` | `status-text-duplicate` | universal | `none` | A status, an amount, or a date appears twice on one screen (checks `litespec/core/ui-craft#state-each-fact-once-per-screen`) |
| `sideBySideTopEdge` | `section-top-invalid` | universal | `none` | Cards placed side by side start on different top edges (checks `litespec/core/ui-craft#share-one-section-anatomy`) |

The `axe-core` sensor runs beside the twenty-seven browser sensors with the same override rules and fails the route on any critical or serious violation in any state or mode.

### UI Settings

A project tunes only what concerns what its pages say and which checks block: copy casing, destructive verbs, breadcrumbs, the density profile and sensor levels. How a page is drawn (header anatomy, surface style, dialog button order, motion) is fixed by the LiteSpec UI package, so it is not a project setting. Each `ui` setting is optional; a value in the project file wins over its default. The table below lists every setting with its values and its default.

| Setting | Values | Default |
|:---|:---|:---|
| `ui.actions.destructiveVerbs` | A verb list merged with the base verbs | The base verbs |
| `ui.actions.destructiveSelector` | A selector string | Unset, so the semantic fallback applies |
| `ui.copy.casing` | `title-case`, `sentence-case`, `none` | `title-case` |
| `ui.copy.buttons` | `title-case`, `sentence-case`, `none`, or unset | Unset, so it inherits `casing` |
| `ui.copy.headings` | `title-case`, `sentence-case`, `none`, or unset | Unset, so it inherits `casing` |
| `ui.copy.tabs` | `title-case`, `sentence-case`, `none`, or unset | Unset, so it inherits `casing` |
| `ui.copy.breadcrumbs` | `title-case`, `sentence-case`, `none`, or unset | Unset, so it inherits `casing` |
| `ui.copy.acronyms` | An acronym list | An empty list |
| `ui.breadcrumbs.mode` | `rooted-at-home`, `section-only`, `back-link`, `off` | `rooted-at-home` |
| `ui.breadcrumbs.includeActiveTab` | `true`, `false` | `true` |
| `ui.verification.profile` | `compact`, `standard`, `spacious`, `custom` | `standard` |
| `ui.verification.checks` | Per-sensor `block`, `warn`, or `off` | The profile default level |
| `ui.verification.checks.routeStability.maxShift` | A number | `0.02` |
| `ui.verification.exceptRoutes` | A route list with a reason | An empty list |

### Page Markers

The shared component library sets page markers, never a route. Sensors find page parts by marker and only guess when a page sets none. When a page holds at least one element with a role's marker, the sensor reads only the marked elements for that role and ignores the structural guess.

| Marker | Put It On | Sensors | Guess Without It |
|:---|:---|:---|:---|
| `data-archetype="<Name>"` | Root element of a floorplan; value names the screen record archetype | `form-width-exceeded`, `vertical-bloat-exceeded`, `surfaceCount`, `archetype-width-drift`, `headerGeometry` | Screen record archetype; unmarked routes with large tables read as lists |
| `data-header-title` | Element holding the page title text, when not an `h1` or `h2` | `overlap` | `h1`, `h2` in the header |
| `data-header-actions` | Container of page-level commands in the header, commands only | `headerAnatomy`, `tabLayoutJump`, `duplicateMetricOrAction` | `main header [role=toolbar]`, then the last `div` or `nav` of `main > header` |
| `data-lead` | Lead paragraph under the page title | `headerGeometry` | First `p` of the header, `.lead` |
| `data-badge` | Status badge or count pill | `headerAnatomy` (flagged inside the actions cluster); surface count skips it | `[data-slot=badge]`, `.badge` |
| `data-surface` | Each card, panel, or layer drawing its own fill or border | `radiusConsistency`, `noTableBottomGap`, `noUncardedContent`, `duplicateMetricOrAction`, `surface-nesting-invalid`, `surface-contrast-failed`, `surfaceCount` | `[role=region][aria-label]`, `article`, `section[aria-labelledby]` |
| `data-drawer`, `data-side` | Side sheet or drawer panel | `overlay-position-invalid`, `surfaceCount`, `duplicateMetricOrAction` | `section[aria-label]`, `section[aria-labelledby]`; edge drawers `[data-slot=sheet-content]`, `[data-slot=drawer-content]` |
| `data-record-section` | A `section` holding record facts as a key value list | `noUncardedContent` | `dl`, `section[aria-labelledby]` |
| `data-form-container` | Column holding a form's fields, never a whole-page wrapper | `form-width-exceeded` | `form`; skipped in `header`, `nav`, `[role=search]`, `[data-filter-bar]` |
| `data-field-grid` | Wrapper of form field grids; grids inside it leave grid symmetry | `grid-symmetry-invalid` (elements inside are skipped) | None; every CSS grid element is checked |
| `data-field-row`, `data-action-bar` | Row of controls or bar of buttons | `control-uniformity-invalid` | `.action-bar`, `.field-row`, flex or grid children of `form` |
| `data-metric-grid`, `data-card-grid` | Grid of metric tiles or cards | `grid-symmetry-invalid` | Every element with CSS grid display |
| `data-filter-bar` | Bar of list filters; forms inside it leave form width | `form-width-exceeded` (forms inside are skipped) | `header`, `nav`, `[role=search]` |
| `data-empty-state` | Empty state panel | `viewport-padding-missing`, `duplicateMetricOrAction` | `main > section`, `main > form` |
| `data-amount` | Element showing one money amount | `amountTypographyConsistency`, `duplicateMetricOrAction` | None; only marked amounts are read |
| `data-allow-repeat` | Region where one amount or label repeats on purpose | `duplicateMetricOrAction` (amounts inside are skipped) | None |
| `data-name` | Element holding a record's own name as its owner wrote it, such as an account name, a person's name or a file name | `casingConsistency` (a label inside it is skipped, and its words are dropped from a label around it) | None |
| `data-allow-identifier` | Element showing an identifier on purpose | `rawIdentifierLeak` and `text-code-invalid` (an identifier inside is skipped; a message key or a null still reports) | `code`, `pre`, `kbd`, `samp`, form fields, closed `details` |
| `data-primary-nav` | Each primary navigation group of the shell sidebar | `routeStability`, `loadingFrameStability`, `navigationFocusContinuity` | `nav[aria-label=primary]`, `header nav` |
| `data-sub-nav` | Section navigation | `routeStability`, `loadingFrameStability`, `navigationFocusContinuity` | `nav[aria-label=section]`, `main nav` |
| `data-variant="primary"`, `data-variant="danger"`, `data-variant="destructive"`, `data-tone="danger"` | Primary action (`primary`); destructive action (the rest) | `primary-action-duplicate`, `overlayButtonOrder`, `headerAnatomy`, `destructiveActionTone` | `button[type=submit]` (primary); `.btn-danger` (danger) |
| `data-table-footer` | Footer of a table inside a surface | `noTableBottomGap` | `tfoot` |
| `data-dialog-footer` | Footer of an open dialog | `overlayButtonOrder` | `footer` |
| `data-breadcrumbs` | Breadcrumb trail | `breadcrumbContract`, `casingConsistency` | `nav[aria-label=breadcrumb]`, `nav[aria-label=breadcrumbs]`, `nav.breadcrumb` |
| `data-auth-page` | Standalone sign-in panel | `viewport-padding-missing` | `main > section`, `main > form` |
| `data-loading` | Busy status element shown while the header is absent | `loadingFrameStability` | `[aria-busy=true]` |
| `data-dialog-trigger` | Control opening a dialog | `overlay-open-failed`, `overlay-escape-failed`, `overlay-focus-lost` | None; only marked triggers are clicked |
| `data-dialog-content`, `data-cmdk-root`, `data-command-palette` | Open overlay content | `overlay-position-invalid`, `overlay-escape-failed`, `rawIdentifierLeak` | `role=dialog`, `role=alertdialog`, `dialog[open]` |

The script also reads `data-state` as a value qualifier and `data-slot` fallback names, besides `data-litespec-audit-trigger`, which the script writes itself and never reads as a marker.

Primary and sub navigation guesses are listed again with the navigation paragraph under Application States and Interactive Overlays.

Claimwick's expense record page marks its status badge `data-badge` beside the title and its Approve and Reject buttons inside `data-header-actions`, so `headerAnatomy` judges only the two buttons and never the badge.

### Application States and Interactive Overlays

`litespec ui audit` accepts `--states` with `anonymous`, `authenticated`, and `no-workspace`. It runs each route in the states that apply and uses the named storage state for authenticated routes. A route that renders a different shell, empty state, or permission set in one state does not pass because another state passes.

For each dialog, drawer, or command palette, the audit opens the overlay, checks that its bounding box is centered and not at `(0,0)`, presses `Escape`, and checks that `document.body.style.overflow` returns to its prior value and focus returns to the opening control. An overlay that traps scroll or focus after dismissal fails the route. The `tabLayoutJump` sensor runs as an interactive check beside the overlay checks: it clicks each tab of the first page-level tablist, then reports `tab-position-invalid` when the tablist moves by more than 2px or when the header actions text list changes.

The `routeStability` sensor clicks each primary navigation item and each section sub-navigation item, then sums every `layout-shift` entry after the click with no `hadRecentInput` filter, because that flag stays true for 500 ms after a click.

The navigation sensors find primary navigation as the links inside `nav[aria-label="primary"]`, inside a `nav` in the page `header`, or inside an element marked `data-primary-nav`, and section navigation as the links inside `nav[aria-label="section"]`, inside a `nav` within `main`, or inside an element marked `data-sub-nav`. A shell whose sidebar matches none of these marks the sidebar with `data-primary-nav`; otherwise the sidebar links are never clicked and `routeStability`, `loadingFrameStability`, and `navigationFocusContinuity` judge only the links they do find. Claimwick marks its sidebar with `data-primary-nav`, so the audit clicks Expenses and New expense from every route.

### The Agent-Browser Visual Walkthrough Loop

Beside the independent visual critic, the worker runs an agent-browser walkthrough over every new or changed route with Playwright. The loop opens each route at desktop, narrow-desktop, and mobile widths, exercises each application state and each interactive overlay, and captures fresh screenshots beside the locked golden archetype screenshots. A geometry breach or a stuck overlay stops the loop with its measured value, and the worker fixes the route before the critic scores it. Claimwick's new mileage claim route walks its form, its review step, and its confirmation dialog at all three widths before the critic compares it with the locked expense form baseline.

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

**Statement:** Every route MUST pass the deterministic geometry and health sensor suite at `1440x900`, `1280x800`, and `390x844` in light and dark modes: column edges within 1px, control height with 0 variance and centers within 1px, balanced grids with no orphan cell, form containers within 720px, non-list screens within 2.2 viewport heights, top-level surface count following the `surfaceCount` policy level, 0 nested surfaces, matching content widths across each archetype, approved outer padding on standalone edge screens, and the baseline health checks.

**Rationale:** Alignment, uniform controls, symmetric grids, capped widths, bounded length, flat surfaces, and consistent archetype widths are visible and measurable. Numeric tolerances turn each into a pass or fail, and the health checks ride in the same pass. An overview or report needs its extra flat sections for summary metrics, a grouped table, and a chart fallback; the higher cap stays flat and read-only. The count stands in for the aim that each top-level surface holds one job with its own data, command, or state, which a person judges in review.

**Example:** Claimwick's expense form passes with its `max-w-2xl` container, uniform 36px controls, and one `h1` at all three viewports in both modes, while its spending report passes with 5 flat sections and a table fallback for its chart. Every list route keeps the same content width, so none reports width drift. Claimwick's expense record shows the expense, its receipts, its approval trail, and its payment in four surfaces with four separate jobs; under `b2b-saas` the fourth surface blocks, so Claimwick sets `surfaceCount: warn` and a reviewer confirms each surface holds its own job.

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

### Read UI Settings from the Project File

**ID:** `litespec/core/ui-verification#read-ui-settings-from-the-project-file`

**Strength:** required

**Applies to:** artifact: any; when: project

**Statement:** The audit and the static checks MUST read each `ui` setting from the project file value when one is stated and from its default otherwise, and MUST NOT read a project setting for header anatomy, surface style, dialog button order or motion, which the LiteSpec UI package fixes.

**Rationale:** A project states what its pages say and which checks block; the package states how pages are drawn. A drawing setting per project would let two projects on one package disagree about the same component, and would make the audit prove a choice the package already made.

**Example:** Claimwick states `ui.copy.casing: sentence-case`, so the casing check reads sentence case for its labels. It states no header setting, because its headers come from the package's page type components.

**Checked by:** `litespec ui audit` passes the stated settings to the audit script and tags each finding with its sensor id under the resolved levels.

### Render Shared Components with Stress Content

**ID:** `litespec/core/ui-verification#render-shared-components-with-stress-content`

**Strength:** required

**Applies to:** artifact: component

**Statement:** The component gallery MUST render every shared component with a long value, an empty value, a single item, a narrow container, a second language with a different date order, and both color schemes, with image inspection of the gallery passing before its components spread across routes.

**Rationale:** A component reviewed only with short sample values fails where values vary: the long name arrives on a real route and wraps one syllable per line, the empty state arrives with no content, and the second language reorders the date. Stress content in the gallery shows those states once, and image inspection before the spread keeps one defect from reaching every route that uses the component.

**Example:** Claimwick's component gallery renders its fact list with a long project name, an empty receipts list, a single payment row, a narrow container, German date order, and both color schemes. The worker inspects the gallery images before the expense list takes the fact list.

**Checked by:** `litespec ui review --since <base>` captures the component gallery under stress content beside the locked golden archetype screenshots and files defect tickets for gallery failures.

## Conventions

None.

## Reference Example

This informative example demonstrates `litespec/core/ui-verification#run-geometry-sensors-on-every-route` and `litespec/core/ui-verification#review-changed-routes-with-an-independent-visual-critic`.

Claimwick adds a mileage claim route from the sitemap row for "Claim mileage for one trip." The route composes the locked `FormPage`, passes the sensor suite at all three viewports in both modes, and the independent critic scores it against the locked expense form baseline. The critic files one ticket, "cancel action sits 8px below the primary action baseline," the worker fixes the `ActionBar`, and the route ships without owner review of its pixels.
