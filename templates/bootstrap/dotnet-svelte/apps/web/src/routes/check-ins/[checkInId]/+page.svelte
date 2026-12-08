<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/__SCOPE__-app.check-in-record" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { createQuery } from "@tanstack/svelte-query";
  import PageFrame, { type PageFrameState } from "#lib/components/blocks/PageFrame.svelte";
  import StatusBadge from "#lib/components/blocks/StatusBadge.svelte";
  import {
    readCheckInQueryOptions,
    toReadCheckInRecord,
  } from "#lib/modules/health/index.ts";
  import { SignInRequiredError } from "#lib/modules/health/sign-in-required.ts";
  import { screens } from "#lib/app/screen-contracts.generated.ts";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";
  import type { PageProps } from "./$types";

  const words = readerWords();
  const screen = $derived(words.current.screens["check-in-record"]);
  const common = $derived(words.current.common);
  const contract = screens["screen/__SCOPE__-app.check-in-record"];
  const listHref = $derived(
    contract.leadsTo["screen/__SCOPE__-app.check-in-list"]?.() ?? "/check-ins",
  );

  let { data }: PageProps = $props();

  const healthCheck = createQuery(() => readCheckInQueryOptions({ checkInId: data.checkInId }));
  const record = $derived(healthCheck.data == null ? null : toReadCheckInRecord(healthCheck.data));
  const error = $derived(healthCheck.error);
  const state = $derived<PageFrameState>(
    healthCheck.isPending
      ? "loading"
      : error instanceof SignInRequiredError
        ? "signedOut"
        : healthCheck.isError
          ? "error"
          : record == null
            ? "empty"
            : "ready",
  );
</script>

<svelte:head>
  <title>{record === null ? screen.missingTitle : `${screen.title} ${record.checkInId}`}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<PageFrame
  title={record === null ? screen.missingTitle : `${screen.title} ${record.checkInId}`}
  {state}
  backHref={listHref}
  backLabel={screen.backToList}
  emptyTitle={screen.missingTitle}
  emptyDescription={screen.missing}
  errorTitle={screen.errorTitle}
  errorMessage={error instanceof Error ? error.message : null}
  onRetry={() => void healthCheck.refetch()}
  retryLabel={common.retry}
  guardTitle={screen.signedOutTitle}
  guardDescription={screen.signedOutDescription}
  guardActionHref="/"
  guardActionLabel={common.backHome}
>
  {#if record != null}
    <h2 class="sr-only">{screen.sections.title}</h2>
    <dl class="grid gap-3">
      <div class="grid gap-1">
        <dt class="text-sm text-muted-foreground">{screen.sections.recordedAt}</dt>
        <dd class="text-sm">{record.recordedAt}</dd>
      </div>
      <div class="grid gap-1">
        <dt class="text-sm text-muted-foreground">{screen.sections.note}</dt>
        <dd class="text-sm">{record.note}</dd>
      </div>
      <div class="grid gap-1">
        <dt class="text-sm text-muted-foreground">{screen.sections.state}</dt>
        <dd><StatusBadge label={record.state.label} tone={record.state.tone} /></dd>
      </div>
    </dl>
  {/if}
</PageFrame>
