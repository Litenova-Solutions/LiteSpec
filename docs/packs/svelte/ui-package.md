# Svelte UI Package

**Stack:** svelte
**Concern:** frontend-ui

A Svelte frontend builds every route from upstream primitives and small copied UI Registry items with its theme in one stylesheet. This page is for developers who install the primitives, define the theme, copy UI Registry items, and keep routes inside the import boundary. A wrapper package around upstream code drifts on the next release, and a second theme source splits the product into two looks. The [UI Patterns](../../core/ui-patterns.md) page states the screen and component patterns these UI Registry items implement.

## Concepts

### Where Upstream Primitives Live

A Svelte frontend installs upstream shadcn-svelte v1 primitives verbatim into its own component tree with the UI Registry install command, with no wrapper package between routes and the installed output. The manifest pins each upstream version, so this page names the packages without repeating their numbers. Near-upstream code merges cleanly on each release, while a forked input internal multiplies upgrade cost and hides intent from review.

### How the Theme Reaches the Page

The application stylesheet defines the light and dark OKLCH palette with one inline theme mapping beside mode-watcher, and every primitive reads those values. One stylesheet gives the brand one home, so no route or component names a raw color, radius, or font. The Claimwick console defines its light and dark values once in its application stylesheet, and every route reads the same values through the primitives.

### Which UI Registry Items LiteSpec Ships

Only an item that owns stateful behavior or a strict cross-screen invariant earns a place beside the primitives, and each UI Registry item carries one named job. The table below names each UI Registry item with its registry name and its job, and the Svelte UI Registry publishes copy-in source for the same set at `registry/registry.json` so a team starts from proven code and owns the copy after it lands. The UI Registry also ships the pure table helpers as `litespec-table-helpers` and the client table query beside the UI Registry items, and items that sort, group, summarize, or page loaded rows share those helpers instead of each writing its own copy.

