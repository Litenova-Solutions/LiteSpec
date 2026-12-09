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
    fromLabel = 'From',
    upToLabel = 'Up to',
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
    fromLabel?: string | undefined;
    upToLabel?: string | undefined;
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
  let validated = $state(false);

  $effect(() => {
    if (open) validated = false;
  });

  function normalizeBound(raw: string): string {
    const text = raw.trim().replace(/\s/g, '');
    if (text === '') return '';
    if (text.includes(',') && text.includes('.')) {
      return text.replace(/\./g, '').replace(',', '.');
    }
    return text.replace(',', '.');
  }

  function parseBound(raw: string): number | null | undefined {
    const text = normalizeBound(raw);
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
  const showError = $derived(validated && invalid);
  const minShowError = $derived(validated && (minInvalid || orderInvalid));
  const maxShowError = $derived(validated && (maxInvalid || orderInvalid));
  const hasRange = $derived(min.trim() !== '' || max.trim() !== '');

  const badgeText = $derived.by(() => {
    const minText = normalizeBound(min);
    const maxText = normalizeBound(max);
    const suffix = unit !== undefined ? ` ${unit}` : '';
    if (minText !== '' && maxText !== '') return `${minText}${suffix} - ${maxText}${suffix}`;
    if (minText !== '') return `${fromLabel} ${minText}${suffix}`;
    if (maxText !== '') return `${upToLabel} ${maxText}${suffix}`;
    return '';
  });

  function markValidated(): void {
    validated = true;
  }

  function applyRange(): void {
    validated = true;
    if (invalid) return;
    min = normalizeBound(min);
    max = normalizeBound(max);
    onApply?.(min, max);
    open = false;
  }

  function clearRange(): void {
    min = '';
    max = '';
    validated = false;
    onClear?.();
    open = false;
  }

  function stagePreset(preset: RangePreset): void {
    min = preset.min === undefined ? '' : String(preset.min);
    max = preset.max === undefined ? '' : String(preset.max);
    validated = false;
  }

  function isPresetStaged(preset: RangePreset): boolean {
    const presetMin = preset.min === undefined ? '' : String(preset.min);
    const presetMax = preset.max === undefined ? '' : String(preset.max);
    return normalizeBound(min) === normalizeBound(presetMin) && normalizeBound(max) === normalizeBound(presetMax);
  }
</script>

<div class={cn('inline-flex', className)}>
  <Popover.Root bind:open>
    <Popover.Trigger>
      {#snippet child({ props })}
        <Button.Root {...props} variant="outline" size="sm" class="h-8 shrink min-w-0 max-w-full gap-1.5 border-dashed px-2.5 text-xs">
          <span class="min-w-0 truncate">{title}</span>
          {#if hasRange}
            <Badge variant="secondary">
              <span class="max-w-36 truncate tabular-nums" title={badgeText}>{badgeText}</span>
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
      <div class="@container flex flex-col gap-3 p-3">
        <Popover.Title class="text-sm font-medium">{title}</Popover.Title>
        {#if presets !== undefined && presets.length > 0}
          <div class="flex flex-wrap gap-1.5">
            {#each presets as preset (preset.label)}
              <Button.Root
                variant="outline"
                size="sm"
                class="h-8"
                aria-pressed={isPresetStaged(preset)}
                onclick={() => stagePreset(preset)}
              >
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
              onblur={markValidated}
              aria-invalid={minShowError ? true : undefined}
              aria-describedby={showError ? errorId : undefined}
              class="h-8 tabular-nums"
            />
          </div>
          <div class="flex min-w-0 flex-col gap-1.5">
            <Label for={maxId}>{maxLabel}{unit !== undefined ? ` (${unit})` : ''}</Label>
            <Input
              id={maxId}
              type="text"
              inputmode="decimal"
              bind:value={max}
              onblur={markValidated}
              aria-invalid={maxShowError ? true : undefined}
              aria-describedby={showError ? errorId : undefined}
              class="h-8 tabular-nums"
            />
          </div>
        </div>
        {#if showError}
          <p id={errorId} role="alert" class="text-sm text-destructive">{invalidLabel}</p>
        {/if}
        <div class="flex flex-wrap items-center justify-between gap-2">
          <Button.Root variant="ghost" size="sm" class="h-8" disabled={!hasRange} onclick={clearRange}>
            <X class="size-4" aria-hidden="true" />
            <span>{clearLabel}</span>
          </Button.Root>
          <Button.Root size="sm" class="h-8" disabled={showError} onclick={applyRange}>
            {applyLabel}
          </Button.Root>
        </div>
      </div>
    </Popover.Content>
  </Popover.Root>
</div>
