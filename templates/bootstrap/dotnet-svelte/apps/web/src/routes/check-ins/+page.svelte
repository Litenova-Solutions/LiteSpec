<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/__SCOPE__-app.check-in-list" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { createQuery } from "@tanstack/svelte-query";
  import PageFrame, { type PageFrameState } from "#lib/components/blocks/PageFrame.svelte";
  import DataTable from "#lib/components/blocks/DataTable.svelte";
  import StatusBadge from "#lib/components/blocks/StatusBadge.svelte";
  import {
    listCheckInsQueryOptions,
    toListCheckInsRows,
  } from "#lib/modules/health/index.ts";
  import type { ListCheckInsRow } from "#lib/modules/health/index.ts";
  import { SignInRequiredError } from "#lib/modules/health/sign-in-required.ts";
  import { screens } from "#lib/app/screen-contracts.generated.ts";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";

  const words = readerWords();
  const screen = $derived(words.current.screens["check-in-list"]);
  const common = $derived(words.current.common);
  const contract = screens["screen/__SCOPE__-app.check-in-list"];

  const healthChecks = createQuery(() => listCheckInsQueryOptions());
  const rows = $derived(toListCheckInsRows(healthChecks.data?.checkIns ?? []));
  const error = $derived(healthChecks.error);
  const state = $derived<PageFrameState>(
    healthChecks.isPending
      ? "loading"
      : error instanceof SignInRequiredError
        ? "signedOut"
        : healthChecks.isError
          ? "error"
          : rows.length === 0
            ? "empty"
            : "ready",
  );

  function rowHref(row: ListCheckInsRow): string {
    return (
      contract.leadsTo["screen/__SCOPE__-app.check-in-record"]?.({ checkInId: row.checkInId }) ??
      `/check-ins/${row.checkInId}`
    );
  }
</script>

{#snippet stateCell(row: ListCheckInsRow)}
  <StatusBadge label={row.state.label} tone={row.state.tone} />
{/snippet}

<svelte:head>
  <title>{screen.title}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<PageFrame
  title={screen.title}
  description={screen.description}
  {state}
  emptyTitle={screen.emptyTitle}
  emptyDescription={screen.empty}
  errorTitle={screen.errorTitle}
  errorMessage={error instanceof Error ? error.message : null}
  onRetry={() => void healthChecks.refetch()}
  retryLabel={common.retry}
  guardTitle={screen.signedOutTitle}
  guardDescription={screen.signedOutDescription}
>
  <DataTable
    {rows}
    columns={[
      { id: "recordedAt", header: screen.columns.recordedAt, accessor: (row) => row.recordedAt },
      { id: "note", header: screen.columns.note, accessor: (row) => row.note },
      { id: "state", header: screen.columns.state, cell: stateCell },
    ]}
    getRowId={(row) => row.checkInId}
    {rowHref}
  />
</PageFrame>
