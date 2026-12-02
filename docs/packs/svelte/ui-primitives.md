# Svelte UI Primitives

**Stack:** svelte
**Concern:** frontend-ui

A Svelte frontend draws every route from one shared UI package. This page is for developers who compose routes from locked archetypes and typed primitives. A hand-built grid beside the primitives drifts on the next edit, and two visual references split the product into two looks.

## Concepts

### One Visual Reference and a Near-Upstream Baseline

Each product declares one visual reference for density, settings navigation, tables, and visual hierarchy. The Claimwick console declares one calm business reference, and every list, record, and settings route follows it. A reader who learns one screen has learned them all.

The shared package builds on shadcn-svelte near its upstream defaults. The manifest pins `shadcn-svelte` with its companion libraries, and the registry command builds the same artifacts in every frontend. Under the registry, the package stays on upstream bases: `bits-ui` headless primitives for overlay and control behavior, `@tanstack/table-core` for table state, `tailwind-variants` for typed variant classes, and the single manifest-pinned Lucide set for icons. Near-upstream code merges cleanly, while rebuilt wrappers with drifting padding hide intent from review.

### Locked Primitives and Archetypes

Four typed primitives carry page geometry, each with one job. The table below names each primitive with its job. Routes fill archetype slots with these primitives and feature components, and a slot takes primitives, not raw elements or ad-hoc wrappers.

| Primitive | One job |
|:---|:---|
| `FieldGrid` | Aligned 12-column rows for form fields, at most 6 fields per group |
| `ActionBar` | Matching button sizes with primary, secondary, and danger order |
| `PropertyList` | Aligned key and value columns with tabular numerals |
| `MetricGrid` | Symmetric desktop columns with no orphan trailing tile |

Each `FieldGrid` row lays `FieldCell` cells with spans of `3`, `4`, `6`, `8`, or `12` of the 12 columns. The Claimwick entry form places payer, date, and amount in `4`-span cells in one row and receipt lines in a `12`-span cell in the next, so rows keep parity without per-route tuning.

A fifth piece, `Subsection`, is the allowed nested divider. It marks two labeled sub-groups inside one card that truly holds two groups. Anything deeper nests surfaces, and the surface rule below keeps one level per region.

Four optional composites sit beside the four geometry primitives in the product package. A route composes them inside locked archetype slots and writes no raw layout utility, as `litespec/packs/svelte/ui-primitives#refuse-raw-layout-utilities-in-routes` states.

| Composite | One job |
|:---|:---|
| `CommandPalette` | Shell-owned keyboard navigation and live search overlay, opened with `Ctrl+K` |
| `ChartCard` | Data visualization surface with an accessible `Table view` toggle using tabular numerals |
| `RuleExplainer` | Calm inline disclosure of deterministic rulebook explanations, arithmetic breakdowns, and official citations |
| `RulePopover` | Governed rule text behind a `?` trigger anchored beside the governed heading, field, or metric |

The Claimwick expense report fills its `ReportPage` body with a `ChartCard` chart and toggles `Table view` for the same figures. The Claimwick shell opens `CommandPalette` with `Ctrl+K`, and a computed total carries a `RuleExplainer` with its arithmetic and citation. A governed per-diem total carries a `RulePopover` whose `?` trigger sits beside the total and opens the rule text in place.

`DataTable` renders embedded and flush inside the unified `ListPage` toolbar-plus-table card: `tabs` and `filterBar` sit on the same card surface as the table, with `pagination` closing it, and no secondary tables, charts, or rule boxes stack below. Its sorting, filtering, and pagination state lives in `@tanstack/table-core`, so the Svelte component renders state it never reimplements. The Claimwick expense list filters, pages, and opens expenses from that one card.

| Archetype | Kind | Fixed slots |
|:---|:---|:---|
| `HomePage` | standard | header, metrics row, work list, optional summary chart, optional overview cards, onboarding state |
| `ListPage` | standard | header, filter bar, table or empty state, pagination |
| `RecordPage` | standard | header, optional tabs, main, optional aside |
| `FormPage` | standard | header, sections, footer action bar |
| `SettingsPage` | standard | section header, sub nav, panel |
| `WorkPage` | exception | header, context pane, decision pane |
| `ReportPage` | exception | header, optional tabs, optional metrics row, report body |
| `WizardPage` | exception | header, numbered horizontal stepper, step body on a centered `max-w-form` surface, footer action bar |
| `LandingPage` | exception | header, hero, entry points, footer |
| `AuthPage` | exception | sign-in frame |
| `OutcomePage` | exception | confirmation frame |
| Custom `*Page` | exception | the slots its `ui.archetypes.custom` entry declares |

The table above maps the five standard page kinds to their floorplan slots, then the exception archetypes to theirs. Every exception row needs a decision: a screen using one names at least one decision in `basedOn` stating why no standard kind fits, as `litespec/core/ui-ia#use-a-standard-page-kind-unless-a-decision-says-otherwise` states.

