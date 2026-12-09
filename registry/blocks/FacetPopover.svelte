<script lang="ts">
  import ChevronDown from '@lucide/svelte/icons/chevron-down';
  import Search from '@lucide/svelte/icons/search';
  import X from '@lucide/svelte/icons/x';
  import { cn } from '#lib/utils.js';
  import { Badge } from '#lib/components/ui/badge/index.js';
  import * as Button from '#lib/components/ui/button/index.js';
  import * as Checkbox from '#lib/components/ui/checkbox/index.js';
  import { Input } from '#lib/components/ui/input/index.js';
  import { Label } from '#lib/components/ui/label/index.js';
  import * as Popover from '#lib/components/ui/popover/index.js';
  import type { FacetOption } from './table-helpers.js';

  let {
    title,
    options,
    selected = $bindable<string[]>([]),
    onChange = undefined,
    clearLabel = 'Clear',
    searchPlaceholder = 'Search',
    emptyLabel = 'No options match.',
    class: className = '',
  }: {
    title: string;
    options: readonly FacetOption[];
    selected?: string[] | undefined;
    onChange?: ((selected: string[]) => void) | undefined;
    clearLabel?: string | undefined;
    searchPlaceholder?: string | undefined;
    emptyLabel?: string | undefined;
    class?: string | undefined;
  } = $props();

  const uid = $props.id();
  let open = $state(false);
  let query = $state('');

  const visibleOptions = $derived.by(() => {
    const needle = query.trim().toLowerCase();
    if (needle === '') return options;
    return options.filter((option) => option.label.toLowerCase().includes(needle));
  });

  function setSelected(next: string[]): void {
    selected = next;
    onChange?.(next);
  }

  function toggleOption(value: string, checked: boolean): void {
    if (checked) {
      if (!selected.includes(value)) setSelected([...selected, value]);
      return;
    }
    setSelected(selected.filter((entry) => entry !== value));
  }

  function clearSelection(): void {
    if (selected.length > 0) setSelected([]);
  }

  function optionId(value: string): string {
    return `${uid}-${value.replace(/[^A-Za-z0-9_-]+/g, '-')}`;
  }
</script>

<div class={cn('inline-flex', className)}>
  <Popover.Root bind:open>
    <Popover.Trigger>
      {#snippet child({ props })}
        <Button.Root {...props} variant="outline" size="sm" class="h-8 shrink min-w-0 max-w-full gap-1.5 border-dashed px-2.5 text-xs">
          <span class="min-w-0 truncate">{title}</span>
          {#if selected.length > 0}
            <Badge variant="secondary" class="tabular-nums">
              {selected.length > 99 ? '99+' : selected.length}
            </Badge>
          {/if}
          <ChevronDown
            class={cn(
              'size-4 shrink-0 transition-transform motion-reduce:transition-none',
              open ? 'rotate-180' : undefined,
            )}
            aria-hidden="true"
          />
        </Button.Root>
      {/snippet}
    </Popover.Trigger>
    <Popover.Content align="start" class="w-72 max-w-[calc(100vw-2rem)] p-0">
      <div class="@container flex flex-col gap-2 p-3">
        <div class="flex items-center justify-between gap-2">
          <Popover.Title class="text-sm font-medium">{title}</Popover.Title>
          {#if selected.length > 0}
            <Button.Root variant="ghost" size="sm" onclick={clearSelection}>
              <X class="size-4" aria-hidden="true" />
              <span>{clearLabel}</span>
            </Button.Root>
          {/if}
        </div>
        {#if options.length > 0}
          <div class="relative">
            <Search
              class="pointer-events-none absolute top-1/2 left-2.5 size-4 -translate-y-1/2 text-muted-foreground"
              aria-hidden="true"
            />
            <Input
              type="search"
              bind:value={query}
              placeholder={searchPlaceholder}
              aria-label={searchPlaceholder}
              class="h-8 pl-9"
            />
          </div>
        {/if}
        {#if visibleOptions.length === 0}
          <p class="px-1 py-2 text-sm text-muted-foreground">{emptyLabel}</p>
        {:else}
          <ul class="flex max-h-64 flex-col gap-1 overflow-y-auto pr-1">
            {#each visibleOptions as option (option.value)}
              <li class="flex min-h-10 items-center gap-2 rounded-md px-1 py-1.5 hover:bg-accent">
                <Checkbox.Root
                  id={optionId(option.value)}
                  checked={selected.includes(option.value)}
                  onCheckedChange={(checked) => toggleOption(option.value, checked)}
                />
                <Label for={optionId(option.value)} class="min-w-0 flex-1 cursor-pointer font-normal">
                  <span class="truncate" title={option.label}>{option.label}</span>
                </Label>
                {#if option.count !== undefined}
                  <span class="shrink-0 text-xs text-muted-foreground tabular-nums">{option.count}</span>
                {/if}
              </li>
            {/each}
          </ul>
        {/if}
      </div>
    </Popover.Content>
  </Popover.Root>
</div>
