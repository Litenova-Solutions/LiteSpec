<script lang="ts" module>
  import type { StatusTone } from './StatusBadge.svelte';

  export interface MetricStripItem {
    id: string;
    label: string;
    value?: string;
    subtext?: string;
    badge?: { label: string; tone: StatusTone };
    helpTitle?: string;
    helpBody?: string;
    href?: string;
    mono?: boolean;
  }
</script>

<script lang="ts">
  import CircleHelpIcon from '@lucide/svelte/icons/circle-question-mark';
  import { cn } from '#lib/utils.js';
  import * as Button from '#lib/components/ui/button/index.js';
  import * as Card from '#lib/components/ui/card/index.js';
  import * as Popover from '#lib/components/ui/popover/index.js';
  import StatusBadge from './StatusBadge.svelte';

  let {
    items,
    density = 'kpi',
    columns = 'auto',
    variant = 'strip',
    explainLabel = (label: string) => `Explain ${label}`,
    class: className = '',
  }: {
    items: readonly MetricStripItem[];
    density?: 'kpi' | 'meta' | undefined;
    columns?: 'auto' | 2 | 3 | 4 | undefined;
    variant?: 'strip' | 'cards' | undefined;
    explainLabel?: ((label: string) => string) | undefined;
    class?: string | undefined;
  } = $props();

  const gridClass = $derived(
    columns === 2
      ? 'grid-cols-1 @md:grid-cols-2'
      : columns === 3
        ? 'grid-cols-1 @md:grid-cols-2 @xl:grid-cols-3'
        : columns === 4
          ? 'grid-cols-1 @md:grid-cols-2 @2xl:grid-cols-4'
          : items.length >= 4
            ? 'grid-cols-1 @md:grid-cols-2 @2xl:grid-cols-4'
            : items.length === 3
              ? 'grid-cols-1 @md:grid-cols-2 @xl:grid-cols-3'
              : items.length === 2
                ? 'grid-cols-1 @md:grid-cols-2'
                : 'grid-cols-1',
  );

  function valueClass(item: MetricStripItem): string {
    return cn(
      'mt-1 tracking-tight break-words tabular-nums',
      density === 'kpi' ? 'text-xl font-semibold @md:text-2xl' : 'text-sm font-semibold',
      item.mono === true && 'font-mono',
    );
  }
</script>

{#snippet metricValue(item: MetricStripItem)}
  {#if item.value === undefined && item.badge !== undefined}
    {#if item.href !== undefined}
      <a
        href={item.href}
        class="mt-1 block w-fit max-w-full rounded-md focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none"
      >
        <span class="sr-only">{item.label}: </span>
        <StatusBadge
          label={item.badge.label}
          tone={item.badge.tone}
          truncateLabel={false}
          class="max-w-full whitespace-normal break-words"
        />
      </a>
    {:else}
      <div class="mt-1 min-w-0">
        <StatusBadge
          label={item.badge.label}
          tone={item.badge.tone}
          truncateLabel={false}
          class="max-w-full whitespace-normal break-words"
        />
      </div>
    {/if}
  {:else if item.value !== undefined}
    {#if item.href !== undefined}
      <a
        href={item.href}
        class={cn(
          valueClass(item),
          'block underline-offset-4 hover:underline focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none',
        )}
      >
        <span class="sr-only">{item.label}: </span>{item.value}
      </a>
    {:else}
      <p class={valueClass(item)}>{item.value}</p>
    {/if}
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

{#snippet helpControl(item: MetricStripItem, align: 'start' | 'end', buttonClass: string)}
  {#if item.helpBody !== undefined && item.helpBody !== ''}
    <Popover.Root>
      <Popover.Trigger>
        {#snippet child({ props })}
          <Button.Root
            {...props}
            variant="ghost"
            size="icon-sm"
            class={buttonClass}
            aria-label={explainLabel(item.label)}
          >
            <CircleHelpIcon class="size-3.5 text-muted-foreground" aria-hidden="true" />
          </Button.Root>
        {/snippet}
      </Popover.Trigger>
      <Popover.Content align={align} class="w-72 max-w-[calc(100vw-2rem)] text-xs">
        {#if item.helpTitle !== undefined && item.helpTitle !== ''}
          <Popover.Title class="font-medium">{item.helpTitle}</Popover.Title>
        {/if}
        <p class="leading-relaxed text-muted-foreground">{item.helpBody}</p>
      </Popover.Content>
    </Popover.Root>
  {/if}
{/snippet}

{#if items.length > 0}
  {#if variant === 'cards'}
    <div class="@container">
      <div class={cn('grid gap-4', gridClass, className)}>
        {#each items as item (item.id)}
          <Card.Root class="min-w-0">
            <Card.Header class="flex flex-row items-start justify-between gap-2 space-y-0 pb-2">
              <Card.Title
                class="line-clamp-2 min-w-0 flex-1 text-sm font-medium break-words text-muted-foreground"
                title={item.label}
              >
                {item.label}
              </Card.Title>
              {@render helpControl(item, 'end', 'size-7 shrink-0')}
            </Card.Header>
            <Card.Content>
              <div class="min-w-0">
                {@render metricValue(item)}
                {#if item.badge !== undefined && item.value !== undefined}
                  <div class="mt-2">
                    <StatusBadge label={item.badge.label} tone={item.badge.tone} />
                  </div>
                {/if}
              </div>
            </Card.Content>
          </Card.Root>
        {/each}
      </div>
    </div>
  {:else}
  <div class={cn('@container overflow-hidden border-y border-border', className)}>
    <dl class={cn('-mr-px -mb-px grid', gridClass)}>
      {#each items as item (item.id)}
        <div class="min-w-0 border-r border-b border-border bg-background px-4 py-4">
          <dt class="flex items-start justify-between gap-1.5">
            <span
              class="line-clamp-2 min-w-0 flex-1 text-xs font-medium break-words text-muted-foreground"
              title={item.label}
            >
              {item.label}
            </span>
            {@render helpControl(item, 'start', 'shrink-0')}
          </dt>
          <dd class="min-w-0">
            {@render metricValue(item)}
            {#if item.badge !== undefined && item.value !== undefined}
              <div class="mt-1.5">
                <StatusBadge label={item.badge.label} tone={item.badge.tone} />
              </div>
            {/if}
          </dd>
        </div>
      {/each}
    </dl>
  </div>
  {/if}
{/if}
