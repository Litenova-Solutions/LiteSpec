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
  import * as Card from '#lib/components/ui/card/index.js';
  import * as DropdownMenu from '#lib/components/ui/dropdown-menu/index.js';
  import { Skeleton } from '#lib/components/ui/skeleton/index.js';
  import * as Tabs from '#lib/components/ui/tabs/index.js';
  import StatusBadge from './StatusBadge.svelte';

  let {
    title = undefined,
    headingLevel = 2,
    sections,
    layout = 'tabbed',
    variant = 'plain',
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
    layout?: 'tabbed' | 'sections' | undefined;
    variant?: 'plain' | 'card' | undefined;
    description?: string | undefined;
    headerBadge?: string | undefined;
    activeSectionId?: string | undefined;
    onSectionChange?: ((id: string) => void) | undefined;
    actionsLabel?: string | undefined;
    sectionsLabel?: string | undefined;
    emptyText?: string | undefined;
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

  function singleActionVariant(item: QueueListItem): 'ghost' | 'outline' {
    if (item.actionVariant !== undefined) {
      return item.actionVariant;
    }
    return variant === 'card' ? 'outline' : 'ghost';
  }

  function singleActionShowsArrow(item: QueueListItem): boolean {
    if (item.actionShowArrow !== undefined) {
      return item.actionShowArrow;
    }
    return singleActionVariant(item) === 'outline';
  }
</script>

{#snippet queueRow(item: QueueListItem, reserveAmountSlot: boolean, reserveActionSlot: boolean, inCard: boolean)}
  <div
    class={cn(
      inCard
        ? 'flex flex-col gap-3 px-4 py-3 text-sm @md:flex-row @md:items-center @md:justify-between'
        : 'flex items-start gap-3 px-2 py-2.5 text-sm @md:items-center',
    )}
  >
    <div class="flex min-w-0 flex-1 items-start gap-3">
      {#if item.icon !== undefined}
        <div
          class="flex size-9 shrink-0 items-center justify-center rounded-md bg-muted text-muted-foreground"
        >
          {@render item.icon()}
        </div>
      {/if}
      <div class="min-w-0 flex-1 space-y-0.5">
        <div class={cn('flex items-center gap-1.5', inCard && 'flex-wrap gap-2')}>
          {#if item.kindLabel !== undefined && item.kindLabel !== ''}
            <Badge variant="secondary" class="max-w-40 min-w-0 shrink" title={item.kindLabel}>
              <span class="min-w-0 truncate">{item.kindLabel}</span>
            </Badge>
          {/if}
          {#if item.href !== undefined && item.href !== ''}
            <!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->
            <a
              href={item.href}
              class={cn(
                'min-w-0 rounded-sm font-medium hover:underline focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none',
                inCard ? 'break-words' : 'flex-1 truncate',
              )}
              title={item.title}
            >
              {item.title}
            </a>
          {:else}
            <span
              class={cn('min-w-0 font-medium', inCard ? 'break-words' : 'flex-1 truncate')}
              title={item.title}
            >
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
          <p
            class="line-clamp-2 text-xs break-words text-muted-foreground"
            title={item.meta}
          >
            {item.meta}
          </p>
        {/if}
      </div>
    </div>
    {#if reserveAmountSlot}
      <div class="w-auto min-w-28 shrink-0 text-right @md:min-w-36">
        {#if item.amountText !== undefined && item.amountText !== ''}
          <span class="text-sm font-medium tabular-nums whitespace-nowrap">
            {item.amountText}
          </span>
        {/if}
      </div>
    {/if}
    {#if reserveActionSlot}
      <div
        class={cn(
          'flex shrink-0 items-center',
          inCard ? 'w-fit @md:justify-end' : 'w-auto min-w-14 justify-end self-center',
        )}
      >
        {#if item.actions !== undefined && item.actions.length > 0}
          {@const actions = item.actions}
          {#if actions.length === 1 && actions[0] !== undefined}
            {@const action = actions[0]}
            {@const actionVariant = singleActionVariant(item)}
            <Button.Root
              variant={actionVariant}
              size="sm"
              class={cn(
                actionVariant === 'outline' && 'w-fit shrink-0',
                action.destructive === true &&
                  'text-destructive hover:bg-destructive/10 hover:text-destructive',
              )}
              href={action.href}
              disabled={action.disabled}
              onclick={action.onSelect === undefined
                ? undefined
                : () => action.onSelect?.()}
            >
              <span>{action.label}</span>
              {#if singleActionShowsArrow(item)}
                <ArrowRight class="size-4" aria-hidden="true" />
              {/if}
            </Button.Root>
          {:else}
            <DropdownMenu.Root>
              <DropdownMenu.Trigger
                class={cn(Button.buttonVariants({ variant: 'ghost', size: 'icon-sm' }))}
                aria-label={`${actionsLabel}: ${item.title}`}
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
        {/if}
      </div>
    {/if}
  </div>
{/snippet}

{#snippet sectionBody(section: QueueListSection, showHeading: boolean, inCard: boolean)}
  <div class="space-y-2">
    {#if showHeading}
      <div
        class={cn(
          'flex flex-wrap items-center justify-between gap-x-3 gap-y-1',
          inCard && 'px-4',
        )}
      >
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
      <div class={cn('divide-y', !inCard && 'border-y')} aria-busy="true">
        {#each [0, 1, 2] as skeletonIndex (skeletonIndex)}
          <div class={cn('flex items-center gap-3 py-3', inCard ? 'px-4' : 'px-2')}>
            <Skeleton class="h-4 min-w-0 flex-1" />
            <Skeleton class="h-4 w-16 shrink-0" />
          </div>
        {/each}
      </div>
    {:else if hasError(section)}
      <div
        class={cn('flex flex-wrap items-center gap-2 py-4 text-sm', inCard ? 'px-4' : 'border-y')}
        role="alert"
      >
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
      <div
        class={cn(
          'flex items-center gap-2 py-6 text-sm text-muted-foreground',
          inCard ? 'px-4' : 'border-y',
        )}
      >
        <Inbox class="size-4 shrink-0" aria-hidden="true" />
        <p class="break-words">{section.emptyText ?? emptyText}</p>
      </div>
    {:else}
      {@const reserveAmountSlot = section.items.some(
        (other) => other.amountText !== undefined && other.amountText !== '',
      )}
      {@const reserveActionSlot = section.items.some(
        (other) => other.actions !== undefined && other.actions.length > 0,
      )}
      <div class={cn('divide-y', !inCard && 'border-y')}>
        {#each section.items as item (item.id)}
          {@render queueRow(item, reserveAmountSlot, reserveActionSlot, inCard)}
        {/each}
      </div>
      {#if section.viewAllHref !== undefined && section.viewAllHref !== ''}
        <div class={cn('pt-1', inCard ? 'px-4' : 'px-2')}>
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

{#snippet sectionsContent(inCard: boolean)}
  {#if sections.length === 0}
    <div
      class={cn(
        'flex items-center gap-2 py-6 text-sm text-muted-foreground',
        inCard ? 'px-4' : 'border-y',
      )}
    >
      <Inbox class="size-4 shrink-0" aria-hidden="true" />
      <p class="break-words">{emptyText}</p>
    </div>
  {:else if layout === 'tabbed'}
    <Tabs.Root value={effectiveActiveId} onValueChange={selectSection}>
      <!-- Keyboard-scrollable region required by WCAG scrollable-region-focusable -->
      <!-- svelte-ignore a11y_no_noninteractive_tabindex -->
      <div
        class={cn(
          'max-w-full overflow-x-auto overflow-y-hidden rounded-md focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none',
          inCard && 'px-4',
        )}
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
          {@render sectionBody(section, false, inCard)}
        </Tabs.Content>
      {/each}
    </Tabs.Root>
  {:else}
    <div class="space-y-6">
      {#each sections as section (section.id)}
        {@render sectionBody(section, true, inCard)}
      {/each}
    </div>
  {/if}
{/snippet}

{#if variant === 'card'}
  <Card.Root class={cn('@container min-w-0 pb-0', className)}>
    {#if (title !== undefined && title !== '') ||
      (description !== undefined && description !== '') ||
      (headerBadge !== undefined && headerBadge !== '')}
      <Card.Header>
        <div class="flex items-start justify-between gap-3">
          <div class="min-w-0 space-y-1">
            {#if title !== undefined && title !== ''}
              <svelte:element
                this={titleTag}
                class="min-w-0 text-base leading-snug font-medium break-words"
              >
                {title}
              </svelte:element>
            {/if}
            {#if description !== undefined && description !== ''}
              <Card.Description class="break-words">{description}</Card.Description>
            {/if}
          </div>
          {#if headerBadge !== undefined && headerBadge !== ''}
            <Badge variant="secondary" class="shrink-0 tabular-nums">{headerBadge}</Badge>
          {/if}
        </div>
      </Card.Header>
    {/if}
    <Card.Content class="p-0">
      {@render sectionsContent(true)}
    </Card.Content>
  </Card.Root>
{:else}
  <section
    aria-label={title !== undefined && title !== '' ? title : undefined}
    class={cn('@container w-full min-w-0 space-y-3', className)}
  >
    {#if title !== undefined && title !== ''}
      <svelte:element this={titleTag} class="min-w-0 text-sm font-semibold break-words">
        {title}
      </svelte:element>
    {/if}
    {@render sectionsContent(false)}
  </section>
{/if}
