<script lang="ts">
  import ChevronDown from '@lucide/svelte/icons/chevron-down';
  import Search from '@lucide/svelte/icons/search';
  import SlidersHorizontal from '@lucide/svelte/icons/sliders-horizontal';
  import X from '@lucide/svelte/icons/x';
  import { cn } from '#lib/utils.js';
  import { Badge } from '#lib/components/ui/badge/index.js';
  import * as Button from '#lib/components/ui/button/index.js';
  import * as Collapsible from '#lib/components/ui/collapsible/index.js';
  import { Input } from '#lib/components/ui/input/index.js';
  import type { FilterTab } from './table-helpers.js';
  import type { Snippet } from 'svelte';

  let {
    search = $bindable<string>(''),
    searchPlaceholder = 'Search',
    showSearch = true,
    tabs = undefined,
    activeTab = $bindable<string>(''),
    onTabChange = undefined,
    hasActiveFilters = false,
    onReset = undefined,
    resetLabel = 'Reset',
    moreFiltersLabel = 'More filters',
    filters = undefined,
    secondaryFilters = undefined,
    secondaryOpen = $bindable(false),
    trailing = undefined,
    searchAriaLabel = undefined,
    clearSearchLabel = 'Clear search',
    tabsAriaLabel = undefined,
    resultCountText = undefined,
    busy = false,
    class: className = '',
  }: {
    search?: string | undefined;
    searchPlaceholder?: string | undefined;
    showSearch?: boolean | undefined;
    tabs?: readonly FilterTab[] | undefined;
    activeTab?: string | undefined;
    onTabChange?: ((value: string) => void) | undefined;
    hasActiveFilters?: boolean | undefined;
    onReset?: (() => void) | undefined;
    resetLabel?: string | undefined;
    moreFiltersLabel?: string | undefined;
    filters?: Snippet | undefined;
    secondaryFilters?: Snippet | undefined;
    secondaryOpen?: boolean | undefined;
    trailing?: Snippet | undefined;
    searchAriaLabel?: string | undefined;
    clearSearchLabel?: string | undefined;
    tabsAriaLabel?: string | undefined;
    resultCountText?: string | undefined;
    busy?: boolean | undefined;
    class?: string | undefined;
  } = $props();

  function clearSearch(): void {
    search = '';
  }

  function selectTab(value: string): void {
    activeTab = value;
    onTabChange?.(value);
  }
</script>

<div aria-busy={busy || undefined} class={cn('@container flex flex-wrap items-center gap-2', className)}>
  {#if tabs !== undefined && tabs.length > 0}
    <div
      role="group"
      aria-label={tabsAriaLabel}
      class="inline-flex min-h-8 max-w-full flex-wrap items-center gap-1 rounded-lg bg-muted p-[2px]"
    >
      {#each tabs as tab (tab.value)}
        <Button.Root
          variant="ghost"
          size="sm"
          disabled={busy}
          aria-pressed={activeTab === tab.value}
          onclick={() => selectTab(tab.value)}
          class={cn(
            'h-7',
            activeTab === tab.value
              ? 'bg-background text-foreground shadow-sm hover:bg-background'
              : 'text-muted-foreground',
          )}
        >
          <span>{tab.label}</span>
          {#if tab.countText !== undefined || tab.count !== undefined}
            <Badge variant="secondary" class="tabular-nums">{tab.countText ?? tab.count}</Badge>
          {/if}
        </Button.Root>
      {/each}
    </div>
  {/if}
  {#if showSearch}
    <div class="relative h-8 w-full @md:w-64">
      <Search
        class="pointer-events-none absolute top-1/2 left-2.5 size-3.5 -translate-y-1/2 text-muted-foreground"
        aria-hidden="true"
      />
      <Input
        type="search"
        bind:value={search}
        placeholder={searchPlaceholder}
        disabled={busy}
        class="h-8 w-full pr-8 pl-8 text-sm [&::-webkit-search-cancel-button]:hidden"
        aria-label={searchAriaLabel ?? searchPlaceholder}
      />
      {#if search.length > 0}
        <button
          type="button"
          disabled={busy}
          class="absolute top-1/2 right-1 inline-flex size-6 -translate-y-1/2 items-center justify-center rounded-sm text-muted-foreground hover:text-foreground focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none"
          onclick={clearSearch}
          aria-label={clearSearchLabel}
        >
          <X class="size-3.5" aria-hidden="true" />
        </button>
      {/if}
    </div>
  {/if}
  {#if filters !== undefined}
    {@render filters()}
  {/if}
  {#if secondaryFilters !== undefined}
    <Collapsible.Root bind:open={secondaryOpen} class="contents">
      <Collapsible.Trigger disabled={busy} class={cn(Button.buttonVariants({ variant: 'outline', size: 'sm' }), 'h-8 gap-1.5 text-xs')}>
        <SlidersHorizontal class="size-3.5" aria-hidden="true" />
        <span>{moreFiltersLabel}</span>
        <ChevronDown
          class={cn(
            'size-3.5 transition-transform motion-reduce:transition-none',
            secondaryOpen ? 'rotate-180' : undefined,
          )}
          aria-hidden="true"
        />
      </Collapsible.Trigger>
      <Collapsible.Content class="flex basis-full flex-wrap items-center gap-2">
        {@render secondaryFilters()}
      </Collapsible.Content>
    </Collapsible.Root>
  {/if}
  {#if hasActiveFilters}
    <Button.Root
      variant="ghost"
      size="sm"
      class="h-8 gap-1.5 text-xs"
      disabled={busy}
      onclick={() => onReset?.()}
    >
      <X class="size-3.5" aria-hidden="true" />
      <span>{resetLabel}</span>
    </Button.Root>
  {/if}
  {#if resultCountText !== undefined}
    <span role="status" aria-live="polite" class="text-sm text-muted-foreground tabular-nums">
      {resultCountText}
    </span>
  {/if}
  {#if trailing !== undefined}
    <div class="ml-auto flex flex-wrap items-center gap-2">
      {@render trailing()}
    </div>
  {/if}
</div>
