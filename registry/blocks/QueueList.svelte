<script lang="ts" module>
  import type { DataTableRowAction } from './table-helpers.js';
  import type { StatusTone } from './StatusBadge.svelte';

  export interface QueueListItem {
    id: string;
    kindLabel?: string | undefined;
    title: string;
    subtitle?: string | undefined;
    meta?: string | undefined;
    amountText?: string | undefined;
    status?: { label: string; tone: StatusTone } | undefined;
    href?: string | undefined;
    actions?: readonly DataTableRowAction[] | undefined;
  }

  export interface QueueListSection {
    id: string;
    label: string;
    countText?: string | undefined;
    items: readonly QueueListItem[];
    emptyText?: string | undefined;
    viewAllHref?: string | undefined;
    viewAllLabel?: string | undefined;
    loading?: boolean | undefined;
    error?: string | null | undefined;
    onRetry?: (() => void) | undefined;
    retryLabel?: string | undefined;
  }
</script>

<script lang="ts">
  import ArrowRight from '@lucide/svelte/icons/arrow-right';
  import CircleCheck from '@lucide/svelte/icons/circle-check';
  import MoreHorizontal from '@lucide/svelte/icons/ellipsis';
  import RefreshCw from '@lucide/svelte/icons/refresh-cw';
  import TriangleAlert from '@lucide/svelte/icons/triangle-alert';
  import { cn } from '#lib/utils.js';
  import { Badge } from '#lib/components/ui/badge/index.js';
  import * as Button from '#lib/components/ui/button/index.js';
  import * as DropdownMenu from '#lib/components/ui/dropdown-menu/index.js';
  import { Skeleton } from '#lib/components/ui/skeleton/index.js';
  import * as Tabs from '#lib/components/ui/tabs/index.js';
  import StatusBadge from './StatusBadge.svelte';

  let {
    title = undefined,
    headingLevel = 2,
    sections,
    layout = 'tabbed',
    activeSectionId = $bindable(''),
    onSectionChange = undefined,
    actionsLabel = 'Row actions',
    class: className = '',
  }: {
    title?: string | undefined;
    headingLevel?: 2 | 3 | 4 | undefined;
    sections: readonly QueueListSection[];
    layout?: 'tabbed' | 'sections' | undefined;
    activeSectionId?: string | undefined;
    onSectionChange?: ((id: string) => void) | undefined;
    actionsLabel?: string | undefined;
    class?: string | undefined;
  } = $props();

  type HeadingTag = 'h2' | 'h3' | 'h4';

  const titleTag = $derived<HeadingTag>(
    headingLevel === 3 ? 'h3' : headingLevel === 4 ? 'h4' : 'h2',
  );
  const sectionTag = $derived<HeadingTag>(
    headingLevel === 2 ? 'h3' : 'h4',
  );

  const effectiveActiveId = $derived(
    sections.some((section) => section.id === activeSectionId)
      ? activeSectionId
      : (sections[0]?.id ?? ''),
  );

  function selectSection(value: string): void {
    activeSectionId = value;
    onSectionChange?.(value);
  }

  function hasError(section: QueueListSection): boolean {
    return section.error !== null && section.error !== undefined && section.error !== '';
  }
</script>

