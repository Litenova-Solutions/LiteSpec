---
name: litespec-svelte-design
description: Design a Svelte route, screen composition, contract binding, query mutation, refusal mapping, or i18n dictionary in a LiteSpec Svelte frontend. Load before adding or restructuring Svelte routes.
metadata:
  generated-by: litespec
__LITESPEC_RELEASE_METADATA__
---

# Svelte Design Skill

This skill designs Svelte routes in a LiteSpec frontend, using the spending module of Claimwick, the expense product, in every example.

It is version-locked to the LiteSpec release that synced it into `.agents/skills/`. When the copy drifts, `litespec sync --check` reports it.

## Use Tier A Skills for Framework Mechanics

This skill never restates framework mechanics. Tier A owns generic Svelte 5 runes, snippets, stores, motion, forms, Tailwind v4 theme tokens, the `shadcn-svelte` CLI, and `bits-ui` behavior.

Install both Tier A skills beside this one and consult them first for syntax, then return here for LiteSpec wiring:

```bash
npx skills add sveltejs/ai-tools --skill svelte-code-writer
pnpm dlx skills add huntabyte/shadcn-svelte
```

When Tier A and this skill disagree about LiteSpec wiring, such as contract names, route guards, or refusal mapping, this skill wins. When they disagree about framework syntax, Tier A wins.

## Bind Every Route to Its Screen Contract

Every route imports its typed contract from `screen-contracts.generated.ts` and uses nothing else for identity, parameters, permissions, and navigation.

A contract object binds the screen id, the route path, typed href builders for the route and for each `leadsTo` target, the offered use-case identifiers, and the required permission ids.

The Claimwick expense list builds its row links and its compose link from the contract, so a renamed route parameter breaks `svelte-check` at compile time instead of at runtime:

```ts
import { screens } from "#lib/app/screen-contracts.generated.ts";
const href = screens["screen/claimwick.expense-detail"].href({ expenseId });
```

A route never hard-codes a sibling path, never parses a route parameter by hand, and never guards a permission the contract does not name.

`navigation.generated.ts`, `capabilities.generated.ts`, and `scenarios.generated.ts` are sealed generated files that `litespec sync` owns; never hand-edit them.

## Compose Every Route Through PageFrame

Every route renders through `PageFrame` from `lib/components/blocks/`, which owns the single visible `h1`, the optional description, back travel, supporting actions, and the shared state branches.

`PageFrame` handles `loading`, `empty`, `signedOut`, `noBusiness`, `forbidden`, `error` with trace id and retry, and `ready` so no route hand-rolls its own guards or duplicates header calls to action.

The Claimwick expense detail passes one title, one description, at most four trailing actions, and one state flag, and the frame picks the branch:

```svelte
<PageFrame title={words.detailTitle} description={expense.title} actions={detailActions} state={pageState}>
  {#snippet children()}...{/snippet}
</PageFrame>
```

A route keeps one `h1` per state, keeps empty states free of repeated header actions, and closes every dialog and sheet on `Escape` with scroll unlock and focus restore.

## Load and Save Through Query and Refusals

Reads run through TanStack Query against the typed endpoint client, writes run through a mutation, structural input runs through a Zod schema, and Domain refusals map onto fields.

The Claimwick submit-expense form declares its Zod shape once, posts through one mutation, and pins each refusal code beside the field it names instead of showing a bare toast:

```ts
const form = createForm(expenseSchema, { submit: (values) => submitExpenseMutation.mutateAsync(values) });
refusals.bindToFields(result.refusals, { title: "title", amount: "amount" });
```

A query key names the module, the screen, and the filter values, and invalidation names the same key so lists refresh after each successful mutation.

Test every optional API field with `== null` so both `null` and `undefined` take the absent branch, and read the clock only through the shared development-date helper in tests and previews.

## Read Words from One Typed Dictionary

