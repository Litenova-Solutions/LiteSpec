<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/__SCOPE__-app.check-in-list" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { createQuery } from "@tanstack/svelte-query";
  import ListPage, { type ListPageLabels, type ListRow } from "#lib/components/blocks/ListPage.svelte";
  import type { TemplateState } from "#lib/components/blocks/template-helpers.js";
  import {
    listCheckInsQueryOptions,
    SignInRequiredError,
    toListCheckInsRows,
  } from "#lib/modules/health/index.ts";
  import { entryPointFormats, screens } from "#lib/app/screen-contracts.generated.ts";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";

  const words = readerWords();
  const screen = $derived(words.current.screens["check-in-list"]);
  const common = $derived(words.current.common);
  const contract = screens["screen/__SCOPE__-app.check-in-list"];

  const healthChecks = createQuery(() => listCheckInsQueryOptions());
  const stateLabels = $derived<Readonly<Record<string, string>>>(common.checkInStates);

  // The list draws a state as text, so each row carries the state's words.
  const rows = $derived<ListRow[]>(
    toListCheckInsRows(healthChecks.data?.checkIns ?? []).map((row) => ({
      ...row,
      state: stateLabels[row.state] ?? row.state,
    })),
  );
  const state = $derived<TemplateState>(
    healthChecks.isPending
      ? "loading"
      : healthChecks.error instanceof SignInRequiredError
        ? "forbidden"
        : healthChecks.isError
          ? "error"
          : rows.length === 0
            ? "first-use"
            : "ready",
  );
  const labels = $derived<ListPageLabels>({
    ...screen,
    count: (count: number) => `${count} ${count === 1 ? screen.result : screen.results}`,
    zone: (zone: string) => `${screen.zone} ${zone}`,
  });

  function rowHref(row: ListRow): string {
    const checkInId = String(row.checkInId);
    return (
      contract.leadsTo["screen/__SCOPE__-app.check-in-record"]?.({ checkInId }) ??
      `/check-ins/${checkInId}`
    );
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
  {rows}
  total={rows.length}
  {state}
  {rowHref}
/>
