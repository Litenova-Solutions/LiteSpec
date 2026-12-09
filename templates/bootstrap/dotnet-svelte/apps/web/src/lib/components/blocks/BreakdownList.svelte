<script lang="ts" module>
  import type { StatusTone } from './StatusBadge.svelte';

  export type BreakdownListVariant = 'bars' | 'stacked' | 'variance';
  export type BreakdownListHeadingLevel = 2 | 3 | 4;
  export type BreakdownListSurface = 'card' | 'hairline';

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

  let {
    title = undefined,
    subtitle = undefined,
    headingLevel = 3,
    variant = 'bars',
    surface = 'card',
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
    variant?: BreakdownListVariant | undefined;
    surface?: BreakdownListSurface | undefined;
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

  function safeSharePercent(value: number): number {
    if (!Number.isFinite(value)) return 0;
    return Math.min(100, Math.max(0, value));
  }

  function shareText(value: number): string {
    return `${safeSharePercent(value).toFixed(1)}%`;
  }

  const totalShare = $derived(
    items.reduce((sum, item) => sum + safeSharePercent(item.sharePercent), 0),
  );

  function normalizedWidth(value: number): number {
    if (totalShare === 0) return 0;
    return (safeSharePercent(value) / totalShare) * 100;
  }

  const headingTag = $derived<'h2' | 'h3' | 'h4'>(
    headingLevel === 2 ? 'h2' : headingLevel === 4 ? 'h4' : 'h3',
  );
  const isEmpty = $derived(items.length === 0);
  const hasError = $derived(error != null && error !== '');
</script>

{#snippet barTrack(item: BreakdownListItem, index: number)}
  <div class="mt-2 h-1.5 w-full rounded-full bg-muted" aria-hidden="true">
    <div
      class="h-full rounded-full transition-[width] duration-300 motion-reduce:transition-none"
      style={`width: ${normalizedWidth(item.sharePercent).toFixed(1)}%; background-color: ${itemColor(index, item.colorVar)}`}
    ></div>
  </div>
{/snippet}

{#snippet barsContent(item: BreakdownListItem, index: number)}
  <div class="flex flex-col gap-0.5 @md:flex-row @md:items-baseline @md:justify-between @md:gap-4">
    <div class="flex min-w-0 items-center gap-1 @md:flex-1">
      <p class="text-foreground min-w-0 flex-1 truncate text-sm font-medium" title={item.label}>
        {item.label}
      </p>
      {#if item.href !== undefined}
        <ArrowUpRight
          class="text-muted-foreground size-3.5 shrink-0 opacity-60 transition-opacity group-hover:opacity-100 group-focus-within:opacity-100"
          aria-hidden="true"
        />
      {/if}
    </div>
    <p class="ml-auto flex min-w-0 items-baseline gap-2">
      <span class="text-sm font-medium tabular-nums wrap-anywhere [overflow-wrap:anywhere]">{item.amountText}</span>
      <span class="text-muted-foreground text-xs tabular-nums @md:text-sm">
        {shareText(item.sharePercent)}
      </span>
    </p>
  </div>
  {@render barTrack(item, index)}
{/snippet}

{#snippet varianceContent(item: BreakdownListItem, index: number)}
  <div class="flex flex-wrap items-center justify-between gap-x-4 gap-y-1.5">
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
    {#if item.delta !== undefined}
      <StatusBadge label={item.delta.text} tone={item.delta.tone} />
    {/if}
  </div>
  <div class="mt-1.5 flex flex-wrap items-baseline gap-x-3 gap-y-0.5 text-sm">
    <span class="min-w-0 tabular-nums wrap-anywhere [overflow-wrap:anywhere]">{item.amountText}</span>
    {#if item.priorText !== undefined}
      <span class="text-muted-foreground min-w-0 tabular-nums break-words">
        {priorLabel} {item.priorText}
      </span>
    {/if}
    <span class="text-muted-foreground min-w-0 tabular-nums break-words">
      {shareText(item.sharePercent)} {ofTotalLabel}
    </span>
  </div>
  {@render barTrack(item, index)}
{/snippet}

{#snippet stackedLegendContent(item: BreakdownListItem, index: number)}
  <span
    class="mt-1 size-2.5 shrink-0 rounded-full"
    style={`background-color: ${itemColor(index, item.colorVar)}`}
    aria-hidden="true"
  ></span>
  <span class="min-w-0 flex-1">
    <span class="text-foreground block truncate text-sm font-medium" title={item.label}>
      {item.label}
    </span>
    <span class="text-muted-foreground block text-sm break-words">
      <span class="tabular-nums wrap-anywhere [overflow-wrap:anywhere]">{item.amountText}</span>
      <span class="ml-2 tabular-nums">{shareText(item.sharePercent)}</span>
    </span>
  </span>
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
  {:else if variant === 'stacked'}
    <div class="flex h-2.5 w-full overflow-hidden rounded-full bg-muted" aria-hidden="true">
      {#each items as item, index (item.id)}
        <div
          class="h-full shrink-0 transition-[width] duration-300 motion-reduce:transition-none"
          style={`width: ${normalizedWidth(item.sharePercent).toFixed(1)}%; background-color: ${itemColor(index, item.colorVar)}`}
        ></div>
      {/each}
    </div>
    <ul class="mt-4 grid gap-x-6 gap-y-3 @md:grid-cols-2">
      {#each items as item, index (item.id)}
        <li class="min-w-0">
          {#if item.href !== undefined}
            <a
              href={item.href}
              class="group -mx-2 flex items-start gap-2.5 rounded-md px-2 py-1 transition-colors hover:bg-muted/50 focus-visible:ring-ring focus-visible:ring-2 focus-visible:outline-none"
            >
              {@render stackedLegendContent(item, index)}
              <ArrowUpRight
                class="text-muted-foreground mt-1 size-3.5 shrink-0 opacity-60 transition-opacity group-hover:opacity-100"
                aria-hidden="true"
              />
            </a>
          {:else}
            <span class="flex items-start gap-2.5 -mx-2 px-2 py-1">
              {@render stackedLegendContent(item, index)}
            </span>
          {/if}
        </li>
      {/each}
    </ul>
  {:else}
    <ul class="divide-y divide-border">
      {#each items as item, index (item.id)}
        <li>
          {#if item.href !== undefined}
            <a
              href={item.href}
              class="group -mx-2 block rounded-md px-2 py-3 transition-colors hover:bg-muted/50 focus-visible:ring-ring focus-visible:ring-2 focus-visible:outline-none"
            >
              {#if variant === 'variance'}
                {@render varianceContent(item, index)}
              {:else}
                {@render barsContent(item, index)}
              {/if}
            </a>
          {:else}
            <div class="-mx-2 px-2 py-3">
              {#if variant === 'variance'}
                {@render varianceContent(item, index)}
              {:else}
                {@render barsContent(item, index)}
              {/if}
            </div>
          {/if}
        </li>
      {/each}
    </ul>
  {/if}
{/snippet}

<div class={cn('@container min-w-0', className)}>
  {#if surface === 'card'}
    <Card.Root class="gap-0 py-0">
      <div class="p-4">
        {@render bodyContent()}
      </div>
    </Card.Root>
  {:else}
    <div class="border-y border-border">
      <div class="px-2 py-4 @md:py-5">
        {@render bodyContent()}
      </div>
    </div>
  {/if}
</div>