| Group | UI Registry Item | Registry Name | One job |
|:---|:---|:---|:---|
| Application Shells | AppShell | `litespec-shell-sidebar` | Sidebar shell with breadcrumbs, switcher, palette trigger, theme toggle, and skip link |
| Application Shells | ShellTopbar | `litespec-shell-topbar` | Topbar shell with horizontal navigation, skip link, and theme toggle |
| Application Shells | ShellAuth | `litespec-shell-auth` | Centered single-card sign-in layout with one heading and zero card nesting |
| Page Layouts | PageFrame | `litespec-page-frame` | Single heading page frame with subtitle, actions, and every state branch |
| Page Layouts | RichListLayout | `litespec-rich-list-layout` | Rich list page layout with metric, toolbar, content, and pagination slots inside PageFrame |
| Page Layouts | MasterDetailLayout | `litespec-master-detail-layout` | Master-detail page layout with list and detail slots and a narrow list-detail switch inside PageFrame |
| Page Layouts | DashboardLayout | `litespec-dashboard-layout` | Dashboard page layout with metric, banner, attention, and content slots inside PageFrame |
| Page Layouts | WizardPageLayout | `litespec-wizard-page-layout` | Wizard page layout with step indicator, readiness checklist, and footer actions inside PageFrame |
| Page Layouts | DetailPageLayout | `litespec-detail-page-layout` | Detail page layout with status badge, aside, and footer slots inside PageFrame |
| Page Layouts | SettingsPageLayout | `litespec-settings-page-layout` | Settings page layout with section navigation rail and save and discard controls inside PageFrame |
| Page Layouts | UnderlineTabs | `litespec-underline-tabs` | Underline tab strip with optional counts and link or button items for page sections |
| Data Display | DataTable | `litespec-data-table` | Sortable table with row links, kebab menus, selection bar, grouping, summaries, and loading and error states |
| Data Display | ChartCard | `litespec-chart-card` | Chart wrapper with loading and error states and a table fallback toggle |
| Data Display | MetricStrip | `litespec-metric-strip` | Strip of key figures, any count, with optional links, badges, and help |
| Data Display | BreakdownList | `litespec-breakdown-list` | Amount breakdown as bars, a stacked share, or a variance against a prior figure |
| Data Display | QueueList | `litespec-queue-list` | Sectioned or tabbed work queues with per-section loading, empty, and error states |
| Data Display | EmptyState | `litespec-empty-state` | Standalone empty state with density variants, optional icon and description, and an actions slot |
| Data Display | StatusBadge | `litespec-status-badge` | Closed state to badge mapping with one icon per state |
| Filters and Pagination | FilterBar | `litespec-filter-bar` | Search and filter toggles with collapsible extras, active filter chips, and reset |
| Filters and Pagination | Table Toolbar | `litespec-table-toolbar` | Facet popover, range popover, active filter chips, and pagination bar for table screens |
| Input Controls | Combobox | `litespec-combobox` | Searchable grouped list built on popover and command primitives |
| Input Controls | MultiSelectCombobox | `litespec-multi-select-combobox` | Multi-select grouped list with removable badges, built on popover and command primitives |
| Input Controls | DatePicker | `litespec-date-picker` | Date choice built on popover and calendar primitives |
| Input Controls | DateRangePicker | `litespec-date-range-picker` | Date range choice with presets and a clear control, built on popover and range-calendar primitives |
| Input Controls | DateInput | `litespec-date-input` | Editable date entry with typed validation and a popover calendar, built on popover and calendar primitives |
| Overlays and Commands | ConfirmDialog | `litespec-confirm-dialog` | Standard and destructive confirmation dialog with pending state and refusal display |
| Overlays and Commands | CompanionSheet | `litespec-companion-sheet` | Assistant sheet with messages, starter prompts, and stop and reset controls |
| Overlays and Commands | CommandPalette | `litespec-command-palette` | Searchable command palette with grouped and recent items, shortcuts, and badges |
| Overlays and Commands | DetailDrawer | `litespec-detail-drawer` | Detail drawer with title, optional status badge, sized panel, and close control, built on the sheet primitive |
| Workflow and Feedback | WizardStepper | `litespec-wizard-stepper` | Step sequence with an explicit finished state and a progress announcement |
| Workflow and Feedback | ReadinessChecklist | `litespec-readiness-checklist` | Checklist with a progress bar, step states, and an optional dismiss action |
| Workflow and Feedback | AttentionChips | `litespec-attention-chips` | Count chips that link to the records needing attention |
| Workflow and Feedback | ActionBannerStrip | `litespec-action-banner-strip` | Tonal banner strip with title, optional description, and action pills or actions |
| Headless Library | Table Helpers | `litespec-table-helpers` | Pure sort, group, summary, and CSV helpers shared by the table UI Registry items |

The table above names each UI Registry item with the behavior that earns its place, grouped by the job a route reaches for first. The date and combobox variants stay separate UI Registry items because each owns a different value shape and interaction: DatePicker chooses one date from a calendar, DateRangePicker chooses a start and end with presets, DateInput accepts typed entry with validation, Combobox chooses one grouped value, and MultiSelectCombobox chooses many values shown as removable badges.

The six generic page layouts (RichListLayout, MasterDetailLayout, DashboardLayout, WizardPageLayout, DetailPageLayout, and SettingsPageLayout) compose PageFrame with named slots, so a route fills slots instead of hand-drawing the page frame again. A rename-only alias around a primitive never lands here: Alert, Card, Sheet, and semantic description lists compose directly from installed primitives, as the Claimwick console shows on its record and list routes.

### How UI Registry Items Adapt to Their Container

Every reusable UI Registry item puts `@container` on its outer wrapper and switches its layout from the container width, so the same item stacks in a narrow panel and spreads in a full page. An item switches a mobile single-column stack at `@md:` (448px) or `@lg:` (512px) and never at `@sm:` (384px), because a phone-width panel still needs the stacked form. The Claimwick expense table keeps its identifier, amount, and state columns visible in a narrow container and brings secondary columns back at `@md:` and `@lg:`, so the saved route markup does not change when the panel around it changes.

### How UI Registry Items Keep Overflow Inside Their Wrappers

An item that scrolls sideways pairs `overflow-x-auto` with `overflow-y-hidden`, so vertical overflow clips inside the item instead of leaking a scrollbar or a focus ring onto the page. The one exception is an intentional keyboard-focusable scroll container, which carries `role="region"` and `tabindex="0"` so a keyboard reader can reach it. Short toolbars and chip rows wrap with `flex-wrap` instead of scrolling, so grouped controls stay visible without a sideways scroll region.

