# Svelte UI Package

**Stack:** svelte
**Concern:** frontend-ui

A Svelte frontend draws every route from one shared UI package and keeps every route inside it with a lint plugin. This page is for developers who use the package, theme it through tokens, fill only its declared extension points, and write routes the plugin accepts. A hand-built grid beside the package drifts on the next edit, and two visual references split the product into two looks.

## Concepts

### Where the Package Lives and What It Holds

The package lives at `apps/ui-svelte/` in the LiteSpec repository and joins `pnpm-workspace.yaml`, and it carries the manifest release version (`7.0.0-dev.<stamp>` in a local publish). It depends on `svelte`, `bits-ui`, `@tanstack/table-core`, `tailwind-variants`, `tailwind-merge`, `clsx` and `@lucide/svelte` at the manifest-pinned versions, and on `shadcn-svelte` registry output vendored inside the package with its source lock at `apps/ui-svelte/ui-source-lock.yaml`. The manifest holds the pinned versions, so this page names the packages without repeating their numbers.

| Folder | Contents |
|:---|:---|
| `src/page-types/` | One component per page type in the page type table below, and the `CustomPage` frame a custom screen composes its regions in. Props are typed from `src/page-types.generated.ts`. Each renders `data-page-type="<Name>"` on its root, and `CustomPage` renders `data-page-type="custom"`. |
| `src/shell/` | `AppShell` (sidebar groups, header, workspace switcher slot, main region, command palette host), driven by the generated navigation file |
| `src/layout/` | `Stack`, `Inline` (gap from the token scale only: `xs`, `sm`, `md`, `lg`, `xl`), `FieldGrid`, `FieldCell`, `ActionBar`, `PropertyList`, `MetricGrid`, `Subsection`, `Section` (the one flat surface: heading, description, action, footer), `Disclosure`, `Tabs`, `ActionList` |
| `src/data/` | `DataTable` on `@tanstack/table-core`, `Pagination`, `FilterBar`, `EmptyState`, `RegionState` (loading, error, forbidden), `LinesEditor`, `SelectionBar`, `Timeline`, `DocumentPreview` |
| `src/feedback/` | `Notice` (info, success, warning, danger, with an optional action), `Steps` |
| `src/fields/` | `Button`, `TextField`, `Textarea`, `MoneyField`, `DateField`, `Select`, `Combobox`, `Checkbox`, `RadioGroup`, `Switch`, `SegmentedControl`, `TextLink`, `FileField`, `CountryField`, `CurrencyField` |
| `src/overlays/` | `Dialog` (with `form` and `confirm` variants), `SideSheet` (`default`, `wide`), `RulePopover`, `CommandPalette` |
| `src/values/` | `StateBadge`, `Money`, `DateTime`, `Figure` (tabular numerals), `ValueChange` |
| `src/charts/` | `ChartCard` with its table view |
| `src/theme/` | `theme.css` reading the token CSS variables, density attributes for `public-light`, `application-balanced`, `admin-dense` |
| `gallery/` | A SvelteKit app rendering every page type and component with Claimwick data and stress content |

The table above names each package folder with its contents. The package exports each folder through its folder index, with subpath exports for `.`, `./theme.css`, and `./page-types.generated`. The generated prop types come from `schemas/page-types.yaml` through the package generation script, so the props a page type takes mirror its regions. Each page type component renders `data-page-type="<Name>"` on its root, as the `ListPage` root shows with `data-page-type="ListPage"`.

A route passes data and labels; it never passes layout. Labels arrive already translated through `uiLabels()`, which the app shell sets once with `setUiLabels`, so a component never hard-codes a word it shows on its own.

A consumer workspace keeps its own package at `packages/ui` for its brand only: its design tokens file, its design contract, and any custom page types. It carries no copied components. The page types and primitives come from the shared package.

### One Visual Reference and a Near-Upstream Baseline

Each product declares one visual reference for density, settings navigation, tables, and visual hierarchy. The Claimwick console declares one calm business reference, and every list, record, and settings route follows it. A reader who learns one screen has learned them all.

