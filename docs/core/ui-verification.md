# User Interface Verification

**Stack:** any

**Concern:** tests

This page states how a product proves its interface without asking an owner to judge spacing tokens or markup. It is for teams that ship browser or device frontends. A look that rests on taste drifts with each route, so a staged workflow carries every frontend from an approved sitemap to checked routes, and two audit sensor sets carry the checks a package cannot make true by construction. The [information architecture page](ui-ia.md) states the sitemap, the decomposition table, the screen budgets, and the locked page types this workflow approves and checks.

## Concepts

### The Stages

Every consumer interface passes the required gates in order, with one optional visual gate between sitemap approval and golden calibration. Each gate produces an artifact the next gate consumes, so each route gains an approved job before it is built and checked geometry before it ships.

1. **Stage 1: Sitemap approval.** The agent produces one sitemap and jobs table from flows and use cases (`route`, `navGroup`, `section`, `pageType`, `job`, `commands` of 4 at most). The owner checks that every page carries one clear job and a sensible grouping: a short review of a readable table.
2. **Stage 2: Golden page type calibration.** The agent builds five real browser-rendered interactive page type screens: the app shell with navigation and workspace switcher, a list screen, a record detail with URL tabs, a settings screen with left sub-navigation, and a complex form or workbench. The owner opens these five live screens, gives plain visual feedback, and locks the rendered PNGs as the golden baseline.
3. **Stage 3: Constrained route implementation.** Workers build or migrate every route from the approved sitemap with locked page types and layout primitives alone, guarded by the route layout rule, the route line-count budget, and post-write checks.
4. **Stage 4: Sensors plus visual critic.** The consumer sensor set and `axe-core` run on every route in its selected application states, the gallery sensor set runs in LiteSpec CI against the package gallery, and an independent vision-capable critic reviews each new or changed route against the golden baseline.

### Stage Gates

Each stage ends in an artifact the next stage consumes.

| Stage | Artifact | Approved By |
|:---|:---|:---|
| 1. Sitemap approval | Sitemap and jobs table with one job per page | Owner, in a short readable review |
| 2. Golden calibration | Five rendered screens with locked PNGs | Owner, in plain visual words |
| 3. Constrained implementation | Every route built from locked page types | Layout rule, line budget, and post-write checks |
| 4. Sensors and critic | Consumer and `axe-core` passes and critic scores for every route | Suite tolerances and defect tickets |

### The Five Golden Screens

The five calibration screens form the visual contract for the whole product. The owner reviews them rendered in a browser at `1440px`, `1280px`, and `390px` widths, in light and dark modes, and iterates on those five screens until they read as sharp. The locked PNGs sit under `.agents/ui-baseline/`, and each later route is judged against them.

Claimwick locks its app shell with the workspace switcher, its expense list, its expense detail with URL tabs, its workspace settings with left sub-navigation, and its expense form. A later route that drifts from these five carries a defect in that route, with no sixth style behind it.

### The Two Sensor Sets

`litespec ui audit` runs two sensor sets. The `consumer` set is the default: the tier 1 physics sensors (overlap, horizontal overflow, contrast, exactly one `h1`, visible focus, focus after navigation, `Escape` dismissal without scroll lock, layout shift within the limit, the default locale, console errors, and failed requests), the content sensors (`raw-identifier-shown`, raw i18n keys, `status-text-duplicate`, `copy-casing-invalid`, `text-wrap-invalid`), and `axe-core`. The `gallery` set (`--sensors gallery`) runs every sensor, and LiteSpec CI runs it against the package gallery, where the package proves the drawing rules it makes true.

#### Calibrated Token Distance Checks

The gallery set checks every token pair by its calibrated OKLab distance, so two tokens that read as one color fail even when their hex values differ. The calibration fixes one distance limit per pair kind: text against its surface, edge against its surface, and mark against its soft fill. The Claimwick gallery passes its blue info mark against its soft info fill and its muted text against its card surface at the calibrated limits in light and dark modes.

The audit reads the declared page type from records for every route, including routes with parameters. Each route loads at desktop (`1440x900` and `1280x800`), narrow-desktop (`1120px` and `1024px` widths), and mobile (`390x844`) in light and dark modes, so a run passes or fails without judgment. The suite reports each breach with its measured value, and the worker fixes the route or files a ticket. The `axe-core` sensor runs the `axe-core` ruleset against the rendered page in each state and mode and fails the route on any critical or serious violation.

A Claimwick expense route that passes the physics checks but renders a destructive delete as a gray outline fails the content check, and a route with an `axe-core` serious violation fails before the critic scores it. A Claimwick mileage claim route that moves its heading after a click fails the layout shift check, and an expense detail that shows a raw identifier in its visible copy fails `raw-identifier-shown`.

### Application States and Interactive Overlays

`litespec ui audit` accepts `--states` with `anonymous`, `authenticated`, and `no-workspace`. It runs each route in the states that apply and uses the named storage state for authenticated routes. A route that renders a different shell, empty state, or permission set in one state does not pass because another state passes.

