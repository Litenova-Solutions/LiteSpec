<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/__SCOPE__-app.check-in-record" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import DetailPage from "#lib/components/blocks/DetailPage.svelte";
  import { entryPointFormats } from "#lib/app/screen-contracts.generated.ts";
  import { checkInRecordScreen } from "#lib/screens/check-in-record/state.svelte.ts";
  import type { PageProps } from "./$types";

  let { data }: PageProps = $props();

  const screen = checkInRecordScreen(() => data.checkInId);
</script>

<svelte:head>
  <meta name="robots" content="noindex" />
</svelte:head>

<DetailPage
  contract={screen.contract}
  entryFormats={entryPointFormats}
  labels={screen.labels}
  record={screen.record}
  state={screen.pageState}
  backHref={screen.backHref}
/>
