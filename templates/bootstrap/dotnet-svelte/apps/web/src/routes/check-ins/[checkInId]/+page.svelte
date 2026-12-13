<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/__SCOPE__-app.check-in-record" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { createQuery } from "@tanstack/svelte-query";
  import DetailPage, { type DetailPageLabels, type DetailRecord } from "#lib/components/blocks/DetailPage.svelte";
  import type { TemplateState } from "#lib/components/blocks/template-helpers.js";
  import {
    readCheckInQueryOptions,
    SignInRequiredError,
    toReadCheckInRecord,
  } from "#lib/modules/health/index.ts";
  import { entryPointFormats, screens } from "#lib/app/screen-contracts.generated.ts";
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
  const record = $derived<DetailRecord | null>(
    healthCheck.data == null ? null : toReadCheckInRecord(healthCheck.data),
  );
  const state = $derived<TemplateState>(
    healthCheck.isPending
      ? "loading"
      : healthCheck.error instanceof SignInRequiredError
        ? "forbidden"
        : healthCheck.isError
          ? "error"
          : record == null
            ? "not-found"
            : "ready",
  );
  const labels = $derived<DetailPageLabels>({
    ...screen,
    retry: common.retry,
    choices: { state: common.checkInStates },
    tones: { state: { recorded: "info" } },
  });
</script>

<svelte:head>
  <title>{record === null ? screen.states["not-found"].title : `${screen.title} ${record.checkInId}`}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<DetailPage
  contract={contract}
  entryFormats={entryPointFormats}
  {labels}
  {record}
  {state}
  backHref={listHref}
/>
