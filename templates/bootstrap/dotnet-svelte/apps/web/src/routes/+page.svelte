<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/__SCOPE__-app.home" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import HomePage from "#lib/components/blocks/HomePage.svelte";
  import { entryPointFormats } from "#lib/app/screen-contracts.generated.ts";
  import { homeScreen } from "#lib/screens/home/state.svelte.ts";

  const screen = homeScreen();
</script>

<svelte:head>
  <meta name="robots" content="noindex" />
</svelte:head>

<HomePage contract={screen.contract} entryFormats={entryPointFormats} labels={screen.labels} commands={screen.commands} />
