<script lang="ts">
  // The metric grid of the LiteSpec shared UI package: one row of summary
  // tiles with tabular numerals, two across beside a narrow screen and four
  // across on a wide screen. The route chooses two or four tiles, so no
  // row holds a single trailing tile.
  import type { Label } from "../types";

  type Item = {
    key: string;
    label: Label;
    value: Label;
    basis?: Label | undefined;
  };

  type Props = {
    items: Item[];
  };

  let { items }: Props = $props();
</script>

<div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
  {#each items as item (item.key)}
    <section aria-label={item.label} class="rounded-md border border-border bg-card p-5">
      <p class="text-sm text-muted-foreground">{item.label}</p>
      <p class="text-2xl font-medium tabular-nums">{item.value}</p>
      {#if item.basis !== undefined}
        <p class="text-sm text-muted-foreground">{item.basis}</p>
      {/if}
    </section>
  {/each}
</div>
