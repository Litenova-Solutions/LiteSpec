# Svelte UI Package

**Stack:** svelte
**Concern:** frontend-ui

A Svelte frontend builds every route from upstream primitives and small copied blocks with its theme in one stylesheet. This page is for developers who install the primitives, define the theme, copy registry blocks, and keep routes inside the import boundary. A wrapper package around upstream code drifts on the next release, and a second theme source splits the product into two looks.

## Concepts

### Where Upstream Primitives Live

A Svelte frontend installs upstream shadcn-svelte v1 primitives verbatim into its own component tree with the registry command, with no wrapper package between routes and the installed output. The manifest pins each upstream version, so this page names the packages without repeating their numbers. Near-upstream code merges cleanly on each release, while a forked input internal multiplies upgrade cost and hides intent from review.

### How the Theme Reaches the Page

The application stylesheet defines the light and dark OKLCH palette with one inline theme mapping beside mode-watcher, and every primitive reads those values. One stylesheet gives the brand one home, so no route or component names a raw color, radius, or font. The Claimwick console defines its light and dark values once in its application stylesheet, and every route reads the same values through the primitives.

### Which Blocks the Registry Ships

Only a block that owns stateful behavior or a strict cross-screen invariant earns a place beside the primitives, and each block carries one named job. The table below names each block with its job, and the LiteSpec registry publishes copy-in source for the same set at `registry/registry.json` so a team starts from proven code and owns the copy after it lands.

| Block | One job |
|:---|:---|
| AppShell | Shell frame with navigation, switcher, palette, theme toggle, and skip link |
| PageFrame | Single heading page frame with subtitle, actions, and every state branch |
| DataTable | Cursor paged table with row links, kebab menus, selection bar, and loading and error states |
| FilterBar | Search with select and tab filters, collapsible extras, and active filter reset |
| ConfirmDialog | Standard and destructive confirmation dialog with pending state and refusal display |
| StatusBadge | Closed state to badge mapping with one icon per state |
| Combobox | Searchable grouped list built on popover and command primitives |
| DatePicker | Date choice built on popover and calendar primitives |
| ChartCard | Thin chart wrapper with loading and error states and a table fallback toggle |

The table above names each block with the behavior that earns its place. A rename-only alias around a primitive never lands here: Alert, Card, Sheet, and semantic description lists compose directly from installed primitives, as the Claimwick console shows on its record and list routes.

### How Routes Meet the Frame and Blocks

A route composes the shared frame with the named blocks in hand-written markup bound to its generated screen contract, so the record stays the source of truth and the route stays plain code. Each state of the screen draws through the frame with one heading, and empty states never duplicate header actions. The Claimwick expense list composes PageFrame with DataTable and FilterBar and reads its contract for its route, offers, and permissions, so a renamed use case fails the build at the route.

### Which Lint Rules Guard the Boundary

The plugin lives at `apps/eslint-plugin/`, versioned with the manifest release, and exports a `recommended` flat config for Svelte frontends. A consumer enables the set with one spread and carries no hand-written page rules of its own.

```js
import litespec from "@litespec/eslint-plugin";
export default [...litespec.configs.recommended];
```

| Rule | Fails on | Scope |
|:---|:---|:---|
| `no-raw-color` | A raw color literal outside the application stylesheet | Every app file except `app.css` |
| `route-imports` | A route import outside the boundary the provision below states | `src/routes/**` |
| `no-non-const-assertions` | An `as` assertion other than `as const` | Route and module code, as the [components](components.md) page states |

The table above names each kept rule with what it fails on and the files it covers. Upstream primitives use arbitrary CSS variables and data attribute selectors, so no rule bans those forms and review reads them as upstream code.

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

**Statement:** A route MUST compose its screen from the shared frame and the named blocks with hand-written markup that reads its typed screen contract.

**Rationale:** Hand-written markup keeps each address readable while typed contracts fail the build when an identifier or permission drifts, so the record stays the source of truth and the route stays plain code.

**Example:** The Claimwick expense list composes PageFrame with DataTable and FilterBar and reads `screen-contracts.generated.ts` for its route, offers, and permissions, so a renamed use case fails the build at the route.