### Which Control Names a Panel and Which Names a Toggle

A trigger that governs its own panel is a tab: the tabs list carries `variant="line"` and each trigger owns one `Tabs.Content` panel, as a tabbed queue does. A selection that only filters a list or switches one view has no panel, so it renders as toggle buttons with `aria-pressed` inside a `role="group"`, never as panel-less `role="tab"` elements. The Claimwick expense list filters through pressed toggle buttons, while a screen whose sections each fill a panel uses real tabs.

### How Progress Reports Completion

Determinate progress renders through the stock `Progress` primitive with a clamped value and an accessible label, so the bar and its announcement read the same number. A readiness checklist derives its percent from the completed and total counts it receives and clamps the result from 0 to 100, and a stepper announces overall progress through a progress bar role with its current step. A hand-drawn bar with an inline width style announces nothing and drifts from the counts, so no UI Registry item draws one.

### How Routes Meet the Frame and UI Registry Items

A route composes the shared frame with the named UI Registry items in hand-written markup bound to its generated screen contract, so the record stays the source of truth and the route stays plain code. Each state of the screen draws through the frame with one heading, and empty states never duplicate header actions. The Claimwick expense list composes PageFrame with DataTable and FilterBar and reads its contract for its route, offers, and permissions, so a renamed use case fails the build at the route.

### Which Lint Rules Guard the Boundary

The plugin lives at `apps/eslint-plugin/`, versioned with the manifest release, and exports a `recommended` flat config for Svelte frontends. A consumer enables the set with one spread and carries no hand-written page rules of its own.

```js
import litespec from "@litespec/eslint-plugin";
export default [...litespec.configs.recommended];
```

| Rule | Fails on | Scope |
|:---|:---|:---|
| `@litespec/no-raw-color` | A raw color literal outside the application stylesheet | `src/**/*.{svelte,ts}` except `app.css` |
| `@litespec/route-imports` | A route import outside the boundary the provision below states | `src/routes/**` |
| `@litespec/no-non-const-assertions` | An `as` assertion other than `as const` | `src/routes/**`, `src/lib/modules/**`, and `src/lib/domain/**`, except `*.generated.ts` and `src/lib/app/api/**` |
| `@litespec/no-style-element` | A `<style>` element in route or UI Registry item code | `src/routes/**` and `src/lib/components/blocks/**` |
| `@litespec/no-unpaired-overflow-x` | `overflow-x-auto` without `overflow-y-hidden` | `src/lib/components/blocks/**`, except an element with `role="region"` and `tabindex` |
| `@litespec/no-sm-container-in-blocks` | An `@sm:` container variant in a UI Registry item | `src/lib/components/blocks/**` |
| `@litespec/no-iso-date-constructor` | A `new Date("YYYY-MM-DD")` literal call, which parses as UTC midnight and shifts the calendar day by timezone | `src/**/*.{svelte,ts}` |
| `@litespec/block-imports` | A UI Registry item importing `#lib/modules/*` or `src/routes/*` | `src/lib/components/blocks/**` |

The table above names each of the eight kept rules with what it fails on and the files it covers, and the recommended config applies all eight with strict file scoping so installed primitives under `ui/**` and generated files never false-positive. Upstream primitives use arbitrary CSS variables and data attribute selectors, so no rule bans those forms and review reads them as upstream code.

## Standards

### Install Upstream Primitives Inline from the Registry

**ID:** `litespec/packs/svelte/ui-package#install-upstream-primitives-inline-from-the-registry`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A Svelte frontend MUST install upstream shadcn-svelte v1 primitives verbatim under its own component tree with the registry command instead of keeping a wrapper package around them.

**Rationale:** Verbatim output merges cleanly on each upstream release, while a wrapper multiplies upgrade cost and hides intent, so review tells drift from design only when local changes stay small.

**Example:** The Claimwick console installs sidebar, card, button, table, dialog, and sonner verbatim and composes them in hand-written routes, so an upstream release lands without reconciling a fork.

**Reviewed for:** Does the tree hold upstream primitives as installed source with no wrapper package between routes and the registry output? Check the component tree and the workspace layout.