{#snippet queueRow(item: QueueListItem)}
  <div class="flex items-start gap-3 px-2 py-2.5 text-sm @md:items-center">
    <div class="min-w-0 flex-1 space-y-0.5">
      <div class="flex flex-wrap items-center gap-1.5">
        {#if item.kindLabel !== undefined && item.kindLabel !== ''}
          <Badge variant="secondary" class="max-w-full shrink-0">{item.kindLabel}</Badge>
        {/if}
        {#if item.href !== undefined && item.href !== ''}
          <!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->
          <a
            href={item.href}
            class="min-w-0 truncate font-medium hover:underline focus-visible:underline"
            title={item.title}
          >
            {item.title}
          </a>
        {:else}
          <span class="min-w-0 truncate font-medium" title={item.title}>{item.title}</span>
        {/if}
        {#if item.status !== undefined}
          <StatusBadge label={item.status.label} tone={item.status.tone} />
        {/if}
      </div>
      {#if item.subtitle !== undefined && item.subtitle !== ''}
        <p class="line-clamp-2 text-sm break-words text-muted-foreground">{item.subtitle}</p>
      {/if}
      {#if item.meta !== undefined && item.meta !== ''}
        <p
          class="line-clamp-2 text-xs break-words text-muted-foreground"
          title={item.meta}
        >
          {item.meta}
        </p>
      {/if}
    </div>
    {#if item.amountText !== undefined && item.amountText !== ''}
      <div class="max-w-40 min-w-0 shrink-0 @md:max-w-none">
        <span class="text-base font-medium tabular-nums break-words @md:text-sm">
          {item.amountText}
        </span>
      </div>
    {/if}
    {#if item.actions !== undefined && item.actions.length > 0}
      {@const actions = item.actions}
      <div class="shrink-0 self-center">
        {#if actions.length === 1 && actions[0] !== undefined}
          {@const action = actions[0]}
          <Button.Root
            variant="ghost"
            size="sm"
            class={action.destructive === true
              ? 'text-destructive hover:bg-destructive/10 hover:text-destructive'
              : undefined}
            href={action.href}
            disabled={action.disabled}
            onclick={action.onSelect === undefined
              ? undefined
              : () => action.onSelect?.()}
          >
            {action.label}
          </Button.Root>
        {:else}
          <DropdownMenu.Root>
            <DropdownMenu.Trigger
              class={cn(Button.buttonVariants({ variant: 'ghost', size: 'icon-sm' }))}
              aria-label={actionsLabel}
            >
              <MoreHorizontal class="size-4" aria-hidden="true" />
            </DropdownMenu.Trigger>
            <DropdownMenu.Content align="end">
              {#each actions as action, actionIndex (actionIndex)}
                <DropdownMenu.Item
                  variant={action.destructive ? 'destructive' : 'default'}
                  disabled={action.disabled}
                  onclick={action.onSelect === undefined
                    ? undefined
                    : () => action.onSelect?.()}
                >
                  {#if action.href !== undefined}
                    <!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->
                    <a href={action.href}>{action.label}</a>
                  {:else}
                    {action.label}
                  {/if}
                </DropdownMenu.Item>
              {/each}
            </DropdownMenu.Content>
          </DropdownMenu.Root>
        {/if}
      </div>
    {/if}
  </div>
{/snippet}

{#snippet sectionBody(section: QueueListSection, showHeading: boolean)}
  <div class="space-y-2">
    {#if showHeading}
      <div class="flex flex-wrap items-center justify-between gap-x-3 gap-y-1">
        <svelte:element
          this={sectionTag}
          class="min-w-0 text-sm font-semibold break-words"
        >
          {section.label}
        </svelte:element>
        {#if section.countText !== undefined && section.countText !== ''}
          <span class="shrink-0 text-xs tabular-nums text-muted-foreground">
            {section.countText}
          </span>
        {/if}
      </div>
    {/if}
    {#if section.loading === true}
      <div class="divide-y border-y" aria-busy="true">
        {#each [0, 1, 2] as skeletonIndex (skeletonIndex)}
          <div class="flex items-center gap-3 px-2 py-3">
            <Skeleton class="h-4 min-w-0 flex-1" />
            <Skeleton class="h-4 w-16 shrink-0" />
          </div>
        {/each}
      </div>
    {:else if hasError(section)}
      <div class="flex flex-wrap items-center gap-2 border-y py-4 text-sm" role="alert">
        <TriangleAlert class="size-4 shrink-0 text-destructive" aria-hidden="true" />
        <p class="min-w-0 flex-1 break-words">{section.error}</p>
        {#if section.onRetry !== undefined}
          <Button.Root variant="outline" size="sm" onclick={() => section.onRetry?.()}>
            <RefreshCw class="size-4" aria-hidden="true" />
            <span>{section.retryLabel ?? 'Try again'}</span>
          </Button.Root>
        {/if}
      </div>
    {:else if section.items.length === 0}
      <div class="flex items-center gap-2 border-y py-6 text-sm text-muted-foreground">
        <CircleCheck class="size-4 shrink-0" aria-hidden="true" />
        <p class="break-words">{section.emptyText ?? 'Nothing waiting in this list.'}</p>
      </div>
    {:else}
      <div class="divide-y border-y">
        {#each section.items as item (item.id)}
          {@render queueRow(item)}
        {/each}
      </div>
      {#if section.viewAllHref !== undefined && section.viewAllHref !== ''}
        <div class="px-2 pt-1">
          <Button.Root
            variant="ghost"
            size="sm"
            href={section.viewAllHref}
            class="min-h-8 text-xs"
          >
            <span>{section.viewAllLabel ?? 'View all'}</span>
            <ArrowRight class="size-3.5" aria-hidden="true" />
          </Button.Root>
        </div>
      {/if}
    {/if}
  </div>
{/snippet}

<section
  aria-label={title !== undefined && title !== '' ? title : undefined}
  class={cn('@container w-full min-w-0 space-y-3', className)}
>
  {#if title !== undefined && title !== ''}
    <svelte:element this={titleTag} class="min-w-0 text-sm font-semibold break-words">
      {title}
    </svelte:element>
  {/if}
  {#if layout === 'tabbed'}
    {#if sections.length > 0}
      <Tabs.Root value={effectiveActiveId} onValueChange={selectSection}>
        <Tabs.List class="max-w-full">
          {#each sections as section (section.id)}
            <Tabs.Trigger value={section.id}>
              <span>{section.label}</span>
              {#if section.countText !== undefined && section.countText !== ''}
                <Badge variant="secondary" class="tabular-nums">{section.countText}</Badge>
              {/if}
            </Tabs.Trigger>
          {/each}
        </Tabs.List>
        {#each sections as section (section.id)}
          <Tabs.Content value={section.id}>
            {@render sectionBody(section, false)}
          </Tabs.Content>
        {/each}
      </Tabs.Root>
    {/if}
  {:else}
    <div class="space-y-6">
      {#each sections as section (section.id)}
        {@render sectionBody(section, true)}
      {/each}
    </div>
  {/if}
</section>