**Reviewed for:** Does each route compose frame and blocks in hand-written markup bound to its generated contract? Check the route sources beside the generated contracts.

### Refuse Thin Wrappers Around Upstream Primitives

**ID:** `litespec/packs/svelte/ui-package#refuse-thin-wrappers-around-upstream-primitives`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A frontend MUST NOT add a block that only renames a primitive without owning state or a cross-screen invariant.

**Rationale:** A rename adds an import hop with no behavior while each copy drifts from the primitive it shadows, so the tree fills with aliases that read as API while upstream fixes pass them by.

**Example:** The Claimwick console composes Alert, Card, and Sheet directly from installed primitives instead of adding aliases such as Callout or StatCard, and it reserves blocks for stateful pieces such as ConfirmDialog and DataTable.

**Reviewed for:** Does every block own state or a cross-screen invariant with no rename-only alias in the tree? Check the blocks folder beside the installed primitives.

### Install Registry Blocks as Editable Source

**ID:** `litespec/packs/svelte/ui-package#install-registry-blocks-as-editable-source`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A team that reuses a LiteSpec block MUST copy its source from the registry into its own tree and own the copy after the copy lands.

**Rationale:** Copied source stays editable beside the routes it serves while the registry stays a starting point, so a team adapts a block without waiting on a package release and later improvements arrive as a fresh copy.

**Example:** The Claimwick console copies the page frame source from the registry and adjusts its header copy in its own tree, so the shared starting point stays clean and the product keeps its own words.

**Reviewed for:** Does reused block source live in the app tree as owned code with no package dependency on the registry? Check the blocks folder and the package manifest.

### Keep Route Imports Inside the Boundary

**ID:** `litespec/packs/svelte/ui-package#keep-route-imports-inside-the-boundary`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A route file MUST import only installed primitives, owned blocks, domain components, module entry points, the query library, SvelteKit helpers, generated contracts and records and language files, and stylesheets, with app frame code allowed only in layout files that draw no screen.

**Rationale:** A route that reaches past its boundary couples its address to files that move with another module, so the next module edit breaks the route while entry points keep each public surface in one place the route reads.

**Example:** A Claimwick expense route imports its table and filter from owned blocks, its query options from the spending entry point, its labels from the language dictionary, and its contract from the generated file, with nothing else crossing the boundary.

**Checked by:** `pnpm eslint` fails on any route import outside the stated boundary.

### Solve Layout with Stock Primitives Before Customizing

**ID:** `litespec/packs/svelte/ui-package#solve-layout-with-stock-primitives-before-customizing`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** A Svelte frontend MUST solve layout, spacing, state styling, and visual defects through stock shadcn-svelte primitives, established upstream templates (such as `sidebar-07` and `dashboard-01`), and the Tailwind v4 stylesheet before adding custom CSS, `<style>` blocks, or wrapper props, treating customization strictly as a last resort.

**Rationale:** Custom CSS and compensatory wrapper props fight upstream updates, hide missing Tailwind v4 variants or stock layout usage, and multiply drift across routes, so exhausting stock defaults first keeps every screen consistent and upgradeable.

**Example:** When a Claimwick switch or tab renders without active styling or a toolbar dropdown stretches too wide, the developer checks the Tailwind v4 `@custom-variant` rules in `app.css` and composes stock primitives directly instead of adding a `<style>` block or a custom filter wrapper.

**Reviewed for:** Did the change exhaust stock shadcn-svelte primitives, upstream layout templates, and `app.css` tokens before introducing any custom CSS or wrapper props? Check the route, block, and stylesheet diff.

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

**Example:** The Claimwick VAT return shows one Accordion item prefixed with the box code in the header area, and the reconciliation workbench uses a Popover help icon in the decision card header. The rule explainer renders its ghost trigger only when formula lines, source, note, or children exist.

**Reviewed for:** Does any workbench, dialog, or form stack help cards or explainer boxes in its body, or render a disclosure trigger with no detail content? Check the workbench and explainer components.

## Conventions

None.
