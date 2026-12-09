# The Claimwick Screen

The expenses screen shows an employee their own expenses at `/expenses`. It is one of the three screens of Claimwick's web app, beside the expense record at `/expenses/{expenseId}` and the new-expense form at `/expenses/new`. This page traces that screen from its handcrafted route, through the typed contract `litespec sync` generates, the generated API client it reads, the inline shadcn-svelte and LiteSpec blocks it composes, and the synced Svelte skills that guide an agent, with the file of each step and the check that holds it.

## The Route

The screen lives at `apps/web/src/routes/expenses/+page.svelte`. Each route folder names an address rather than a use case, and two more folders sit beside it, `expenses/new/+page.svelte` and `expenses/[expenseId]/+page.svelte`, one per remaining screen.

The module script carries the screen's mark, which names the record the route implements:

```svelte
<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.expense-list" } as const satisfies LiteSpecMark;
</script>
```

The screen record is `.litespec/behavior/entry-points/claimwick-app/screens/claimwick-app.expense-list/claimwick-app.expense-list.yaml`, with the address `/expenses`. The record names the screen in `id`, `route`, `title`, `summary`, `job`, `archetype`, `offers`, `serves`, `fulfills`, `leadsTo`, `states`, `detailLevel`, and `terms`, using only the fields that apply. The one job here is that the employee scans the list for one expense, opens it to read or act on it, or starts a new one. The advisory `archetype` value is `list`; it names intent, not a generated component. Claimwick `offers` `use-case/spending.list-expenses` and `use-case/spending.submit-expense`, serves `step/submit-and-reimburse.watch-expenses`, and leads to `screen/claimwick-app.expense-record` and `screen/claimwick-app.new-expense`.

The route file holds no reusable logic. It reads the generated contract for `screen/claimwick-app.expense-list`, reads its typed i18n dictionary, wires queries and mutations, and renders inline primitives, registry blocks, and domain pieces. It stays idiomatic `shadcn-svelte`, not a generated route.

## The Typed Screen Contract

`litespec sync` stops emitting route files and style output. It emits pure TypeScript data and contract glue for a Svelte app: `navigation.generated.ts`, `screen-contracts.generated.ts`, `capabilities.ts`, `permissions.ts`, `refusals.ts`, `closed-sets.ts`, and `cast.ts`. `navigation.generated.ts` holds the plain navigation tree; `screen-contracts.generated.ts` holds one typed contract object per screen.

For `screen/claimwick-app.expense-list`, the `expenseList` contract binds `id`, `route`, advisory `archetype`, typed route-parameter href builders for `route`, typed `leadsTo` href builders for screens it can reach, offered use-case identifiers, and required permissions. The expense list can build links to `screen/claimwick-app.expense-record`, `screen/claimwick-app.new-expense`, and its own route without hard-coding sibling addresses. When a use case, permission, refusal code, route parameter, or i18n key changes, `svelte-check` fails at compile time, while `.svelte` routes remain handcrafted `shadcn-svelte`.

The advisory archetype values are `home`, `list`, `detail`, `form`, `workbench`, `wizard`, `report`, `settings`, `auth`, `outcome`, `landing`, and `custom`. None selects a generated Svelte wrapper or a layout. The generated contract names what the product must offer and reach; the route chooses which inline components and domain pieces serve the job.

## The Use Case Code