The shared package builds on shadcn-svelte near its upstream defaults. The manifest pins `shadcn-svelte` with its companion libraries, and the registry output is vendored once inside the shared package. Under the registry, the package stays on upstream bases: `bits-ui` headless primitives for overlay and control behavior, `@tanstack/table-core` for table state, `tailwind-variants` for typed variant classes, and the single manifest-pinned Lucide set for icons. Near-upstream code merges cleanly, while rebuilt wrappers with drifting padding hide intent from review.

### Locked Primitives and Page Types

Four typed primitives carry page geometry, each with one job. The table below names each primitive with its job. Routes fill page type slots with these primitives and feature components, and a slot takes primitives, not raw elements or ad-hoc wrappers.

| Primitive | One job |
|:---|:---|
| `FieldGrid` | Aligned 12-column rows for form fields, at most 6 fields per group |
| `ActionBar` | Matching button sizes with primary, secondary, and danger order |
| `PropertyList` | Aligned key and value columns with tabular numerals |
| `MetricGrid` | Symmetric desktop columns with no orphan trailing tile |

Each `FieldGrid` row lays `FieldCell` cells with spans of `3`, `4`, `6`, `8`, or `12` of the 12 columns. The Claimwick entry form places payer, date, and amount in `4`-span cells in one row and receipt lines in a `12`-span cell in the next, so rows keep parity without per-route tuning.

A fifth piece, `Subsection`, is the allowed nested divider. It marks two labeled sub-groups inside one card that truly holds two groups. Anything deeper nests surfaces, and the surface rule below keeps one level per region.

Four optional composites sit beside the four geometry primitives in the shared package. A route composes them inside locked page type slots and writes no raw layout utility, as `litespec/packs/svelte/ui-package#refuse-raw-layout-utilities-in-routes` states.

| Composite | One job |
|:---|:---|
| `CommandPalette` | Shell-owned keyboard navigation and live search overlay, opened with `Ctrl+K` |
| `ChartCard` | Data visualization surface with an accessible `Table view` toggle using tabular numerals |
| `RuleExplainer` | Calm inline disclosure of deterministic rulebook explanations, arithmetic breakdowns, and official citations |
| `RulePopover` | Governed rule text behind a `?` trigger anchored beside the governed heading, field, or metric |

The Claimwick expense report fills its `ReportPage` body with a `ChartCard` chart and toggles `Table view` for the same figures. The Claimwick shell opens `CommandPalette` with `Ctrl+K`, and a computed total carries a `RuleExplainer` with its arithmetic and citation. A governed per-diem total carries a `RulePopover` whose `?` trigger sits beside the total and opens the rule text in place.

`DataTable` renders embedded and flush inside the unified `ListPage` toolbar-plus-table card: `tabs` and `filterBar` sit on the same card surface as the table, with `pagination` closing it, and no secondary tables, charts, or rule boxes stack below. Its sorting, filtering, and pagination state lives in `@tanstack/table-core`, so the Svelte component renders state it never reimplements. The Claimwick expense list filters, pages, and opens expenses from that one card.

| Page Type | Kind | Fixed slots |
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
| Custom `*Page` | exception | the slots its `ui.pageTypes.custom` entry declares |
| `CustomPage` | exception | header with the title, the lead sentence and optional actions, then the custom regions the route passes as children, at the width the screen declares |

The table above maps the five standard page types to their page type slots, then the exception page types to theirs. Every exception row needs a reason: a screen using one states in `why` the reason no standard page type fits.

The Claimwick `HomePage` shows its onboarding state on first run, then waiting work and the period summary once expenses exist. The Claimwick expense list fills the `ListPage` slots with header, filter bar, table, and pagination. The Claimwick expense form lays its fields on `FieldGrid` with its submit row in `ActionBar`. The Claimwick expense decision fills the `WorkPage` slots with its context pane and decision pane, and the expense record fills the `RecordPage` slots with its header, tabs, main, and aside.

### Upstream Bases Under the Primitives

