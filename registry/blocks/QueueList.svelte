<script lang="ts" module>
  import type { DataTableRowAction } from './table-helpers.js';
  import type { StatusTone } from './StatusBadge.svelte';
  import type { Snippet } from 'svelte';

  export interface QueueListItem {
    id: string;
    kindLabel?: string | undefined;
    title: string;
    subtitle?: string | undefined;
    meta?: string | undefined;
    amountText?: string | undefined;
    status?: { label: string; tone: StatusTone } | undefined;
    href?: string | undefined;
    /** The first action is the row action. Any further actions open from a menu. */
    actions?: readonly DataTableRowAction[] | undefined;
    actionVariant?: 'ghost' | 'outline' | undefined;
    actionShowArrow?: boolean | undefined;
    icon?: Snippet | undefined;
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
  import Inbox from '@lucide/svelte/icons/inbox';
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
  import {
    effectiveSectionId,
    hasErrorText,
    queueReservedSlots,
    rowActionShowsArrow,
    rowActionVariant,
    splitRowActions,
  } from './chart-helpers.js';

  let {
    title = undefined,
    headingLevel = 2,
    sections,
    description = undefined,
    headerBadge = undefined,
    activeSectionId = $bindable(''),
    onSectionChange = undefined,
    actionsLabel = 'Row actions',
    sectionsLabel = 'Sections',
    emptyText = 'Nothing waiting in this list.',
    class: className = '',
  }: {
    title?: string | undefined;
    headingLevel?: 2 | 3 | 4 | undefined;
    sections: readonly QueueListSection[];
    description?: string | undefined;
    headerBadge?: string | undefined;
    activeSectionId?: string | undefined;
    onSectionChange?: ((id: string) => void) | undefined;
    actionsLabel?: string | undefined;
    sectionsLabel?: string | undefined;
    emptyText?: string | undefined;
    class?: string | undefined;
  } = $props();

  const titleTag = $derived<'h2' | 'h3' | 'h4'>(
    headingLevel === 3 ? 'h3' : headingLevel === 4 ? 'h4' : 'h2',
  );

  const effectiveActiveId = $derived(
    effectiveSectionId(
      sections.map((section) => section.id),
      activeSectionId,
    ),
  );

  function selectSection(value: string): void {
    activeSectionId = value;
    onSectionChange?.(value);
  }

</script>

{#snippet queueRow(item: QueueListItem, reserveAmountSlot: boolean, reserveActionSlot: boolean)}
  <li class="flex flex-wrap items-start gap-3 px-2 py-2.5 text-sm @md:flex-nowrap @md:items-center">
    <div class="flex min-w-0 flex-1 items-start gap-3">
      {#if item.icon !== undefined}
        <div
          class="flex size-9 shrink-0 items-center justify-center rounded-md bg-muted text-muted-foreground"
        >
          {@render item.icon()}
        </div>
      {/if}
      <div class="min-w-0 flex-1 space-y-0.5">
        <div class="flex flex-wrap items-center gap-1.5">
          {#if item.kindLabel !== undefined && item.kindLabel !== ''}
            <Badge variant="secondary" class="h-auto min-h-5 max-w-40 min-w-0 shrink" title={item.kindLabel}>
              <span class="min-w-0 truncate">{item.kindLabel}</span>
            </Badge>
          {/if}
          {#if item.href !== undefined && item.href !== ''}
            <!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->
            <a
              href={item.href}
              class="max-w-full min-w-0 truncate rounded-sm font-medium hover:underline focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none"
              title={item.title}
            >
              {item.title}
            </a>
          {:else}
            <span class="max-w-full min-w-0 truncate font-medium" title={item.title}>
              {item.title}
            </span>
          {/if}
          {#if item.status !== undefined}
            <StatusBadge label={item.status.label} tone={item.status.tone} />
          {/if}
        </div>
        {#if item.subtitle !== undefined && item.subtitle !== ''}
          <p class="line-clamp-2 text-xs break-words text-muted-foreground">{item.subtitle}</p>
        {/if}
        {#if item.meta !== undefined && item.meta !== ''}
          <p class="line-clamp-2 text-xs break-words text-muted-foreground" title={item.meta}>
            {item.meta}
          </p>
        {/if}
      </div>
    </div>
    {#if reserveAmountSlot}
      <div class="w-auto min-w-28 shrink-0 text-end @md:min-w-36">
        {#if item.amountText !== undefined && item.amountText !== ''}
          <span class="text-sm font-medium tabular-nums whitespace-nowrap">
            {item.amountText}
          </span>
        {/if}
      </div>
    {/if}
    {#if reserveActionSlot}
      <div class="flex w-auto max-w-full min-w-14 shrink-0 items-center justify-end self-center">
        {#if item.actions !== undefined && item.actions.length > 0}
          {@const split = splitRowActions(item.actions)}
          {@const rowAction = split.rowAction}
          {#if rowAction !== undefined}
            {@const actionVariant = rowActionVariant(item.actionVariant)}
            <Button.Root
              variant={actionVariant}
              size="sm"
              class={cn(
                actionVariant === 'outline' && 'w-fit shrink-0',
                rowAction.destructive === true &&
                  'text-destructive hover:bg-destructive/10 hover:text-destructive',
              )}
              href={rowAction.href}
              disabled={rowAction.disabled}
              onclick={rowAction.onSelect === undefined
                ? undefined
                : () => rowAction.onSelect?.()}
            >
              <span>{rowAction.label}</span>
              {#if rowActionShowsArrow(actionVariant, item.actionShowArrow)}
                <ArrowRight class="size-4" aria-hidden="true" />
              {/if}
            </Button.Root>
          {/if}
          {#if split.menuActions.length > 0}
            <DropdownMenu.Root>
              <DropdownMenu.Trigger
                class={cn(Button.buttonVariants({ variant: 'ghost', size: 'icon-sm' }))}
                aria-label={`${actionsLabel}: ${item.title}`}
              >
                <MoreHorizontal class="size-4" aria-hidden="true" />
              </DropdownMenu.Trigger>
              <DropdownMenu.Content align="end">
                {#each split.menuActions as action, actionIndex (actionIndex)}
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
        {/if}
      </div>
    {/if}
  </li>
{/snippet}

{#snippet sectionBody(section: QueueListSection)}
  <div class="space-y-2">
    {#if section.loading === true}
      <div class="divide-y border-y" aria-busy="true">
        {#each [0, 1, 2] as skeletonIndex (skeletonIndex)}
          <div class="flex items-center gap-3 px-2 py-3">
            <Skeleton class="h-4 min-w-0 flex-1" />
            <Skeleton class="h-4 w-16 shrink-0" />
          </div>
        {/each}
      </div>
    {:else if hasErrorText(section.error)}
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
        <Inbox class="size-4 shrink-0" aria-hidden="true" />
        <p class="break-words">{section.emptyText ?? emptyText}</p>
      </div>
    {:else}
      {@const slots = queueReservedSlots(section.items)}
      <ul class="divide-y border-y">
        {#each section.items as item (item.id)}
          {@render queueRow(item, slots.amount, slots.action)}
        {/each}
      </ul>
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

{#snippet sectionsContent()}
  {#if sections.length === 0}
    <div class="flex items-center gap-2 border-y py-6 text-sm text-muted-foreground">
      <Inbox class="size-4 shrink-0" aria-hidden="true" />
      <p class="break-words">{emptyText}</p>
    </div>
  {:else if sections.length === 1}
    <!-- One section has nothing to switch to, so it reads as a caption over its list, not a tab. -->
    {@const only = sections[0]!}
    <div role="group" aria-label={only.label}>
      <p class="flex items-baseline gap-2 pb-2 text-sm text-muted-foreground">
        <span>{only.label}</span>
        {#if only.countText !== undefined && only.countText !== ''}
          <span class="tabular-nums">{only.countText}</span>
        {/if}
      </p>
      {@render sectionBody(only)}
    </div>
  {:else}
    <Tabs.Root value={effectiveActiveId} onValueChange={selectSection}>
      <!-- Keyboard-scrollable region required by WCAG scrollable-region-focusable -->
      <!-- svelte-ignore a11y_no_noninteractive_tabindex -->
      <div
        class="max-w-full overflow-x-auto overflow-y-hidden rounded-md focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none"
        role="region"
        tabindex="0"
        aria-label={sectionsLabel}
      >
        <Tabs.List class="max-w-none group-data-horizontal/tabs:h-10 @md:group-data-horizontal/tabs:h-8">
          {#each sections as section (section.id)}
            <Tabs.Trigger value={section.id}>
              <span>{section.label}</span>
              {#if section.countText !== undefined && section.countText !== ''}
                <span class="text-xs tabular-nums text-muted-foreground">{section.countText}</span>
              {/if}
            </Tabs.Trigger>
          {/each}
        </Tabs.List>
      </div>
      {#each sections as section (section.id)}
        <Tabs.Content value={section.id}>
          {@render sectionBody(section)}
        </Tabs.Content>
      {/each}
    </Tabs.Root>
  {/if}
{/snippet}

<section
  aria-label={title !== undefined && title !== '' ? title : undefined}
  class={cn('@container w-full min-w-0 space-y-3', className)}
>
  {#if (title !== undefined && title !== '') ||
    (description !== undefined && description !== '') ||
    (headerBadge !== undefined && headerBadge !== '')}
    <div class="flex items-start justify-between gap-3">
      <div class="min-w-0 space-y-1">
        {#if title !== undefined && title !== ''}
          <svelte:element this={titleTag} class="min-w-0 text-sm font-semibold break-words">
            {title}
          </svelte:element>
        {/if}
        {#if description !== undefined && description !== ''}
          <p class="text-xs break-words text-muted-foreground">{description}</p>
        {/if}
      </div>
      {#if headerBadge !== undefined && headerBadge !== ''}
        <Badge variant="secondary" class="h-auto min-h-5 shrink-0 tabular-nums">{headerBadge}</Badge>
      {/if}
    </div>
  {/if}
  {@render sectionsContent()}
</section>
