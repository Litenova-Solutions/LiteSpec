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
  import * as Tabs from '#lib/components/ui/tabs/index.js';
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
    trailing = undefined,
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
    trailing?: Snippet | undefined;
    class?: string | undefined;
  } = $props();

  let secondaryOpen = $state(false);

  function clearSearch(): void {
    search = '';
  }
</script>

<div class={cn('flex flex-wrap items-center gap-2', className)}>
  {#if tabs !== undefined && tabs.length > 0}
    <Tabs.Root bind:value={activeTab} onValueChange={(value) => onTabChange?.(value)}>
      <Tabs.List>
        {#each tabs as tab (tab.value)}
          <Tabs.Trigger value={tab.value}>
            <span>{tab.label}</span>
            {#if tab.count !== undefined}
              <Badge variant="secondary">{tab.count}</Badge>
            {/if}
          </Tabs.Trigger>
        {/each}
      </Tabs.List>
    </Tabs.Root>
  {/if}
  {#if showSearch}
    <div class="relative">
      <Search
        class="pointer-events-none absolute top-1/2 left-2.5 size-4 -translate-y-1/2 text-muted-foreground"
        aria-hidden="true"
      />
      <Input
        type="search"
        bind:value={search}
        placeholder={searchPlaceholder}
        class="w-64 pr-8 pl-9 sm:w-72"
        aria-label={searchPlaceholder}
      />
      {#if search.length > 0}
        <button
          type="button"
          class="absolute top-1/2 right-1.5 -translate-y-1/2 rounded-sm p-1 text-muted-foreground hover:text-foreground"
          onclick={clearSearch}
          aria-label="Clear search"
        >
          <X class="size-4" aria-hidden="true" />
        </button>
      {/if}
    </div>
  {/if}
  {#if filters !== undefined}
    {@render filters()}
  {/if}
  {#if secondaryFilters !== undefined}
    <Collapsible.Root bind:open={secondaryOpen} class="contents">
      <Collapsible.Trigger class={cn(Button.buttonVariants({ variant: 'outline', size: 'sm' }))}>
        <SlidersHorizontal class="size-4" aria-hidden="true" />
        <span>{moreFiltersLabel}</span>
        <ChevronDown
          class={cn('size-4 transition-transform', secondaryOpen ? 'rotate-180' : undefined)}
          aria-hidden="true"
        />
      </Collapsible.Trigger>
      <Collapsible.Content class="flex basis-full flex-wrap items-center gap-2">
        {@render secondaryFilters()}
      </Collapsible.Content>
    </Collapsible.Root>
  {/if}
  {#if hasActiveFilters}
    <Button.Root variant="ghost" size="sm" onclick={() => onReset?.()}>
      <X class="size-4" aria-hidden="true" />
      <span>{resetLabel}</span>
    </Button.Root>
  {/if}
  {#if trailing !== undefined}
    {@render trailing()}
  {/if}
</div>