Every visible string comes from the typed context under `lib/app/i18n/`, which holds frame keys, shared control keys for tables, pagination, dialogs, and filters, and one dictionary per screen.

The Claimwick expense list reads its title, its table headers, and its empty call to action from the screen dictionary, and `en` and `nl` carry the same keys so the dictionary check passes:

```ts
import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";
const words = readerWords();
const screen = $derived(words.current.screens["expense-list"]);
```

```svelte
<h1>{screen.title}</h1>
```

A route never concatenates translated fragments, never formats money or dates through ad hoc helpers, and never leaks a raw key, a raw UUID, `undefined`, `NaN`, or `[object Object]` into visible text.

## Hold Module Boundaries and Zero Orphaned Exports

A route file stays thin: it resolves the contract, reads words, wires queries and mutations, and composes `ui/*`, `blocks/*`, and `domain/*` pieces. Domain behavior lives under `lib/modules/<module>/screens/<screen>/`.

Under `apps/web/src/lib/` only `app`, `components`, `modules`, `screens`, and `hooks` stand, with zero flat files such as `src/lib/utils.ts`. A non-generated `.svelte` component or `.ts` logic file outside `+page.svelte` stays at 300 lines or fewer.

Shared domain pieces such as `ApprovalDisclosure` and `AccountField` live in `lib/components/product/` (slot 8, custom UI domain widgets) or in the owning module screen folder, and a second module imports them only through the owning module `index.ts`.

Every export has an importer. When a route stops using a table, filter, dialog, or helper, delete the file and its `index.ts` line in the same change so `knip` reports zero unused files and zero unused exports.

## Compose Inline Primitives Before Registry Blocks

Build screens from verbatim upstream primitives under `lib/components/ui/` first, then from the minimal stateful blocks under `lib/components/blocks/`, then from domain pieces. Copy a LiteSpec registry block into source only when it adds behavior primitives cannot hold.

