<script lang="ts" module>
  export interface TableViewColumn {
    id: string;
    header: string;
    hideable?: boolean | undefined;
  }

  export interface TableGroupOption {
    id: string;
    label: string;
  }
</script>

<script lang="ts">
  import Layers from '@lucide/svelte/icons/layers';
  import SlidersHorizontal from '@lucide/svelte/icons/sliders-horizontal';
  import Download from '@lucide/svelte/icons/download';
  import { SvelteSet } from 'svelte/reactivity';
  import { cn } from '#lib/utils.js';
  import * as Button from '#lib/components/ui/button/index.js';
  import * as DropdownMenu from '#lib/components/ui/dropdown-menu/index.js';
  import type { DataTableDensity } from './table-helpers.js';

  const defaultDensityLabels: Record<DataTableDensity, string> = {
    compact: 'Compact',
    default: 'Default',
    comfortable: 'Comfortable',
  };

  const densityValues: readonly DataTableDensity[] = ['compact', 'default', 'comfortable'];

  let {
    columns = undefined,
    hiddenColumns = $bindable<string[]>([]),
    onHiddenColumnsChange = undefined,
    density = $bindable<DataTableDensity>('default'),
    onDensityChange = undefined,
    showDensity = true,
    groupOptions = undefined,
    groupBy = $bindable(''),
    onGroupByChange = undefined,
    onExport = undefined,
    exportDisabled = undefined,
    groupByLabel = 'Group by',
    noGroupLabel = 'No grouping',
    viewLabel = 'View',
    columnsHeading = 'Toggle columns',
    densityHeading = 'Row density',
    densityLabels = undefined,
    resetColumnsLabel = 'Show all columns',
    exportLabel = 'Export CSV',
    toolbarLabel = 'Table view options',
    class: className = '',
  }: {
    columns?: readonly TableViewColumn[] | undefined;
    hiddenColumns?: string[] | undefined;
    onHiddenColumnsChange?: ((next: string[]) => void) | undefined;
    density?: DataTableDensity | undefined;
    onDensityChange?: ((next: DataTableDensity) => void) | undefined;
    showDensity?: boolean | undefined;
    groupOptions?: readonly TableGroupOption[] | undefined;
    groupBy?: string | undefined;
    onGroupByChange?: ((next: string) => void) | undefined;
    onExport?: (() => void) | undefined;
    exportDisabled?: boolean | undefined;
    groupByLabel?: string | undefined;
    noGroupLabel?: string | undefined;
    viewLabel?: string | undefined;
    columnsHeading?: string | undefined;
    densityHeading?: string | undefined;
    densityLabels?: Partial<Record<DataTableDensity, string>> | undefined;
    resetColumnsLabel?: string | undefined;
    exportLabel?: string | undefined;
    toolbarLabel?: string | undefined;
    class?: string | undefined;
  } = $props();

  const hiddenSet = $derived(new SvelteSet(hiddenColumns));
  const toggleableColumns = $derived((columns ?? []).filter((column) => column.hideable !== false));
  const showViewMenu = $derived(toggleableColumns.length > 0 || showDensity === true);
  const activeGroupLabel = $derived(groupOptions?.find((option) => option.id === groupBy)?.label);

  let groupMenuOpen = $state(false);
  let viewMenuOpen = $state(false);

  function densityLabel(value: DataTableDensity): string {
    return densityLabels?.[value] ?? defaultDensityLabels[value];
  }

  function setHiddenColumns(next: string[]): void {
    hiddenColumns = next;
    onHiddenColumnsChange?.(next);
  }

  function toggleColumn(columnId: string): void {
    if (hiddenSet.has(columnId)) {
      setHiddenColumns(hiddenColumns.filter((id) => id !== columnId));
    } else {
      setHiddenColumns([...hiddenColumns, columnId]);
    }
  }

  function setDensity(next: string): void {
    if (next !== 'compact' && next !== 'default' && next !== 'comfortable') return;
    density = next;
    onDensityChange?.(next);
    viewMenuOpen = false;
  }

  function setGroupBy(next: string): void {
    groupBy = next;
    onGroupByChange?.(next);
    groupMenuOpen = false;
  }
