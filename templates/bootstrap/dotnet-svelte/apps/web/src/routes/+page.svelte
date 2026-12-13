<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/__SCOPE__-app.home" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import HomePage, { type HomePageLabels } from "#lib/components/blocks/HomePage.svelte";
  import type { TemplateCommand } from "#lib/components/blocks/template-helpers.js";
    import { entryPointFormats, screens } from "#lib/app/screen-contracts.generated.ts";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";

  const words = readerWords();
  const screen = $derived(words.current.screens.home);
  const contract = screens["screen/__SCOPE__-app.home"];
  const listHref = $derived(
    contract.leadsTo["screen/__SCOPE__-app.check-in-list"]?.() ?? "/check-ins",
  );
  const labels = $derived<HomePageLabels>({ ...screen, states: {} });
  const commands = $derived<TemplateCommand[]>([
    {
      id: "screen/__SCOPE__-app.check-in-list",
      label: screen.openCheckIns,
      href: listHref,
      primary: true,
    },
  ]);
</script>

<svelte:head>
  <title>{screen.title}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<HomePage {contract} entryFormats={entryPointFormats} {labels} {commands} />