The Claimwick `HomePage` shows its onboarding state on first run, then waiting work and the period summary once expenses exist. The Claimwick expense list fills the `ListPage` slots with header, filter bar, table, and pagination. The Claimwick expense form lays its fields on `FieldGrid` with its submit row in `ActionBar`. The Claimwick expense decision fills the `WorkPage` slots with its context pane and decision pane under `decision/0006-focused-expense-decision`, and the expense record fills the `RecordPage` slots with its header, tabs, main, and aside.

### Upstream Bases Under the Primitives

Behavior comes from `bits-ui`, table state from `@tanstack/table-core`, and variant styling from `tailwind-variants`. Dialogs, sheets, tabs, and popovers wrap the matching `bits-ui` primitive, so focus handling, dismissal, and keyboard behavior stay upstream. `DataTable` delegates sorting, filtering, and pagination to `@tanstack/table-core` and only renders rows, cells, and the flush footer. Component variants such as button tones, sheet sizes, and badge tones are `tailwind-variants` definitions, so each tone is one typed entry instead of scattered classes. Icons come from the single manifest-pinned Lucide set at consistent sizes per use. The Claimwick expense table sorts and pages through `@tanstack/table-core` state while its dialogs keep `bits-ui` dismissal behavior.

### Button Icons, Wide Sheets, Popovers, and State Badges

`Button` accepts an optional `leadingIcon` naming one Lucide icon rendered at 16px before the label in the button tone. The icon marks the action without changing button size or height, and the 36px standard and 32px compact heights hold with or without it. The Claimwick expense list renders its New expense primary with a leading plus icon at the same 36px height.

`SideSheet` accepts `size` of `default` or `wide`. The default sheet carries short contextual edits beside the parent list, and `wide` fills a full-height split surface for side-by-side inspection and decision, as the list-first triage contract states. Claimwick edits one policy facet in the default sheet and reviews one flagged expense in the wide sheet with the receipt beside the facts.

`RulePopover` renders in the info-blue tone with its `?` trigger anchored beside the governed heading, field, or metric. The tone tells the reader the popover explains a rule rather than warning or confirming. Claimwick anchors an info-blue `?` beside its per-diem total and opens the rule arithmetic in place.

`StateBadge` renders each state in its tone with its bearer icon at 16px: info for neutral progress, positive for approved, caution for flagged, and destructive for rejected. The icon carries the meaning the tone alone cannot. Claimwick renders Submitted in the info tone, Approved in the positive tone, Flagged in the caution tone, and Rejected in the destructive tone, each with its icon.

### Reference UI Block Assembly

A reference UI block is a reviewed composition of one archetype slot filled with primitives and composites, checked against the golden baseline and reused across routes. A route assembles its slots from these blocks instead of inventing new structure per address: the unified toolbar-plus-table card is one block, the record header with state badge and overflow menu is one block, and the full-height wide review drawer is one block. A block that earns a fix earns it once in the product package, and every route that assembles it inherits the fix. Claimwick assembles every list route from the same toolbar-plus-table block, so its expense, approval, and report lists share one filter order, one flush footer, and one pagination shape.

### Spacing, Type, and Control Rhythm

Spacing runs on a 4px and 8px scale: 8px inside button and control groups, 16px inside sections and between fields, 20px or 24px card padding, and 24px between major regions. The Claimwick record card pads 24px, gaps its sections 16px, and gaps its action row 8px. Two cards from different authors still line up on that scale.

Text inputs, selects, date pickers, money inputs, and standard buttons stand 36px tall, with compact table and inline actions at 32px. Amounts use tabular numerals and property columns align, so totals scan down instead of jumping. Uniform height lines up rows and bars without per-case tuning.

Form fields sit in `FieldGrid` groups of at most 6 fields on 12 aligned columns. The Claimwick entry form groups payer, date, and amount in one group and lines in the next. Form content caps at the narrow width, with inputs at full section width.

An `ActionBar` orders primary, secondary, and danger with one primary per bar in matching sizes. The Claimwick approval bar shows Approve before Cancel with Approve as the single primary. Property keys and values align in `PropertyList` columns, and a card with two labeled groups divides them with a `Subsection` divider instead of a nested card.

Controls show a visible focus indicator with 3:1 contrast, and each route renders one `h1` naming its job with lower headings beneath. Icons come from the single manifest-pinned set at consistent sizes per use. Metric tiles sit in balanced desktop rows with no orphan trailing tile, as the Claimwick period summary shows with four tiles in one row.

### Motion Tokens

Dialogs, side sheets, popovers, and tabs animate on `150ms` to `200ms` transition tokens, and the product honors `prefers-reduced-motion` by rendering the same state changes without motion. The Claimwick invite dialog opens on the dialog token and appears at once when the reader prefers reduced motion.

## Standards

### Declare One Visual Reference

