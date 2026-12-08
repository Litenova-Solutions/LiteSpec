<script lang="ts">
  import ChevronDown from '@lucide/svelte/icons/chevron-down';
  import X from '@lucide/svelte/icons/x';
  import { cn } from '#lib/utils.js';
  import { Badge } from '#lib/components/ui/badge/index.js';
  import * as Button from '#lib/components/ui/button/index.js';
  import { Input } from '#lib/components/ui/input/index.js';
  import { Label } from '#lib/components/ui/label/index.js';
  import * as Popover from '#lib/components/ui/popover/index.js';
  import type { RangePreset } from './table-helpers.js';

  let {
    title,
    unit = undefined,
    min = $bindable(''),
    max = $bindable(''),
    presets = undefined,
    onApply = undefined,
    onClear = undefined,
    minLabel = 'Min',
    maxLabel = 'Max',
    applyLabel = 'Apply',
    clearLabel = 'Clear',
    invalidLabel = 'Enter a valid number.',
    class: className = '',
  }: {
    title: string;
    unit?: string | undefined;
    min?: string | undefined;
    max?: string | undefined;
    presets?: readonly RangePreset[] | undefined;
    onApply?: ((min: string, max: string) => void) | undefined;
    onClear?: (() => void) | undefined;
    minLabel?: string | undefined;
    maxLabel?: string | undefined;
    applyLabel?: string | undefined;
    clearLabel?: string | undefined;
    invalidLabel?: string | undefined;
    class?: string | undefined;
  } = $props();

  const uid = $props.id();
  const minId = `${uid}-min`;
  const maxId = `${uid}-max`;
  const errorId = `${uid}-error`;
  let open = $state(false);

  function parseBound(raw: string): number | null | undefined {
    const text = raw.trim();
    if (text === '') return undefined;
    const value = Number(text);
    return Number.isFinite(value) ? value : null;
  }

  const minValue = $derived(parseBound(min));
  const maxValue = $derived(parseBound(max));
  const minInvalid = $derived(minValue === null);
  const maxInvalid = $derived(maxValue === null);
  const orderInvalid = $derived(
    minValue !== undefined && minValue !== null && maxValue !== undefined && maxValue !== null
      ? minValue > maxValue
      : false,
  );
  const invalid = $derived(minInvalid || maxInvalid || orderInvalid);
  const hasRange = $derived(min.trim() !== '' || max.trim() !== '');

  function applyRange(): void {
    if (invalid) return;
    onApply?.(min, max);
    open = false;
  }

  function clearRange(): void {
    min = '';
    max = '';
    onClear?.();
    open = false;
  }

  function applyPreset(preset: RangePreset): void {
    min = preset.min === undefined ? '' : String(preset.min);
    max = preset.max === undefined ? '' : String(preset.max);
    onApply?.(min, max);
    open = false;
  }
</script>

<div class={cn('@container inline-flex', className)}>
  <Popover.Root bind:open>
    <Popover.Trigger>
      {#snippet child({ props })}
        <Button.Root {...props} variant="outline" size="sm" class="gap-1.5">
          <span class="min-w-0 truncate">{title}</span>
          {#if hasRange}
            <Badge variant="secondary">
              <span class="tabular-nums">
                {min.trim() !== '' ? min.trim() : '...'}{unit !== undefined ? ` ${unit}` : ''} - {max.trim() !== ''
                  ? max.trim()
                  : '...'}{unit !== undefined ? ` ${unit}` : ''}
              </span>
            </Badge>
          {/if}
          <ChevronDown
            class={cn('size-4 shrink-0 transition-transform', open ? 'rotate-180' : undefined)}
            aria-hidden="true"
          />
        </Button.Root>
      {/snippet}
    </Popover.Trigger>
    <Popover.Content align="start" class="w-72 max-w-[calc(100vw-2rem)] p-0">
      <div class="@container flex flex-col gap-3 p-3">
        <Popover.Title class="text-sm font-medium">{title}</Popover.Title>
        {#if presets !== undefined && presets.length > 0}
          <div class="flex flex-wrap gap-1.5">
            {#each presets as preset (preset.label)}
              <Button.Root variant="outline" size="sm" onclick={() => applyPreset(preset)}>
                {preset.label}
              </Button.Root>
            {/each}
          </div>
        {/if}
        <div class="grid grid-cols-2 gap-2">
          <div class="flex min-w-0 flex-col gap-1.5">
            <Label for={minId}>{minLabel}{unit !== undefined ? ` (${unit})` : ''}</Label>
            <Input
              id={minId}
              type="text"
              inputmode="decimal"
              bind:value={min}
              aria-invalid={minInvalid || orderInvalid ? true : undefined}
              aria-describedby={invalid ? errorId : undefined}
              class="tabular-nums"
            />
          </div>
          <div class="flex min-w-0 flex-col gap-1.5">
            <Label for={maxId}>{maxLabel}{unit !== undefined ? ` (${unit})` : ''}</Label>
            <Input
              id={maxId}
              type="text"
              inputmode="decimal"
              bind:value={max}
              aria-invalid={maxInvalid || orderInvalid ? true : undefined}
              aria-describedby={invalid ? errorId : undefined}
              class="tabular-nums"
            />
          </div>
        </div>
        {#if invalid}
          <p id={errorId} role="alert" class="text-sm text-destructive">{invalidLabel}</p>
        {/if}
        <div class="flex flex-wrap items-center justify-between gap-2">
          <Button.Root variant="ghost" size="sm" disabled={!hasRange} onclick={clearRange}>
            <X class="size-4" aria-hidden="true" />
            <span>{clearLabel}</span>
          </Button.Root>
          <Button.Root size="sm" disabled={invalid} onclick={applyRange}>
            {applyLabel}
          </Button.Root>
        </div>
      </div>
    </Popover.Content>
  </Popover.Root>
</div>