For each dialog, drawer, or command palette, the audit opens the overlay, checks that its bounding box is centered and not at `(0,0)`, presses `Escape`, and checks that `document.body.style.overflow` returns to its prior value and focus returns to the opening control. An overlay that traps scroll or focus after dismissal fails the route. The tab check runs as an interactive check beside the overlay checks: it clicks each tab of the first page-level tablist, then reports `tab-position-invalid` when the tablist moves by more than 2px or when the header actions text list changes.

The route stability check clicks each primary navigation item and each section sub-navigation item, then sums every `layout-shift` entry after the click with no `hadRecentInput` filter, because that flag stays true for 500 ms after a click.

The navigation sensors find primary navigation as the links inside `nav[aria-label="primary"]`, inside a `nav` in the page `header`, or inside an element marked `data-primary-nav`, and section navigation as the links inside `nav[aria-label="section"]`, inside a `nav` within `main`, or inside an element marked `data-sub-nav`. A shell whose sidebar matches none of these marks the sidebar with `data-primary-nav`; otherwise the sidebar links are never clicked and the stability and focus checks judge only the links they do find. Claimwick marks its sidebar with `data-primary-nav`, so the audit clicks Expenses and New expense from every route.

### Cross-Route Widths and the Default Locale

The audit compares the main content width of routes that share a page type and reports an audit finding when one route drifts. It also checks the outer viewport padding of standalone empty, authentication, and outcome screens, where no app shell supplies the usual content frame.

#### Route Geometry Drift

`route-geometry-drift` compares the rendered geometry of routes that share a page type: content width, header height, and card padding at desktop, narrow-desktop, and mobile widths in light and dark modes. A route whose content column is narrower than the locked baseline, or whose header sits higher, fails with the measured values. The Claimwick expense list and approval list share the list page type, so a narrower approval table fails `route-geometry-drift` with both widths.

#### Control Uniformity and Card Edge Checks

`control-uniformity-invalid` fails a row of controls whose heights or baselines differ, so a 36px input beside a 32px button in one field row fails with both heights. `card-edge-clearance-invalid` fails a card whose content touches its edge, so a metric value with no clearance to the card border fails with the measured gap. `inline-gap-invalid` fails text whose words touch or split mid-word: it reads `Range.getClientRects()` for each word box and fails words whose boxes overlap or whose gap reads zero. A Claimwick expense form row with a short date field beside a full amount field passes all three, while a metric tile whose value touches the card edge fails `card-edge-clearance-invalid`.

On a fresh anonymous load, the audit compares `document.documentElement.lang` with the first value in the entry point's `languages`. A mismatch reports `default-locale-mismatch`, so server markup and client localization start from the same declared locale.

### Calibration in Plain Words

The owner gives plain visual feedback on the five golden screens ("too cramped", "buttons misaligned", "too noisy"), and the agent iterates those five until they read as sharp. The owner reviews readable artifacts through the workflow: the jobs table, five rendered screens, and defect tickets written in plain words.

### How Requirements Name Their Measures

The six UI quality requirements init writes name two checks. The four contrast requirements name `token-limits`, which the model check runs itself: a requirement naming `token-limits` counts as measured when the token limit checks of the same run report no finding, and the token findings carry the failure when they report one, so no result file is needed.

The two layout requirements name `route-suite`, which the rendered-page audit measures: each `litespec ui audit` run writes `route-suite.json` under `paths.checkResults`, and a passing run measures every requirement naming `route-suite`.

Claimwick's text contrast requirement names `token-limits` and stays measured while the token file meets every limit, and its reflow requirement names `route-suite` and stays measured while the latest audit reports no findings.

### Page Markers

The shared component library sets page markers, never a route. Sensors find page parts by marker and only guess when a page sets none. When a page holds at least one element with a role's marker, the sensor reads only the marked elements for that role and ignores the structural guess.

| Marker | Put It On | Sensors | Guess Without It |
|:---|:---|:---|:---|
| `data-page-type="<Name>"` | Root element of a page type; value names the screen record page type | `form-width-exceeded`, `vertical-bloat-exceeded`, `surfaceCount`, `page-type-width-drift`, `headerGeometry` | Screen record page type; unmarked routes with large tables read as lists |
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

### The Agent-Browser Visual Walkthrough Loop

`litespec ui review` keeps writing the packet that pairs each changed route with its fresh screenshots and the locked golden page type screenshots.

Beside the independent visual critic, the worker runs an agent-browser walkthrough over every new or changed route with Playwright. The loop opens each route at desktop, narrow-desktop, and mobile widths, exercises each application state and each interactive overlay, and captures fresh screenshots beside the locked golden page type screenshots. A sensor breach or a stuck overlay stops the loop with its measured value, and the worker fixes the route before the critic scores it. Claimwick's new mileage claim route walks its form, its review step, and its confirmation dialog at all three widths before the critic compares it with the locked expense form baseline.

### UI Settings