### Define the Theme Once in the Application Stylesheet

**ID:** `litespec/packs/svelte/ui-package#define-the-theme-once-in-the-application-stylesheet`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A Svelte frontend MUST define its light and dark OKLCH palette and inline theme mapping once in its application stylesheet beside mode-watcher.

**Rationale:** One stylesheet gives the brand one home while primitives read its variables, so a second source cannot split the look and review finds every color in one file.

**Example:** The Claimwick console defines its light and dark OKLCH values with one inline theme mapping in its application stylesheet, and every route reads the same values through the primitives.

**Reviewed for:** Do all colors and theme values come from the application stylesheet with no second theme source? Check the stylesheet and the route sources.

### Refuse Raw Colors Outside the Stylesheet

**ID:** `litespec/packs/svelte/ui-package#refuse-raw-colors-outside-the-stylesheet`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** Route and component code MUST NOT name a raw color literal outside the application stylesheet.

**Rationale:** A literal in route or component code splits the brand into two sources, and each split hides which value the reader sees until someone compares files by hand.

**Example:** A Claimwick route takes its warning tone from the stylesheet variables through the badge variant instead of writing a literal beside the markup.

**Checked by:** `pnpm eslint` fails on any raw color literal outside the application stylesheet.

### Compose Each Route from the Frame and Named Blocks

**ID:** `litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-blocks`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A route MUST compose its screen from the shared frame and the named UI Registry items with hand-written markup that reads its typed screen contract.

**Rationale:** Hand-written markup keeps each address readable while typed contracts fail the build when an identifier or permission drifts, so the record stays the source of truth and the route stays plain code.

**Example:** The Claimwick expense list composes PageFrame with DataTable and FilterBar and reads `screen-contracts.generated.ts` for its route, offers, and permissions, so a renamed use case fails the build at the route.

**Reviewed for:** Does each route compose frame and UI Registry items in hand-written markup bound to its generated contract? Check the route sources beside the generated contracts.

### Refuse Thin Wrappers Around Upstream Primitives

**ID:** `litespec/packs/svelte/ui-package#refuse-thin-wrappers-around-upstream-primitives`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A frontend MUST NOT add a UI Registry item that only renames a primitive without owning state or a cross-screen invariant.

**Rationale:** A rename adds an import hop with no behavior while each copy drifts from the primitive it shadows, so the tree fills with aliases that read as API while upstream fixes pass them by.

**Example:** The Claimwick console composes Alert, Card, and Sheet directly from installed primitives instead of adding aliases such as Callout or StatCard, and it reserves UI Registry items for stateful pieces such as ConfirmDialog and DataTable.

**Reviewed for:** Does every UI Registry item own state or a cross-screen invariant with no rename-only alias in the tree? Check the UI Registry item folder beside the installed primitives.

### Install Registry Blocks as Editable Source

**ID:** `litespec/packs/svelte/ui-package#install-registry-blocks-as-editable-source`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A team that reuses a LiteSpec UI Registry item MUST copy its source from the UI Registry into its own tree and own the copy after the copy lands.

**Rationale:** Copied source stays editable beside the routes it serves while the UI Registry stays a starting point, so a team adapts an item without waiting on a package release and later improvements arrive as a fresh copy.

**Example:** The Claimwick console copies the page frame source from the UI Registry and adjusts its header copy in its own tree, so the shared starting point stays clean and the product keeps its own words.

**Reviewed for:** Does reused UI Registry item source live in the app tree as owned code with no package dependency on the UI Registry? Check the UI Registry item folder and the package manifest.

### Keep Route Imports Inside the Boundary

**ID:** `litespec/packs/svelte/ui-package#keep-route-imports-inside-the-boundary`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A route file MUST import only installed primitives, owned UI Registry items, domain components, module entry points, the query library, SvelteKit helpers, generated contracts and records and language files, and stylesheets, with app frame code allowed only in layout files that draw no screen.

**Rationale:** A route that reaches past its boundary couples its address to files that move with another module, so the next module edit breaks the route while entry points keep each public surface in one place the route reads.

**Example:** A Claimwick expense route imports its table and filter from owned UI Registry items, its query options from the spending entry point, its labels from the language dictionary, and its contract from the generated file, with nothing else crossing the boundary.