The list logic itself is a module, `apps/web/src/lib/modules/spending/expenses/list-expenses/litespec.ts`. Its mark names `use-case/spending.list-expenses`: the module folder mirrors the backend use case path in kebab case. The record it implements is [the List expenses use case](modules-and-records.md#the-use-cases).

## The Generated Client

The screen writes no request of its own. It calls the client in `packages/api/src/generated/sdk.gen.ts`, which is generated from the published contract. The `listExpenses` operation in that file calls `GET /api/expenses`:

```ts
export const listExpenses = <ThrowOnError extends boolean = false>(options: Options<never, ThrowOnError> = {}) =>
  (options.client ?? client).get<ListExpensesResponse, unknown, ThrowOnError>({
    url: "/api/expenses",
    ...options,
  });
```

The response type `ListExpensesResponse` holds one array, `expenses`, of `ExpenseRow` values. Both types live in `packages/api/src/generated/types.gen.ts`, so a change to the contract regenerates them, and the screen does not copy the contract.

The route reads `listExpenses` through TanStack Query keyed by module, screen, and filter values. It renders the returned rows in a `DataTable` inside `PageFrame`, with links from each row to the generated expense-record href builder. The example route has no separate load file, so it does not prefetch the list before rendering.

## Inline Components, Registry Blocks, and Domain Pieces

The screen is composed from verbatim upstream `shadcn-svelte` v1 primitives installed in `apps/web/src/lib/components/ui/`, not from a LiteSpec-owned wrapper package. The inline primitives include buttons, cards, badges, tables, fields, inputs, selects, calendars, tabs, dialogs, sheets, dropdown menus, tooltips, alerts, skeletons, breadcrumbs, and `cn()` in `utils.ts`. A primitive receives data and labels; a product keeps its own domain components in `apps/web/src/lib/domain/` or in the owning module.

Minimal reusable blocks live in `apps/web/src/lib/components/blocks/`. Use a block only when it encapsulates real stateful or behavioral complexity or a strict cross-screen invariant. The shared blocks are `AppShell`, `PageFrame`, `DataTable`, `FilterBar`, `ConfirmDialog`, `StatusBadge`, `Combobox`, `DatePicker`, and `ChartCard`. The expense list uses `PageFrame` and `DataTable`, adding `FilterBar`, `StatusBadge`, `ConfirmDialog`, `Combobox`, or `DatePicker` only when its job needs them. Compose `Alert`, `Card`, `Sheet`, and semantic definition lists directly; do not wrap a primitive in a prop-bag alias that adds no state and no invariant. Never nest a `Card` inside a `Card`. A screen whose job needs them also draws on the summary, stepper, checklist, queue, breakdown, companion, and table toolbar blocks in the registry; the expense list needs none of them.

LiteSpec publishes portable source-owned versions of `litespec-shell-sidebar`, `litespec-shell-topbar`, `litespec-shell-auth`, `litespec-page-frame`, `litespec-data-table`, `litespec-table-helpers`, `litespec-table-toolbar`, `litespec-filter-bar`, `litespec-confirm-dialog`, `litespec-combobox`, `litespec-date-picker`, `litespec-status-badge`, `litespec-chart-card`, `litespec-metric-strip`, `litespec-wizard-stepper`, `litespec-readiness-checklist`, `litespec-attention-chips`, `litespec-breakdown-list`, `litespec-queue-list`, and `litespec-companion-sheet` in `registry/registry.json`. Consumers copy registry blocks into editable source; LiteSpec does not hide them in an opaque component package.

`PageFrame` owns the unified single visible `h1`, optional subtitle, back travel, at most four trailing actions, and shared `loading`, `empty`, `signedOut`, `noBusiness`, `forbidden`, `error` with trace id and retry, and `ready` state branches. No route hand-rolls inconsistent guards, repeats header actions in an empty state, or renders a second `h1`. `DataTable` owns right-aligned `tabular-nums` money, first-column `rowHref`, a trailing kebab `DropdownMenu` for two or more row actions, bulk selection, cursor pagination outside its scroll container with `@container` column priorities that keep the identifier, amount, and state visible at 390px, and skeleton, empty, and error states. Destructive or standard confirmation uses `ConfirmDialog`, and a command is offered only when the generated contract names it.

The product defines one light and one dark OKLCH palette in `apps/web/src/app.css`, with `@theme inline`, paired with `mode-watcher`. Keep zero extra stylesheets, zero raw color literals outside `app.css`, and zero custom layout policing. Monetary values render right-aligned with `tabular-nums` in neutral body color.

## Synced Svelte Skills

An agent uses three non-overlapping skill tiers.

Tier A holds official ecosystem skills `svelte-code-writer` and `shadcn-svelte`. Tier A owns Svelte 5 runes, snippets, Tailwind v4 `@theme`, the `shadcn-svelte` CLI, and `bits-ui` mechanics. Install it beside the LiteSpec skill with `npx skills add sveltejs/ai-tools --skill svelte-code-writer` and `pnpm dlx skills add huntabyte/shadcn-svelte`. For Claimwick, Tier A answers syntax questions for an expense-list route; it never decides which use cases `offers` names.

Tier B is `litespec-svelte-design`, one unified LiteSpec-synced Svelte design skill. `litespec agent sync` copies it into `.agents/skills/litespec-svelte-design/` for `stacks: [svelte]`. The source template carries `generated-by: litespec` and `__LITESPEC_RELEASE_METADATA__`, and `litespec agent sync --check` reports drift. The skill covers generated screen contracts, `PageFrame`, TanStack Query, Zod, refusal-to-field binding, `== null`, unified `en` and `nl` i18n, module boundaries, no orphaned exports for `knip`, inline `ui/*`, minimal `blocks/*`, registry blocks, zero Card-in-Card, zero custom CSS, neutral `tabular-nums`, kebab row menus, golden blueprints, and refused shortcuts. Claimwick expense-list work starts from the list blueprint and changes only the fields, contract import, and words.

Tier C is a product-local domain UI skill. It lists only product facts such as Claimwick expense vocabulary, reimbursement states, domain components, and product disclosure rules. It adds no framework instruction that Tier A already owns and no LiteSpec wiring that Tier B already owns.

## The Browser Proof

The browser test `apps/web/tests/expenses/list-expenses.spec.ts` proves the scenario the list use case declares. Its `proves` call names `scenario/list-expenses.listing-own-expenses-succeeds`. The test opens `/expenses`, checks the table named "Your expenses, newest first", and waits for the text "The expenses are listed." The route suite in `apps/web/tests/routes/every-route.spec.ts` is the frontend's route check, and the project file names that folder as `routeSuite`.

## What the Model Checks

`litespec model check --root examples/claimwick` runs the controlled UI pass over the package, its design contract, and the one frontend, `web`, which declares `platform: svelte`. Slim screen checks cover reachability, dead ends, `offers`, `serves`, `leadsTo`, `states`, `fulfills`, default detail-level coverage, anonymous entry behavior, `frontend-refusal-unknown`, `frontend-permission-unknown`, `screen-command-limit`, `route-line-limit`, and unified `en`/`nl` i18n parity. [The Model and Its Checks](model-and-checks.md#the-full-check) lists the covered findings.

Tier 1 verification runs `svelte-check`, `litespec model check`, `litespec sync --check`, `litespec agent sync --check`, `knip`, and `eslint` running the eight `@litespec` rules `no-raw-color`, `route-imports`, `no-non-const-assertions`, `no-style-element`, `no-unpaired-overflow-x`, `no-sm-container-in-blocks`, `no-iso-date-constructor`, and `block-imports`. Tier 2 runs `litespec ui audit` and `route-health.spec.ts` in `light` and `dark`, at `1440x900` and `390x844` and in `390px` and `768px` containers, under `prefers-reduced-motion: reduce` rendering and `TZ=America/New_York`, in `en` and `nl`, in `anonymous` and `authenticated`, checking uncaught page exceptions, console errors, failed same-origin requests, `axe-core` `critical` or `serious` violations, one visible `h1`, zero horizontal overflow, no unintended inner vertical scrollbar, zero Card-in-Card, no leaked raw i18n keys or raw UUIDs, no `undefined`, `NaN`, or `[object Object]`, matching document language, and `Escape` scroll unlock plus focus restore. Tier 3 runs `filmstrip.mjs` and `journeys.spec.ts`; `filmstrip.mjs` renders key routes from `.litespec/cast.yaml` and a frozen `today:` clock into `.agents/ui-preview/index.html`.

Use cases and flow steps the screen does not reach are reported against their own records; a check can point at a missing screen, an unknown field, an unresolved offered use case, an unknown permission, a broken generated contract, or an `svelte-check` error without proving that the handcrafted layout matches a generated mock.