Inline primitives own buttons, cards, badges, tables, fields, inputs, selects, calendars, tabs, dialogs, sheets, dropdown menus, tooltips, alerts, skeletons, breadcrumbs, progress, and `cn()` in `utils.ts`. Blocks own `AppShell`, `ShellTopbar`, `AuthPage`, `PageFrame`, `DataTable`, `TableToolbar` (which holds the search, view tabs, filters, chips, export controls and `PaginationBar`, with `FacetPopover`, `RangePopover`, `ActiveFilterChips` and `TableViewControls` beside it), `ConfirmDialog`, `StatusBadge`, `Combobox`, `MultiSelectCombobox`, `DateInput` (which holds the calendar popover and the typed entry), `FileUpload` (one file with a drop area, checks, progress and Undo), `DateRangePicker`, `MoneyInput` (the typed amount with its currency code), `Money` (one amount in the entry point's money pattern), `ChartCard`, `MetricStrip`, `WizardStepper`, `ReadinessChecklist`, `AttentionChips`, `BreakdownList`, `QueueList`, `CompanionSheet`, `CommandPalette`, `ActionBannerStrip`, `EmptyState`, `DocumentViewer`, `UnderlineTabs`, `DetailDrawer`, `ListPage`, `FormPage`, `ReportPage`, `FormFields` (the controls of a form, which the wizard, settings, workbench, auth and report templates draw too), `UnsavedChangesGuard` (the leave check `FormPage` composes), `ErrorSummary`, `ReviewAndConfirm` (the check-answers region before a final command), `DetailPage`, `WorkbenchPage`, `HomePage`, `WizardPageLayout`, and `SettingsPage`. The page templates and layouts compose `PageFrame` with named slots, and a route chooses content and state, not a layout variant. `UnderlineTabs` covers a tab row that switches panels and a navigation row of links. The shared `table-helpers.ts` functions and the `createClientTableQuery` helper from `client-table-query.svelte.ts` sit beside the blocks for sorting, grouping, summaries, CSV output, and paging of held rows. `value-format.ts` formats money and moments from the record patterns, and `template-helpers.ts` holds the state tokens and the filter and column rules that the page templates read.

Never wrap a primitive in a prop-bag alias that adds no state and no cross-screen invariant. Compose `Alert`, `Card`, `Sheet`, and semantic definition lists directly instead of adding one-off wrappers around them.

When fixing a visual, layout, or interactive defect (width jump, clipping, unstyled active state, overlap), start with stock upstream `shadcn-svelte` primitives, established templates (`sidebar-07`, `dashboard-01`), and Tailwind v4 `@custom-variant` rules in `app.css`. Custom CSS, `<style>` blocks, and compensatory wrapper props fight upstream releases, hide missing stock setup, and cause drift across routes. Introduce intentional layout composition, Tailwind v4 tokens, or a shared UI Registry block where a user job or a UX reference requires it and stock defaults cannot meet that need. Keep zero `<style>` hacks, zero raw color literals outside `app.css`, and zero thin prop-bag wrappers around upstream primitives.

Every in-shell route keeps one stable left-aligned shell frame width inside `Sidebar.Inset` with no `mx-auto` width switching between pages. Standalone forms constrain only their inner body or `<Card>` width (`max-w-2xl` or `max-w-3xl`) left-aligned under the exact same page header so navigation never jumps horizontally.

Keep zero nested cards: `document.querySelectorAll('[data-slot="card"] [data-slot="card"]')` must stay empty. Keep zero extra stylesheets and zero raw color literals outside `app.css`, which holds the one light and dark OKLCH palette beside `mode-watcher`.

Every reusable block puts `@container` on its outer wrapper and switches at `@md:` or `@lg:`, never `@sm:`, and pairs `overflow-x-auto` with `overflow-y-hidden` unless the element is a keyboard-focusable scroll region. Tabs with `variant="line"` govern one panel per trigger; a filter or view selection with no panel renders as `aria-pressed` toggle buttons. Determinate progress renders through the stock `Progress` primitive with a clamped value and a label, never a hand-drawn bar. The block ESLint rules (`@litespec/no-style-element`, `@litespec/no-unpaired-overflow-x`, `@litespec/no-sm-container-in-blocks`, `@litespec/no-iso-date-constructor`, `@litespec/block-imports`) guard these forms in CI.

## Format Money Neutrally with Kebab Row Menus

Money renders right-aligned with `tabular-nums` in the neutral body color on every screen, as a pre-formatted amount string the caller formats in the reader's locale. Color never carries the figure meaning; an icon plus a `StatusBadge` label carries state.

The Claimwick reimbursement report aligns every amount right, keeps figures neutral, and marks paid and refused with badges instead of tinted figures:

```svelte
<td class="text-right tabular-nums">{amountText}</td>
<StatusBadge status={report.status} />
```

Row actions live in a trailing kebab `DropdownMenu` once a row holds two or more commands, destructive commands confirm through `ConfirmDialog` with pending state and the structured refusal banner, and bulk selection uses the `DataTable` bulk bar.

## Follow Seven UX Rules

Design each screen with one clear next step, honest defaults, readable tables, help at the edge, clean inputs, localized selects, and explicit query keys.

1. One primary action per view. Keep one `variant="default"` button outside dialogs and row menus; route row commands through the kebab menu and confirm destructive commands with `variant="destructive"`. The Claimwick expense list keeps one primary New expense action with Delete behind ConfirmDialog.
2. Smart workbench defaults and honest controls. Open on the mode that can act on the selected row, hide mode controls when empty, and ship no search or chat control that ignores its query. The Claimwick reconciliation workbench opens Record directly when no open item fits and shows an Empty card when the open count is zero.
3. Prioritized columns and outer pagination. Keep identifier, amount, and state visible at 390px, hide secondary columns until the `@md:` container breakpoint, place Show more below the scroll container, sort money by its column `kind`, which compares exact decimal text, keep `rowHref` on custom first cells, and honor `action.destructive`. The Claimwick expense table keeps Description, Amount, and Status visible at phone width.
4. Help out of the work path. Keep permanent help cards and explainer boxes out of workbenches, dialogs, and forms; use a header Popover help icon, `Card.Description` or field hint, or one Accordion, and render each disclosure only with detail content. The Claimwick expense record shows its rule explanation in one Accordion item in the header area.
5. No double wrapped inputs and no buttons in alert text. Render `MoneyInput`, `AccountField`, and `IbanField` with no outer `Field`, and put alert buttons in `Alert.Action`, not `Alert.Description`. The Claimwick credit form renders `MoneyInput` directly in the row.
6. Localized selects for closed sets. Render each closed set enum through `Select` or `RadioGroup` with dictionary labels in the trigger and a muted placeholder when empty, not a free text `Input` or raw wire code. The Claimwick business form shows the matched Legal form label in the trigger.
7. Explicit filter axes and server projections. Pass every filter axis into the query factory and the `queryKey`, read no page address inside the factory, and read open items, totals, balances, and roles from server projections. The Claimwick expense list keys `listExpensesQueryOptions` by view, search, from, and to.

## Start Each Route from Its Page Template

Never start a route from a blank file. Run `litespec sync --scaffold screen/<id>`: it writes the route that renders the page template named in the screen's contract (`template` in `screen-contracts.generated.ts`), filled from the contract and the records it names. Then replace the empty data constants with the query, and leave the template to draw the page.

The Claimwick expense list renders `ListPage`, the expense form renders `FormPage`, and sign-in renders `AuthPage`; each route holds the contract binding, the labels, the data and the commands, and no layout class. A `custom` screen renders `PageFrame` and arranges its regions with the layout primitives.

When a template cannot express the screen, change the screen record or the template, not the route: an authorized redesign or a UX finding upgrades the shared UI Registry item in the same change, so every route that renders the template gains the fix. `@litespec/route-template` reports a route that renders another template than its contract names.

## Refuse Six Shortcuts

Each pair shows the shortcut first and the design second.

Do not fetch inside lifecycle hooks with hand-rolled state. BAD:

```ts
let rows = [];
onMount(async () => { rows = await fetch("/expenses").then((r) => r.json()); });
```

GOOD: read through TanStack Query keyed by module, screen, and filters so loading, error, retry, and invalidation behave the same on every route.

Do not surface a refused save as a bare toast. BAD:

```ts
toast.error(result.message);
```

GOOD: map each stable refusal code onto its field with the structured banner, as the Claimwick submit-expense form pins the empty-title refusal beside the title input.

Do not nest a card inside a card for visual grouping. BAD:

```svelte
<Card><Card><CardTitle>Receipt</CardTitle></Card></Card>
```

GOOD: keep one card per surface and group inner sections with headers, separators, and definition lists so the nested-card query stays empty.

Do not add a route-level stylesheet or a raw color literal. BAD:

```svelte
<style>.total { color: #0a7d2c; }</style>
```

GOOD: keep the palette in `app.css` and compose primitives with their props, so the Claimwick total stays neutral and right-aligned with `tabular-nums`.

Do not wrap a primitive in a prop-bag alias. BAD:

```svelte
<StatCard label="Total" value={total} />
```

GOOD: compose the upstream primitive directly from `ui/*`, so the Claimwick total is a `Card` with a label and a neutral figure instead of a one-off wrapper.

Do not leave an orphaned module export after a route moves on. BAD: keeping `ExpensesTable`, `ExpensesFigures`, and `ExpenseSendDialog` exported from the module `index.ts` after the route switched to `DataTable` and `ConfirmDialog`.

GOOD: delete each unused file and its `index.ts` line in the same change so `knip` passes with zero unused files and zero unused exports.