Behavior comes from `bits-ui`, table state from `@tanstack/table-core`, and variant styling from `tailwind-variants`. Dialogs, sheets, tabs, and popovers wrap the matching `bits-ui` primitive, so focus handling, dismissal, and keyboard behavior stay upstream. `DataTable` delegates sorting, filtering, and pagination to `@tanstack/table-core` and only renders rows, cells, and the flush footer. Component variants such as button tones, sheet sizes, and badge tones are `tailwind-variants` definitions, so each tone is one typed entry instead of scattered classes. Icons come from the single manifest-pinned Lucide set at consistent sizes per use. The Claimwick expense table sorts and pages through `@tanstack/table-core` state while its dialogs keep `bits-ui` dismissal behavior.

### Button Icons, Wide Sheets, Popovers, and State Badges

`Button` accepts an optional `leadingIcon` naming one Lucide icon rendered at 16px before the label in the button tone. The icon marks the action without changing button size or height, and the 36px standard and 32px compact heights hold with or without it. The Claimwick expense list renders its New expense primary with a leading plus icon at the same 36px height. A running action sets `pending`, which keeps the label, renders `aria-busy`, and refuses a second press, while a toggle button carries its state in `pressed` as `aria-pressed`: the Claimwick expense form holds Saving expense pending while the save runs and Flag expense pressed while the flag is set.

`SideSheet` accepts `size` of `default` or `wide`. The default sheet carries short contextual edits beside the parent list, and `wide` fills a full-height split surface for side-by-side inspection and decision, as the list-first triage contract states. Claimwick edits one policy facet in the default sheet and reviews one flagged expense in the wide sheet with the receipt beside the facts.

`RulePopover` renders in the info-blue tone with its `?` trigger anchored beside the governed heading, field, or metric. The tone tells the reader the popover explains a rule rather than warning or confirming. Claimwick anchors an info-blue `?` beside its per-diem total and opens the rule arithmetic in place.

`StateBadge` renders each state in its tone with its bearer icon at 16px: neutral for a state that is neither progress nor outcome, info for progress, positive for approved, caution for flagged, and destructive for rejected. The icon carries the meaning the tone alone cannot. Claimwick renders Draft in the neutral tone, Submitted in the info tone, Approved in the positive tone, Flagged in the caution tone, and Rejected in the destructive tone, each with its icon.

`ValueChange` shows a value an event replaced: the old value struck in the destructive tone above the new value in the positive tone, inside a group named by its label. The `del` and `ins` elements let assistive technology hear a removal and an addition. Claimwick's expense history shows an amount corrected from 84.20 to 132.00 as one value change named Amount.

`FileField` takes a file through a labelled drop zone built on a real file input: it accepts `accept`, `multiple`, and `disabled`, reports chosen files through `onFiles`, and shows the drop prompt and the chosen files under translated labels. Dropping files reports them the same way choosing them does, and keyboard readers reach the zone through the file input itself. The Claimwick expense form attaches a receipt photo through `FileField` with its drop prompt and chosen-file names.

`CountryField` offers one ISO 3166-1 alpha-2 country through the package `Combobox`, naming each country with `Intl.DisplayNames` in the label locale and sorting the names in that locale, while `value` and `onChange` carry the two-letter code. The code list is a constant in the package with the 249 officially assigned codes, so the package carries no country data dependency, and an optional `countries` list narrows the choice. The Claimwick expense form records the country where the money was spent, narrowed to the countries the team visits.

`Combobox` accepts optional option groups: an option names a `group` label, and the options of one group draw under that group heading in the order given while typing still filters across the groups. Claimwick groups expense categories under Travel and Office.

`CurrencyField` offers one ISO 4217 currency through the package `Combobox`, naming each currency with `Intl.DisplayNames` in the label locale from `Intl.supportedValuesOf("currency")`, while `value` and `onChange` carry the three-letter code. An optional `common` list of codes draws first as its own group, and an optional `currencies` list narrows the choice to the codes a product allows. Claimwick puts USD, EUR and GBP first.

