# The Claimwick Screen

The expenses screen shows an employee their own expenses at the address `/expenses`. It is one of the three screens of Claimwick's web app, beside the expense record at `/expenses/{expenseId}` and the new-expense form at `/expenses/new`. This page traces that screen from its route file, through the generated API client it reads, the shared UI package it composes, and the page type regions its record fills, with the file of each step and the check the model runs over it.

## The Route

The screen lives at `apps/web/src/routes/expenses/+page.svelte`. Each route folder names an address rather than a use case, and two more folders sit beside it, `expenses/new/+page.svelte` and `expenses/[expenseId]/+page.svelte`, one per remaining screen.

The module script carries the screen's mark, which names the record the route implements:

```svelte
<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.expense-list" } as const satisfies LiteSpecMark;
</script>
```

The screen record is `.litespec/behavior/entry-points/claimwick-app/screens/claimwick-app.expense-list/claimwick-app.expense-list.yaml`, with the address `/expenses`. The record names its page type, `ListPage`, in `pageType`, fills that page type's regions in `slots`, and states its job in `job`.

The `query` slot names the list query that returns the rows, the `primary` slot names the submit command behind the main action, `columns` names the output fields the table shows with each field's display shape, `rowOpens` names the record screen each row opens, and `empty` states what the list says when it holds nothing. Every use case a slot names also appears in `offers`, and the screen carries no `why`, because `ListPage` is a standard page type. The record also fulfills the six interface quality requirements in `fulfills`, so each requirement about the interface traces to the screen that shows it.

The route file holds no reusable logic. It imports the client and the shared page type, and it renders the rows it gets back.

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

The route calls `listExpenses` in its script and passes the result to the table through the `ListPage` page type. The example route has no separate load file, so it does not prefetch the list before rendering.

Compare it with the frontend rendering rules and you see the gap: the rules ask for a load that the example does not yet write.

## The Shared UI Package

The screen is composed from `@litespec/ui-svelte`, the LiteSpec-owned package holding the page types and primitives. The route imports `ListPage` and `DataTable` from that package, composing the page type the record names. The [Svelte UI package](../packs/svelte/ui-package.md) page states the component contract each page type follows. Claimwick's own package at `packages/ui` holds only the brand tokens file and `DESIGN.md`.

The shared package records its vendored registry output in `apps/ui-svelte/ui-source-lock.yaml`, which a LiteSpec maintainer reads when updating the vendored source. No consumer keeps a lock. The page type the record names decides the component the route composes: the expense list record names `ListPage`, so the route composes `ListPage` and fills only that page type's regions.

## The Browser Proof

The browser test `apps/web/tests/expenses/list-expenses.spec.ts` proves the scenario the list use case declares. Its `proves` call names `scenario/list-expenses.listing-own-expenses-succeeds`. The test opens `/expenses`, checks the table named "Your expenses, newest first", and waits for the text "The expenses are listed." The route suite in `apps/web/tests/routes/every-route.spec.ts` is the frontend's route check, and the project file names that folder as `routeSuite`.

## The Screen Regions

The screen's layout comes from the page type its record names, not from choices made in a file. Each page type defines a closed set of regions, and the record fills them in `slots`: the key set is closed per page type, every required region has a value, and the model check resolves each named use case, field, and screen. The expense list fills the `ListPage` regions `query`, `primary`, `filters`, `columns`, `rowOpens`, and `empty`, and both use cases the slots name appear in `offers`.

A screen on a non-standard page type states in `why` why no standard page type fits, in one or two sentences. The field is required there and forbidden on the five standard page types. The library reading room seat booking shows the shape: no standard page type puts a drawing first with the basket beside it, so the record carries `custom` with its `width` and its two regions beside the reason:

```yaml
pageType: custom
why: Booking a reading room seat needs the seat map as the main region with the basket beside it, and no standard page type puts a drawing first.
custom:
  width: wide
  regions:
    - name: seatMap
      holds: drawing
      component: SeatMap
    - name: basket
      holds: outputFields
      from: use-case/reading-room.read-basket
      fields: [selectedSeats, total]
```

A custom region names its source with `from`, while a standard region reads its fields from the region's query or command. The booking layout above lives on its own record, because no other screen shares it; a custom layout that several screens share is declared once in the project file under `ui.pageTypes.custom` instead.

## What the Model Checks

`litespec model check --root examples/claimwick` runs the controlled UI pass over the package, its design contract, and the one frontend, `web`, which declares `platform: svelte`. Three lines from the run show the shape of the result. [The Model and Its Checks](model-and-checks.md#the-full-check) lists the covered findings:

```text
.litespec/behavior/modules/spending/aggregates/expenses/use-cases/submit-expense/submit-expense.yaml:1 [covered S] [use-case-unverified] Use case 'use-case/spending.submit-expense' has scenarios with no passing proof.
.litespec/behavior/modules/spending/aggregates/expenses/use-cases/export-expenses/export-expenses.yaml:1 [covered S] [use-case-endpoint-missing] Use case 'use-case/spending.export-expenses' is reached through 'entry-point/claimwick-app', but no endpoint carries its mark.
.litespec/intent/flows/submit-and-reimburse/submit-and-reimburse.yaml:1 [covered G] [step-screen-missing] Flow step 'step/submit-and-reimburse.submit-expense' is served by a browser or device use case but by no screen.
```

Nothing in the check points at the screen itself. The use cases and flow steps the screen does not reach are reported as covered by waivers, as [The Model and Its Checks](model-and-checks.md) shows.
