<script lang="ts" module>
  import type { StatusTone } from './StatusBadge.svelte';

  export type MetricComparisonTrend = 'up' | 'down' | 'flat';

  /**
   * A comparison with an earlier period. The figure is required, so a
   * comparison always shows the number it compares.
   */
  export interface MetricComparison {
    figure: string;
    label: string;
    trend: MetricComparisonTrend;
    tone?: StatusTone | undefined;
  }

  export interface MetricStripItem {
    id: string;
    label: string;
    value?: string | undefined;
    comparison?: MetricComparison | undefined;
    subtext?: string | undefined;
    badge?: { label: string; tone: StatusTone } | undefined;
    helpTitle?: string | undefined;
    helpBody?: string | undefined;
    href?: string | undefined;
  }
</script>

<script lang="ts">
  import CircleHelpIcon from '@lucide/svelte/icons/circle-question-mark';
  import Minus from '@lucide/svelte/icons/minus';
  import TrendingDown from '@lucide/svelte/icons/trending-down';
  import TrendingUp from '@lucide/svelte/icons/trending-up';
  import { cn } from '#lib/utils.js';
  import * as Button from '#lib/components/ui/button/index.js';
  import * as Popover from '#lib/components/ui/popover/index.js';
  import type { Snippet } from 'svelte';
  import StatusBadge from './StatusBadge.svelte';
  import { comparisonFigure, comparisonTone } from './chart-helpers.js';

  let {
    items,
    explainLabel = (label: string) => `Explain ${label}`,
    figure,
    class: className = '',
  }: {
    items: readonly MetricStripItem[];
    explainLabel?: ((label: string) => string) | undefined;
    // Drawn beside each metric's value, for example a Sparkline of its trend. Without it the strip draws no figure.
    figure?: Snippet<[MetricStripItem]> | undefined;
    class?: string | undefined;
  } = $props();

  const comparisonToneClass: Record<StatusTone, string> = {
    neutral: 'text-status-neutral-fg',
    positive: 'text-status-positive-fg',
    caution: 'text-status-caution-fg',
    destructive: 'text-status-destructive-fg',
    info: 'text-status-info-fg',
  };
</script>

{#snippet metricValue(item: MetricStripItem)}
  {#if item.value === undefined && item.badge !== undefined}
    {#if item.href !== undefined}
      <a
        href={item.href}
        class="mt-1 flex min-h-11 w-fit max-w-full items-center rounded-md @md:min-h-6 focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none"
      >
        <span class="sr-only">{item.label}: </span>
        <StatusBadge
          label={item.badge.label}
          tone={item.badge.tone}
          labelMode="wrap"
          class="max-w-full"
        />
      </a>
    {:else}
      <div class="mt-1 min-w-0">
        <StatusBadge
          label={item.badge.label}
          tone={item.badge.tone}
          labelMode="wrap"
          class="max-w-full"
        />
      </div>
    {/if}
  {:else if item.value !== undefined}
    {#if item.href !== undefined}
      <a
        href={item.href}
        class="mt-1 flex min-h-11 items-center text-xl font-semibold tracking-tight tabular-nums break-words underline-offset-4 @md:min-h-6 hover:underline focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none @md:text-2xl"
      >
        <span class="sr-only">{item.label}: </span>{item.value}
      </a>
    {:else}
      <p class="mt-1 text-xl font-semibold tracking-tight tabular-nums break-words @md:text-2xl">
        {item.value}
      </p>
    {/if}
  {/if}
  {#if item.comparison !== undefined}
    {@const comparison = item.comparison}
    {@const Trend =
      comparison.trend === 'up' ? TrendingUp : comparison.trend === 'down' ? TrendingDown : Minus}
    <p class={cn('mt-1 flex flex-wrap items-center gap-x-1.5 text-sm', comparisonToneClass[comparisonTone(comparison)])}>
      <Trend class="size-3.5 shrink-0" aria-hidden="true" />
      <span class="font-medium tabular-nums">{comparisonFigure(comparison)}</span>
      <span class="text-muted-foreground">{comparison.label}</span>
    </p>
  {/if}
  {#if item.subtext !== undefined}
    <p
      class="mt-1 line-clamp-2 text-xs break-words text-muted-foreground"
      title={item.subtext}
    >
      {item.subtext}
    </p>
  {/if}
{/snippet}

{#snippet helpControl(item: MetricStripItem)}
  {#if item.helpBody !== undefined && item.helpBody !== ''}
    <Popover.Root>
      <Popover.Trigger>
        {#snippet child({ props })}
          <Button.Root
            {...props}
            variant="ghost"
            size="icon-sm"
            class="shrink-0 print:hidden"
            aria-label={explainLabel(item.label)}
          >
            <CircleHelpIcon class="size-3.5 text-muted-foreground" aria-hidden="true" />
          </Button.Root>
        {/snippet}
      </Popover.Trigger>
      <Popover.Content align="start" class="w-72 max-w-[calc(100vw-2rem)] text-xs">
        {#if item.helpTitle !== undefined && item.helpTitle !== ''}
          <Popover.Title class="font-medium">{item.helpTitle}</Popover.Title>
        {/if}
        <p class="leading-relaxed text-muted-foreground">{item.helpBody}</p>
      </Popover.Content>
    </Popover.Root>
  {/if}
{/snippet}

{#if items.length > 0}
  <div class={cn('@container min-w-0', className)}>
    <dl class="grid grid-cols-[repeat(auto-fit,minmax(min(100%,12rem),1fr))] gap-x-6 gap-y-5">
      {#each items as item (item.id)}
        <div class="min-w-0">
          <dt class="flex items-start justify-between gap-1.5">
            <span
              class="line-clamp-2 min-w-0 flex-1 text-xs font-medium break-words text-muted-foreground"
              title={item.label}
            >
              {item.label}
            </span>
            {@render helpControl(item)}
          </dt>
          <dd class="min-w-0">
            {#if figure === undefined}
              {@render metricValue(item)}
            {:else}
              <div class="flex min-w-0 items-start gap-3">
                <div class="min-w-0 flex-1">
                  {@render metricValue(item)}
                </div>
                <div class="mt-1 shrink-0">
                  {@render figure(item)}
                </div>
              </div>
            {/if}
          </dd>
        </div>
      {/each}
    </dl>
  </div>
{/if}
