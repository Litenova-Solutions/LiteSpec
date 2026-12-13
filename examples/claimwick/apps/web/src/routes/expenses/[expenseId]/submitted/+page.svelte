<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.expense-submitted" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { createQuery } from "@tanstack/svelte-query";
  import OutcomePage, { type OutcomeFact } from "#lib/components/blocks/OutcomePage.svelte";
  import type { TemplateCommand } from "#lib/components/blocks/template-helpers.js";
  import { listExpensesQueryOptions, toListExpensesRecord } from "#lib/modules/spending/index.ts";
  import { resolve } from "$app/paths";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";
  import type { PageProps } from "./$types";

  const words = readerWords();
  const screen = $derived(words.current.screens["expense-submitted"]);

  let { params }: PageProps = $props();

  const expense = createQuery(() => listExpensesQueryOptions({ expenseId: params.expenseId }));
  const record = $derived(expense.data == null ? null : toListExpensesRecord(expense.data));

  const frameState = $derived(
    expense.isPending ? "loading" : expense.isError ? "error" : record == null ? "not-found" : "ready",
  );

  const facts = $derived<OutcomeFact[]>(
    record == null
      ? []
      : [
          { label: screen.sections.expense.description, value: record.description },
          { label: screen.sections.expense.amount, value: `${record.amount.amount} ${record.amount.currency}` },
          { label: screen.sections.expense.state, value: record.state.label },
        ],
  );

  const backToList: TemplateCommand = {
    id: "screen/claimwick-app.expense-list",
    label: screen.backToList,
    href: resolve("/expenses"),
  };

  const commands = $derived<TemplateCommand[]>(
    frameState === "error"
      ? [
          {
            id: "screen/claimwick-app.expense-submitted",
            label: screen.retry,
            onclick: () => void expense.refetch(),
            primary: true,
          },
          { ...backToList, primary: false },
        ]
      : frameState === "not-found"
        ? [{ ...backToList, primary: true }]
        : [
            {
              id: "screen/claimwick-app.expense-record",
              label: screen.viewExpense,
              href: resolve("/expenses/[expenseId]", { expenseId: params.expenseId }),
            },
            { ...backToList, primary: true },
          ],
  );
</script>

<svelte:head>
  <title>{screen.documentTitle}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<OutcomePage tone="success" labels={screen} {facts} {commands} state={frameState} />