A project tunes only what concerns what its pages say and which composition limits its screens keep: copy casing, breadcrumbs, and screen composition limits. How a page is drawn (header anatomy, surface style, dialog button order, motion) is fixed by the LiteSpec UI package, so it is not a project setting. Each `ui` setting is optional; a value in the project file wins over its default. The table below lists every setting with its values and its default.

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

## Standards

### Run Geometry Sensors on Every Route

**ID:** `litespec/core/ui-verification#run-geometry-sensors-on-every-route`

**Strength:** required

**Applies to:** artifact: route

**Statement:** Every route MUST pass the consumer sensor set at `1440x900`, `1280x800`, and `390x844` in light and dark modes: no overlap, no horizontal overflow, contrast at 3 to 1 or better, exactly one `h1`, visible focus, focus after navigation, `Escape` dismissal with no scroll lock, layout shift within the project limit, the default locale, no console errors, no failed requests, no raw identifiers, no raw i18n keys, no duplicate status text, valid copy casing, words that wrap at word boundaries, and no `axe-core` critical or serious violation.

**Rationale:** Alignment, uniform controls, capped widths, flat surfaces, and consistent page type widths are visible and measurable. Numeric tolerances turn each into a pass or a fail, and the health checks ride in the same pass. The count stands in for the aim that each top-level surface holds one job with its own data, command, or state, which a person judges in review. The gallery sensor set proves the drawing rules the package makes true, so the consumer set stays on physics, content, and accessibility.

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

**Strength:** advisory

**Applies to:** artifact: route

**Statement:** Every new or changed route SHOULD carry review scores for hierarchy, grouping, and single-job focus from an isolated vision-capable critic context that never built the route, with `litespec ui review --since <base>` capturing fresh screenshots beside the locked golden page type screenshots.

**Deviation:** A route whose change only regenerates it from an unchanged screen record through `litespec sync` needs no new review scores, because its page type and its slots did not change.

**Rationale:** The builder reads intent instead of pixels. An isolated critic sees the screenshots and the golden baseline, so it reports what a person sees. Three named dimensions keep the review on hierarchy, grouping, and one job per route, while geometry stays with the sensors. A failing score produces concrete defect tickets that agents fix before the owner reviews anything.

**Example:** The critic scores Claimwick's new mileage claim route against the locked expense form baseline and files "the cancel action sits 8px below the primary action baseline."

**Reviewed for:** Do changed routes keep a clear hierarchy, a sensible grouping, and one job per route? Check the fresh screenshots beside the locked golden page type screenshots in the review packet.

### Read UI Settings from the Project File

**ID:** `litespec/core/ui-verification#read-ui-settings-from-the-project-file`

**Strength:** required

**Applies to:** artifact: any; when: project

**Statement:** The audit and the static checks MUST read each `ui` setting from the explicit project file value when one is stated and from its default otherwise, and read no project setting for header anatomy, surface style, dialog button order or motion, which the LiteSpec UI package fixes.

**Rationale:** A project states what its pages say and which composition limits its screens keep; the package states how pages are drawn. A drawing setting per project would let two projects on one package disagree about the same component, and would make the audit prove a choice the package already made.

**Example:** Claimwick states `ui.copy.casing: sentence-case`, so the casing check reads sentence case for its labels. It states no header setting, because its headers come from the package's page type components.

**Checked by:** `litespec ui audit` passes the stated settings to the audit script and tags each finding with its sensor id.

### Render Shared Components with Stress Content

**ID:** `litespec/core/ui-verification#render-shared-components-with-stress-content`

**Strength:** required

**Applies to:** artifact: component

**Statement:** The component gallery MUST render every shared component with a long value, an empty value, a single item, a narrow container, a second language with a different date order, and both color schemes, with image inspection of the gallery passing before its components spread across routes.

**Rationale:** A component reviewed only with short sample values fails where values vary: the long name arrives on a real route and wraps one syllable per line, the empty state arrives with no content, and the second language reorders the date. Stress content in the gallery shows those states once, and image inspection before the spread keeps one defect from reaching every route that uses the component.

**Example:** Claimwick's component gallery renders its fact list with a long project name, an empty receipts list, a single payment row, a narrow container, German date order, and both color schemes. The worker inspects the gallery images before the expense list takes the fact list.

**Checked by:** `litespec ui review --since <base>` captures the component gallery under stress content beside the locked golden page type screenshots and files defect tickets for gallery failures.

## Conventions

None.

## Reference Example

This informative example demonstrates `litespec/core/ui-verification#run-geometry-sensors-on-every-route` and `litespec/core/ui-verification#review-changed-routes-with-an-independent-visual-critic`.

Claimwick adds a mileage claim route from the sitemap row for "Claim mileage for one trip." The route composes the locked `FormPage`, passes the consumer sensor set at all three viewports in both modes, and the independent critic scores its hierarchy, grouping, and single-job focus against the locked expense form baseline. The critic files one ticket, "cancel action sits 8px below the primary action baseline," the worker fixes the `ActionBar`, and the route ships without owner review of its pixels.