</script>

<div class={cn('flex flex-wrap items-center gap-1.5', className)} role="group" aria-label={toolbarLabel}>
  {#if groupOptions !== undefined && groupOptions.length > 0}
    <DropdownMenu.Root bind:open={groupMenuOpen}>
      <DropdownMenu.Trigger>
        {#snippet child({ props })}
          <Button.Root
            {...props}
            variant="outline"
            size="sm"
            class="h-8 min-h-8 gap-1.5 px-2 text-xs"
            aria-label={activeGroupLabel !== undefined ? `${groupByLabel}: ${activeGroupLabel}` : groupByLabel}
          >
            <Layers class="size-4 shrink-0" aria-hidden="true" />
            <span class="max-w-40 truncate">{activeGroupLabel ?? groupByLabel}</span>
          </Button.Root>
        {/snippet}
      </DropdownMenu.Trigger>
      <DropdownMenu.Content align="end" class="w-52 max-w-[calc(100vw-2rem)]">
        <DropdownMenu.Label>{groupByLabel}</DropdownMenu.Label>
        <DropdownMenu.RadioGroup value={groupBy} onValueChange={(next) => setGroupBy(next)}>
          <DropdownMenu.RadioItem value="">{noGroupLabel}</DropdownMenu.RadioItem>
          {#each groupOptions as option (option.id)}
            <DropdownMenu.RadioItem value={option.id}>{option.label}</DropdownMenu.RadioItem>
          {/each}
        </DropdownMenu.RadioGroup>
      </DropdownMenu.Content>
    </DropdownMenu.Root>
  {/if}

  {#if showViewMenu}
    <DropdownMenu.Root bind:open={viewMenuOpen}>
      <DropdownMenu.Trigger>
        {#snippet child({ props })}
          <Button.Root {...props} variant="outline" size="sm" class="h-8 min-h-8 gap-1.5 px-2 text-xs">
            <SlidersHorizontal class="size-4 shrink-0" aria-hidden="true" />
            <span>{viewLabel}</span>
          </Button.Root>
        {/snippet}
      </DropdownMenu.Trigger>
      <DropdownMenu.Content align="end" class="w-52 max-w-[calc(100vw-2rem)]">
        {#if toggleableColumns.length > 0}
          <DropdownMenu.Label>{columnsHeading}</DropdownMenu.Label>
          {#each toggleableColumns as column (column.id)}
            <DropdownMenu.CheckboxItem
              checked={!hiddenSet.has(column.id)}
              onCheckedChange={() => toggleColumn(column.id)}
            >
              {column.header}
            </DropdownMenu.CheckboxItem>
          {/each}
          {#if hiddenColumns.length > 0}
            <DropdownMenu.Item onSelect={() => setHiddenColumns([])}>
              {resetColumnsLabel}
            </DropdownMenu.Item>
          {/if}
        {/if}
        {#if toggleableColumns.length > 0 && showDensity === true}
          <DropdownMenu.Separator />
        {/if}
        {#if showDensity === true}
          <DropdownMenu.Label>{densityHeading}</DropdownMenu.Label>
          <DropdownMenu.RadioGroup value={density} onValueChange={(next) => setDensity(next)}>
            {#each densityValues as value (value)}
              <DropdownMenu.RadioItem {value}>{densityLabel(value)}</DropdownMenu.RadioItem>
            {/each}
          </DropdownMenu.RadioGroup>
        {/if}
      </DropdownMenu.Content>
    </DropdownMenu.Root>
  {/if}

  {#if onExport !== undefined}
    <Button.Root
      variant="outline"
      size="sm"
      class="h-8 min-h-8 gap-1.5 px-2 text-xs"
      disabled={exportDisabled === true}
      onclick={() => onExport?.()}
      aria-label={exportLabel}
    >
      <Download class="size-4 shrink-0" aria-hidden="true" />
      <span>{exportLabel}</span>
    </Button.Root>
  {/if}
</div>
