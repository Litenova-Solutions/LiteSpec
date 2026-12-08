<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/__SCOPE__-app.home" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import PageFrame from "#lib/components/blocks/PageFrame.svelte";
  import { Button } from "#lib/components/ui/button/index.js";
  import { screens } from "#lib/app/screen-contracts.generated.ts";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";

  const words = readerWords();
  const screen = $derived(words.current.screens.home);
  const contract = screens["screen/__SCOPE__-app.home"];
  const listHref = $derived(
    contract.leadsTo["screen/__SCOPE__-app.check-in-list"]?.() ?? "/check-ins",
  );
</script>

<svelte:head>
  <title>{screen.title}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<PageFrame title={screen.title} description={screen.description} state="ready">
  {#snippet actions()}
    <Button href={listHref}>{screen.openCheckIns}</Button>
  {/snippet}
  <p class="text-sm text-muted-foreground">{screen.description}</p>
</PageFrame>