`DocumentPreview` views one attached file, an image or a PDF given by URL with its media type, with zoom in, zoom out and fit commands under translated labels, a text alternative, and the file name as an open-in-new-tab link for a type it cannot draw. The drawing stays inside its region while the commands scale it. Claimwick shows the receipt photo beside the expense facts.

`EmptyState` carries an optional body sentence under its title naming why the list holds no rows or what the reader does next. The Claimwick expense list shows "No expenses yet" with "Add a receipt to start your first report."

Each `MetricGrid` tile carries an optional basis line under its value naming what the figure covers. The Claimwick November summary shows each tile with its coverage, such as "This month, 12 expenses" under the submitted total.

Each `ActionList` row carries an optional description line under its label, an optional trailing value, and an optional state drawn with `StateBadge`. The Claimwick approvals list shows each report with its submitter, total, and state, such as Report R-2091 submitted by the field team at $256.49 in the Submitted tone.

A `DataTable` column sets `sortable` to offer ordering; the table takes the current sort and reports each choice through `onSort` with `aria-sort` on the header, and the caller reads the rows and returns them ordered. A `totals` prop draws one footer row with its label in the first cell and each column total drawn as its kind. The Claimwick expense table sorts by date and amount and totals the amount.

### Reference UI Block Assembly

A reference UI block is a composition of one page type slot filled with primitives and composites, checked against the golden baseline and reused across routes. A route assembles its slots from these blocks instead of inventing structure per address: the unified toolbar-plus-table card is one block, the record header with state badge and overflow menu is one block, and the full-height wide review drawer is one block. A block that earns a fix earns it once in the shared package or the feature modules, and every route assembling it inherits the fix. Claimwick assembles every list route from that toolbar-plus-table block, so its expense, approval, and report lists share one filter order, one flush footer, and one pagination shape.

### Spacing, Type, and Control Rhythm

Spacing runs on a 4px and 8px scale: 8px inside button and control groups, 16px inside sections and between fields, 20px or 24px card padding, and 24px between major regions. The Claimwick record card pads 24px, gaps its sections 16px, and gaps its action row 8px. Two cards from different authors still line up on that scale.

Text inputs, selects, date pickers, money inputs, and standard buttons stand 36px tall, with compact table and inline actions at 32px. Amounts use tabular numerals and property columns align, so totals scan down instead of jumping. Uniform height lines up rows and bars without per-case tuning.

Form fields sit in `FieldGrid` groups of at most 6 fields on 12 aligned columns. The Claimwick entry form groups payer, date, and amount in one group and lines in the next. Form content caps at the narrow width, with inputs at full section width.

An `ActionBar` orders primary, secondary, and danger with one primary per bar in matching sizes. The Claimwick approval bar shows Approve before Cancel with Approve as the single primary. Property keys and values align in `PropertyList` columns, and a card with two labeled groups divides them with a `Subsection` divider instead of a nested card.

Controls show a visible focus indicator with 3:1 contrast, and each route renders one `h1` naming its job with lower headings beneath. Icons come from the single manifest-pinned set at consistent sizes per use. Metric tiles sit in balanced desktop rows with no orphan trailing tile, as the Claimwick period summary shows with four tiles in one row.

### Motion Tokens

Dialogs, side sheets, popovers, and tabs animate on `150ms` to `200ms` transition tokens, and the product honors `prefers-reduced-motion` by rendering the same state changes without motion. The Claimwick invite dialog opens on the dialog token and appears at once when the reader prefers reduced motion.

### Tokens, Density, and the Generated Stylesheet

The consumer owns its brand as tokens, and the package owns how those tokens reach the page. The consumer keeps its design tokens in its DTCG tokens file, and `litespec sync` writes them into `src/lib/app/tokens.generated.css`. The package `theme.css` reads the token CSS variables, so no route or component names a raw color, radius, or font. Density is the one choice a route makes: it sets the `data-density` attribute to `public-light`, `application-balanced`, or `admin-dense`, and the attribute changes region spacing only. Controls stay 36px tall and compact actions stay 32px in every density. The Claimwick console takes its palette from the generated token stylesheet and marks its console density with `data-density`.

