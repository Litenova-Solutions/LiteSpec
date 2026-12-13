<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.expense-list" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { createQuery } from "@tanstack/svelte-query";
  import ListPage, { type ListPageLabels, type ListRow } from "#lib/components/blocks/ListPage.svelte";
  import type { TemplateCommand, TemplateState } from "#lib/components/blocks/template-helpers.js";
  import { listExpensesQueryOptions, toListExpensesRows } from "#lib/modules/spending/index.ts";
  import { resolve } from "$app/paths";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";
  import { entryPointFormats, screens } from "#lib/app/screen-contracts.generated.ts";

  const contract = screens["screen/claimwick-app.expense-list"];
  const pageSize: number | null = contract.list.defaultLimit;

  const words = readerWords();
  const screen = $derived(words.current.screens["expense-list"]);

  let stateFilter = $state<string | null>(null);
  let pageIndex = $state(0);

  const expenses = createQuery(() => listExpensesQueryOptions({ state: stateFilter ?? undefined }));
  const listed = $derived(toListExpensesRows(expenses.data?.expenses ?? []));
  const rows = $derived<ListRow[]>(
    listed.map((row) => ({
      expenseId: row.expenseId,
      description: row.description,
      submittedAt: row.submittedAt,
      amount: row.amount,
      state: row.state.label,
      hasReceipt: row.hasReceipt,
    })),
  );
  const pageRows = $derived(
    pageSize === null ? rows : rows.slice(pageIndex * pageSize, (pageIndex + 1) * pageSize),
  );

  const shown = $derived<TemplateState>(
    expenses.isPending
      ? "loading"
      : expenses.isError
        ? "error"
        : rows.length === 0
          ? stateFilter === null
            ? "first-use"
            : "no-results"
          : "ready",
  );

  const labels = $derived<ListPageLabels>({
    title: screen.title,
    description: words.current.expenses.listCaption,
    columns: screen.columns,
    filters: { state: screen.filters.state.label },
    choices: {
      state: screen.filters.state.options,
      hasReceipt: { true: screen.cells.receipt.present, false: screen.cells.receipt.missing },
    },
    tones: { state: Object.fromEntries(listed.map((row) => [row.state.label, row.state.tone])) },
    all: screen.filters.state.all,
    count: (total) => `${total} ${total === 1 ? screen.count.one : screen.count.other}`,
    zone: (zone) => `${screen.zone} ${zone}`,
    states: screen.states,
  });

  const commands: TemplateCommand[] = [
    {
      id: "use-case/spending.submit-expense",
      label: screen.primary,
      href: resolve("/expenses/new"),
      primary: true,
    },
  ];

  function onFilter(name: string, value: string | null): void {
    if (name !== "state") return;
    stateFilter = value;
    pageIndex = 0;
  }
</script>

<svelte:head>
  <title>{screen.title}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<ListPage
  {contract}
  entryFormats={entryPointFormats}
  {labels}
  rows={pageRows}
  total={rows.length}
  {pageIndex}
  appliedFilters={{ state: stateFilter }}
  state={shown}
  {commands}
  {onFilter}
  onPage={(next) => (pageIndex = next)}
  rowHref={(row) => (typeof row.expenseId === "string" ? resolve("/expenses/[expenseId]", { expenseId: row.expenseId }) : null)}
/>
