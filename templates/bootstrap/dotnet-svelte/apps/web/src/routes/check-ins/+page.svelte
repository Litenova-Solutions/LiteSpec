<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/__SCOPE__-app.check-in-list" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import ListPage from "#lib/components/blocks/ListPage.svelte";
  import { entryPointFormats } from "#lib/app/screen-contracts.generated.ts";
  import { checkInListScreen } from "#lib/screens/check-in-list/state.svelte.ts";

  const screen = checkInListScreen();
</script>

<svelte:head>
  <meta name="robots" content="noindex" />
</svelte:head>

<ListPage
  contract={screen.contract}
  entryFormats={entryPointFormats}
  labels={screen.labels}
  rows={screen.rows}
  total={screen.rows.length}
  state={screen.pageState}
  rowHref={screen.rowHref}
/>