**Checked by:** `pnpm eslint` fails on any route import outside the stated boundary.

### Solve Layout with Stock Primitives Before Customizing

**ID:** `litespec/packs/svelte/ui-package#solve-layout-with-stock-primitives-before-customizing`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** A Svelte frontend MUST solve layout, spacing, state styling, and visual defects through stock shadcn-svelte primitives, established upstream templates (such as `sidebar-07` and `dashboard-01`), and the Tailwind v4 stylesheet before customizing through Tailwind tokens, layout composition, or shared UI Registry blocks where a user job or UX reference requires it, keeping zero `<style>` blocks, zero raw colors, and zero thin wrappers around upstream primitives.

**Rationale:** Custom CSS and compensatory wrapper props fight upstream updates, hide missing Tailwind v4 variants or stock layout usage, and multiply drift across routes, so starting with stock defaults keeps every screen consistent and upgradeable. A user job or a UX reference that stock defaults cannot meet takes the change to Tailwind tokens, layout composition, or a shared UI Registry block in the same change instead of a weaker screen.

**Example:** When a Claimwick switch or tab renders without active styling or a toolbar dropdown stretches too wide, the developer checks the Tailwind v4 `@custom-variant` rules in `app.css` and composes stock primitives directly instead of adding a `<style>` block or a custom filter wrapper. When no stock composition meets a Claimwick user job, the developer upgrades the shared UI Registry block with Tailwind tokens and layout composition and keeps zero `<style>` blocks, zero raw colors, and zero thin wrappers.

**Reviewed for:** Did the change start with stock shadcn-svelte primitives, upstream layout templates, and `app.css` tokens, introduce custom CSS or wrapper props only where a user job or a UX reference required layout composition, Tailwind tokens, or a shared UI Registry block, and keep zero `<style>` blocks, zero raw colors, and zero thin wrappers? Check the route, UI Registry item, and stylesheet diff.

### Keep One Stable Shell Frame Width

**ID:** `litespec/packs/svelte/ui-package#keep-one-stable-shell-frame-width`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** Every in-shell route MUST render inside one consistent left-aligned container width under `Sidebar.Inset` with no page-container width jumps between list, detail, settings, and form routes, constraining standalone form line-length on the inner body or card instead of shrinking and centering the page container.

**Rationale:** Switching the outer page container between centered narrow and wide widths shifts the page heading horizontally on every navigation and tempts authors into custom layout hacks, while one stable shell frame keeps navigation calm and predictable.

**Example:** In the Claimwick console, every in-shell route shares one left-aligned `max-w-7xl` frame inside `Sidebar.Inset`, and the standalone submit-expense form caps only its inner body at `max-w-3xl` while the page heading stays pinned to the same left edge as the expense list.

**Reviewed for:** Do all in-shell routes share one stable left-aligned container width and header alignment, with standalone forms capping only their inner body or card? Check `PageFrame` and the standalone form routes.

### One Primary CTA per Screen View

**ID:** `litespec/packs/svelte/ui-package#one-primary-cta-per-screen-view`

**Strength:** required

**Applies to:** artifact: route, component

**Statement:** A screen view MUST show at most one primary action outside dialog and row scopes, with every destructive confirmation using `variant="destructive"`.

**Rationale:** Two solid buttons in one view leave the reader to guess which command is the happy path, and a destructive button styled like the happy path reads as safe. One primary action names the next step, and destructive styling keeps danger visible.

**Example:** The Claimwick expense list keeps one primary New expense action in the page header, with row level Edit and Delete in a trailing kebab menu. Delete confirms through ConfirmDialog with `variant="destructive"`, so the red button reads as danger and not as save.

**Reviewed for:** Does any screen view render more than one `variant="default"` button outside dialogs and row menus, or a destructive confirmation without `variant="destructive"`? Check the route sources and the ConfirmDialog callers.

### Smart Default Workbench Mode and Honest Controls

**ID:** `litespec/packs/svelte/ui-package#smart-default-workbench-mode-and-honest-controls`

**Strength:** required

**Applies to:** artifact: route, component

**Statement:** A workbench MUST open in the mode that can act on the selected row, hide mode controls when no row can act, and ship no control whose result ignores its query.