#### The Four-Tier Style Model

Style runs in four tiers: the style preset, the root attribute set, the registered consumer components, and the area slot mapping. The preset names one complete look. The root attributes adjust one axis each: `data-radius` of `tight`, `standard`, or `soft`; `data-surface` of `outlined` or `filled`; `data-card-header` of `divided` or `banded`; `data-card-footer` of `divided` or `plain`; `data-area-mark` of `chip`, `bar`, or `none`; `data-primary-style` of `ink` or `brand`; and `data-figures` of `split-decimals` or `plain`. The registered consumer components are the project components the package allows beside its own. The area slot mapping sets `data-area-slot` to `1` through `8` or `neutral`, which points the five area variables at one numbered category or at the neutral tone. The Claimwick console uses the standard preset with an outlined surface and a divided header, and its spending chart sets `data-area-slot="1"`.

#### The Single In-Shell Canvas

`AppShell` draws one centered canvas of `1200px` for every in-shell route, so list, record, form, settings, work, and report routes share one content width. On desktop the page keeps `scrollbar-gutter: stable`, so a short route and a tall route align. On mobile at `720px` and below the canvas keeps full width with no forced gutter. The Claimwick expense list and expense record both fill the same `1200px` canvas, and neither route shifts when its table grows.

#### Card Headers and Source Footers

Every card uses one header row of `68px` and one source footer row of `40px`. The header carries the title, the description, and the commands; the footer carries the source line. A `divided` header draws a rule under the header, and a `banded` header fills the header band. A `divided` footer draws a rule above the footer, and a `plain` footer leaves the footer on the card surface. The Claimwick expense record shows its title and Approve command in the `68px` header and its imported-at line in the `40px` footer.

#### MetricDelta Beside ValueChange

`MetricDelta` and `ValueChange` answer different questions. `ValueChange` shows one replaced value: the old value struck in the destructive tone above the new value in the positive tone. `MetricDelta` shows the move beside a metric tile value: the direction and size of the change without repeating the replaced value. The Claimwick expense history shows an amount correction as one `ValueChange` named Amount, while the November summary shows each tile total with a `MetricDelta` naming the move against October.

#### Notice Areas and Tones

`Notice` takes a tone of `info`, `success`, `warning`, or `danger` and draws through the area slot mapping, so each tone reads its mark, text, fill, edge, and soft colors from one category or tone entry. The Claimwick per-diem note renders in the `info` tone, the approval confirmation in `success`, the missing receipt in `warning`, and the duplicate block in `danger`.

#### ChartCard Kinds

`ChartCard` renders one of four kinds with the same title, description, and table view contract: `grouped-bar` for grouped bars across positions, `period-grid` for period cells in a grid, `line` for one line per series, and `ranked-bars` for bars ordered by value. A chart holds at most five series, one per chart token. The Claimwick expense report fills a `grouped-bar` card with monthly totals and toggles the table view for the same figures.

### Extension Points

The props a page type takes mirror its regions, and nothing else crosses the route boundary. The only snippets a page type accepts are its declared extension points: a cell renderer for a column `as: cell:<Name>`, the `drawing` region, the body of a `WorkPage` mode, and the `context` of a `WorkPage`. A column with `as: cell:<Name>` renders its own cell snippet, so a state column renders its badge through the named renderer instead of a hand-built cell. The Claimwick expense decision fills the body of its `WorkPage` mode with the approval form, and a custom drawing lives in its `drawing` region instead of a new element.

### The Lint Plugin

The plugin lives at `apps/eslint-plugin/`, versioned with the manifest release, and exports a `recommended` flat config for Svelte frontends. A consumer enables the set with one spread and carries no hand-written page rules of its own.

```js
import litespec from "@litespec/eslint-plugin";
export default [...litespec.configs.recommended];
```

