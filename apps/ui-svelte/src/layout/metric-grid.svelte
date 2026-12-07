<script lang="ts">
  // The metric grid of the LiteSpec shared UI package: one row of summary
  // tiles with tabular numerals, two across beside a narrow screen and three
  // or four across on a wide screen. Three tiles share one row on a wide
  // screen so no row holds a single trailing tile. A money value draws
  // through Money, a plain value through Figure, both in the reader's locale.
  // The delta pill stays inline so this file never depends on a sibling wave
  // file; its shape matches the shared delta contract exactly.
  import { ChevronRight } from "@lucide/svelte";
  import type { AreaRef, CardSource, Label, MoneyValue } from "../types";
  import Figure from "../values/figure.svelte";
  import Money from "../values/money.svelte";

  type DeltaTone = "neutral" | "positive" | "caution" | "destructive";

  type Item = {
    key: string;
    label: Label;
    value: Label | MoneyValue;
    basis?: Label | undefined;
    area?: AreaRef | undefined;
    delta?:
      | { value: Label; label?: Label | undefined; tone?: DeltaTone | undefined }
      | undefined;
    source?: CardSource | undefined;
  };

  type Props = {
    items: Item[];
    columns?: 2 | 3 | 4 | undefined;
  };

  let { items, columns }: Props = $props();

  // An explicit column count wins; otherwise container queries prevent
  // cramping in narrow columns while keeping balanced wide rows.
  const resolved = $derived(columns ?? (items.length === 2 ? 2 : items.length === 3 ? 3 : 4));
  const gridClass = $derived(
    resolved === 2
      ? "grid gap-4 grid-cols-1 @[420px]:grid-cols-2"
      : resolved === 3
        ? "grid gap-4 grid-cols-1 @[420px]:grid-cols-2 @[640px]:grid-cols-3"
        : "grid gap-4 grid-cols-1 @[420px]:grid-cols-2 @[760px]:grid-cols-4",
  );

  function deltaClass(tone: DeltaTone | undefined): string {
    const base =
      "inline-flex items-center gap-1 rounded-md border px-1.5 py-0.5 text-xs font-medium tabular-nums";
    if (tone === "positive") {
      return `${base} border-green-700/30 bg-green-100 text-green-900 dark:border-green-400/30 dark:bg-green-950 dark:text-green-100`;
    }
    if (tone === "caution") {
      return `${base} border-amber-600/30 bg-amber-100 text-amber-900 dark:border-amber-400/30 dark:bg-amber-950 dark:text-amber-100`;
    }
    if (tone === "destructive") {
      return `${base} border-destructive/30 bg-destructive/10 text-destructive`;
    }
    return `${base} border-border bg-muted text-muted-foreground`;
  }
</script>

<div class="@container">
<div class={gridClass}>
  {#each items as item (item.key)}
    <section
      data-surface="card"
      data-area={item.area?.key}
      data-area-slot={item.area ? String(item.area.slot) : undefined}
      aria-label={item.label}
      class="ui-card flex flex-col overflow-hidden rounded-lg border border-border bg-card text-card-foreground"
    >
      <div class="flex min-w-0 flex-1 flex-col gap-1.5 p-5">
        <div class="flex items-center gap-2">
          {#if item.area !== undefined}
            <span aria-hidden="true" class="ui-area-indicator h-2.5 w-2.5 shrink-0 rounded-full"></span>
          {/if}
          <p class="truncate text-sm text-muted-foreground">{item.label}</p>
        </div>
        <p class="text-xl font-medium tabular-nums @[220px]:text-2xl">
          {#if typeof item.value === "string"}
            <Figure value={item.value} />
          {:else}
            <Money amount={item.value.amount} currency={item.value.currency} />
          {/if}
        </p>
        {#if item.basis !== undefined && item.basis !== ""}
          <p class="text-sm text-muted-foreground">{item.basis}</p>
        {/if}
        {#if item.delta !== undefined}
          {@const delta = item.delta}
          <p class="mt-1">
            <span class={deltaClass(delta.tone)}>
              <span>{delta.value}</span>
              {#if delta.label !== undefined && delta.label !== ""}
                <span class="font-normal opacity-80">{delta.label}</span>
              {/if}
            </span>
          </p>
        {/if}
      </div>
      {#if item.source !== undefined}
        {@const source = item.source}
        <div
          class="ui-card-foot flex min-h-10 items-center justify-between gap-3 px-5 py-2 text-xs text-muted-foreground"
        >
          <span class="min-w-0 truncate">{source.label}</span>
          {#if source.href !== undefined && source.linkLabel !== undefined}
            <a
              href={source.href}
              class="inline-flex shrink-0 items-center gap-1 font-medium outline-none focus-visible:ring-2 focus-visible:ring-ring"
            >
              {source.linkLabel}
              <ChevronRight size={14} aria-hidden="true" />
            </a>
          {/if}
        </div>
      {/if}
    </section>
  {/each}
</div>
</div>