**Rationale:** A workbench that opens on an empty mode asks for an extra click on every row, and a search or chat control that ignores its input teaches the reader not to trust the product. Defaults that follow the row keep the frequent path short, and every shipped control answers its query or is removed.

**Example:** The Claimwick reconciliation workbench reads the rule suggestion on the selected line, opens Record directly when no open item fits, renders a full width Empty card when the open count is zero, and labels its palette Jump to page or action until server search ships.

**Reviewed for:** Does any workbench open on a mode with no actionable target, leave mode controls visible on empty data, or ship a search or assistant input that ignores its query? Check the workbench state modules and the palette and companion components.

### Prioritize Table Columns and Outer Pagination

**ID:** `litespec/packs/svelte/ui-package#prioritize-table-columns-and-outer-pagination`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** Every DataTable MUST keep the primary identifier, the amount, and the state visible at 390px with secondary columns hidden, place pagination outside the scroll container as a sibling footer, sort money through a numeric sort value, keep row links active on custom first cells, and honor destructive marking on single row actions.

**Rationale:** A reader on a narrow screen still needs the row name, its amount, and its state to act, and a pagination control inside the scroll container sits off screen on the first page. Text sorting puts large amounts before small ones, a dropped row link strands custom rows, and a destructive action without its tone reads as safe.

**Example:** The Claimwick expense table keeps Description, Amount, and Status visible at phone width, hides Category and Date until md, renders Show more in a footer below the scroll container, sorts Amount through `sortValue: (row) => Number(row.amount.amount)`, and keeps row links active on custom first cells.

**Reviewed for:** Does any table hide its identifier, amount, or state at 390px, place pagination inside the scroll container, sort money as text, drop row links on a custom first column, or lose destructive marking on a single row action? Check the table column definitions and the DataTable callers.

### Keep Contextual Help out of Critical Work Paths

**ID:** `litespec/packs/svelte/ui-package#keep-contextual-help-out-of-critical-work-paths`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** A workbench, dialog, or form MUST keep permanent help cards, bordered explainer boxes, and empty disclosure triggers out of the active work area, using a header popover help icon, a card description or field hint, or a single accordion, and rendering each disclosure trigger only when detail content exists.

**Rationale:** Help stacked in the work area pushes the task down the page and reads as content, while a disclosure trigger with no detail teaches the reader that help is empty. Help beside the heading or the field stays available without covering the task.

**Example:** The Claimwick expense record shows its rule explanation in one Accordion item in the header area, and the reconciliation workbench uses a Popover help icon in the decision card header. The rule explainer renders its ghost trigger only when formula lines, source, note, or children exist.

**Reviewed for:** Does any workbench, dialog, or form stack help cards or explainer boxes in its body, or render a disclosure trigger with no detail content? Check the workbench and explainer components.

### Switch Block Layout at Container Breakpoints

**ID:** `litespec/packs/svelte/ui-package#switch-block-layout-at-container-breakpoints`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A reusable UI Registry item MUST put `@container` on its outer wrapper and MUST switch its mobile single-column stack at `@md:` or `@lg:`, never at `@sm:`.

**Rationale:** A UI Registry item copied into pages of different widths reads its own container, so the same markup stacks in a sidebar panel and spreads in a full page. Switching at `@sm:` unfolds the item at a phone-width panel where the stacked form is still the readable one, and viewport breakpoints cannot tell the two placements apart.

**Example:** The Claimwick expense table puts `@container` on its outer wrapper, keeps Description, Amount, and Status visible in a narrow container, and brings secondary columns back at `@md:` and `@lg:`.

**Checked by:** `pnpm eslint` fails on an `@sm:` container variant in a UI Registry item through `@litespec/no-sm-container-in-blocks`.

### Pair Horizontal Overflow with Hidden Vertical Overflow

**ID:** `litespec/packs/svelte/ui-package#pair-horizontal-overflow-with-hidden-vertical-overflow`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A UI Registry item MUST NOT use `overflow-x-auto` without `overflow-y-hidden` unless the element is an intentional keyboard-focusable scroll container with `role="region"` and `tabindex="0"`, and short toolbars and chip rows MUST wrap instead of scrolling sideways.