**ID:** `litespec/packs/svelte/ui-primitives#declare-one-visual-reference`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A product MUST declare exactly one visual reference in its product record.

**Rationale:** One reference gives every route the same density, navigation, tables, and hierarchy. Two references split the product into two looks. No check tells which route follows which once the product splits.

**Example:** The Claimwick console declares one calm business reference, and every list and settings route follows it. A reader meets the same tables and hierarchy on each route.

**Reviewed for:** Does the product record name exactly one visual reference? Check the product record.

### Keep `shadcn-svelte` Close to Upstream

**ID:** `litespec/packs/svelte/ui-primitives#keep-shadcn-svelte-close-to-upstream`

**Strength:** required

**Applies to:** artifact: component

**Statement:** The shared package MUST build on shadcn-svelte near its upstream defaults at the manifest pin, with product composites wrapping near-upstream base controls through the product's `tokens.json` palette and radii at uniform 36px and 32px control heights, and with no rebuilt wrapper or forked input internal.

**Rationale:** Near-upstream code merges cleanly on each release. Rebuilt wrappers and forked input internals multiply upgrade cost and hide intent. A product composite takes its palette and radii from `tokens.json` and keeps the uniform heights, so the upstream control underneath stays unchanged. Review tells drift from design only when local changes stay small. Settled by [decision/0024-keep-the-ui-source-lock](decision/0024-keep-the-ui-source-lock).

**Example:** The Claimwick console uses the registry output as built, pinning `shadcn-svelte` from the manifest. Its shared composites wrap the registry's base controls with the Claimwick `tokens.json` palette, so controls stay 36px tall and 32px in compact rows, and align with the record card. Its shared components track upstream instead of rebuilding it.

**Reviewed for:** Does any shared component rebuild an upstream primitive with different padding, radius, or height, or fork an input internal? Check the shared package beside the registry output and its `tokens.json`.

### Build Pages from Locked Primitives

**ID:** `litespec/packs/svelte/ui-primitives#build-pages-from-locked-primitives`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** Page geometry MUST come from `FieldGrid`, `ActionBar`, `PropertyList`, and `MetricGrid`, each used for its single job.

**Rationale:** One primitive per job keeps geometry consistent without per-route tuning. A hand-built grid beside `FieldGrid` reimplements its alignment and drifts on the next edit.

**Example:** The Claimwick expense form lays its fields on `FieldGrid`, and its submit row uses `ActionBar` with primary and cancel in order. Geometry comes from the primitives on both parts.

**Reviewed for:** Does any route or feature component build grid, bar, property, or metric geometry outside the four primitives? Check the route and module sources.

### Keep Spacing on the 4px and 8px Scale

**ID:** `litespec/packs/svelte/ui-primitives#keep-spacing-on-the-4px-and-8px-scale`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** Gaps and padding MUST use the scale: 8px inside button and control groups, 16px inside sections and between fields, 20px or 24px card padding, and 24px between major regions.

**Rationale:** One scale keeps rhythm steady across routes. Cards from different authors still line up. Ad-hoc values break alignment one route at a time.

**Example:** The Claimwick record card pads 24px, its inner sections gap 16px, and its action row gaps 8px. Each value sits on the scale.

**Reviewed for:** Does every gap and padding value sit on the stated scale? Check the shared primitives and the route sources.

### Compose One Archetype per Route

**ID:** `litespec/packs/svelte/ui-primitives#compose-one-archetype-per-route`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A route MUST compose exactly one page archetype and fill only its declared slots with primitives and feature components.

**Rationale:** One archetype per route gives each address a single job and a fixed shape. A route mixing two archetypes serves two jobs. A slot filled with raw elements bypasses the primitives that keep geometry steady.

**Example:** The Claimwick expense list composes the list archetype with header, filter bar, table, and pagination slots. Each slot holds primitives and feature components.

**Reviewed for:** Does every route compose one archetype with only declared slots filled? Check each route entry.

### Refuse Raw Layout Utilities in Routes

**ID:** `litespec/packs/svelte/ui-primitives#refuse-raw-layout-utilities-in-routes`

**Strength:** required

**Applies to:** artifact: route

**Statement:** Route files MUST NOT use raw layout or spacing utilities directly: `m-*`, `mt-*`, `mb-*`, `mx-*`, `my-*`, `p-*`, `px-*`, `py-*`, `gap-*`, `space-*`, `flex`, `flex-*`, `grid`, `grid-*`, `w-*`, and `h-*`.

**Rationale:** Raw utilities in routes rebuild geometry per address. Two routes drift apart one class at a time. Primitives and feature components already carry the approved spacing and sizes.

**Example:** A Claimwick route lays its filters through the list archetype filter slot, not through `flex` and `gap-4` classes in `+page.svelte`. Composition replaces styling in the route file.

**Checked by:** The route layout-class ESLint rule fails on any banned utility inside `apps/web/src/routes/**/+page.svelte`.

## Conventions

None.
