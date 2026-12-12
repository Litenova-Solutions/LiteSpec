<script lang="ts" module>
  import type { StatusTone } from './StatusBadge.svelte';

  export type BreakdownListHeadingLevel = 2 | 3 | 4;

  export interface BreakdownListItem {
    id: string;
    label: string;
    amountText: string;
    sharePercent: number;
    priorText?: string | undefined;
    delta?: { text: string; tone: StatusTone } | undefined;
    href?: string | undefined;
    colorVar?: string | undefined;
  }
</script>

<script lang="ts">
  import ArrowUpRight from '@lucide/svelte/icons/arrow-up-right';
  import Inbox from '@lucide/svelte/icons/inbox';
  import RefreshCw from '@lucide/svelte/icons/refresh-cw';
  import TriangleAlert from '@lucide/svelte/icons/triangle-alert';
  import * as Button from '#lib/components/ui/button/index.js';
  import * as Card from '#lib/components/ui/card/index.js';
  import * as Empty from '#lib/components/ui/empty/index.js';
  import { Skeleton } from '#lib/components/ui/skeleton/index.js';
  import StatusBadge from './StatusBadge.svelte';
  import { cn } from '#lib/utils.js';
  import { breakdownBarWidth, hasErrorText, shareBarLabel, shareText } from './chart-helpers.js';

  let {
    title = undefined,
    subtitle = undefined,
    headingLevel = 3,
    items,
    emptyText = 'No data yet',
    loading = false,
    loadingLabel = 'Loading breakdown',
    error = null,
    onRetry = undefined,
    retryLabel = 'Retry',
    priorLabel = 'Prior',
    ofTotalLabel = 'of total',
    class: className = '',
  }: {
    title?: string | undefined;
    subtitle?: string | undefined;
    headingLevel?: BreakdownListHeadingLevel | undefined;
    items: readonly BreakdownListItem[];
    emptyText?: string | undefined;
    loading?: boolean | undefined;
    loadingLabel?: string | undefined;
    error?: string | null | undefined;
    onRetry?: (() => void) | undefined;
    retryLabel?: string | undefined;
    priorLabel?: string | undefined;
    ofTotalLabel?: string | undefined;
    class?: string | undefined;
  } = $props();

  const paletteSize = 5;

  function itemColor(index: number, colorVar?: string): string {
    if (colorVar !== undefined) return colorVar;
    return `var(--chart-${(index % paletteSize) + 1})`;
  }

  const headingTag = $derived<'h2' | 'h3' | 'h4'>(
    headingLevel === 2 ? 'h2' : headingLevel === 4 ? 'h4' : 'h3',
  );
  const isEmpty = $derived(items.length === 0);
  const hasError = $derived(hasErrorText(error));
</script>

{#snippet shareBar(item: BreakdownListItem, index: number)}
  <!-- The track is the whole. The bar's width is the printed share, so partial lists read true. -->
  <div
    class="mt-2 h-1.5 w-full rounded-full bg-muted"
    role="img"
    aria-label={shareBarLabel(item.sharePercent, ofTotalLabel)}
  >
    <div
      class="h-full rounded-full transition-[width] duration-300 motion-reduce:transition-none"
      style={`width: ${breakdownBarWidth(item.sharePercent)}%; background-color: ${itemColor(index, item.colorVar)}`}
    ></div>
  </div>
{/snippet}

{#snippet rowContent(item: BreakdownListItem, index: number)}
  <div class="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1">
    <div class="flex min-w-0 flex-1 items-center gap-1">
      <p class="text-foreground min-w-0 text-sm font-medium break-words" title={item.label}>
        {item.label}
      </p>
      {#if item.href !== undefined}
        <ArrowUpRight
          class="text-muted-foreground size-3.5 shrink-0 opacity-60 transition-opacity group-hover:opacity-100 group-focus-within:opacity-100"
          aria-hidden="true"
        />
      {/if}
    </div>
    <p class="ms-auto flex min-w-0 items-baseline gap-2">
      <span class="text-sm font-medium tabular-nums wrap-anywhere [overflow-wrap:anywhere]">{item.amountText}</span>
      <span class="text-muted-foreground text-xs tabular-nums @md:text-sm">
        {shareText(item.sharePercent)}
      </span>
    </p>
  </div>
  {#if item.priorText !== undefined || item.delta !== undefined}
    <div class="mt-1 flex flex-wrap items-center justify-between gap-x-3 gap-y-1 text-xs">
      {#if item.priorText !== undefined}
        <span class="text-muted-foreground min-w-0 tabular-nums break-words">
          {priorLabel} {item.priorText}
        </span>
      {/if}
      {#if item.delta !== undefined}
        <StatusBadge label={item.delta.text} tone={item.delta.tone} class="ms-auto" />
      {/if}
    </div>
  {/if}
  {@render shareBar(item, index)}
{/snippet}

{#snippet bodyContent()}
  {#if title !== undefined || subtitle !== undefined}
    <div class="mb-3 space-y-0.5">
      {#if title !== undefined}
        <svelte:element this={headingTag} class="text-sm font-semibold">{title}</svelte:element>
      {/if}
      {#if subtitle !== undefined}
        <p class="text-muted-foreground text-xs">{subtitle}</p>
      {/if}
    </div>
  {/if}

  {#if loading}
    <div aria-busy="true">
      <span class="sr-only">{loadingLabel}</span>
      <div class="space-y-3" aria-hidden="true">
        <Skeleton class="h-4 w-full" />
        <Skeleton class="h-4 w-5/6" />
        <Skeleton class="h-4 w-2/3" />
      </div>
    </div>
  {:else if hasError}
    <div class="flex flex-wrap items-center gap-2 py-2 text-sm" role="alert">
      <TriangleAlert class="size-4 shrink-0 text-destructive" aria-hidden="true" />
      <p class="min-w-0 flex-1 break-words">{error}</p>
      {#if onRetry !== undefined}
        <Button.Root variant="outline" size="sm" onclick={onRetry}>
          <RefreshCw class="size-4" aria-hidden="true" />
          <span>{retryLabel}</span>
        </Button.Root>
      {/if}
    </div>
  {:else if isEmpty}
    <Empty.Root>
      <Empty.Header>
        <Empty.Media variant="icon">
          <Inbox class="size-4" aria-hidden="true" />
        </Empty.Media>
        <Empty.Title>{emptyText}</Empty.Title>
      </Empty.Header>
    </Empty.Root>
  {:else}
    <ul class="divide-y divide-border">
      {#each items as item, index (item.id)}
        <li>
          {#if item.href !== undefined}
            <a
              href={item.href}
              class="group -mx-2 block rounded-md px-2 py-3 transition-colors hover:bg-muted/50 focus-visible:ring-ring focus-visible:ring-2 focus-visible:outline-none"
            >
              {@render rowContent(item, index)}
            </a>
          {:else}
            <div class="-mx-2 px-2 py-3">
              {@render rowContent(item, index)}
            </div>
          {/if}
        </li>
      {/each}
    </ul>
  {/if}
{/snippet}

<div class={cn('@container min-w-0', className)}>
  <Card.Root>
    <Card.Content>
      {@render bodyContent()}
    </Card.Content>
  </Card.Root>
</div>