| Rule | Fails on | Scope |
|:---|:---|:---|
| `@litespec/no-layout-utilities` | Layout and spacing utilities (`m-*`, `p-*`, `gap-*`, `space-*`, `flex*`, `grid*`, `w-*`, `h-*`, `size-*`, `min-*`, `max-*`, `col-*`, `row-*`, `items-*`, `justify-*`, `self-*`, `place-*`, `inset-*`, `top-*`, `left-*`, `right-*`, `bottom-*`) in any class attribute, `class={...}` expression, template string, or `cn(...)`/`tv(...)` argument | Every `src/**/*.svelte` and `src/**/*.ts` file of the app, not `*.visual.svelte` |
| `@litespec/no-arbitrary-values` | Any `-[...]` arbitrary value or arbitrary property | Every app file, including `*.visual.svelte` |
| `@litespec/no-raw-styles` | Class directives, style directives, and `style=` attributes | Every app file except `*.visual.svelte` |
| `@litespec/route-imports` | A route file importing anything outside `@litespec/ui-svelte`, the app module entry points, `@tanstack/svelte-query`, `$app/*`, `./$types`, the generated navigation, records and language files, and stylesheets; a layout file may also import frame code under `#lib/app/` | `src/routes/**` |
| `@litespec/visual-files-only-draw` | A form, input, button, or page type element inside a `*.visual.svelte` file | `**/*.visual.svelte` |

The table above names each rule with what it fails on and the files it covers. Each message names the replacement: `Stack`, `Inline`, a token, or a page type region. A file that holds a drawing no composite makes ends with `.visual.svelte` and draws through `<svg` or `<canvas`, as the [components](components.md) page states, and the plugin keeps form and layout elements out of it.

## Standards

### Declare One Visual Reference

**ID:** `litespec/packs/svelte/ui-package#declare-one-visual-reference`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A product MUST declare exactly one visual reference in its product record.

**Rationale:** One reference gives every route the same density, navigation, tables, and hierarchy. Two references split the product into two looks. No check tells which route follows which once the product splits.

**Example:** The Claimwick console declares one calm business reference, and every list and settings route follows it. A reader meets the same tables and hierarchy on each route.

**Reviewed for:** Does the product record name exactly one visual reference? Check the product record.

### Keep `shadcn-svelte` Close to Upstream

**ID:** `litespec/packs/svelte/ui-package#keep-shadcn-svelte-close-to-upstream`

**Strength:** required

**Applies to:** artifact: component

**Statement:** The shared package MUST build on shadcn-svelte near its upstream defaults at the manifest pin, with product composites wrapping near-upstream base controls through the product's `tokens.json` palette and radii at uniform 36px and 32px control heights, and with no rebuilt wrapper or forked input internal.

**Rationale:** Near-upstream code merges cleanly on each release. Rebuilt wrappers and forked input internals multiply upgrade cost and hide intent. A product composite takes its palette and radii from `tokens.json` and keeps the uniform heights, so the upstream control underneath stays unchanged. Review tells drift from design only when local changes stay small. Settled by [decision/0024-keep-the-ui-source-lock](decision/0024-keep-the-ui-source-lock).

**Example:** The Claimwick console composes the shared package at the manifest pin. Its routes wrap the shared controls with the generated token stylesheet, so controls stay 36px tall and 32px in compact rows, and align with the record card. Its feature components track upstream instead of rebuilding it.

**Reviewed for:** Does any shared component rebuild an upstream primitive with different padding, radius, or height, or fork an input internal? Check the shared package beside the registry output and its `tokens.json`.

### Build Pages from Locked Primitives

**ID:** `litespec/packs/svelte/ui-package#build-pages-from-locked-primitives`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** Page geometry MUST come from `FieldGrid`, `ActionBar`, `PropertyList`, and `MetricGrid`, each used for its single job.

**Rationale:** One primitive per job keeps geometry consistent without per-route tuning. A hand-built grid beside `FieldGrid` reimplements its alignment and drifts on the next edit.

**Example:** The Claimwick expense form lays its fields on `FieldGrid`, and its submit row uses `ActionBar` with primary and cancel in order. Geometry comes from the primitives on both parts.

**Reviewed for:** Does any route or feature component build grid, bar, property, or metric geometry outside the four primitives? Check the route and module sources.