**Rationale:** Unpaired horizontal scrolling lets vertical overflow, focus rings, and popovers leak onto the page around the item. A named focusable scroll region stays reachable by keyboard, and a wrapped toolbar keeps every control visible without a sideways scroll.

**Example:** The Claimwick expense table scroll container pairs its horizontal scrolling with hidden vertical overflow, and its filter chips wrap onto a second line instead of scrolling off the edge.

**Checked by:** `pnpm eslint` fails on unpaired `overflow-x-auto` in a UI Registry item through `@litespec/no-unpaired-overflow-x`.

### Show Progress Through the Progress Primitive

**ID:** `litespec/packs/svelte/ui-package#show-progress-through-the-progress-primitive`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A UI Registry item MUST render determinate progress through the stock `Progress` primitive, or a progress bar role with value bounds and an accessible label, with the value clamped to its range, and MUST NOT draw a bar with an inline width style.

**Rationale:** The primitive announces the same value it draws, so a reader who cannot see the bar hears the same completion figure. A hand-drawn width announces nothing, and an unclamped value can draw past the end of its track when the counts behind it change.

**Example:** The Claimwick expense readiness checklist renders its completion through the stock `Progress` primitive, deriving its percent from the completed and total counts it receives and clamping the result from 0 to 100.

**Reviewed for:** Does any UI Registry item draw determinate progress with an inline width style, an unclamped value, or no accessible label? Check the progress call sites in the UI Registry item folder.

### Verify Every Registry Block and Its Configurable Options

**ID:** `litespec/packs/svelte/ui-package#verify-every-registry-block-and-its-configurable-options`

**Strength:** required

**Applies to:** artifact: component

**Statement:** Every addition or change to a UI Registry item in the UI Registry MUST ship complete with minimal stock-first consumer configuration, UI Registry Preview demos exercising every supported variant, density, slot, and edge state, unit tests for pure logic, automated browser stress and accessibility checks across narrow and desktop viewports in light and dark themes, and visual review of the rendered output.

**Rationale:** Consumers copy UI Registry items into their own apps and adapt them through their exposed variants, densities, slots, controlled state, and localized labels. Those consumer adjustment points are where layout overflow, clipping, contrast drift, and broken keyboard flows appear. Requiring every configurable option to be demonstrated, stress-tested, accessibility-checked, and visually inspected before shipping keeps the UI Registry reliable across unrelated products without untested props.

**Example:** Adding a density switcher and column visibility menu to `DataTable` ships with updated UI Registry Preview controls in `apps/registry`, boundary unit tests for the table helpers, Playwright stress and accessibility checks across narrow and desktop viewports in light and dark themes, synced starter copies, and visual review of screenshots before merging.

**Checked by:** `litespec-maintain validate` confirms every registered UI Registry item has a UI Registry Preview demo loader and matches its starter copy, and `apps/registry` runs `check`, `test:unit`, `build`, and `test:stress` across all registered items.

### Record the Pattern, Source and Departures of Each UI Registry Item

**ID:** `litespec/packs/svelte/ui-package#record-the-pattern-source-and-departures-of-each-ui-registry-item`

**Strength:** required

**Applies to:** artifact: component

**Statement:** Each UI Registry item MUST carry `pattern`, `source` and `departures` in its `registry.json` `meta`, where `source` names one primary source with the date it was read and `departures` lists each place the item differs from that source with what, why and the evidence.

**Rationale:** An item that copies a recognized pattern inherits what many products learned about it, and an item that departs silently loses that without anyone noticing. Naming the pattern, one primary source and each departure lets a reviewer judge the item against the norm instead of re-deriving the norm, and lets an agent that copies the item see where it bends. Settled by [decision/0137-render-pages-from-templates](../../intent/decisions/0137-render-pages-from-templates/0137-render-pages-from-templates.md).

**Example:** The `DataTable` entry in `registry/registry.json` names the pattern `data table`, cites the shadcn-svelte data table page with the date read, and lists the grouping and summary cells it adds as departures, each with the reason and the file that shows it.

**Reviewed for:** Does each item in `registry/registry.json` carry all three fields, with a dated source and a reason for every departure? Where no published norm exists, does `pattern` say so and mark the item a LiteSpec convention at `default` strength?

## Conventions

None.