### Keep Spacing on the 4px and 8px Scale

**ID:** `litespec/packs/svelte/ui-package#keep-spacing-on-the-4px-and-8px-scale`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** Gaps and padding MUST use the scale: 8px inside button and control groups, 16px inside sections and between fields, 20px or 24px card padding, and 24px between major regions.

**Rationale:** One scale keeps rhythm steady across routes. Cards from different authors still line up. Ad-hoc values break alignment one route at a time.

**Example:** The Claimwick record card pads 24px, its inner sections gap 16px, and its action row gaps 8px. Each value sits on the scale.

**Reviewed for:** Does every gap and padding value sit on the stated scale? Check the shared primitives and the route sources.

### Compose One Page Type per Route

**ID:** `litespec/packs/svelte/ui-package#compose-one-page-type-per-route`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A route MUST compose exactly one page type and fill only its declared slots with primitives and feature components.

**Rationale:** One page type per route gives each address a single job and a fixed shape. A route mixing two page types serves two jobs. A slot filled with raw elements bypasses the primitives that keep geometry steady.

**Example:** The Claimwick expense list composes the list page type with header, filter bar, table, and pagination slots. Each slot holds primitives and feature components.

**Reviewed for:** Does every route compose one page type with only declared slots filled? Check each route entry.

### Pass Data and Labels, Never Layout

**ID:** `litespec/packs/svelte/ui-package#pass-data-and-labels-never-layout`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A route MUST pass only data and already-translated labels to a page type, never layout.

**Rationale:** Layout inside a route argument rebuilds geometry per address. Two routes drift apart one prop at a time. Data and labels keep the route to what the reader reads, while the page type keeps how it draws.

**Example:** The Claimwick expense list passes its rows, columns, filter values, and translated labels to `ListPage` and holds no layout class. Spacing and arrangement come from the page type.

**Reviewed for:** Does any route pass a layout value, class, or style to a page type? Check the page type props each route sets.

### Use Only Declared Extension Points

**ID:** `litespec/packs/svelte/ui-package#use-only-declared-extension-points`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A route MUST use only the declared extension points of the page type it composes: a cell renderer for a column `as: cell:<Name>`, the `drawing` region, the body of a `WorkPage` mode, and the `context` of a `WorkPage`.

**Rationale:** An undeclared snippet punctures the page type boundary. The next package change breaks the route it bypassed, while a declared extension point carries the change with it. Closed extension points keep every custom render in one searchable set.

**Example:** The Claimwick expense decision fills the body of its `WorkPage` mode with the approval form, and its custom drawing lives in the `drawing` region. No other snippet crosses the page type boundary.

**Reviewed for:** Does any route fill a snippet outside the declared extension points? Check the snippets each route passes to its page type.

### Take Theme Values from the Generated Stylesheet

**ID:** `litespec/packs/svelte/ui-package#take-theme-values-from-the-generated-stylesheet`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** A Svelte frontend MUST read its theme values from the generated token stylesheet, selecting density through the `data-density` attribute.

**Rationale:** Tokens generated from the consumer token file keep the brand in one authored place. A raw color or radius in a route splits the brand into two sources, and each split hides which value the reader sees. Density through one attribute keeps region spacing on the same scale in every density.

**Example:** The Claimwick console takes its palette from the generated token stylesheet and marks its console density with `data-density`. No route names a raw color, radius, or font.

**Reviewed for:** Does every theme value come from the generated token stylesheet, with density set only through `data-density`? Check the app theme setup and the route sources.

### Refuse Raw Layout Utilities in Routes

**ID:** `litespec/packs/svelte/ui-package#refuse-raw-layout-utilities-in-routes`

**Strength:** required

**Applies to:** artifact: route

**Statement:** Route files MUST NOT use raw layout or spacing utilities directly: `m-*`, `mt-*`, `mb-*`, `mx-*`, `my-*`, `p-*`, `px-*`, `py-*`, `gap-*`, `space-*`, `flex`, `flex-*`, `grid`, `grid-*`, `w-*`, and `h-*`.

**Rationale:** Raw utilities in routes rebuild geometry per address. Two routes drift apart one class at a time. Primitives and feature components already carry the approved spacing and sizes.

**Example:** A Claimwick route lays its filters through the list page type filter slot, not through `flex` and `gap-4` classes in `+page.svelte`. Composition replaces styling in the route file.

**Checked by:** `@litespec/no-layout-utilities` fails on any banned utility in route and module files outside `*.visual.svelte`.

### Refuse Arbitrary Values

**ID:** `litespec/packs/svelte/ui-package#refuse-arbitrary-values`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** App files MUST NOT use any `-[...]` arbitrary value or arbitrary property.

**Rationale:** An arbitrary value smuggles a one-off size, color, or position past the token scale. Each one-off breaks the rhythm the primitives and the generated stylesheet hold. Tokens and page type regions already carry the approved values.

**Example:** A Claimwick route takes its narrow form width from the page type width, not from a `w-[480px]` class. The width stays on the shared scale.

**Checked by:** `@litespec/no-arbitrary-values` fails on any arbitrary value or arbitrary property in app files, including `*.visual.svelte`.

### Refuse Raw Styles Outside Visual Files

**ID:** `litespec/packs/svelte/ui-package#refuse-raw-styles-outside-visual-files`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** App files outside `*.visual.svelte` MUST NOT use class directives, style directives, or `style=` attributes.

**Rationale:** Fixed bindings keep styling in one vocabulary. The lint and a reviewer read the same four bindings on every component, while a raw style rewrites one element outside them.

**Example:** The Claimwick expense status chip toggles its overdue tone with `class:overdue` instead of a `style=` attribute. The binding reads as a class toggle beside the chip markup.

**Checked by:** `@litespec/no-raw-styles` fails on any class directive, style directive, or `style=` attribute outside `*.visual.svelte`.

### Keep Route Imports Inside the Boundary

**ID:** `litespec/packs/svelte/ui-package#keep-route-imports-inside-the-boundary`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A route file MUST import only the shared package, the app module entry points at `#lib/modules/<module>/index.ts`, the query cache library `@tanstack/svelte-query`, the SvelteKit helpers under `$app/*` and the route's own `./$types`, the generated navigation, records and language files, and stylesheets; a layout file (`+layout.svelte`, `+layout.ts`, `+layout.server.ts`) hosts the app frame and draws no screen, so it MAY also import the frame code under `#lib/app/`.

**Rationale:** A route that reaches past its boundary couples its address to another module's internals. The next module move breaks the route it reached into. Entry points keep each module's public surface in one place the route reads. The query cache library stays inside the boundary because the stack keeps route data in the cache: the load prefetches a key and the page reads it back.

**Example:** A Claimwick expense route imports `ListPage` from `@litespec/ui-svelte`, its query options and rows from `#lib/modules/spending/index.ts`, `createQuery` to read the prefetched key back from the cache, and its labels from the language dictionary. Nothing else crosses the route boundary. The Claimwick root `+layout.svelte` sets the session context from `#lib/app/session/session.ts`, because the frame lives in `src/lib/app`.

**Checked by:** `@litespec/route-imports` fails on any other import inside `src/routes/**`, and on a page file importing frame code under `#lib/app/` other than the records and language files.

### Draw Only in Visual Files

**ID:** `litespec/packs/svelte/ui-package#draw-only-in-visual-files`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A `*.visual.svelte` file MUST hold only custom drawing, never a form, input, button, or page type element.

**Rationale:** The suffix marks the one place outside the composites. A form element inside a drawing file splits interaction across two homes, and review loses the single pass that finds every custom drawing. Those elements belong in the page type region that owns them, written with the package components.

**Example:** The Claimwick receipt sparkline lives in `ExpenseSparkline.visual.svelte` and holds `<svg>` with no form or button. The suffix tells review that the file draws outside the composites.

**Checked by:** `@litespec/visual-files-only-draw` fails on any form, input, button, or page type element inside `**/*.visual.svelte`.

## Conventions

None.
